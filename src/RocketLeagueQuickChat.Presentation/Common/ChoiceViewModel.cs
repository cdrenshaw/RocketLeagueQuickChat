using CommunityToolkit.Mvvm.ComponentModel;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>
/// A setting whose change has to be stored. It shows the player's choice at once, and the stored value as soon as no change is
/// under way. So a change that fails goes back by itself.
/// </summary>
public class ChoiceViewModel<T> : ObservableObject
{
    private readonly Func<T, Task> store;
    private T value;
    private T stored;
    private int underWay;

    /// <param name="initial">What to show until the stored value is known.</param>
    /// <param name="store">Stores the choice, calls <see cref="Show"/> with what is stored then, and never throws.</param>
    public ChoiceViewModel(T initial, Func<T, Task> store)
    {
        ArgumentNullException.ThrowIfNull(store);
        this.store = store;
        value = initial;
        stored = initial;
    }

    /// <summary>What the player sees. Setting it is their choice.</summary>
    public T Value
    {
        get => value;
        set
        {
            if (SetProperty(ref this.value, value))
            {
                LastChange = ChangeAsync(LastChange, value);
            }
        }
    }

    /// <summary>Done once every choice so far has been stored or has failed.</summary>
    internal Task LastChange { get; private set; } = Task.CompletedTask;

    /// <summary>The stored value.</summary>
    internal void Show(T current)
    {
        stored = current;
        if (underWay == 0)
        {
            _ = SetProperty(ref value, current, nameof(Value));
        }
    }

    /// <summary>One after the other, so the player's last choice is the one that stays.</summary>
    private async Task ChangeAsync(Task previous, T choice)
    {
        underWay++;
        await previous;
        await store(choice);
        underWay--;
        Show(stored);
    }
}
