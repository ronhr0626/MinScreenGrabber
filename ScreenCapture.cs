using System.Drawing.Imaging;

namespace ScreenGrab;

public static class ScreenCapture
{
    /// <summary>Grabs all monitors as one bitmap (real pixels, no scaling).</summary>
    public static Bitmap CaptureDesktop()
    {
        Rectangle vs = SystemInformation.VirtualScreen;
        var bmp = new Bitmap(vs.Width, vs.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(vs.Left, vs.Top, 0, 0, vs.Size, CopyPixelOperation.SourceCopy);
        return bmp;
    }

    /// <summary>Saves the image as lossless PNG and returns the full path.</summary>
    public static string SavePng(Bitmap image, string folder)
    {
        Directory.CreateDirectory(folder);
        string name = $"Screenshot_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.png";
        string path = Path.Combine(folder, name);
        image.Save(path, ImageFormat.Png);
        return path;
    }
}
