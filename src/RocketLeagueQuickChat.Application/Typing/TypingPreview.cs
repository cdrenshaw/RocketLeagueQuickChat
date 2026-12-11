namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// What the editor shows under a message: the characters the layout can't type, or the estimated typing time.
/// <see cref="Estimate"/> is null when the message can't be typed, and for <see cref="None"/>.
/// </summary>
public sealed record TypingPreview(IReadOnlyList<char> UntypeableCharacters, string LayoutName, TimeSpan? Estimate)
{
    /// <summary>No text to preview.</summary>
    public static TypingPreview None { get; } = new([], "", null);

    public bool CanType => UntypeableCharacters.Count == 0;

    /// <summary>"Takes about 0.1 s", or null without an estimate.</summary>
    public string? EstimateText => Estimate is { } estimate ? TypingEstimate.Describe(estimate) : null;

    /// <summary>"Can't type 'é' or 'ñ' with US.", or null when every character can be typed.</summary>
    public string? ProblemText => CanType ? null : $"Can't type {CharacterNames.DescribeAll(UntypeableCharacters)} with {LayoutName}.";
}
