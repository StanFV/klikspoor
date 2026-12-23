using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Klikspoor.Core.Model;

namespace Klikspoor.App.ViewModels;

public enum StopState
{
    Passed,
    Active,
    Ahead,
}

/// <summary>One step in the list on the left: a stop on the line.</summary>
public sealed partial class StepItem(Step step) : ObservableObject
{
    [ObservableProperty]
    private ImageSource? thumbnail;

    [ObservableProperty]
    private StopState state = StopState.Ahead;

    [ObservableProperty]
    private bool isFirst;

    [ObservableProperty]
    private bool isLast;

    [ObservableProperty]
    private bool isDropBefore;

    [ObservableProperty]
    private bool isDropAfter;

    public Step Step { get; private set; } = step;

    public int Number => Step.Order;

    public string Title => Step.Title;

    /// <summary>What the thumbnail shows, to see whether it is out of date.</summary>
    public string? RenderedState { get; set; }

    /// <summary>The name that a screen reader reads.</summary>
    public override string ToString() => $"Stap {Number}: {Title}";

    public void Update(Step newStep)
    {
        Step = newStep;
        OnPropertyChanged(nameof(Number));
        OnPropertyChanged(nameof(Title));
    }
}
