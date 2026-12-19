using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MyDesktopCalendar
{
    // 연도 / 월 선택
    public partial class MainWindow
    {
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
    }
}
