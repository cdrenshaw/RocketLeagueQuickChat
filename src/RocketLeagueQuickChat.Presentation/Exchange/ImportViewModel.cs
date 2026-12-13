using CommunityToolkit.Mvvm.ComponentModel;
using RocketLeagueQuickChat.Application.Exchange;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.Presentation.Exchange;

/// <summary>What the player decides on before an import: what's in the file, and what each way of importing it would do.</summary>
public sealed partial class ImportViewModel : ObservableObject
{
    private readonly ImportPreview preview;

    public ImportViewModel(string fileName, ImportPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);

        this.preview = preview;
        var count = preview.Document.QuickChats.Count;
        FileText = $"{fileName} has {CountText.QuickChats(count)}.";
        CanImport = preview.Replace.ImportedCount > 0;
        HasChoice = CanImport && preview.Replace.ExistingCount > 0;
        AddText = $"{DescribeAdded(preview.Add)}{DescribeSkipped(preview.Add)}";
        ReplaceText = $"Deletes {CountText.YourQuickChats(preview.Replace.ExistingCount)}, then adds "
            + $"{CountText.Number(preview.Replace.ImportedCount)}.{DescribeSkipped(preview.Replace)}";
        if (!CanImport)
        {
            OnlyText = count == 1 ? "It can't be used." : "None of them can be used.";
        }
        else if (!HasChoice)
        {
            OnlyText = AddText;
        }
    }

    public string FileText { get; }

    /// <summary>At least one quick chat in the file can be used.</summary>
    public bool CanImport { get; }

    /// <summary>Without quick chats of their own the player has nothing to replace.</summary>
    public bool HasChoice { get; }

    public string AddText { get; }

    public string ReplaceText { get; }

    /// <summary>What happens when there is no choice, or null.</summary>
    public string? OnlyText { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Groups), nameof(GroupsText), nameof(HasGroups))]
    public partial ImportMode Mode { get; set; } = ImportMode.Add;

    /// <summary>What doesn't come in as it is in the file. It depends on the mode: a key that is taken now is free after a replace.</summary>
    public IReadOnlyList<ImportGroup> Groups =>
    [
        .. new[]
        {
            GroupOf(ImportItemFate.ImportedWithoutKey, "comes in without its key", "come in without their key"),
            GroupOf(ImportItemFate.Rejected, "can't come in", "can't come in"),
        }.Where(group => group.Items.Count > 0),
    ];

    public bool HasGroups => Groups.Count > 0;

    /// <summary>The headings in one, for a screen reader to read before the items.</summary>
    public string GroupsText => string.Join(", ", Groups.Select(group => group.Heading));

    internal ImportPlan Plan => Mode == ImportMode.Replace ? preview.Replace : preview.Add;

    internal ExchangeDocument Document => preview.Document;

    private static string DescribeAdded(ImportPlan plan)
    {
        if (plan.ImportedCount > 0)
        {
            return $"Adds {CountText.Number(plan.ImportedCount)}.";
        }

        // Nothing comes in, so nothing in the file can repeat what came in before it: they're all in the player's list.
        return plan.DuplicateCount == plan.Items.Count ? "Adds nothing: you have them all already." : "Adds nothing.";
    }

    /// <summary>Some are in the player's list, and some are in the file twice.</summary>
    private static string DescribeSkipped(ImportPlan plan) =>
        plan is { ImportedCount: > 0, DuplicateCount: > 0 and var count } ? $" Skips {CountText.Of(count, "duplicate")}." : "";

    private ImportGroup GroupOf(ImportItemFate fate, string one, string many)
    {
        List<ImportItemResult> items = [.. Plan.Items.Where(item => item.Fate == fate)];
        return new ImportGroup($"{CountText.Number(items.Count)} {(items.Count == 1 ? one : many)}", items);
    }
}
