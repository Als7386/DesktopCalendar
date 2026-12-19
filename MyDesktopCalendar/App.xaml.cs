using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;

namespace MyDesktopCalendar
{
    public partial class App : Application
    {
        private Mutex? _singleInstance;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // --data <폴더> : 데이터 폴더를 따로 지정 (테스트 / 휴대용 실행)
            int i = Array.IndexOf(e.Args, "--data");
            string folder = i >= 0 && i + 1 < e.Args.Length
                ? Path.GetFullPath(e.Args[i + 1])
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyDesktopCalendar");

            // 같은 데이터 폴더를 쓰는 달력은 하나만 실행
            string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToLowerInvariant())));
            _singleInstance = new Mutex(true, "MyDesktopCalendar-" + id, out bool isFirst);
            if (!isFirst)
            {
                Shutdown();
                return;
            }

            try
            {
                new MainWindow(new Storage(folder)).Show();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show("달력 데이터를 열 수 없습니다.\n\n" + ex.Message, "바탕화면 달력",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }
    }
}
