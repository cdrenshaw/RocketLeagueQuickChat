using System.Runtime.InteropServices;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Windows.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Input;

public sealed class Win32WindowReaderTests
{
    private const nint NoSuchWindow = 1;
    private const int InvalidWindowHandle = 1400;

    private readonly Win32WindowReader reader = new();

    [Fact]
    public void A_window_that_is_gone_reads_as_nothing()
    {
        Assert.Equal((0u, 0u), reader.OwnerOf(NoSuchWindow));
        Assert.False(reader.IsMinimized(NoSuchWindow));
        Assert.Equal("", reader.TitleOf(NoSuchWindow));
        Assert.Equal("", reader.ClassNameOf(NoSuchWindow));
    }

    // A message-only window of this thread's own: nothing is shown, and reading its title waits for nobody else.
    [Fact]
    public unsafe void A_window_is_read_as_Windows_has_it()
    {
        var title = new string('t', 300);
        var window = PInvoke.CreateWindowEx(0, "STATIC", title, WINDOW_STYLE.WS_MINIMIZE, 0, 0, 0, 0, HWND.HWND_MESSAGE, default, default, null);
        Assert.False(window.IsNull);
        try
        {
            var (threadId, processId) = reader.OwnerOf(window);
            Assert.NotEqual(0u, threadId);
            Assert.Equal((uint)Environment.ProcessId, processId);
            Assert.Equal(processId, reader.OwnProcessId);
            Assert.Equal(title[..GameDetection.MaxTitlePrefixLength], reader.TitleOf(window));
            Assert.Equal("Static", reader.ClassNameOf(window));
            Assert.True(reader.IsMinimized(window));
        }
        finally
        {
            _ = PInvoke.DestroyWindow(window);
        }
    }

    // Proves the generated imports keep the Win32 error, which every error code in the log depends on.
    [Fact]
    public void The_imports_keep_the_Win32_error()
    {
        Marshal.SetLastPInvokeError(0);

        _ = reader.TitleOf(NoSuchWindow);

        Assert.Equal(InvalidWindowHandle, Marshal.GetLastPInvokeError());
    }
}
