using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;

namespace Klikspoor.Tests;

public class GuideHistoryTests
{
    [Fact]
    public void UndoAndRedoRestoreTheGuide()
    {
        var history = new GuideHistory(new Guide { Title = "A" });
        history.Record();
        history.Current.Title = "B";
        history.Record();
        history.Current.Steps.Add(new Step { Title = "Klik" });

        history.Undo();
        Assert.Empty(history.Current.Steps);
        history.Undo();
        Assert.Equal("A", history.Current.Title);
        Assert.False(history.CanUndo);
        history.Redo();
        history.Redo();
        Assert.Equal("Klik", history.Current.Steps.Single().Title);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void TypingInOneFieldIsOneUndoStep()
    {
        var history = new GuideHistory(new Guide());
        foreach (var text in new[] { "K", "Kl", "Klik" })
        {
            history.Record("titel");
            history.Current.Title = text;
        }

        history.Record("inleiding");
        history.Current.Introduction = "x";

        history.Undo();
        Assert.Equal("Klik", history.Current.Title);
        history.Undo();
        Assert.Equal("", history.Current.Title);
    }

    [Fact]
    public void ANewChangeRemovesTheRedoSteps()
    {
        var history = new GuideHistory(new Guide());
        history.Record();
        history.Undo();
        history.Record();

        Assert.False(history.CanRedo);
    }
}
