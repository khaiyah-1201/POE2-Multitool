using System.Diagnostics;
using Microsoft.Win32;

namespace Poe2Multitool;

/// <summary>This copy of the app, and any older copy on the PC.</summary>
static class Installed
{
    public static string Path => Application.ExecutablePath;
    /// <summary>Set from the release's tag. Copies built from the source are 0.0.0.</summary>
    public static Version Version { get; } = typeof(Installed).Assembly.GetName().Version ?? new(0, 0, 0);
    /// <summary>Only released copies are one file that can be swapped. A copy built from the source is updated by building it.</summary>
    public static bool Released => Version.Major > 0 && OneFile(Path);

    static bool OneFile(string exe) => !File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exe)!, "Core.dll"));

    /// <summary>
    /// If an older copy is running or starts with Windows, offers to put this version in its place.
    /// Returns true when that was done and the updated copy has been started.
    /// </summary>
    public static bool ReplacedOlder()
    {
        if (!Released) return false;
        TakeOverFromBuilt();
        var running = Process.GetProcessesByName("POE2-Multitool").Concat(Process.GetProcessesByName("Poe2FilterUpdater"))
            .Where(p => p.Id != Environment.ProcessId).Select(p => (Process: p, File: FileOf(p))).FirstOrDefault(x => Older(x.File));
        var file = running.File ?? (Older(StartupFile()) ? StartupFile() : null);
        if (file is null) return false;
        if (!Ask($"You already have an older version here:\n{file}\n\nUpdate it to version {AppUpdate.Name(Version)}? Your settings are kept.")) return false;
        try
        {
            if (running.Process is { } p)
            {
                p.Kill();
                p.WaitForExit(10_000);
            }
            AppUpdate.Swap(Path, file);
            Restart(file);
            return true;
        }
        catch (Exception e)
        {
            Log.Add("Could not update the older copy: " + e.Message);
            MessageBox.Show($"The older version could not be updated. {e.Message}\n\nThis version will be used instead.", MainForm.AppName);
            return false;
        }
    }

    /// <summary>
    /// A copy built from the source is many files, so it can't be swapped, and it never finds updates. If one is running or
    /// starts with Windows, offers to close it and use this copy from now on.
    /// </summary>
    static void TakeOverFromBuilt()
    {
        bool Built(string? file) => file is not null && File.Exists(file) && !file.Equals(Path, StringComparison.OrdinalIgnoreCase) && !OneFile(file);
        var running = Process.GetProcessesByName("POE2-Multitool").Where(p => p.Id != Environment.ProcessId && Built(FileOf(p))).ToList();
        var starts = Built(StartupFile());
        if (running.Count == 0 && !starts) return;
        var file = running.Count > 0 ? FileOf(running[0]) : StartupFile();
        if (!Ask($"Another copy {(running.Count > 0 ? "is running" : "starts with Windows")}, which was built from the source and can't update itself:\n{file}\n\n" +
            $"Use this one, version {AppUpdate.Name(Version)}, from now on? Your settings are kept. This file then has to stay where it is:\n{Path}")) return;
        try
        {
            foreach (var p in running)
            {
                p.Kill();
                p.WaitForExit(10_000);
            }
            if (starts)
            {
                using var key = Registry.CurrentUser.CreateSubKey(MainForm.RunKey);
                key.SetValue(MainForm.AppName, MainForm.StartupCommand);
            }
            Log.Add($"Version {AppUpdate.Name(Version)} took over from {file}");
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or UnauthorizedAccessException) { Log.Add("Could not take over from the other copy: " + e.Message); }
    }

    static bool Ask(string question) => MessageBox.Show(question, MainForm.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    public static void Restart(string file, bool hidden = false) =>
        Process.Start(new ProcessStartInfo(file) { UseShellExecute = false, ArgumentList = { "--updated" }, WorkingDirectory = System.IO.Path.GetDirectoryName(file)! }.With(hidden));

    static ProcessStartInfo With(this ProcessStartInfo start, bool hidden)
    {
        if (hidden) start.ArgumentList.Add("--tray");
        return start;
    }

    static bool Older(string? file)
    {
        if (file is null || !File.Exists(file) || file.Equals(Path, StringComparison.OrdinalIgnoreCase) || !OneFile(file)) return false;
        // Versions before 1.5.0 all say 1.0.0.
        var v = FileVersionInfo.GetVersionInfo(file);
        return v.FileMajorPart > 0 && new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart) < new Version(Version.Major, Version.Minor, Version.Build);
    }

    static string? FileOf(Process p)
    {
        try { return p.MainModule?.FileName; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return null; }
    }

    static string? StartupFile()
    {
        using var key = Registry.CurrentUser.OpenSubKey(MainForm.RunKey);
        return (key?.GetValue(MainForm.AppName) as string)?.Split('"', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
    }
}
