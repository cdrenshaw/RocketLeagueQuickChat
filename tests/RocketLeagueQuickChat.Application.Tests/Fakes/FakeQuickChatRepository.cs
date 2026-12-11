using RocketLeagueQuickChat.Application.Chats;
using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Tests.Fakes;

/// <summary>
/// The stored quick chats, in memory. Each call is recorded in <see cref="Calls"/> ("ListAsync", "SaveAsync",
/// "SaveManyAsync(2)", "DeleteAsync", "ReplaceAllAsync(3)"). <see cref="FailNext"/> makes the next call throw before it
/// changes anything, and <see cref="FailOn"/> the next call of one kind; <see cref="Gate"/>, when set, holds every call
/// until it completes. <see cref="CallsOffThreadPool"/> counts calls made on a thread that isn't a thread pool thread.
/// </summary>
internal sealed class FakeQuickChatRepository : IQuickChatRepository
{
    private readonly Lock sync = new();
    private readonly Dictionary<Guid, QuickChat> store = [];
    private readonly List<string> calls = [];
    private int callsOffThreadPool;
    private Exception? failNext;
    private (string Call, Exception Exception)? failOn;
    private IReadOnlyList<QuickChat>? lastSaveMany;
    private IReadOnlyList<QuickChat>? lastReplaceAll;

    /// <summary>What <see cref="ListAsync"/> reports as skipped rows.</summary>
    public int Unreadable { get; set; }

    /// <summary>What <see cref="ListAsync"/> reports as rows loaded without their trigger.</summary>
    public int TriggersDropped { get; set; }

    /// <summary>When set, every call waits for it before doing anything else.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Calls made on a thread that isn't a thread pool thread: in the app, the UI thread.</summary>
    public int CallsOffThreadPool => Volatile.Read(ref callsOffThreadPool);

    public IReadOnlyList<string> Calls
    {
        get
        {
            lock (sync)
            {
                return [.. calls];
            }
        }
    }

    /// <summary>Every stored quick chat, by sort order.</summary>
    public IReadOnlyList<QuickChat> Stored
    {
        get
        {
            lock (sync)
            {
                return [.. store.Values.OrderBy(c => c.SortOrder)];
            }
        }
    }

    public IReadOnlyList<QuickChat>? LastSaveMany
    {
        get
        {
            lock (sync)
            {
                return lastSaveMany;
            }
        }
    }

    public IReadOnlyList<QuickChat>? LastReplaceAll
    {
        get
        {
            lock (sync)
            {
                return lastReplaceAll;
            }
        }
    }

    /// <summary>Stores <paramref name="chats"/> without recording a call.</summary>
    public void Seed(params IEnumerable<QuickChat> chats)
    {
        lock (sync)
        {
            foreach (var chat in chats)
            {
                store[chat.Id] = chat;
            }
        }
    }

    public void FailNext(Exception exception)
    {
        lock (sync)
        {
            failNext = exception;
        }
    }

    /// <summary>
    /// Makes the next call named <paramref name="call"/> ("SaveManyAsync", without the count) throw before it changes
    /// anything. Other calls go through.
    /// </summary>
    public void FailOn(string call, Exception exception)
    {
        lock (sync)
        {
            failOn = (call, exception);
        }
    }

    public async Task<StoredQuickChats> ListAsync(CancellationToken cancellationToken)
    {
        await EnterAsync("ListAsync", cancellationToken);
        return new StoredQuickChats(Stored, Unreadable, TriggersDropped);
    }

    public async Task SaveAsync(QuickChat chat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        await EnterAsync("SaveAsync", cancellationToken);
        lock (sync)
        {
            store[chat.Id] = chat;
        }
    }

    public async Task SaveManyAsync(IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chats);
        await EnterAsync($"SaveManyAsync({chats.Count})", cancellationToken);
        lock (sync)
        {
            lastSaveMany = [.. chats];
            foreach (var chat in chats)
            {
                store[chat.Id] = chat;
            }
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await EnterAsync("DeleteAsync", cancellationToken);
        lock (sync)
        {
            _ = store.Remove(id);
        }
    }

    public async Task ReplaceAllAsync(IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chats);
        await EnterAsync($"ReplaceAllAsync({chats.Count})", cancellationToken);
        lock (sync)
        {
            lastReplaceAll = [.. chats];
            store.Clear();
            foreach (var chat in chats)
            {
                store[chat.Id] = chat;
            }
        }
    }

    private async Task EnterAsync(string call, CancellationToken cancellationToken)
    {
        if (!Thread.CurrentThread.IsThreadPoolThread)
        {
            Interlocked.Increment(ref callsOffThreadPool);
        }

        Exception? failure;
        TaskCompletionSource? gate;
        lock (sync)
        {
            calls.Add(call);
            failure = failNext;
            failNext = null;
            if (failure is null && failOn is { } on && (call == on.Call || call.StartsWith(on.Call + "(", StringComparison.Ordinal)))
            {
                failure = on.Exception;
                failOn = null;
            }

            gate = Gate;
        }

        if (gate is not null)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (failure is not null)
        {
            throw failure;
        }
    }
}
