using System.Diagnostics.CodeAnalysis;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>A script for a message, or the characters that stop the message from being typed on its layout.</summary>
public sealed class TypingScriptResult
{
    private TypingScriptResult(TypingScript? script, IReadOnlyList<char> untypeableCharacters)
    {
        Script = script;
        UntypeableCharacters = untypeableCharacters;
    }

    public TypingScript? Script { get; }

    /// <summary>Each character that can't be typed, once, in order of first appearance; empty when the message can be typed.</summary>
    public IReadOnlyList<char> UntypeableCharacters { get; }

    [MemberNotNullWhen(true, nameof(Script))]
    public bool CanType => Script is not null;

    internal static TypingScriptResult Typeable(TypingScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return new(script, []);
    }

    internal static TypingScriptResult Untypeable(IReadOnlyList<char> characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentOutOfRangeException.ThrowIfZero(characters.Count, nameof(characters));
        return new(null, [.. characters]);
    }
}
