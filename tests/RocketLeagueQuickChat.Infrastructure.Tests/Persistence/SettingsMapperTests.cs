using RocketLeagueQuickChat.Domain.Chats;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Domain.Typing;
using RocketLeagueQuickChat.Infrastructure.Persistence;
using RocketLeagueQuickChat.Infrastructure.Persistence.Mapping;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

public sealed class SettingsMapperTests
{
    /// <summary>Every property differs from its default.</summary>
    private static readonly AppSettings Changed = AppSettings.Default with
    {
        IsEnabled = false,
        OnlyWhenGameFocused = false,
        ChannelKeys = ChannelKeyBindings.Create(VirtualKeys.U, VirtualKeys.A, VirtualKeys.F13).Value,
        Typing = TypingSettings.Create(40, 20, pressesOnly: false).Value,
        GameDetection = GameDetection.Create("OtherGame.exe", "Other Game").Value,
        Theme = Theme.Dark,
        CheckForUpdates = false,
        DisclosureAcceptedVersion = 3,
        CloseNoticeShown = true,
    };

    [Fact]
    public void Default_settings_map_to_a_row_and_back_unchanged()
    {
        var stored = SettingsMapper.FromRow(SettingsMapper.ToRow(AppSettings.Default));

        Assert.Equal(AppSettings.Default, stored.Settings);
        Assert.Empty(stored.ResetParts);
    }

    [Fact]
    public void Changed_settings_map_to_a_row_and_back_unchanged()
    {
        var stored = SettingsMapper.FromRow(SettingsMapper.ToRow(Changed));

        Assert.Equal(Changed, stored.Settings);
        Assert.Empty(stored.ResetParts);
    }

    [Theory]
    [InlineData(SettingsMapper.ChannelKeysPart)]
    [InlineData(SettingsMapper.TypingPart)]
    [InlineData(SettingsMapper.GameDetectionPart)]
    [InlineData(SettingsMapper.ThemePart)]
    [InlineData(SettingsMapper.DisclosurePart)]
    public void A_stored_part_that_breaks_its_rule_falls_back_to_its_default_alone(string part)
    {
        var row = SettingsMapper.ToRow(Changed);
        AppSettings expected;
        switch (part)
        {
            case SettingsMapper.ChannelKeysPart:
                row.AllChatKey = 0x10000;
                expected = Changed with { ChannelKeys = ChannelKeyBindings.Default };
                break;
            case SettingsMapper.TypingPart:
                row.ChatOpenWaitMs = 5000;
                expected = Changed with { Typing = TypingSettings.Default };
                break;
            case SettingsMapper.GameDetectionPart:
                row.GameProcessName = "";
                expected = Changed with { GameDetection = GameDetection.Default };
                break;
            case SettingsMapper.ThemePart:
                row.Theme = 9;
                expected = Changed with { Theme = Theme.System };
                break;
            default:
                row.DisclosureAcceptedVersion = -1;
                expected = Changed with { DisclosureAcceptedVersion = 0 };
                break;
        }

        var stored = SettingsMapper.FromRow(row);

        Assert.Equal([part], stored.ResetParts);
        Assert.Equal(expected, stored.Settings);
    }

    // Each value casts to one its rule accepts.
    [Theory]
    [InlineData(nameof(SettingsRow.TeamChatKey), 0x10000 + VirtualKeys.A, SettingsMapper.ChannelKeysPart)]
    [InlineData(nameof(SettingsRow.TeamChatKey), VirtualKeys.A - 0x10000, SettingsMapper.ChannelKeysPart)]
    [InlineData(nameof(SettingsRow.PartyChatKey), 0x10000 + VirtualKeys.F13, SettingsMapper.ChannelKeysPart)]
    [InlineData(nameof(SettingsRow.ChatOpenWaitMs), (1L << 32) + 40, SettingsMapper.TypingPart)]
    [InlineData(nameof(SettingsRow.BatchPauseMs), (1L << 32) + 20, SettingsMapper.TypingPart)]
    [InlineData(nameof(SettingsRow.DisclosureAcceptedVersion), (1L << 32) + 1, SettingsMapper.DisclosurePart)]
    public void A_value_that_only_fits_when_cut_short_is_reset(string column, long value, string part)
    {
        var row = SettingsMapper.ToRow(Changed);
        switch (column)
        {
            case nameof(SettingsRow.TeamChatKey):
                row.TeamChatKey = value;
                break;
            case nameof(SettingsRow.PartyChatKey):
                row.PartyChatKey = value;
                break;
            case nameof(SettingsRow.ChatOpenWaitMs):
                row.ChatOpenWaitMs = value;
                break;
            case nameof(SettingsRow.BatchPauseMs):
                row.BatchPauseMs = value;
                break;
            default:
                row.DisclosureAcceptedVersion = value;
                break;
        }

        Assert.Equal([part], SettingsMapper.FromRow(row).ResetParts);
    }
}
