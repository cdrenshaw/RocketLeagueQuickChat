using System.Reflection;
using AppLayer = RocketLeagueQuickChat.App.AssemblyMarker;
using ApplicationLayer = RocketLeagueQuickChat.Application.AssemblyMarker;
using DomainLayer = RocketLeagueQuickChat.Domain.AssemblyMarker;
using InfrastructureLayer = RocketLeagueQuickChat.Infrastructure.AssemblyMarker;
using PresentationLayer = RocketLeagueQuickChat.Presentation.AssemblyMarker;
using WindowsLayer = RocketLeagueQuickChat.Infrastructure.Windows.AssemblyMarker;

namespace RocketLeagueQuickChat.Architecture.Tests;

/// <summary>
/// The layers, innermost first. See docs/adr/0002-layered-architecture.md. Each is found through its AssemblyMarker, so
/// a layer with no other types yet is still loaded and the rules can't pass vacuously.
/// </summary>
internal static class Layers
{
    public static readonly Assembly Domain = typeof(DomainLayer).Assembly;
    public static readonly Assembly Application = typeof(ApplicationLayer).Assembly;
    public static readonly Assembly Presentation = typeof(PresentationLayer).Assembly;
    public static readonly Assembly Infrastructure = typeof(InfrastructureLayer).Assembly;
    public static readonly Assembly InfrastructureWindows = typeof(WindowsLayer).Assembly;
    public static readonly Assembly App = typeof(AppLayer).Assembly;

    public static readonly Assembly[] All = [Domain, Application, Presentation, Infrastructure, InfrastructureWindows, App];
}
