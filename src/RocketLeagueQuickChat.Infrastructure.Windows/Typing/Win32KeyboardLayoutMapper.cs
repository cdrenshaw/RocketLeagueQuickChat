using System.Collections.Concurrent;
using RocketLeagueQuickChat.Application.Typing;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Typing;

/// <summary>Asks Windows which layout a thread uses each time, because the player can switch; the layouts are kept.</summary>
public sealed class Win32KeyboardLayoutMapper : IKeyboardLayoutMapper
{
    private readonly ConcurrentDictionary<nint, Win32KeyLayout> layouts = new();
    private readonly Func<uint, nint> layoutOfThread;

    public Win32KeyboardLayoutMapper()
        : this(static threadId => PInvoke.GetKeyboardLayout(threadId))
    {
    }

    /// <summary>GetKeyboardLayout, behind a seam: a test can't give a thread another layout without loading one.</summary>
    internal Win32KeyboardLayoutMapper(Func<uint, nint> layoutOfThread) => this.layoutOfThread = layoutOfThread;

    public IKeyLayout LayoutFor(uint threadId)
    {
        var layout = layoutOfThread(threadId);
        if (layout == 0)
        {
            layout = layoutOfThread(0);
        }

        return layouts.GetOrAdd(layout, static handle => new Win32KeyLayout(
            new Win32LayoutTranslator(new HKL(handle)),
            () => KeyboardLayoutNames.NameOf(handle)));
    }
}
