using System.Diagnostics;

namespace RocketLeagueQuickChat.UI.Tests.Support;

/// <summary>
/// What WPF only writes to its trace: a binding that finds nothing, and a resource that isn't there. Either leaves an empty
/// place in the window and nothing else. Use it on the UI thread.
/// </summary>
internal sealed class WpfProblems : TraceListener
{
    private static readonly TraceSource[] Sources =
    [
        PresentationTraceSources.DataBindingSource,
        PresentationTraceSources.ResourceDictionarySource,
        PresentationTraceSources.MarkupSource,
    ];

    private readonly List<string> found = [];

    public WpfProblems()
    {
        // Without a debugger WPF traces nothing until it's told to look again.
        PresentationTraceSources.Refresh();
        foreach (var source in Sources)
        {
            source.Switch.Level = SourceLevels.Warning;
            _ = source.Listeners.Add(this);
        }
    }

    public IReadOnlyList<string> Found => found;

    public override void Write(string? message)
    {
    }

    public override void WriteLine(string? message)
    {
        if (message is not null)
        {
            found.Add(message);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var source in Sources)
            {
                source.Listeners.Remove(this);
            }
        }

        base.Dispose(disposing);
    }
}
