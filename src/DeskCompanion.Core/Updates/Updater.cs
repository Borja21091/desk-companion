namespace DeskCompanion.Core.Updates;

public enum UpdateState { Idle, Checking, Available, Downloading, Ready, Failed }

/// <summary>Checks GitHub for a newer release and downloads it. Installing is left to the app (it differs per system).</summary>
public sealed class Updater(HttpClient http, Version current, UpdateKind kind, bool arm64, string folder)
{
    public UpdateState State { get; private set; }
    public Release? Latest { get; private set; }
    /// <summary>The checked download, once <see cref="State"/> is Ready.</summary>
    public string? File { get; private set; }
    public string? Error { get; private set; }
    public double Progress { get; private set; }
    public DateTime LastCheckUtc { get; private set; }
    public UpdateKind Kind => kind;
    public Version Current => current;
    public event Action? Changed;

    /// <summary>A user agent with the app version only: no other information leaves the computer.</summary>
    public static HttpClient Client(Version v)
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"DeskCompanion/{v.ToString(3)}");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    private void Set(UpdateState s, string? error = null)
    {
        State = s;
        Error = error;
        Changed?.Invoke();
    }

    /// <summary>True when a newer release exists.</summary>
    public async Task<bool> CheckAsync(CancellationToken ct = default)
    {
        if (State is UpdateState.Checking or UpdateState.Downloading) return State == UpdateState.Available;
        Set(UpdateState.Checking);
        try
        {
            var json = await http.GetStringAsync(Release.LatestUrl, ct);
            LastCheckUtc = DateTime.UtcNow;
            Latest = Release.Parse(json);
            bool newer = Latest?.IsNewerThan(current) == true;
            Set(newer ? UpdateState.Available : UpdateState.Idle);
            return newer;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            LastCheckUtc = DateTime.UtcNow;
            Set(UpdateState.Failed, "Could not reach GitHub: " + e.Message);
            return false;
        }
    }

    /// <summary>Downloads the file for this installation and checks it against the release's checksums.</summary>
    public async Task<bool> DownloadAsync(CancellationToken ct = default)
    {
        if (Latest is not { } r || r.AssetFor(kind, arm64) is not { } asset || r.Checksums is not { } sums)
        {
            Set(UpdateState.Failed, "This release has no update file for this installation.");
            return false;
        }
        Set(UpdateState.Downloading);
        string target = Path.Combine(folder, asset.Name), part = target + ".part";
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.EnumerateFiles(folder).Where(f => Path.GetFileName(f) != asset.Name)) TryDelete(old);
            string? expected = Release.ExpectedHash(await http.GetStringAsync(sums.Url, ct), asset.Name);
            if (expected is null) { Set(UpdateState.Failed, "The release has no checksum for " + asset.Name); return false; }
            if (System.IO.File.Exists(target) && Matches(target, expected)) return Done(target);
            using (var response = await http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? asset.Size;
                await using var src = await response.Content.ReadAsStreamAsync(ct);
                await using var dst = System.IO.File.Create(part);
                var buffer = new byte[81920];
                long done = 0;
                for (int n; (n = await src.ReadAsync(buffer, ct)) > 0;)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                    done += n;
                    if (total > 0) Progress = (double)done / total;
                }
            }
            if (!Matches(part, expected))
            {
                TryDelete(part);
                Set(UpdateState.Failed, "The download did not match its checksum and was deleted.");
                return false;
            }
            System.IO.File.Move(part, target, true);
            return Done(target);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            TryDelete(part);
            Set(UpdateState.Failed, "Download failed: " + e.Message);
            return false;
        }
    }

    private bool Done(string file)
    {
        File = file;
        Progress = 1;
        Set(UpdateState.Ready);
        return true;
    }

    private static bool Matches(string file, string hash)
    {
        using var s = System.IO.File.OpenRead(file);
        return Release.Sha256(s) == hash;
    }

    private static void TryDelete(string f)
    {
        try { System.IO.File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
