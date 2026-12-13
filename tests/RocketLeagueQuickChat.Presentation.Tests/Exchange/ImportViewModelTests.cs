using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Tests.TestSupport;

namespace RocketLeagueQuickChat.Presentation.Tests.Exchange;

public sealed class ImportViewModelTests
{
    private static readonly ExchangeItem New = new("What a save!", "team", "F15", true);
    private static readonly ExchangeItem Known = new("GG", "all", "F13", true);
    private static readonly ExchangeItem TakenKey = new("Thanks!", "all", "F13", true);
    private static readonly ExchangeItem NoChat = new("Sorry!", "global", null, true);

    private static readonly QuickChat Existing = TestChats.Chat("GG", TestChats.F13);

    public static TheoryData<string, string, string> Texts => new()
    {
        { "new", "Adds 1.", "Deletes your quick chat, then adds 1." },
        { "known", "Adds nothing: you have them all already.", "Deletes your quick chat, then adds 1." },
        { "new known", "Adds 1. Skips 1 duplicate.", "Deletes your quick chat, then adds 2." },
        { "new new", "Adds 1. Skips 1 duplicate.", "Deletes your quick chat, then adds 1. Skips 1 duplicate." },
        { "known bad", "Adds nothing.", "Deletes your quick chat, then adds 1." },
        { "new new new known", "Adds 1. Skips 3 duplicates.", "Deletes your quick chat, then adds 2. Skips 2 duplicates." },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public async Task Each_way_says_what_it_would_do(string file, string add, string replace)
    {
        var import = await ImportAsync([Existing], [.. file.Split(' ').Select(item => item switch { "new" => New, "known" => Known, _ => NoChat })]);

        Assert.True(import.HasChoice);
        Assert.Null(import.OnlyText);
        Assert.Equal((add, replace), (import.AddText, import.ReplaceText));
    }

    [Fact]
    public async Task Adding_is_what_happens_unless_the_player_says_otherwise() =>
        Assert.Equal(ImportMode.Add, (await ImportAsync([Existing], New)).Mode);

    [Theory]
    [InlineData(1, "chats.json has 1 quick chat.")]
    [InlineData(3, "chats.json has 3 quick chats.")]
    public async Task It_says_how_many_are_in_the_file(int count, string expected) =>
        Assert.Equal(expected, (await ImportAsync([], [.. Enumerable.Repeat(New, count)])).FileText);

    /// <summary>Without quick chats of their own there is nothing to replace.</summary>
    [Fact]
    public async Task An_empty_list_leaves_no_choice()
    {
        var import = await ImportAsync([], New, TakenKey);

        Assert.True(import.CanImport);
        Assert.False(import.HasChoice);
        Assert.Equal("Adds 2.", import.OnlyText);
    }

    [Theory]
    [InlineData(1, "It can't be used.", "1 can't come in")]
    [InlineData(2, "None of them can be used.", "2 can't come in")]
    public async Task A_file_with_nothing_usable_says_so_and_why(int count, string text, string heading)
    {
        var import = await ImportAsync([Existing], [.. Enumerable.Repeat(NoChat, count)]);

        Assert.False(import.CanImport);
        Assert.False(import.HasChoice);
        Assert.Equal(text, import.OnlyText);
        var group = Assert.Single(import.Groups);
        Assert.Equal(heading, group.Heading);
        Assert.All(group.Items, item => Assert.Equal("Its chat must be all, team or party.", item.Reason));
    }

    [Fact]
    public async Task What_does_not_come_in_as_it_is_is_listed_with_the_reason()
    {
        var import = await ImportAsync([Existing], New, TakenKey, NoChat);

        Assert.True(import.HasGroups);
        Assert.Equal("1 comes in without its key, 1 can't come in", import.GroupsText);
        Assert.Equal(
            [("Thanks!", "F13 is already used by \"GG\"."), ("Sorry!", "Its chat must be all, team or party.")],
            import.Groups.SelectMany(group => group.Items).Select(item => (item.Label, item.Reason!)));
    }

    /// <summary>The key is free once the quick chat that has it is gone.</summary>
    [Fact]
    public async Task The_list_follows_the_choice()
    {
        var import = await ImportAsync([Existing], TakenKey);
        List<string?> changed = [];
        import.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        import.Mode = ImportMode.Replace;

        Assert.False(import.HasGroups);
        Assert.Empty(import.GroupsText);
        Assert.Equal(["Groups", "GroupsText", "HasGroups", "Mode"], changed.Order());
    }

    [Fact]
    public async Task Several_without_their_key_read_naturally() =>
        Assert.Equal(
            "2 come in without their key",
            (await ImportAsync([Existing], TakenKey, TakenKey with { Message = "No problem." })).GroupsText);

    /// <summary>What the dialog gets when the player picks a file with <paramref name="items"/>.</summary>
    private static async Task<ImportViewModel> ImportAsync(QuickChat[] existing, params ExchangeItem[] items)
    {
        using var app = await Harness.StartAsync(existing);
        app.Files.Document = new ExchangeDocument(1, null, items);
        app.Dialogs.ImportFile = () => Task.FromResult<string?>(@"C:\Files\chats.json");
        ImportViewModel? shown = null;
        app.Dialogs.Import = import =>
        {
            shown = import;
            return Task.FromResult(false);
        };

        await app.Exchange.ImportCommand.ExecuteAsync(null);

        Assert.NotNull(shown);
        return shown;
    }
}
