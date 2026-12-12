using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Infrastructure.Persistence;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Persistence;

public sealed class StorageFailureTests
{
    [Theory]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(13)]
    [InlineData(14)]
    public void Codes_the_player_can_fix_are_fixable(int code)
    {
        var bare = new SqliteException("x", code);
        var wrapped = new DbUpdateException("x", bare);

        Assert.Equal(StorageProblem.Fixable, StorageFailure.Classify(bare, out var bareCode));
        Assert.Equal(StorageProblem.Fixable, StorageFailure.Classify(wrapped, out var wrappedCode));
        Assert.Equal(code, bareCode);
        Assert.Equal(code, wrappedCode);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(26)]
    public void A_damaged_file_is_damaged(int code)
    {
        var bare = new SqliteException("x", code);

        Assert.Equal(StorageProblem.Damaged, StorageFailure.Classify(bare, out var bareCode));
        Assert.Equal(StorageProblem.Damaged, StorageFailure.Classify(new DbUpdateException("x", bare), out _));
        Assert.Equal(code, bareCode);
    }

    [Fact]
    public void Other_failures_are_left_alone()
    {
        Exception[] failures =
        [
            new SqliteException("x", 19),
            new DbUpdateException("x", new SqliteException("x", 19)),
            new SqliteException("x", 1),
            new InvalidOperationException("x"),
            new OperationCanceledException(),
        ];

        Assert.All(failures, failure => Assert.Equal(StorageProblem.None, StorageFailure.Classify(failure, out _)));
    }

    [Fact]
    public void A_user_facing_exception_is_never_classified_again()
    {
        var sorted = new UserFacingException("x", new SqliteException("x", 8));

        Assert.Equal(StorageProblem.None, StorageFailure.Classify(sorted, out var code));
        Assert.Equal(0, code);
    }

    [Fact]
    public void File_system_failures_are_fixable()
    {
        Assert.Equal(StorageProblem.Fixable, StorageFailure.Classify(new IOException("x"), out _));
        Assert.Equal(StorageProblem.Fixable, StorageFailure.Classify(new UnauthorizedAccessException("x"), out _));
    }
}
