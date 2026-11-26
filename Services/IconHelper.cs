using System.Drawing;
using System.Drawing.Drawing2D;

namespace DownloadSorter.Services;

public static class IconHelper
{
    public static Icon Create()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "DownloadSorter.ico");
        if (File.Exists(path)) return new Icon(path);
        return CreateFallback();
    }

    private static Icon CreateFallback()
    {
        using var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);

        using var blue = new SolidBrush(Color.FromArgb(47, 111, 237));
        graphics.FillRectangle(blue, 3, 9, 26, 17);
        graphics.FillRectangle(blue, 3, 6, 11, 4);

        using var white = new SolidBrush(Color.White);
        Point[] arrow =
        {
            new(16, 11), new(24, 11), new(24, 18),
            new(27, 18), new(20, 25), new(13, 18), new(16, 18)
        };
        graphics.FillPolygon(white, arrow);

        return Icon.FromHandle(bitmap.GetHicon());
    }
}
