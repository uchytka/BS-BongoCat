using System;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace NoteCutKeypress
{
    /// <summary>
    /// Game thread only Bump()s.
    /// Background worker delivers taps to Bongo Cat two ways:
    /// 1) named pipe BongoCatxTheFarmerWasReplaced (same as The Farmer Was Replaced)
    /// 2) keyboard F13–F20 with a long hold Bongo's GetAsyncKeyState poll can see
    /// </summary>
    internal sealed class BongoTapService : IDisposable
    {
        private const string PipeName = "BongoCatxTheFarmerWasReplaced";
        private const int MaxPending = 8000;
        private const uint InputKeyboard = 1;
        private const uint KeyUpFlag = 0x0002;

        // F13–F20
        private static readonly byte[] Keys = { 0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x81, 0x82, 0x83 };

        private int _pending;
        private int _bumped;
        private int _delivered;
        private int _dropped;
        private int _keyIndex;

        private volatile bool _run;
        private volatile bool _pipeConnected;
        private NamedPipeServerStream _pipe;

        private Thread _worker;
        private Thread _pipeThread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _pipeWriteLock = new object();

        public void Start()
        {
            if (_run)
                return;

            _run = true;
            _pipeThread = StartThread(PipeLoop, "NoteCutKeypress.Pipe");
            _worker = StartThread(WorkerLoop, "NoteCutKeypress.Worker");
            Plugin.Log?.Info("NoteCutKeypress feeder started (pipe + keyboard F13-F20).");
        }

        public void Bump()
        {
            Interlocked.Increment(ref _bumped);
            int n = Interlocked.Increment(ref _pending);
            if (n > MaxPending)
            {
                Interlocked.Decrement(ref _pending);
                Interlocked.Increment(ref _dropped);
                return;
            }

            _wake.Set();
        }

        private void WorkerLoop()
        {
            while (_run)
            {
                if (Volatile.Read(ref _pending) <= 0)
                {
                    _wake.WaitOne(250);
                    continue;
                }

                // Prefer pipe: one write can carry many taps, no fake keys.
                if (_pipeConnected)
                {
                    int pending = Volatile.Read(ref _pending);
                    int batch = pending > 32 ? 32 : pending;
                    if (batch > 0 && TryWritePipe(batch))
                    {
                        Interlocked.Add(ref _pending, -batch);
                        int d = Interlocked.Add(ref _delivered, batch);
                        if (d <= 5 || d % 50 == 0)
                            LogStats("pipe");
                        // Bongo reads about every 90 ms; keep a little headroom.
                        Thread.Sleep(20);
                        continue;
                    }
                }

                if (Interlocked.Decrement(ref _pending) < 0)
                {
                    Interlocked.Increment(ref _pending);
                    continue;
                }

                TapKeyboard();
                int delivered = Interlocked.Increment(ref _delivered);
                if (delivered <= 5 || delivered % 50 == 0)
                    LogStats("key");
            }
        }

        /// <summary>
        /// Same dual injection that first registered in Bongo Cat:
        /// SendInput + keybd_event, hold long enough for two 16 ms polls.
        /// </summary>
        private void TapKeyboard()
        {
            byte vk = Keys[Math.Abs(Interlocked.Increment(ref _keyIndex)) % Keys.Length];
            ushort scan = (ushort)MapVirtualKey(vk, 0);

            uint down = SendKey(vk, scan, false);
            keybd_event(vk, (byte)scan, 0, UIntPtr.Zero);

            // Bongo: first poll may see 0x8001 and ignore; need a later poll at exactly 0x8000.
            Thread.Sleep(50);

            short state = GetAsyncKeyState(vk);
            if ((Interlocked.CompareExchange(ref _delivered, 0, 0) < 3))
                Plugin.Log?.Info($"key down vk=0x{vk:X2} send={down} async=0x{(ushort)state:X4}");

            SendKey(vk, scan, true);
            keybd_event(vk, (byte)scan, KeyUpFlag, UIntPtr.Zero);
            Thread.Sleep(10);

            if ((GetAsyncKeyState(vk) & 0x8000) != 0)
            {
                keybd_event(vk, (byte)scan, KeyUpFlag, UIntPtr.Zero);
                Thread.Sleep(5);
            }
        }

        private uint SendKey(byte vk, ushort scan, bool keyUp)
        {
            var input = new INPUT
            {
                type = InputKeyboard,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = scan,
                        dwFlags = keyUp ? KeyUpFlag : 0u,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
            var arr = new[] { input };
            return SendInput(1, arr, Marshal.SizeOf(typeof(INPUT)));
        }

        private bool TryWritePipe(int tapCount)
        {
            var stream = _pipe;
            if (stream == null || !stream.IsConnected)
            {
                _pipeConnected = false;
                return false;
            }

            lock (_pipeWriteLock)
            {
                try
                {
                    // StreamString.WriteString: BE length + UTF-16LE text
                    byte[] payload = Encoding.Unicode.GetBytes(tapCount.ToString());
                    int n = payload.Length > 65535 ? 65535 : payload.Length;
                    stream.WriteByte((byte)(n / 256));
                    stream.WriteByte((byte)(n & 0xFF));
                    stream.Write(payload, 0, n);
                    stream.Flush();
                    return true;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.Warn($"Pipe write failed: {ex.Message}");
                    _pipeConnected = false;
                    return false;
                }
            }
        }

        private void PipeLoop()
        {
            while (_run)
            {
                NamedPipeServerStream server = null;
                try
                {
                    var security = new PipeSecurity();
                    security.AddAccessRule(new PipeAccessRule(
                        new SecurityIdentifier(WellKnownSidType.WorldSid, null),
                        PipeAccessRights.FullControl,
                        AccessControlType.Allow));

                    // Match Bongo client: InOut, async, anonymous.
                    server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.InOut,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous,
                        4096,
                        4096,
                        security);

                    Plugin.Log?.Info($"Listening on pipe '{PipeName}' (start Bongo Cat if it is not running)...");
                    server.WaitForConnection();
                    if (!_run)
                        break;

                    _pipe = server;
                    _pipeConnected = true;
                    Plugin.Log?.Info("Bongo Cat CONNECTED on named pipe.");
                    _wake.Set();

                    while (_run && server.IsConnected)
                        Thread.Sleep(400);
                }
                catch (Exception ex)
                {
                    if (_run)
                        Plugin.Log?.Debug($"Pipe accept: {ex.Message}");
                }
                finally
                {
                    _pipeConnected = false;
                    _pipe = null;
                    try { server?.Dispose(); } catch { /* ignore */ }
                }

                if (_run)
                    Thread.Sleep(1000);
            }
        }

        private void LogStats(string via)
        {
            Plugin.Log?.Info(
                $"{via}: bumped={_bumped} delivered={_delivered} pending={_pending} dropped={_dropped} pipe={_pipeConnected}");
        }

        private static Thread StartThread(ThreadStart body, string name)
        {
            var t = new Thread(body)
            {
                IsBackground = true,
                Name = name,
                Priority = ThreadPriority.Normal
            };
            t.Start();
            return t;
        }

        public void Dispose()
        {
            _run = false;
            _wake.Set();
            try { _pipe?.Dispose(); } catch { /* ignore */ }
            try { _worker?.Join(600); } catch { /* ignore */ }
            try { _pipeThread?.Join(600); } catch { /* ignore */ }
            LogStats("stopped");
            _wake.Dispose();
        }

        #region Win32

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx, dy;
            public uint mouseData, dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk, wScan;
            public uint dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL, wParamH;
        }

        #endregion
    }
}
