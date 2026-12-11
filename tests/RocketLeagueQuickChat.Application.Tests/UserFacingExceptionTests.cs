using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Application.Tests;

public class UserFacingExceptionTests
{
    [Fact]
    public void A_message_exception_has_no_field_problems()
    {
        var plain = new UserFacingException("Couldn't save.");
        var wrapped = new UserFacingException("Couldn't save.", new IOException("Disk full."));

        Assert.Equal("Couldn't save.", plain.Message);
        Assert.Empty(plain.Problems);
        Assert.Empty(wrapped.Problems);
        Assert.IsType<IOException>(wrapped.InnerException);
    }

    [Fact]
    public void A_problem_exception_joins_the_problem_messages()
    {
        Problem[] problems = [new("Message", "Type a message."), new("Trigger", "Pick a key.")];

        var exception = new UserFacingException(problems);

        Assert.Equal("Type a message. Pick a key.", exception.Message);
        Assert.Equal(problems, exception.Problems);
    }

    [Fact]
    public void A_problem_exception_needs_at_least_one_problem() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new UserFacingException(Array.Empty<Problem>()));
}
