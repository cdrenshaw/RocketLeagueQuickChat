using RocketLeagueQuickChat.Infrastructure.Windows.Input;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Input;

public sealed class ToolhelpProcessDirectoryTests
{
    [Fact]
    public void The_snapshot_finds_this_test_program() =>
        Assert.Equal(Path.GetFileName(Environment.ProcessPath), new ToolhelpProcessDirectory().ExeNameOf((uint)Environment.ProcessId));

    // Process ids are multiples of four, so this one can't exist.
    [Fact]
    public void A_process_that_isnt_running_has_no_name() =>
        Assert.Equal("", new ToolhelpProcessDirectory().ExeNameOf(uint.MaxValue - 2));
}
