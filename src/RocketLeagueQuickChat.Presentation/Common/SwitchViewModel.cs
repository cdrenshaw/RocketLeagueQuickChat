using System.ComponentModel;

namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>An on/off switch whose change has to be stored.</summary>
public sealed class SwitchViewModel(Func<bool, Task> store) : ChoiceViewModel<bool>(false, store)
{
    /// <summary>What the switch shows. Setting it is the player's choice.</summary>
    public bool IsOn
    {
        get => Value;
        set => Value = value;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(IsOn)));
    }
}
