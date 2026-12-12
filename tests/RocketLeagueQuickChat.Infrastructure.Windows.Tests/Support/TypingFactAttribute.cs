using System.Runtime.CompilerServices;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// A test that injects real key presses into a window of its own. It runs only when RLQC_DESKTOP_TESTS is "type", so nobody
/// starts one by accident while using the PC.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TypingFactAttribute : FactAttribute
{
    public TypingFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (DesktopTests.Mode != DesktopTests.TypingMode)
        {
            Skip = "Presses real keys, so only the person at the PC starts it, on purpose: see CLAUDE.md.";
        }
    }
}
