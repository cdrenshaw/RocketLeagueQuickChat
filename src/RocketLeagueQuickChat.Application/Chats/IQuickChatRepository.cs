using RocketLeagueQuickChat.Domain.Chats;

namespace RocketLeagueQuickChat.Application.Chats;

/// <summary>
/// The stored quick chats. Called on the thread pool, never on the input, typing or UI thread: the services and the loader
/// move there before their first call, so an implementation may complete synchronously (SQLite's async methods do). A data
/// file that is read-only, full, locked by another program, out of reach or damaged is a <see cref="UserFacingException"/>;
/// anything else propagates.
/// </summary>
public interface IQuickChatRepository
{
    /// <summary>
    /// Every stored quick chat, ordered by sort order, then id. Never throws for row content: a row whose message breaks a
    /// current rule, or that holds a value no quick chat can have, is skipped and counted; one whose trigger can't be used
    /// loads without it; and either way the row's trigger is cleared in the database in the same call.
    /// </summary>
    Task<StoredQuickChats> ListAsync(CancellationToken cancellationToken);

    /// <summary>Inserts <paramref name="chat"/>, or updates the row with its id.</summary>
    Task SaveAsync(QuickChat chat, CancellationToken cancellationToken);

    /// <summary>Inserts or updates each chat, in one transaction, leaving every other row alone. An empty list does nothing.</summary>
    Task SaveManyAsync(IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken);

    /// <summary>Deletes the row with <paramref name="id"/>; an unknown id does nothing.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes every row, then inserts <paramref name="chats"/>, in one transaction.</summary>
    Task ReplaceAllAsync(IReadOnlyList<QuickChat> chats, CancellationToken cancellationToken);
}
