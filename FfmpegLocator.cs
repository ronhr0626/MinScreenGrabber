namespace ScreenGrab;

/// <summary>Finds ffmpeg.exe next to the app, on PATH, or in the winget links folder.</summary>
public static class FfmpegLocator
{
    public static string? Find()
    {
        // 1. Next to ScreenGrab.exe
        string local = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(local)) return local;

        // 2. PATH (process + user PATH, so a fresh winget install works without restarting)
        string path = (Environment.GetEnvironmentVariable("PATH") ?? "") + Path.PathSeparator +
                      (Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "");

        foreach (string dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(dir.Trim().Trim('"'), "ffmpeg.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException)
            {
                // Ignore malformed PATH entries
            }
        }

        // 3. winget's shim folder
        string winget = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WinGet", "Links", "ffmpeg.exe");
        return File.Exists(winget) ? winget : null;
    }
}
