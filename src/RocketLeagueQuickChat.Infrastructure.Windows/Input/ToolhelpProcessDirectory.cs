using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.System.Diagnostics.ToolHelp;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>
/// Reads the process list from a Toolhelp snapshot, which is Windows' own copy of it. It never opens a handle to another
/// process (ADR 0005).
/// </summary>
internal sealed class ToolhelpProcessDirectory : IProcessDirectory
{
    public unsafe string ExeNameOf(uint processId)
    {
        var handle = PInvoke.CreateToolhelp32Snapshot(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0);
        using var snapshot = new SafeFileHandle(handle, ownsHandle: true);
        if (snapshot.IsInvalid)
        {
            return "";
        }

        var entry = new PROCESSENTRY32W { dwSize = (uint)sizeof(PROCESSENTRY32W) };
        for (var found = PInvoke.Process32FirstW(handle, ref entry); found; found = PInvoke.Process32NextW(handle, ref entry))
        {
            if (entry.th32ProcessID == processId)
            {
                return entry.szExeFile.ToString();
            }
        }

        return "";
    }
}
