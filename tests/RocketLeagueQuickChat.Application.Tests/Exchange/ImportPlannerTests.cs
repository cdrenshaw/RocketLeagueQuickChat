using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Exchange;

public class ImportPlannerTests
{
    private int nextId;

    public static TheoryData<string> RejectedMessages => ["too long", "line break", "emoji"];

    // Modes and duplicates

    [Fact]
    public void Add_keeps_existing_chats_and_appends_new_ones_after_them()
    {
        var first = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var second = TestChats.Chat("Nice shot!", sortOrder: 5);

        var plan = Plan(TestChats.Snapshot(first, second), ImportMode.Add, Item("What a save!", "team"), Item("Thanks!"));

        Assert.Equal(ImportMode.Add, plan.Mode);
        Assert.Equal(2, plan.ExistingCount);
        Assert.Equal(["GG", "Nice shot!", "What a save!", "Thanks!"], plan.Result.Chats.Select(c => c.Message));
        Assert.Equal([0, 5, 6, 7], plan.Result.Chats.Select(c => c.SortOrder));
        Assert.Same(first, plan.Result.Chats[0]);
        Assert.Same(second, plan.Result.Chats[1]);
    }

    [Fact]
    public void Add_lists_only_the_new_chats_to_save()
    {
        var existing = TestChats.Chat("GG", TestChats.F13);

        var plan = Plan(TestChats.Snapshot(existing), ImportMode.Add, Item("What a save!", "team"), Item("Thanks!"));

        Assert.Equal(["What a save!", "Thanks!"], plan.NewChats.Select(c => c.Message));
        Assert.Equal(plan.Result.Chats.Skip(1), plan.NewChats);
        Assert.Equal(2, plan.ImportedCount);
    }

    [Fact]
    public void Replace_saves_the_whole_result()
    {
        var existing = TestChats.Chat("GG", TestChats.F13, sortOrder: 9);

        var plan = Plan(TestChats.Snapshot(existing), ImportMode.Replace, Item("What a save!", "team"), Item("Thanks!"));

        Assert.Equal(1, plan.ExistingCount);
        Assert.Equal(plan.Result.Chats, plan.NewChats);
        Assert.Equal(["What a save!", "Thanks!"], plan.Result.Chats.Select(c => c.Message));
        Assert.Equal([0, 1], plan.Result.Chats.Select(c => c.SortOrder));
    }

    [Fact]
    public void Add_skips_an_exact_duplicate_of_an_existing_chat()
    {
        var existing = TestChats.Chat("GG", TestChats.F13);

        var plan = Plan(TestChats.Snapshot(existing), ImportMode.Add, Item("  GG  ", "ALL", "F13"));

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.Duplicate, item.Fate);
        Assert.Equal("Already in your quick chats.", item.Reason);
        Assert.Null(item.ChatId);
        Assert.Empty(plan.NewChats);
        Assert.Equal(1, plan.DuplicateCount);
    }

    [Fact]
    public void An_exact_duplicate_earlier_in_the_file_is_skipped()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", "all", "F13"), Item("GG", "all", "F13"));

        Assert.Equal([ImportItemFate.Imported, ImportItemFate.Duplicate], plan.Items.Select(i => i.Fate));
        Assert.Equal("Appears earlier in this file.", plan.Items[1].Reason);
        Assert.Single(plan.NewChats);
    }

    [Fact]
    public void The_same_message_with_another_channel_or_key_is_not_a_duplicate()
    {
        var existing = TestChats.Chat("GG", TestChats.F13);

        var plan = Plan(
            TestChats.Snapshot(existing),
            ImportMode.Add,
            Item("GG", "team", "F14"),
            Item("GG", "all", "F15"));

        Assert.All(plan.Items, i => Assert.Equal(ImportItemFate.Imported, i.Fate));
        Assert.Equal(2, plan.ImportedCount);
    }

    [Fact]
    public void Replace_ignores_existing_chats_for_duplicates_and_keys()
    {
        var existing = TestChats.Chat("GG", TestChats.F13);

        var plan = Plan(TestChats.Snapshot(existing), ImportMode.Replace, Item("GG", "all", "F13"));

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.Imported, item.Fate);
        Assert.Equal(TestChats.F13, Assert.Single(plan.Result.Chats).Trigger);
        Assert.NotEqual(existing.Id, plan.Result.Chats[0].Id);
    }

    [Fact]
    public void Replace_still_checks_chat_keys()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Replace, Item("GG", "all", "T"));

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.ImportedWithoutKey, item.Fate);
        Assert.Equal("T opens All chat in Rocket League, so it can't also be a quick chat key.", item.Reason);
        Assert.Null(Assert.Single(plan.Result.Chats).Trigger);
    }

    // Chats that come in without a key

    [Fact]
    public void A_key_used_by_an_existing_chat_comes_in_without_a_key()
    {
        var existing = TestChats.Chat("Nice shot!", TestChats.F13);

        var plan = Plan(TestChats.Snapshot(existing), ImportMode.Add, Item("GG", "all", "F13"));

        AssertCameInWithoutKey(plan, "F13 is already used by \"Nice shot!\".");
        Assert.Equal(TestChats.F13, plan.Result.Find(existing.Id)?.Trigger);
    }

    [Fact]
    public void A_chat_key_as_a_trigger_comes_in_without_a_key()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", "all", "y"));

        AssertCameInWithoutKey(plan, "Y opens Team chat in Rocket League, so it can't also be a quick chat key.");
    }

    [Fact]
    public void A_key_used_by_an_earlier_item_comes_in_without_a_key()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("First", "all", "F13"), Item("Second", "all", "F13"));

        Assert.Equal(ImportItemFate.Imported, plan.Items[0].Fate);
        Assert.Equal(ImportItemFate.ImportedWithoutKey, plan.Items[1].Fate);
        Assert.Equal("F13 is already used by \"First\".", plan.Items[1].Reason);
        Assert.Equal([TestChats.F13, null], plan.NewChats.Select(c => c.Trigger));
        Assert.All(plan.NewChats, c => Assert.True(c.IsEnabled));
    }

    [Fact]
    public void An_unknown_key_name_comes_in_without_a_key()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", "all", " Hyper+Q "));

        AssertCameInWithoutKey(plan, "RL Quick Chat doesn't recognize the key \"Hyper+Q\".");
    }

    /// <summary>A damaged file can have anything there, and the player would have to scroll past all of it.</summary>
    [Theory]
    [InlineData(40, 'Q', "RL Quick Chat doesn't recognize the key \"QQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQ\".")]
    [InlineData(41, 'Q', "RL Quick Chat doesn't recognize its key.")]
    [InlineData(3, '\u0007', "RL Quick Chat doesn't recognize its key.")]
    public void A_key_name_that_nobody_could_read_is_left_out(int length, char character, string reason)
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", "all", new string(character, length)));

        AssertCameInWithoutKey(plan, reason);
    }

    [Fact]
    public void A_key_that_cannot_be_a_trigger_comes_in_without_a_key()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", "all", "F12"));

        AssertCameInWithoutKey(plan, "Windows reserves F12 for debuggers, so it can't be a quick chat key.");
    }

    [Fact]
    public void A_chat_that_is_off_in_the_file_stays_off_without_its_key()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, new ExchangeItem("GG", "all", "T", false));

        Assert.Equal(ImportItemFate.ImportedWithoutKey, Assert.Single(plan.Items).Fate);
        Assert.False(Assert.Single(plan.NewChats).IsEnabled);
    }

    /// <summary>The player fixes a key and tries again, or imports a file a second time by mistake.</summary>
    [Fact]
    public void Importing_a_file_twice_adds_nothing_the_second_time()
    {
        ExchangeItem[] file = [Item("GG", "all", "F13"), Item("Nice shot!", "all", "T"), Item("Thanks!", "all", "Hyper+Q"), Item("Sorry!")];
        var existing = TestChats.Chat("What a save!", TestChats.F13);
        var first = Plan(TestChats.Snapshot(existing), ImportMode.Add, file);

        var second = Plan(TestChats.Snapshot([.. first.Result.Chats]), ImportMode.Add, file);

        Assert.Equal(4, first.ImportedCount);
        Assert.Equal(0, second.ImportedCount);
        Assert.All(second.Items, i => Assert.Equal((ImportItemFate.Duplicate, "Already in your quick chats."), (i.Fate, i.Reason)));
    }

    [Fact]
    public void A_chat_that_would_lose_its_key_is_skipped_when_one_with_another_key_says_the_same()
    {
        var plan = Plan(
            TestChats.Snapshot(TestChats.Chat("GG", TestChats.F13), TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1)),
            ImportMode.Add,
            Item("GG", "all", "F14"),
            Item("GG", "team", "F14"));

        Assert.Equal([ImportItemFate.Duplicate, ImportItemFate.ImportedWithoutKey], plan.Items.Select(i => i.Fate));
    }

    /// <summary>The app says that it needs a key. The player gives it one, and imports the file again later.</summary>
    [Fact]
    public void A_chat_that_has_been_given_a_key_since_does_not_come_in_again()
    {
        var given = TestChats.Chat("Sorry!", TestChats.F14);

        var plan = Plan(TestChats.Snapshot(given), ImportMode.Add, Item("Sorry!"), Item("Sorry!", "team"));

        Assert.Equal((ImportItemFate.Duplicate, "Already in your quick chats."), (plan.Items[0].Fate, plan.Items[0].Reason));
        Assert.Equal(ImportItemFate.Imported, plan.Items[1].Fate);
    }

    /// <summary>An export brings back what was exported, so a copy without a key that the player made comes in too.</summary>
    [Theory]
    [InlineData(ImportMode.Add)]
    [InlineData(ImportMode.Replace)]
    public void A_chat_that_never_had_a_key_comes_in_beside_one_that_says_the_same(ImportMode mode)
    {
        var plan = Plan(TestChats.Snapshot(), mode, Item("GG", "all", "F13"), Item("GG"));

        Assert.All(plan.Items, i => Assert.Equal(ImportItemFate.Imported, i.Fate));
    }

    // Rejections and fields

    [Fact]
    public void An_unknown_channel_is_rejected_with_its_reason()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", "global"));

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.Rejected, item.Fate);
        Assert.Equal("Its chat must be all, team or party.", item.Reason);
        Assert.Equal("GG", item.Label);
        Assert.Null(item.ChatId);
        Assert.Empty(plan.NewChats);
        Assert.Equal(1, plan.RejectedCount);
    }

    [Fact]
    public void Channel_names_match_ignoring_case()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG", " TEAM "), Item("Party on", "Party"));

        Assert.Equal([Channel.Team, Channel.Party], plan.NewChats.Select(c => c.Channel));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void A_missing_message_is_rejected(string? message)
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, new ExchangeItem(message, "all", null, true));

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.Rejected, item.Fate);
        Assert.Equal("It has no message.", item.Reason);
        Assert.Equal("Item 1", item.Label);
    }

    [Theory]
    [MemberData(nameof(RejectedMessages))]
    public void A_message_the_domain_rejects_is_rejected_with_the_domain_reason(string caseName)
    {
        var (message, reason) = caseName switch
        {
            "too long" => (new string('a', QuickChat.MaxMessageLength + 1), "Keep it to 250 characters or fewer."),
            "line break" => ("GG\ngo", "A message can't contain line breaks, tabs or invisible characters."),
            "emoji" => ("GG \U0001F600", "Emoji and similar symbols can't be typed into chat."),
            _ => throw new ArgumentOutOfRangeException(nameof(caseName), caseName, null),
        };

        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item(message));

        var item = Assert.Single(plan.Items);
        Assert.Equal(ImportItemFate.Rejected, item.Fate);
        Assert.Equal(reason, item.Reason);
        Assert.Empty(plan.NewChats);
    }

    [Fact]
    public void A_message_with_U_FFFE_is_rejected_and_the_rest_come_in()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG\uFFFEgo"), Item("Nice shot!"));

        Assert.Equal([ImportItemFate.Rejected, ImportItemFate.Imported], plan.Items.Select(i => i.Fate));
        Assert.Equal("A message can't contain line breaks, tabs or invisible characters.", plan.Items[0].Reason);
        Assert.Equal(["Nice shot!"], plan.NewChats.Select(c => c.Message));
    }

    [Fact]
    public void A_missing_enabled_flag_means_on()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, new ExchangeItem("GG", "all", "F13", null));

        Assert.True(Assert.Single(plan.NewChats).IsEnabled);
    }

    [Fact]
    public void A_disabled_item_stays_off()
    {
        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, new ExchangeItem("GG", "all", "F13", false));

        Assert.Equal(ImportItemFate.Imported, Assert.Single(plan.Items).Fate);
        var chat = Assert.Single(plan.NewChats);
        Assert.False(chat.IsEnabled);
        Assert.Equal(TestChats.F13, chat.Trigger);
    }

    [Fact]
    public void Items_past_200_chats_in_add_mode_are_rejected()
    {
        var existing = Enumerable.Range(0, QuickChatSet.MaxCount - 1).Select(i => TestChats.Chat($"Chat {i}", sortOrder: i)).ToArray();

        var plan = Plan(TestChats.Snapshot(existing), ImportMode.Add, Item("First"), Item("Second"), Item("Third"));

        Assert.Equal([ImportItemFate.Imported, ImportItemFate.Rejected, ImportItemFate.Rejected], plan.Items.Select(i => i.Fate));
        Assert.Equal("You can have up to 200 quick chats.", plan.Items[1].Reason);
        Assert.Equal(QuickChatSet.MaxCount, plan.Result.Chats.Count);
    }

    // File-level check

    [Fact]
    public void A_file_with_more_than_200_items_throws()
    {
        var items = Enumerable.Range(0, ExchangeFormat.MaxQuickChats + 1).Select(i => Item($"Chat {i}")).ToArray();

        var exception = Assert.Throws<UserFacingException>(() => Plan(TestChats.Snapshot(), ImportMode.Replace, items));

        Assert.Equal(ExchangeFormat.TooManyMessage, exception.Message);
    }

    // Numbering and order

    [Fact]
    public void Sort_orders_follow_file_order()
    {
        var plan = Plan(
            TestChats.Snapshot(),
            ImportMode.Replace,
            Item("First"),
            Item("Rejected", "global"),
            Item("Second"),
            Item("Third"));

        Assert.Equal(["First", "Second", "Third"], plan.Result.Chats.Select(c => c.Message));
        Assert.Equal([0, 1, 2], plan.Result.Chats.Select(c => c.SortOrder));
    }

    [Fact]
    public void Adding_after_a_chat_with_the_largest_sort_order_still_imports()
    {
        var last = TestChats.Chat("GG", sortOrder: int.MaxValue);

        var plan = Plan(TestChats.Snapshot(last), ImportMode.Add, Item("First"), Item("Second"));

        Assert.Equal(2, plan.ImportedCount);
        Assert.All(plan.NewChats, c => Assert.Equal(int.MaxValue, c.SortOrder));
    }

    [Fact]
    public void Items_are_numbered_from_one()
    {
        var long50 = new string('x', 50);

        var plan = Plan(TestChats.Snapshot(), ImportMode.Add, Item("GG"), new ExchangeItem(null, "all", null, null), Item(long50));

        Assert.Equal([1, 2, 3], plan.Items.Select(i => i.Number));
        Assert.Equal(["GG", "Item 2", new string('x', 39) + "…"], plan.Items.Select(i => i.Label));
    }

    [Fact]
    public void Every_item_gets_exactly_one_result()
    {
        var existing = TestChats.Chat("GG", TestChats.F13);

        var plan = Plan(
            TestChats.Snapshot(existing),
            ImportMode.Add,
            Item("GG", "all", "F13"),
            Item("Nice shot!", "all", "F13"),
            Item("What a save!", "nowhere"),
            Item("Thanks!", "team", "F14"));

        Assert.Equal(4, plan.Items.Count);
        Assert.Equal(
            [ImportItemFate.Duplicate, ImportItemFate.ImportedWithoutKey, ImportItemFate.Rejected, ImportItemFate.Imported],
            plan.Items.Select(i => i.Fate));
        Assert.Equal((2, 1, 1, 1), (plan.ImportedCount, plan.WithoutKeyCount, plan.DuplicateCount, plan.RejectedCount));
        Assert.Equal(plan.NewChats.Select(c => (Guid?)c.Id), plan.Items.Where(i => i.ChatId is not null).Select(i => i.ChatId));
    }

    private static ExchangeItem Item(string? message, string channel = "all", string? trigger = null) => new(message, channel, trigger, true);

    private static void AssertCameInWithoutKey(ImportPlan plan, string reason)
    {
        var item = plan.Items[^1];
        Assert.Equal(ImportItemFate.ImportedWithoutKey, item.Fate);
        Assert.Equal(reason, item.Reason);
        var chat = plan.NewChats[^1];
        Assert.Equal(chat.Id, item.ChatId);
        Assert.Null(chat.Trigger);
        Assert.True(chat.IsEnabled);
        Assert.Equal(1, plan.WithoutKeyCount);
    }

    private ImportPlan Plan(ConfigurationSnapshot current, ImportMode mode, params ExchangeItem[] items) =>
        ImportPlanner.Plan(new ExchangeDocument(1, null, items), current, mode, NewId);

    /// <summary>Predictable ids: 00000001-…, 00000002-…, and so on.</summary>
    private Guid NewId() => new(++nextId, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]);
}
