using System.Globalization;
using Microsoft.Extensions.Logging;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

/// <summary>
/// "2026-12-11 09:00:00.000 +00:00 INF Category[3001] Message", then the exception on the next lines. Folders from the
/// player's profile are written as %APPDATA%, %LOCALAPPDATA% or %USERPROFILE%, so a log attached to a public issue doesn't
/// carry their Windows user name.
/// </summary>
internal static class LogLineFormatter
{
    public static string Format(LogEntry entry, IReadOnlyList<KeyValuePair<string, string>> redactions)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(redactions);
        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{entry.Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {LevelName(entry.Level)} {entry.Category}[{entry.EventId}] {entry.Message}");
        if (entry.Exception is { } exception)
        {
            line += Environment.NewLine + Describe(exception);
        }

        foreach (var (folder, placeholder) in redactions)
        {
            line = line.Replace(folder, placeholder, StringComparison.OrdinalIgnoreCase);
        }

        return line;
    }

    /// <summary>The profile folders to hide, longest first so %APPDATA% wins over %USERPROFILE%.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> RedactionsForCurrentUser() =>
    [
        .. new[]
        {
            KeyValuePair.Create(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "%APPDATA%"),
            KeyValuePair.Create(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "%LOCALAPPDATA%"),
            KeyValuePair.Create(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%"),
        }
        .Where(r => r.Key.Length > 0)
        .OrderByDescending(r => r.Key.Length),
    ];

    public static string LevelName(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRC",
        LogLevel.Debug => "DBG",
        LogLevel.Information => "INF",
        LogLevel.Warning => "WRN",
        LogLevel.Error => "ERR",
        LogLevel.Critical => "CRT",
        _ => "???",
    };

    private static string Describe(Exception exception)
    {
        try
        {
            return exception.ToString();
        }
        catch (Exception ex)
        {
            // Any exception type can override ToString or Message, and one that throws mustn't cost the entry.
            return $"{exception.GetType().FullName} (describing it failed with {ex.GetType().FullName})";
        }
    }
}
