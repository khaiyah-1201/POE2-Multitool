using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using Poe2Multitool;
using Xunit;

public class AppUpdateTests
{
    const string Download = "https://github.com/khaiyah-1201/POE2-Multitool/releases/download/v1.5.0/POE2-Multitool-win-x64.zip";

    static byte[] Zip(string name = "POE2-Multitool/POE2-Multitool.exe")
    {
        using var all = new MemoryStream();
        using (var zip = new ZipArchive(all, ZipArchiveMode.Create, true))
        using (var w = new StreamWriter(zip.CreateEntry(name).Open())) w.Write("new app");
        return all.ToArray();
    }

    sealed class GitHub : HttpMessageHandler
    {
        public string Tag = "v1.5.0", Url = Download;
        public byte[] File = Zip();
        public string? Digest;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = r.RequestUri!.Host == "api.github.com"
                ? new StringContent($$"""{"tag_name":"{{Tag}}","assets":[{"name":"POE2-Multitool-win-x64.zip","browser_download_url":"{{Url}}","digest":"{{Digest ?? "sha256:" + Convert.ToHexString(SHA256.HashData(File)).ToLower()}}"}]}""")
                : new ByteArrayContent(File)
        });
    }

    [Theory]
    [InlineData("v1.5.0", "1.4.0.0", true)]
    [InlineData("v1.10.0", "1.9.0.0", true)]
    [InlineData("v1.5.0", "1.5.0.0", false)]
    [InlineData("v1.5.0", "1.6.0.0", false)]
    [InlineData("nightly", "1.4.0.0", false)]
    public async Task OnlyOffersNewerVersions(string tag, string current, bool offered) =>
        Assert.Equal(offered, await new AppUpdate(new GitHub { Tag = tag }).Check(Version.Parse(current)) is not null);

    [Fact]
    public async Task OnlyOffersWhatItCanCheck()
    {
        var v = new Version(1, 4, 0);
        Assert.Equal("1.5.0", (await new AppUpdate(new GitHub()).Check(v))!.Name);
        Assert.Null(await new AppUpdate(new GitHub { Digest = "" }).Check(v));
        Assert.Null(await new AppUpdate(new GitHub { Url = "https://example.com/app.zip" }).Check(v));
    }

    static async Task<(string Text, string[] Files)> Install(GitHub web, bool fails)
    {
        var folder = Directory.CreateTempSubdirectory("poe2app").FullName;
        try
        {
            var app = Path.Combine(folder, "My name.exe");
            File.WriteAllText(app, "old app");
            var update = new AppUpdate(web);
            var release = (await update.Check(new(1, 4, 0)))!;
            if (fails) await Assert.ThrowsAsync<InvalidOperationException>(() => update.Install(release, app));
            else
            {
                await update.Install(release, app);
                Assert.Equal("old app", File.ReadAllText(app + ".old"));
                AppUpdate.CleanUp(app);
            }
            return (File.ReadAllText(app), Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).ToArray());
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task PutsTheNewVersionInPlaceAndLeavesNothingBehind()
    {
        var (text, files) = await Install(new GitHub(), fails: false);
        Assert.Equal("new app", text);
        Assert.Equal(new[] { "My name.exe" }, files);
    }

    [Fact]
    public async Task ADamagedOrWrongDownloadChangesNothing()
    {
        foreach (var web in new[] { new GitHub { Digest = "sha256:" + new string('0', 64) }, new GitHub { File = Zip("readme.txt") } })
        {
            var (text, files) = await Install(web, fails: true);
            Assert.Equal("old app", text);
            Assert.Equal(new[] { "My name.exe" }, files);
        }
    }

    [Fact]
    public void AFailedSwapPutsTheOldFileBack()
    {
        var folder = Directory.CreateTempSubdirectory("poe2app").FullName;
        var app = Path.Combine(folder, "app.exe");
        File.WriteAllText(app, "old app");
        Assert.ThrowsAny<IOException>(() => AppUpdate.Swap(Path.Combine(folder, "missing.exe"), app));
        Assert.Equal("old app", File.ReadAllText(app));
        Directory.Delete(folder, true);
    }
}
