using System.Diagnostics;

namespace ScreenGrab;

/// <summary>
/// Small popup in the bottom-right corner after saving: Open the file or Show it in its folder.
/// Closes by itself after a few seconds.
/// </summary>
public sealed class SavedToast : Form
{
    private readonly System.Windows.Forms.Timer _autoClose = new() { Interval = 8000 };

    public SavedToast(string title, string filePath)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(32, 32, 36);
        Size = new Size(330, 96);

        var titleLabel = new Label
        {
            Text = title,
            ForeColor = Color.Orange,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            Location = new Point(12, 8),
            Size = new Size(280, 22)
        };

        var nameLabel = new Label
        {
            Text = Path.GetFileName(filePath),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9),
            Location = new Point(12, 30),
            Size = new Size(306, 20),
            AutoEllipsis = true
        };

        var closeButton = MakeButton("✕", new Point(296, 4), new Size(28, 24));
        closeButton.Click += (_, _) => Close();

        var openButton = MakeButton("Open", new Point(12, 56), new Size(90, 30));
        openButton.Click += (_, _) =>
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
            Close();
        };

        var folderButton = MakeButton("Show in folder", new Point(110, 56), new Size(130, 30));
        folderButton.Click += (_, _) =>
        {
            Process.Start("explorer.exe", $"/select,\"{filePath}\"");
            Close();
        };

        Controls.AddRange(new Control[] { titleLabel, nameLabel, closeButton, openButton, folderButton });

        Rectangle wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);

        // Stay open while the mouse is over it
        _autoClose.Tick += (_, _) =>
        {
            if (!Bounds.Contains(Cursor.Position)) Close();
        };
        _autoClose.Start();
    }

    private static Button MakeButton(string text, Point location, Size size)
    {
        var b = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = Color.FromArgb(60, 60, 68),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x80;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        CaptureExclusion.Apply(Handle); // never ends up in a recording
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _autoClose.Stop();
            _autoClose.Dispose();
        }
        base.Dispose(disposing);
    }
}
