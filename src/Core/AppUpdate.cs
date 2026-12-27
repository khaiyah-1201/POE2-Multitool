using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Poe2Multitool;

/// <summary>A release newer than the running app. Sha256 is what GitHub says its download must hash to.</summary>
public sealed record NewVersion(Version Version, string Url, string Sha256)
{
    public string Name => AppUpdate.Name(Version);
}

/// <summary>Finds newer releases on this project's GitHub page and puts them in place of the app's own file.</summary>
public sealed class AppUpdate
{
    public const string Page = "https://github.com/khaiyah-1201/POE2-Multitool/releases/latest";
    const string Latest = "https://api.github.com/repos/khaiyah-1201/POE2-Multitool/releases/latest";
    const string Downloads = "https://github.com/khaiyah-1201/POE2-Multitool/releases/download/";
    const string Zip = "POE2-Multitool-win-x64.zip", Exe = "POE2-Multitool.exe";
    const long Largest = 400_000_000;

    readonly Web web;
    public AppUpdate(HttpMessageHandler? handler = null) => web = new(handler);

    public static string Name(Version v) => $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";

    /// <summary>The latest release when it is newer than this version, otherwise null.</summary>
    public async Task<NewVersion?> Check(Version current, CancellationToken ct = default)
    {
        using var d = JsonDocument.Parse(await web.GetText(Latest, ct));
        var root = d.RootElement;
        if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version) || Whole(version) <= Whole(current)) return null;
        foreach (var file in root.GetProperty("assets").EnumerateArray())
        {
            if (file.GetProperty("name").GetString() != Zip) continue;
            var url = file.GetProperty("browser_download_url").GetString() ?? "";
            var digest = file.TryGetProperty("digest", out var g) ? g.GetString() ?? "" : "";
            // Without a checksum the download could not be checked, so leave it to the person.
            return url.StartsWith(Downloads, StringComparison.Ordinal) && digest.StartsWith("sha256:") ? new(version, url, digest["sha256:".Length..]) : null;
        }
        return null;
    }

    static Version Whole(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    /// <summary>Downloads the release and puts it in place of <paramref name="target"/>, which may be running.</summary>
    public async Task Install(NewVersion release, string target, IProgress<int>? percent = null, CancellationToken ct = default)
    {
        string zip = target + ".zip", fresh = target + ".new";
        try
        {
            await web.Download(release.Url, zip, Largest, percent, ct);
            using (var stream = File.OpenRead(zip))
                if (!Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The download is damaged.");
            using (var archive = ZipFile.OpenRead(zip))
                (archive.Entries.FirstOrDefault(e => e.Name == Exe) ?? throw new InvalidOperationException("The download does not contain the app.")).ExtractToFile(fresh, overwrite: true);
            Swap(fresh, target);
        }
        finally { Remove(zip); Remove(fresh); }
    }

    /// <summary>
    /// Puts one file in place of another. Windows does not let a running program be overwritten, but it can be renamed.
    /// If anything fails the old file goes back.
    /// </summary>
    public static void Swap(string fresh, string target)
    {
        var old = target + ".old";
        Remove(old);
        // Copied first, so that nothing is half done when the disk is full.
        var ready = target + ".ready";
        try
        {
            File.Copy(fresh, ready, overwrite: true);
            File.Move(target, old, overwrite: true);
            try { File.Move(ready, target); }
            catch { File.Move(old, target); throw; }
        }
        finally { Remove(ready); }
    }

    /// <summary>Removes what the last update left behind.</summary>
    public static void CleanUp(string target) => Remove(target + ".old");

    static void Remove(string file)
    {
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
