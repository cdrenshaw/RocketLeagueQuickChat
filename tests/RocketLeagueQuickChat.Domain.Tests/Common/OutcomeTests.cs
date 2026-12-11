using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Domain.Tests.Common;

public class OutcomeTests
{
    [Fact]
    public void A_valid_outcome_has_its_value_and_no_problems()
    {
        var outcome = Outcome.Valid("ok");

        Assert.True(outcome.IsValid);
        Assert.Empty(outcome.Problems);
        Assert.Equal("ok", outcome.Value);
    }

    [Fact]
    public void Reading_the_value_of_an_invalid_outcome_throws_with_its_problems()
    {
        var outcome = Outcome.Invalid<string>([new Problem("A", "First."), new Problem("B", "Second.")]);

        Assert.False(outcome.IsValid);
        var error = Assert.Throws<InvalidOperationException>(() => outcome.Value);
        Assert.Contains("First. Second.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_invalid_outcome_needs_a_problem() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Outcome.Invalid<string>([]));

    [Fact]
    public void From_creates_the_value_only_when_there_are_no_problems()
    {
        var created = 0;

        var invalid = Outcome.From([new Problem("A", "No.")], () => ++created);
        var valid = Outcome.From([], () => ++created);

        Assert.False(invalid.IsValid);
        Assert.Equal(1, valid.Value);
        Assert.Equal(1, created);
    }
}
