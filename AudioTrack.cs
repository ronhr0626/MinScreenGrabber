using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace ScreenGrab;

/// <summary>
/// Records one audio source (computer sound or microphone) to a WAV file.
/// Computer sound (WASAPI loopback) sends nothing while it is silent,
/// so the gaps are filled with silence to keep the audio in sync with the video.
/// </summary>
public sealed class AudioTrack : IDisposable
{
    private readonly IWaveIn _capture;
    private readonly WaveFileWriter _writer;
    private readonly Stopwatch _clock = new();
    private readonly object _lock = new();
    private readonly bool _fillSilence;
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _bytesWritten;
    private bool _disposed;

    public string FilePath { get; }

    private AudioTrack(IWaveIn capture, string filePath, bool fillSilence)
    {
        _capture = capture;
        _fillSilence = fillSilence;
        FilePath = filePath;
        _writer = new WaveFileWriter(filePath, capture.WaveFormat);
        _capture.DataAvailable += OnDataAvailable;
        _capture.RecordingStopped += (_, _) => _stopped.TrySetResult();
    }

    /// <summary>Everything you hear from the speakers/headset.</summary>
    public static AudioTrack ComputerSound(string filePath) =>
        new(new WasapiLoopbackCapture(), filePath, fillSilence: true);

    /// <summary>The default Windows microphone.</summary>
    public static AudioTrack Microphone(string filePath)
    {
        using var enumerator = new MMDeviceEnumerator();
        var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
        return new AudioTrack(new WasapiCapture(device), filePath, fillSilence: true);
    }

    public void Start()
    {
        _clock.Start();
        _capture.StartRecording();
    }

    public async Task StopAsync()
    {
        _capture.StopRecording();
        await Task.WhenAny(_stopped.Task, Task.Delay(3000));

        lock (_lock)
        {
            if (_fillSilence) PadSilenceUntil(_clock.Elapsed);
            _writer.Flush();
        }
        Dispose();
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded == 0) return;

        lock (_lock)
        {
            if (_disposed) return;

            if (_fillSilence)
            {
                // This buffer ends "now", so silence is missing before it
                double bufferSeconds = (double)e.BytesRecorded / _writer.WaveFormat.AverageBytesPerSecond;
                PadSilenceUntil(_clock.Elapsed - TimeSpan.FromSeconds(bufferSeconds));
            }

            _writer.Write(e.Buffer, 0, e.BytesRecorded);
            _bytesWritten += e.BytesRecorded;
        }
    }

    /// <summary>Writes zeros (silence) so the file is as long as the given time.</summary>
    private void PadSilenceUntil(TimeSpan time)
    {
        var format = _writer.WaveFormat;
        long expected = (long)(time.TotalSeconds * format.AverageBytesPerSecond);
        expected -= expected % format.BlockAlign;

        long missing = expected - _bytesWritten;
        long tolerance = format.AverageBytesPerSecond / 20; // ignore gaps under 50 ms
        if (missing <= tolerance) return;

        var silence = new byte[Math.Min(missing, format.AverageBytesPerSecond)];
        while (missing > 0)
        {
            int chunk = (int)Math.Min(missing, silence.Length);
            chunk -= chunk % format.BlockAlign;
            if (chunk <= 0) break;
            _writer.Write(silence, 0, chunk);
            _bytesWritten += chunk;
            missing -= chunk;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _writer.Dispose();
        }
        _capture.Dispose();
    }
}
