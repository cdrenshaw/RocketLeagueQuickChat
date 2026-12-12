using System.Globalization;
using System.Text;

namespace RocketLeagueQuickChat.Infrastructure.Logging;

/// <summary>
/// Writes entries to logs\app-yyyyMMdd.log, one file per local day, each at most <see cref="MaxFileBytes"/>. Only the
/// background writer calls it, and it never throws: an entry it can't write is counted, and the count is written before
/// the next entry that can be.
/// </summary>
internal sealed class LogFileWriter(string folder, IReadOnlyList<KeyValuePair<string, string>> redactions) : IDisposable
{
    public const long MaxFileBytes = 10 * 1024 * 1024;

    // Kept free below MaxFileBytes for the lost-entries line and the size-limit line, so a file never passes the limit.
    private const long NoticeRoom = 256;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly int NewLineBytes = Utf8.GetByteCount(Environment.NewLine);
    private StreamWriter? writer;
    private string? path;
    private DateOnly day;
    private long size;
    private bool full;

    /// <summary>
    /// Entries lost and not yet reported in the file: dropped from the queue, refused by the disk or over the day's size
    /// limit.
    /// </summary>
    public int Lost { get; private set; }

    public void Write(LogEntry entry, int droppedBefore)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Lost += droppedBefore;
        try
        {
            var entryDay = DateOnly.FromDateTime(entry.Timestamp.DateTime);

            // The player may have deleted the log, or its folder, while it was open.
            if (writer is null || entryDay != day || !File.Exists(path))
            {
                Open(entryDay);
            }

            if (full)
            {
                Lost++;
                return;
            }

            if (Lost > 0)
            {
                WriteLine(string.Create(CultureInfo.InvariantCulture, $"{entry.Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} WRN {Lost} log entries were lost."));
                Lost = 0;
            }

            var line = LogLineFormatter.Format(entry, redactions);
            if (size + Utf8.GetByteCount(line) + NewLineBytes > MaxFileBytes - NoticeRoom)
            {
                WriteLine(string.Create(CultureInfo.InvariantCulture, $"{entry.Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} WRN The log reached its daily size limit; later entries today are dropped."));
                full = true;
                Lost++;
                return;
            }

            WriteLine(line);
        }
        catch (Exception)
        {
            // A full disk, a folder replaced by a file, denied access or anything else: the entry is lost, never the logger.
            Lost++;
            Close();
        }
    }

    public void Dispose() => Close();

    private void Open(DateOnly entryDay)
    {
        Close();
        Directory.CreateDirectory(folder);                       // recreated if the player deleted it
        path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"app-{entryDay:yyyyMMdd}.log"));

        // Shared for reading, writing and deleting, so the player can open or delete the log while the app runs.
        // Unbuffered, so a line the disk refuses fails in Write, where it's counted, and Close has nothing left to write.
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
        writer = new StreamWriter(stream, Utf8) { AutoFlush = true };
        day = entryDay;
        size = stream.Length;
        full = size > MaxFileBytes - NoticeRoom;                // filled by an earlier run today
        LogRetention.Prune(folder, entryDay);
    }

    private void WriteLine(string line)
    {
        writer!.WriteLine(line);
        size += Utf8.GetByteCount(line) + NewLineBytes;
    }

    private void Close()
    {
        var current = writer;
        writer = null;
        try
        {
            current?.Dispose();
        }
        catch (Exception)
        {
            // Every line was written or counted in Write; there is nothing more to do with the file.
        }
    }
}
