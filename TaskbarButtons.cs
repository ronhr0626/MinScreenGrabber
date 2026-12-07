using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ScreenGrab;

/// <summary>
/// Windows taskbar integration:
/// - Thumbnail toolbar buttons (shown when hovering the app on the taskbar): screenshot + video/stop
/// - Red overlay badge on the taskbar icon while recording
/// </summary>
public sealed class TaskbarButtons : IDisposable
{
    public const int ScreenshotId = 1;
    public const int VideoId = 2;

    private const int WM_COMMAND = 0x0111;
    private const int THBN_CLICKED = 0x1800;
    private const uint THB_ICON = 0x2;
    private const uint THB_TOOLTIP = 0x4;
    private const uint THB_FLAGS = 0x8;
    private const uint THBF_ENABLED = 0x0;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string message);

    /// <summary>Message Windows sends when our taskbar button exists (buttons can be added after this).</summary>
    public static readonly int CreatedMessage = (int)RegisterWindowMessage("TaskbarButtonCreated");

    private readonly Icon _cameraIcon = MakeIcon(DrawCamera);
    private readonly Icon _recordIcon = MakeIcon(DrawRecord);
    private readonly Icon _stopIcon = MakeIcon(DrawStop);
    private ITaskbarList3? _taskbar;
    private IntPtr _hwnd;
    private bool _buttonsAdded;

    public void Init(IntPtr hwnd)
    {
        _hwnd = hwnd;
        try
        {
            _taskbar = (ITaskbarList3)new TaskbarListComObject();
            _taskbar.HrInit();
        }
        catch
        {
            _taskbar = null; // taskbar features not available: app still works
        }
    }

    /// <summary>Adds the buttons. Windows only allows this once per window.</summary>
    public void AddButtons(bool recording)
    {
        if (_taskbar == null || _buttonsAdded) return;
        try
        {
            var buttons = BuildButtons(recording);
            _taskbar.ThumbBarAddButtons(_hwnd, (uint)buttons.Length, buttons);
            _buttonsAdded = true;
        }
        catch
        {
            // Ignore: buttons are a bonus
        }
    }

    /// <summary>Switches the video button between record and stop, and shows/hides the red badge.</summary>
    public void SetRecording(bool recording)
    {
        if (_taskbar == null) return;
        try
        {
            if (_buttonsAdded)
            {
                var buttons = BuildButtons(recording);
                _taskbar.ThumbBarUpdateButtons(_hwnd, (uint)buttons.Length, buttons);
            }
            _taskbar.SetOverlayIcon(_hwnd, recording ? _stopIcon.Handle : IntPtr.Zero, recording ? "Recording" : null);
        }
        catch
        {
            // Ignore
        }
    }

    /// <summary>True if the message is a click on one of our taskbar buttons.</summary>
    public static bool TryGetClickedButton(Message m, out int buttonId)
    {
        buttonId = 0;
        if (m.Msg != WM_COMMAND) return false;

        long w = m.WParam.ToInt64();
        if (((w >> 16) & 0xFFFF) != THBN_CLICKED) return false;

        buttonId = (int)(w & 0xFFFF);
        return true;
    }

    private THUMBBUTTON[] BuildButtons(bool recording) => new[]
    {
        new THUMBBUTTON
        {
            dwMask = THB_ICON | THB_TOOLTIP | THB_FLAGS,
            iId = ScreenshotId,
            hIcon = _cameraIcon.Handle,
            szTip = "Take screenshot",
            dwFlags = THBF_ENABLED
        },
        new THUMBBUTTON
        {
            dwMask = THB_ICON | THB_TOOLTIP | THB_FLAGS,
            iId = VideoId,
            hIcon = recording ? _stopIcon.Handle : _recordIcon.Handle,
            szTip = recording ? "Stop video" : "Take video",
            dwFlags = THBF_ENABLED
        }
    };

    // ---------- Icons (drawn in code, no image files needed) ----------

    private static Icon MakeIcon(Action<Graphics> draw)
    {
        using var bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            draw(g);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    private static void DrawCamera(Graphics g)
    {
        using var pen = new Pen(Color.Orange, 3);
        g.DrawRectangle(pen, 4, 10, 24, 17);
        g.DrawRectangle(pen, 11, 6, 10, 4);
        g.DrawEllipse(pen, 11, 13, 10, 10);
    }

    private static void DrawRecord(Graphics g)
    {
        using var red = new SolidBrush(Color.Red);
        g.FillEllipse(red, 5, 5, 22, 22);
    }

    private static void DrawStop(Graphics g)
    {
        using var red = new SolidBrush(Color.Red);
        g.FillRectangle(red, 6, 6, 20, 20);
    }

    public void Dispose()
    {
        _cameraIcon.Dispose();
        _recordIcon.Dispose();
        _stopIcon.Dispose();
    }

    // ---------- COM interop for ITaskbarList3 ----------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct THUMBBUTTON
    {
        public uint dwMask;
        public uint iId;
        public uint iBitmap;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szTip;
        public uint dwFlags;
    }

    [ComImport]
    [Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
    [ClassInterface(ClassInterfaceType.None)]
    private class TaskbarListComObject
    {
    }

    // Method order must match the native vtable exactly
    [ComImport]
    [Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        // ITaskbarList
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);

        // ITaskbarList2
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);

        // ITaskbarList3
        void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
        void SetProgressState(IntPtr hwnd, int flags);
        void RegisterTab(IntPtr hwndTab, IntPtr hwndMdi);
        void UnregisterTab(IntPtr hwndTab);
        void SetTabOrder(IntPtr hwndTab, IntPtr hwndInsertBefore);
        void SetTabActive(IntPtr hwndTab, IntPtr hwndMdi, uint reserved);
        void ThumbBarAddButtons(IntPtr hwnd, uint count, [MarshalAs(UnmanagedType.LPArray)] THUMBBUTTON[] buttons);
        void ThumbBarUpdateButtons(IntPtr hwnd, uint count, [MarshalAs(UnmanagedType.LPArray)] THUMBBUTTON[] buttons);
        void ThumbBarSetImageList(IntPtr hwnd, IntPtr imageList);
        void SetOverlayIcon(IntPtr hwnd, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string? description);
        void SetThumbnailTooltip(IntPtr hwnd, [MarshalAs(UnmanagedType.LPWStr)] string? tip);
        void SetThumbnailClip(IntPtr hwnd, IntPtr clipRect);
    }
}
