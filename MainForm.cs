using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ScreenGrab;

public sealed class MainForm : Form
{
    private const int WM_HOTKEY = 0x0312;
    private const int HotkeyF9 = 1;
    private const int HotkeyPrintScreen = 2;
    private const int HotkeyF10 = 3;
    private const int HotkeyEscape = 4; // only registered while recording
    private const int HotkeyShiftPrintScreen = 5;
    private const uint MOD_SHIFT = 0x4;
    private const uint MOD_NOREPEAT = 0x4000; // holding the key down does not repeat
    private const int VideoCrf = 20; // H.264 quality: 18 = near lossless, 23 = default, 28 = small files

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly TextBox _folderBox = new() { Width = 300 };
    private readonly TextBox _videoFolderBox = new() { Width = 300 };
    private readonly CheckBox _clipboardBox = new() { Text = "Also copy screenshots to clipboard", AutoSize = true, Checked = true };
    private readonly CheckBox _computerSoundBox = new() { Text = "Record computer sound", AutoSize = true, Checked = true };
    private readonly CheckBox _micBox = new() { Text = "Record microphone", AutoSize = true };
    private readonly ComboBox _fpsBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
    private readonly Button _videoButton = new() { Text = "Take video  (Shift+PrtSc / F10)", AutoSize = true, Padding = new Padding(6) };
    private readonly Button _fixPrtScButton = new() { Text = "Let MinScreenGrabber use PrtSc...", AutoSize = true, Padding = new Padding(6), Visible = false };
    private readonly Button _updateButton = new() { AutoSize = true, Padding = new Padding(6) };
    private readonly System.Windows.Forms.Timer _cooldownTimer = new() { Interval = 30_000 };
    private readonly Label _statusLabel = new() { AutoSize = true, MaximumSize = new Size(460, 0), Text = "Ready" };

    private FloatingLauncher? _launcher;
    private readonly TaskbarButtons _taskbar = new();
    private Recorder? _recorder;
    private FrameOverlay? _frame;
    private RecordingBar? _bar;
    private SavedToast? _toast;
    private bool _prtScRegistered;
    private bool _busy;

    public bool IsRecording => _recorder != null;

    public MainForm()
    {
        Text = "MinScreenGrabber";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(10);
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            // Default icon is fine
        }

        _folderBox.Text = DefaultFolder("Skjermbilder", Environment.SpecialFolder.MyPictures);
        _videoFolderBox.Text = DefaultFolder("Skjermopptak", Environment.SpecialFolder.MyVideos);
        _fpsBox.Items.AddRange(new object[] { 15, 30, 60 });
        _fpsBox.SelectedIndex = 1; // 30 fps

        var browseButton = new Button { Text = "Browse...", AutoSize = true };
        browseButton.Click += (_, _) => BrowseFolder(_folderBox, "Choose folder for screenshots");

        var browseVideoButton = new Button { Text = "Browse...", AutoSize = true };
        browseVideoButton.Click += (_, _) => BrowseFolder(_videoFolderBox, "Choose folder for videos");

        var captureButton = new Button { Text = "Take screenshot  (PrtSc / F9)", AutoSize = true, Padding = new Padding(6) };
        captureButton.Click += async (_, _) => await CaptureAsync();

        _videoButton.Click += async (_, _) => await ToggleVideoAsync();

        var openButton = new Button { Text = "Open screenshots", AutoSize = true, Padding = new Padding(6) };
        openButton.Click += (_, _) => OpenFolder();

        var openVideoButton = new Button { Text = "Open videos", AutoSize = true, Padding = new Padding(6) };
        openVideoButton.Click += (_, _) => OpenVideoFolder();

        var root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        root.Controls.Add(Row(FixedLabel("Pictures:"), _folderBox, browseButton));
        root.Controls.Add(Row(FixedLabel("Videos:"), _videoFolderBox, browseVideoButton));
        root.Controls.Add(Row(FixedLabel("Video fps:"), _fpsBox));
        root.Controls.Add(Row(_computerSoundBox, _micBox));
        root.Controls.Add(Row(_clipboardBox));
        root.Controls.Add(Row(captureButton, _videoButton));
        _fixPrtScButton.Click += (_, _) => OpenPrintScreenSettings();
        root.Controls.Add(Row(_fixPrtScButton));
        root.Controls.Add(Row(openButton, openVideoButton));
        var uninstallButton = new Button { Text = "Uninstall FFmpeg", AutoSize = true, Padding = new Padding(6) };
        uninstallButton.Click += async (_, _) => await UninstallFfmpegAsync();
        root.Controls.Add(Row(_updateButton, uninstallButton));
        root.Controls.Add(_statusLabel);
        Controls.Add(root);

        // FFmpeg update check, max once per 20 minutes
        _updateButton.Click += async (_, _) => await CheckForUpdateAsync();
        _cooldownTimer.Tick += (_, _) =>
        {
            RefreshUpdateButton();
            if (!_prtScRegistered) RegisterPrintScreenKeys(); // retry after the user changed the Windows setting
        };
        _cooldownTimer.Start();
        RefreshUpdateButton();
    }

    private static Label FixedLabel(string text) =>
        new() { Text = text, AutoSize = false, Width = 70, Height = 23, TextAlign = ContentAlignment.MiddleLeft };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        row.Controls.AddRange(controls);
        return row;
    }

    private static string DefaultFolder(string name, Environment.SpecialFolder fallback)
    {
        // Prefer the D: drive if it exists
        if (Directory.Exists(@"D:\")) return Path.Combine(@"D:\", name);
        return Path.Combine(Environment.GetFolderPath(fallback), name);
    }

    private string Folder => _folderBox.Text.Trim();
    private string VideoFolder => _videoFolderBox.Text.Trim();

    // ---------- Screenshot ----------

    public async Task CaptureAsync()
    {
        if (_busy || IsRecording) return;
        _busy = true;

        bool wasVisible = Visible && WindowState != FormWindowState.Minimized;
        try
        {
            using Bitmap desktop = await GrabDesktopAsync(wasVisible);
            Rectangle? area = SelectArea(desktop);
            if (area == null)
            {
                _statusLabel.Text = "Cancelled";
                return;
            }

            using Bitmap cropped = desktop.Clone(area.Value, PixelFormat.Format24bppRgb);
            string path = ScreenCapture.SavePng(cropped, Folder);

            if (_clipboardBox.Checked) Clipboard.SetImage(cropped);

            _statusLabel.Text = $"Saved: {Path.GetFileName(path)}  ({cropped.Width} x {cropped.Height})";
            ShowToast("Screenshot saved", path);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Error: " + ex.Message;
        }
        finally
        {
            RestoreWindows(wasVisible);
            _busy = false;
        }
    }

    // ---------- Video ----------

    public async Task ToggleVideoAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            if (IsRecording) await StopVideoAsync();
            else await StartVideoAsync();
        }
        finally
        {
            _busy = false;
            UpdateVideoUi();
        }
    }

    private async Task StartVideoAsync()
    {
        string? ffmpeg = await EnsureFfmpegAsync();
        if (ffmpeg == null) return;

        bool wasVisible = Visible && WindowState != FormWindowState.Minimized;
        Rectangle? area;
        try
        {
            using Bitmap desktop = await GrabDesktopAsync(wasVisible);
            area = SelectArea(desktop);
        }
        finally
        {
            RestoreWindows(wasVisible);
        }

        if (area == null)
        {
            _statusLabel.Text = "Cancelled";
            return;
        }

        // Bitmap coords -> screen coords; H.264 needs even width/height
        Rectangle vs = SystemInformation.VirtualScreen;
        var region = new Rectangle(
            area.Value.X + vs.X,
            area.Value.Y + vs.Y,
            area.Value.Width & ~1,
            area.Value.Height & ~1);

        var recorder = new Recorder(ffmpeg);
        _frame = new FrameOverlay(region);
        _frame.Show();

        try
        {
            await recorder.StartAsync(region, (int)_fpsBox.SelectedItem!, VideoCrf, VideoFolder,
                _computerSoundBox.Checked, _micBox.Checked);
            _recorder = recorder;
            RegisterHotKey(Handle, HotkeyEscape, MOD_NOREPEAT, (uint)Keys.Escape); // Esc = stop video
            _statusLabel.Text = $"Recording {region.Width} x {region.Height}...  press Esc or Stop to end";
            if (recorder.Warnings.Count > 0) _statusLabel.Text += "\n" + string.Join("\n", recorder.Warnings);

            // Stop bar with timer, only visible while recording
            _bar = new RecordingBar(region);
            _bar.StopClicked += () => _ = ToggleVideoAsync();
            _bar.Show();
        }
        catch (Exception ex)
        {
            CloseFrame();
            WindowState = FormWindowState.Normal;
            _statusLabel.Text = "Error: " + ex.Message;
            MessageBox.Show(this, ex.Message, "MinScreenGrabber", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task StopVideoAsync()
    {
        var recorder = _recorder!;
        _recorder = null;
        UnregisterHotKey(Handle, HotkeyEscape); // give Esc back to other apps
        CloseFrame();
        UpdateVideoUi();
        _statusLabel.Text = "Saving video...";

        try
        {
            string path = await recorder.StopAsync();
            _statusLabel.Text = "Saved video: " + Path.GetFileName(path);
            ShowToast("Video saved", path);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Error: " + ex.Message;
            ShowSettings(); // show the error
        }
    }

    /// <summary>Closes the red frame and the stop bar.</summary>
    private void CloseFrame()
    {
        _frame?.Close();
        _frame = null;
        _bar?.Close();
        _bar = null;
    }

    /// <summary>Bottom-right popup with Open / Show in folder.</summary>
    private void ShowToast(string title, string path)
    {
        _toast?.Close();
        _toast = new SavedToast(title, path);
        _toast.FormClosed += (_, _) => _toast = null;
        _toast.Show();
    }

    private void UpdateVideoUi()
    {
        _videoButton.Text = IsRecording ? "Stop video  (Esc)" : "Take video  (Shift+PrtSc / F10)";
        Text = IsRecording ? "REC - MinScreenGrabber" : "MinScreenGrabber";
        _taskbar.SetRecording(IsRecording);
        if (_launcher is { IsDisposed: false }) _launcher.SetRecording(IsRecording);
    }

    // ---------- FFmpeg check ----------

    /// <summary>
    /// Returns the path to ffmpeg.exe. If it is missing, offers to install it.
    /// Returns null if FFmpeg is still not available.
    /// </summary>
    private async Task<string?> EnsureFfmpegAsync()
    {
        string? path = FfmpegLocator.Find();
        if (path != null) return path;

        var answer = MessageBox.Show(this,
            "FFmpeg is needed to record video, but it is not installed.\n\n" +
            "Source: gyan.dev (official FFmpeg builds for Windows, linked from ffmpeg.org)\n" +
            "Installed with winget, package Gyan.FFmpeg\n\n" +
            "Yes = install it now (automatic)\n" +
            "No = open the download page\n" +
            "Cancel = not now",
            "MinScreenGrabber", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer == DialogResult.No)
        {
            FfmpegInstaller.OpenDownloadPage();
            return null;
        }
        if (answer != DialogResult.Yes) return null;

        _statusLabel.Text = "Installing FFmpeg from gyan.dev... (follow the progress in the black window)";
        await FfmpegInstaller.InstallWithWingetAsync();

        path = FfmpegLocator.Find();
        if (path != null)
        {
            _statusLabel.Text = "FFmpeg installed - video is ready";
            return path;
        }

        _statusLabel.Text = "FFmpeg: not installed";
        MessageBox.Show(this,
            "Automatic install did not work. The download page will open instead.",
            "MinScreenGrabber", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        FfmpegInstaller.OpenDownloadPage();
        return null;
    }

    // ---------- FFmpeg update check ----------

    private void RefreshUpdateButton()
    {
        TimeSpan left = UpdateChecker.CooldownRemaining();
        if (left > TimeSpan.Zero)
        {
            _updateButton.Enabled = false;
            _updateButton.Text = $"Check FFmpeg update  (wait {Math.Ceiling(left.TotalMinutes)} min)";
        }
        else
        {
            _updateButton.Enabled = true;
            _updateButton.Text = "Check FFmpeg update";
        }
    }

    private async Task CheckForUpdateAsync()
    {
        if (UpdateChecker.CooldownRemaining() > TimeSpan.Zero) return;
        UpdateChecker.MarkChecked();
        RefreshUpdateButton();

        string? ffmpeg = FfmpegLocator.Find();
        if (ffmpeg == null)
        {
            await EnsureFfmpegAsync(); // not installed: offer install instead
            return;
        }

        _statusLabel.Text = "Checking for FFmpeg update...";
        string latest, installed;
        try
        {
            latest = await UpdateChecker.GetLatestReleaseAsync();
            installed = await UpdateChecker.GetInstalledVersionAsync(ffmpeg);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Could not check for update: " + ex.Message;
            return;
        }

        if (!UpdateChecker.IsNewer(latest, installed))
        {
            _statusLabel.Text = $"FFmpeg is up to date ({installed})";
            return;
        }

        var answer = MessageBox.Show(this,
            $"A new FFmpeg version is available.\n\nYou have: {installed}\nNewest: {latest}\n\n" +
            "Source: gyan.dev (official FFmpeg builds for Windows, linked from ffmpeg.org)\n\nUpdate now?",
            "MinScreenGrabber", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            _statusLabel.Text = $"FFmpeg {latest} is available (you have {installed})";
            return;
        }

        _statusLabel.Text = "Updating FFmpeg from gyan.dev... (follow the progress in the black window)";
        if (await FfmpegInstaller.UpgradeWithWingetAsync())
        {
            _statusLabel.Text = $"FFmpeg updated to {latest}";
        }
        else
        {
            _statusLabel.Text = "Update did not work - opening the download page";
            FfmpegInstaller.OpenDownloadPage();
        }
    }

    /// <summary>Removes FFmpeg (for testing the install flow, or a clean reinstall).</summary>
    private async Task UninstallFfmpegAsync()
    {
        if (IsRecording)
        {
            _statusLabel.Text = "Stop the video before uninstalling FFmpeg";
            return;
        }

        string? path = FfmpegLocator.Find();
        if (path == null)
        {
            _statusLabel.Text = "FFmpeg is not installed";
            return;
        }

        var answer = MessageBox.Show(this,
            $"Uninstall FFmpeg?\n\nFound at:\n{path}\n\nScreenshots still work. Video needs FFmpeg again later.",
            "MinScreenGrabber", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        _statusLabel.Text = "Uninstalling FFmpeg... (follow the progress in the black window)";
        await FfmpegInstaller.UninstallWithWingetAsync();

        string? stillThere = FfmpegLocator.Find();
        _statusLabel.Text = stillThere == null
            ? "FFmpeg uninstalled"
            : $"FFmpeg is still found at {stillThere} (not installed by winget? delete it by hand)";
    }

    // ---------- Shared helpers ----------

    /// <summary>Gets our windows out of the way and grabs the whole desktop.</summary>
    private async Task<Bitmap> GrabDesktopAsync(bool minimizeMain)
    {
        _launcher?.Hide();
        if (minimizeMain) WindowState = FormWindowState.Minimized; // stays on the taskbar
        await Task.Delay(minimizeMain ? 400 : 150); // let the minimize animation finish
        return ScreenCapture.CaptureDesktop();
    }

    /// <summary>Lets the user drag an area. Returns null if cancelled.</summary>
    private static Rectangle? SelectArea(Bitmap desktop)
    {
        using var selector = new RegionSelector(desktop);
        return selector.ShowDialog() == DialogResult.OK ? selector.SelectedArea : null;
    }

    /// <summary>Brings the floating button back. The main window stays minimized after a capture.</summary>
    private void RestoreWindows(bool showMain)
    {
        _launcher?.Show();
        _ = showMain; // window is opened again from the taskbar, Start menu or the button menu
    }

    private void BrowseFolder(TextBox target, string title)
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = title,
            UseDescriptionForTitle = true,
            SelectedPath = target.Text.Trim()
        };
        if (dlg.ShowDialog(this) == DialogResult.OK) target.Text = dlg.SelectedPath;
    }

    public void OpenFolder() => OpenInExplorer(Folder);

    public void OpenVideoFolder() => OpenInExplorer(VideoFolder);

    private static void OpenInExplorer(string folder)
    {
        Directory.CreateDirectory(folder);
        var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
        psi.ArgumentList.Add(folder);
        Process.Start(psi);
    }

    public void ShowSettings()
    {
        Show();
        WindowState = FormWindowState.Normal;
        TopMost = true;  // force to front, then back to normal
        TopMost = false;
        Activate();
    }

    /// <summary>Closes the whole app (window + floating button).</summary>
    public void ExitApp() => Close();

    // ---------- Window events ----------

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _launcher = new FloatingLauncher(this);
        _launcher.Show();

        // Started again from the Start menu -> show this window
        ThreadPool.RegisterWaitForSingleObject(Program.ShowEvent, (_, _) =>
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(ShowSettings));
        }, null, Timeout.Infinite, false);

        // Check for FFmpeg once at startup (while the window is still visible for the dialog)
        if (FfmpegLocator.Find() == null) await EnsureFfmpegAsync();

        // Get out of the way: only the floating button stays on screen.
        // Open the window again from the taskbar or right-click the button -> Settings.
        WindowState = FormWindowState.Minimized;
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        // Save the video before quitting
        if (IsRecording)
        {
            e.Cancel = true;
            await ToggleVideoAsync();
            Close();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _taskbar.Init(Handle);

        RegisterHotKey(Handle, HotkeyF9, MOD_NOREPEAT, (uint)Keys.F9);
        RegisterHotKey(Handle, HotkeyF10, MOD_NOREPEAT, (uint)Keys.F10);
        RegisterPrintScreenKeys();
    }

    /// <summary>PrtSc = screenshot, Shift+PrtSc = video. Fails if Windows' Snipping Tool owns PrtSc.</summary>
    private void RegisterPrintScreenKeys()
    {
        bool prtSc = RegisterHotKey(Handle, HotkeyPrintScreen, MOD_NOREPEAT, (uint)Keys.PrintScreen);
        bool shiftPrtSc = RegisterHotKey(Handle, HotkeyShiftPrintScreen, MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.PrintScreen);
        _prtScRegistered = prtSc;
        _fixPrtScButton.Visible = !prtSc;

        if (prtSc)
        {
            _statusLabel.Text = shiftPrtSc
                ? "Ready - PrtSc = screenshot, Shift+PrtSc = video"
                : "Ready - PrtSc = screenshot (Shift+PrtSc is taken, use F10 for video)";
        }
        else
        {
            if (shiftPrtSc) UnregisterHotKey(Handle, HotkeyShiftPrintScreen); // retry both together later
            _statusLabel.Text = "PrtSc is used by Windows Snipping Tool. Click the button above to change it.";
        }
    }

    private void OpenPrintScreenSettings()
    {
        MessageBox.Show(this,
            "Windows settings will open.\n\n" +
            "Turn OFF: \"Use the Print screen key to open screen capture\"\n\n" +
            "MinScreenGrabber picks up PrtSc by itself within 30 seconds.",
            "MinScreenGrabber", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Process.Start(new ProcessStartInfo("ms-settings:easeofaccess-keyboard") { UseShellExecute = true });
    }

    protected override void WndProc(ref Message m)
    {
        // Taskbar exists -> add the thumbnail buttons
        if (m.Msg == TaskbarButtons.CreatedMessage)
            _taskbar.AddButtons(IsRecording);

        // Click on a taskbar thumbnail button
        if (TaskbarButtons.TryGetClickedButton(m, out int buttonId))
        {
            if (buttonId == TaskbarButtons.ScreenshotId) _ = CaptureAsync();
            else if (buttonId == TaskbarButtons.VideoId) _ = ToggleVideoAsync();
        }

        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HotkeyF9 || id == HotkeyPrintScreen) _ = CaptureAsync();
            else if (id == HotkeyF10 || id == HotkeyShiftPrintScreen) _ = ToggleVideoAsync();
            else if (id == HotkeyEscape && IsRecording) _ = ToggleVideoAsync();
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterHotKey(Handle, HotkeyF9);
        UnregisterHotKey(Handle, HotkeyPrintScreen);
        UnregisterHotKey(Handle, HotkeyF10);
        UnregisterHotKey(Handle, HotkeyEscape);
        UnregisterHotKey(Handle, HotkeyShiftPrintScreen);
        _toast?.Close();
        _launcher?.Close();
        CloseFrame();
        _cooldownTimer.Stop();
        _cooldownTimer.Dispose();
        _taskbar.Dispose();
        base.OnFormClosed(e);
    }
}
