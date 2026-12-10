using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Windows' own color window (the one every program has: the full palette, hue and brightness, and the red, green and blue values), through
/// comdlg32's ChooseColor, so no extra package is needed. The ready colors of <see cref="TabColors.Palette"/> are put into its "custom colors"
/// squares, so they are one click away there too. Like the other common dialogs it always draws light.
/// </summary>
public static class ColorPicker
{
    [StructLayout(LayoutKind.Sequential)]
    private struct CHOOSECOLOR
    {
        public int lStructSize;
        public IntPtr hwndOwner, hInstance;
        public int rgbResult;
        public IntPtr lpCustColors;
        public int Flags;
        public IntPtr lCustData, lpfnHook, lpTemplateName;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Auto)]
    private static extern bool ChooseColor(ref CHOOSECOLOR lpcc);

    private const int CC_RGBINIT = 0x1, CC_FULLOPEN = 0x2;

    private static readonly int[] Custom = new int[16];   // the squares of the window; kept while the program runs

    private static int ToBgr(Color c) => c.R | (c.G << 8) | (c.B << 16);

    /// <summary>Shows the window with <paramref name="initial"/> chosen; the color picked, or null if the user canceled.</summary>
    public static Color? Pick(Window? owner, Color initial)
    {
        // The ready colors in the first squares (the rest keep what the user put there earlier in this run).
        for (int i = 0; i < Custom.Length; i++)
            if (TabColors.Parse(TabColors.Palette[10 + i]) is { } p) Custom[i] = ToBgr(p);   // the second row and the first six of the third

        var handle = GCHandle.Alloc(Custom, GCHandleType.Pinned);
        try
        {
            var cc = new CHOOSECOLOR
            {
                lStructSize = Marshal.SizeOf<CHOOSECOLOR>(),
                hwndOwner = owner != null ? new WindowInteropHelper(owner).Handle : IntPtr.Zero,
                rgbResult = ToBgr(initial),
                lpCustColors = handle.AddrOfPinnedObject(),
                Flags = CC_RGBINIT | CC_FULLOPEN,
            };
            if (!ChooseColor(ref cc)) return null;
            int v = cc.rgbResult;
            return Color.FromRgb((byte)(v & 0xFF), (byte)((v >> 8) & 0xFF), (byte)((v >> 16) & 0xFF));
        }
        finally { handle.Free(); }
    }
}
