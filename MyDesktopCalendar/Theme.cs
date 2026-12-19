using System.Windows.Media;

namespace MyDesktopCalendar
{
    /// <summary>색 테마. Panel은 달력 배경, Dialog와 Input은 편집 창, Accent는 오늘 표시와 강조 버튼.</summary>
    public record Theme(string Id, string Name, Color Panel, Color Dialog, Color Input, Color Accent)
    {
        public static readonly Theme[] All =
        {
            Create("black", "검은색", "#14161C", "#23262F", "#14161C", "#3B6FD4"),
            Create("blue", "파란색", "#12305E", "#1B3F78", "#0E2548", "#2F7BEA"),
            Create("green", "초록색", "#12402C", "#1B5239", "#0C2D1F", "#248A55"),
            Create("purple", "보라색", "#3A1F5C", "#4A2B73", "#2A1544", "#8A55E0"),
        };

        public static Theme Find(string id) => All.FirstOrDefault(t => t.Id == id) ?? All[0];

        private static Theme Create(string id, string name, string panel, string dialog, string input, string accent) =>
            new(id, name, Parse(panel), Parse(dialog), Parse(input), Parse(accent));

        private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);
    }
}
