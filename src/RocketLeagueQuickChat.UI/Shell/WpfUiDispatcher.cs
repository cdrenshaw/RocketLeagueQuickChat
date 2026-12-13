using System.Windows.Threading;
using RocketLeagueQuickChat.Presentation.Common;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Posts to the UI thread. Never waits for it, which could block the input or typing thread for good.</summary>
internal sealed class WpfUiDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public void Post(Action action) => _ = dispatcher.BeginInvoke(action);
}
