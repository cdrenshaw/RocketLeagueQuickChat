using System.Windows;
using System.Windows.Controls;

namespace RocketLeagueQuickChat.UI.Controls;

/// <summary>One setting: what it's called and what it does at the left, and what changes it at the right.</summary>
internal sealed class SettingCard : ContentControl
{
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title));
    public static readonly DependencyProperty CaptionProperty = Register(nameof(Caption));
    public static readonly DependencyProperty ProblemProperty = Register(nameof(Problem));
    public static readonly DependencyProperty CautionProperty = Register(nameof(Caution));

    public string? Title
    {
        get => (string?)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Caption
    {
        get => (string?)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    /// <summary>Why the last change couldn't be made.</summary>
    public string? Problem
    {
        get => (string?)GetValue(ProblemProperty);
        set => SetValue(ProblemProperty, value);
    }

    /// <summary>What doesn't work the way it's set now.</summary>
    public string? Caution
    {
        get => (string?)GetValue(CautionProperty);
        set => SetValue(CautionProperty, value);
    }

    private static DependencyProperty Register(string name) =>
        DependencyProperty.Register(name, typeof(string), typeof(SettingCard), new PropertyMetadata(null));
}
