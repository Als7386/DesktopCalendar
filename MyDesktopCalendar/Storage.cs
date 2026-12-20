using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MyDesktopCalendar
{
    public class AppSettings
    {
        public double? Left { get; set; }
        public double? Top { get; set; }
        public double Width { get; set; } = 1100;
        public double Height { get; set; } = 700;
        public double Opacity { get; set; } = 0.75;
        public bool Locked { get; set; }
        public string Theme { get; set; } = "black";
    }

    /// <summary>메모와 설정을 JSON 파일로 저장한다.</summary>
    public class Storage
    {
        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // 한글을 그대로 저장
        };

        private readonly string _memoPath;
        private readonly string _settingsPath;
        private SortedDictionary<string, string> _memos;

        public AppSettings Settings { get; }

        public Storage(string folder)
        {
            Directory.CreateDirectory(folder);
            _memoPath = Path.Combine(folder, "memos.json");
            _settingsPath = Path.Combine(folder, "settings.json");

            _memos = Read<SortedDictionary<string, string>>(_memoPath);
            Settings = Read<AppSettings>(_settingsPath);
        }

        private static string Key(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public string GetMemo(DateTime date) => _memos.GetValueOrDefault(Key(date)) ?? "";

        public void SetMemo(DateTime date, string text)
        {
            var next = new SortedDictionary<string, string>(_memos);
            text = Normalize(text);
            if (text.Length == 0) next.Remove(Key(date));
            else next[Key(date)] = text;
            Commit(next);
        }

        /// <summary>메모 파일을 다시 읽는다. 형식이 잘못됐으면 JsonException을 던지고 기존 메모를 유지한다.</summary>
        public void ReloadMemos() => _memos = Parse<SortedDictionary<string, string>>(_memoPath);

        public void SaveSettings() => Write(_settingsPath, Settings);

        private static string Normalize(string text) =>
            text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();

        // 파일 저장이 성공한 다음에만 메모리의 내용을 바꾼다
        private void Commit(SortedDictionary<string, string> next)
        {
            Write(_memoPath, next);
            _memos = next;
        }

        private static T Parse<T>(string path) where T : new() =>
            File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? new T() : new T();

        private static T Read<T>(string path) where T : new()
        {
            try
            {
                return Parse<T>(path);
            }
            catch (JsonException)
            {
                // 손상된 파일은 덮어쓰지 않고 따로 보관
                File.Move(path, $"{path}.broken-{DateTime.Now:yyyyMMddHHmmss}", true);
                return new T();
            }
        }

        // 임시 파일에 쓴 뒤 바꿔치기해서, 저장 도중 꺼져도 기존 파일이 남게 한다
        private static void Write<T>(string path, T value)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Json));
            File.Move(temp, path, true);
        }
    }
}
