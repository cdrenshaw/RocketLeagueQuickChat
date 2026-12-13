using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Tests.Support;
using Switch = Wpf.Ui.Controls.ToggleSwitch;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>A switch that was pressed moves its dot another way than one whose value only changes.</summary>
[Collection(WpfApp.Collection)]
public sealed class ToggleSwitchTests
{
    [Theory]
    [InlineData("list")]
    [InlineData("settings")]
    public Task The_dot_is_on_the_side_of_the_value_after_each_click(string state) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        var switches = await SwitchesAsync(app);
        for (var click = 0; click < 2; click++)
        {
            var before = switches.Select(s => s.IsChecked).ToList();

            switches.ForEach(s => Hold(s, isDown: true));
            switches.Where(s => s.ClickMode == ClickMode.Press).ToList().ForEach(Click);
            await Task.Delay(50);
            switches.ForEach(s => Hold(s, isDown: false));
            switches.Where(s => s.ClickMode == ClickMode.Release).ToList().ForEach(Click);

            Assert.Equal(before.Select(isOn => !isOn), switches.Select(s => s.IsChecked));
            await EachDotIsRightAsync(switches);
        }
    });

    /// <summary>Press, move the mouse off the switch, let go.</summary>
    [Theory]
    [InlineData("list")]
    [InlineData("settings")]
    public Task The_dot_stays_where_it_is_after_a_press_that_was_called_off(string state) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync(state);
        var switches = await SwitchesAsync(app);
        for (var change = 0; change < 2; change++)
        {
            switches.ForEach(s => s.IsChecked = !s.IsChecked);
            await EachDotIsRightAsync(switches);
            var before = switches.Select(s => s.IsChecked).ToList();

            switches.ForEach(s => Hold(s, isDown: true));
            await Task.Delay(50);
            switches.ForEach(s => Hold(s, isDown: false));

            Assert.Equal(before, switches.Select(s => s.IsChecked));
            await EachDotIsRightAsync(switches);
        }
    });

    private static async Task<List<Switch>> SwitchesAsync(Harness app)
    {
        var switches = Layout.Shown(await Layout.ShowAsync(app)).OfType<Switch>().ToList();
        Assert.True(switches.Count > 3, string.Join(", ", switches.Select(AutomationProperties.GetName)));
        return switches;
    }

    /// <summary>The dot needs a sixth of a second. Until it starts, it's still drawn where it was.</summary>
    private static async Task EachDotIsRightAsync(List<Switch> switches)
    {
        await Task.Delay(250);
        await Layout.UntilAsync(() => switches.All(s => IsDotRight(s) == s.IsChecked));
    }

    /// <summary>Null while it's on its way: the switch has one dot for each side, and one fades into the other.</summary>
    private static bool? IsDotRight(Switch control)
    {
        var dots = Layout.Shown(control).OfType<Rectangle>().Where(r => r.Width < 20 && r.Opacity > 0).ToList();
        if (dots.Count != 1)
        {
            return null;
        }

        var track = Layout.Shown(control).OfType<Rectangle>().First(r => r.Width > 20);
        var middle = dots[0].TransformToVisual(track).Transform(new Point(dots[0].ActualWidth / 2, 0)).X - (track.ActualWidth / 2);
        return Math.Abs(middle) < 8 ? null : middle > 0;
    }

    /// <summary>A window that was never shown gets no mouse and no keys.</summary>
    private static void Hold(Switch control, bool isDown) => Call(control, "SetIsPressed", isDown);

    private static void Click(Switch control) => Call(control, "OnClick");

    private static void Call(Switch control, string method, params object[] arguments) =>
        typeof(ButtonBase).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, arguments);
}
