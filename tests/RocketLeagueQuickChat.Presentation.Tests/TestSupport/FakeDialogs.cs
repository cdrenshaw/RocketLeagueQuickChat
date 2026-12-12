using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>Answers "Save changes?" with <see cref="Answer"/>, at once or when <see cref="Gate"/> completes.</summary>
internal sealed class FakeDialogs : IDialogService
{
    public SaveChoice Answer { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public int AskedCount { get; private set; }

    public async Task<SaveChoice> AskToSaveAsync()
    {
        AskedCount++;
        if (Gate is { } gate)
        {
            await gate.Task;
        }

        return Answer;
    }
}
