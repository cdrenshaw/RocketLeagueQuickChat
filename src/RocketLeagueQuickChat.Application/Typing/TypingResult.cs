namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// How one run of <see cref="TypingScriptExecutor"/> went. <see cref="MayHaveSentKeys"/>: any event went in, or an
/// injector call threw (an unknown prefix may have gone in). <see cref="CompletedTimestamp"/>: the
/// <see cref="TimeProvider"/> timestamp when Enter's key-down went in; 0 unless <see cref="Stop"/> is
/// <see cref="TypingStop.Completed"/>.
/// </summary>
public sealed record TypingResult(TypingStop Stop, int EventsSent, bool MayHaveSentKeys, EscapeOutcome Escape, long CompletedTimestamp);
