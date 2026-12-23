using Klikspoor.Core.Model;

namespace Klikspoor.Capture;

/// <param name="Position">Physical pixels on the virtual desktop.</param>
/// <param name="Time">Windows tick count in milliseconds, which wraps around.</param>
public readonly record struct MouseClick(PixelPoint Position, ClickButton Button, uint Time);
