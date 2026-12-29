using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Unhunch.App;

internal enum TrayLook { Counting, Break, Paused }

/// <summary>One line in the tray menu. No action means it is information only.</summary>
internal sealed record MenuLine(string Text, Action? Do = null, MenuLine[]? Children = null)
{
    public static readonly MenuLine Separator = new("-");
}

/// <summary>
/// The icon by the clock, its tooltip and its menu. It also owns a hidden window, because Windows sends
/// tray clicks, hotkey presses, lock and unlock to a window.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8001;
    private const int Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
    private readonly HwndSource _window;
    private readonly int _taskbarCreated;
    private IntPtr _icon;
    private string _tip = "Unhunch";
    private (string?, TrayLook) _drawn = ("?", TrayLook.Paused);
    private bool _added;

    public event Action? Clicked;
    public event Action? HotkeyPressed;
    public event Action<bool>? LockChanged;
    public event Action? ThemeChanged;
    public event Action? ShuttingDown;
    public Func<MenuLine[]>? BuildMenu;

    public IntPtr Handle => _window.Handle;

    public TrayIcon()
    {
        _window = new HwndSource(new HwndSourceParameters("Unhunch") { WindowStyle = unchecked((int)0x80000000), Width = 0, Height = 0 });
        _window.AddHook(OnMessage);
        _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
        Native.WTSRegisterSessionNotification(Handle, 0);
    }

    public void Show(string? text, TrayLook look, string tip)
    {
        if (_drawn != (text, look))
        {
            var old = _icon;
            _icon = Draw(text, look);
            _drawn = (text, look);
            _tip = tip;
            Send(_added ? Modify : Add);
            if (old != IntPtr.Zero) Native.DestroyIcon(old);
        }
        else if (_tip != tip || !_added)
        {
            _tip = tip;
            Send(_added ? Modify : Add);
        }
    }

    private void Send(int message)
    {
        var data = new Native.NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<Native.NOTIFYICONDATA>(), hWnd = Handle, uID = 1,
            uFlags = 0x1 | 0x2 | 0x4 | 0x80,   // message, icon, tooltip, show the tooltip
            uCallbackMessage = CallbackMessage, hIcon = _icon,
            szTip = _tip.Length > 127 ? _tip[..126] + "…" : _tip, szInfo = "", szInfoTitle = "",
        };
        var ok = Native.Shell_NotifyIcon(message, ref data);
        // Right after sign-in the taskbar may not be ready; "not added" makes the next update try again.
        if (message == Add && ok) { _added = true; data.uVersion = 4; Native.Shell_NotifyIcon(SetVersion, ref data); }
        if (message == Modify && !ok) _added = false;
    }

    private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == _taskbarCreated) { _added = false; Send(Add); return IntPtr.Zero; }   // Explorer restarted
        switch (msg)
        {
            case CallbackMessage:
                switch ((int)l & 0xFFFF)
                {
                    case 0x400 or 0x401: Clicked?.Invoke(); break;                                // click or Enter
                    case 0x7B: ShowMenu((short)((long)w & 0xFFFF), (short)(((long)w >> 16) & 0xFFFF)); break;   // right click
                }
                handled = true;
                break;
            case 0x312: HotkeyPressed?.Invoke(); handled = true; break;
            case 0x2B1:   // session change: 7 lock, 8 unlock, 2 and 1 for fast user switching
                if ((int)w is 7 or 2) LockChanged?.Invoke(true);
                if ((int)w is 8 or 1) LockChanged?.Invoke(false);
                break;
            case 0x1A when l != IntPtr.Zero && Marshal.PtrToStringUni(l) == "ImmersiveColorSet": ThemeChanged?.Invoke(); break;
            case 0x16 when w != IntPtr.Zero: ShuttingDown?.Invoke(); break;
        }
        return IntPtr.Zero;
    }

    private void ShowMenu(int x, int y)
    {
        var actions = new List<Action>();
        var menu = Build(BuildMenu!(), actions);
        Native.SetForegroundWindow(Handle);   // without this the menu won't close when you click elsewhere
        var picked = Native.TrackPopupMenuEx(menu, 0x100 | 0x2, x, y, Handle, IntPtr.Zero);
        Native.PostMessage(Handle, 0, IntPtr.Zero, IntPtr.Zero);
        Native.DestroyMenu(menu);
        if (picked > 0) actions[picked - 1]();
    }

    private static IntPtr Build(MenuLine[] lines, List<Action> actions)
    {
        var menu = Native.CreatePopupMenu();
        foreach (var line in lines)
        {
            if (line == MenuLine.Separator) Native.AppendMenu(menu, 0x800, 0, null);
            else if (line.Children is { } children) Native.AppendMenu(menu, 0x10, (nuint)Build(children, actions), line.Text);
            else if (line.Do is null) Native.AppendMenu(menu, 0x2, 0, line.Text);
            else { actions.Add(line.Do); Native.AppendMenu(menu, 0, (nuint)actions.Count, line.Text); }
        }
        return menu;
    }

    /// <summary>Draws a small coloured tile with the minutes left, or pause bars.</summary>
    private static IntPtr Draw(string? text, TrayLook look)
    {
        var size = Native.GetSystemMetricsForDpi(49, Native.GetDpiForSystem());
        Brush tile = look switch
        {
            TrayLook.Counting => new SolidColorBrush(Color.FromRgb(0x1E, 0x5B, 0xE6)),
            TrayLook.Break => new SolidColorBrush(Color.FromRgb(0x0B, 0x7A, 0x2E)),
            _ => new SolidColorBrush(Color.FromRgb(0x5C, 0x5C, 0x66)),
        };
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(tile, null, new Rect(0, 0, size, size), size * 0.22, size * 0.22);
            if (text is null)
            {
                double w = Math.Round(size * 0.16), h = Math.Round(size * 0.5), top = (size - h) / 2, gap = Math.Round(size * 0.1);
                dc.DrawRectangle(Brushes.White, null, new Rect(size / 2.0 - gap - w, top, w, h));
                dc.DrawRectangle(Brushes.White, null, new Rect(size / 2.0 + gap, top, w, h));
            }
            else
            {
                var label = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    size * 0.72, Brushes.White, 1);
                var squeeze = Math.Min(1, size * 0.94 / label.Width);
                dc.PushTransform(new ScaleTransform(squeeze, 1, size / 2.0, 0));
                dc.DrawText(label, new Point((size - label.Width) / 2, (size - label.Height) / 2 - size * 0.02));
            }
        }
        var picture = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new byte[size * size * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, size * 4, 0);

        var info = new Native.ICONINFO
        {
            fIcon = true,
            hbmColor = Native.CreateBitmap(size, size, 1, 32, pixels),
            hbmMask = Native.CreateBitmap(size, size, 1, 1, new byte[(size + 15) / 16 * 2 * size]),
        };
        var icon = Native.CreateIconIndirect(ref info);
        Native.DeleteObject(info.hbmColor);
        Native.DeleteObject(info.hbmMask);
        return icon;
    }

    public void Dispose()
    {
        Send(Delete);
        Native.WTSUnRegisterSessionNotification(Handle);
        _window.Dispose();
        if (_icon != IntPtr.Zero) Native.DestroyIcon(_icon);
    }
}
