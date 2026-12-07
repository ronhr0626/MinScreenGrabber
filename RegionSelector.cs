namespace ScreenGrab;

/// <summary>
/// Shows a frozen screenshot of the whole desktop, dimmed.
/// The user drags out a rectangle; the selected part is shown undimmed.
/// </summary>
public sealed class RegionSelector : Form
{
    private const int MinSize = 4;

    private readonly Bitmap _shot;
    private readonly SolidBrush _dim = new(Color.FromArgb(110, 0, 0, 0));
    private readonly Font _bigFont = new("Segoe UI", 14, FontStyle.Bold);
    private Point _start;
    private Rectangle _current;
    private bool _dragging;

    /// <summary>Selected area in screenshot (bitmap) pixel coordinates.</summary>
    public Rectangle SelectedArea { get; private set; }

    public RegionSelector(Bitmap desktopShot)
    {
        _shot = desktopShot;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen; // covers all monitors
        TopMost = true;
        ShowInTaskbar = false;
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        KeyPreview = true;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate(); // make sure Esc works right away
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            DialogResult = DialogResult.Cancel;
            return;
        }
        _dragging = true;
        _start = e.Location;
        _current = Rectangle.Empty;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_dragging) return;
        _current = Rectangle.FromLTRB(
            Math.Min(_start.X, e.X), Math.Min(_start.Y, e.Y),
            Math.Max(_start.X, e.X), Math.Max(_start.Y, e.Y));
        _current.Intersect(new Rectangle(Point.Empty, _shot.Size)); // stay inside the screenshot
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;

        if (_current.Width >= MinSize && _current.Height >= MinSize)
        {
            SelectedArea = _current;
            DialogResult = DialogResult.OK;
        }
        else
        {
            _current = Rectangle.Empty;
            Invalidate();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Everything is drawn in OnPaint (avoids flicker)
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var full = new Rectangle(Point.Empty, _shot.Size);

        // Explicit size so the bitmap is never DPI-scaled
        g.DrawImage(_shot, full, full, GraphicsUnit.Pixel);
        g.FillRectangle(_dim, full);

        if (_current.IsEmpty)
        {
            g.DrawString("Drag to select an area  -  Esc or right-click to cancel",
                _bigFont, Brushes.White, 20, 20);
            return;
        }

        // Selected part undimmed + orange frame + size label
        g.DrawImage(_shot, _current, _current, GraphicsUnit.Pixel);
        using var pen = new Pen(Color.Orange, 2);
        g.DrawRectangle(pen, _current);

        int textY = Math.Max(0, _current.Y - 30);
        g.DrawString($"{_current.Width} x {_current.Height}", _bigFont, Brushes.White, _current.X, textY);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dim.Dispose();
            _bigFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
