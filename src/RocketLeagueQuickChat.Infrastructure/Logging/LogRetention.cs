using System.Globalization;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

/// <summary>Keeps the newest daily log files. Only files named app-yyyyMMdd.log are ever deleted.</summary>
internal static class LogRetention
{
    public const int KeptFiles = 7;

    public static void Prune(string folder, DateOnly today)
    {
        try
        {
            List<(DateOnly Day, string Path)> dated = [];
            foreach (var path in Directory.EnumerateFiles(folder, "app-*.log"))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                if (name.Length == 12
                    && DateOnly.TryParseExact(name.AsSpan(4), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                    && day <= today)
                {
                    dated.Add((day, path));
                }
            }

            foreach (var (_, path) in dated.OrderByDescending(f => f.Day).Skip(KeptFiles))
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Tried again when the next day's file opens; the older files can still go now.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The folder can't be listed now; it's pruned when the next day's file opens.
        }
    }
}
