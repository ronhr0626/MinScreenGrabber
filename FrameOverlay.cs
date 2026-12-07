namespace ScreenGrab;

/// <summary>
/// Red click-through border drawn just OUTSIDE the recorded area,
/// so it shows what is being recorded without ending up in the video.
/// </summary>
public sealed class FrameOverlay : Form
{
    private const int Thickness = 3;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    public FrameOverlay(Rectangle recordRegion)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = Rectangle.Inflate(recordRegion, Thickness, Thickness);
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta; // magenta pixels become see-through
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE; // mouse clicks pass through
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        CaptureExclusion.Apply(Handle); // never shows up in a video
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var outer = ClientRectangle;
        e.Graphics.FillRectangle(Brushes.Red, outer);
        using var hole = new SolidBrush(Color.Magenta);
        e.Graphics.FillRectangle(hole, Rectangle.Inflate(outer, -Thickness, -Thickness));
    }
}
