using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ScreenGrab;

/// <summary>
/// Checks gyan.dev for a newer FFmpeg release.
/// The check is limited to once per 20 minutes (remembered between app restarts).
/// </summary>
public static class UpdateChecker
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(20);

    private const string ReleaseVersionUrl = "https://www.gyan.dev/ffmpeg/builds/release-version";

    private static readonly HttpClient Http = CreateHttpClient();

    private static readonly string StampFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MinScreenGrabber", "last-update-check.txt");

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MinScreenGrabber/1.0");
        return client;
    }

    // ---------- Cooldown ----------

    /// <summary>Time left before the next check is allowed (zero = allowed now).</summary>
    public static TimeSpan CooldownRemaining()
    {
        try
        {
            if (!File.Exists(StampFile)) return TimeSpan.Zero;
            var last = DateTime.Parse(File.ReadAllText(StampFile).Trim(), null,
                System.Globalization.DateTimeStyles.RoundtripKind);
            var left = last + Cooldown - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
        catch
        {
            return TimeSpan.Zero; // broken stamp file: just allow the check
        }
    }

    public static void MarkChecked()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StampFile)!);
        File.WriteAllText(StampFile, DateTime.UtcNow.ToString("o"));
    }

    // ---------- Versions ----------

    /// <summary>Latest FFmpeg release on gyan.dev, e.g. "9.0.2".</summary>
    public static async Task<string> GetLatestReleaseAsync()
    {
        string text = await Http.GetStringAsync(ReleaseVersionUrl);
        return text.Trim();
    }

    /// <summary>Installed FFmpeg version from "ffmpeg -version", e.g. "9.0.2-essentials_build-www.gyan.dev".</summary>
    public static async Task<string> GetInstalledVersionAsync(string ffmpegPath)
    {
        var psi = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };
        psi.ArgumentList.Add("-version");

        using var process = Process.Start(psi)!;
        string output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        var match = Regex.Match(output, @"ffmpeg version (\S+)");
        return match.Success ? match.Groups[1].Value : "unknown";
    }

    /// <summary>True if the latest release is newer than the installed version.</summary>
    public static bool IsNewer(string latest, string installed)
    {
        var a = ParseVersion(latest);
        var b = ParseVersion(installed);
        if (a == null || b == null) return false; // e.g. a git build: can't compare safely
        return a > b;
    }

    private static Version? ParseVersion(string text)
    {
        var match = Regex.Match(text, @"^\d+(\.\d+)*");
        if (!match.Success) return null;
        string v = match.Value.Contains('.') ? match.Value : match.Value + ".0";
        return Version.TryParse(v, out var version) ? version : null;
    }
}
