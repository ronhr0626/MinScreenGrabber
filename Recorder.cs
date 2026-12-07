using System.Diagnostics;
using System.Text;

namespace ScreenGrab;

/// <summary>
/// Records a screen region with FFmpeg (gdigrab + H.264), plus optional computer sound and microphone.
/// Video goes to MKV first (safe if something crashes); on stop, video and audio are combined into one MP4.
/// </summary>
public sealed class Recorder
{
    private readonly string _ffmpeg;
    private readonly StringBuilder _log = new();
    private readonly List<AudioTrack> _audio = new();
    private TaskCompletionSource _captureStarted = new();
    private Process? _process;
    private string _tempVideo = "";
    private string _finalFile = "";

    /// <summary>Problems with audio devices (recording still works without them).</summary>
    public List<string> Warnings { get; } = new();

    public Recorder(string ffmpegPath) => _ffmpeg = ffmpegPath;

    public async Task StartAsync(Rectangle region, int fps, int crf, string folder, bool computerSound, bool microphone)
    {
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        _finalFile = Path.Combine(folder, $"Video_{stamp}.mp4");
        _tempVideo = Path.Combine(folder, $"Video_{stamp}.tmp.mkv");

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
            _tempVideo
        };
        foreach (string a in args) psi.ArgumentList.Add(a);

        _captureStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _process = new Process { StartInfo = psi };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (_log) _log.AppendLine(e.Data);
            // FFmpeg prints this when the capture is actually running
            if (e.Data.Contains("Press [q]")) _captureStarted.TrySetResult();
        };

        _process.Start();
        _process.BeginErrorReadLine();

        // Wait until FFmpeg really records, so the sound starts at the same time
        await Task.WhenAny(_captureStarted.Task, Task.Delay(3000));
        if (_process.HasExited)
            throw new InvalidOperationException("FFmpeg stopped right away:\n\n" + LastLogLines());

        if (computerSound) TryStartAudio(() => AudioTrack.ComputerSound(Path.Combine(folder, $"Video_{stamp}.sound.wav")), "computer sound");
        if (microphone) TryStartAudio(() => AudioTrack.Microphone(Path.Combine(folder, $"Video_{stamp}.mic.wav")), "microphone");
    }

    private void TryStartAudio(Func<AudioTrack> create, string name)
    {
        try
        {
            var track = create();
            track.Start();
            _audio.Add(track);
        }
        catch (Exception ex)
        {
            Warnings.Add($"No {name}: {ex.Message}");
        }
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

        // Stop sound at the same moment as the video
        foreach (var track in _audio) await track.StopAsync();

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

        if (!File.Exists(_tempVideo))
            throw new InvalidOperationException("No video was written:\n\n" + LastLogLines());

        var audioFiles = _audio
            .Select(t => t.FilePath)
            .Where(f => File.Exists(f) && new FileInfo(f).Length > 1000)
            .ToList();

        bool ok = await CombineAsync(audioFiles);
        if (!ok) return _tempVideo; // keep the raw video if combining failed

        File.Delete(_tempVideo);
        foreach (var track in _audio)
        {
            try { File.Delete(track.FilePath); } catch (IOException) { }
        }
        return _finalFile;
    }

    /// <summary>Video (copied, no quality loss) + sound (AAC) -> MP4.</summary>
    private async Task<bool> CombineAsync(List<string> audioFiles)
    {
        var psi = NewStartInfo();
        var a = psi.ArgumentList;
        a.Add("-hide_banner"); a.Add("-y");
        a.Add("-i"); a.Add(_tempVideo);
        foreach (string f in audioFiles) { a.Add("-i"); a.Add(f); }

        a.Add("-map"); a.Add("0:v");
        if (audioFiles.Count == 1)
        {
            a.Add("-map"); a.Add("1:a");
            a.Add("-af"); a.Add("apad"); // never shorter than the video
        }
        else if (audioFiles.Count == 2)
        {
            // Mix computer sound and microphone into one track
            a.Add("-filter_complex"); a.Add("[1:a][2:a]amix=inputs=2:duration=longest:normalize=0,apad[aout]");
            a.Add("-map"); a.Add("[aout]");
        }

        a.Add("-c:v"); a.Add("copy");
        if (audioFiles.Count > 0)
        {
            a.Add("-c:a"); a.Add("aac");
            a.Add("-b:a"); a.Add("192k");
            a.Add("-shortest"); // cut the audio to the video length
        }
        a.Add("-movflags"); a.Add("+faststart");
        a.Add(_finalFile);

        using var p = Process.Start(psi)!;
        Task<string> stderr = p.StandardError.ReadToEndAsync(); // drain to avoid deadlock
        await p.WaitForExitAsync();
        string errors = await stderr;

        if (p.ExitCode != 0 || !File.Exists(_finalFile))
        {
            lock (_log) _log.AppendLine(errors);
            return false;
        }
        return true;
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
