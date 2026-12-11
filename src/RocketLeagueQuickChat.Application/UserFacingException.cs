using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Application;

/// <summary>
/// A problem the player can act on. <see cref="Exception.Message"/> is shown as it is; <see cref="Problems"/>, when there
/// are any, belong beside their inputs.
/// </summary>
public sealed class UserFacingException : Exception
{
    public UserFacingException(string message)
        : base(message) => Problems = [];

    public UserFacingException(string message, Exception innerException)
        : base(message, innerException) => Problems = [];

    /// <summary>The message is the problems' messages joined with one space. There must be at least one problem.</summary>
    public UserFacingException(IReadOnlyList<Problem> problems)
        : base(JoinMessages(problems)) => Problems = [.. problems];

    /// <summary>The problems behind this exception, each for its own input; empty for the message constructors.</summary>
    public IReadOnlyList<Problem> Problems { get; }

    private static string JoinMessages(IReadOnlyList<Problem> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        ArgumentOutOfRangeException.ThrowIfZero(problems.Count, nameof(problems));

        return string.Join(" ", problems.Select(p => p.Message));
    }
}
