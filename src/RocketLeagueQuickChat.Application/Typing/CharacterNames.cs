using System.Globalization;

namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>Names characters for the player, so that one they can't see in the message can still be found.</summary>
public static class CharacterNames
{
    private const int MostNamed = 3;

    /// <summary>
    /// 'é' for a visible character. "U+00A0" (four uppercase hex digits) for whitespace, control, format, line and
    /// paragraph separator characters, combining marks and surrogates.
    /// </summary>
    public static string Describe(char character) => IsShownByCode(character)
        ? string.Create(CultureInfo.InvariantCulture, $"U+{(int)character:X4}")
        : $"'{character}'";

    /// <summary>"'é'", "'é' or 'ñ'", "'é', 'ñ' or 'ß'", "'é', 'ñ', 'ß' and 2 more". There must be at least one character.</summary>
    public static string DescribeAll(IReadOnlyList<char> characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentOutOfRangeException.ThrowIfZero(characters.Count, nameof(characters));

        return characters.Count switch
        {
            1 => Describe(characters[0]),
            2 => $"{Describe(characters[0])} or {Describe(characters[1])}",
            MostNamed => $"{Describe(characters[0])}, {Describe(characters[1])} or {Describe(characters[2])}",
            _ => string.Create(
                CultureInfo.InvariantCulture,
                $"{Describe(characters[0])}, {Describe(characters[1])}, {Describe(characters[2])} and {characters.Count - MostNamed} more"),
        };
    }

    private static bool IsShownByCode(char character) => char.IsWhiteSpace(character)
        || char.IsSurrogate(character)
        || CharUnicodeInfo.GetUnicodeCategory(character)
            is UnicodeCategory.Control
            or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator
            or UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;
}
