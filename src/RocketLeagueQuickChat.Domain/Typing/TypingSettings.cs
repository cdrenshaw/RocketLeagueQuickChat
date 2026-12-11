using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Domain.Typing;

/// <summary>
/// How quick chats are typed. Typing is instant: the chat key on its own, a wait for chat to open, then the text and
/// Enter in batches the game can take, with a pause between batches. The two waits are plain numbers the player can
/// raise or lower at their own risk; nothing is worked out from the frame rate. ADR 0005 has the evidence behind the
/// defaults.
/// </summary>
public sealed record TypingSettings
{
    /// <summary>The shortest wait either setting allows.</summary>
    public const int LowestMs = 0;

    /// <summary>The longest wait either setting allows: far slower than any frame rate needs.</summary>
    public const int HighestMs = 1000;

    public const string ChatOpenWaitField = "Typing.ChatOpenWait";
    public const string BatchPauseField = "Typing.BatchPause";

    public const string ChatOpenWaitLabel = "Wait for chat to open";
    public const string BatchPauseLabel = "Pause in long messages";

    private TypingSettings(int chatOpenWaitMs, int batchPauseMs, bool pressesOnly)
    {
        ChatOpenWaitMs = chatOpenWaitMs;
        BatchPauseMs = batchPauseMs;
        PressesOnly = pressesOnly;
    }

    public static TypingSettings Default { get; } = new(chatOpenWaitMs: 25, batchPauseMs: 10, pressesOnly: true);

    /// <summary>
    /// After the chat key, before the text. The game opens chat at the end of the frame that read the key, and text
    /// that arrives sooner reaches the car instead. 25 ms is about one and a half frames at 60 fps.
    /// </summary>
    public int ChatOpenWaitMs { get; }

    /// <summary>
    /// Between the batches of a long message. The game keeps only the last ~64 key events of one batch, so long text
    /// goes in several; with no pause between them, two batches merge and the start of the second is lost.
    /// </summary>
    public int BatchPauseMs { get; }

    /// <summary>
    /// "Fast typing": within a batch, each key stays down until the batch ends, so a key pressed again after other keys
    /// costs one event, not two. On by default. Turning it off sends a press and a release for every character, for a
    /// player whose messages come out wrong or who runs a low frame rate.
    /// </summary>
    public bool PressesOnly { get; }

    public static Outcome<TypingSettings> Create(int chatOpenWaitMs, int batchPauseMs, bool pressesOnly)
    {
        List<Problem> problems = [];
        AddProblem(problems, chatOpenWaitMs, ChatOpenWaitField, ChatOpenWaitLabel);
        AddProblem(problems, batchPauseMs, BatchPauseField, BatchPauseLabel);
        return Outcome.From(problems, () => new TypingSettings(chatOpenWaitMs, batchPauseMs, pressesOnly));
    }

    public Outcome<TypingSettings> WithChatOpenWait(int ms) => Create(ms, BatchPauseMs, PressesOnly);

    public Outcome<TypingSettings> WithBatchPause(int ms) => Create(ChatOpenWaitMs, ms, PressesOnly);

    public TypingSettings WithPressesOnly(bool pressesOnly) => new(ChatOpenWaitMs, BatchPauseMs, pressesOnly);

    private static void AddProblem(List<Problem> problems, int ms, string field, string label)
    {
        if (ms is < LowestMs or > HighestMs)
        {
            problems.Add(new Problem(field, $"{label}: use {LowestMs} to {HighestMs} ms."));
        }
    }
}
