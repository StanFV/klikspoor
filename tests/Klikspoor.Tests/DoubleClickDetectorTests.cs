using Klikspoor.Capture;
using Klikspoor.Core.Model;

namespace Klikspoor.Tests;

public class DoubleClickDetectorTests
{
    private readonly DoubleClickDetector detector = new(maximumTime: 500, width: 4, height: 4);

    [Theory]
    [InlineData(500, 2, 2, true)]
    [InlineData(501, 0, 0, false)]
    [InlineData(100, 3, 0, false)]
    [InlineData(100, 0, -3, false)]
    public void FollowsTheTimeAndDistanceSettings(uint time, int dx, int dy, bool expected)
    {
        Assert.False(detector.IsSecondClick(Click(1000)));
        Assert.Equal(expected, detector.IsSecondClick(Click(1000 + time, dx, dy)));
    }

    [Fact]
    public void AnotherButtonIsNotADoubleClick()
    {
        detector.IsSecondClick(Click(1000));

        Assert.False(detector.IsSecondClick(Click(1100, button: ClickButton.Right)));
    }

    [Fact]
    public void AThirdClickStartsANewSequence()
    {
        Assert.Equal([false, true, false, true], new uint[] { 0, 100, 200, 300 }.Select(t => detector.IsSecondClick(Click(t))));
    }

    [Fact]
    public void WorksWhenTheTickCountWrapsAround()
    {
        detector.IsSecondClick(Click(uint.MaxValue - 50));

        Assert.True(detector.IsSecondClick(Click(50)));
    }

    private static MouseClick Click(uint time, int dx = 0, int dy = 0, ClickButton button = ClickButton.Left) =>
        new(new PixelPoint(-300 + dx, 40 + dy), button, time);
}
