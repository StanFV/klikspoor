using Klikspoor.Core.Model;
using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

/// <summary>Registers hotkeys with Windows. This needs no keyboard hook, so no other keys are ever seen.</summary>
public sealed class HotkeyManager(nint window) : IDisposable
{
    public const int WindowMessage = 0x0312; // WM_HOTKEY

    private readonly HashSet<int> registered = [];

    /// <returns>False when another program or action already uses the combination.</returns>
    public bool Register(int id, Hotkey hotkey)
    {
        Unregister(id);
        var modifiers = MOD_NOREPEAT
            | (hotkey.Control ? MOD_CONTROL : 0) | (hotkey.Alt ? MOD_ALT : 0) | (hotkey.Shift ? MOD_SHIFT : 0);
        return RegisterHotKey(window, id, modifiers, (uint)hotkey.VirtualKey) && registered.Add(id);
    }

    public void Unregister(int id)
    {
        if (registered.Remove(id))
        {
            UnregisterHotKey(window, id);
        }
    }

    public void Dispose()
    {
        foreach (var id in registered.ToList())
        {
            Unregister(id);
        }
    }
}
