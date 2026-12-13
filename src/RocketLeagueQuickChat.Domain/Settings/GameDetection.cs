using System.Buffers;
using RocketLeagueQuickChat.Domain.Common;

namespace RocketLeagueQuickChat.Domain.Settings;

/// <summary>
/// How the app recognizes the game's window: the program's file name and, optionally, how its window title starts. The
/// app only compares names. It never opens the game's process.
/// </summary>
public sealed record GameDetection
{
    public const string ProcessNameField = "GameDetection.ProcessName";
    public const string TitlePrefixField = "GameDetection.TitlePrefix";

    /// <summary>Windows file names are at most 260 characters with their path, so a longer name can't match.</summary>
    public const int MaxProcessNameLength = 260;

    public const int MaxTitlePrefixLength = 256;

    private static readonly SearchValues<char> InvalidFileNameChars = SearchValues.Create("\\/:*?\"<>|");

    private GameDetection(string processName, string titlePrefix)
    {
        ProcessName = processName;
        TitlePrefix = titlePrefix;
    }

    /// <summary>RocketLeague.exe, with a window title starting "Rocket League".</summary>
    public static GameDetection Default { get; } = new("RocketLeague.exe", "Rocket League");

    /// <summary>The program's file name, such as RocketLeague.exe, matched ignoring letter case.</summary>
    public string ProcessName { get; }

    /// <summary>How the window title starts, matched ignoring letter case. Empty matches any title.</summary>
    public string TitlePrefix { get; }

    public static Outcome<GameDetection> Create(string processName, string titlePrefix)
    {
        ArgumentNullException.ThrowIfNull(processName);
        ArgumentNullException.ThrowIfNull(titlePrefix);

        var name = processName.Trim();
        var prefix = titlePrefix.Trim();
        List<Problem> problems = [];
        if (name.Length == 0)
        {
            problems.Add(new Problem(ProcessNameField, "Type the game's program name, such as RocketLeague.exe."));
        }
        else if (name.AsSpan().ContainsAny(InvalidFileNameChars) || name.Any(char.IsControl))
        {
            problems.Add(new Problem(ProcessNameField, "Type only the program's file name, without a folder."));
        }
        else if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new Problem(ProcessNameField, "A program name ends in .exe, such as RocketLeague.exe."));
        }
        else if (name.Length > MaxProcessNameLength)
        {
            problems.Add(new Problem(ProcessNameField, $"A program name can be up to {MaxProcessNameLength} characters."));
        }

        if (prefix.Any(char.IsControl))
        {
            problems.Add(new Problem(TitlePrefixField, "A window title can't contain line breaks, tabs or other control characters."));
        }
        else if (prefix.Length > MaxTitlePrefixLength)
        {
            problems.Add(new Problem(TitlePrefixField, $"Use up to {MaxTitlePrefixLength} characters of the window's title."));
        }

        return Outcome.From<GameDetection>(problems, () => new(name, prefix));
    }

    public Outcome<GameDetection> WithProcessName(string processName) => Create(processName, TitlePrefix);

    public Outcome<GameDetection> WithTitlePrefix(string titlePrefix) => Create(ProcessName, titlePrefix);

    /// <summary>
    /// Recognizes this window from now on. The title prefix stays only if the window's title starts with it; otherwise any title
    /// will do, because a whole title often holds the name of something that is open just then.
    /// </summary>
    public Outcome<GameDetection> FittedTo(string processName, string windowTitle)
    {
        ArgumentNullException.ThrowIfNull(windowTitle);
        return Create(processName, HasTitle(windowTitle) ? TitlePrefix : "");
    }

    /// <summary>Whether a window belongs to the game, from its program's file name and its title.</summary>
    public bool Matches(string processName, string windowTitle)
    {
        ArgumentNullException.ThrowIfNull(processName);
        ArgumentNullException.ThrowIfNull(windowTitle);

        return string.Equals(processName, ProcessName, StringComparison.OrdinalIgnoreCase)
            && HasTitle(windowTitle);
    }

    private bool HasTitle(string windowTitle) => windowTitle.StartsWith(TitlePrefix, StringComparison.OrdinalIgnoreCase);
}
