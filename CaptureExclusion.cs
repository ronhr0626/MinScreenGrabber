using System.Runtime.InteropServices;

namespace ScreenGrab;

/// <summary>Hides our own small windows from screenshots and screen recordings (Windows 10 2004+).</summary>
public static class CaptureExclusion
{
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);

    public static void Apply(IntPtr hwnd)
    {
        try
        {
            SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
        }
        catch
        {
            // Older Windows: the window may show up in the video, nothing else breaks
        }
    }
}
