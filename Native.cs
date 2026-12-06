using System;
using System.Runtime.InteropServices;

namespace TaoTodo
{
    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;

        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 0x0002;

        /// <summary>交给系统做窗口拖动：跟手、无抖动，且不受自定义缩放影响。</summary>
        public static void StartDragMove(IntPtr hwnd)
        {
            ReleaseCapture();
            SendMessage(hwnd, WM_NCLBUTTONDOWN, new IntPtr(HTCAPTION), IntPtr.Zero);
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        public static readonly IntPtr HWND_TOPMOST = new(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new(-2);
        private static readonly uint SWP_NOMOVE = 0x0002;
        private static readonly uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        /// <summary>移动窗口：不改尺寸、不改层级、不激活。</summary>
        public const uint SWP_NOMOVE_NOSIZE_MOVEONLY = 0x0001 | 0x0004 | 0x0010;

        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;

        public static double Scale(IntPtr hwnd)
        {
            var dpi = GetDpiForWindow(hwnd);
            return dpi <= 0 ? 1.0 : dpi / 96.0;
        }

        public static void SetTopMost(IntPtr hwnd, bool top)
        {
            SetWindowPos(hwnd, top ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
        }

        public static bool IsWin11 => Environment.OSVersion.Version.Build >= 22000;

        /* ---------------- 窗口最大/最小尺寸（系统级，任何缩放途径都生效） ---------------- */

        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint WM_DPICHANGED = 0x02E0;

        [StructLayout(LayoutKind.Sequential)]
        public struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

        [DllImport("comctl32.dll")]
        private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")] private static extern short GetKeyState(int vk);

        private static SubclassProc _subclassProc;
        private static IntPtr _subclassHwnd = IntPtr.Zero;
        private static double _minW = 354, _minH = 480, _maxW = 620, _maxH = 920;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT r);

        /// <summary>窗口边框（非客户区）在横向占用的物理像素。用户看到的"应用宽度"是客户区，需要补上这部分。</summary>
        public static int FrameInsetX(IntPtr hwnd)
        {
            if (!GetWindowRect(hwnd, out var w) || !GetClientRect(hwnd, out var c)) return 0;
            int dx = (w.Right - w.Left) - (c.Right - c.Left);
            return dx < 0 ? 0 : dx;
        }

        public static int FrameInsetY(IntPtr hwnd)
        {
            if (!GetWindowRect(hwnd, out var w) || !GetClientRect(hwnd, out var c)) return 0;
            int dy = (w.Bottom - w.Top) - (c.Bottom - c.Top);
            return dy < 0 ? 0 : dy;
        }

        /// <summary>用逻辑像素设置窗口可缩放范围，内部按 DPI 换算成物理像素。</summary>
        public static void SetLogicalSizeLimits(IntPtr hwnd, double minW, double minH, double maxW, double maxH)
        {
            _minW = minW; _minH = minH; _maxW = maxW; _maxH = maxH;
            if (_subclassHwnd == hwnd) return;
            _subclassProc = SubclassImpl;
            _subclassHwnd = hwnd;
            SetWindowSubclass(hwnd, _subclassProc, (UIntPtr)1, IntPtr.Zero);
        }

        private static IntPtr SubclassImpl(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr data)
        {
            if (msg == WM_GETMINMAXINFO && lParam != IntPtr.Zero)
            {
                double s = Scale(hWnd);
                var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                // 以"客户区（可见内容）"为口径：加上边框占用，保证看到的内容不小于设定的逻辑尺寸
                int fx = FrameInsetX(hWnd);
                int fy = FrameInsetY(hWnd);
                mmi.ptMinTrackSize.X = (int)Math.Round(_minW * s) + fx;
                mmi.ptMinTrackSize.Y = (int)Math.Round(_minH * s) + fy;
                mmi.ptMaxTrackSize.X = (int)Math.Round(_maxW * s) + fx;
                mmi.ptMaxTrackSize.Y = (int)Math.Round(_maxH * s) + fy;
                Marshal.StructureToPtr(mmi, lParam, false);
            }
            return DefSubclassProc(hWnd, msg, wParam, lParam);
        }

        public static void ApplyRoundedCorners(IntPtr hwnd, bool dark, int radiusLogical, double scale)
        {
            if (IsWin11)
            {
                int pref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
                int darkMode = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref darkMode, sizeof(int));
            }
        }

        public static void ApplyRegion(IntPtr hwnd, int w, int h, int radius, double scale)
        {
            if (w <= 0 || h <= 0) return;
            if (IsWin11) return;
            int r = (int)Math.Round(radius * scale);
            var rgn = CreateRoundRectRgn(0, 0, w + 1, h + 1, r * 2, r * 2);
            if (rgn != IntPtr.Zero) SetWindowRgn(hwnd, rgn, true);
        }
    }
}

