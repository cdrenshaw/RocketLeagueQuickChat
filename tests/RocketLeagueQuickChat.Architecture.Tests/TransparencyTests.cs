using System.Reflection;
using System.Runtime.InteropServices;

namespace RocketLeagueQuickChat.Architecture.Tests;

/// <summary>
/// The app's transparency principles, as tests (ADR 0005): it uses only documented user-mode input APIs and never
/// touches another process. Every native import in every layer is read from metadata. That covers hand-written
/// [DllImport]s, [LibraryImport]s (whose generated code declares a [DllImport]) and CsWin32's output alike. None of these
/// imports may exist. Until the Windows adapter declares its imports, this scans nothing; the adapter's milestone adds a
/// check that the scan sees them.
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
    public void Only_the_Windows_adapter_declares_native_imports()
    {
        var elsewhere = NativeImports()
            .Where(i => i.Method.DeclaringType!.Assembly != Layers.InfrastructureWindows)
            .Select(i => $"{i.Method.DeclaringType}.{i.Method.Name} imports {i.EntryPoint}")
            .ToList();

        Assert.Empty(elsewhere);
    }

    internal static IEnumerable<(MethodInfo Method, string EntryPoint)> NativeImports() =>
        Layers.All
            .SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            .Where(m => (m.Attributes & MethodAttributes.PinvokeImpl) != 0)
            .Select(m => (m, m.GetCustomAttribute<DllImportAttribute>()?.EntryPoint ?? m.Name));
}
