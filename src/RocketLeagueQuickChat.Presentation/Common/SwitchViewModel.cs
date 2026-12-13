using CommunityToolkit.Mvvm.ComponentModel;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>
/// An on/off switch whose change has to be stored. It shows the player's choice at once, and the stored value as soon as no
/// change is under way. So a change that fails puts the switch back.
/// </summary>
public sealed class SwitchViewModel : ObservableObject
{
    private readonly Func<bool, Task> store;
    private bool isOn;
    private bool stored;
    private int underWay;

    /// <param name="store">Stores the choice, calls <see cref="Show"/> with what is stored then, and never throws.</param>
    public SwitchViewModel(Func<bool, Task> store)
    {
        ArgumentNullException.ThrowIfNull(store);
        this.store = store;
    }

    /// <summary>What the switch shows. Setting it is the player's choice.</summary>
    public bool IsOn
    {
        get => isOn;
        set
        {
            if (SetProperty(ref isOn, value))
            {
                LastChange = ChangeAsync(LastChange, value);
            }
        }
    }

    /// <summary>Done once every choice so far has been stored or has failed.</summary>
    internal Task LastChange { get; private set; } = Task.CompletedTask;

    /// <summary>The stored value.</summary>
    internal void Show(bool value)
    {
        stored = value;
        if (underWay == 0)
        {
            _ = SetProperty(ref isOn, value, nameof(IsOn));
        }
    }

    /// <summary>One after the other, so the player's last choice is the one that stays.</summary>
    private async Task ChangeAsync(Task previous, bool value)
    {
        underWay++;
        await previous;
        await store(value);
        underWay--;
        Show(stored);
    }
}
