using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MyDesktopCalendar
{
    public partial class MainWindow : Window
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "MyDesktopCalendar";
        private const string WeekdayNames = "일월화수목금토";
        private const int MinYear = 1900, MaxYear = 2199;
        private const double MemoLineHeight = 20;
        private const double DateLineHeight = 28;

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
        }

        private static Brush Frozen(string color) => Frozen((Color)ColorConverter.ConvertFromString(color));

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static DateTime FirstOfMonth(DateTime d) => new(d.Year, d.Month, 1);

        // =========================================================
        // 창 위치 / 설정
        // =========================================================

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
            if (MemoPopup.IsVisible && !SaveMemo(MemoInput.Text))
            {
                e.Cancel = true;
                return;
            }
            SavePlacement();
            _pin?.Dispose();
        }

        private void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_storage.Settings.Locked && e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        // =========================================================
        // 설정 메뉴
        // =========================================================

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
            menu.Items.Add(Item("이전 버전 메모 가져오기...", ImportLegacy));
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

        private void ImportLegacy()
        {
            var dialog = new OpenFileDialog
            {
                Title = "이전 버전의 data.txt 선택",
                Filter = "이전 버전 메모 (data.txt)|data.txt|텍스트 파일 (*.txt)|*.txt"
            };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                int count = _storage.ImportLegacy(dialog.FileName);
                UpdateCalendar();
                MessageBox.Show(this, count > 0 ? $"{count}일의 메모를 가져왔습니다." : "새로 가져올 메모가 없습니다.", Title);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ShowError("메모를 가져오지 못했습니다.", ex);
            }
        }

        private void ShowError(string message, Exception ex) =>
            MessageBox.Show(this, message + "\n\n" + ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);

        // =========================================================
        // 달력
        // =========================================================

        private void BtnPrev_Click(object sender, RoutedEventArgs e) => MoveMonth(-1);
        private void BtnNext_Click(object sender, RoutedEventArgs e) => MoveMonth(1);
        private void BtnToday_Click(object sender, RoutedEventArgs e) => ShowMonth(DateTime.Today);

        private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!MemoPopup.IsVisible) MoveMonth(e.Delta > 0 ? -1 : 1);
        }

        private void MoveMonth(int delta)
        {
            var next = _month.AddMonths(delta);
            if (next.Year is >= MinYear and <= MaxYear) ShowMonth(next);
        }

        private void ShowMonth(DateTime date)
        {
            _month = FirstOfMonth(date);
            UpdateCalendar();
        }

        // =========================================================
        // 연도 / 월 선택
        // =========================================================

        private void BtnYearMonth_Click(object sender, RoutedEventArgs e)
        {
            YearInput.Text = _month.Year.ToString();
            UpdateMonthButtons();
            BtnYearMonth.IsHitTestVisible = false; // 열린 상태에서 다시 누르면 닫히기만 하게
            MonthPicker.IsOpen = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                YearInput.Focus();
                YearInput.SelectAll();
            });
        }

        private void MonthPicker_Closed(object? sender, EventArgs e) => BtnYearMonth.IsHitTestVisible = true;

        // 입력한 연도가 범위 밖이면 null
        private int? PickedYear =>
            int.TryParse(YearInput.Text, out int year) && year is >= MinYear and <= MaxYear ? year : null;

        private void UpdateMonthButtons()
        {
            int? year = PickedYear;
            MonthGrid.Children.Clear();
            for (int m = 1; m <= 12; m++)
            {
                int month = m;
                var button = new Button
                {
                    Style = (Style)FindResource("FlatButton"),
                    Content = $"{month}월",
                    Margin = new Thickness(2),
                    Padding = new Thickness(0, 9, 0, 9),
                    IsEnabled = year != null,
                    Opacity = year != null ? 1 : 0.35
                };
                if (year == _month.Year && month == _month.Month) button.Background = _accentBrush;
                button.Click += (_, _) => PickMonth(month);
                MonthGrid.Children.Add(button);
            }
        }

        private void PickMonth(int month)
        {
            if (PickedYear is not int year) return;
            MonthPicker.IsOpen = false;
            ShowMonth(new DateTime(year, month, 1));
        }

        private void MovePickedYear(int delta) =>
            YearInput.Text = Math.Clamp((PickedYear ?? _month.Year) + delta, MinYear, MaxYear).ToString();

        private void BtnPrevYear_Click(object sender, RoutedEventArgs e) => MovePickedYear(-1);
        private void BtnNextYear_Click(object sender, RoutedEventArgs e) => MovePickedYear(1);
        private void YearInput_TextChanged(object sender, TextChangedEventArgs e) => UpdateMonthButtons();

        private void MonthPicker_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            MovePickedYear(e.Delta > 0 ? -1 : 1);
            e.Handled = true; // 뒤쪽 달력의 달이 같이 넘어가지 않게
        }

        private void MonthPicker_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                MonthPicker.IsOpen = false;
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && e.OriginalSource == YearInput)
            {
                PickMonth(_month.Month); // 연도만 입력하고 Enter: 같은 달로 이동
                e.Handled = true;
            }
        }

        // 자정이 지나면 오늘 표시를 옮긴다
        private void CheckDateChange()
        {
            if (_today == DateTime.Today) return;
            bool wasCurrentMonth = _month == FirstOfMonth(_today);
            _today = DateTime.Today;
            if (wasCurrentMonth) _month = FirstOfMonth(_today);
            UpdateCalendar();
        }

        private void CalendarGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // 칸 높이에 따라 보여줄 수 있는 메모 줄 수가 달라진다
            if (e.HeightChanged) UpdateCalendar();
        }

        private void BuildWeekHeader()
        {
            for (int i = 0; i < 7; i++)
                WeekHeader.Children.Add(new TextBlock
                {
                    Text = WeekdayNames[i].ToString(),
                    Foreground = i == 0 ? SundayBrush : i == 6 ? SaturdayBrush : WeekdayBrush,
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
        }

        private void UpdateCalendar()
        {
            TxtYearMonth.Text = $"{_month.Year}년 {_month.Month}월";
            CalendarGrid.Children.Clear();

            int visibleLines = Math.Max(1, (int)((CalendarGrid.ActualHeight / 6 - DateLineHeight - 8) / MemoLineHeight));
            DateTime first = _month.AddDays(-(int)_month.DayOfWeek);
            for (int i = 0; i < 42; i++)
                CalendarGrid.Children.Add(CreateDayCell(first.AddDays(i), visibleLines));
        }

        private Border CreateDayCell(DateTime date, int visibleLines)
        {
            string? holiday = Holidays.Get(date);
            string memo = _storage.GetMemo(date);
            bool isToday = date == _today;

            Brush dateBrush = holiday != null || date.DayOfWeek == DayOfWeek.Sunday ? SundayBrush
                : date.DayOfWeek == DayOfWeek.Saturday ? SaturdayBrush : WeekdayBrush;

            string[] lines = memo.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            int shown = lines.Length <= visibleLines ? lines.Length : visibleLines - 1;
            int hidden = lines.Length - shown;

            var number = new Border
            {
                MinWidth = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = isToday ? _accentBrush : null,
                Child = new TextBlock
                {
                    Text = date.Day.ToString(),
                    FontSize = 14,
                    FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = isToday ? Brushes.White : dateBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            var dateRow = new DockPanel { Height = DateLineHeight };
            dateRow.Children.Add(number);
            dateRow.Children.Add(new TextBlock
            {
                Text = holiday ?? "",
                FontSize = 11.5,
                Foreground = SundayBrush,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var content = new StackPanel();
            content.Children.Add(dateRow);
            foreach (string line in lines.Take(shown))
                content.Children.Add(new Border
                {
                    Background = MemoBrush,
                    CornerRadius = new CornerRadius(3),
                    Height = MemoLineHeight - 2,
                    Margin = new Thickness(0, 0, 0, 2),
                    Padding = new Thickness(5, 0, 5, 0),
                    Child = new TextBlock
                    {
                        Text = line,
                        FontSize = 12,
                        Foreground = MemoTextBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    }
                });
            if (hidden > 0)
                content.Children.Add(new TextBlock
                {
                    Text = shown == 0 ? $"메모 {hidden}개" : $"+{hidden}개 더",
                    FontSize = 11,
                    Foreground = MemoTextBrush,
                    Margin = new Thickness(5, 0, 0, 0)
                });

            Brush background = isToday ? _todayCellBrush : CellBrush;
            var cell = new Border
            {
                Background = background,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(2),
                Padding = new Thickness(4, 2, 4, 2),
                Opacity = date.Month == _month.Month ? 1 : 0.4,
                Cursor = Cursors.Hand,
                ClipToBounds = true,
                Child = content,
                ToolTip = memo.Length > 0 ? memo : null
            };
            cell.MouseEnter += (_, _) => cell.Background = CellHoverBrush;
            cell.MouseLeave += (_, _) => cell.Background = background;
            cell.MouseLeftButtonUp += (_, _) => OpenMemo(date);
            return cell;
        }

        // =========================================================
        // 메모 편집
        // =========================================================

        private void OpenMemo(DateTime date)
        {
            _editing = date;
            string memo = _storage.GetMemo(date);
            string? holiday = Holidays.Get(date);

            PopupDateText.Text = $"{date.Year}년 {date.Month}월 {date.Day}일 {WeekdayNames[(int)date.DayOfWeek]}요일";
            PopupHolidayText.Text = holiday;
            PopupHolidayText.Visibility = holiday == null ? Visibility.Collapsed : Visibility.Visible;
            BtnDelete.Visibility = memo.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            MemoInput.Text = memo;

            MemoPopup.Visibility = Visibility.Visible;
            MainArea.IsEnabled = false; // 편집 중에는 Tab으로 뒤쪽 버튼에 가지 않게
            Activate();
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                MemoInput.Focus();
                MemoInput.CaretIndex = MemoInput.Text.Length;
            });
        }

        private void CloseMemo()
        {
            MemoPopup.Visibility = Visibility.Collapsed;
            MainArea.IsEnabled = true;
        }

        private bool SaveMemo(string text)
        {
            try
            {
                _storage.SetMemo(_editing, text);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ShowError("메모를 저장하지 못했습니다.", ex); // 입력한 내용은 창에 그대로 남겨 둔다
                return false;
            }
            CloseMemo();
            UpdateCalendar();
            return true;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e) => SaveMemo(MemoInput.Text);
        private void BtnDelete_Click(object sender, RoutedEventArgs e) => SaveMemo("");
        private void BtnCancel_Click(object sender, RoutedEventArgs e) => CloseMemo();

        // 바깥을 클릭하면 쓰던 내용을 저장하고 닫는다
        private void PopupBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => SaveMemo(MemoInput.Text);

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!MemoPopup.IsVisible) return;
            if (e.Key == Key.Escape)
            {
                CloseMemo();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
            {
                SaveMemo(MemoInput.Text);
                e.Handled = true;
            }
        }
    }
}
