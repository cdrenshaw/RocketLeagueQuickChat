using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>Shows an element only when there is something: not null, not an empty text, not false.</summary>
internal sealed class VisibleWhenConverter : IValueConverter
{
    /// <summary>Shows it only when there is nothing.</summary>
    public bool IsInverted { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isSomething = value is not (null or "" or false);
        return isSomething != IsInverted ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>For a choice made of radio buttons: each is checked when the value is its own parameter.</summary>
internal sealed class IsChoiceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Equals(value, parameter);

    /// <summary>Only the button that becomes checked has something to say.</summary>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : Binding.DoNothing;
}

/// <summary>False for true and the other way round.</summary>
internal sealed class NotConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
