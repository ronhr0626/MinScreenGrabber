using System.Drawing.Drawing2D;

namespace ScreenGrab;

/// <summary>
/// Small always-on-top button at the screen edge.
/// Left-click: take screenshot. Drag: move it (snaps to nearest left/right edge).
/// Right-click: menu.
/// </summary>
public sealed class FloatingLauncher : Form
{
    private const int ButtonSize = 52;
    private const int DragThreshold = 4;

    private readonly MainForm _main;
    private readonly ContextMenuStrip _menu = new();
    private Point _mouseDownScreen;
    private Point _formStart;
    private bool _mouseDown;
    private bool _dragging;
    private bool _hover;
    private bool _recording;
    private readonly ToolStripMenuItem _videoItem;

    public FloatingLauncher(MainForm main)
    {
        _main = main;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(32, 32, 36);
        Opacity = 0.9;
        Size = new Size(ButtonSize, ButtonSize);
        Cursor = Cursors.Hand;

        // Start at the right edge, vertically centred
        Rectangle wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width, wa.Top + (wa.Height - Height) / 2);

        _menu.Items.Add("Take screenshot", null, async (_, _) => await _main.CaptureAsync());
        _videoItem = new ToolStripMenuItem("Take video", null, async (_, _) => await _main.ToggleVideoAsync());
        _menu.Items.Add(_videoItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Open screenshots folder", null, (_, _) => _main.OpenFolder());
        _menu.Items.Add("Open videos folder", null, (_, _) => _main.OpenVideoFolder());
        _menu.Items.Add("Settings...", null, (_, _) => _main.ShowSettings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => _main.ExitApp());

        var tip = new ToolTip();
        tip.SetToolTip(this, "Click: screenshot (or stop video)\nDrag: move\nRight-click: menu / record video");
    }

    // Don't steal focus from the app you're working in
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x80; // hides it from Alt+Tab
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        CaptureExclusion.Apply(Handle); // never shows up in a video
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // Rounded corners
        using var path = RoundedRect(new Rectangle(0, 0, Width, Height), 12);
        Region = new Region(path);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            _menu.Show(this, e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;

        _mouseDown = true;
        _dragging = false;
        _mouseDownScreen = Cursor.Position;
        _formStart = Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_mouseDown) return;

        Point now = Cursor.Position;
        int dx = now.X - _mouseDownScreen.X;
        int dy = now.Y - _mouseDownScreen.Y;

        if (!_dragging && (Math.Abs(dx) > DragThreshold || Math.Abs(dy) > DragThreshold))
            _dragging = true;

        if (_dragging)
            Location = new Point(_formStart.X + dx, _formStart.Y + dy);
    }

    protected override async void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !_mouseDown) return;
        _mouseDown = false;

        if (_dragging)
        {
            SnapToEdge();
            _dragging = false;
        }
        else
        {
            // Plain click: stop video if recording, otherwise screenshot
            if (_main.IsRecording) await _main.ToggleVideoAsync();
            else await _main.CaptureAsync();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    /// <summary>Switches between camera icon and red stop icon.</summary>
    public void SetRecording(bool recording)
    {
        _recording = recording;
        _videoItem.Text = recording ? "Stop video" : "Take video";
        Invalidate();
    }

    private void SnapToEdge()
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        int centerX = Left + Width / 2;
        int x = centerX < wa.Left + wa.Width / 2 ? wa.Left : wa.Right - Width;
        int y = Math.Clamp(Top, wa.Top, wa.Bottom - Height);
        Location = new Point(x, y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (_hover)
        {
            using var hoverBrush = new SolidBrush(Color.FromArgb(60, 60, 68));
            g.FillRectangle(hoverBrush, ClientRectangle);
        }

        float s = Width / 52f;

        if (_recording)
        {
            // Red "stop" square while recording
            using var red = new SolidBrush(Color.Red);
            g.FillRectangle(red, 17 * s, 17 * s, 18 * s, 18 * s);
            return;
        }

        // Simple camera icon, scaled to the button size
        using var pen = new Pen(Color.Orange, 2.5f * s);
        using var body = RoundedRect(Rectangle.Round(new RectangleF(11 * s, 17 * s, 30 * s, 21 * s)), (int)(4 * s));
        g.DrawPath(pen, body);
        g.DrawRectangle(pen, 20 * s, 13 * s, 12 * s, 4 * s);   // top bump
        g.DrawEllipse(pen, 20 * s, 21 * s, 12 * s, 12 * s);    // lens
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }
}
