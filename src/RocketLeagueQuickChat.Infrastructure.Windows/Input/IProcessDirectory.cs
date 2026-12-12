namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>Process ids to program file names, behind a seam so <see cref="GameWindowClassifier"/> is tested without Windows.</summary>
internal interface IProcessDirectory
{
    /// <summary>The program's file name, such as "RocketLeague.exe", or empty when no such process is running. Never throws.</summary>
    string ExeNameOf(uint processId);
}
