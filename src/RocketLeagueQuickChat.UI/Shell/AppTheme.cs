using System.ComponentModel;
using System.Windows;
using RocketLeagueQuickChat.Domain.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Light, dark, or whatever Windows uses. A Windows contrast theme wins over all of them.</summary>
internal sealed class AppTheme
{
    private const WindowBackdropType Backdrop = WindowBackdropType.Mica;

    private Theme theme = Theme.System;
    private Window? window;

    public AppTheme() => SystemParameters.StaticPropertyChanged += OnWindowsChanged;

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
        if (theme == Theme.System || SystemParameters.HighContrast)
        {
            ApplicationThemeManager.ApplySystemTheme();
        }
        else
        {
            ApplicationThemeManager.Apply(theme == Theme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark, Backdrop);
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
