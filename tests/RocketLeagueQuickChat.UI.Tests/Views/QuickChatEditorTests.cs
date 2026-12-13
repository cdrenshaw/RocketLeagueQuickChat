using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;
using RocketLeagueQuickChat.UI.Controls;
using RocketLeagueQuickChat.UI.Tests.Support;
using RocketLeagueQuickChat.UI.Views;

namespace RocketLeagueQuickChat.UI.Tests.Views;

/// <summary>The editor's controls do what they say: two of them mixed up would look right and bind without an error.</summary>
[Collection(WpfApp.Collection)]
public sealed class QuickChatEditorTests
{
    [Theory]
    [InlineData("All", "All chat", Channel.All)]
    [InlineData("Team", "Team chat", Channel.Team)]
    [InlineData("Party", "Party chat", Channel.Party)]
    public Task Each_choice_is_its_own_chat(string content, string name, Channel channel) => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var editor = app.List.Editor!;
        editor.Channel = channel == Channel.All ? Channel.Team : Channel.All;
        var choices = ChoicesIn(await Layout.ShowAsync(app));

        var choice = choices.Single(c => Equals(c.Content, content));
        Assert.Equal(name, AutomationProperties.GetName(choice));
        Assert.False(choice.IsChecked);
        choice.IsChecked = true;

        Assert.Equal(channel, editor.Channel);
        Assert.Same(choice, Assert.Single(choices, c => c.IsChecked == true));
    });

    [Fact]
    public Task Each_button_has_its_own_command() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("editing");
        var editor = app.List.Editor!;

        var buttons = Layout.Shown(await Layout.ShowAsync(app)).OfType<ButtonBase>().ToList();

        Assert.Same(editor.SaveCommand, Button("Save").Command);
        Assert.Same(editor.CancelCommand, Button("Cancel").Command);
        Assert.Same(editor.DeleteCommand, Button("Delete").Command);
        Assert.Same(editor.Key.ClearCommand, buttons.Single(b => AutomationProperties.GetName(b) == "Remove the key").Command);

        ButtonBase Button(string content) => buttons.Single(b => Equals(b.Content, content));
    });

    [Fact]
    public Task A_chat_without_a_key_has_a_button_that_leads_to_it() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("no Party key");
        var editor = app.List.Editor!;
        var content = await Layout.ShowAsync(app);

        Assert.Same(editor.SetChannelKeyCommand, Assert.Single(Buttons()).Command);

        editor.Channel = Channel.Team;
        await Layout.RunAsync(content);
        Assert.Empty(Buttons());

        IEnumerable<ButtonBase> Buttons() => Layout.Shown(content).OfType<ButtonBase>().Where(b => Equals(b.Content, "Set the key"));
    });

    [Fact]
    public Task A_new_quick_chat_has_nothing_to_delete() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("adding");

        Assert.DoesNotContain(Layout.Shown(await Layout.ShowAsync(app)).OfType<ButtonBase>(), b => Equals(b.Content, "Delete"));
    });

    [Fact]
    public Task While_it_listens_for_a_key_it_says_so_and_what_may_be_wrong() => WpfApp.RunAsync(async () =>
    {
        const string Hint = "Nothing happening? Another app may be using that key.";
        const string Spoken = "Press a key or controller button. Escape cancels.";
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        var content = await Layout.ShowAsync(app);
        var recorder = Layout.Shown(content).OfType<KeyRecorder>().Single();
        Assert.DoesNotContain(Hint, Layout.Texts(content));

        editor.Key.StartCommand.Execute(null);
        await Layout.RunAsync(content);
        Assert.Contains("Press a key or button… (Esc cancels)", Layout.Texts(content));
        Assert.Contains(Hint, Layout.Texts(content));
        Assert.Equal(Spoken, AutomationProperties.GetName(recorder));
        Assert.Equal(Spoken, Announce.GetText(recorder));

        Assert.Equal("", AutomationProperties.GetHelpText(recorder));

        // The key that was picked is said too.
        Assert.True(TestKeyboard.Down(recorder, Key.F13));
        await Layout.RunAsync(content);
        Assert.DoesNotContain(Hint, Layout.Texts(content));
        Assert.Equal("Key: F13", AutomationProperties.GetName(recorder));
        Assert.Equal("F13", Announce.GetText(recorder));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(recorder));
    });

    /// <summary>Pressing the mouse button on one of them ends the recording, and it must still be there when the button comes up.</summary>
    [Fact]
    public Task The_choices_stay_where_they_are_while_a_key_is_picked() => WpfApp.RunAsync(async () =>
    {
        using var app = await Harness.StartAsync();
        var editor = await app.AddAsync();
        var content = await Layout.ShowAsync(app);
        var choices = ChoicesIn(content);
        var before = choices.ConvertAll(Place);

        editor.Key.StartCommand.Execute(null);
        await Layout.RunAsync(content);

        Assert.Equal(3, before.Count);
        Assert.Equal(before, choices.ConvertAll(Place));

        // A refused key does move them, so they don't wait for the button to come up.
        Assert.All(choices, c => Assert.Equal(ClickMode.Press, c.ClickMode));

        Point Place(RadioButton choice) => choice.TranslatePoint(default, content);
    });

    [Fact]
    public Task A_problem_is_said_when_it_appears() => WpfApp.RunAsync(async () =>
    {
        using var app = await WindowStates.StartAsync("not saved");
        var editor = app.List.Editor!;

        var problems = Layout.Shown(await Layout.ShowAsync(app)).OfType<TextBlock>().ToList();

        foreach (var text in new[] { editor.GeneralProblem, editor.Key.Refusal })
        {
            var problem = problems.Single(p => p.Text == text);
            Assert.Equal(text, Announce.GetText(problem));
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(problem));
        }
    });

    private static List<RadioButton> ChoicesIn(FrameworkElement content) =>
        [.. Layout.Shown(Layout.Shown(content).OfType<QuickChatEditor>().Single()).OfType<RadioButton>()];
}
