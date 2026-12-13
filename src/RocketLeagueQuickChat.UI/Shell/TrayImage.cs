using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Makes the tray icon's other looks from the app's icon, so there is only one drawing of it.</summary>
internal static class TrayImage
{
    /// <summary>Of the icon's width. Smaller and it's lost at 16 pixels, bigger and it covers the letters.</summary>
    private const double DotRadius = 0.22;

    /// <summary>The empty ring around the dot, so it stands out from the icon's own blue.</summary>
    private const double Ring = 0.07;

    /// <summary>How much of the gray icon there is. All of it would look like an icon that just happens to be gray.</summary>
    private const double GrayOpacity = 0.75;

    private static readonly Brush Amber = MakeAmber();

    public static BitmapSource Gray(BitmapSource icon)
    {
        var image = new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0);
        var stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            // As bright as the eye sees the color.
            var brightness = (byte)((pixels[i] * 0.114) + (pixels[i + 1] * 0.587) + (pixels[i + 2] * 0.299));
            pixels[i] = pixels[i + 1] = pixels[i + 2] = brightness;
            pixels[i + 3] = (byte)(pixels[i + 3] * GrayOpacity);
        }

        return BitmapSource.Create(image.PixelWidth, image.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
    }

    /// <summary>With a dot in the corner at the bottom right.</summary>
    public static BitmapSource WithDot(BitmapSource icon)
    {
        double size = icon.PixelWidth;
        var all = new Rect(0, 0, size, size);
        var radius = size * DotRadius;
        var center = new Point(size - radius, size - radius);
        var hole = radius + (size * Ring);
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new EllipseGeometry(center, hole, hole)));
            drawing.DrawImage(icon, all);
            drawing.Pop();
            drawing.DrawEllipse(Amber, null, center, radius, radius);
        }

        var image = new RenderTargetBitmap(icon.PixelWidth, icon.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        return image;
    }

    /// <summary>The same as an .ico file with only this image in it. Windows reads a PNG in there.</summary>
    public static MemoryStream ToIconFile(BitmapSource image)
    {
        const int HeaderLength = 22;
        using var png = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(png);

        var file = new MemoryStream();
        using (var writer = new BinaryWriter(file, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            // Nothing, an icon, one image.
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)1);

            // Width, height, no palette, nothing, one plane, 32 bits for each pixel, the image's length and where it starts.
            writer.Write((byte)image.PixelWidth);
            writer.Write((byte)image.PixelHeight);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write((int)png.Length);
            writer.Write(HeaderLength);
            writer.Write(png.ToArray());
        }

        file.Position = 0;
        return file;
    }

    private static SolidColorBrush MakeAmber()
    {
        var brush = new SolidColorBrush(Color.FromRgb(0xFF, 0xB9, 0x00));
        brush.Freeze();
        return brush;
    }
}
