using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;
using Klikspoor.Core.Text;

namespace Klikspoor.App.ViewModels;

/// <summary>One guide on the start screen.</summary>
public sealed partial class GuideCard(GuideSummary summary, GuideStore store) : ObservableObject
{
    private const int ThumbnailHeight = 532;
    private bool isNear;

    [ObservableProperty]
    private ImageSource? thumbnail;

    /// <summary>The place of the click, from 0 to 1. Null when the first step shows no mark.</summary>
    [ObservableProperty]
    private Point? click;

    public GuideSummary Summary => summary;

    public string DateText { get; } = Core.Text.DateText.Describe(summary.ModifiedAt, DateTimeOffset.Now);

    public string StepsText => summary.StepCount == 1 ? "1 stap" : $"{summary.StepCount} stappen";

    public string MenuName => $"Meer acties voor {summary.Title}";

    /// <summary>The name that a screen reader reads.</summary>
    public override string ToString() => $"{summary.Title}, {DateText}, {StepsText}";

    /// <summary>Only cards near the visible part keep an image, so a long list does not fill the memory.</summary>
    public async void SetNear(bool value)
    {
        if (isNear == value)
        {
            return;
        }

        isNear = value;
        if (!value)
        {
            Thumbnail = null;
            return;
        }

        if (summary.FirstStep is not { } step)
        {
            return;
        }

        try
        {
            var (image, place) = await Task.Run(() =>
            {
                var original = StepRenderer.LoadImage(store.GetImagePath(summary.Id, step.ImageFileName));
                var marker = StepShapes.GetMarker(step, new PixelSize(original.PixelWidth, original.PixelHeight));
                Point? centre = marker is { IsVisible: true }
                    ? new Point((double)marker.Centre.X / original.PixelWidth, (double)marker.Centre.Y / original.PixelHeight)
                    : null;
                return (StepRenderer.RenderPlain(original, step, ThumbnailHeight), centre);
            });
            if (isNear)
            {
                Click = place;
                Thumbnail = image;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            // The card then simply has no picture.
        }
    }
}
