using Microsoft.Win32;

namespace Poe2Multitool;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // One update without a window, for scripts and Task Scheduler. The result goes to the log file.
        if (args.Contains("--once"))
        {
            try
            {
                var r = Task.Run(() => new Updater(new PriceClient()).Run(Settings.Load())).GetAwaiter().GetResult();
                Log.Add(Log.Describe(r));
                return 0;
            }
            catch (Exception e) { Log.Add("FAILED: " + e.Message); return 1; }
        }

        ApplicationConfiguration.Initialize();
        var updated = args.Contains("--updated");
        if (!updated && Installed.ReplacedOlder()) return 0;

        // An update starts the new version while the old one is still closing.
        var wait = TimeSpan.FromSeconds(updated ? 20 : 0);
        using var single = new Mutex(false, "POE2-Multitool");
        // Versions from before the rename use this name, and both would write the same filter.
        using var older = new Mutex(false, "Poe2FilterUpdater");
        if (!Take(single, wait) || !Take(older, wait))
        {
            MessageBox.Show("POE2-Multitool is already running. Look for its icon next to the clock.", "POE2-Multitool");
            return 0;
        }
        Settings.MoveOldFolder();
        MoveStartup();
        if (Installed.Released) AppUpdate.CleanUp(Installed.Path);
        Application.Run(new MainForm(args.Contains("--tray"), updated));
        return 0;
    }

    static bool Take(Mutex mutex, TimeSpan wait)
    {
        try { return mutex.WaitOne(wait); }
        catch (AbandonedMutexException) { return true; } // The other copy was closed without letting go of it.
    }

    // Start with Windows, set by a version from before the rename.
    static void MoveStartup()
    {
        using var key = Registry.CurrentUser.OpenSubKey(MainForm.RunKey, writable: true);
        if (key?.GetValue("Poe2FilterUpdater") is null) return;
        key.SetValue(MainForm.AppName, $"\"{Application.ExecutablePath}\" --tray");
        key.DeleteValue("Poe2FilterUpdater");
    }
}

static class Log
{
    static string FilePath => Path.Combine(Settings.Folder, "log.txt");

    public static void Add(string line)
    {
        Directory.CreateDirectory(Settings.Folder);
        if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 500_000) File.Delete(FilePath);
        File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
    }

    public static string Describe(UpdateResult r) =>
        $"{r.League}: {r.Items.Count(i => i.Price > 0)} prices, {r.TierChanges} tier changes, " +
        (r.Changed ? "filter written" : "filter already up to date") + r.Age(DateTime.UtcNow) +
        (r.Skipped.Count > 0 ? $". Skipped unknown names: {string.Join(", ", r.Skipped)}" : "");
}
