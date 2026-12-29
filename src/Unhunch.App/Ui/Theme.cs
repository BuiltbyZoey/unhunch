using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Unhunch.App;

/// <summary>
/// Plainly's colours ("Ink &amp; Cobalt"), copied from Plainly's src/design/tokens.ts. Follows the light or
/// dark setting in Windows. A future theme is just one more column here.
/// </summary>
internal static class Theme
{
    //                                   name              light      dark
    private static readonly (string Name, string Light, string Dark)[] Colours =
    [
        ("Background",    "#FFFFFF", "#000000"),
        ("Surface",       "#F5F5F7", "#121214"),
        ("SurfaceSunken", "#EBEBEF", "#1E1E22"),
        ("Border",        "#E3E3E8", "#2A2A2F"),
        ("Text",          "#111113", "#F2F2F4"),
        ("TextSecondary", "#5C5C66", "#A6A6AF"),
        ("Primary",       "#111113", "#FFFFFF"),
        ("PrimaryTint",   "#E4E4E9", "#26262B"),
        ("OnPrimary",     "#FFFFFF", "#000000"),
        ("Accent",        "#2F55D4", "#7F9CFF"),
        ("AccentTint",    "#E6ECFC", "#151A2E"),
        ("Good",          "#0E9F3C", "#35E06F"),
        ("Danger",        "#B42318", "#FF8A80"),
        ("DangerTint",    "#FDE4E1", "#3A1513"),
        // Not from Plainly. Popups float over other apps, so they use a lifted surface instead of pure
        // white or black, and switch tracks need 3:1 contrast to be seen when off.
        ("Popup",         "#FFFFFF", "#121214"),
        ("SwitchOff",     "#8C8C96", "#75757E"),
    ];

    public static bool Dark { get; private set; }

    public static void Apply()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        Dark = key?.GetValue("AppsUseLightTheme") is 0;
        foreach (var (name, light, dark) in Colours)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark ? dark : light));
            brush.Freeze();
            Application.Current.Resources[name] = brush;
        }
        foreach (Window w in Application.Current.Windows) Frame(w);
        try { Native.SetPreferredAppMode(1); Native.FlushMenuThemes(); }   // lets the tray menu go dark too
        catch (EntryPointNotFoundException) { }                            // older Windows: the menu stays light
    }

    /// <summary>Matches the window's edge and title bar to the theme, with rounded corners on Windows 11.</summary>
    public static void Frame(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = Dark ? 1 : 0, round = 2;
        Native.DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
        Native.DwmSetWindowAttribute(hwnd, 33, ref round, 4);
        if (w is MainWindow)
        {
            var caption = Dark ? 0x000000 : 0xFFFFFF;
            Native.DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
        }
    }
}
