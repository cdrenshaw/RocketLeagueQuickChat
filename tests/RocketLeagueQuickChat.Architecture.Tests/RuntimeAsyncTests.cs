using System.Reflection;
using System.Runtime.CompilerServices;

namespace RocketLeagueQuickChat.Architecture.Tests;

/// <summary>
/// Our async methods are the compiler's state machines, never .NET 11's runtime async (ADR 0007). The compiler marks a
/// method it builds for runtime async with <see cref="MethodImplAttributes.Async"/> and gives it no state machine; one it
/// lowers itself carries <see cref="AsyncStateMachineAttribute"/> and a nested <see cref="IAsyncStateMachine"/>. So none
/// may carry the flag. Each layer that gains async code is added to <see cref="LayersWithAsyncCode"/>, so the flag check
/// can't pass on a layer with nothing to check.
/// </summary>
public class RuntimeAsyncTests
{
    private const BindingFlags Declared =
        BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    private static readonly Assembly[] LayersWithAsyncCode =
        [Layers.Application, Layers.Presentation, Layers.Infrastructure, Layers.InfrastructureWindows, Layers.UI];

    public static TheoryData<string> Assemblies =>
    [
        .. Layers.All.Select(a => a.GetName().Name!),
        typeof(RuntimeAsyncTests).Assembly.GetName().Name!,
    ];

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void No_method_is_compiled_for_runtime_async(string assemblyName)
    {
        var flagged = Methods(Assembly.Load(assemblyName))
            .Where(m => (m.MethodImplementationFlags & MethodImplAttributes.Async) != 0)
            .Select(m => $"{m.DeclaringType}.{m.Name}")
            .ToList();

        Assert.Empty(flagged);
    }

    [Fact]
    public void Async_methods_are_the_compilers_state_machines()
    {
        foreach (var layer in LayersWithAsyncCode)
        {
            var machines = Methods(layer).Count(m => m.GetCustomAttribute<AsyncStateMachineAttribute>() is not null);
            var types = layer.GetTypes().Count(t => typeof(IAsyncStateMachine).IsAssignableFrom(t));

            Assert.True(machines > 0, $"{layer.GetName().Name} has no async state machine methods.");
            Assert.True(types > 0, $"{layer.GetName().Name} has no IAsyncStateMachine types.");
        }
    }

    [Fact]
    public async Task This_assembly_runs_its_own_awaits_through_a_state_machine()
    {
        // What runs, not only what's compiled: after an await, the stack holds a frame of the method's own state machine.
        // Under runtime async it would hold the method itself.
        var frames = await AwaitedFramesAsync();

        Assert.Contains(frames, t => t is not null && typeof(IAsyncStateMachine).IsAssignableFrom(t) && t.DeclaringType == typeof(RuntimeAsyncTests));
    }

    private static async Task<Type?[]> AwaitedFramesAsync()
    {
        await Task.Yield();
        return [.. new System.Diagnostics.StackTrace().GetFrames().Select(f => f.GetMethod()?.DeclaringType)];
    }

    private static IEnumerable<MethodBase> Methods(Assembly assembly) =>
        assembly.GetTypes().SelectMany(t => t.GetMethods(Declared).Cast<MethodBase>().Concat(t.GetConstructors(Declared)));
}
