using System.Globalization;

namespace Klikspoor.Core.Text;

public static class DateText
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>For example "Vandaag om 09.14 uur", "18 december" or "18 december 2024".</summary>
    public static string Describe(DateTimeOffset moment, DateTimeOffset now)
    {
        var (then, today) = (moment.LocalDateTime, now.LocalDateTime.Date);
        return then.Date == today ? $"Vandaag om {then.ToString("HH.mm", Dutch)} uur"
            : then.Date == today.AddDays(-1) ? $"Gisteren om {then.ToString("HH.mm", Dutch)} uur"
            : then.Year == today.Year ? then.ToString("d MMMM", Dutch)
            : Full(moment);
    }

    public static string Full(DateTimeOffset moment) => moment.LocalDateTime.ToString("d MMMM yyyy", Dutch);
}
