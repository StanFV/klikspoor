using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using Klikspoor.Core.Model;
using Klikspoor.Core.Text;
using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

/// <param name="Area">The position on the virtual desktop.</param>
public sealed record FoundElement(string Name, ElementKind Kind, PixelRect? Area = null);

/// <summary>Both tasks finish within the time limit and never fail. No answer simply means null or an empty list.</summary>
/// <param name="PasswordAreas">Positions on the virtual desktop.</param>
public sealed record ElementLookup(Task<FoundElement?> Element, Task<IReadOnlyList<PixelRect>> PasswordAreas)
{
    public static ElementLookup None { get; } = new(
        Task.FromResult<FoundElement?>(null), Task.FromResult<IReadOnlyList<PixelRect>>([]));
}

public interface IElementFinder
{
    /// <summary>Returns at once and searches in the background.</summary>
    /// <param name="clickPosition">Null for a screenshot without a click.</param>
    ElementLookup Find(PixelPoint? clickPosition);
}

/// <summary>Asks UI Automation what was clicked. Programs may answer slowly or not at all.</summary>
public sealed class ElementFinder : IElementFinder
{
    private const int MaximumParents = 6;
    private const int MaximumRunning = 16;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan TimeLimit = TimeSpan.FromMilliseconds(500);

    private static readonly Dictionary<ControlType, ElementKind> Kinds = new()
    {
        [ControlType.Button] = ElementKind.Button,
        [ControlType.SplitButton] = ElementKind.Button,
        [ControlType.Hyperlink] = ElementKind.Link,
        [ControlType.Edit] = ElementKind.Field,
        [ControlType.CheckBox] = ElementKind.CheckBox,
        [ControlType.RadioButton] = ElementKind.RadioButton,
        [ControlType.ComboBox] = ElementKind.ComboBox,
        [ControlType.MenuItem] = ElementKind.MenuItem,
        [ControlType.TabItem] = ElementKind.Tab,
        [ControlType.ListItem] = ElementKind.ListItem,
        [ControlType.TreeItem] = ElementKind.ListItem,
        [ControlType.DataItem] = ElementKind.ListItem,
    };

    private int running;

    /// <summary>
    /// Browsers only build their accessibility information after the first question.
    /// Asking every open window once gives the first click a name too. The answers are not used.
    /// </summary>
    public void Prepare()
    {
        var windows = new List<nint>();
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var process);
            if (IsWindowVisible(window) && !IsIconic(window) && process != Environment.ProcessId)
            {
                windows.Add(window);
            }

            return true;
        }, 0);

        // Separate searches, so one program that hangs does not hold up the others.
        foreach (var window in windows.Take(MaximumRunning / 2))
        {
            _ = Run(() => FindPasswordAreas(window), []);
        }
    }

    public ElementLookup Find(PixelPoint? clickPosition)
    {
        var window = clickPosition is { } point
            ? GetAncestor(WindowFromPoint(new POINT { X = point.X, Y = point.Y }), GA_ROOT)
            : GetForegroundWindow();
        return new ElementLookup(
            clickPosition is { } click ? Run(() => FindElementWithRetry(click), null) : Task.FromResult<FoundElement?>(null),
            Run(() => FindPasswordAreas(window), []));
    }

    /// <summary>
    /// A browser may answer the first question about a place with only the page around it.
    /// The second try follows quickly, before the click can have changed the page.
    /// </summary>
    private static FoundElement? FindElementWithRetry(PixelPoint point)
    {
        if (FindElement(point) is { } element)
        {
            return element;
        }

        Thread.Sleep(RetryDelay);
        return FindElement(point);
    }

    private static FoundElement? FindElement(PixelPoint point)
    {
        var request = CreateRequest(
            AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.BoundingRectangleProperty);
        AutomationElement? element;
        using (request.Activate())
        {
            element = AutomationElement.FromPoint(new Point(point.X, point.Y));
        }

        // A click often lands on the text or icon inside a button, so look for the control around it.
        FoundElement? text = null;
        for (var i = 0; i <= MaximumParents && element is not null; i++)
        {
            var name = StepText.CleanName(element.Cached.Name);
            var type = element.Cached.ControlType;
            if (type is not null && Kinds.TryGetValue(type, out var kind))
            {
                return (name ?? text?.Name) is { } label ? new FoundElement(label, kind, ToArea(element.Cached.BoundingRectangle)) : null;
            }

            if (type == ControlType.Window || type == ControlType.Document)
            {
                break;
            }

            if (text is null && name is not null && (type == ControlType.Text || type == ControlType.Image))
            {
                text = new FoundElement(name, ElementKind.Other, ToArea(element.Cached.BoundingRectangle));
            }

            element = TreeWalker.ControlViewWalker.GetParent(element, request);
        }

        return text;
    }

    private static IReadOnlyList<PixelRect> FindPasswordAreas(nint window)
    {
        if (window == 0)
        {
            return [];
        }

        using (CreateRequest(AutomationElement.BoundingRectangleProperty).Activate())
        {
            return AutomationElement.FromHandle(window)
                .FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsPasswordProperty, true))
                .Cast<AutomationElement>()
                .Select(e => ToArea(e.Cached.BoundingRectangle))
                .OfType<PixelRect>()
                .ToList();
        }
    }

    private static PixelRect? ToArea(Rect rect) => rect.IsEmpty || rect.Width < 1 || rect.Height < 1
        ? null
        : PixelRect.FromEdges((int)Math.Floor(rect.Left), (int)Math.Floor(rect.Top), (int)Math.Ceiling(rect.Right), (int)Math.Ceiling(rect.Bottom));

    private static CacheRequest CreateRequest(params AutomationProperty[] properties)
    {
        var request = new CacheRequest();
        foreach (var property in properties)
        {
            request.Add(property);
        }

        return request;
    }

    private async Task<T> Run<T>(Func<T> search, T fallback)
    {
        // A program that hangs keeps its search waiting, so limit how many can pile up.
        if (Interlocked.Increment(ref running) > MaximumRunning)
        {
            Interlocked.Decrement(ref running);
            return fallback;
        }

        try
        {
            return await Task.Factory.StartNew(() =>
            {
                try
                {
                    return search();
                }
                catch (Exception ex) when (ex is ElementNotAvailableException or COMException or InvalidOperationException
                    or ArgumentException or TimeoutException or UnauthorizedAccessException)
                {
                    return fallback;
                }
                finally
                {
                    Interlocked.Decrement(ref running);
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).WaitAsync(TimeLimit).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return fallback;
        }
    }
}
