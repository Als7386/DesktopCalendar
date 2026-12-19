using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MyDesktopCalendar
{
    // 설정 메뉴
    public partial class MainWindow
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "MyDesktopCalendar";

        private void BtnMenu_Click(object sender, RoutedEventArgs e)
        {
            var settings = _storage.Settings;
            var menu = new ContextMenu { PlacementTarget = BtnMenu };

            var themes = new MenuItem { Header = "테마" };
            foreach (var theme in Theme.All)
                themes.Items.Add(Item(theme.Name, () =>
                {
                    settings.Theme = theme.Id;
                    ApplySettings();
                    UpdateCalendar();
                    SaveSettings();
                }, theme == Theme.Find(settings.Theme)));
            menu.Items.Add(themes);

            var opacity = new MenuItem { Header = "배경 투명도" };
            foreach (int transparency in new[] { 0, 15, 25, 40, 60, 80 })
            {
                double value = (100 - transparency) / 100.0;
                opacity.Items.Add(Item(transparency == 0 ? "불투명" : $"{transparency}%", () =>
                {
                    settings.Opacity = value;
                    ApplySettings();
                    SaveSettings();
                }, Math.Abs(settings.Opacity - value) < 0.01));
            }
            menu.Items.Add(opacity);
            menu.Items.Add(Item("위치와 크기 잠금", () =>
            {
                settings.Locked = !settings.Locked;
                ApplySettings();
                SaveSettings();
            }, settings.Locked));
            menu.Items.Add(Item("Windows 시작 시 자동 실행", ToggleAutoStart, IsAutoStart()));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("종료", Close));
            menu.IsOpen = true;
        }

        private static MenuItem Item(string header, Action action, bool isChecked = false)
        {
            var item = new MenuItem { Header = header, IsChecked = isChecked };
            item.Click += (_, _) => action();
            return item;
        }

        private static string AutoStartCommand => $"\"{Environment.ProcessPath}\"";

        private static bool IsAutoStart()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(key?.GetValue(RunName) as string, AutoStartCommand, StringComparison.OrdinalIgnoreCase);
        }

        private void ToggleAutoStart()
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (IsAutoStart()) key.DeleteValue(RunName, false);
                else key.SetValue(RunName, AutoStartCommand);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                ShowError("자동 실행 설정을 바꾸지 못했습니다.", ex);
            }
        }

        private void ShowError(string message, Exception ex) =>
            MessageBox.Show(this, message + "\n\n" + ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
