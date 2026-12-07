using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// 抓取屏幕左上区域保存为 PNG，用于检查挂绳视觉效果。
internal static class ScreenShot
{
    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, int operation);
    const int CaptureBlt = 0x40000000, SourceCopy = 0x00CC0020;

    public static void Main(string[] args)
    {
        int width = args.Length > 0 ? int.Parse(args[0]) : 2560;
        int height = args.Length > 1 ? int.Parse(args[1]) : 300;
        string path = args.Length > 2 ? args[2] : "shot.png";
        IntPtr screen = GetDC(IntPtr.Zero);
        try
        {
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                IntPtr target = graphics.GetHdc();
                BitBlt(target, 0, 0, width, height, screen, 0, 0, SourceCopy | CaptureBlt);
                graphics.ReleaseHdc(target);
                bitmap.Save(path, ImageFormat.Png);
            }
        }
        finally { if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen); }
        Console.WriteLine("saved " + path);
    }
}
