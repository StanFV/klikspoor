using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Klikspoor.Core.Storage;

namespace Klikspoor.App.ViewModels;

public enum LibraryOrder
{
    Modified,
    Title,
}

/// <summary>The guides on the start screen.</summary>
public sealed partial class LibraryViewModel(GuideStore store) : ObservableObject
{
    private IReadOnlyList<GuideCard> all = [];

    [ObservableProperty]
    private string search = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OrderText))]
    private LibraryOrder order;

    [ObservableProperty]
    private GuideCard? selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(HasGuides), nameof(HasNoResults))]
    private bool isLoaded;

    /// <summary>Raised with a message for the user.</summary>
    public event Action<string>? Failed;

    /// <summary>Raised after the shown guides changed.</summary>
    public event Action? Shown;

    public ObservableCollection<GuideCard> Guides { get; } = [];

    public string OrderText => Order == LibraryOrder.Modified ? "Laatst gewijzigd" : "Titel A tot Z";

    public bool IsEmpty => IsLoaded && all.Count == 0;

    public bool HasGuides => all.Count > 0;

    public bool HasNoResults => HasGuides && Guides.Count == 0;

    partial void OnSearchChanged(string value) => ShowGuides();

    partial void OnOrderChanged(LibraryOrder value) => ShowGuides();

    public async Task RefreshAsync(Guid? select = null)
    {
        try
        {
            var summaries = await Task.Run(store.List);
            // An unchanged guide keeps its card and so its thumbnail, but the word "Vandaag" may be out of date.
            var known = all.ToDictionary(c => c.Summary.Id);
            all = summaries.Select(s => known.TryGetValue(s.Id, out var card) && card.Summary.ModifiedAt == s.ModifiedAt
                && card.DateText == new GuideCard(s, store).DateText ? card : new GuideCard(s, store)).ToList();
            ShowGuides(select);
            IsLoaded = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Failed?.Invoke("De handleidingen kunnen niet worden gelezen. Heb je toegang tot de map?");
        }
    }

    public Task RenameAsync(GuideCard card, string title) => ChangeAsync(
        () => store.Rename(card.Summary.Id, title), card.Summary.Id, "De nieuwe naam kan niet worden opgeslagen. Is de schijf vol?");

    public async Task DuplicateAsync(GuideCard card)
    {
        Guid? copy = null;
        await ChangeAsync(() => copy = store.Duplicate(card.Summary.Id), null, "Deze handleiding kan niet worden gedupliceerd. Is de schijf vol?");
        if (copy is not null)
        {
            Selected = Guides.FirstOrDefault(c => c.Summary.Id == copy);
        }
    }

    public Task DeleteAsync(GuideCard card)
    {
        var index = Guides.IndexOf(card);
        var next = Guides.ElementAtOrDefault(index + 1) ?? Guides.ElementAtOrDefault(index - 1);
        return ChangeAsync(
            () => store.MoveToRecycleBin(card.Summary.Id), next?.Summary.Id,
            "Deze handleiding kan niet naar de prullenbak. Is een afbeelding nog open in een ander programma?");
    }

    private async Task ChangeAsync(Action change, Guid? select, string message)
    {
        try
        {
            await Task.Run(change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or JsonException or InvalidDataException)
        {
            Failed?.Invoke(message);
        }

        await RefreshAsync(select);
    }

    private void ShowGuides(Guid? select = null)
    {
        var id = select ?? Selected?.Summary.Id;
        var found = all.Where(c => c.Summary.Matches(Search));
        var wanted = (Order == LibraryOrder.Title
            ? found.OrderBy(c => c.Summary.Title, StringComparer.CurrentCultureIgnoreCase)
            : found.OrderByDescending(c => c.Summary.ModifiedAt)).ToList();
        if (!wanted.SequenceEqual(Guides))
        {
            Guides.Clear();
            wanted.ForEach(Guides.Add);
        }

        Selected = Guides.FirstOrDefault(c => c.Summary.Id == id);
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasGuides));
        OnPropertyChanged(nameof(HasNoResults));
        Shown?.Invoke();
    }
}
