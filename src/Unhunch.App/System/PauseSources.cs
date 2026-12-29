using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>
/// Something that can hold breaks back. To add calendar pausing later: add a BlockKind, write one more
/// class like the ones below, and add it to the list in Host.
/// </summary>
internal interface IPauseSource
{
    Block? Check(AppSettings settings);
}

/// <summary>
/// Is any app using the microphone or camera? Windows keeps a small record per app; "LastUsedTimeStop"
/// is 0 while the app is still using it. Unhunch only reads that record and never touches the mic or camera.
/// </summary>
internal sealed class CallSource(string? testStore = null) : IPauseSource
{
    private readonly string _store = testStore ?? @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    /// <summary>The app found last time, so Settings can offer "Don't pause for this app".</summary>
    public (string Id, string Name)? Current { get; private set; }

    public Block? Check(AppSettings settings)
    {
        Current = null;
        if (!settings.PauseInCalls) return null;
        foreach (var device in (string[])["microphone", "webcam"])
        {
            using var root = Registry.CurrentUser.OpenSubKey(_store + device);
            if (root is null) continue;
            if ((FindActive(root, false, settings) ?? FindDesktopApp(root, settings)) is not { } id) continue;
            Current = (id, NiceName(id));
            return new Block(BlockKind.Call, Current.Value.Name);
        }
        return null;
    }

    private static string? FindDesktopApp(RegistryKey root, AppSettings settings)
    {
        using var desktop = root.OpenSubKey("NonPackaged");
        return desktop is null ? null : FindActive(desktop, true, settings);
    }

    private static string? FindActive(RegistryKey parent, bool desktopApps, AppSettings settings)
    {
        foreach (var id in parent.GetSubKeyNames())
        {
            if (id == "NonPackaged" || settings.IgnoredApps.Contains(id)) continue;
            using var app = parent.OpenSubKey(id);
            if (app?.GetValue("LastUsedTimeStop") is not long stop || stop != 0) continue;
            if (app.GetValue("LastUsedTimeStart") is not long start || start <= 0) continue;
            // If an app crashed, Windows can leave its record "in use" for good. Ignore leftovers.
            var boot = DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
            if (DateTime.FromFileTimeUtc(start) < boot) continue;
            if (desktopApps && !IsRunning(id)) continue;
            return id;
        }
        return null;
    }

    private static bool IsRunning(string id)
    {
        var found = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(id.Replace('#', '\\')));
        foreach (var p in found) p.Dispose();
        return found.Length > 0;
    }

    /// <summary>Turns Windows' internal app names into ones people know.</summary>
    public static string NiceName(string id)
    {
        if (id.Contains('#'))
        {
            var path = id.Replace('#', '\\');
            try
            {
                var described = File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileDescription : null;
                if (!string.IsNullOrWhiteSpace(described) && described.Length <= 30) return described;
            }
            catch (IOException) { }
            return Path.GetFileNameWithoutExtension(path);
        }
        var name = id.Split('_')[0].Split('.')[^1];
        return name switch { "MSTeams" => "Teams", "WhatsAppDesktop" => "WhatsApp", "WindowsCamera" => "Camera", _ => name };
    }
}

/// <summary>Asks Windows whether a full-screen app, game or presentation is running.</summary>
internal sealed class FullScreenSource : IPauseSource
{
    private const int Busy = 2, Game = 3, Presentation = 4, StoreAppFullScreen = 7;

    public Block? Check(AppSettings settings) =>
        settings.PauseInFullScreen && Native.SHQueryUserNotificationState(out var state) == 0
        && state is Busy or Game or Presentation or StoreAppFullScreen
            ? new Block(BlockKind.FullScreen) : null;
}

/// <summary>
/// Is Do Not Disturb on? Windows has no official way to ask, so this reads the same internal setting
/// other tools rely on. If a future Windows version removes it, the answer is simply "no".
/// </summary>
internal sealed class DoNotDisturbSource : IPauseSource
{
    public Block? Check(AppSettings settings)
    {
        if (!settings.PauseInDoNotDisturb) return null;
        ulong name = 0x0D83063EA3BF1C75;
        uint size = 4;
        var on = Native.NtQueryWnfStateData(ref name, IntPtr.Zero, IntPtr.Zero, out _, out var mode, ref size) == 0 && size == 4 && mode is 1 or 2;
        return on ? new Block(BlockKind.DoNotDisturb) : null;
    }
}
