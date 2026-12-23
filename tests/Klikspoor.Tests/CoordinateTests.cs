using Klikspoor.Core.Model;

namespace Klikspoor.Tests;

public class CoordinateTests
{
    [Theory]
    [InlineData(0, 0, 100, 200, 100, 200)]
    [InlineData(2304, 0, 2304, 0, 0, 0)]
    [InlineData(-1920, -200, -1, -1, 1919, 199)]
    [InlineData(-1920, -200, -1920, -200, 0, 0)]
    public void ConvertsDesktopToImage(int left, int top, int x, int y, int expectedX, int expectedY)
    {
        var screen = new PixelRect(left, top, 1920, 1080);

        Assert.Equal(new PixelPoint(expectedX, expectedY), screen.ToRelative(new PixelPoint(x, y)));
    }

    [Fact]
    public void KeepsAPointInsideTheImage()
    {
        var screen = new PixelRect(0, 0, 1920, 1080);

        Assert.Equal(new PixelPoint(0, 1079), screen.ToRelative(new PixelPoint(-1, 1080)));
    }
}
