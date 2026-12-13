using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Tests.TestSupport;

internal sealed class FakeThemeSwitcher : IThemeSwitcher
{
    public List<Theme> Used { get; } = [];

    public void Use(Theme choice) => Used.Add(choice);
}
