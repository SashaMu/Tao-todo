using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;

namespace TaoTodo
{
    public sealed partial class MainWindow
    {
        private const uint WM_TRAYICON = 0x8000 + 1;
        private const uint TRAY_ID = 1;

        private IntPtr _trayHwnd = IntPtr.Zero;
        private IntPtr _trayIcon = IntPtr.Zero;
        private TrayInterop.WndProcDelegate _trayProc;
        private bool _trayReady;
        private bool _hiddenToTray;
        private bool _trayTipShown;
        private bool _exiting;

        /// <summary>创建托盘图标（使用 Assets/app.ico 桃子图标）。</summary>
        private void SetupTray()
        {
            try
            {
                _trayProc = TrayWndProc;
                var hInst = TrayInterop.GetModuleHandle(null);
                var cls = new TrayInterop.WNDCLASSEXW
                {
                    cbSize = (uint)Marshal.SizeOf<TrayInterop.WNDCLASSEXW>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_trayProc),
                    hInstance = hInst,
                    lpszClassName = "TaoTodoTrayWindow"
                };
                TrayInterop.RegisterClassEx(ref cls);

                _trayHwnd = TrayInterop.CreateWindowEx(0, "TaoTodoTrayWindow", "Tao-todo", 0, 0, 0, 0, 0,
                    new IntPtr(-3), IntPtr.Zero, hInst, IntPtr.Zero);
                if (_trayHwnd == IntPtr.Zero) return;

                var ico = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
                if (System.IO.File.Exists(ico))
                {
                    _trayIcon = TrayInterop.LoadImage(IntPtr.Zero, ico, 1, 0, 0, 0x10 | 0x40);
                }
                if (_trayIcon == IntPtr.Zero) _trayIcon = TrayInterop.LoadIcon(IntPtr.Zero, new IntPtr(32512));

                var data = new TrayInterop.NOTIFYICONDATAW
                {
                    cbSize = (uint)Marshal.SizeOf<TrayInterop.NOTIFYICONDATAW>(),
                    hWnd = _trayHwnd,
                    uID = TRAY_ID,
                    uFlags = 0x1 | 0x2 | 0x4, // NIF_MESSAGE | NIF_ICON | NIF_TIP
                    uCallbackMessage = WM_TRAYICON,
                    hIcon = _trayIcon,
                    szTip = "Tao-todo · 待办清单"
                };
                _trayReady = TrayInterop.Shell_NotifyIcon(0, ref data); // NIM_ADD
            }
            catch
            {
                _trayReady = false;
            }
        }

        private void DisposeTray()
        {
            if (_trayHwnd == IntPtr.Zero) return;
            try
            {
                var data = new TrayInterop.NOTIFYICONDATAW
                {
                    cbSize = (uint)Marshal.SizeOf<TrayInterop.NOTIFYICONDATAW>(),
                    hWnd = _trayHwnd,
                    uID = TRAY_ID
                };
                TrayInterop.Shell_NotifyIcon(2, ref data); // NIM_DELETE
                TrayInterop.DestroyWindow(_trayHwnd);
            }
            catch
            {
            }
            _trayHwnd = IntPtr.Zero;
            _trayReady = false;
        }

        private IntPtr TrayWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_TRAYICON)
            {
                int ev = (int)(lParam.ToInt64() & 0xFFFF);
                if (ev == 0x0203 || ev == 0x0202) // 双击 / 单击左键
                {
                    DispatcherQueue.TryEnqueue(ToggleFromTray);
                }
                else if (ev == 0x0205) // 右键抬起
                {
                    DispatcherQueue.TryEnqueue(ShowTrayMenu);
                }
            }
            return TrayInterop.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void ToggleFromTray()
        {
            if (_hiddenToTray) ShowFromTray();
            else HideToTray();
        }

        internal void ShowFromTray()
        {
            _app.Show();
            _hiddenToTray = false;
            (_app.Presenter as OverlappedPresenter)?.Restore();
            Native.SetTopMost(_hwnd, S.TopMost);
            TrayInterop.SetForegroundWindow(_hwnd);
            Activate();
            RenderAll();
        }

        internal void HideToTray()
        {
            SaveBounds();
            Store.Save(S);
            _app.Hide();
            _hiddenToTray = true;
            if (!_trayTipShown)
            {
                _trayTipShown = true;
                ShowTrayTip();
            }
        }

        /// <summary>首次隐藏时用气泡提示一次，避免用户以为程序已退出。</summary>
        private void ShowTrayTip()
        {
            if (!_trayReady || _trayHwnd == IntPtr.Zero) return;
            try
            {
                var data = new TrayInterop.NOTIFYICONDATAW
                {
                    cbSize = (uint)Marshal.SizeOf<TrayInterop.NOTIFYICONDATAW>(),
                    hWnd = _trayHwnd,
                    uID = TRAY_ID,
                    uFlags = 0x10, // NIF_INFO
                    szInfo = "Tao-todo 仍在后台运行，双击托盘图标可以重新打开。",
                    szInfoTitle = "已最小化到托盘",
                    dwInfoFlags = 0x1 // NIIF_INFO
                };
                TrayInterop.Shell_NotifyIcon(1, ref data); // NIM_MODIFY
            }
            catch
            {
            }
        }

        private void ShowTrayMenu()
        {
            var menu = TrayInterop.CreatePopupMenu();
            TrayInterop.AppendMenu(menu, 0, 1, "显示 Tao-todo");
            TrayInterop.AppendMenu(menu, 0x800, 2, "隐藏到托盘");
            TrayInterop.AppendMenu(menu, 0x800, 0, null);
            TrayInterop.AppendMenu(menu, 0, 3, "退出");
            TrayInterop.SetForegroundWindow(_trayHwnd);

            TrayInterop.GetCursorPos(out var pt);
            int cmd = TrayInterop.TrackPopupMenuEx(menu, 0x2 | 0x100, pt.X, pt.Y, _trayHwnd, IntPtr.Zero);
            TrayInterop.DestroyMenu(menu);
            TrayInterop.PostMessage(_trayHwnd, 0, IntPtr.Zero, IntPtr.Zero);

            switch (cmd)
            {
                case 1:
                    ShowFromTray();
                    break;
                case 2:
                    HideToTray();
                    break;
                case 3:
                    ExitApp();
                    break;
            }
        }

        internal void ExitApp()
        {
            _exiting = true;
            SaveBounds();
            Store.Save(S);
            DisposeTray();
            Close();
        }

        private static class TrayInterop
        {
            public delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct WNDCLASSEXW
            {
                public uint cbSize;
                public uint style;
                public IntPtr lpfnWndProc;
                public int cbClsExtra;
                public int cbWndExtra;
                public IntPtr hInstance;
                public IntPtr hIcon;
                public IntPtr hCursor;
                public IntPtr hbrBackground;
                [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
                [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
                public IntPtr hIconSm;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct NOTIFYICONDATAW
            {
                public uint cbSize;
                public IntPtr hWnd;
                public uint uID;
                public uint uFlags;
                public uint uCallbackMessage;
                public IntPtr hIcon;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
                public uint dwState;
                public uint dwStateMask;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
                public uint uVersion;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
                public uint dwInfoFlags;
                public Guid guidItem;
                public IntPtr hBalloonIcon;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct POINT
            {
                public int X;
                public int Y;
            }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
            public static extern IntPtr GetModuleHandle(string name);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern ushort RegisterClassEx(ref WNDCLASSEXW wc);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style,
                int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

            [DllImport("user32.dll")]
            public static extern bool DestroyWindow(IntPtr hWnd);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int cx, int cy, uint load);

            [DllImport("user32.dll")]
            public static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);

            [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
            public static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATAW data);

            [DllImport("user32.dll")]
            public static extern IntPtr CreatePopupMenu();

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern bool AppendMenu(IntPtr menu, uint flags, uint id, string text);

            [DllImport("user32.dll")]
            public static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hWnd, IntPtr param);

            [DllImport("user32.dll")]
            public static extern bool DestroyMenu(IntPtr menu);

            [DllImport("user32.dll")]
            public static extern bool SetForegroundWindow(IntPtr hWnd);

            [DllImport("user32.dll")]
            public static extern bool GetCursorPos(out POINT point);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        }
    }
}


