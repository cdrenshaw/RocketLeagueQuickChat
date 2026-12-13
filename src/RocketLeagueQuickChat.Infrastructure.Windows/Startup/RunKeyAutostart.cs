using Microsoft.Win32;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Autostart;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Startup;

/// <summary>
/// Start with Windows, through the current user's Run key. Task Manager keeps the player's own choice in a separate value,
/// which is read here and never written or removed.
/// <para>
/// Windows takes a command of at most 260 characters, and asks a program it started from the key not to write to the key.
/// <see cref="RefreshIfPresent"/> does write at startup, but only when the program has moved.
/// </para>
/// </summary>
public sealed class RunKeyAutostart : IAutostart
{
    internal const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "RLQC";

    private readonly string command;
    private readonly string runPath;
    private readonly string approvedPath;

    /// <param name="executablePath">The program to start: the installed app's path that stays the same across updates.</param>
    public RunKeyAutostart(string executablePath)
        : this(executablePath, RunPath, ApprovedPath)
    {
    }

    /// <summary>For tests, which must never touch the real Run key: both paths are under HKEY_CURRENT_USER.</summary>
    internal RunKeyAutostart(string executablePath, string runPath, string approvedPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        command = $"\"{executablePath}\" {StartArguments.Tray}";
        this.runPath = runPath;
        this.approvedPath = approvedPath;
    }

    /// <summary>What it writes and where, for a test that must not touch the real keys.</summary>
    internal (string Command, string RunPath, string ApprovedPath) Target => (command, runPath, approvedPath);

    /// <summary>
    /// Task Manager's value is binary and undocumented. Its first byte is even when the entry is on and odd when the player
    /// turned it off; with no value the entry is on.
    /// </summary>
    public AutostartState GetState()
    {
        using var run = Registry.CurrentUser.OpenSubKey(runPath);
        if (run?.GetValue(ValueName) is not string)
        {
            return AutostartState.Off;
        }

        using var approved = Registry.CurrentUser.OpenSubKey(approvedPath);
        return approved?.GetValue(ValueName) is byte[] { Length: > 0 } choice && (choice[0] & 1) != 0
            ? AutostartState.DisabledInTaskManager
            : AutostartState.On;
    }

    public void Enable()
    {
        using var run = Registry.CurrentUser.CreateSubKey(runPath);
        run.SetValue(ValueName, command, RegistryValueKind.String);
    }

    public void Disable()
    {
        using var run = Registry.CurrentUser.OpenSubKey(runPath, writable: true);
        run?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>
    /// For the uninstaller: turns it off if it starts this very program. A copy somewhere else keeps its entry.
    /// </summary>
    public void RemoveForThisProgram()
    {
        using var run = Registry.CurrentUser.OpenSubKey(runPath, writable: true);
        if (run?.GetValue(ValueName) is string existing && string.Equals(existing, command, StringComparison.OrdinalIgnoreCase))
        {
            run.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    public void RefreshIfPresent()
    {
        using var run = Registry.CurrentUser.OpenSubKey(runPath, writable: true);
        if (run?.GetValue(ValueName) is string existing && !string.Equals(existing, command, StringComparison.Ordinal))
        {
            run.SetValue(ValueName, command, RegistryValueKind.String);
        }
    }
}
