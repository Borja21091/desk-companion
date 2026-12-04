using System.Net;
using System.Text;
using DeskCompanion.Core.Updates;

namespace DeskCompanion.Core.Tests;

public class UpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dcu").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private const string Base = "https://github.com/Borja21091/desk-companion/releases/download/v0.4.0/";

    private static string Json(string tag = "v0.4.0", bool pre = false, string assetBase = Base) => $$"""
        { "tag_name": "{{tag}}", "prerelease": {{(pre ? "true" : "false")}}, "draft": false, "body": "Notes", "html_url": "https://github.com/Borja21091/desk-companion/releases/tag/{{tag}}",
          "assets": [
            { "name": "DeskCompanion-Setup-0.4.0.exe", "browser_download_url": "{{assetBase}}DeskCompanion-Setup-0.4.0.exe", "size": 5 },
            { "name": "DeskCompanion-0.4.0-osx-arm64.zip", "browser_download_url": "{{assetBase}}DeskCompanion-0.4.0-osx-arm64.zip", "size": 5 },
            { "name": "SHA256SUMS.txt", "browser_download_url": "{{assetBase}}SHA256SUMS.txt", "size": 100 } ] }
        """;

    [Theory]
    [InlineData("v1.2.3", "1.2.3"), InlineData("0.10.0", "0.10.0"), InlineData("v1.2", null), InlineData("v1.2.3-beta", null), InlineData("latest", null), InlineData("v1.2.-3", null)]
    public void Versions(string tag, string? expected) => Assert.Equal(expected, Release.ParseVersion(tag)?.ToString());

    [Fact]
    public void Release_is_read_and_compared()
    {
        var r = Release.Parse(Json())!;
        Assert.True(r.IsNewerThan(new Version(0, 3, 0)));
        Assert.True(r.IsNewerThan(new Version(0, 3, 9, 0)));
        Assert.False(r.IsNewerThan(new Version(0, 4, 0, 0)));
        Assert.False(r.IsNewerThan(new Version(0, 10, 0)));
        Assert.Equal("DeskCompanion-Setup-0.4.0.exe", r.AssetFor(UpdateKind.WindowsInstaller, false)!.Name);
        Assert.Equal("DeskCompanion-0.4.0-osx-arm64.zip", r.AssetFor(UpdateKind.MacApp, true)!.Name);
        Assert.Null(r.AssetFor(UpdateKind.MacApp, false));
        Assert.Null(r.AssetFor(UpdateKind.NotifyOnly, false));
    }

    [Fact]
    public void Prereleases_garbage_and_foreign_downloads_are_ignored()
    {
        Assert.Null(Release.Parse(Json(pre: true)));
        Assert.Null(Release.Parse("not json"));
        Assert.Null(Release.Parse("[]"));
        Assert.Empty(Release.Parse(Json(assetBase: "https://evil.example/"))!.Assets);
    }

    [Fact]
    public void Checksum_lines()
    {
        string h = new('a', 64);
        Assert.Equal(h, Release.ExpectedHash($"{new string('b', 64)}  other.zip\n{h} *DeskCompanion-Setup-0.4.0.exe\n", "DeskCompanion-Setup-0.4.0.exe"));
        Assert.Null(Release.ExpectedHash("xyz  DeskCompanion-Setup-0.4.0.exe", "DeskCompanion-Setup-0.4.0.exe"));
    }

    private sealed class FakeHttp(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        public int Downloads;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string url = request.RequestUri!.ToString();
            if (url.EndsWith(".exe")) Downloads++;
            return Task.FromResult(files.TryGetValue(url, out var b)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(b) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private (Updater, FakeHttp) Make(byte[] setup, string hashOf)
    {
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(hashOf));
        var files = new Dictionary<string, byte[]>
        {
            [Release.LatestUrl] = Encoding.UTF8.GetBytes(Json()),
            [Base + "DeskCompanion-Setup-0.4.0.exe"] = setup,
            [Base + "SHA256SUMS.txt"] = Encoding.UTF8.GetBytes($"{Release.Sha256(ms)}  DeskCompanion-Setup-0.4.0.exe\n"),
        };
        var h = new FakeHttp(files);
        return (new Updater(new HttpClient(h), new Version(0, 3, 0), UpdateKind.WindowsInstaller, false, Path.Combine(_dir, "updates")), h);
    }

    [Fact]
    public async Task Download_is_checked_and_kept()
    {
        var (u, h) = Make("hello"u8.ToArray(), "hello");
        Assert.True(await u.CheckAsync());
        Assert.Equal(UpdateState.Available, u.State);
        Assert.True(await u.DownloadAsync());
        Assert.Equal("hello", File.ReadAllText(u.File!));
        Assert.True(await u.DownloadAsync()); // already there and correct: not downloaded again
        Assert.Equal(1, h.Downloads);
    }

    [Fact]
    public async Task A_wrong_download_is_deleted()
    {
        var (u, _) = Make("tampered"u8.ToArray(), "hello");
        await u.CheckAsync();
        Assert.False(await u.DownloadAsync());
        Assert.Equal(UpdateState.Failed, u.State);
        Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "updates")));
    }

    [Fact]
    public async Task No_network_is_not_an_error_that_stops_the_app()
    {
        var u = new Updater(new HttpClient(new FakeHttp([])), new Version(0, 3, 0), UpdateKind.WindowsInstaller, false, _dir);
        Assert.False(await u.CheckAsync());
        Assert.Equal(UpdateState.Failed, u.State);
    }
}

public class UpdatePolicyTests
{
    private static AppMoment Quiet => new(AwaySeconds: 60, SettingsOpen: false, FocusTimer: false, Laser: false, NoteWaiting: false, ReadySeconds: 10, IdleSeconds: 0);

    [Fact]
    public void Installs_when_every_companion_has_been_away_for_a_while() => Assert.True(UpdatePolicy.MayInstallNow(Quiet));

    [Fact]
    public void Waits_while_the_user_is_busy_with_the_app()
    {
        Assert.False(UpdatePolicy.MayInstallNow(Quiet with { AwaySeconds = 5 }));
        Assert.False(UpdatePolicy.MayInstallNow(Quiet with { SettingsOpen = true }));
        Assert.False(UpdatePolicy.MayInstallNow(Quiet with { FocusTimer = true }));
        Assert.False(UpdatePolicy.MayInstallNow(Quiet with { Laser = true }));
        Assert.False(UpdatePolicy.MayInstallNow(Quiet with { NoteWaiting = true }));
    }

    [Fact]
    public void After_a_day_a_companion_that_never_leaves_does_not_block_it()
    {
        var always = Quiet with { AwaySeconds = 0, ReadySeconds = 25 * 3600 };
        Assert.False(UpdatePolicy.MayInstallNow(always with { IdleSeconds = 10 }));
        Assert.True(UpdatePolicy.MayInstallNow(always with { IdleSeconds = 600 }));
    }
}
