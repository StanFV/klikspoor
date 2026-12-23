using System.ComponentModel;
using System.Runtime.InteropServices;
using Klikspoor.Core.Model;
using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

/// <param name="Pixels">Rows from top to bottom, four bytes per pixel in the order blue, green, red, unused.</param>
/// <param name="Area">The captured area on the virtual desktop in physical pixels.</param>
/// <param name="Scale">The scaling of the screen, where 1 means 100%.</param>
public sealed record CapturedImage(byte[] Pixels, PixelRect Area, string? WindowTitle = null, double Scale = 1)
{
    public int Stride => Area.Width * 4;
}

public interface IScreenCapturer
{
    /// <summary>Captures the place that was clicked.</summary>
    CapturedImage CaptureClick(PixelPoint desktopPoint);

    /// <summary>Captures what the user is looking at now, without a click.</summary>
    CapturedImage CaptureCurrent();
}

/// <summary>
/// Copies a part of the desktop. The bitmap is reused between clicks: allocating it first
/// would give the page time to change. Not safe for simultaneous calls.
/// </summary>
public sealed class ScreenCapturer(CaptureMode mode) : IScreenCapturer, IDisposable
{
    private Surface? surface;

    public CapturedImage CaptureClick(PixelPoint desktopPoint) =>
        Capture(CaptureTarget.ForClick(mode, desktopPoint));

    public CapturedImage CaptureCurrent() => Capture(CaptureTarget.ForCurrent(mode));

    /// <summary>Allocates the bitmap, so the first click is as fast as the next ones.</summary>
    public void Prepare() => CaptureCurrent();

    public void Dispose()
    {
        surface?.Dispose();
        surface = null;
    }

    private CapturedImage Capture(CaptureTarget captureTarget)
    {
        var area = captureTarget.Area;
        var target = GetSurface(area.Width, area.Height);
        var screen = GetDC(0);
        try
        {
            if (!BitBlt(target.DeviceContext, 0, 0, area.Width, area.Height, screen, area.X, area.Y, SRCCOPY))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
        finally
        {
            ReleaseDC(0, screen);
        }

        GdiFlush();
        var stride = area.Width * 4;
        var pixels = GC.AllocateUninitializedArray<byte>(stride * area.Height);
        for (var row = 0; row < area.Height; row++)
        {
            Marshal.Copy(target.Bits + (nint)row * target.Width * 4, pixels, row * stride, stride);
        }

        return new CapturedImage(pixels, area, captureTarget.WindowTitle, captureTarget.Scale);
    }

    /// <summary>The surface only grows, so switching between screens or windows stays fast.</summary>
    private Surface GetSurface(int width, int height)
    {
        if (surface is null || surface.Width < width || surface.Height < height)
        {
            var newWidth = Math.Max(width, surface?.Width ?? 0);
            var newHeight = Math.Max(height, surface?.Height ?? 0);
            Dispose();
            surface = new Surface(newWidth, newHeight);
        }

        return surface;
    }

    private sealed class Surface : IDisposable
    {
        private readonly nint bitmap;
        private readonly nint original;

        public Surface(int width, int height)
        {
            Width = width;
            Height = height;
            DeviceContext = CreateCompatibleDC(0);
            var header = new BITMAPINFOHEADER
            {
                Size = Marshal.SizeOf<BITMAPINFOHEADER>(),
                Width = width,
                Height = -height, // Negative means that the first row is the top row.
                Planes = 1,
                BitCount = 32,
            };
            bitmap = CreateDIBSection(DeviceContext, ref header, 0, out var bits, 0, 0);
            if (bitmap == 0)
            {
                var error = Marshal.GetLastPInvokeError();
                DeleteDC(DeviceContext);
                throw new Win32Exception(error);
            }

            Bits = bits;
            original = SelectObject(DeviceContext, bitmap);
        }

        public int Width { get; }

        public int Height { get; }

        public nint DeviceContext { get; }

        public nint Bits { get; }

        public void Dispose()
        {
            SelectObject(DeviceContext, original);
            DeleteObject(bitmap);
            DeleteDC(DeviceContext);
        }
    }
}
