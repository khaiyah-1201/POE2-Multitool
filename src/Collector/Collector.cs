using System.Diagnostics;

namespace Poe2Multitool;

/// <summary>
/// Reads the prices of every league and publishes them for every copy of the app. One PC runs this once an hour
/// (install-price-upload.ps1), and GitHub does (.github/workflows/prices.yml) when that PC is off.
/// </summary>
public static class Collector
{
    const string About = "Prices from the economy API of [poe.ninja](https://poe.ninja/poe2/economy), collected once an hour for POE2-Multitool. This branch is replaced every time.\n";

    /// <summary>
    /// Arguments: the folder to write to, then "--if-old" to do nothing while the published prices are recent, and
    /// "--push" when the folder is a Git repository whose "origin" gets them.
    /// </summary>
    public static async Task<int> Main(string[] args)
    {
        var folder = args[0];
        var log = args.Contains("--push") ? Path.Combine(folder, ".git", "upload.log") : null;
        void Say(string text)
        {
            Console.WriteLine(text);
            if (log is null) return;
            // Keeps about a month.
            var lines = File.Exists(log) ? File.ReadAllLines(log).TakeLast(800) : Array.Empty<string>();
            File.WriteAllLines(log, lines.Append($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}"));
        }
        try
        {
            // Git would otherwise fall back to the account and address of whoever uses the PC.
            if (log is not null && Git(folder, "config --local --default \"\" user.email") == "") throw new InvalidOperationException("The folder has no user.email of its own.");
            if (args.Contains("--if-old") && await Age() is { } age && age < TimeSpan.FromMinutes(50)) { Say($"Skipped: the published prices are {age.TotalMinutes:F0} minutes old"); return 0; }
            var files = await Collect(new NinjaClient());
            Directory.CreateDirectory(Path.Combine(folder, PriceFeed.Folder));
            // Leagues that have ended go.
            foreach (var old in Directory.GetFiles(Path.Combine(folder, PriceFeed.Folder), "*.json").Where(f => !files.ContainsKey(Path.GetFileName(f)))) File.Delete(old);
            foreach (var (file, text) in files) await File.WriteAllTextAsync(Path.Combine(folder, PriceFeed.Folder, file), text);
            await File.WriteAllTextAsync(Path.Combine(folder, "README.md"), About);
            if (log is not null) Push(folder);
            Say($"{(log is null ? "Collected" : "Published")} {files.Count - 1} leagues, {files.Values.Sum(t => t.Length) / 1024} KB");
            return 0;
        }
        catch (Exception e) { Say("Nothing published: " + e.Message); return 1; }
    }

    /// <summary>How old the published prices are. Null when that can't be found out.</summary>
    static async Task<TimeSpan?> Age()
    {
        try
        {
            var web = new Web();
            var first = PriceFeed.Read<PriceIndex>(await web.GetText(PriceFeed.Address + PriceFeed.IndexFile)).Leagues.First(l => l.File is not null);
            return DateTime.UtcNow - PriceFeed.Read<LeaguePrices>(await web.GetText(PriceFeed.Address + first.File)).Collected;
        }
        catch { return null; }
    }

    /// <summary>Replaces the "prices" branch with a single commit, so it never grows.</summary>
    static void Push(string folder)
    {
        Git(folder, $"add -A README.md {PriceFeed.Folder}");
        var commit = Git(folder, $"commit-tree {Git(folder, "write-tree")} -m \"Prices of {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC\"");
        Git(folder, $"push -q --force origin {commit}:refs/heads/prices");
        Git(folder, "prune --expire=now");
    }

    static string Git(string folder, string arguments)
    {
        var start = new ProcessStartInfo("git", arguments) { WorkingDirectory = folder, CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        // Nobody is there to answer a sign-in window.
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        start.Environment["GCM_INTERACTIVE"] = "never";
        using var git = Process.Start(start)!;
        var errors = git.StandardError.ReadToEndAsync();
        var output = git.StandardOutput.ReadToEndAsync();
        if (!git.WaitForExit(120_000)) { git.Kill(true); throw new InvalidOperationException("Git took too long."); }
        return git.ExitCode == 0 ? output.Result.Trim() : throw new InvalidOperationException($"git {arguments.Split(' ')[0]}: {errors.Result.Trim()}");
    }

    /// <summary>
    /// The files to publish. Any failed download throws, so the last good prices stay up rather than a list with holes.
    /// </summary>
    public static async Task<Dictionary<string, string>> Collect(NinjaClient ninja)
    {
        var files = new Dictionary<string, string>();
        var leagues = new List<PricedLeague>();
        foreach (var league in await ninja.Leagues())
        {
            var file = PriceFeed.FileName(league.Name);
            var prices = await ninja.Prices(league.Name);
            if (prices is not null) files[file] = PriceFeed.Write(prices);
            leagues.Add(new(league.Name, prices is null ? null : file));
        }
        if (files.Count == 0) throw new InvalidOperationException("No league has prices.");
        files[PriceFeed.IndexFile] = PriceFeed.Write(new PriceIndex(leagues));
        return files;
    }
}
