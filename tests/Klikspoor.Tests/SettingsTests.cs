using System.IO;
using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;

namespace Klikspoor.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void ReadsBackSavedSettings()
    {
        var store = new SettingsStore(Path.Combine(folder.Path, "settings.json"));
        var settings = new AppSettings
        {
            CaptureMode = CaptureMode.ActiveWindow,
            PauseHotkey = null,
            BarPosition = new PixelPoint(-1400, 900),
            IsBarCompact = true,
            StartStopHotkey = new Hotkey(true, true, false, 'K'),
        };

        store.Save(settings);

        Assert.Equal(settings, store.Load());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ kapot")]
    public void AMissingOrDamagedFileGivesTheDefaults(string? content)
    {
        var path = Path.Combine(folder.Path, "settings.json");
        if (content is not null)
        {
            File.WriteAllText(path, content);
        }

        Assert.Equal(new AppSettings(), new SettingsStore(path).Load());
    }

    [Theory]
    [InlineData(true, false, true, 0x78, true, "Ctrl + Shift + F9")]
    [InlineData(false, true, false, 'K', true, "Alt + K")]
    [InlineData(false, false, true, 'K', false, "Shift + K")]
    [InlineData(true, false, false, 0xBC, false, "Ctrl + ")]
    public void HotkeysNeedCtrlOrAltAndAKnownKey(bool control, bool alt, bool shift, int key, bool valid, string text)
    {
        var hotkey = new Hotkey(control, alt, shift, key);

        Assert.Equal(valid, hotkey.IsValid);
        Assert.Equal(text, hotkey.ToString());
    }
}
