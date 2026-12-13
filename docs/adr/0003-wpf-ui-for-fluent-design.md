# 0003. WPF-UI for Fluent design, in one window with a tray icon

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

The app should look like a modern Windows 11 app and be obvious to use. It runs in the background while a game is in front.

WPF has a built-in Fluent theme (`ThemeMode`), but in .NET 11:
- it is still marked experimental, and `WPF0001` is a compile error under warnings-as-errors;
- it lacks controls the design needs, such as InfoBar and Snackbar.

## Decision

- **Use WPF-UI** (`WPF-UI` 4.3.0) for the Fluent window, theme and controls.
- **One `FluentWindow`.** Two tabs, *Quick chats* and *Settings*, switch between its pages. With no navigation framework there's no page provider, so `WPF-UI.DependencyInjection` isn't used.
  - Both pages stay alive, and the other one is only hidden. Going to *Settings* for a missing chat key and back keeps the message that is being written.
  - A setting is stored as soon as it's changed. There's no Save button. A text box stores on Enter and when the keyboard leaves it, which includes a switch to another program; WPF's own `LostFocus` doesn't notice that.
  - The waits use plain text boxes, not WPF-UI's `NumberBox`, whose caret jumps while typing (#1770).
- **Tray icon from `H.NotifyIcon.Wpf`,** not `WPF-UI.Tray`. H.NotifyIcon documents windowless creation and lets the app opt out of Windows Efficiency Mode. The icon is always created with Efficiency Mode off: with it on, Windows would slow the app down whenever its window is hidden, which is nearly always, and messages would be typed late or unevenly.
  - The icon has three looks: as it is, gray while quick chats are off, and with an amber dot when there is something to look at in the window. More can't be told apart at 16 pixels. The app makes the gray one and the dot from its own icon when they're needed, so there is one drawing to keep.
- **The window is created the first time it's shown,** not at startup. Started with Windows, the app often runs for days without one.
- **Closing the window hides it to the tray.** *Exit*, in the window or the tray menu, ends the app. The app never shows, activates or toasts anything on its own.
  - The first time, a notice in the window says so and offers to exit instead. It comes once.
  - Until the first-run notice is accepted, closing the window ends the app. Nothing works before that, so there would be nothing to keep running.
- **Questions are dialogs inside the window,** WPF-UI's `ContentDialog`, so none can appear over the game. Only one can show at a time, and a second would take the first one's place as if the player had backed out of it. The first-close notice therefore waits for a later close when something else is being asked.
  - The editor is a pane instead, because a dialog takes Enter and Esc, which the player may want to press as a key.
  - Choosing a file uses Windows' own dialog. Nothing else in the window works until it's gone, and the app can't close it, so *Exit* and closing the window only bring it to the front.

## Consequences

- WPF-UI is a third-party dependency. NuGetAudit and Dependabot watch it.
- A few known WPF-UI issues have workarounds in the views: title-bar caption buttons (#1760) and following theme changes (#1735). `Views/ToggleSwitch.xaml` is the library's own switch with a fix that isn't in a release yet (#1712); it goes once one has it.
- The window follows the display scale but not the Windows *Text size* setting, which WPF doesn't apply by itself. The app could only enlarge the whole window, and at 225% its smallest size would be 1710 × 1170, more than many screens have. Someone who needs larger text has to raise the display scale.
- If the built-in Fluent theme becomes stable and complete, moving to it gets its own ADR.
