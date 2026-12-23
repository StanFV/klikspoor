using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;
using Klikspoor.Core.Model;

namespace Klikspoor.Core.Storage;

/// <param name="SearchText">Everything the user can search for.</param>
/// <param name="FirstStep">For the thumbnail. Null when the guide has no steps.</param>
public sealed record GuideSummary(Guid Id, string Title, DateTimeOffset ModifiedAt, int StepCount, string SearchText, Step? FirstStep)
{
    /// <summary>The name that a screen reader reads.</summary>
    public override string ToString() => Title;

    /// <summary>All words must occur, in any order. Ignores capitals and accents.</summary>
    public bool Matches(string search) => search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(SearchText, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
}

/// <summary>Stores each guide as a folder with guide.json and the original PNG files.</summary>
public sealed class GuideStore(string rootFolder)
{
    private const string GuideFileName = "guide.json";

    public string GetFolder(Guid guideId) => Path.Combine(rootFolder, guideId.ToString());

    public string GetImagePath(Guid guideId, string fileName) => Path.Combine(GetFolder(guideId), Path.GetFileName(fileName));

    public void Save(Guide guide)
    {
        guide.ModifiedAt = DateTimeOffset.Now;
        JsonFile.Write(GetGuidePath(guide.Id), guide);
    }

    public Guide Load(Guid guideId)
    {
        var guide = JsonFile.Read<Guide>(GetGuidePath(guideId));
        return guide.SchemaVersion <= Guide.CurrentSchemaVersion
            ? guide
            : throw new InvalidDataException("Deze handleiding is gemaakt met een nieuwere versie van Klikspoor.");
    }

    public void SaveImage(Guid guideId, string fileName, Action<Stream> write) =>
        SafeFile.Write(GetImagePath(guideId, fileName), write);

    public void CopyImage(Guid guideId, string sourceName, string targetName) =>
        SaveImage(guideId, targetName, target =>
        {
            using var source = File.OpenRead(GetImagePath(guideId, sourceName));
            source.CopyTo(target);
        });

    /// <summary>Returns the last changed guide first. Skips folders that cannot be read.</summary>
    public IReadOnlyList<GuideSummary> List()
    {
        var summaries = new List<GuideSummary>();
        if (!Directory.Exists(rootFolder))
        {
            return summaries;
        }

        foreach (var folder in Directory.EnumerateDirectories(rootFolder))
        {
            if (!Guid.TryParse(Path.GetFileName(folder), out var id))
            {
                continue;
            }

            try
            {
                var guide = Load(id);
                summaries.Add(new GuideSummary(
                    id, guide.Title, guide.ModifiedAt, guide.Steps.Count,
                    string.Join('\n', guide.Steps.Select(s => s.Title).Prepend(guide.Introduction).Prepend(guide.Title)),
                    guide.Steps.FirstOrDefault()));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                // A damaged guide must not block the others.
            }
        }

        return summaries.OrderByDescending(s => s.ModifiedAt).ToList();
    }

    /// <summary>
    /// Moves the steps of a recording into another guide. First copies every image, so a failure loses nothing:
    /// the recording then simply stays a guide of its own.
    /// </summary>
    public IReadOnlyList<Step> TakeSteps(Guide recording, Guid targetId)
    {
        foreach (var step in recording.Steps)
        {
            SafeFile.Write(GetImagePath(targetId, step.ImageFileName), target =>
            {
                using var source = File.OpenRead(GetImagePath(recording.Id, step.ImageFileName));
                source.CopyTo(target);
            });
        }

        var steps = recording.Steps.ToList();
        try
        {
            foreach (var step in steps)
            {
                DeleteImage(recording.Id, step.ImageFileName);
            }

            recording.Steps.Clear();
            DeleteIfEmpty(recording);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The steps are safe in the other guide. A remaining copy does no harm.
        }

        return steps;
    }

    public void DeleteImage(Guid guideId, string fileName) => File.Delete(GetImagePath(guideId, fileName));

    public void Rename(Guid guideId, string title)
    {
        var guide = Load(guideId);
        guide.Title = title;
        Save(guide);
    }

    /// <summary>Makes an independent copy, including its own images.</summary>
    public Guid Duplicate(Guid guideId)
    {
        var guide = Load(guideId);
        var copyId = Guid.NewGuid();
        try
        {
            foreach (var name in guide.Steps.Select(s => s.ImageFileName).Distinct())
            {
                SafeFile.Write(GetImagePath(copyId, name), target =>
                {
                    using var source = File.OpenRead(GetImagePath(guideId, name));
                    source.CopyTo(target);
                });
            }

            guide.Id = copyId;
            guide.Title += " (kopie)";
            guide.CreatedAt = DateTimeOffset.Now;
            Save(guide);
            return copyId;
        }
        catch
        {
            // Only removes the unfinished copy from this call.
            if (Directory.Exists(GetFolder(copyId)))
            {
                Directory.Delete(GetFolder(copyId), recursive: true);
            }

            throw;
        }
    }

    public void MoveToRecycleBin(Guid guideId) => FileSystem.DeleteDirectory(
        GetFolder(guideId), UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);

    /// <summary>Removes the folder of a recording without steps. A folder that still holds other files stays.</summary>
    public void DeleteIfEmpty(Guide guide)
    {
        var folder = GetFolder(guide.Id);
        if (guide.Steps.Count > 0 || !Directory.Exists(folder)
            || Directory.EnumerateFileSystemEntries(folder).Any(f => Path.GetFileName(f) != GuideFileName))
        {
            return;
        }

        File.Delete(GetGuidePath(guide.Id));
        Directory.Delete(folder);
    }

    private string GetGuidePath(Guid guideId) => Path.Combine(GetFolder(guideId), GuideFileName);
}
