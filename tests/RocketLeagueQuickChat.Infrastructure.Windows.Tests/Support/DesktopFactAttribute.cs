using System.Runtime.CompilerServices;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// A test that needs a desktop session or a steady clock. It runs only when RLQC_DESKTOP_TESTS is "1" or "type"; CI sets
/// neither. It never injects input: see <see cref="TypingFactAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DesktopFactAttribute : FactAttribute
{
    public DesktopFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (DesktopTests.Mode is not ("1" or DesktopTests.TypingMode))
        {
            Skip = "Set RLQC_DESKTOP_TESTS to 1 to run the tests that need a desktop session.";
        }
    }
}
