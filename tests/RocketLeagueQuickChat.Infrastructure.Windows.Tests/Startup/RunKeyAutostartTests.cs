using Microsoft.Win32;
using RocketLeagueQuickChat.Application.Autostart;
using RocketLeagueQuickChat.Infrastructure.Windows.Startup;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Startup;

/// <summary>Everything happens under a throwaway key. These tests never open the real Run key.</summary>
public sealed class RunKeyAutostartTests : IDisposable
{
    private const string Installed = @"C:\Apps\RLQC\RLQC.exe";
    private const string Command = "\"" + Installed + "\" --tray";

    private readonly string root = $@"Software\RLQC-Test-{Guid.NewGuid():N}";
    private readonly RunKeyAutostart autostart;

    public RunKeyAutostartTests() => autostart = new RunKeyAutostart(Installed, RunPath, ApprovedPath);

    private string RunPath => root + @"\Run";

    private string ApprovedPath => root + @"\Approved";

    private string? RunValue
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunPath);
            return key?.GetValue("RLQC") as string;
        }
    }

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(root, throwOnMissingSubKey: false);

    // Compared, never opened.
    [Fact]
    public void The_real_paths_are_the_ones_Windows_and_Task_Manager_use()
    {
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", RunKeyAutostart.RunPath);
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", RunKeyAutostart.ApprovedPath);
    }

    [Fact]
    public void Turning_it_on_writes_a_quoted_path_that_starts_in_the_tray()
    {
        Assert.Equal(AutostartState.Off, autostart.GetState());

        autostart.Enable();

        Assert.Equal(Command, RunValue);
        Assert.Equal(AutostartState.On, autostart.GetState());
    }

    [Fact]
    public void Turning_it_off_removes_the_value_and_may_be_repeated()
    {
        autostart.Enable();

        autostart.Disable();
        autostart.Disable();

        Assert.Null(RunValue);
        Assert.Equal(AutostartState.Off, autostart.GetState());
    }

    [Fact]
    public void Turning_it_off_before_it_was_ever_on_creates_nothing()
    {
        autostart.Disable();

        Assert.Null(Registry.CurrentUser.OpenSubKey(RunPath));
    }

    [Fact]
    public void Uninstalling_takes_the_programs_own_entry_away()
    {
        autostart.Enable();

        autostart.RemoveForThisProgram();
        autostart.RemoveForThisProgram();

        Assert.Null(RunValue);
    }

    [Fact]
    public void Uninstalling_leaves_the_entry_of_a_copy_somewhere_else()
    {
        new RunKeyAutostart(@"D:\Portable\current\RLQC.exe", RunPath, ApprovedPath).Enable();

        autostart.RemoveForThisProgram();

        Assert.Equal(@"""D:\Portable\current\RLQC.exe"" --tray", RunValue);
    }

    // The first byte is what Task Manager writes: 2 or 6 for on, 3 or 7 for off.
    [Theory]
    [InlineData(2, AutostartState.On)]
    [InlineData(6, AutostartState.On)]
    [InlineData(3, AutostartState.DisabledInTaskManager)]
    [InlineData(7, AutostartState.DisabledInTaskManager)]
    public void Task_Managers_choice_is_read_and_left_alone(byte first, AutostartState expected)
    {
        byte[] choice = [first, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8];
        SetApproved(choice);
        autostart.Enable();

        Assert.Equal(expected, autostart.GetState());

        autostart.Disable();
        Assert.Equal(choice, Approved());
        Assert.Equal(AutostartState.Off, autostart.GetState());
    }

    [Fact]
    public void An_empty_choice_counts_as_on()
    {
        SetApproved([]);
        autostart.Enable();

        Assert.Equal(AutostartState.On, autostart.GetState());
    }

    [Fact]
    public void Refreshing_moves_an_entry_to_this_app_but_never_creates_one()
    {
        autostart.RefreshIfPresent();
        Assert.Null(RunValue);

        // The real key is always there. Turned off must stay off at the next start.
        autostart.Enable();
        autostart.Disable();
        autostart.RefreshIfPresent();
        Assert.Null(RunValue);

        byte[] choice = [3, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8];
        SetApproved(choice);
        new RunKeyAutostart(@"D:\Old\RLQC.exe", RunPath, ApprovedPath).Enable();
        autostart.RefreshIfPresent();

        Assert.Equal(Command, RunValue);
        Assert.Equal(choice, Approved());
    }

    // Windows asks a program started from the key not to write to it. A write would change the value's kind.
    [Fact]
    public void Refreshing_an_entry_that_is_right_writes_nothing()
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunPath);
        run.SetValue("RLQC", Command, RegistryValueKind.ExpandString);

        autostart.RefreshIfPresent();

        Assert.Equal(RegistryValueKind.ExpandString, run.GetValueKind("RLQC"));
    }

    [Fact]
    public void Turning_it_on_again_replaces_an_entry_for_another_place()
    {
        new RunKeyAutostart(@"D:\Old\RLQC.exe", RunPath, ApprovedPath).Enable();

        autostart.Enable();

        Assert.Equal(Command, RunValue);
    }

    [Fact]
    public void Other_programs_entries_are_left_alone()
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunPath);
        run.SetValue("Other", "other.exe");

        autostart.Enable();
        autostart.RefreshIfPresent();
        autostart.Disable();

        // Opened again: a handle to a deleted key would say nothing useful.
        using var after = Registry.CurrentUser.OpenSubKey(RunPath);
        Assert.Equal(["Other"], after?.GetValueNames() ?? []);
        Assert.Equal("other.exe", after?.GetValue("Other"));
    }

    private void SetApproved(byte[] choice)
    {
        using var key = Registry.CurrentUser.CreateSubKey(ApprovedPath);
        key.SetValue("RLQC", choice, RegistryValueKind.Binary);
    }

    private byte[]? Approved()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedPath);
        return key?.GetValue("RLQC") as byte[];
    }
}
