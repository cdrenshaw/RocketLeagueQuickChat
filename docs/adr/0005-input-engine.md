# 0005. The input engine: hotkeys, instant typing in batches, and transparency

- **Status:** Accepted
- **Date:** 2026-12-11

## Context

The app listens for a key and then types a chat message into Rocket League. How the game handles injected input isn't documented, so the rules couldn't be designed on paper. A throwaway console probe, kept out of the solution and never merged, tested each question in the game's Free Play mode over eight rounds. It ran uncapped (about 850–900 fps) and at a 60 fps cap. Its triggers were F-keys, pressed on the keyboard or sent by a controller button through the controller software.

The first plan typed with human-like random timing, about 70–130 ms per key hold and 40–80 ms between keys. In the game that was far too slow: "GG go!" took 1.6 s. The goal became the shortest possible time from the button press to Enter.

## Decision

### Triggers

- Triggers are `RegisterHotKey` hotkeys with `MOD_NOREPEAT`. They fire while the game is in front. The trigger presses the probe observed arrived as hardware input, not injected input.
  - A key that the message types is no hotkey while the message goes in. A key that's already down becomes a hotkey once it comes up. Otherwise Windows takes its next repeat for a new press, even with `MOD_NOREPEAT`: a trigger that its own message types, held past the limit below, would fire again and type the message when it's let go.
  - Holding a trigger types its message once. `MOD_NOREPEAT` alone doesn't seem to see to that: the log of a run in the game has presses 30 ms apart, the pace of a held key's repeats, just after the app had typed. So a press counts only once the key has been seen up since the last one. The trigger stays a hotkey meanwhile, or its repeats would go to the game.
  - While the app's own window is in front, no trigger is a hotkey, even when the app listens everywhere. A trigger on a typing key can then still be typed into a message.
- Typing starts on the trigger's key-down, once no modifier (Shift, Ctrl, Alt, Win) is held. There is no settle wait.
  - When the message itself types the trigger's key, typing also waits for that key to come up. Otherwise a held trigger repeats into the chat box. The app already warns against triggers on typing keys.
  - A press that is more than 450 ms old by the time the app can start on it, counted from when Windows queued it, types nothing, because the player has moved on by then. The age is checked before the wait for held keys above, and that wait still allows up to 1000 ms before the press types nothing.
- The app installs **no keyboard hook**. Every app's low-level keyboard hook runs inside `SendInput`, so a hook would make every injected key slower.

### What the game accepts

- **Characters as scan codes** (`wVk = 0`, `KEYEVENTF_SCANCODE`), mapped through the game's keyboard layout, with Shift where needed.
- **End as a virtual-key code** (with its scan code). End and Left share their scan codes with the number pad's 1 and 4, and Windows' own key mapping (`MapVirtualKeyExW`) gives them without the extended marker that tells them apart. Sent by scan code, End types `1` and Left types `4`. Sent by virtual-key code, still without the marker, both move the caret.
- **Not Unicode input and not paste.** `KEYEVENTF_UNICODE` opens chat but types nothing. Ctrl+V does nothing in the chat box, even pressed by hand. Characters that need AltGr or a dead key therefore can't be typed, and there is no fallback.

### The sequence

1. **The chat key on its own,** in its own `SendInput` call. When the text shares that call, the game reads the text as gameplay keys and opens chat afterwards.
2. **Wait for chat to open.** The game opens chat at the end of the frame that read the key, so this wait depends on the frame rate.
3. **The text, in batches of at most 56 key events.** The game keeps only the last ~64 key events of one `SendInput` call and drops the oldest, however long the call takes. Every batch after the first starts with **End**: the game maps the left stick to arrow keys while its UI has focus, so the stick can move the chat caret between calls (it can't within one).
4. **A pause between batches.** With no pause, two calls merge and the start of the second is lost. This pause doesn't depend on the frame rate.
5. **Enter in the last batch.**

No call ever ends with a key down. Shift is pressed once for a run of shifted characters. End appears only at the start of a later text batch, so End can't be a chat key, just as Enter and Esc can't.

### Fast typing (on by default)

Within a batch, each character's key stays down until the batch ends. Then the batch's keys are released together, before Enter. A key pressed again after other keys stays down, so a repeated letter costs one event, not two.

When the previous character used the same key ("GG", "ooo"), that key is **released before it's pressed again**. Windows merges a key-down that repeats a held key into the previous key-down message when the app hasn't read that message yet, and adds to its repeat count instead. The game types one character per message, so back-to-back presses of a held key lost letters intermittently.

Turned off, every character is a press and a release.

### Settings

| Setting | Default | Allowed |
|---|---|---|
| Wait for chat to open | 25 ms, about 1.5 frames at 60 fps | 0–1000 ms |
| Pause in long messages | 10 ms | 0–1000 ms |
| Fast typing | On | on or off |

The waits are plain numbers the player can raise or lower at their own risk. Nothing is worked out from the frame rate, and there is no random timing. The README and the setting's caption recommend turning Fast typing off if messages come out wrong, or if the player runs a low frame rate.

### Transparency

The app does only what any program the player runs could do, through documented user-mode Windows APIs:

- It **never opens a handle to the game's process,** reads or writes its memory, or injects code into it. It recognizes the game from a process snapshot (Toolhelp32) and the window in front: the program's file name and the window's title. It also reads that window's class name, to show in Settings. Only the UI project may use `System.Diagnostics.Process`, to open a folder or a link.
- It **loads no code into another program.** It hears about window changes through `SetWinEventHook`, always out of context, so its callback runs in the app and nowhere else.
- It **installs no keyboard hook and never blocks input.** The only input it produces goes through `SendInput` to the window in front, and Windows marks every key it sends as injected.
- It **runs as the player, never elevated.** Its manifest asks for `asInvoker` with `uiAccess="false"`. It uses no driver and no overlay.

`TransparencyTests` fails if any layer imports `OpenProcess`, `ReadProcessMemory`, `WriteProcessMemory`, `VirtualAllocEx`, `CreateRemoteThread`, `QueryFullProcessImageName`, `SetWindowsHookEx`, `LoadLibrary` or `BlockInput`, or if any project but the Windows adapter declares a native import. It also holds the exact list of Windows functions the app imports, so adding any function to it is a deliberate, reviewed change, and it fails if any layer looks a function up at run time instead of importing it. `DependencyRuleTests` keeps `System.Diagnostics.Process` out of every project but the UI project. Changing any of this needs an ADR first.

## Evidence

| Question | Result |
|---|---|
| Do hotkeys fire with the game in front? | Yes. The trigger presses the probe logged arrived as hardware input, not injected input. |
| Unicode input, paste | Unicode opens chat but types nothing. Paste does nothing, even by hand. |
| Caret keys | By scan code, Left typed `4` and End typed `1`. By virtual-key code, both moved the caret. |
| Events per call | A 30-character test string (62 events with Enter) arrived whole. A 50-character one kept only its last 32 characters, even when the call took 110 ms. |
| Chat key and text in one call | The text reached the car (a Free Play reset fired) and chat opened empty afterwards. |
| Chat-open wait | At ~900 fps, 3 ms worked and 0 ms was unreliable. At 60 fps, 3 ms mostly failed, 8 ms failed while the stick moved, and 16 ms worked every time. When the wait was too short, chat opened late, the text reached the car, and the next press typed into the box left open (`tglhf`, `yGo for it!`). |
| Pause between batches | 0 ms lost the start of the second batch at both frame rates. 4 ms worked at 60 fps but sometimes dropped a letter at ~900 fps with the stick moving. 10 and 20 ms were clean at both. |
| The stick and the caret | Batches without End came out in scrambled order while the stick moved. Batches with End first were clean. |
| Stutter | None at either frame rate. |
| Fast typing, keys held at once | 21 keys down at once typed correctly. Injected keys aren't limited the way a keyboard's rollover is. |
| Fast typing, back-to-back repeats | `GG go!` once came out `G go!`, and `Nooo, sooo good!` came out `Noo, soo god!` and other variants. Releasing the key between back-to-back presses fixed every case (uncapped; 60 fps is still to be tested). |
| Speed | A 95-character message took 167–274 ms with a press and a release per character (204 events, 4 batches), and 124–241 ms with Fast typing (157 events, 3 batches). |
| Cost per key event | 0.3–1.7 ms inside `SendInput`. The game's own hook is the largest share, and background apps that hook the keyboard add to it. The first press of a session took 17.5 ms longer to get ready. |

## Consequences

- "GG go!" with the defaults took 38–53 ms from the hotkey message to Enter (round 8), including the 25 ms wait for chat. The controller software's own delay comes on top.
- There is no human-like timing. Windows marks every injected key as synthetic either way, which the first-run disclosure says plainly.
- The app knows only what any program can see: which program's window is in front, and its title. It can't tell whether chat opened or a message posted, so the activity log says a message was "typed", not "sent".
- Fast typing has been tested only at high frame rates; 60 fps is still to be tested. The README tells players how to turn it off.
- Characters that need AltGr or a dead key can't be typed.
- On some layouts, Caps Lock gives a key a third character: on Swiss German, the ü key types Ü. While Caps Lock is on, such a key types that character instead of the one in the message, and the app doesn't notice.
- `QuickChat.MaxMessageLength` is 250. The chat box took more than 260 characters, but where the game cuts off a posted message isn't measured yet.
- The app checks which window is in front right before each `SendInput` call, but a call of 56 events takes about 17 to 95 ms. A window that takes the front inside a call gets the rest of it, Enter included, and no allowed function closes that gap. Once the app hears of the change, it types nothing more.
- While a trigger that the message or the chat key types is held, it's no hotkey, so its repeats reach the game as ordinary key presses until it's let go. Triggers on keys that no message types, such as F13, aren't affected.
- The app warms up its typing path at startup, so the first press isn't slower than the rest.
- The time per key event depends on other apps' keyboard hooks, which the app can't control.
- A new game engine could change any of this. The probe was a throwaway tool on an unmerged branch; testing one question per key and per round, the way it did, is how to re-establish the rules.
