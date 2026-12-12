namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// One keyboard layout: which key and Shift state type each character, and the scan code of a virtual key. Instances
/// are immutable and thread-safe; the typing thread and the UI thread both use them. No member ever throws.
/// </summary>
public interface IKeyLayout
{
    /// <summary>A short human name for the layout, such as "US".</summary>
    string DisplayName { get; }

    /// <summary>
    /// How to type <paramref name="character"/> with Caps Lock off, or null when this layout can't type it without Ctrl,
    /// Alt, AltGr or a dead key. Control characters may be mapped (carriage return to Enter, for example); the builder
    /// never relies on them being refused.
    /// </summary>
    CharacterMapping? MapCharacter(char character);

    /// <summary>
    /// The scan code and extended flag of <paramref name="virtualKey"/>, as Windows maps it; ScanCode 0 when the layout has
    /// none. Windows gives End, Home, Insert, Delete, Page Up, Page Down and the arrow keys the number pad's scan codes, not
    /// extended.
    /// </summary>
    PhysicalKey MapVirtualKey(ushort virtualKey);
}
