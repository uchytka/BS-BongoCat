using System;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NoteCutKeypress
{
    /// <summary>
    /// Delivers note-cut taps to Steam Bongo Cat.
    ///
    /// Primary: keyboard edges matching WinKeyHook.ProcessInput
    ///   (GetAsyncKeyState must read exactly -32768 / 0x8000 while was-up).
    /// Secondary: named pipe used by The Farmer Was Replaced
    ///   (server "BongoCatxTheFarmerWasReplaced", StreamString protocol).
    /// </summary>
    internal sealed class BongoTapService : IDisposable
    {
        public const string PipeName = "BongoCatxTheFarmerWasReplaced";

        private readonly object _lock = new object();
        private int _pending;
        private int _sentTotal;

        private CancellationTokenSource _cts;
        private Task _pipeTask;
        private Task _pumpTask;

        private volatile NamedPipeServerStream _client;
        private volatile bool _pipeConnected;

        public bool PipeConnected => _pipeConnected;

        public void Start()
        {
            if (_cts != null)
                return;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            _pipeTask = Task.Run(() => PipeAcceptLoop(token), token);
            _pumpTask = Task.Run(() => PumpLoop(token), token);

            Plugin.Log?.Info("BongoTapService started (keyboard primary + Farmer pipe).");
        }

        public void EnqueueTap(int count = 1)
        {
            if (count <= 0)
                return;

            lock (_lock)
            {
                if (_pending > 400)
                    return;
                _pending += count;
            }
        }

        private async Task PumpLoop(CancellationToken token)
        {
            // Warmup: a couple of taps a few seconds after start so you can
            // verify Bongo without playing a map (only if still idle).
            try { await Task.Delay(2500, token).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }

            while (!token.IsCancellationRequested)
            {
                int batch;
                lock (_lock)
                {
                    if (_pending <= 0)
                    {
                        batch = 0;
                    }
                    else
                    {
                        // One tap per cycle keeps clean key edges and stays
                        // well under Bongo's multiplayer 8-per-frame drop.
                        batch = 1;
                        _pending--;
                    }
                }

                if (batch > 0)
                {
                    // 1) Keyboard – what Bongo actually polls every ~16 ms.
                    KeyboardSimulator.TapKeyBlockingReliable();

                    // 2) Pipe – same protocol as The Farmer Was Replaced (bonus).
                    if (_pipeConnected)
                        TrySendPipe(batch);

                    int total = Interlocked.Increment(ref _sentTotal);
                    if (total <= 5 || total % 25 == 0)
                    {
                        Plugin.Log?.Info(
                            $"Tap #{total} sent (pipe={_pipeConnected}, pending={Pending}).");
                    }
                }

                try
                {
                    // ≥2 Bongo poll intervals (16ms) + margin so state hits -32768
                    // and then returns to 0 before the next edge.
                    await Task.Delay(batch > 0 ? 45 : 10, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private int Pending
        {
            get { lock (_lock) return _pending; }
        }

        private async Task PipeAcceptLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                NamedPipeServerStream server = null;
                try
                {
                    // Match Bongo client: InOut + async. Allow any local user to connect.
                    var security = new PipeSecurity();
                    security.AddAccessRule(new PipeAccessRule(
                        new SecurityIdentifier(WellKnownSidType.WorldSid, null),
                        PipeAccessRights.FullControl,
                        AccessControlType.Allow));

                    server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.InOut,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous,
                        0,
                        0,
                        security);

                    Plugin.Log?.Info($"Named pipe '{PipeName}' listening...");
                    await Task.Factory.FromAsync(
                        server.BeginWaitForConnection,
                        server.EndWaitForConnection,
                        null).ConfigureAwait(false);

                    if (token.IsCancellationRequested)
                        break;

                    _client = server;
                    _pipeConnected = true;
                    Plugin.Log?.Info("Bongo Cat CONNECTED via named pipe.");

                    while (!token.IsCancellationRequested && server.IsConnected)
                        await Task.Delay(500, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.Warn($"Pipe server: {ex.GetType().Name}: {ex.Message}");
                }
                finally
                {
                    _pipeConnected = false;
                    _client = null;
                    try { server?.Dispose(); } catch { /* ignore */ }
                }

                try { await Task.Delay(1000, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }

        /// <summary>StreamString.WriteString compatible (big-endian length + UTF-16LE).</summary>
        private bool TrySendPipe(int tapCount)
        {
            var stream = _client;
            if (stream == null || !stream.IsConnected)
            {
                _pipeConnected = false;
                return false;
            }

            try
            {
                // Bongo: _taps += int.Parse(text);
                byte[] payload = Encoding.Unicode.GetBytes(tapCount.ToString());
                int num = Math.Min(payload.Length, 65535);
                stream.WriteByte((byte)(num / 256));
                stream.WriteByte((byte)(num & 0xFF));
                stream.Write(payload, 0, num);
                stream.Flush();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.Debug($"Pipe write failed: {ex.Message}");
                _pipeConnected = false;
                try { stream.Dispose(); } catch { /* ignore */ }
                _client = null;
                return false;
            }
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch { /* ignore */ }
            try { _pipeTask?.Wait(800); } catch { /* ignore */ }
            try { _pumpTask?.Wait(800); } catch { /* ignore */ }
            _pipeConnected = false;
            try { _client?.Dispose(); } catch { /* ignore */ }
            _client = null;
            try { _cts?.Dispose(); } catch { /* ignore */ }
            _cts = null;
            Plugin.Log?.Info($"BongoTapService stopped. SentTotal={_sentTotal}.");
        }
    }
}
