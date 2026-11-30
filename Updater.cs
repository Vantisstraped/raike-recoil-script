using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace RaikeRecoil;

public sealed record ReleaseInfo(Version Version, string Tag, string DownloadUrl);

/// <summary>
/// Checks the GitHub repo's latest release and swaps the running exe for the new one.
/// A running exe can be renamed on Windows (just not deleted), so the update is:
/// download to .new, rename current to .old, rename .new into place, restart.
/// </summary>
public static class Updater
{
    public const string Repo = "Vantisstraped/raike-recoil-script";
    public const string ReleasesPage = $"https://github.com/{Repo}/releases";
    private const string LatestApi = $"https://api.github.com/repos/{Repo}/releases/latest";
    private const string AssetName = "RaikeRecoil.exe";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("RaikeRecoil-Updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static Version Current => Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private static string? ExePath => Environment.ProcessPath;

    /// <summary>Returns the latest release if it's newer than this build, otherwise null.</summary>
    public static async Task<ReleaseInfo?> CheckAsync()
    {
        using var resp = await Http.GetAsync(LatestApi);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;
        latest = Normalize(latest);
        if (latest <= Current) return null;

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (string.Equals(asset.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase))
                return new ReleaseInfo(latest, tag, asset.GetProperty("browser_download_url").GetString()!);
        }
        return null;
    }

    /// <summary>Downloads the new exe and puts it in place. The caller restarts the app afterwards.</summary>
    public static async Task InstallAsync(ReleaseInfo release, IProgress<int> progress)
    {
        var exe = ExePath ?? throw new InvalidOperationException("Can't find the running exe.");
        var fresh = exe + ".new";
        var old = exe + ".old";

        using (var resp = await Http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            long? total = resp.Content.Headers.ContentLength;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(fresh);
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n));
                done += n;
                if (total > 0) progress.Report((int)(done * 100 / total.Value));
            }
        }

        // Sanity check: a real Windows exe starts with "MZ" and isn't tiny.
        var info = new FileInfo(fresh);
        using (var fs = File.OpenRead(fresh))
        {
            if (info.Length < 100_000 || fs.ReadByte() != 'M' || fs.ReadByte() != 'Z')
            {
                fs.Close();
                File.Delete(fresh);
                throw new InvalidDataException("The downloaded file isn't a valid exe.");
            }
        }

        if (File.Exists(old)) File.Delete(old);
        File.Move(exe, old);
        try
        {
            File.Move(fresh, exe);
        }
        catch
        {
            File.Move(old, exe); // put the original back
            throw;
        }
    }

    public static void Restart()
    {
        if (ExePath is { } exe) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
    }

    /// <summary>Removes the previous exe left behind by an update.</summary>
    public static void CleanupOld()
    {
        try
        {
            if (ExePath is { } exe && File.Exists(exe + ".old")) File.Delete(exe + ".old");
        }
        catch { /* old process may still be closing; next start will get it */ }
    }
}
