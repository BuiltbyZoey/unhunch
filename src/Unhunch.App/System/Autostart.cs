using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Unhunch.App;

/// <summary>Start with Windows: one entry in the user's own start-up list.</summary>
internal static class Autostart
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>Returns null if it worked, otherwise what went wrong in plain words.</summary>
    public static string? Set(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(Run);
            if (on) key.SetValue("Unhunch", $"\"{Environment.ProcessPath}\" --background");
            else key.DeleteValue("Unhunch", false);
            return null;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or SecurityException or IOException)
        {
            return "Windows didn't let Unhunch change its start-up setting. Security software or a work policy may be blocking it.";
        }
    }

    /// <summary>True if it was switched off in Task Manager or Windows Settings, which overrules us.</summary>
    public static bool TurnedOffInWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Approved);
        return key?.GetValue("Unhunch") is byte[] { Length: > 0 } b && (b[0] & 1) == 1;
    }
}
