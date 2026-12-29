using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Unhunch.App;

/// <summary>
/// Where the program starts. Makes sure only one copy runs: starting it again just opens the window of the
/// copy that is already there.
///   --background     start quietly in the tray (used when Windows starts)
///   --quit           close the running copy (used by the installer)
///   --data FOLDER    keep settings somewhere else (for testing)
///   --calls KEY      read microphone and camera use from another registry key (for testing)
///   --minute SECONDS make a "minute" shorter for reminder timing (for testing)
/// </summary>
public partial class App : Application
{
    private Mutex? _onlyOne;
    private EventWaitHandle? _open, _quit;
    private Host? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;   // small, still windows: saves a lot of graphics memory

        string? Value(string name)
        {
            var i = Array.IndexOf(e.Args, name);
            return i >= 0 && i + 1 < e.Args.Length ? e.Args[i + 1] : null;
        }

        var testFolder = Value("--data");
        var folder = testFolder is null
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unhunch")
            : Path.GetFullPath(testFolder);
        var id = testFolder is null ? "Unhunch" : "Unhunch-" + Path.GetFileName(folder.TrimEnd('\\'));

        _open = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-open");
        _quit = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-quit");
        _onlyOne = new Mutex(true, id + "-running", out var first);
        if (!first || e.Args.Contains("--quit"))
        {
            if (!first) (e.Args.Contains("--quit") ? _quit : _open).Set();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, x) =>
        {
            // Last resort: keep running, keep the details for a bug report, and say so.
            x.Handled = true;
            var log = Path.Combine(folder, "error-log.txt");
            try { File.AppendAllText(log, $"{DateTime.Now:s} {x.Exception}\n\n"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            _host?.ReportProblem($"Something in Unhunch went wrong, but it is still running. If it keeps happening, restart it. Details are in {log}.", null, null);
        };

        Theme.Apply();
        var minute = double.TryParse(Value("--minute"), out var s) ? TimeSpan.FromSeconds(s) : TimeSpan.FromMinutes(1);
        _host = new Host(folder, testFolder is not null, minute, Value("--calls"));
        _host.Start(e.Args.Contains("--background"));

        ThreadPool.RegisterWaitForSingleObject(_open, (_, _) => Dispatcher.BeginInvoke(() => _host.OpenFromShortcut()), null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(_quit, (_, _) => Dispatcher.BeginInvoke(() => _host.Quit()), null, -1, false);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _host?.SaveStats();
        base.OnSessionEnding(e);
    }
}
