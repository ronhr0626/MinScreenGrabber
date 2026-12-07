using System.Diagnostics;

namespace ScreenGrab;

/// <summary>
/// Small bar shown only while recording: blinking REC dot, elapsed time and a Stop button.
/// Placed just outside the recorded area and hidden from the video.
/// </summary>
public sealed class RecordingBar : Form
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 250 };
    private readonly Label _timeLabel;
    private bool _dotVisible = true;

    public event Action? StopClicked;

    public RecordingBar(Rectangle recordRegion)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(32, 32, 36);
        Size = new Size(210, 40);
        DoubleBuffered = true;

        _timeLabel = new Label
        {
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(30, 0),
            Size = new Size(95, 40),
            Text = "REC 00:00"
        };

        var stopButton = new Button
        {
            Text = "■ Stop",
            ForeColor = Color.White,
            BackColor = Color.FromArgb(200, 30, 30),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            Location = new Point(128, 6),
            Size = new Size(76, 28),
            Cursor = Cursors.Hand
        };
        stopButton.FlatAppearance.BorderSize = 0;
        stopButton.Click += (_, _) => StopClicked?.Invoke();

        Controls.Add(_timeLabel);
        Controls.Add(stopButton);

        Location = PickLocation(recordRegion);

        _timer.Tick += (_, _) =>
        {
            TimeSpan t = _clock.Elapsed;
            _timeLabel.Text = $"REC {(int)t.TotalMinutes:00}:{t.Seconds:00}";
            _dotVisible = !_dotVisible;
            Invalidate(new Rectangle(0, 0, 30, Height));
        };
        _timer.Start();
    }

    /// <summary>Below the area if there is room, otherwise above, otherwise inside at the top.</summary>
    private Point PickLocation(Rectangle region)
    {
        Rectangle wa = Screen.FromRectangle(region).WorkingArea;
        const int gap = 8;

        int x = region.X + (region.Width - Width) / 2;
        x = Math.Clamp(x, wa.Left, wa.Right - Width);

        int y = region.Bottom + gap;
        if (y + Height > wa.Bottom) y = region.Top - Height - gap;
        if (y < wa.Top) y = wa.Top + gap; // full screen: inside (hidden from video anyway)

        return new Point(x, y);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x80; // not in Alt+Tab
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        CaptureExclusion.Apply(Handle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!_dotVisible) return;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var red = new SolidBrush(Color.Red);
        e.Graphics.FillEllipse(red, 10, 13, 14, 14);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }
}
