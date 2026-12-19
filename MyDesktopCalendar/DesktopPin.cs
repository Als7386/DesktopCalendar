using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MyDesktopCalendar
{
    /// <summary>
    /// 창을 항상 다른 창들 뒤(바탕화면 위)에 둔다.
    /// Win+D로 바탕화면이 앞으로 나오면, 그동안만 달력을 그 위로 올린다.
    /// </summary>
    public sealed class DesktopPin : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly IntPtr _hook;
        private readonly WinEventProc _callback; // GC에 수거되지 않도록 보관
        private readonly DispatcherTimer _check;
        private bool _raised;

        public DesktopPin(Window window)
        {
            _hwnd = new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);

            // Alt+Tab 목록에서 숨김
            SetWindowLong(_hwnd, GWL_EXSTYLE, GetWindowLong(_hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
            Place(HWND_BOTTOM);

            // 창 순서가 정리된 뒤에 확인하도록 조금 늦춘다
            _check = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _check.Tick += (_, _) => { _check.Stop(); Update(); };

            _callback = (_, _, _, _, _, _, _) => { _check.Stop(); _check.Start(); };
            _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        }

        private void Update()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == _hwnd) return;

            if (IsDesktop(foreground))
            {
                if (!_raised && IsDesktopAboveUs())
                {
                    _raised = true;
                    Place(HWND_TOPMOST);
                }
            }
            else if (_raised)
            {
                GetWindowThreadProcessId(foreground, out uint pid);
                if (pid == Environment.ProcessId) return; // 달력의 메뉴나 대화상자
                Place(HWND_NOTOPMOST);
                _raised = false;
                Place(HWND_BOTTOM);
            }
        }

        private bool IsDesktopAboveUs()
        {
            for (IntPtr h = GetWindow(_hwnd, GW_HWNDPREV); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDPREV))
                if (IsWindowVisible(h) && IsDesktop(h)) return true;
            return false;
        }

        private static bool IsDesktop(IntPtr hwnd)
        {
            var name = new StringBuilder(64);
            GetClassName(hwnd, name, name.Capacity);
            return name.ToString() is "Progman" or "WorkerW";
        }

        private void Place(IntPtr after) =>
            SetWindowPos(_hwnd, after, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 클릭해도 다른 창 앞으로 나오지 않게 순서를 맨 아래로 고정
            if (msg == WM_WINDOWPOSCHANGING && !_raised)
            {
                var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
                if ((pos.flags & SWP_NOZORDER) == 0)
                {
                    pos.hwndInsertAfter = HWND_BOTTOM;
                    Marshal.StructureToPtr(pos, lParam, false);
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            _check.Stop();
            UnhookWinEvent(_hook);
        }

        private static readonly IntPtr HWND_BOTTOM = new(1);
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new(-2);
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
        private const int WM_WINDOWPOSCHANGING = 0x46;
        private const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;
        private const uint GW_HWNDPREV = 3, EVENT_SYSTEM_FOREGROUND = 3, WINEVENT_OUTOFCONTEXT = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd, hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time);

        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    }
}
