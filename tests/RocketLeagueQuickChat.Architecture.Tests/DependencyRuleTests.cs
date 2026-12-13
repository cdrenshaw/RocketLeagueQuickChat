using System.Reflection;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using ArchModel = ArchUnitNET.Domain.Architecture;

namespace RocketLeagueQuickChat.Architecture.Tests;

/// <summary>
/// Domain ← Application ← Presentation, Infrastructure, Infrastructure.Windows ← UI (ADR 0002). Each layer may depend
/// only on layers inside it, and only the UI project composes the outer ones. These run in the normal test pass, so a violation
/// fails CI.
/// </summary>
public class DependencyRuleTests
{
    private static readonly ArchModel Architecture = new ArchLoader().LoadAssemblies(Layers.All).Build();

    [Fact]
    public void Every_layer_is_loaded_so_the_rules_cannot_pass_vacuously()
    {
        foreach (var layer in Layers.All)
        {
            var name = layer.GetName().Name!;
            Assert.Contains(Architecture.Types, t => t.Assembly.FullName.StartsWith(name + ",", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Domain_depends_on_no_other_layer()
    {
        Types().That().ResideInAssembly(Layers.Domain)
            .Should().NotDependOnAny(Types().That()
                .ResideInAssembly(Layers.Application)
                .Or().ResideInAssembly(Layers.Presentation)
                .Or().ResideInAssembly(Layers.Infrastructure)
                .Or().ResideInAssembly(Layers.InfrastructureWindows)
                .Or().ResideInAssembly(Layers.UI))
            .Because("the domain is pure logic")
            .Check(Architecture);
    }

    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var foreign = Layers.Domain.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name is not ("netstandard" or "mscorlib" or "System") && !name.StartsWith("System.", StringComparison.Ordinal));

        Assert.Empty(foreign);
    }

    [Fact]
    public void Application_depends_only_on_Domain()
    {
        Types().That().ResideInAssembly(Layers.Application)
            .Should().NotDependOnAny(Types().That()
                .ResideInAssembly(Layers.Presentation)
                .Or().ResideInAssembly(Layers.Infrastructure)
                .Or().ResideInAssembly(Layers.InfrastructureWindows)
                .Or().ResideInAssembly(Layers.UI))
            .Because("use cases talk to the outside world only through the ports they own")
            .Check(Architecture);
    }

    // An allowlist, so a new package can't slip in unnoticed. Logging is the one library outside the base library that
    // use cases need; JSON and process access stay in the adapters and the host.
    [Fact]
    public void Application_references_only_Domain_the_base_library_and_logging_abstractions()
    {
        var foreign = Layers.Application.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => !IsAllowedInApplication(name));

        Assert.Empty(foreign);
    }

    // An allowlist, like Application's: Infrastructure may use the inner layers, EF Core and SQLite, the updater's library, and
    // the DI and logging abstractions. The host composes it, so it never references Hosting, WPF, the registry or process APIs
    // (ADR 0002).
    [Fact]
    public void Infrastructure_references_only_inner_layers_EF_Core_SQLite_Velopack_and_extension_abstractions()
    {
        var foreign = Layers.Infrastructure.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => !IsAllowedInInfrastructure(name));

        Assert.Empty(foreign);
    }

    // The Windows adapter needs no package at run time: CsWin32 only generates code. So the allowlist is the inner layers, the
    // base library, the registry and the two extension abstractions that ship with the runtime. It never references
    // Hosting, WPF, Windows Forms or process APIs. System.Drawing.Primitives passes: a window message's point comes from it.
    [Fact]
    public void The_Windows_adapter_references_only_inner_layers_the_base_library_the_registry_and_extension_abstractions()
    {
        var foreign = Layers.InfrastructureWindows.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => !IsAllowedInTheWindowsAdapter(name));

        Assert.Empty(foreign);
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.Data.Sqlite")]
    [InlineData("System.Text.Json")]
    [InlineData("Microsoft.Win32.Registry")]
    [InlineData("Microsoft.Extensions.Hosting")]
    [InlineData("Velopack")]
    public void Application_does_not_reference_io_or_platform_libraries(string assemblyName)
    {
        Assert.DoesNotContain(assemblyName, Layers.Application.GetReferencedAssemblies().Select(a => a.Name));
    }

    [Fact]
    public void Presentation_does_not_depend_on_adapters_or_the_host()
    {
        Types().That().ResideInAssembly(Layers.Presentation)
            .Should().NotDependOnAny(Types().That()
                .ResideInAssembly(Layers.Infrastructure)
                .Or().ResideInAssembly(Layers.InfrastructureWindows)
                .Or().ResideInAssembly(Layers.UI))
            .Because("ViewModels reach the outside world through Application use cases and their own UI ports")
            .Check(Architecture);
    }

    // An allowlist, like the others: the inner layers, the base library, the MVVM toolkit and the two extension abstractions.
    [Fact]
    public void Presentation_references_only_inner_layers_the_base_library_the_MVVM_toolkit_and_extension_abstractions()
    {
        var foreign = Layers.Presentation.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => !IsAllowedInPresentation(name));

        Assert.Empty(foreign);
    }

    // By assembly, not namespace: ICommand lives in System.Windows.Input but in a base-library assembly, and ViewModels
    // may use it.
    [Theory]
    [InlineData("PresentationFramework")]
    [InlineData("PresentationCore")]
    [InlineData("WindowsBase")]
    [InlineData("System.Xaml")]
    [InlineData("Wpf.Ui")]
    public void Presentation_does_not_reference_WPF(string assemblyName)
    {
        Assert.DoesNotContain(assemblyName, Layers.Presentation.GetReferencedAssemblies().Select(a => a.Name));
    }

    [Fact]
    public void Persistence_does_not_depend_on_the_Windows_adapter_presentation_or_the_host()
    {
        Types().That().ResideInAssembly(Layers.Infrastructure)
            .Should().NotDependOnAny(Types().That()
                .ResideInAssembly(Layers.InfrastructureWindows)
                .Or().ResideInAssembly(Layers.Presentation)
                .Or().ResideInAssembly(Layers.UI))
            .Because("adapters are independent of each other; only the host composes them")
            .Check(Architecture);
    }

    [Fact]
    public void The_Windows_adapter_does_not_depend_on_persistence_presentation_or_the_host()
    {
        Types().That().ResideInAssembly(Layers.InfrastructureWindows)
            .Should().NotDependOnAny(Types().That()
                .ResideInAssembly(Layers.Infrastructure)
                .Or().ResideInAssembly(Layers.Presentation)
                .Or().ResideInAssembly(Layers.UI))
            .Because("adapters are independent of each other; only the host composes them")
            .Check(Architecture);
    }

    public static TheoryData<string> LayersOtherThanTheHost =>
    [
        Layers.Domain.GetName().Name!,
        Layers.Application.GetName().Name!,
        Layers.Presentation.GetName().Name!,
        Layers.Infrastructure.GetName().Name!,
        Layers.InfrastructureWindows.GetName().Name!,
    ];

    // Only the host may start processes (to open a folder or a link). No layer can enumerate or open the game's process
    // through System.Diagnostics.Process; game detection uses a process snapshot instead (ADR 0005).
    [Theory]
    [MemberData(nameof(LayersOtherThanTheHost))]
    public void Only_the_host_references_System_Diagnostics_Process(string assemblyName)
    {
        var layer = Assembly.Load(assemblyName);
        Assert.DoesNotContain("System.Diagnostics.Process", layer.GetReferencedAssemblies().Select(a => a.Name));
    }

    private static bool IsAllowedInApplication(string name) =>
        name is "netstandard" or "mscorlib" or "System" or "Microsoft.Extensions.Logging.Abstractions"
        || name == Layers.Domain.GetName().Name
        || (name.StartsWith("System.", StringComparison.Ordinal) && name is not ("System.Text.Json" or "System.Diagnostics.Process"));

    // System.ObjectModel holds ICommand and the collection and property change events.
    private static bool IsAllowedInPresentation(string name) =>
        name is "netstandard" or "mscorlib" or "System" or "CommunityToolkit.Mvvm"
            or "Microsoft.Extensions.DependencyInjection.Abstractions" or "Microsoft.Extensions.Logging.Abstractions"
        || name == Layers.Domain.GetName().Name
        || name == Layers.Application.GetName().Name
        || (name.StartsWith("System.", StringComparison.Ordinal)
            && !name.StartsWith("System.Windows.", StringComparison.Ordinal)
            && name is not ("System.Text.Json" or "System.Diagnostics.Process" or "System.Xaml"));

    private static bool IsAllowedInTheWindowsAdapter(string name) =>
        name is "netstandard" or "mscorlib" or "System" or "Microsoft.Win32.Primitives" or "Microsoft.Win32.Registry"
            or "Microsoft.Extensions.DependencyInjection.Abstractions" or "Microsoft.Extensions.Logging.Abstractions"
        || name == Layers.Domain.GetName().Name
        || name == Layers.Application.GetName().Name
        || (name.StartsWith("System.", StringComparison.Ordinal)
            && !name.StartsWith("System.Windows.", StringComparison.Ordinal)
            && name is not ("System.Diagnostics.Process" or "System.Drawing" or "System.Drawing.Common" or "System.Xaml"));

    private static bool IsAllowedInInfrastructure(string name) =>
        name is "netstandard" or "mscorlib" or "System" or "Microsoft.Data.Sqlite" or "Velopack"
            or "Microsoft.Extensions.DependencyInjection.Abstractions" or "Microsoft.Extensions.Logging.Abstractions"
        || name == Layers.Domain.GetName().Name
        || name == Layers.Application.GetName().Name
        || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
        || (name.StartsWith("System.", StringComparison.Ordinal) && name is not "System.Diagnostics.Process");
}
