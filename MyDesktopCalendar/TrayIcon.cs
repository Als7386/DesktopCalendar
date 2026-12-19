using System.Windows;
using Forms = System.Windows.Forms;

namespace MyDesktopCalendar
{
    /// <summary>작업 표시줄 알림 영역의 아이콘. 클릭하면 달력을 보이거나 숨기고, 우클릭 메뉴에서 종료한다.</summary>
    public sealed class TrayIcon : IDisposable
    {
        private readonly Forms.NotifyIcon _icon;

        public TrayIcon(Window window)
        {
            void Toggle()
            {
                if (window.IsVisible) window.Hide();
                else window.Show();
            }

            var menu = new Forms.ContextMenuStrip();
            var toggle = menu.Items.Add("", null, (_, _) => Toggle());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("종료", null, (_, _) => window.Close());
            menu.Opening += (_, _) => toggle.Text = window.IsVisible ? "달력 숨기기" : "달력 보이기";

            using var stream = Application.GetResourceStream(
                new Uri("/MyDesktopCalendar;component/calendar.ico", UriKind.Relative)).Stream;
            _icon = new Forms.NotifyIcon
            {
                Icon = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize),
                Text = window.Title,
                ContextMenuStrip = menu,
                Visible = true
            };
            _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Toggle(); };
        }

        public void Dispose()
        {
            _icon.Visible = false; // 종료한 뒤 아이콘이 남아 있지 않게
            _icon.ContextMenuStrip?.Dispose();
            _icon.Dispose();
        }
    }
}
