using System.IO;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Infrastructure;

namespace RocketLeagueQuickChat.UI.Startup;

/// <summary>Where this run keeps its data.</summary>
/// <param name="Paths">The database and the logs.</param>
/// <param name="IsOverridden">The folder came from <see cref="Variable"/>, not from the Windows profile.</param>
internal sealed record DataFolder(AppPaths Paths, bool IsOverridden)
{
    /// <summary>Names another folder, so trying out a build doesn't touch the player's own quick chats (ADR 0004).</summary>
    public const string Variable = "RLQC_DATA_FOLDER";

    /// <summary>A value that isn't a full path is a <see cref="UserFacingException"/>, rather than a surprise folder.</summary>
    public static DataFolder Resolve(string? variable)
    {
        if (string.IsNullOrWhiteSpace(variable))
        {
            return new DataFolder(AppPaths.ForCurrentUser(), IsOverridden: false);
        }

        return Path.IsPathFullyQualified(variable)
            ? new DataFolder(new AppPaths(variable), IsOverridden: true)
            : throw new UserFacingException($"{Variable} must be a full path, such as C:\\Temp\\RLQC. It is \"{variable}\".");
    }
}
