using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

/// <summary>Stored codes are the database's contract: changing one would misread every database already written.</summary>
public sealed class StoredCodesTests
{
    private const string StoredId = "0F8FAD5B-D9CB-469F-A165-70867728950E";

    [Theory]
    [InlineData(Channel.All, 0L)]
    [InlineData(Channel.Team, 1L)]
    [InlineData(Channel.Party, 2L)]
    public void Chat_codes_never_change(Channel channel, long code)
    {
        Assert.Equal(code, StoredCodes.ChannelCode(channel));
        Assert.Equal(channel, StoredCodes.ChannelFrom(code));
    }

    [Theory]
    [InlineData(Theme.System, 0L)]
    [InlineData(Theme.Light, 1L)]
    [InlineData(Theme.Dark, 2L)]
    public void Theme_codes_never_change(Theme theme, long code)
    {
        Assert.Equal(code, StoredCodes.ThemeCode(theme));
        Assert.Equal(theme, StoredCodes.ThemeFrom(code));
    }

    [Theory]
    [InlineData(3L)]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    public void An_unknown_code_reads_as_null(long code)
    {
        Assert.Null(StoredCodes.ChannelFrom(code));
        Assert.Null(StoredCodes.ThemeFrom(code));
    }

    [Fact]
    public void Ids_are_stored_as_upper_case_guid_text()
    {
        var id = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

        var text = StoredCodes.IdText(id);

        Assert.Equal(StoredId, text);
        Assert.True(StoredCodes.TryReadId(text, out var read));
        Assert.Equal(id, read);
    }

    [Theory]
    [InlineData(StoredId, true)]
    [InlineData("not-a-guid", false)]
    [InlineData("42", false)]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e", false)]
    [InlineData("{0F8FAD5B-D9CB-469F-A165-70867728950E}", false)]
    [InlineData("00000000-0000-0000-0000-000000000000", false)]
    [InlineData("", false)]
    public void Only_the_stored_form_of_a_guid_reads_as_an_id(string text, bool reads)
    {
        Assert.Equal(reads, StoredCodes.TryReadId(text, out _));
    }
}
