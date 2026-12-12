using RocketLeagueQuickChat.Domain.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

internal sealed class Win32WindowReader : IWindowReader
{
    /// <summary>
    /// Room for the longest title start the settings allow, and the terminator. A longer title is cut, since only its start
    /// matters. A class name is at most 256 characters.
    /// </summary>
    private const int TextLength = GameDetection.MaxTitlePrefixLength + 1;

    public nint Foreground => PInvoke.GetForegroundWindow();

    public uint OwnProcessId { get; } = (uint)Environment.ProcessId;

    public (uint ThreadId, uint ProcessId) OwnerOf(nint window)
    {
        var threadId = PInvoke.GetWindowThreadProcessId(new HWND(window), out var processId);
        return threadId == 0 ? (0, 0) : (threadId, processId);
    }

    public bool IsMinimized(nint window) => PInvoke.IsIconic(new HWND(window));

    public string TitleOf(nint window)
    {
        Span<char> text = stackalloc char[TextLength];
        return text[..PInvoke.GetWindowText(new HWND(window), text)].ToString();
    }

    public string ClassNameOf(nint window)
    {
        Span<char> text = stackalloc char[TextLength];
        return text[..PInvoke.GetClassName(new HWND(window), text)].ToString();
    }
}
