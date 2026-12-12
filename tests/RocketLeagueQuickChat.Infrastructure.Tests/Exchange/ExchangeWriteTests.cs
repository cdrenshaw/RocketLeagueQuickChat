using System.Text;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Infrastructure.Exchange;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Exchange;

public sealed class ExchangeWriteTests
{
    private static readonly string GoldenPath = Path.Combine(AppContext.BaseDirectory, "Exchange", "Golden", "export-v1.json");

    private static readonly ExchangeDocument GoldenDocument = new(
        1,
        new DateTimeOffset(2026, 12, 11, 10, 30, 0, TimeSpan.Zero),
        [new ExchangeItem("Don't \"push\" café <3 & +1", "team", "Ctrl+F2", true), new ExchangeItem("GG", "all", null, false)]);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_document_writes_the_golden_export()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "export.json");

        await new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, Token);

        // The golden file may be checked out with either line ending; the export itself always has CRLF.
        var golden = (await File.ReadAllTextAsync(GoldenPath, Token)).ReplaceLineEndings("\r\n");
        var bytes = await File.ReadAllBytesAsync(path, Token);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Equal(golden, text);
        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.EndsWith("}\r\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_export_reads_back_as_the_document_it_wrote()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "export.json");
        var document = new ExchangeDocument(
            ExchangeFormat.CurrentSchemaVersion,
            new DateTimeOffset(2026, 12, 11, 22, 15, 30, TimeSpan.FromHours(-8)),
            [
                new ExchangeItem("What a save! \"Nice\" \\ 100% über", "party", "Ctrl+Alt+Shift+F13", true),
                new ExchangeItem("Tab\there", "all", null, false),
                new ExchangeItem(null, null, null, null),
            ]);
        var exchange = new JsonQuickChatExchange();

        await exchange.WriteAsync(path, document, Token);
        var read = await exchange.ReadAsync(path, Token);

        Assert.Equal(document.SchemaVersion, read.SchemaVersion);
        Assert.Equal(document.ExportedAt, read.ExportedAt);
        Assert.Equal(document.ExportedAt?.Offset, read.ExportedAt?.Offset);
        Assert.Equal(document.QuickChats, read.QuickChats);
    }

    [Fact]
    public async Task Writing_over_an_existing_file_replaces_it_and_leaves_no_temporary_file()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, new string('n', 200) + ".json");
        await File.WriteAllTextAsync(path, "old", Token);

        await new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, Token);

        Assert.Equal(JsonQuickChatExchange.Serialize(GoldenDocument), await File.ReadAllBytesAsync(path, Token));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(folder.Path)));
    }

    [Fact]
    public async Task An_export_replaces_the_old_file_instead_of_writing_into_it()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "export.json");
        var other = Path.Combine(folder.Path, "other.json");
        await File.WriteAllTextAsync(path, "old", Token);
        File.CreateHardLink(other, path);

        await new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, Token);

        // Both names were one file. A move gives the target's name a new one; writing into it would change both.
        Assert.NotEqual("old", await File.ReadAllTextAsync(path, Token));
        Assert.Equal("old", await File.ReadAllTextAsync(other, Token));
    }

    [Fact]
    public async Task A_read_only_target_is_a_could_not_write_error_and_keeps_its_content()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "export.json");
        await File.WriteAllTextAsync(path, "old", Token);
        File.SetAttributes(path, FileAttributes.ReadOnly);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, Token));

        Assert.Equal(ExchangeFormat.CouldNotWriteMessage, exception.Message);
        Assert.IsType<UnauthorizedAccessException>(exception.InnerException);
        Assert.Equal("old", await File.ReadAllTextAsync(path, Token));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(folder.Path)));
    }

    [Fact]
    public async Task A_missing_folder_is_a_could_not_write_error()
    {
        using var folder = new TempFolder();                      // never created
        var path = Path.Combine(folder.Path, "export.json");

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, Token));

        Assert.Equal(ExchangeFormat.CouldNotWriteMessage, exception.Message);
        Assert.IsType<DirectoryNotFoundException>(exception.InnerException);
        Assert.False(Directory.Exists(folder.Path));
    }

    [Fact]
    public async Task A_cancelled_export_leaves_the_target_untouched_and_creates_no_file()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "export.json");
        await File.WriteAllTextAsync(path, "old", Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, new CancellationToken(canceled: true)));

        Assert.Equal("old", await File.ReadAllTextAsync(path, Token));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(folder.Path)));
    }

    [Fact]
    public async Task A_cancelled_export_never_touches_the_folder()
    {
        using var folder = new TempFolder();                      // never created, so touching it would be a different error
        var path = Path.Combine(folder.Path, "export.json");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new JsonQuickChatExchange().WriteAsync(path, GoldenDocument, new CancellationToken(canceled: true)));
    }

    private static TempFolder CreatedFolder()
    {
        var folder = new TempFolder();
        Directory.CreateDirectory(folder.Path);
        return folder;
    }
}
