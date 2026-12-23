using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;

namespace Klikspoor.Core.Editing;

/// <summary>Undo and redo with complete copies of the guide. The images are not part of it.</summary>
public sealed class GuideHistory(Guide guide)
{
    private const int MaximumCopies = 200;
    private static readonly TimeSpan MergeTime = TimeSpan.FromSeconds(1.5);

    private readonly LinkedList<string> undo = [];
    private readonly Stack<string> redo = [];
    private string? lastKey;
    private DateTime lastTime;

    public Guide Current { get; private set; } = guide;

    public bool CanUndo => undo.Count > 0;

    public bool CanRedo => redo.Count > 0;

    /// <summary>Call this before each change.</summary>
    /// <param name="mergeKey">Quick changes with the same key, such as typing in one field, become one undo step.</param>
    public void Record(string? mergeKey = null)
    {
        var now = DateTime.UtcNow;
        var merge = mergeKey is not null && mergeKey == lastKey && now - lastTime < MergeTime;
        lastKey = mergeKey;
        lastTime = now;
        redo.Clear();
        if (merge)
        {
            return;
        }

        undo.AddLast(JsonFile.ToText(Current));
        if (undo.Count > MaximumCopies)
        {
            undo.RemoveFirst();
        }
    }

    public void Undo()
    {
        if (undo.Last is { } last)
        {
            redo.Push(JsonFile.ToText(Current));
            undo.RemoveLast();
            Restore(last.Value);
        }
    }

    public void Redo()
    {
        if (redo.TryPop(out var next))
        {
            undo.AddLast(JsonFile.ToText(Current));
            Restore(next);
        }
    }

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
        lastKey = null;
    }

    public static Guide Copy(Guide guide) => JsonFile.FromText<Guide>(JsonFile.ToText(guide));

    public static Step Copy(Step step) => JsonFile.FromText<Step>(JsonFile.ToText(step));

    private void Restore(string text)
    {
        Current = JsonFile.FromText<Guide>(text);
        lastKey = null;
    }
}
