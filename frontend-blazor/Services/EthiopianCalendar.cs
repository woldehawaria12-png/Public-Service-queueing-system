namespace BusQueue.Client.Services;

public readonly record struct EcDate(int Year, int Month, int Day)
{
    public override string ToString() => $"{Day:00} {EthiopianCalendar.MonthName(Month)} {Year} ዓ.ም.";
}

public static class EthiopianCalendar
{
    public static readonly string[] MonthNames =
    {
        "መስከረም", "ጥቅምት", "ኅዳር", "ታኅሣሥ", "ጥር", "የካቲት",
        "መጋቢት", "ሚያዝያ", "ግንቦት", "ሰኔ", "ሐምሌ", "ነሐሴ", "ጳጉሜ"
    };

    public static string MonthName(int month) =>
        month >= 1 && month <= 13 ? MonthNames[month - 1] : $"ወርሃ {month}";

    public static bool IsGcLeap(int year) =>
        (year % 4 == 0 && year % 100 != 0) || year % 400 == 0;

    public static bool IsEcLeap(int year) => year % 4 == 3;

    // 1 Meskerem of EC year `ecYear` in the Gregorian calendar.
    // Falls on Sept 11, or Sept 12 when the following Gregorian year is a leap year (valid 1900-2091).
    public static DateTime NewYearGc(int ecYear)
    {
        var sept = new DateTime(ecYear + 7, 9, 11);
        return IsGcLeap(ecYear + 8) ? sept.AddDays(1) : sept;
    }

    public static EcDate ToEthiopian(DateTime gc)
    {
        var ecYear = gc.Month >= 9 ? gc.Year - 7 : gc.Year - 8;
        var ny = NewYearGc(ecYear);
        if (gc < ny) { ecYear--; ny = NewYearGc(ecYear); }

        var dayIndex = (gc - ny).Days;
        if (dayIndex < 0) { ecYear--; ny = NewYearGc(ecYear); dayIndex = (gc - ny).Days; }

        if (dayIndex < 360)
        {
            var month = dayIndex / 30 + 1;
            var day = dayIndex % 30 + 1;
            return new EcDate(ecYear, month, day);
        }
        return new EcDate(ecYear, 13, dayIndex - 360 + 1);
    }

    public static DateTime ToGregorian(int ecYear, int ecMonth, int ecDay)
    {
        var dayIndex = ecMonth <= 12
            ? (ecMonth - 1) * 30 + (ecDay - 1)
            : 360 + (ecDay - 1);
        return NewYearGc(ecYear).AddDays(dayIndex);
    }

    public static EcDate? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Trim().Split('-', ' ', '/');
        if (parts.Length < 3) return null;
        if (!int.TryParse(parts[0], out var y) || !int.TryParse(parts[1], out var m) || !int.TryParse(parts[2], out var d))
            return null;
        if (y < 1900 || y > 2200 || m < 1 || m > 13) return null;
        var maxDay = m == 13 ? (IsEcLeap(y) ? 6 : 5) : 30;
        if (d < 1 || d > maxDay) return null;
        return new EcDate(y, m, d);
    }

    public static string Format(DateTime? gc) =>
        gc.HasValue ? ToEthiopian(gc.Value.Date).ToString() : "—";

    public static string FormatDateOnly(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso)) return "—";
        return DateTime.TryParse(iso, out var d) ? ToEthiopian(d.Date).ToString() : iso;
    }
}
