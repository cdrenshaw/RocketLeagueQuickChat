namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>What an import does with one item of the file.</summary>
public enum ImportItemFate
{
    /// <summary>Comes in as it is in the file.</summary>
    Imported,

    /// <summary>Comes in without its key and turned off: the key is taken, unknown or can't be a quick chat key.</summary>
    ImportedWithoutKey,

    /// <summary>The same message, chat and key are already there, or earlier in the file.</summary>
    Duplicate,

    /// <summary>Can't come in: no message, one the rules reject, an unknown chat, or no room left.</summary>
    Rejected,
}
