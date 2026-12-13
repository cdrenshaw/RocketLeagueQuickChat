using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Exchange;

/// <summary>Import and export, from the first question to what came of it. One at a time.</summary>
public sealed partial class ExchangeViewModel(
    ExchangeService exchange,
    QuickChatOverview overview,
    QuickChatListViewModel quickChats,
    NoticeViewModel notice,
    IDialogService dialogs,
    ServiceCalls calls)
{
    private Task writing = Task.CompletedTask;

    /// <summary>Quick chats came in. The first of them.</summary>
    public event EventHandler<Guid>? Imported;

    /// <summary>The player is in the middle of an import or export.</summary>
    internal bool IsBusy { get; private set; }

    /// <summary>Windows' own dialog is on screen, or about to be. Nothing in the window can be used until it's gone.</summary>
    internal bool IsChoosingFile { get; private set; }

    /// <summary>Waits for a file or quick chats that are being written. Whoever started it tells the player how it went.</summary>
    internal async Task FinishWritingAsync() =>
        await writing.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

    /// <summary>It can always be used, because a button that goes gray loses the keyboard focus.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ExportAsync() => OneAtATimeAsync(async () =>
    {
        if (overview.Snapshot.Chats.Chats.Count == 0)
        {
            notice.ShowInfo("There are no quick chats to export yet.");
            return;
        }

        var (isDone, text) = await ExportToChosenFileAsync();
        if (isDone)
        {
            notice.ShowInfo(text + (quickChats.Editor is { IsDirty: true } ? " The changes you haven't saved aren't in it." : ""));
        }
        else if (text.Length > 0)
        {
            notice.ShowProblem(text);
        }
    });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ImportAsync() => OneAtATimeAsync(async () =>
    {
        quickChats.IsHeld = true;
        try
        {
            if (await quickChats.TryCloseEditorAsync() && await ChooseFileAsync(dialogs.AskForImportFileAsync) is { } path)
            {
                await ImportAsync(path);
            }
        }
        finally
        {
            quickChats.IsHeld = false;
        }
    });

    private async Task OneAtATimeAsync(Func<Task> work)
    {
        if (IsBusy)
        {
            // Behind Windows' own dialog it would only be the second half of a double-click.
            if (!IsChoosingFile)
            {
                notice.ShowInfo("An import or export is under way.");
            }

            return;
        }

        IsBusy = true;
        _ = await calls.TryAsync(work);
        IsBusy = false;
    }

    private async Task<string?> ChooseFileAsync(Func<Task<string?>> ask)
    {
        IsChoosingFile = true;
        try
        {
            return await ask();
        }
        finally
        {
            IsChoosingFile = false;
        }
    }

    private async Task ImportAsync(string path)
    {
        var preview = await exchange.PreviewImportAsync(path, CancellationToken.None);
        if (preview.Document.QuickChats.Count == 0)
        {
            notice.ShowInfo("There are no quick chats in this file.");
            return;
        }

        var import = new ImportViewModel(Path.GetFileName(path), preview);
        if (!await dialogs.AskToImportAsync(import)
            || !import.CanImport
            || (import.Mode == ImportMode.Replace && !await MayReplaceAsync(import.Plan)))
        {
            return;
        }

        var storing = exchange.ImportAsync(import.Document, import.Mode, CancellationToken.None);
        writing = storing;
        var done = await storing;
        overview.Refresh();
        Report(done);
        if (done.NewChats is [var first, ..])
        {
            Imported?.Invoke(this, first.Id);
        }
    }

    /// <summary>Asks until the player decides. Saving their own first brings the question back, with what came of it.</summary>
    private async Task<bool> MayReplaceAsync(ImportPlan plan)
    {
        var notLoaded = overview.Snapshot.NotLoadedCount;
        var question = $"Replace {CountText.YourQuickChats(plan.ExistingCount)} with {CountText.Number(plan.ImportedCount)} from this file? "
            + (notLoaded > 0 ? $"That also deletes {CountText.Number(notLoaded)} that couldn't be loaded. " : "")
            + "This can't be undone.";
        var news = "";
        while (true)
        {
            switch (await dialogs.AskToReplaceAsync($"{news}{question}"))
            {
                case ReplaceChoice.Replace:
                    return true;
                case ReplaceChoice.ExportFirst:
                    (_, var text) = await ExportToChosenFileAsync();
                    news = text.Length > 0 ? $"{text}\n\n" : "";
                    break;
                default:
                    return false;
            }
        }
    }

    /// <summary>Whether a file was written, and what to say about it. Nothing to say when the player chose no file.</summary>
    private async Task<(bool IsDone, string Text)> ExportToChosenFileAsync()
    {
        if (await ChooseFileAsync(() => dialogs.AskForExportFileAsync(exchange.SuggestedFileName())) is not { } path)
        {
            return (false, "");
        }

        try
        {
            var storing = exchange.ExportAsync(path, CancellationToken.None);
            writing = storing;
            return (true, $"Exported {CountText.QuickChats(await storing)} to {Path.GetFileName(path)}.");
        }
        catch (Exception exception)
        {
            return (false, calls.Describe(exception));
        }
    }

    /// <summary>It stays on screen when the player has something left to do, or something to find out about.</summary>
    private void Report(ImportPlan done)
    {
        if (done.ImportedCount == 0)
        {
            notice.ShowInfo("Nothing was added.");
            return;
        }

        var text = done.Mode == ImportMode.Replace
            ? $"Replaced your quick chats with {CountText.Number(done.ImportedCount)} from the file."
            : $"Added {CountText.QuickChats(done.ImportedCount)}.";
        var withoutKey = done.NewChats.Count(chat => chat.Trigger is null);
        if (withoutKey == 0 && done.RejectedCount == 0)
        {
            notice.ShowInfo(text);
            return;
        }

        if (withoutKey > 0)
        {
            text += $" {CountText.Number(withoutKey)} {(withoutKey == 1 ? "needs" : "need")} a key.";
        }

        if (done.RejectedCount > 0)
        {
            text += $" {CountText.Number(done.RejectedCount)} couldn't come in.";
        }

        notice.ShowLastingInfo(text);
    }
}
