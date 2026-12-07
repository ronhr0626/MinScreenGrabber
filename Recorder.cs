using System.Diagnostics;
using System.Text;

namespace ScreenGrab;

/// <summary>
/// Records a screen region with FFmpeg (gdigrab + H.264).
/// Records to MKV first (safe if something crashes), then remuxes to MP4 without re-encoding.
/// </summary>
public sealed class Recorder
{
    private readonly string _ffmpeg;
    private readonly StringBuilder _log = new();
    private Process? _process;
    private string _tempFile = "";
    private string _finalFile = "";

    public Recorder(string ffmpegPath) => _ffmpeg = ffmpegPath;

    public async Task StartAsync(Rectangle region, int fps, int crf, string folder)
    {
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        _finalFile = Path.Combine(folder, $"Video_{stamp}.mp4");
        _tempFile = Path.Combine(folder, $"Video_{stamp}.tmp.mkv");

        var psi = NewStartInfo();
        psi.RedirectStandardInput = true; // used to send 'q' to stop cleanly

        string[] args =
        {
            "-hide_banner", "-y",
            "-f", "gdigrab",
            "-framerate", fps.ToString(),
            "-offset_x", region.X.ToString(),
            "-offset_y", region.Y.ToString(),
            "-video_size", $"{region.Width}x{region.Height}",
            "-draw_mouse", "1",
            "-i", "desktop",
            "-c:v", "libx264",
            "-preset", "ultrafast", // fast enough for real-time capture
            "-crf", crf.ToString(), // lower = better quality, bigger file
            "-pix_fmt", "yuv420p",  // plays everywhere (needs even width/height)
            _tempFile
        };
        foreach (string a in args) psi.ArgumentList.Add(a);

        _process = new Process { StartInfo = psi };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null) lock (_log) _log.AppendLine(e.Data);
        };

        _process.Start();
        _process.BeginErrorReadLine();

        // Give FFmpeg a moment; if it already quit, something is wrong
        await Task.Delay(700);
        if (_process.HasExited)
            throw new InvalidOperationException("FFmpeg stopped right away:\n\n" + LastLogLines());
    }

    /// <summary>Stops recording and returns the path of the saved file.</summary>
    public async Task<string> StopAsync()
    {
        if (_process == null) throw new InvalidOperationException("Not recording.");

        try
        {
            await _process.StandardInput.WriteAsync('q');
            await _process.StandardInput.FlushAsync();
        }
        catch (IOException)
        {
            // Process already gone
        }

        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
        {
            try
            {
                await _process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                _process.Kill(true);
                await _process.WaitForExitAsync();
            }
        }
        _process.Dispose();
        _process = null;

        if (!File.Exists(_tempFile))
            throw new InvalidOperationException("No video was written:\n\n" + LastLogLines());

        // Remux MKV -> MP4 (stream copy, no quality loss)
        var psi = NewStartInfo();
        foreach (string a in new[] { "-hide_banner", "-y", "-i", _tempFile, "-c", "copy", "-movflags", "+faststart", _finalFile })
            psi.ArgumentList.Add(a);

        using var remux = Process.Start(psi)!;
        Task<string> stderr = remux.StandardError.ReadToEndAsync(); // drain to avoid deadlock
        await remux.WaitForExitAsync();
        await stderr;

        if (remux.ExitCode != 0 || !File.Exists(_finalFile))
            return _tempFile; // keep the MKV if conversion failed

        File.Delete(_tempFile);
        return _finalFile;
    }

    private ProcessStartInfo NewStartInfo() => new(_ffmpeg)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardError = true
    };

    private string LastLogLines()
    {
        lock (_log)
        {
            var lines = _log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            return string.Join("\n", lines.TakeLast(8));
        }
    }
}
