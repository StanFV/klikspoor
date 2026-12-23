using System.IO;
using System.Text.Json;
using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;

namespace Klikspoor.Tests;

public sealed class GuideStoreTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly GuideStore store;

    public GuideStoreTests() => store = new GuideStore(folder.Path);

    public void Dispose() => folder.Dispose();

    [Fact]
    public void ReadsBackEverythingItSaved()
    {
        var guide = new Guide { Title = "Één \"test\"", Introduction = "Inleiding" };
        guide.Steps.Add(new Step
        {
            Order = 1,
            Title = "Klik",
            ImageFileName = "a.png",
            ClickPosition = new PixelPoint(12, 34),
            Button = ClickButton.Right,
            ZoomFrame = new PixelRect(1, 2, 3, 4),
            Annotations = { new Annotation { Type = AnnotationType.Blur, Position = new PixelPoint(5, 6), Size = new PixelSize(7, 8) } },
        });

        store.Save(guide);

        Assert.Equal(JsonSerializer.Serialize(guide), JsonSerializer.Serialize(store.Load(guide.Id)));
    }

    [Fact]
    public void AFailedWriteKeepsTheOriginalAndLeavesNoTemporaryFile()
    {
        var id = Guid.NewGuid();
        store.SaveImage(id, "a.png", s => s.WriteByte(1));

        Assert.Throws<IOException>(() => store.SaveImage(id, "a.png", s =>
        {
            s.WriteByte(2);
            throw new IOException();
        }));

        Assert.Equal([1], File.ReadAllBytes(store.GetImagePath(id, "a.png")));
        Assert.Single(Directory.GetFiles(store.GetFolder(id)));
    }

    [Fact]
    public void RefusesANewerSchema()
    {
        var guide = new Guide { SchemaVersion = Guide.CurrentSchemaVersion + 1 };
        store.Save(guide);

        Assert.Throws<InvalidDataException>(() => store.Load(guide.Id));
    }

    [Fact]
    public void AnImageNameCannotLeaveTheGuideFolder()
    {
        var id = Guid.NewGuid();

        Assert.Equal(Path.Combine(store.GetFolder(id), "x.png"), store.GetImagePath(id, @"..\..\x.png"));
    }

    [Fact]
    public void AddedStepsMoveWithTheirImages()
    {
        var target = new Guide();
        store.Save(target);
        var recording = new Guide { Steps = { new Step { ImageFileName = "a.png" } } };
        store.SaveImage(recording.Id, "a.png", s => s.WriteByte(7));
        store.Save(recording);

        Assert.Single(store.TakeSteps(recording, target.Id));

        Assert.Equal([7], File.ReadAllBytes(store.GetImagePath(target.Id, "a.png")));
        Assert.False(Directory.Exists(store.GetFolder(recording.Id)));
    }

    [Fact]
    public void AFailedMoveKeepsTheRecording()
    {
        var recording = new Guide { Steps = { new Step { ImageFileName = "a.png" }, new Step { ImageFileName = "ontbreekt.png" } } };
        store.SaveImage(recording.Id, "a.png", s => s.WriteByte(7));
        store.Save(recording);

        Assert.ThrowsAny<IOException>(() => store.TakeSteps(recording, Guid.NewGuid()));

        Assert.Equal(2, store.Load(recording.Id).Steps.Count);
        Assert.True(File.Exists(store.GetImagePath(recording.Id, "a.png")));
    }

    [Fact]
    public void ADuplicateHasItsOwnImages()
    {
        var guide = new Guide { Title = "Factuur", Steps = { new Step { ImageFileName = "a.png" } } };
        store.SaveImage(guide.Id, "a.png", s => s.WriteByte(1));
        store.Save(guide);

        var copy = store.Load(store.Duplicate(guide.Id));
        store.SaveImage(copy.Id, "a.png", s => s.WriteByte(2));

        Assert.Equal("Factuur (kopie)", copy.Title);
        Assert.Equal([1], File.ReadAllBytes(store.GetImagePath(guide.Id, "a.png")));
        Assert.Equal(2, store.List().Count);
    }

    [Fact]
    public void AFailedDuplicateLeavesNothingBehind()
    {
        var guide = new Guide { Steps = { new Step { ImageFileName = "ontbreekt.png" } } };
        store.Save(guide);

        Assert.ThrowsAny<IOException>(() => store.Duplicate(guide.Id));
        Assert.Single(Directory.GetDirectories(folder.Path));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("FACTUUR", true)]
    [InlineData("opslaan factuur", true)]
    [InlineData("creeren", true)]
    [InlineData("factuur mail", false)]
    public void SearchesTitlesAndSteps(string search, bool expected)
    {
        store.Save(new Guide { Title = "Factuur creëren", Steps = { new Step { Title = "Klik op \"Opslaan\"" } } });

        Assert.Equal(expected, store.List().Single().Matches(search));
    }

    [Fact]
    public void SkipsADamagedGuideInTheList()
    {
        store.Save(new Guide { Title = "Goed" });
        var damaged = Directory.CreateDirectory(Path.Combine(folder.Path, Guid.NewGuid().ToString()));
        File.WriteAllText(Path.Combine(damaged.FullName, "guide.json"), "{ kapot");

        Assert.Equal("Goed", store.List().Single().Title);
    }
}
