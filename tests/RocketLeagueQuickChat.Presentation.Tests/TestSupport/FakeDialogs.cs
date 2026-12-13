using RocketLeagueQuickChat.Presentation.Exchange;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

/// <summary>
/// Answers every question at once, with what the test says the player does. Unless it says otherwise the player backs out.
/// "Save changes?" gets <see cref="Answer"/>, at once or when <see cref="Gate"/> completes. <see cref="Asked"/> has every
/// question, in order.
/// </summary>
internal sealed class FakeDialogs : IDialogService
{
    public SaveChoice Answer { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public List<string> Asked { get; } = [];

    public int AskedCount => Asked.Count(question => question == "save");

    public Func<FirstRunNoticeViewModel, Task<bool>> FirstRun { get; set; } = _ => Task.FromResult(false);

    public Func<Task<bool>> CloseNotice { get; set; } = () => Task.FromResult(false);

    public Func<Task<string?>> ImportFile { get; set; } = () => Task.FromResult<string?>(null);

    public Func<Task<string?>> ExportFile { get; set; } = () => Task.FromResult<string?>(null);

    public Func<ImportViewModel, Task<bool>> Import { get; set; } = _ => Task.FromResult(false);

    public Func<Task<ReplaceChoice>> Replace { get; set; } = () => Task.FromResult(ReplaceChoice.Cancel);

    public async Task<SaveChoice> AskToSaveAsync()
    {
        Asked.Add("save");
        if (Gate is { } gate)
        {
            await gate.Task;
        }

        return Answer;
    }

    public Task<bool> ShowFirstRunAsync(FirstRunNoticeViewModel notice)
    {
        Asked.Add("first run");
        return FirstRun(notice);
    }

    public Task<bool> ShowCloseNoticeAsync()
    {
        Asked.Add("close notice");
        return CloseNotice();
    }

    public Task<string?> AskForImportFileAsync()
    {
        Asked.Add("import file");
        return ImportFile();
    }

    public Task<string?> AskForExportFileAsync(string suggestedName)
    {
        Asked.Add($"export file: {suggestedName}");
        return ExportFile();
    }

    public Task<bool> AskToImportAsync(ImportViewModel import)
    {
        Asked.Add($"import: {import.FileText}");
        return Import(import);
    }

    public Task<ReplaceChoice> AskToReplaceAsync(string question)
    {
        Asked.Add($"replace: {question}");
        return Replace();
    }
}
