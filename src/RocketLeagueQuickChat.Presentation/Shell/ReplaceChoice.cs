namespace RocketLeagueQuickChat.Presentation.Shell;

/// <summary>What to do about quick chats that an import would replace.</summary>
public enum ReplaceChoice
{
    /// <summary>Leave everything as it is. Also when the question went away without an answer.</summary>
    Cancel,

    /// <summary>Delete them, and take the ones from the file.</summary>
    Replace,

    /// <summary>Save them to a file first, then ask again.</summary>
    ExportFirst,
}
