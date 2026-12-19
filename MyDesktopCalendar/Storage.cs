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

            bool firstRun = !File.Exists(_memoPath);
            _memos = Read<SortedDictionary<string, string>>(_memoPath);
            Settings = Read<AppSettings>(_settingsPath);

            // 처음 실행할 때 실행 파일 옆에 이전 버전의 data.txt가 있으면 가져온다
            string legacy = Path.Combine(AppContext.BaseDirectory, "data.txt");
            if (firstRun && File.Exists(legacy)) ImportLegacy(legacy);
        }

        private static string Key(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public string GetMemo(DateTime date) => _memos.GetValueOrDefault(Key(date), "");

        public void SetMemo(DateTime date, string text)
        {
            var next = new SortedDictionary<string, string>(_memos);
            text = Normalize(text);
            if (text.Length == 0) next.Remove(Key(date));
            else next[Key(date)] = text;
            Commit(next);
        }

        public void SaveSettings() => Write(_settingsPath, Settings);

        /// <summary>이전 버전의 data.txt(날짜|내용)를 합친다. 가져온 날짜 수를 돌려준다.</summary>
        public int ImportLegacy(string path)
        {
            var imported = new Dictionary<string, string>();
            string? current = null;
            foreach (string line in File.ReadAllLines(path))
            {
                var parts = line.Split('|', 2);
                if (parts.Length == 2 && DateTime.TryParseExact(parts[0], "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                {
                    current = parts[0];
                    imported[current] = parts[1];
                }
                else if (current != null)
                {
                    // 이전 버전은 여러 줄 메모의 둘째 줄부터를 별도의 줄로 잘못 저장했다
                    imported[current] += line;
                }
            }

            var next = new SortedDictionary<string, string>(_memos);
            int count = 0;
            foreach (var (key, raw) in imported)
            {
                string text = Normalize(raw.Replace("\\n", "\n"));
                string existing = next.GetValueOrDefault(key, "");
                if (text.Length == 0 || existing.Contains(text)) continue;
                next[key] = existing.Length == 0 ? text : existing + "\n" + text;
                count++;
            }
            if (count > 0) Commit(next);
            return count;
        }

        private static string Normalize(string text) =>
            text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();

        // 파일 저장이 성공한 다음에만 메모리의 내용을 바꾼다
        private void Commit(SortedDictionary<string, string> next)
        {
            Write(_memoPath, next);
            _memos = next;
        }

        private static T Read<T>(string path) where T : new()
        {
            if (!File.Exists(path)) return new T();
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? new T();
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
