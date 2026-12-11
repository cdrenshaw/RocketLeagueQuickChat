using System.Collections.Frozen;
using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Domain.Typing;

/// <summary>
/// How fast and how unevenly quick chats are typed: a Min–Max range for every <see cref="TimingStep"/>. Each step has
/// limits of its own, so a setting can't make typing inhumanly fast or uselessly slow.
/// </summary>
/// <remarks>
/// The defaults follow measured typing. People hold a key about 116 ms on average, so 70–130 ms brackets that. With
/// 40–80 ms between presses, a press follows the last one by about 150 ms at the median: roughly 80 words a minute,
/// quick but believable.
/// </remarks>
public sealed class TypingProfile : IEquatable<TypingProfile>
{
    private static readonly FrozenDictionary<TimingStep, Rule> Rules = new Dictionary<TimingStep, Rule>
    {
        [TimingStep.ChatOpen] = new("Wait for chat to open", 50, 1500, 220, 320),
        [TimingStep.KeyHold] = new("Key hold time", 20, 300, 70, 130),
        [TimingStep.BetweenKeys] = new("Time between presses", 0, 1000, 40, 80),
        [TimingStep.AfterSpace] = new("Extra pause after a space", 0, 1000, 40, 120),
        [TimingStep.ShiftLead] = new("Shift lead", 0, 300, 15, 40),
        [TimingStep.ShiftLag] = new("Shift lag", 0, 300, 10, 30),
        [TimingStep.BeforeEnter] = new("Before pressing Enter", 0, 2000, 80, 200),
    }.ToFrozenDictionary();

    private readonly FrozenDictionary<TimingStep, DelayRange> ranges;

    private TypingProfile(FrozenDictionary<TimingStep, DelayRange> ranges) => this.ranges = ranges;

    public static TypingProfile Default { get; } =
        new(Rules.ToFrozenDictionary(r => r.Key, r => DelayRange.Create(r.Value.DefaultMin, r.Value.DefaultMax).Value));

    public static IReadOnlyList<TimingStep> Steps { get; } = Enum.GetValues<TimingStep>();

    public DelayRange this[TimingStep step] => ranges[step];

    public DelayRange ChatOpen => ranges[TimingStep.ChatOpen];

    public DelayRange KeyHold => ranges[TimingStep.KeyHold];

    public DelayRange BetweenKeys => ranges[TimingStep.BetweenKeys];

    public DelayRange AfterSpace => ranges[TimingStep.AfterSpace];

    public DelayRange ShiftLead => ranges[TimingStep.ShiftLead];

    public DelayRange ShiftLag => ranges[TimingStep.ShiftLag];

    public DelayRange BeforeEnter => ranges[TimingStep.BeforeEnter];

    /// <summary>The name the settings show for <paramref name="step"/>, which problems also use.</summary>
    public static string Label(TimingStep step) => Rules[step].Label;

    /// <summary>The lowest Min and highest Max <paramref name="step"/> allows.</summary>
    public static (int LowestMs, int HighestMs) Limits(TimingStep step) => (Rules[step].LowestMs, Rules[step].HighestMs);

    /// <summary>Problems are on the field "Typing.&lt;step&gt;".</summary>
    public static string FieldFor(TimingStep step) => $"Typing.{step}";

    /// <summary>A profile from a range for every step.</summary>
    public static Outcome<TypingProfile> Create(IReadOnlyDictionary<TimingStep, (int MinMs, int MaxMs)> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);

        List<Problem> problems = [];
        var checkedRanges = new Dictionary<TimingStep, DelayRange>();
        foreach (var step in Steps)
        {
            if (!ranges.TryGetValue(step, out var range))
            {
                throw new ArgumentException($"No range for {step}.", nameof(ranges));
            }

            var rule = Rules[step];
            var field = FieldFor(step);
            string? message =
                range.MinMs < rule.LowestMs || range.MaxMs > rule.HighestMs ? $"{rule.Label}: use {rule.LowestMs} to {rule.HighestMs} ms."
                : range.MinMs > range.MaxMs ? $"{rule.Label}: the minimum can't be more than the maximum."
                : null;

            if (message is null)
            {
                checkedRanges.Add(step, DelayRange.Create(range.MinMs, range.MaxMs, field).Value);
            }
            else
            {
                problems.Add(new Problem(field, message));
            }
        }

        return Outcome.From<TypingProfile>(problems, () => new(checkedRanges.ToFrozenDictionary()));
    }

    /// <summary>This profile with <paramref name="step"/> changed.</summary>
    public Outcome<TypingProfile> With(TimingStep step, int minMs, int maxMs) =>
        Create(Steps.ToDictionary(s => s, s => s == step ? (minMs, maxMs) : (ranges[s].MinMs, ranges[s].MaxMs)));

    public bool Equals(TypingProfile? other) =>
        other is not null && Steps.All(s => ranges[s] == other.ranges[s]);

    public override bool Equals(object? obj) => Equals(obj as TypingProfile);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var step in Steps)
        {
            hash.Add(ranges[step]);
        }

        return hash.ToHashCode();
    }

    private sealed record Rule(string Label, int LowestMs, int HighestMs, int DefaultMin, int DefaultMax);
}
