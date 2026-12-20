using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace MyDesktopCalendar
{
    // 메모 편집
    public partial class MainWindow
    {
        // 달력 밖에서 고친 memos.json을 다시 읽는다
        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _storage.ReloadMemos();
                UpdateCalendar();
            }
            catch (JsonException ex)
            {
                ShowError("memos.json의 형식이 잘못되어 읽지 못했습니다. 기존 메모를 그대로 표시합니다.\n" +
                    "파일을 고친 뒤 다시 새로고침하세요. 그 전에 달력에서 메모를 저장하면 파일이 덮어써집니다.", ex);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ShowError("메모 파일을 읽지 못했습니다.", ex);
            }
        }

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
