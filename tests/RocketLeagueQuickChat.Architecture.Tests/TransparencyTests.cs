using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace RocketLeagueQuickChat.Architecture.Tests;

/// <summary>
/// The app's transparency principles, as tests (ADR 0005): it uses only documented user-mode input APIs and never
/// touches another process. Every native import in every layer is read from metadata. That covers hand-written
/// [DllImport]s, [LibraryImport]s (whose generated code declares a [DllImport]) and CsWin32's output alike. None of the
/// forbidden imports may exist, and the whole list must match <see cref="ExpectedFunctions"/>, which also proves the scan
/// sees the real imports. Nor may any layer look a function up by name at run time, which would need no import.
/// And the app's manifest must ask to run as the player, never elevated.
/// </summary>
public class TransparencyTests
{
    public static TheoryData<string> ForbiddenFunctions =>
    [
        "OpenProcess",
        "ReadProcessMemory",
        "WriteProcessMemory",
        "VirtualAllocEx",
        "CreateRemoteThread",
        "QueryFullProcessImageName",
        "SetWindowsHookEx",
        "LoadLibrary",
        "BlockInput",
    ];

    /// <summary>
    /// Every Windows function the app can call. Adding one is a deliberate act: say in the pull request why the app needs
    /// it, and check it against the principles in ADR 0005.
    /// </summary>
    private static readonly string[] ExpectedFunctions =
    [
        // Hotkeys.
        "RegisterHotKey", "UnregisterHotKey",

        // The input thread's hidden window, its messages and its timer.
        "CreateWindowExW", "DestroyWindow", "DispatchMessageW", "GetMessageW", "GetTickCount",
        "PostMessageW", "SetTimer",

        // Which window is in front.
        "GetClassNameW", "GetForegroundWindow", "GetWindowTextW", "GetWindowThreadProcessId", "IsIconic",
        "SetWinEventHook", "UnhookWinEvent",

        // A snapshot of process names, which opens no process.
        "CreateToolhelp32Snapshot", "Process32FirstW", "Process32NextW",

        // Typing and the keyboard layout.
        "GetAsyncKeyState", "GetKeyboardLayout", "GetKeyState", "MapVirtualKeyExW", "SendInput", "ToUnicodeEx",
        "CreateWaitableTimerExW", "SetWaitableTimer",

        // This process and its second instance.
        "AllowSetForegroundWindow", "GetCurrentProcess", "ProcessIdToSessionId", "SetProcessInformation",

        // CsWin32 declares the matching cleanup function for every handle type it generates. The app calls none of these:
        // it borrows the player's keyboard layout, and it loads no library and makes no menu.
        "CloseHandle", "DestroyMenu", "FreeLibrary", "UnloadKeyboardLayout",
    ];

    [Theory]
    [MemberData(nameof(ForbiddenFunctions))]
    public void No_layer_imports_a_forbidden_Win32_function(string function)
    {
        var offenders = NativeImports()
            .Where(i => i.EntryPoint.StartsWith(function, StringComparison.Ordinal))
            .Select(i => $"{i.Method.DeclaringType}.{i.Method.Name} imports {i.EntryPoint}")
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_app_imports_exactly_the_functions_listed_here()
    {
        var imported = NativeImports().Select(i => i.EntryPoint).Distinct();

        Assert.Equal(ExpectedFunctions.Order(StringComparer.Ordinal), imported.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Only_the_Windows_adapter_declares_native_imports()
    {
        var elsewhere = NativeImports()
            .Where(i => i.Method.DeclaringType!.Assembly != Layers.InfrastructureWindows)
            .Select(i => $"{i.Method.DeclaringType}.{i.Method.Name} imports {i.EntryPoint}")
            .ToList();

        Assert.Empty(elsewhere);
    }

    [Fact]
    public void No_layer_reaches_a_function_without_declaring_the_import()
    {
        List<string> offenders = [];
        var seen = 0;
        foreach (var layer in Layers.All)
        {
            using var file = new PEReader(File.OpenRead(layer.Location));
            var metadata = file.GetMetadataReader();
            foreach (var handle in metadata.MemberReferences)
            {
                var member = metadata.GetMemberReference(handle);
                if (member.Parent.Kind != HandleKind.TypeReference)
                {
                    continue;
                }

                seen++;
                var type = metadata.GetString(metadata.GetTypeReference((TypeReferenceHandle)member.Parent).Name);
                var name = metadata.GetString(member.Name);
                if (type == nameof(NativeLibrary)
                    || (type == nameof(Marshal) && name.StartsWith("GetDelegateForFunctionPointer", StringComparison.Ordinal)))
                {
                    offenders.Add($"{layer.GetName().Name} uses {type}.{name}");
                }
            }
        }

        Assert.True(seen > 0);
        Assert.Empty(offenders);
    }

    [Fact]
    public void The_app_asks_to_run_as_the_player_never_elevated()
    {
        var manifest = Path.Combine(ToolVersionTests.Root.FullName, "src", "RocketLeagueQuickChat.UI", "app.manifest");
        var level = XDocument.Load(manifest).Descendants().Single(e => e.Name.LocalName == "requestedExecutionLevel");

        Assert.Equal("asInvoker", (string?)level.Attribute("level"));
        Assert.Equal("false", (string?)level.Attribute("uiAccess"));
    }

    internal static IEnumerable<(MethodInfo Method, string EntryPoint)> NativeImports() =>
        Layers.All
            .SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            .Where(m => (m.Attributes & MethodAttributes.PinvokeImpl) != 0)
            .Select(m => (m, m.GetCustomAttribute<DllImportAttribute>()?.EntryPoint ?? m.Name));
}
