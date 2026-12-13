using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>
/// A setting the player types. It's stored when they're done with it, not with every letter, and what can't be stored stays in
/// the box with the reason beside it.
/// </summary>
public sealed partial class TextSettingViewModel : ObservableObject
{
    private readonly Func<string, Task> store;
    private readonly ServiceCalls calls;
    private string stored = "";
    private int underWay;
    private bool isReverted;

    /// <param name="store">Stores the text and calls <see cref="Show"/> with what is stored then, or throws.</param>
    /// <param name="calls">Says why it couldn't be stored.</param>
    internal TextSettingViewModel(Func<string, Task> store, ServiceCalls calls)
    {
        this.store = store;
        this.calls = calls;
    }

    /// <summary>What's in the box.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>Why the text couldn't be stored. Gone as soon as it changes.</summary>
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    /// <summary>The box holds something that isn't stored.</summary>
    public bool IsChanged => Text != stored;

    /// <summary>Done once every commit so far has been stored or has failed.</summary>
    internal Task LastChange { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// The stored value. The box takes it over, unless the player is in the middle of changing it: a refresh may come at any
    /// time.
    /// </summary>
    internal void Show(string value)
    {
        var isUntouched = underWay == 0 && !IsChanged;
        stored = value;
        if (isUntouched)
        {
            Text = value;
        }
    }

    partial void OnTextChanged(string value)
    {
        Problem = null;
        isReverted = false;
    }

    /// <summary>The player is done with the box.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CommitAsync() => LastChange = StoreAsync(LastChange, Text);

    /// <summary>
    /// Puts back what is stored, whatever was typed. A commit that is still under way changes that, so the box then takes over
    /// what it stored.
    /// </summary>
    [RelayCommand]
    private void Revert()
    {
        Text = stored;
        Problem = null;
        isReverted = underWay > 0;
    }

    /// <summary>
    /// One after the other, so the last commit is the one that stays. What comes of it only counts for the text it was about:
    /// the player may have typed on meanwhile.
    /// </summary>
    private async Task StoreAsync(Task previous, string text)
    {
        underWay++;
        await previous;
        string? problem = null;
        if (text != stored)
        {
            try
            {
                await store(text);
            }
            catch (Exception exception)
            {
                problem = calls.Describe(exception);
            }
        }

        underWay--;
        if (isReverted)
        {
            Revert();
            return;
        }

        if (Text != text)
        {
            return;
        }

        if (problem is null)
        {
            Text = stored;
        }

        Problem = problem;
    }
}
