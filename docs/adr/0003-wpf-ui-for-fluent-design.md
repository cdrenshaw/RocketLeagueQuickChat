# 0003. WPF-UI for Fluent design, in one window with a tray icon

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

The app should look like a modern Windows 11 app and be obvious to use. It runs in the background while a game is in front.

WPF has a built-in Fluent theme (`ThemeMode`), but in .NET 11:
- it is still marked experimental, and `WPF0001` is a compile error under warnings-as-errors;
- it lacks controls the design needs: InfoBar, NumberBox, CardControl, Snackbar.

## Decision

- **Use WPF-UI** (`WPF-UI` 4.3.0) for the Fluent window, theme and controls.
- **One `FluentWindow`.** A two-way segmented selector switches between *Quick chats* and *Settings*. With no navigation framework there's no page provider, so `WPF-UI.DependencyInjection` isn't used.
- **Tray icon from `H.NotifyIcon.Wpf`,** not `WPF-UI.Tray`. H.NotifyIcon documents windowless creation and lets the app opt out of Windows Efficiency Mode. The icon is always created with Efficiency Mode off: with it on, Windows would slow the app down whenever its window is hidden, which is nearly always, and messages would be typed late or unevenly.
- **The window is created the first time it's shown,** not at startup. Started with Windows, the app often runs for days without one.
- **Closing the window hides it to the tray.** *Exit*, in the window or the tray menu, ends the app. The app never shows, activates or toasts anything on its own.

## Consequences

- WPF-UI is a third-party dependency. NuGetAudit and Dependabot watch it.
- A few known WPF-UI issues have workarounds in the views: title-bar caption buttons (#1760), NumberBox caret jumps (#1770) and following theme changes (#1735).
- The window follows the display scale but not the Windows *Text size* setting, which WPF doesn't apply by itself. Someone who needs larger text has to raise the display scale for now.
- If the built-in Fluent theme becomes stable and complete, moving to it gets its own ADR.
