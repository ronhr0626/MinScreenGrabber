using System.ComponentModel;
using System.Diagnostics;

namespace ScreenGrab;

/// <summary>Installs or updates FFmpeg with winget, or opens the official download page.</summary>
public static class FfmpegInstaller
{
    public const string DownloadPage = "https://www.gyan.dev/ffmpeg/builds/";

    private const string WingetFlags = "--id Gyan.FFmpeg -e --accept-source-agreements --accept-package-agreements";

    /// <summary>Runs "winget install Gyan.FFmpeg". Returns false if it failed.</summary>
    public static Task<bool> InstallWithWingetAsync() => RunWingetAsync("install " + WingetFlags);

    /// <summary>Runs "winget upgrade Gyan.FFmpeg". Returns false if it failed.</summary>
    public static Task<bool> UpgradeWithWingetAsync() => RunWingetAsync("upgrade " + WingetFlags);

    /// <summary>Runs "winget uninstall Gyan.FFmpeg". Returns false if it failed.</summary>
    public static Task<bool> UninstallWithWingetAsync() =>
        RunWingetAsync("uninstall --id Gyan.FFmpeg -e --accept-source-agreements");

    /// <summary>Runs winget in its own console window and waits for it.</summary>
    private static async Task<bool> RunWingetAsync(string arguments)
    {
        var psi = new ProcessStartInfo("winget")
        {
            Arguments = arguments,
            UseShellExecute = true // own window, so the user can follow the progress
        };

        try
        {
            using var process = Process.Start(psi);
            if (process == null) return false;
            await process.WaitForExitAsync();
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false; // winget not available on this PC
        }
    }

    public static void OpenDownloadPage()
    {
        Process.Start(new ProcessStartInfo(DownloadPage) { UseShellExecute = true });
    }
}
