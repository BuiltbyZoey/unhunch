using System.Windows.Input;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>The one shortcut that works anywhere in Windows.</summary>
internal sealed class Hotkey(IntPtr window)
{
    public bool Working { get; private set; }

    /// <summary>Returns null if it worked, otherwise what went wrong in plain words.</summary>
    public string? Register(HotkeySettings keys)
    {
        Release();
        Working = Native.RegisterHotKey(window, 1, (uint)keys.Modifiers | 0x4000, (uint)keys.Key);
        return Working ? null : $"Another app already uses {Name(keys)}, so it can't start a break. Choose different keys.";
    }

    public void Release()
    {
        Native.UnregisterHotKey(window, 1);
        Working = false;
    }

    public static string Name(HotkeySettings keys)
    {
        var parts = new List<string>();
        if ((keys.Modifiers & 2) != 0) parts.Add("Ctrl");
        if ((keys.Modifiers & 1) != 0) parts.Add("Alt");
        if ((keys.Modifiers & 4) != 0) parts.Add("Shift");
        if ((keys.Modifiers & 8) != 0) parts.Add("Win");
        var key = KeyInterop.KeyFromVirtualKey(keys.Key);
        parts.Add(key is >= Key.D0 and <= Key.D9 ? key.ToString()[1..] : key.ToString());
        return string.Join("+", parts);
    }
}
