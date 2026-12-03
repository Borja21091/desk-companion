using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace DeskCompanion.Core.Updates;

/// <summary>How a running copy can be updated.</summary>
public enum UpdateKind
{
    /// <summary>Installed with the Windows installer: download the installer and run it silently.</summary>
    WindowsInstaller,
    /// <summary>A macOS app: download the zip and replace the app.</summary>
    MacApp,
    /// <summary>Portable exe, Linux, or anything else: show the release page only.</summary>
    NotifyOnly,
}

public sealed record ReleaseAsset(string Name, string Url, long Size);

/// <summary>A published release, from the GitHub API.</summary>
public sealed record Release(Version Version, string Tag, string Notes, string PageUrl, IReadOnlyList<ReleaseAsset> Assets)
{
    public const string Owner = "Borja21091", Repository = "desk-companion";
    public static readonly string LatestUrl = $"https://api.github.com/repos/{Owner}/{Repository}/releases/latest";
    public const string ChecksumFile = "SHA256SUMS.txt";

    /// <summary>Reads the JSON of <c>releases/latest</c>. Null for drafts, prereleases, or tags that are not versions.</summary>
    public static Release? Parse(string json)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            var r = d.RootElement;
            if (r.ValueKind != JsonValueKind.Object) return null;
            if (r.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True) return null;
            if (r.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True) return null;
            string tag = r.GetProperty("tag_name").GetString() ?? "";
            if (ParseVersion(tag) is not { } v) return null;
            var assets = new List<ReleaseAsset>();
            if (r.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var a in list.EnumerateArray())
                {
                    string? name = a.GetProperty("name").GetString(), url = a.GetProperty("browser_download_url").GetString();
                    if (name is not null && url is not null && IsTrusted(url)) assets.Add(new(name, url, a.TryGetProperty("size", out var s) ? s.GetInt64() : 0));
                }
            string page = r.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
            if (!IsTrusted(page)) page = $"https://github.com/{Owner}/{Repository}/releases";
            return new Release(v, tag, r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "", page, assets);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Only files of this repository on github.com are downloaded.</summary>
    private static bool IsTrusted(string url) =>
        url.StartsWith($"https://github.com/{Owner}/{Repository}/", StringComparison.OrdinalIgnoreCase);

    /// <summary>"v1.2.3" or "1.2.3" (three numbers; a suffix such as "-beta" makes it not a release).</summary>
    public static Version? ParseVersion(string text)
    {
        text = text.Trim();
        if (text.StartsWith('v') || text.StartsWith('V')) text = text[1..];
        var parts = text.Split('.');
        if (parts.Length != 3) return null;
        var n = new int[3];
        for (int i = 0; i < 3; i++)
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return null;
        return new Version(n[0], n[1], n[2]);
    }

    public bool IsNewerThan(Version current) => Version > new Version(current.Major, current.Minor, Math.Max(0, current.Build));

    /// <summary>The file that updates this kind of installation, if the release has it.</summary>
    public ReleaseAsset? AssetFor(UpdateKind kind, bool arm64) => kind switch
    {
        UpdateKind.WindowsInstaller => Assets.FirstOrDefault(a => a.Name == $"DeskCompanion-Setup-{Version.ToString(3)}.exe"),
        UpdateKind.MacApp => Assets.FirstOrDefault(a => a.Name == $"DeskCompanion-{Version.ToString(3)}-osx-{(arm64 ? "arm64" : "x64")}.zip"),
        _ => null,
    };

    public ReleaseAsset? Checksums => Assets.FirstOrDefault(a => a.Name == ChecksumFile);

    /// <summary>The expected SHA-256 of a file, from a <c>sha256sum</c> list ("hash  name" per line).</summary>
    public static string? ExpectedHash(string sums, string file)
    {
        foreach (var line in sums.Split('\n'))
        {
            var p = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 2 && p[1].TrimStart('*').Trim() == file && p[0].Length == 64 && p[0].All(Uri.IsHexDigit)) return p[0].ToLowerInvariant();
        }
        return null;
    }

    public static string Sha256(Stream s) => Convert.ToHexStringLower(SHA256.HashData(s));
}
