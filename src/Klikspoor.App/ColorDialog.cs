using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Klikspoor.App;

/// <summary>The colour window of Windows itself.</summary>
internal static class ColorDialog
{
    private const int StartWithColor = 1;
    private const int FullOpen = 2;

    // Windows remembers the 16 own colours of the user here.
    private static readonly int[] OwnColors = Enumerable.Repeat(0xFFFFFF, 16).ToArray();

    /// <summary>Null when the user cancels.</summary>
    public static Color? Ask(Window owner, Color start)
    {
        var pinned = GCHandle.Alloc(OwnColors, GCHandleType.Pinned);
        try
        {
            var data = new ChooseColorData
            {
                Size = Marshal.SizeOf<ChooseColorData>(),
                Owner = new WindowInteropHelper(owner).Handle,
                Result = start.R | start.G << 8 | start.B << 16,
                OwnColors = pinned.AddrOfPinnedObject(),
                Flags = StartWithColor | FullOpen,
            };
            return ChooseColor(ref data) ? Color.FromRgb((byte)data.Result, (byte)(data.Result >> 8), (byte)(data.Result >> 16)) : null;
        }
        finally
        {
            pinned.Free();
        }
    }

    [DllImport("comdlg32.dll", EntryPoint = "ChooseColorW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChooseColor(ref ChooseColorData data);

    [StructLayout(LayoutKind.Sequential)]
    private struct ChooseColorData
    {
        public int Size;
        public nint Owner;
        public nint Instance;
        public int Result;
        public nint OwnColors;
        public int Flags;
        public nint CustomData;
        public nint Hook;
        public nint TemplateName;
    }
}
