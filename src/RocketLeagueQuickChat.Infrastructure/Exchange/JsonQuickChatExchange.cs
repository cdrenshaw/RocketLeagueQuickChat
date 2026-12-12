using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Exchange;

namespace RocketLeagueQuickChat.Infrastructure.Exchange;

/// <summary>Reads and writes export files; see <see cref="IQuickChatExchange"/> for the order of checks.</summary>
internal sealed class JsonQuickChatExchange : IQuickChatExchange
{
    private static readonly JsonDocumentOptions DocumentOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        IndentSize = 4,
        NewLine = "\r\n",

        // A local file, never embedded in HTML: apostrophes, &, <, >, + and accents stay as typed.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public async Task<ExchangeDocument> ReadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();

        long length;
        try
        {
            length = new FileInfo(path).Length;                  // metadata only: a locked big file is still "too large"
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserFacingException(ExchangeFormat.CouldNotReadMessage, ex);
        }

        if (length > ExchangeFormat.MaxFileBytes)
        {
            throw new UserFacingException(ExchangeFormat.TooLargeMessage);
        }

        var bytes = await ReadBytesAsync(path, cancellationToken).ConfigureAwait(false);
        return Parse(bytes);
    }

    public async Task WriteAsync(string path, ExchangeDocument document, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();       // a cancelled export never touches the folder
        var bytes = Serialize(document);

        string? temp = null;
        var moved = false;
        try
        {
            var full = Path.GetFullPath(path);
            var folder = Path.GetDirectoryName(full) ?? throw new IOException("The export path has no folder.");

            // Beside the target, so the move is a rename on one volume. Short, so a long target name still fits.
            temp = Path.Combine(folder, "~rlqc-" + Guid.NewGuid().ToString("N")[..8] + ".tmp");
            var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await using (stream.ConfigureAwait(false))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();   // the last point at which a cancel leaves the target as it was
            File.Move(temp, full, overwrite: true);
            moved = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserFacingException(ExchangeFormat.CouldNotWriteMessage, ex);
        }
        finally
        {
            if (!moved && temp is not null)
            {
                TryDelete(temp);
            }
        }
    }

    internal static byte[] Serialize(ExchangeDocument document)
    {
        var file = new ExportFileJson
        {
            SchemaVersion = document.SchemaVersion,
            App = ExchangeFormat.AppName,
            ExportedAt = document.ExportedAt,
            QuickChats = [.. document.QuickChats.Select(i => new ExportItemJson { Message = i.Message, Channel = i.Channel, Trigger = i.Trigger, Enabled = i.Enabled })],
        };

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            JsonSerializer.Serialize(writer, file, ExchangeJsonContext.Default.ExportFileJson);
        }

        buffer.Write("\r\n"u8);
        return buffer.WrittenSpan.ToArray();                    // Utf8JsonWriter never writes a byte order mark
    }

    internal static ExchangeDocument Parse(byte[] bytes)
    {
        var utf8 = AsUtf8(bytes);
        try
        {
            using var json = JsonDocument.Parse(utf8, DocumentOptions);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("app", out var app) || app.ValueKind != JsonValueKind.String || !app.ValueEquals(ExchangeFormat.AppName)
                || !root.TryGetProperty("schemaVersion", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetDouble(out var number) || number < 1)
            {
                throw NotAnExport(null);
            }

            if (number > ExchangeFormat.CurrentSchemaVersion)    // 1e400 reads as infinity, so it lands here too
            {
                throw new UserFacingException(ExchangeFormat.NewerVersionMessage);   // before the items are parsed
            }

            if (number != Math.Floor(number))
            {
                throw NotAnExport(null);
            }

            var file = root.Deserialize(ExchangeJsonContext.Default.ExportFileJson);
            if (file?.QuickChats is not { } items || items.Any(i => i is null))      // a null item doesn't throw
            {
                throw NotAnExport(null);
            }

            return new ExchangeDocument((int)number, file.ExportedAt, [.. items.Select(i => new ExchangeItem(i!.Message, i.Channel, i.Trigger, i.Enabled))]);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // JsonElement's lookups throw InvalidOperationException, not JsonException, for a lone surrogate escape in a
            // root property name or in "app".
            throw NotAnExport(ex);
        }
    }

    /// <summary>
    /// The bytes as UTF-8 without a byte order mark. JsonDocument refuses a BOM, and a hand-edited file may have been saved
    /// as UTF-16, which is turned into UTF-8 here.
    /// </summary>
    private static ReadOnlyMemory<byte> AsUtf8(byte[] bytes) => bytes switch
    {
        [0xEF, 0xBB, 0xBF, ..] => bytes.AsMemory(3),
        [0xFF, 0xFE, ..] => Encoding.UTF8.GetBytes(Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2)),
        [0xFE, 0xFF, ..] => Encoding.UTF8.GetBytes(Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2)),
        _ => bytes,
    };

    private static async Task<byte[]> ReadBytesAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            // Share everything: an editor, a sync client or a virus scanner may hold the file open.
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            await using (stream.ConfigureAwait(false))
            {
                if (stream.Length > ExchangeFormat.MaxFileBytes)   // grew since the first check
                {
                    throw new UserFacingException(ExchangeFormat.TooLargeMessage);
                }

                var bytes = new byte[stream.Length];
                await stream.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
                return bytes;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserFacingException(ExchangeFormat.CouldNotReadMessage, ex);
        }
    }

    private static UserFacingException NotAnExport(Exception? inner) =>
        inner is null ? new(ExchangeFormat.NotAnExportMessage) : new(ExchangeFormat.NotAnExportMessage, inner);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A temporary file left behind is harmless; the export failed either way.
        }
    }
}
