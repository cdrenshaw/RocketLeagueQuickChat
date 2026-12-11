namespace RocketLeagueQuickChat.Domain.Typing;

/// <summary>Each delay in typing a quick chat. <see cref="TypingProfile"/> holds a random range for every one.</summary>
public enum TimingStep
{
    /// <summary>After pressing the chat key, before the first character.</summary>
    ChatOpen,

    /// <summary>From pressing a key to releasing it.</summary>
    KeyHold,

    /// <summary>From releasing one key to pressing the next.</summary>
    BetweenKeys,

    /// <summary>Added to <see cref="BetweenKeys"/> after a space.</summary>
    AfterSpace,

    /// <summary>From pressing Shift to pressing the key it modifies.</summary>
    ShiftLead,

    /// <summary>From releasing a shifted key to releasing Shift.</summary>
    ShiftLag,

    /// <summary>After the last character, before pressing Enter.</summary>
    BeforeEnter,
}
