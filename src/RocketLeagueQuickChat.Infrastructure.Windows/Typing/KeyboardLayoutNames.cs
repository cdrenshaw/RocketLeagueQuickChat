using System.Globalization;
using System.Security;
using Microsoft.Win32;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>
/// A layout's name as Windows' settings show it, such as "US". Windows documents only that an HKL's low word is a language
/// and its high word stands for the layout; how the high word maps to the registry is long-standing but undocumented, so
/// anything unexpected falls back to the language's name.
/// </summary>
internal static class KeyboardLayoutNames
{
    private const string LayoutsPath = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

    /// <summary>Never throws.</summary>
    public static string NameOf(nint layout)
    {
        var language = (int)(layout & 0xFFFF);
        var device = (int)(layout >> 16 & 0xFFFF);
        return FromRegistry(device) ?? FromLanguage(language);
    }

    /// <summary>
    /// A high word of 0xFnnn is a layout with "Layout Id" nnn (US-International is 0xF001). Anything else is the last four
    /// digits of the layout's key (US is 0x0409, key 00000409).
    /// </summary>
    private static string? FromRegistry(int device)
    {
        try
        {
            using var layouts = Registry.LocalMachine.OpenSubKey(LayoutsPath);
            if (layouts is null)
            {
                return null;
            }

            if ((device & 0xF000) != 0xF000)
            {
                return TextOf(layouts, device.ToString("X8", CultureInfo.InvariantCulture));
            }

            var layoutId = (device & 0x0FFF).ToString("X4", CultureInfo.InvariantCulture);
            var key = layouts.GetSubKeyNames().FirstOrDefault(name => HasLayoutId(layouts, name, layoutId));
            return key is null ? null : TextOf(layouts, key);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private static bool HasLayoutId(RegistryKey layouts, string name, string layoutId)
    {
        using var layout = layouts.OpenSubKey(name);
        return string.Equals(layout?.GetValue("Layout Id") as string, layoutId, StringComparison.OrdinalIgnoreCase);
    }

    private static string? TextOf(RegistryKey layouts, string name)
    {
        using var layout = layouts.OpenSubKey(name);
        return layout?.GetValue("Layout Text") is string { Length: > 0 } text ? text : null;
    }

    private static string FromLanguage(int language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language).EnglishName;
        }
        catch (Exception exception) when (exception is CultureNotFoundException or ArgumentOutOfRangeException)
        {
            return "this keyboard layout";
        }
    }
}
