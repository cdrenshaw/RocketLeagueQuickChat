using System.Drawing;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The app's icon, as small as Windows shows it in the tray and in a title bar. The file has an image drawn for each usual
/// display scale. WPF would take the first one, and the tray icon's library the one for 100%, and stretch it.
/// </summary>
internal static class AppIcon
{
    /// <summary>At 100%.</summary>
    private const int SmallSize = 16;

    private static readonly Uri Source = new("pack://application:,,,/RLQC;component/Assets/app.ico");

    /// <summary>Whoever gets it disposes it.</summary>
    public static Icon ForTray(DpiScale scale)
    {
        var size = PixelsAt(scale);
        using var file = System.Windows.Application.GetResourceStream(Source).Stream;
        return new Icon(file, size, size);
    }

    public static ImageSource ForTitleBar(DpiScale scale)
    {
        var size = PixelsAt(scale);
        var images = new IconBitmapDecoder(Source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        return images.Where(i => i.PixelWidth >= size).MinBy(i => i.PixelWidth) ?? images.MaxBy(i => i.PixelWidth)!;
    }

    private static int PixelsAt(DpiScale scale) => (int)Math.Round(SmallSize * scale.DpiScaleX);
}
