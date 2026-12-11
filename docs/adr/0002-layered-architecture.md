# 0002. Layered architecture with enforced dependency rules

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

The app is small, but it mixes four kinds of code that change for different reasons:
- rules about quick chats and keys
- timing and safety logic for typing
- Windows input APIs
- a WPF user interface

Each piece also wants different tests. The typing engine's safety rules in particular must be testable without pressing real keys.

## Decision

Six projects, innermost first:

| Project | Holds | May depend on |
|---|---|---|
| `Domain` | Immutable rules: key chords, quick chats, channel keys, delay ranges, settings | The base class library only |
| `Application` | Ports, the typing engine (script builder, executor, delay sampler), use cases | Domain |
| `Presentation` | ViewModels and UI ports, with no WPF assemblies | Application |
| `Infrastructure` | SQLite through EF Core, JSON import and export, updates, file logging | Application |
| `Infrastructure.Windows` | Every Win32 call: hotkeys, foreground tracking, SendInput, timers | Application |
| `UI` (`RLQC.exe`) | WPF views, the tray icon, hosting and composition | Everything above |

The two adapters don't depend on each other, and only the UI project composes them.

`Architecture.Tests` enforces this on every build:
- ArchUnitNET dependency rules between the layers.
- Referenced-assembly checks: Presentation references no WPF assembly, and only the UI project references `System.Diagnostics.Process`.
- Each layer is found through an `AssemblyMarker` type, so a rule can never pass on an empty layer.

## Consequences

- The engine's safety rules run in fast unit tests against fake Windows ports.
- ViewModels test on any machine, without a dispatcher.
- There are more projects than a single-window app strictly needs. The cost is a few project files; the payoff is that a misplaced dependency fails CI instead of creeping in.
