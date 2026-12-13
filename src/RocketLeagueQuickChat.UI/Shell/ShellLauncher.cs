using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Presentation.Shell;
using RocketLeagueQuickChat.UI.Startup;

namespace RocketLeagueQuickChat.UI.Shell;

/// <summary>Opens folders, files and addresses the way a double click does. The one place that starts another program.</summary>
internal sealed class ShellLauncher(ILogger<ShellLauncher> logger) : IShellLauncher
{
    /// <summary>On the thread pool: Windows may take its time, and shows its own messages meanwhile.</summary>
    public Task OpenAsync(string target) => Task.Run(() => Open(target));

    /// <summary>
    /// With the separator a folder can only mean the folder, and not a program of the same name beside it. The program that
    /// opens gets a working directory of its own: otherwise it would hold on to the app's folder, and as long as it stayed open
    /// no update could replace that.
    /// </summary>
    internal static ProcessStartInfo StartInfoFor(string target)
    {
        var path = Directory.Exists(target) && !Path.EndsInDirectorySeparator(target) ? target + Path.DirectorySeparatorChar : target;
        return new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Environment.SystemDirectory };
    }

    private void Open(string target)
    {
        try
        {
            using var started = Process.Start(StartInfoFor(target));
        }
        catch (Win32Exception exception)
        {
            UiLog.NotOpened(logger, exception.NativeErrorCode);
            throw new UserFacingException($"Windows couldn't open {target}.", exception);
        }
    }
}
