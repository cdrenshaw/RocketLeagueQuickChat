using System.Text;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Infrastructure.Exchange;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Exchange;

public sealed class ExchangeReadTests
{
    private static readonly string GoldenPath = Path.Combine(AppContext.BaseDirectory, "Exchange", "Golden", "export-v1.json");

    private static readonly ExchangeDocument GoldenDocument = new(
        1,
        new DateTimeOffset(2026, 12, 11, 10, 30, 0, TimeSpan.Zero),
        [new ExchangeItem("Don't \"push\" café <3 & +1", "team", "Ctrl+F2", true), new ExchangeItem("GG", "all", null, false)]);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_golden_export_reads_into_its_document()
    {
        var document = await new JsonQuickChatExchange().ReadAsync(GoldenPath, Token);

        Assert.Equal(GoldenDocument.SchemaVersion, document.SchemaVersion);
        Assert.Equal(GoldenDocument.ExportedAt, document.ExportedAt);
        Assert.Equal(TimeSpan.Zero, document.ExportedAt?.Offset);
        Assert.Equal(GoldenDocument.QuickChats, document.QuickChats);
    }

    [Fact]
    public async Task A_file_over_1_MB_is_too_large()
    {
        // A valid export padded with whitespace: the size alone decides.
        var golden = await File.ReadAllBytesAsync(GoldenPath, Token);
        byte[] bytes = [.. golden, .. Enumerable.Repeat((byte)' ', ExchangeFormat.MaxFileBytes + 1 - golden.Length)];

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => ReadAsync(bytes));

        Assert.Equal(ExchangeFormat.TooLargeMessage, exception.Message);
    }

    [Fact]
    public async Task A_locked_file_over_1_MB_is_too_large_not_unreadable()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "big.json");
        await File.WriteAllBytesAsync(path, new byte[ExchangeFormat.MaxFileBytes + 1], Token);
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => new JsonQuickChatExchange().ReadAsync(path, Token));

        Assert.Equal(ExchangeFormat.TooLargeMessage, exception.Message);
    }

    [Fact]
    public async Task A_missing_file_cannot_be_read()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "missing.json");

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => new JsonQuickChatExchange().ReadAsync(path, Token));

        Assert.Equal(ExchangeFormat.CouldNotReadMessage, exception.Message);
        Assert.IsType<FileNotFoundException>(exception.InnerException);
    }

    [Fact]
    public async Task A_locked_file_cannot_be_read()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "locked.json");
        File.Copy(GoldenPath, path);
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => new JsonQuickChatExchange().ReadAsync(path, Token));

        Assert.Equal(ExchangeFormat.CouldNotReadMessage, exception.Message);
        Assert.IsAssignableFrom<IOException>(exception.InnerException);
    }

    [Fact]
    public async Task A_file_another_program_has_open_for_writing_still_reads()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "open.json");
        File.Copy(GoldenPath, path);
        using var editor = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        var document = await new JsonQuickChatExchange().ReadAsync(path, Token);

        Assert.Equal(GoldenDocument.QuickChats, document.QuickChats);
    }

    [Fact]
    public async Task A_file_another_program_opened_for_deletion_still_reads()
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "temporary.json");
        File.Copy(GoldenPath, path);
        using var other = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 1, FileOptions.DeleteOnClose);

        var document = await new JsonQuickChatExchange().ReadAsync(path, Token);

        Assert.Equal(GoldenDocument.QuickChats, document.QuickChats);
    }

    [Fact]
    public async Task A_cancelled_read_throws_before_it_looks_for_the_file()
    {
        using var folder = CreatedFolder();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new JsonQuickChatExchange().ReadAsync(Path.Combine(folder.Path, "missing.json"), new CancellationToken(canceled: true)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("{}")]
    [InlineData("""{"schemaVersion":1,"quickChats":[]}""")]
    [InlineData("""{"schemaVersion":1,"app":"rocketleaguequickchat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":1,"app":1,"quickChats":[]}""")]
    [InlineData("""{"schemaVersion":2,"quickChats":[]}""")]
    [InlineData("""{"schemaVersion":2,"app":"OtherApp","quickChats":[]}""")]
    [InlineData("""{"app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":"1","app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":null,"app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":0,"app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":0.5,"app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":-1,"app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":-1e400,"app":"RocketLeagueQuickChat","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat"}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":{}}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":null}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[null]}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":["GG"]}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[{"enabled":"yes"}]}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[{"trigger":5}]}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","exportedAt":"yesterday","quickChats":[]}""")]
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[{"message":"\ud800"}]}""")]

    // JsonElement unescapes these two itself. Property lookup starts at the last property, so the bad name comes last; a
    // value shorter than the app name is refused before it is unescaped, so the bad "app" is longer.
    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[],"\ud800":1}""")]
    [InlineData("""{"schemaVersion":1,"app":"Rocket\ud800aaaaaaaaaaaaaaaaaaaaaaaaaaaa","quickChats":[]}""")]

    [InlineData("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[]""")]
    public async Task A_file_that_is_not_an_export_says_so(string json)
    {
        var exception = await Assert.ThrowsAsync<UserFacingException>(() => ReadAsync(json));

        Assert.Equal(ExchangeFormat.NotAnExportMessage, exception.Message);
    }

    // The items here aren't even a list: a newer version may change their shape, and the player should hear "update".
    [Theory]
    [InlineData("1.5")]
    [InlineData("2")]
    [InlineData("2.0")]
    [InlineData("2147483648")]
    [InlineData("1e400")]
    public async Task A_numerically_newer_schema_version_is_reported_before_the_items_are_read(string version)
    {
        var json = $$"""{"schemaVersion":{{version}},"app":"RocketLeagueQuickChat","quickChats":{"x":1} }""";

        var exception = await Assert.ThrowsAsync<UserFacingException>(() => ReadAsync(json));

        Assert.Equal(ExchangeFormat.NewerVersionMessage, exception.Message);
    }

    [Fact]
    public async Task A_schema_version_of_1_point_0_reads_as_1()
    {
        var document = await ReadAsync("""{"schemaVersion":1.0,"app":"RocketLeagueQuickChat","quickChats":[]}""");

        Assert.Equal(1, document.SchemaVersion);
    }

    [Fact]
    public async Task Comments_and_trailing_commas_are_accepted_inside_items_and_lists()
    {
        const string json = """
            /* exported by hand */ {"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[
              {"message":"GG", /* why */ "channel":"all", // a note
               "enabled":true,},
            ],}
            """;

        var document = await ReadAsync(json);

        Assert.Equal([new ExchangeItem("GG", "all", null, true)], document.QuickChats);
    }

    [Theory]
    [InlineData("UTF-8 with a BOM")]
    [InlineData("UTF-16 LE")]
    [InlineData("UTF-16 BE")]
    public async Task A_byte_order_mark_and_UTF_16_are_accepted(string encodingName)
    {
        const string json = """{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[{"message":"Olé","channel":"team"}]}""";
        Encoding encoding = encodingName switch
        {
            "UTF-8 with a BOM" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            "UTF-16 LE" => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            "UTF-16 BE" => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            _ => throw new ArgumentOutOfRangeException(nameof(encodingName), encodingName, null),
        };

        var document = await ReadAsync([.. encoding.GetPreamble(), .. encoding.GetBytes(json)]);

        Assert.Equal([new ExchangeItem("Olé", "team", null, null)], document.QuickChats);
    }

    [Fact]
    public async Task Unknown_properties_are_ignored()
    {
        var document = await ReadAsync("""
            {"schemaVersion":1,"app":"RocketLeagueQuickChat","theme":"dark","extra":{"nested":[1,2]},
             "quickChats":[{"id":42,"message":"GG","channel":"all","color":"red","trigger":"F13","enabled":true}]}
            """);

        Assert.Equal([new ExchangeItem("GG", "all", "F13", true)], document.QuickChats);
    }

    [Fact]
    public async Task Missing_item_fields_read_as_null()
    {
        var document = await ReadAsync("""{"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[{},{"message":"GG"}]}""");

        Assert.Null(document.ExportedAt);
        Assert.Equal([new ExchangeItem(null, null, null, null), new ExchangeItem("GG", null, null, null)], document.QuickChats);
    }

    [Fact]
    public async Task Values_of_the_right_type_pass_through_unchecked()
    {
        var message = new string('m', 1000);
        var others = string.Join(
            ",",
            Enumerable.Repeat("""{"message":"GG","channel":"all","trigger":null,"enabled":true}""", ExchangeFormat.MaxQuickChats));
        var json = $$"""
            {"schemaVersion":1,"app":"RocketLeagueQuickChat","quickChats":[
              {"message":"{{message}}","channel":"shout","trigger":"nonsense","enabled":false},{{others}}]}
            """;

        var document = await ReadAsync(json);

        Assert.Equal(ExchangeFormat.MaxQuickChats + 1, document.QuickChats.Count);
        Assert.Equal(new ExchangeItem(message, "shout", "nonsense", false), document.QuickChats[0]);
    }

    private static TempFolder CreatedFolder()
    {
        var folder = new TempFolder();
        Directory.CreateDirectory(folder.Path);
        return folder;
    }

    /// <summary>Reads <paramref name="json"/> from a file of its own, as UTF-8 without a byte order mark.</summary>
    private static Task<ExchangeDocument> ReadAsync(string json) => ReadAsync(Encoding.UTF8.GetBytes(json));

    private static async Task<ExchangeDocument> ReadAsync(byte[] bytes)
    {
        using var folder = CreatedFolder();
        var path = Path.Combine(folder.Path, "import.json");
        await File.WriteAllBytesAsync(path, bytes, Token);
        return await new JsonQuickChatExchange().ReadAsync(path, Token);
    }
}
