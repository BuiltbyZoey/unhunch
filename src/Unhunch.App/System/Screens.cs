using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Unhunch.Core;

namespace Unhunch.App;

internal enum Spot { Centre, BottomRight }

/// <summary>Puts windows where the user last left them, and never off the edge of a screen.</summary>
internal static class Screens
{
    public static List<Native.RECT> All()
    {
        var list = new List<Native.RECT>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr _, ref Native.RECT r, IntPtr _) => { list.Add(r); return true; }, IntPtr.Zero);
        return list;
    }

    private static Native.RECT WorkArea(IntPtr monitor)
    {
        var info = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
        Native.GetMonitorInfo(monitor, ref info);
        return info.rcWork;
    }

    public static void Place(Window window, WindowPlace? saved, Spot spot)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        IntPtr monitor;
        if (saved is not null)
        {
            var r = new Native.RECT { Left = saved.X, Top = saved.Y, Right = saved.X + 80, Bottom = saved.Y + 40 };
            monitor = Native.MonitorFromRect(ref r, 2);
        }
        else
        {
            // First time: the screen the mouse is on is the one being looked at.
            Native.GetCursorPos(out var mouse);
            monitor = Native.MonitorFromPoint(mouse, 2);
        }
        var area = WorkArea(monitor);
        // Move to the right screen first, because that can change the window's size.
        Native.GetWindowRect(hwnd, out var size);
        if (size.Left < area.Left || size.Left >= area.Right || size.Top < area.Top || size.Top >= area.Bottom)
            Native.SetWindowPos(hwnd, IntPtr.Zero, area.Left + 20, area.Top + 20, 0, 0, 0x1 | 0x4 | 0x10);
        Native.GetWindowRect(hwnd, out size);

        int x, y;
        if (saved is not null) (x, y) = (saved.X, saved.Y);
        else if (spot == Spot.BottomRight) (x, y) = (area.Right - size.Width - 16, area.Bottom - size.Height - 16);
        else (x, y) = (area.Left + (area.Width - size.Width) / 2, area.Top + (area.Height - size.Height) / 2);
        x = Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - size.Width));
        y = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
        Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x1 | 0x4 | 0x10);
    }

    /// <summary>Where the window is now, or null if it has just closed.</summary>
    public static WindowPlace? Read(Window window)
    {
        if (!Native.GetWindowRect(new WindowInteropHelper(window).Handle, out var r)) return null;
        return new WindowPlace { X = r.Left, Y = r.Top };
    }
}

/// <summary>
/// The soft dimming during a break: one plain see-through black window per screen. Clicks pass straight
/// through it (except in strict mode), so it never blocks work.
/// </summary>
internal sealed class Dimmer
{
    private static readonly Native.WndProc Proc = (h, m, w, l) => Native.DefWindowProc(h, m, w, l);
    private static bool _registered;
    private readonly List<IntPtr> _layers = [];
    private readonly DispatcherTimer _fade = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private double _now, _goal;

    public Dimmer()
    {
        _fade.Tick += (_, _) =>
        {
            _now = _now < _goal ? Math.Min(_goal, _now + 8) : Math.Max(_goal, _now - 8);
            Apply();
        };
    }

    public void Show(bool strict)
    {
        Destroy();
        if (!_registered)
        {
            var c = new Native.WNDCLASS { lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc), hbrBackground = Native.CreateSolidBrush(0), lpszClassName = "UnhunchDim" };
            Native.RegisterClass(ref c);
            _registered = true;
        }
        const int popup = unchecked((int)0x80000000);
        var style = 0x80000 | 0x8 | 0x80 | 0x8000000 | (strict ? 0 : 0x20);   // see-through, on top, hidden from Alt+Tab, never takes focus, click-through
        foreach (var r in Screens.All())
        {
            // One pixel short, so Windows doesn't mistake it for a full-screen game.
            var layer = Native.CreateWindowEx(style, "UnhunchDim", null, popup, r.Left, r.Top, r.Width, r.Height - 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            Native.SetLayeredWindowAttributes(layer, 0, 0, 2);
            Native.ShowWindow(layer, 8);
            _layers.Add(layer);
        }
        _now = 0;
        _goal = strict ? 215 : 120;
        Start();
    }

    public void Hide()
    {
        _goal = 0;
        if (_layers.Count > 0) Start();
    }

    private void Start()
    {
        if (SystemParameters.ClientAreaAnimation) { _fade.Start(); return; }
        _now = _goal;   // animations are off in Windows
        Apply();
    }

    private void Apply()
    {
        foreach (var layer in _layers) Native.SetLayeredWindowAttributes(layer, 0, (byte)_now, 2);
        if (_now != _goal) return;
        _fade.Stop();
        if (_goal == 0) Destroy();
    }

    private void Destroy()
    {
        _fade.Stop();
        foreach (var layer in _layers) Native.DestroyWindow(layer);
        _layers.Clear();
    }
}
