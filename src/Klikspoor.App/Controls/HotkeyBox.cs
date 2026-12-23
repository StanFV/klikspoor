using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Klikspoor.Core.Model;

namespace Klikspoor.App.Controls;

/// <summary>Shows a hotkey and takes over the next combination that is pressed. Backspace or Delete clears it.</summary>
public sealed class HotkeyBox : TextBox
{
    public static readonly DependencyProperty HotkeyProperty = DependencyProperty.Register(
        nameof(Hotkey), typeof(Hotkey), typeof(HotkeyBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((HotkeyBox)d).ShowHotkey()));

    public HotkeyBox()
    {
        IsReadOnly = true;
        IsUndoEnabled = false;
        ContextMenu = null;
        SetResourceReference(StyleProperty, "Veld");
        ShowHotkey();
    }

    public Hotkey? Hotkey
    {
        get => (Hotkey?)GetValue(HotkeyProperty);
        set => SetValue(HotkeyProperty, value);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        if (key == Key.Tab || (key == Key.F4 && modifiers == ModifierKeys.Alt))
        {
            base.OnPreviewKeyDown(e);
            return;
        }

        e.Handled = true;
        if (modifiers == ModifierKeys.None && key is (Key.Back or Key.Delete))
        {
            Hotkey = null;
            return;
        }

        var pressed = new Hotkey(
            modifiers.HasFlag(ModifierKeys.Control), modifiers.HasFlag(ModifierKeys.Alt), modifiers.HasFlag(ModifierKeys.Shift),
            KeyInterop.VirtualKeyFromKey(key));
        if (pressed.IsValid)
        {
            Hotkey = pressed;
        }
    }

    private void ShowHotkey() => Text = Hotkey?.ToString() ?? "Geen";
}
