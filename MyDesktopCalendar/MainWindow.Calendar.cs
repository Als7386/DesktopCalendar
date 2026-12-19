using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MyDesktopCalendar
{
    // 달력 그리기와 달 이동
    public partial class MainWindow
    {
        private const int MinYear = 1900, MaxYear = 2199;
        private const double MemoLineHeight = 20;
        private const double DateLineHeight = 28;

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
    }
}
