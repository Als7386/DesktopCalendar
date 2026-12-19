using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MyDesktopCalendar
{
    public partial class MainWindow : Window
    {
        private const string WeekdayNames = "일월화수목금토";

        private static readonly Brush SundayBrush = Frozen("#FF8A8A");
        private static readonly Brush SaturdayBrush = Frozen("#8AB8FF");
        private static readonly Brush WeekdayBrush = Frozen("#F2F2F2");
        private static readonly Brush CellBrush = Frozen("#0DFFFFFF");
        private static readonly Brush CellHoverBrush = Frozen("#2BFFFFFF");
        private static readonly Brush MemoBrush = Frozen("#40FFD36B");
        private static readonly Brush MemoTextBrush = Frozen("#FFF0C8");

        private readonly Storage _storage;
        private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(20) };
        private readonly DispatcherTimer _saveDelay = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly TrayIcon _tray;
        private DesktopPin? _pin;
        private Brush _accentBrush = Brushes.Transparent;    // 테마에 따라 ApplySettings에서 정해진다
        private Brush _todayCellBrush = Brushes.Transparent;
        private DateTime _today = DateTime.Today;
        private DateTime _month = FirstOfMonth(DateTime.Today);
        private DateTime _editing;

        public MainWindow(Storage storage)
        {
            _storage = storage;
            InitializeComponent();

            RestorePlacement();
            ApplySettings();
            BuildWeekHeader();
            UpdateCalendar();

            SourceInitialized += (_, _) => _pin = new DesktopPin(this);
            LocationChanged += (_, _) => QueuePlacementSave();
            SizeChanged += (_, _) => QueuePlacementSave();
            StateChanged += (_, _) => { if (WindowState != WindowState.Normal) WindowState = WindowState.Normal; };
            Closing += Window_Closing;

            _saveDelay.Tick += (_, _) => SavePlacement();
            _clock.Tick += (_, _) => CheckDateChange();
            _clock.Start();
            _tray = new TrayIcon(this);
        }

        private static Brush Frozen(string color) => Frozen((Color)ColorConverter.ConvertFromString(color));

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static DateTime FirstOfMonth(DateTime d) => new(d.Year, d.Month, 1);

        private void RestorePlacement()
        {
            var s = _storage.Settings;
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

            Width = Math.Clamp(s.Width, MinWidth, Math.Max(MinWidth, screen.Width));
            Height = Math.Clamp(s.Height, MinHeight, Math.Max(MinHeight, screen.Height));

            // 모니터 구성이 바뀌어 화면 밖이 되면 기본 위치(오른쪽 위)로
            if (s.Left is double left && s.Top is double top &&
                left + Width > screen.Left + 100 && left < screen.Right - 100 &&
                top >= screen.Top - 20 && top < screen.Bottom - 60)
            {
                Left = left;
                Top = top;
            }
            else
            {
                var area = SystemParameters.WorkArea;
                Width = Math.Max(MinWidth, Math.Min(Width, area.Width - 60));
                Height = Math.Max(MinHeight, Math.Min(Height, area.Height - 60));
                Left = area.Right - Width - 30;
                Top = area.Top + 30;
            }
        }

        private void ApplySettings()
        {
            var theme = Theme.Find(_storage.Settings.Theme);
            PanelBrush.Color = theme.Panel;
            Resources["DialogBrush"] = Frozen(theme.Dialog);
            Resources["InputBrush"] = Frozen(theme.Input);
            Resources["AccentBrush"] = _accentBrush = Frozen(theme.Accent);
            _todayCellBrush = Frozen(Color.FromArgb(0x50, theme.Accent.R, theme.Accent.G, theme.Accent.B));

            PanelBrush.Opacity = Math.Clamp(_storage.Settings.Opacity, 0.2, 1);
            ResizeMode = _storage.Settings.Locked ? ResizeMode.NoResize : ResizeMode.CanResize;
        }

        private void QueuePlacementSave()
        {
            _saveDelay.Stop();
            _saveDelay.Start();
        }

        private void SavePlacement()
        {
            _saveDelay.Stop();
            if (WindowState == WindowState.Normal)
            {
                var s = _storage.Settings;
                (s.Left, s.Top, s.Width, s.Height) = (Left, Top, ActualWidth, ActualHeight);
            }
            SaveSettings();
        }

        private void SaveSettings()
        {
            try { _storage.SaveSettings(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 위치 저장 실패는 사용을 막을 일이 아니므로 다음 저장 때 다시 시도
            }
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            // 편집 중이던 메모를 저장하지 못하면 닫지 않는다
            if (MemoPopup.Visibility == Visibility.Visible && !SaveMemo(MemoInput.Text))
            {
                e.Cancel = true;
                return;
            }
            SavePlacement();
            _pin?.Dispose();
            _tray.Dispose();
        }

        private void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_storage.Settings.Locked && e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void BtnHide_Click(object sender, RoutedEventArgs e) => Hide();
    }
}
