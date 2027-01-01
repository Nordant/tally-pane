// Windows calls that keep the widget on the desktop itself.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TallyPane
{
    static class Native
    {
        public static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

        public static readonly IntPtr Bottom = new IntPtr(1), TopMost = new IntPtr(-1), NoTopMost = new IntPtr(-2);
        const uint NoSize = 1, NoMove = 2, NoActivate = 0x10, NoOwnerZ = 0x200, NoSendChanging = 0x400;
        public const uint NoZOrder = 4;

        [StructLayout(LayoutKind.Sequential)]
        public struct WindowPos { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }

        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out ulong t);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        public static void EnableDpi() { if (IsWindows) SetProcessDPIAware(); }
        public static void FreeIcon(IntPtr h) { if (IsWindows) DestroyIcon(h); }

        public static void SetZ(IntPtr h, IntPtr after)
        {
            if (IsWindows) SetWindowPos(h, after, 0, 0, 0, 0, NoSize | NoMove | NoActivate | NoOwnerZ | NoSendChanging);
        }

        /// Without this a menu does not close when you click elsewhere.
        public static void Activate(IntPtr h) { if (IsWindows) SetForegroundWindow(h); }

        public static bool IsOurs(IntPtr h)
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            using (Process p = Process.GetCurrentProcess()) return pid == (uint)p.Id;
        }

        static string ClassOf(IntPtr h)
        {
            StringBuilder s = new StringBuilder(64);
            GetClassName(h, s, s.Capacity);
            return s.ToString();
        }

        public static bool IsDesktop(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            string c = ClassOf(h);
            return c == "Progman" || c == "WorkerW";
        }

        /// The window that draws the desktop icons.
        static IntPtr DesktopHost()
        {
            IntPtr p = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
            if (p != IntPtr.Zero && FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return p;
            IntPtr w = IntPtr.Zero;
            for (int i = 0; i < 200; i++)
            {
                w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null);
                if (w == IntPtr.Zero) break;
                if (FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return w;
            }
            return p;
        }

        /// Win+D raises the desktop above every window, so the marker window, always at the bottom, ends up beneath it.
        public static bool DesktopIsRaised(IntPtr marker)
        {
            IntPtr h = DesktopHost();
            for (int i = 0; h != IntPtr.Zero && i < 5000; i++)
            {
                h = GetWindow(h, 2);
                if (h == marker) return true;
            }
            return false;
        }

        static readonly Stopwatch watch = Stopwatch.StartNew();
        public static long MonoMs() { return watch.ElapsedMilliseconds; }
        public static long AwakeMs()
        {
            ulong t;
            if (IsWindows && QueryUnbiasedInterruptTime(out t)) return (long)(t / 10000);
            return watch.ElapsedMilliseconds;
        }

        static void Dwm(IntPtr h, int attr, int value)
        {
            if (!IsWindows) return;
            try { DwmSetWindowAttribute(h, attr, ref value, 4); } catch (Exception) { }
        }
        public static void RoundCorners(IntPtr h) { Dwm(h, 33, 2); }
        public static void DarkTitle(IntPtr h) { Dwm(h, 20, 1); }
    }
}
