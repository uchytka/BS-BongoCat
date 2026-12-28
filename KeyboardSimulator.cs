using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace NoteCutKeypress
{
    /// <summary>
    /// Key edges tuned for Bongo Cat WinKeyHook.ProcessInput:
    ///   GetAsyncKeyState(vk) must equal -32768 (0x8000) while WasPressed was false.
    /// A too-short tap often only yields 0x8001 once and is ignored.
    /// </summary>
    internal static class KeyboardSimulator
    {
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_SCANCODE = 0x0008;
        private const uint INPUT_KEYBOARD = 1;

        // Rotate so rapid cuts never reuse a still-"down" key in Bongo's WasPressed[].
        private static readonly byte[] Keys =
        {
            0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x81, 0x82, 0x83 // F13-F20
        };

        private static int _idx;
        private static readonly object Gate = new object();

        #region Win32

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

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        #endregion

        /// <summary>
        /// One reliable edge for Bongo. Blocking – call from background thread only.
        /// Hold ~35–40 ms so at least one 16 ms poll sees exactly -32768.
        /// </summary>
        public static void TapKeyBlockingReliable()
        {
            lock (Gate)
            {
                byte vk = Keys[Math.Abs(Interlocked.Increment(ref _idx)) % Keys.Length];
                ushort scan = (ushort)MapVirtualKey(vk, 0); // MAPVK_VK_TO_VSC

                // Down (VK + scan) via SendInput, then keybd_event as belt-and-suspenders.
                SendKey(vk, scan, keyUp: false);
                keybd_event(vk, (byte)scan, 0, UIntPtr.Zero);

                // Must cover ≥2 Bongo polls (16ms) after possible 0x8001 first read.
                Thread.Sleep(40);

                SendKey(vk, scan, keyUp: true);
                keybd_event(vk, (byte)scan, KEYEVENTF_KEYUP, UIntPtr.Zero);

                // Ensure Bongo sees state == 0 before we might reuse nearby keys.
                Thread.Sleep(5);

                // Defensive: if still reported down, force extra ups.
                if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                {
                    keybd_event(vk, (byte)scan, KEYEVENTF_KEYUP, UIntPtr.Zero);
                    Thread.Sleep(5);
                }
            }
        }

        private static void SendKey(byte vk, ushort scan, bool keyUp)
        {
            uint flags = keyUp ? KEYEVENTF_KEYUP : 0u;
            // Include scancode; some paths prefer it.
            if (scan != 0)
                flags |= KEYEVENTF_SCANCODE;

            var input = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        // When SCANCODE is set, wVk should be 0 for pure scan injection;
                        // keep both for maximum compatibility with GetAsyncKeyState(vk).
                        wVk = vk,
                        wScan = scan,
                        dwFlags = keyUp ? KEYEVENTF_KEYUP : 0u, // VK path (no SCANCODE flag)
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };

            var arr = new[] { input };
            SendInput(1, arr, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void TapKey(byte virtualKey)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    lock (Gate)
                    {
                        ushort scan = (ushort)MapVirtualKey(virtualKey, 0);
                        keybd_event(virtualKey, (byte)scan, 0, UIntPtr.Zero);
                        Thread.Sleep(40);
                        keybd_event(virtualKey, (byte)scan, KEYEVENTF_KEYUP, UIntPtr.Zero);
                        Thread.Sleep(5);
                    }
                }
                catch { /* ignore */ }
            });
        }

        public static bool TryParseKey(string name, out byte vk)
        {
            vk = 0;
            if (string.IsNullOrWhiteSpace(name))
                return false;
            name = name.Trim();
            if (name.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                try { vk = Convert.ToByte(name, 16); return true; }
                catch { return false; }
            }
            if (byte.TryParse(name, out vk))
                return true;
            if (NamedKeys.TryGetValue(name, out vk))
                return true;
            if (name.Length == 1)
            {
                char c = char.ToUpperInvariant(name[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    vk = (byte)c;
                    return true;
                }
            }
            return false;
        }

        private static readonly Dictionary<string, byte> NamedKeys =
            new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
            {
                { "Space", 0x20 }, { "F13", 0x7C }, { "F14", 0x7D }, { "F15", 0x7E },
                { "F16", 0x7F }, { "F17", 0x80 }, { "F18", 0x81 }, { "F19", 0x82 },
                { "F20", 0x83 }, { "F21", 0x84 }, { "F22", 0x85 }, { "F23", 0x86 },
                { "F24", 0x87 },
            };
    }
}
