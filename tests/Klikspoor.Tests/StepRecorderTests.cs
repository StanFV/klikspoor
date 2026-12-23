using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using Klikspoor.Capture;
using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;

namespace Klikspoor.Tests;

public sealed class StepRecorderTests : IDisposable
{
    private static readonly PixelRect Screen = new(-200, -100, 200, 100);

    private readonly TemporaryFolder folder = new();
    private readonly GuideStore store;

    public StepRecorderTests() => store = new GuideStore(folder.Path);

    public void Dispose() => folder.Dispose();

    [Fact]
    public async Task EveryClickBecomesOneStepInTheRightOrder()
    {
        var recorder = Create(new FakeCapturer());
        for (var i = 0; i < 20; i++)
        {
            recorder.AddClick(new MouseClick(new PixelPoint(-200 + i * 5, -90), ClickButton.Left, (uint)i * 10));
        }

        await recorder.CompleteAsync();

        var guide = store.Load(recorder.Guide.Id);
        Assert.Equal(Enumerable.Range(1, 20), guide.Steps.Select(s => s.Order));
        Assert.All(guide.Steps, s => Assert.Equal(1.5, s.Scale));
        Assert.Equal(Enumerable.Range(0, 20).Select(i => (PixelPoint?)new PixelPoint(i * 5, 10)), guide.Steps.Select(s => s.ClickPosition));
        Assert.Equal(20, Directory.GetFiles(store.GetFolder(guide.Id), "*.png").Length);
    }

    [Fact]
    public async Task SavesTheExactPixels()
    {
        var recorder = Create(new FakeCapturer());
        recorder.AddClick(new MouseClick(new PixelPoint(-1, -1), ClickButton.Left, 0));
        await recorder.CompleteAsync();

        using var stream = File.OpenRead(store.GetImagePath(recorder.Guide.Id, recorder.Guide.Steps[0].ImageFileName));
        var image = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var pixel = new byte[4];
        image.CopyPixels(new System.Windows.Int32Rect(199, 99, 1, 1), pixel, 4, 0);

        Assert.Equal((200, 100), (image.PixelWidth, image.PixelHeight));
        Assert.Equal([10, 20, 30], pixel[..3]);
    }

    [Fact]
    public async Task MergesADoubleClickAndIgnoresOwnWindows()
    {
        var recorder = Create(new FakeCapturer(), isOwnWindow: p => p.X == -50);
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 0));
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 100));
        recorder.AddClick(new MouseClick(new PixelPoint(-50, -50), ClickButton.Left, 1000));
        await recorder.CompleteAsync();

        Assert.Single(recorder.Guide.Steps);
    }

    [Fact]
    public async Task AFailedScreenshotIsReportedAndTheNextClickStillWorks()
    {
        var failures = 0;
        var recorder = Create(new FakeCapturer { FailFirst = true });
        recorder.StepFailed += () => failures++;
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 0));
        recorder.AddClick(new MouseClick(new PixelPoint(-20, -50), ClickButton.Left, 1000));
        await recorder.CompleteAsync();

        Assert.Equal(1, failures);
        Assert.Single(recorder.Guide.Steps);
    }

    [Fact]
    public async Task ARecordingWithoutClicksLeavesNothingBehind()
    {
        await Create(new FakeCapturer()).CompleteAsync();

        Assert.Empty(Directory.GetFileSystemEntries(folder.Path));
    }

    [Fact]
    public async Task UsesTheElementNameAndBlursPasswordFields()
    {
        var finder = new FakeFinder(new ElementLookup(
            Task.FromResult<FoundElement?>(new FoundElement("Wachtwoord", ElementKind.Field)),
            Task.FromResult<IReadOnlyList<PixelRect>>([new PixelRect(-210, -60, 50, 20)])));
        var recorder = Create(new FakeCapturer(), finder: finder);
        recorder.AddClick(new MouseClick(new PixelPoint(-180, -50), ClickButton.Left, 0));
        await recorder.CompleteAsync();

        var step = store.Load(recorder.Guide.Id).Steps.Single();
        Assert.Equal("Klik in het veld \"Wachtwoord\"", step.Title);
        var blur = Assert.Single(step.Annotations);
        Assert.Equal((AnnotationType.Blur, new PixelPoint(0, 40), new PixelSize(40, 20)), (blur.Type, blur.Position, blur.Size));
    }

    [Fact]
    public async Task ADoubleClickChangesTheTitle()
    {
        var recorder = Create(new FakeCapturer());
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 0));
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 100));
        await recorder.CompleteAsync();

        Assert.Equal("Dubbelklik op de gemarkeerde plek", store.Load(recorder.Guide.Id).Steps.Single().Title);
    }

    [Fact]
    public async Task NothingIsRecordedDuringAPause()
    {
        var recorder = Create(new FakeCapturer());
        recorder.IsPaused = true;
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 0));
        recorder.AddScreenshot();
        recorder.IsPaused = false;
        recorder.AddClick(new MouseClick(new PixelPoint(-20, -50), ClickButton.Left, 5000));
        await recorder.CompleteAsync();

        Assert.Equal(new PixelPoint(180, 50), recorder.Guide.Steps.Single().ClickPosition);
    }

    [Fact]
    public async Task RemovesTheLastStepWithItsImage()
    {
        var recorder = Create(new FakeCapturer());
        recorder.AddClick(new MouseClick(new PixelPoint(-100, -50), ClickButton.Left, 0));
        recorder.AddScreenshot();
        recorder.RemoveLastStep();
        await recorder.CompleteAsync();

        var guide = store.Load(recorder.Guide.Id);
        Assert.NotNull(guide.Steps.Single().ClickPosition);
        Assert.Single(Directory.GetFiles(store.GetFolder(guide.Id), "*.png"));
    }

    [Fact]
    public async Task RemovingEveryStepLeavesNothingBehind()
    {
        var recorder = Create(new FakeCapturer());
        recorder.AddScreenshot();
        recorder.RemoveLastStep();
        recorder.RemoveLastStep();
        await recorder.CompleteAsync();
        store.DeleteIfEmpty(recorder.Guide);

        Assert.Empty(Directory.GetFileSystemEntries(folder.Path));
    }

    [Fact]
    public async Task AScreenshotHasNoClickPosition()
    {
        var recorder = Create(new FakeCapturer());
        recorder.AddScreenshot();
        await recorder.CompleteAsync();

        var step = recorder.Guide.Steps.Single();
        Assert.Null(step.ClickPosition);
        Assert.Equal("Bekijk het scherm", step.Title);
    }

    private StepRecorder Create(IScreenCapturer capturer, Func<PixelPoint, bool>? isOwnWindow = null, IElementFinder? finder = null) =>
        new(new Guide(), store, capturer, finder ?? new FakeFinder(ElementLookup.None),
            new DoubleClickDetector(500, 4, 4), isOwnWindow ?? (_ => false));

    private sealed class FakeFinder(ElementLookup result) : IElementFinder
    {
        public ElementLookup Find(PixelPoint? clickPosition) => result;
    }

    private sealed class FakeCapturer : IScreenCapturer
    {
        public bool FailFirst { get; set; }

        public CapturedImage CaptureClick(PixelPoint desktopPoint) => CaptureCurrent();

        public CapturedImage CaptureCurrent()
        {
            if (FailFirst)
            {
                FailFirst = false;
                throw new Win32Exception();
            }

            var pixels = new byte[Screen.Width * Screen.Height * 4];
            for (var i = 0; i < pixels.Length; i += 4)
            {
                (pixels[i], pixels[i + 1], pixels[i + 2]) = (10, 20, 30);
            }

            return new CapturedImage(pixels, Screen, Scale: 1.5);
        }
    }
}
