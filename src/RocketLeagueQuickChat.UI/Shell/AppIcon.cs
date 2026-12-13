using System.Drawing;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>
/// The app's icon, as small as Windows shows it in the tray and in a title bar. The file has an image drawn for most display
/// scales. For one in between it's the next bigger image, because making that smaller looks better than making one bigger. WPF
/// would take the first image, and the tray icon's library the one for 100%, and stretch it.
/// </summary>
internal static class AppIcon
{
    /// <summary>At 100%.</summary>
    private const int SmallSize = 16;

    /// <summary>A pop-up without the flag that makes it visible.</summary>
    private const int Hidden = unchecked((int)0x80000000);

    private static readonly Uri Source = new("pack://application:,,,/RLQC;component/Assets/app.ico");

    /// <summary>Whoever gets it disposes it.</summary>
    public static Icon ForTray(DpiScale scale, TrayLook look)
    {
        // By its exact size, because the class would take the nearest one, which may be smaller.
        var image = Pick(scale);
        var size = image.PixelWidth;
        using var file = look switch
        {
            TrayLook.Gray => TrayImage.ToIconFile(TrayImage.Gray(image)),
            TrayLook.Dot => TrayImage.ToIconFile(TrayImage.WithDot(image)),
            _ => System.Windows.Application.GetResourceStream(Source).Stream,
        };
        return new Icon(file, size, size);
    }

    public static ImageSource ForTitleBar(DpiScale scale) => Pick(scale);

    /// <summary>
    /// The main screen's scale at this moment, which is the taskbar's. An element that is in no window only knows the one from
    /// when the app started, so this asks a window that is never shown.
    /// </summary>
    public static DpiScale OfMainScreen()
    {
        using var window = new HwndSource(new HwndSourceParameters("RLQC") { WindowStyle = Hidden, PositionX = 0, PositionY = 0 });
        var scale = window.CompositionTarget.TransformToDevice;
        return new DpiScale(scale.M11, scale.M22);
    }

    private static BitmapFrame Pick(DpiScale scale)
    {
        var size = (int)Math.Round(SmallSize * scale.DpiScaleX);
        var images = new IconBitmapDecoder(Source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        return images.Where(i => i.PixelWidth >= size).MinBy(i => i.PixelWidth) ?? images.MaxBy(i => i.PixelWidth)!;
    }
}
