using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using RocketLeagueQuickChat.Domain.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Light, dark, or whatever Windows uses. A Windows contrast theme wins over all of them.</summary>
internal sealed class AppTheme : IDisposable
{
    private const WindowBackdropType Backdrop = WindowBackdropType.Mica;

    /// <summary>In a contrast theme these keep the accent color. WPF-UI puts them into the application's resources itself.</summary>
    private static readonly string[] AccentBrushes = ["AccentTextFillColorPrimaryBrush", "SystemFillColorAttentionBrush"];

    /// <summary>
    /// In a contrast theme these are all the same pure red. They're in the application's resources only when this class puts
    /// them there.
    /// </summary>
    private static readonly string[] LevelBrushes =
    [
        "SystemFillColorSuccessBrush",
        "SystemFillColorCautionBrush",
        "SystemFillColorCriticalBrush",
    ];

    private readonly Func<bool> isContrastTheme;
    private Theme theme = Theme.System;
    private Window? window;

    public AppTheme()
        : this(() => SystemParameters.HighContrast)
    {
    }

    internal AppTheme(Func<bool> isContrastTheme)
    {
        this.isContrastTheme = isContrastTheme;
        SystemParameters.StaticPropertyChanged += OnWindowsChanged;
        ApplicationThemeManager.Changed += OnThemeApplied;
    }

    public void Dispose()
    {
        SystemParameters.StaticPropertyChanged -= OnWindowsChanged;
        ApplicationThemeManager.Changed -= OnThemeApplied;
    }

    /// <summary>What to use before the player's choice is known.</summary>
    public void FollowWindows() => Use(Theme.System);

    public void Use(Theme choice)
    {
        theme = choice;
        Apply();
    }

    /// <summary>The window follows Windows from now on, if that's the player's choice.</summary>
    public void Attach(Window shown)
    {
        window = shown;
        if (theme == Theme.System)
        {
            SystemThemeWatcher.Watch(shown, Backdrop);
        }

        Apply();
    }

    /// <summary>
    /// Until there is a window, nothing hears about a new Windows theme. So the tray menu asks for this before it opens.
    /// </summary>
    public void CatchUp()
    {
        if (window is null)
        {
            Apply();
        }
    }

    private void Apply()
    {
        if (theme == Theme.System || isContrastTheme())
        {
            ApplicationThemeManager.ApplySystemTheme();
        }
        else
        {
            ApplicationThemeManager.Apply(theme == Theme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark, Backdrop);
        }

        UseReadableBrushes(System.Windows.Application.Current.Resources, isContrastTheme());
    }

    /// <summary>
    /// In a contrast theme, everything that carries meaning gets the color of text. That is always readable, and the views say
    /// the same thing with a symbol, a word or a thicker border too. The application's own entries win over the theme's.
    /// </summary>
    internal static void UseReadableBrushes(ResourceDictionary resources, bool isHighContrast)
    {
        if (isHighContrast)
        {
            foreach (var key in LevelBrushes.Concat(AccentBrushes))
            {
                resources[key] = SystemColors.WindowTextBrush;
            }

            return;
        }

        foreach (var key in LevelBrushes)
        {
            resources.Remove(key);
        }
    }

    /// <summary>
    /// WPF-UI also applies a theme by itself when Windows changes a color, and writes its accent colors again each time. Later,
    /// because WPF may not have read the new system colors yet.
    /// </summary>
    private void OnThemeApplied(ApplicationTheme currentTheme, System.Windows.Media.Color systemAccent)
    {
        if (System.Windows.Application.Current is { } app)
        {
            _ = app.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => UseReadableBrushes(app.Resources, isContrastTheme()));
        }
    }

    private void OnWindowsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            Apply();
        }
    }
}
