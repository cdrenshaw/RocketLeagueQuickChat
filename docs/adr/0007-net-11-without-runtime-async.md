# 0007. .NET 11, self-contained, with runtime async off

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

.NET 11 shipped in November 2026. The app is published self-contained, so it carries its own runtime and needs nothing installed.

.NET 11 can also run async methods itself ("runtime async") instead of using the compiler's state machines. For our own code the compiler emits this only when `Features` contains `runtime-async=on`. It is still a preview feature.

## Decision

- **Target `net11.0`.** Only the projects that need Windows APIs or WPF use `net11.0-windows`: Infrastructure.Windows, the UI project and their tests.
- **Publish self-contained** for `win-x64`. The SDK is pinned in `global.json` with `rollForward: latestFeature`.
- **Keep runtime async off.**
  - `Directory.Build.props` pins `runtime-async=off`; the compiler reads the last `runtime-async` entry.
  - `RuntimeAsyncTests` (Architecture.Tests) proves it on the assemblies that run: none of our methods carries `MethodImplAttributes.Async`, and an awaited test method resumes through its own state machine.
  - Each layer that gains async code is added to the test's list, which also checks that the layer's async methods are state machines.

## Consequences

- **Runtime servicing.** A self-contained app picks up runtime security fixes only through a new release. The release guide's monthly step is: bump the SDK and the 11.0.x packages, then tag a patch release.
- **Turning runtime async on** later would be a decision of its own, made with a performance check.
