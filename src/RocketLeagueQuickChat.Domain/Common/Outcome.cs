namespace RocketLeagueQuickChat.Domain.Common;

/// <summary>
/// The result of creating or changing a domain value: either the value, or the problems that stopped it. Domain types
/// are only ever built through their checks, so a value that exists is valid.
/// </summary>
public sealed class Outcome<T>
    where T : notnull
{
    private readonly T? value;

    internal Outcome(T? value, IReadOnlyList<Problem> problems)
    {
        this.value = value;
        Problems = problems;
    }

    public IReadOnlyList<Problem> Problems { get; }

    public bool IsValid => Problems.Count == 0;

    public T Value => IsValid
        ? value!
        : throw new InvalidOperationException($"The value is invalid: {string.Join(" ", Problems.Select(p => p.Message))}");
}

public static class Outcome
{
    public static Outcome<T> Valid<T>(T value)
        where T : notnull => new(value, []);

    public static Outcome<T> Invalid<T>(IReadOnlyList<Problem> problems)
        where T : notnull
    {
        ArgumentOutOfRangeException.ThrowIfZero(problems.Count);
        return new(default, problems);
    }

    /// <summary>Valid when there are no problems; otherwise the problems.</summary>
    public static Outcome<T> From<T>(IReadOnlyList<Problem> problems, Func<T> create)
        where T : notnull => problems.Count == 0 ? Valid(create()) : Invalid<T>(problems);
}
