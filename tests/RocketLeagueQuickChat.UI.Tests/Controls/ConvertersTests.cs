using System.Globalization;
using System.Windows;
using System.Windows.Data;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.UI.Controls;

namespace RocketLeagueQuickChat.UI.Tests.Controls;

public sealed class ConvertersTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData("No key", true)]
    [InlineData(0, true)]
    public void Something_shows_and_nothing_does_not(object? value, bool isSomething)
    {
        Assert.Equal(isSomething ? Visibility.Visible : Visibility.Collapsed, Convert(new VisibleWhenConverter(), value));
        Assert.Equal(isSomething ? Visibility.Collapsed : Visibility.Visible, Convert(new VisibleWhenConverter { IsInverted = true }, value));
    }

    /// <summary>A button that stops being checked must not say "none": the one that becomes checked says what it is.</summary>
    [Fact]
    public void Only_the_chosen_button_speaks()
    {
        var converter = new IsChoiceConverter();

        Assert.Equal(true, Convert(converter, Channel.Team, Channel.Team));
        Assert.Equal(false, Convert(converter, Channel.All, Channel.Team));
        Assert.Equal(Channel.Team, converter.ConvertBack(true, typeof(Channel), Channel.Team, CultureInfo.InvariantCulture));
        Assert.Same(Binding.DoNothing, converter.ConvertBack(false, typeof(Channel), Channel.Team, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Not_turns_it_around()
    {
        Assert.Equal(false, Convert(new NotConverter(), true));
        Assert.Equal(true, Convert(new NotConverter(), false));
    }

    private static object? Convert(IValueConverter converter, object? value, object? parameter = null) =>
        converter.Convert(value, typeof(object), parameter, CultureInfo.InvariantCulture);
}
