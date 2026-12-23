using Klikspoor.Core.Text;

namespace Klikspoor.Tests;

public class DateTextTests
{
    private static readonly DateTimeOffset Now = Local(2026, 1, 1, 0, 5);

    [Fact]
    public void DescribesTodayAndYesterdayWithATime()
    {
        Assert.Equal("Vandaag om 00.01 uur", DateText.Describe(Local(2026, 1, 1, 0, 1), Now));
        Assert.Equal("Gisteren om 23.59 uur", DateText.Describe(Local(2025, 12, 31, 23, 59), Now));
    }

    [Fact]
    public void OnlyNamesTheYearWhenItDiffers()
    {
        Assert.Equal("30 december 2025", DateText.Describe(Local(2025, 12, 30, 9, 0), Now));
        Assert.Equal("3 maart", DateText.Describe(Local(2026, 3, 3, 9, 0), Local(2026, 5, 1, 9, 0)));
    }

    private static DateTimeOffset Local(int year, int month, int day, int hour, int minute) =>
        new(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Local));
}
