using System.Globalization;

namespace MyDesktopCalendar
{
    /// <summary>
    /// 대한민국 공휴일 계산 (음력 명절과 대체공휴일 포함).
    /// 선거일과 임시공휴일은 규칙으로 계산할 수 없어 포함하지 않는다.
    /// </summary>
    public static class Holidays
    {
        // 대체공휴일이 생기는 조건
        private enum Substitute { None, SundayOnly, Weekend }

        private static readonly KoreanLunisolarCalendar Lunar = new();
        private static readonly Dictionary<int, Dictionary<DateTime, string>> Cache = new();

        public static string? Get(DateTime date)
        {
            if (!Cache.TryGetValue(date.Year, out var year))
                Cache[date.Year] = year = Build(date.Year);
            return year.GetValueOrDefault(date.Date);
        }

        private static Dictionary<DateTime, string> Build(int year)
        {
            var list = new List<(DateTime Date, string Name, Substitute Rule)>();

            Solar(1, 1, "신정", int.MaxValue);
            Solar(3, 1, "삼일절", 2022);
            if (year >= 2026) Solar(5, 1, "노동절", 2026);
            Solar(5, 5, "어린이날", 2014);
            Solar(6, 6, "현충일", int.MaxValue);
            if (year <= 2007 || year >= 2026) Solar(7, 17, "제헌절", 2026);
            Solar(8, 15, "광복절", 2021);
            Solar(10, 3, "개천절", 2021);
            if (year <= 1990 || year >= 2013) Solar(10, 9, "한글날", 2021);
            Solar(12, 25, "성탄절", 2023);

            if (FromLunar(year, 1, 1) is DateTime seollal) Feast(seollal, "설날");
            if (FromLunar(year, 4, 8) is DateTime buddha)
                list.Add((buddha, "부처님오신날", year >= 2023 ? Substitute.Weekend : Substitute.None));
            if (FromLunar(year, 8, 15) is DateTime chuseok) Feast(chuseok, "추석");

            var groups = list.GroupBy(h => h.Date).OrderBy(g => g.Key).ToList();
            var result = groups.ToDictionary(g => g.Key, g => string.Join("·", g.Select(h => h.Name)));

            // 주말이나 다른 공휴일과 겹치면, 그 뒤 첫 번째 평일이 대체공휴일
            foreach (var g in groups)
            {
                bool needed = g.Any(h => h.Rule != Substitute.None &&
                    (g.Count() > 1 ||
                     g.Key.DayOfWeek == DayOfWeek.Sunday ||
                     (h.Rule == Substitute.Weekend && g.Key.DayOfWeek == DayOfWeek.Saturday)));
                if (!needed) continue;

                var d = g.Key.AddDays(1);
                while (result.ContainsKey(d) || d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    d = d.AddDays(1);
                result[d] = "대체공휴일";
            }
            return result;

            void Solar(int month, int day, string name, int substituteSince) =>
                list.Add((new DateTime(year, month, day), name,
                    year >= substituteSince ? Substitute.Weekend : Substitute.None));

            void Feast(DateTime day, string name)
            {
                var rule = year >= 2014 ? Substitute.SundayOnly : Substitute.None;
                list.Add((day.AddDays(-1), name + " 연휴", rule));
                list.Add((day, name, rule));
                list.Add((day.AddDays(1), name + " 연휴", rule));
            }
        }

        private static DateTime? FromLunar(int year, int month, int day)
        {
            // 지원 범위(음력 2050년까지)를 벗어나면 음력 공휴일은 생략
            if (year <= Lunar.MinSupportedDateTime.Year || year >= Lunar.MaxSupportedDateTime.Year)
                return null;
            int leap = Lunar.GetLeapMonth(year); // 윤달이 끼면 그 뒤의 달 번호가 하나씩 밀린다
            if (leap > 0 && month >= leap) month++;
            return Lunar.ToDateTime(year, month, day, 0, 0, 0, 0);
        }
    }
}
