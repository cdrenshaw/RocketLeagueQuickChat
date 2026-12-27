using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Tests.Fakes;
using RocketLeagueQuickChat.Application.Tests.TestSupport;
using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Common;
using RocketLeagueQuickChat.Domain.Keys;

namespace RocketLeagueQuickChat.Application.Tests.Chats;

public sealed class QuickChatServiceTests : IDisposable
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);
    private static readonly KeyChord F1 = new(VirtualKeys.F1);
    private static readonly KeyChord F2 = new(VirtualKeys.F1 + 1);
    private static readonly KeyChord F3 = new(VirtualKeys.F1 + 2);
    private static readonly KeyChord F4 = new(VirtualKeys.F1 + 3);
    private static readonly KeyChord F5 = new(VirtualKeys.F1 + 4);

    private readonly FakeQuickChatRepository chats = new();
    private readonly ActiveConfiguration configuration = new();
    private readonly FakeHotkeySource hotkeys = new();
    private readonly ListLogger<QuickChatService> logger = new();
    private readonly QuickChatService service;

    public QuickChatServiceTests() => service = new QuickChatService(chats, configuration, hotkeys, logger);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IReadOnlyList<QuickChat> Current => configuration.Current.Chats.Chats;

    public void Dispose() => configuration.Dispose();

    // Saving

    [Fact]
    public async Task Saving_a_new_chat_persists_and_publishes_it()
    {
        await Use();

        var saved = await service.SaveAsync(Draft("GG", TestChats.F13), Token);

        Assert.Equal("GG", saved.Chat.Message);
        Assert.Equal(TestChats.F13, saved.Chat.Trigger);
        Assert.NotEqual(Guid.Empty, saved.Chat.Id);
        Assert.Empty(saved.Warnings);
        Assert.Equal([saved.Chat], chats.Stored);
        Assert.Equal([saved.Chat], Current);
        Assert.Equal(["SaveAsync"], chats.Calls);
        Assert.Contains(2001, logger.EventIds);
    }

    [Fact]
    public async Task A_new_chat_goes_after_the_last()
    {
        await Use(TestChats.Chat("GG", sortOrder: 0), TestChats.Chat("Nice shot!", sortOrder: 4));

        var saved = await service.SaveAsync(Draft("Thanks!"), Token);

        Assert.Equal(5, saved.Chat.SortOrder);
        Assert.Same(saved.Chat, Current[^1]);
    }

    [Fact]
    public async Task Chats_can_still_be_added_after_one_with_the_largest_sort_order()
    {
        var last = TestChats.Chat("GG", sortOrder: int.MaxValue);
        await Use(last);

        var saved = await service.SaveAsync(Draft("Thanks!"), Token);
        var copy = await service.DuplicateAsync(last.Id, Token);
        var examples = await service.AddExamplesAsync(Token);

        Assert.All([saved.Chat, copy, .. examples], c => Assert.Equal(int.MaxValue, c.SortOrder));
        Assert.Equal(3 + ExampleChats.All.Count, Current.Count);
    }

    [Fact]
    public async Task An_invalid_message_throws_with_the_domain_problems_and_saves_nothing()
    {
        var before = await Use();

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => service.SaveAsync(Draft("   "), Token));

        Assert.Equal([new Problem(QuickChat.MessageField, "Type a message.")], exception.Problems);
        Assert.Empty(chats.Calls);
        Assert.Same(before, configuration.Current);
    }

    [Fact]
    public async Task A_trigger_used_by_another_chat_throws_naming_that_chat()
    {
        var before = await Use(TestChats.Chat("Nice shot!", TestChats.F13));

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => service.SaveAsync(Draft("GG", TestChats.F13), Token));

        Assert.Equal([new Problem(QuickChat.TriggerField, "F13 is already used by \"Nice shot!\".")], exception.Problems);
        Assert.Empty(chats.Calls);
        Assert.Same(before, configuration.Current);
    }

    [Fact]
    public async Task A_plain_chat_key_as_a_trigger_throws()
    {
        await Use();

        var exception = await Assert.ThrowsAsync<UserFacingException>(
            () => service.SaveAsync(Draft("GG", new KeyChord(VirtualKeys.T)), Token));

        Assert.Equal(
            [new Problem(QuickChat.TriggerField, "T opens All chat in Rocket League, so it can't also be a quick chat key.")],
            exception.Problems);
        Assert.Empty(chats.Calls);
    }

    [Fact]
    public async Task Editing_keeps_the_id_and_position()
    {
        var first = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var second = TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 3);
        await Use(first, second);

        var saved = await service.SaveAsync(new QuickChatDraft(first.Id, "GG go!", Channel.Team, TestChats.F13), Token);

        Assert.Equal(first.Id, saved.Chat.Id);
        Assert.Equal(0, saved.Chat.SortOrder);
        Assert.Equal(["GG go!", "Nice shot!"], Current.Select(c => c.Message));
        Assert.Equal(Channel.Team, Current[0].Channel);
        Assert.Equal(2, chats.Stored.Count);
    }

    // The card's switch may be used while the editor is open, even while that change is still being stored.
    [Fact]
    public async Task Editing_leaves_the_switch_as_it_is_when_the_save_runs()
    {
        var chat = TestChats.Chat("GG", TestChats.F13);
        await Use(chat);

        var gate = new TaskCompletionSource();
        chats.Gate = gate;
        var switchedOff = service.SetEnabledAsync(chat.Id, false, Token);
        Assert.True(SpinWait.SpinUntil(() => chats.Calls.Count == 1, Bound));
        var saved = service.SaveAsync(new QuickChatDraft(chat.Id, "GG go!", Channel.All, TestChats.F13), Token);
        gate.SetResult();
        await switchedOff;
        _ = await saved;

        Assert.Equal(("GG go!", false), (Assert.Single(Current).Message, Current[0].IsEnabled));
    }

    [Fact]
    public async Task Saving_a_deleted_chat_throws_that_it_no_longer_exists()
    {
        await Use(TestChats.Chat("GG", TestChats.F13));

        var exception = await Assert.ThrowsAsync<UserFacingException>(
            () => service.SaveAsync(new QuickChatDraft(Guid.NewGuid(), "GG", Channel.All, null), Token));

        Assert.Equal(QuickChatService.ChatGoneMessage, exception.Message);
        Assert.Empty(chats.Calls);
    }

    [Fact]
    public async Task Saving_warns_when_another_app_holds_the_key()
    {
        await Use();
        hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;

        var saved = await service.SaveAsync(Draft("GG", TestChats.F13), Token);

        Assert.Equal([saved.Chat], Current);
        Assert.Equal(
            [new Problem(QuickChat.TriggerField, "Another app is using F13, so this quick chat may not work. Try a different key if it doesn't.")],
            saved.Warnings);
        var logged = Assert.Single(logger.Entries, e => e.EventId.Id == 2007);
        Assert.DoesNotContain("GG", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saving_warns_about_a_typing_key_trigger()
    {
        await Use();
        var g = new KeyChord((ushort)'G');

        var saved = await service.SaveAsync(Draft("GG", g), Token);

        Assert.Equal(g, saved.Chat.Trigger);
        Assert.Equal(g.WarningsAsTrigger(QuickChat.TriggerField), saved.Warnings);
        Assert.NotEmpty(saved.Warnings);
    }

    [Fact]
    public async Task The_201st_chat_is_refused()
    {
        var full = Enumerable.Range(0, QuickChatSet.MaxCount).Select(i => TestChats.Chat($"Chat {i}", sortOrder: i)).ToArray();
        await Use(full);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => service.SaveAsync(Draft("One more"), Token));

        Assert.Equal([new Problem(QuickChatSet.ListField, "You can have up to 200 quick chats.")], exception.Problems);
        Assert.Equal(QuickChatSet.MaxCount, Current.Count);
        Assert.Empty(chats.Calls);
    }

    // Delete, restore, enable and duplicate

    [Fact]
    public async Task Deleting_removes_and_returns_the_chat()
    {
        var gg = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var nice = TestChats.Chat("Nice shot!", sortOrder: 1);
        await Use(gg, nice);

        var deleted = await service.DeleteAsync(gg.Id, Token);

        Assert.Same(gg, deleted);
        Assert.Equal([nice], Current);
        Assert.Equal([nice], chats.Stored);
        Assert.Equal(["DeleteAsync"], chats.Calls);
    }

    [Fact]
    public async Task Deleting_a_missing_chat_does_nothing()
    {
        var before = await Use(TestChats.Chat("GG", TestChats.F13));

        var deleted = await service.DeleteAsync(Guid.NewGuid(), Token);

        Assert.Null(deleted);
        Assert.Empty(chats.Calls);
        Assert.Same(before, configuration.Current);
    }

    [Fact]
    public async Task Restoring_brings_back_the_same_id_and_position()
    {
        var gg = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var nice = TestChats.Chat("Nice shot!", sortOrder: 1);
        await Use(gg, nice);
        var deleted = await service.DeleteAsync(gg.Id, Token);
        Assert.NotNull(deleted);

        var restored = await service.RestoreAsync(deleted, Token);

        Assert.Same(gg, restored.Chat);
        Assert.Empty(restored.Warnings);
        Assert.Equal([gg, nice], Current);
        Assert.Equal([gg, nice], chats.Stored);
    }

    [Fact]
    public async Task Restoring_when_its_key_is_taken_restores_it_without_a_key_and_warns()
    {
        var gg = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        await Use(gg);
        var deleted = await service.DeleteAsync(gg.Id, Token);
        Assert.NotNull(deleted);
        _ = await service.SaveAsync(Draft("Nice shot!", TestChats.F13), Token);

        var restored = await service.RestoreAsync(deleted, Token);

        Assert.Equal(gg.Id, restored.Chat.Id);
        Assert.Equal(0, restored.Chat.SortOrder);
        Assert.Null(restored.Chat.Trigger);
        Assert.Equal(
            [new Problem(QuickChat.TriggerField, "F13 is already used by \"Nice shot!\". It came back without a key.")],
            restored.Warnings);
        Assert.Equal(2, Current.Count);
        Assert.Contains(Current, c => c.Id == gg.Id && c.Trigger is null);
        Assert.Contains(Current, c => c.Message == "Nice shot!" && c.Trigger == TestChats.F13);
        Assert.Contains(chats.Stored, c => c.Id == gg.Id && c.Trigger is null);
    }

    [Fact]
    public async Task Turning_a_chat_off_persists_and_publishes()
    {
        var gg = TestChats.Chat("GG", TestChats.F13);
        await Use(gg);

        var changed = await service.SetEnabledAsync(gg.Id, false, Token);

        Assert.False(changed.IsEnabled);
        Assert.Equal(gg.Id, changed.Id);
        Assert.Equal([changed], Current);
        Assert.Equal([changed], chats.Stored);

        await Assert.ThrowsAsync<UserFacingException>(() => service.SetEnabledAsync(Guid.NewGuid(), true, Token));
    }

    [Fact]
    public async Task Duplicating_copies_message_and_channel_without_a_key_at_the_end()
    {
        var gg = TestChats.Chat("GG", TestChats.F13, Channel.Team, enabled: false, sortOrder: 0);
        var nice = TestChats.Chat("Nice shot!", sortOrder: 2);
        await Use(gg, nice);

        var copy = await service.DuplicateAsync(gg.Id, Token);

        Assert.NotEqual(gg.Id, copy.Id);
        Assert.Equal(("GG", Channel.Team, (KeyChord?)null, true, 3), (copy.Message, copy.Channel, copy.Trigger, copy.IsEnabled, copy.SortOrder));
        Assert.Equal([gg, nice, copy], Current);
        Assert.Contains(copy, chats.Stored);

        var gone = await Assert.ThrowsAsync<UserFacingException>(() => service.DuplicateAsync(Guid.NewGuid(), Token));
        Assert.Equal(QuickChatService.ChatGoneMessage, gone.Message);
    }

    // Examples

    [Fact]
    public async Task The_examples_are_added_on_F1_to_F5_in_one_save()
    {
        await Use(TestChats.Chat("GG", TestChats.F13, sortOrder: 4));

        var added = await service.AddExamplesAsync(Token);

        Assert.Equal(
            [
                ("Problem.", Channel.All, (KeyChord?)F1, 5),
                ("Oops, quick chat!", Channel.All, (KeyChord?)F2, 6),
                ("Kobe!", Channel.All, (KeyChord?)F3, 7),
                ("This is Fortnite!", Channel.All, (KeyChord?)F4, 8),
                ("Spanish!", Channel.Team, (KeyChord?)F5, 9),
            ],
            added.Select(c => (c.Message, c.Channel, c.Trigger, c.SortOrder)));
        Assert.All(added, c => Assert.True(c.IsEnabled));
        Assert.Equal(["SaveManyAsync(5)"], chats.Calls);
        Assert.Equal(added, chats.LastSaveMany);
        Assert.Equal(["GG", .. added.Select(c => c.Message)], Current.Select(c => c.Message));
    }

    [Fact]
    public async Task Examples_already_there_are_skipped()
    {
        await Use(TestChats.Chat("Problem.", sortOrder: 0));

        var added = await service.AddExamplesAsync(Token);

        var others = ExampleChats.All.Where(e => e.Message != "Problem.").Select(e => e.Message).ToList();
        Assert.Equal(others, added.Select(c => c.Message));
        Assert.Equal([$"SaveManyAsync({others.Count})"], chats.Calls);

        var again = await service.AddExamplesAsync(Token);

        Assert.Empty(again);
        Assert.Equal([$"SaveManyAsync({others.Count})"], chats.Calls);
    }

    [Fact]
    public async Task An_example_whose_key_is_taken_comes_without_a_key()
    {
        await Use(TestChats.Chat("Mine", F1, sortOrder: 0));

        var added = await service.AddExamplesAsync(Token);

        Assert.Equal(ExampleChats.All.Select(e => e.Message), added.Select(c => c.Message));
        Assert.Equal([null, F2, F3, F4, F5], added.Select(c => c.Trigger));
        Assert.Equal(F1, Current[0].Trigger);
    }

    [Fact]
    public async Task A_failed_example_save_adds_nothing()
    {
        var before = await Use();
        chats.FailNext(new IOException("The disk is full."));

        await Assert.ThrowsAsync<IOException>(() => service.AddExamplesAsync(Token));

        Assert.Same(before, configuration.Current);
        Assert.Empty(chats.Stored);
    }

    // Failures, concurrency and probes

    [Theory]
    [InlineData("Save")]
    [InlineData("Delete")]
    [InlineData("Restore")]
    [InlineData("SetEnabled")]
    [InlineData("Duplicate")]
    public async Task A_repository_failure_leaves_the_snapshot_unchanged(string operation)
    {
        var gg = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var before = await Use(gg);
        var raised = 0;
        configuration.Changed += (_, _) => raised++;
        Func<Task> change = operation switch
        {
            "Save" => () => service.SaveAsync(Draft("Nice shot!", TestChats.F14), Token),
            "Delete" => () => service.DeleteAsync(gg.Id, Token),
            "Restore" => () => service.RestoreAsync(TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1), Token),
            "SetEnabled" => () => service.SetEnabledAsync(gg.Id, false, Token),
            "Duplicate" => () => service.DuplicateAsync(gg.Id, Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null),
        };
        chats.FailNext(new UserFacingException("Your disk is full."));

        await Assert.ThrowsAsync<UserFacingException>(change);

        Assert.Same(before, configuration.Current);
        Assert.Equal(0, raised);
        Assert.Equal([gg], chats.Stored);

        // The gate was released: the same change then goes through.
        await change().WaitAsync(Bound, Token);
        Assert.NotSame(before, configuration.Current);
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Two_saves_at_once_both_land()
    {
        await Use();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        chats.Gate = gate;

        var first = service.SaveAsync(Draft("GG", TestChats.F13), Token);
        var second = service.SaveAsync(Draft("Nice shot!", TestChats.F14), Token);
        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);

        gate.SetResult();
        var saved = await Task.WhenAll(first, second).WaitAsync(Bound, Token);

        Assert.Equal(saved.Select(s => s.Chat.Id).Order(), Current.Select(c => c.Id).Order());
        Assert.Equal(2, chats.Stored.Count);
        Assert.Equal(2, Current.Select(c => c.SortOrder).Distinct().Count());
    }

    [Theory]
    [InlineData("Save")]
    [InlineData("Delete")]
    [InlineData("Restore")]
    [InlineData("SetEnabled")]
    [InlineData("Duplicate")]
    [InlineData("AddExamples")]
    public async Task A_change_called_from_the_UI_thread_reaches_the_repository_on_the_thread_pool(string operation)
    {
        var gg = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        await Use(gg);
        Func<Task> change = operation switch
        {
            "Save" => () => service.SaveAsync(Draft("Nice shot!", TestChats.F14), Token),
            "Delete" => () => service.DeleteAsync(gg.Id, Token),
            "Restore" => () => service.RestoreAsync(TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1), Token),
            "SetEnabled" => () => service.SetEnabledAsync(gg.Id, false, Token),
            "Duplicate" => () => service.DuplicateAsync(gg.Id, Token),
            "AddExamples" => () => service.AddExamplesAsync(Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null),
        };

        // The gate is free, so without a move to the thread pool the repository would run on the calling thread.
        await CallerThread.Start(change).WaitAsync(Bound, Token);

        Assert.Single(chats.Calls);
        Assert.Equal(0, chats.CallsOffThreadPool);
    }

    [Fact]
    public async Task Finding_keys_in_use_returns_the_chats_another_app_blocks()
    {
        var blocked = TestChats.Chat("GG", TestChats.F13, sortOrder: 0);
        var free = TestChats.Chat("Nice shot!", TestChats.F14, sortOrder: 1);
        var off = TestChats.Chat("Thanks!", TestChats.F15, enabled: false, sortOrder: 2);
        var keyless = TestChats.Chat("What a save!", sortOrder: 3);
        await Use(blocked, free, off, keyless);
        hotkeys.ProbeResults[TestChats.F13] = ProbeResult.InUse;
        hotkeys.ProbeResults[TestChats.F15] = ProbeResult.InUse;

        var inUse = await service.FindKeysInUseAsync(Token);

        Assert.Equal([blocked.Id], inUse);
        var logged = Assert.Single(logger.Entries, e => e.EventId.Id == 2008);
        Assert.Equal("Probed 2 keys; another app holds 1", logged.Message);
    }

    private static QuickChatDraft Draft(string message, KeyChord? trigger = null, Channel channel = Channel.All) =>
        new(null, message, channel, trigger);

    /// <summary>Publishes the test settings with <paramref name="existing"/> and stores them; returns the snapshot.</summary>
    private async Task<ConfigurationSnapshot> Use(params QuickChat[] existing)
    {
        var snapshot = TestChats.Snapshot(existing);
        chats.Seed(existing);
        await TestConfiguration.Publish(configuration, snapshot);
        return snapshot;
    }
}
