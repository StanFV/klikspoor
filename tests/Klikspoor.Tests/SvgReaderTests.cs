using System.IO;
using System.Text;
using System.Windows.Media;
using Klikspoor.Core.Rendering;

namespace Klikspoor.Tests;

public class SvgReaderTests
{
    private const string Open = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 155 53\">";

    [Fact]
    public void KeepsTheRatioOfTheViewBox()
    {
        var image = Read(Open + "<path d=\"M10 10h5v5z\"/></svg>");

        Assert.Equal(155, image.Width);
        Assert.Equal(53, image.Height);
    }

    [Theory]
    [InlineData("<path fill=\"#112233\" d=\"M0 0h5v5z\"/>")]
    [InlineData("<g fill=\"#112233\"><path d=\"M0 0h5v5z\"/></g>")]
    [InlineData("<style>.a,.b{fill:#112233;}</style><polygon class=\"b\" points=\"0,0 5,0 5,5\"/>")]
    [InlineData("<rect fill=\"red\" style=\"fill:#112233\" width=\"5\" height=\"5\"/>")]
    public void ReadsTheFillColour(string content)
    {
        var group = (DrawingGroup)Read(Open + content + "</svg>").Drawing;

        var shape = (GeometryDrawing)group.Children[1];
        Assert.Equal(Color.FromRgb(0x11, 0x22, 0x33), ((SolidColorBrush)shape.Brush).Color);
    }

    [Theory]
    [InlineData("<text>Logo</text>")]
    [InlineData("<g transform=\"scale(2)\"><path d=\"M0 0h5v5z\"/></g>")]
    [InlineData("<path fill=\"url(#a)\" d=\"M0 0h5v5z\"/>")]
    public void RefusesWhatItCannotDrawFaithfully(string content) =>
        Assert.Throws<NotSupportedException>(() => Read(Open + content + "</svg>"));

    private static DrawingImage Read(string svg) =>
        SvgReader.Load(new MemoryStream(Encoding.UTF8.GetBytes(svg)));
}
