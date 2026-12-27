# RL Quick Chat

[![Latest version](https://img.shields.io/github/v/release/cdrenshaw/RocketLeagueQuickChat?label=version)](https://github.com/cdrenshaw/RocketLeagueQuickChat/releases/latest)
[![CI](https://github.com/cdrenshaw/RocketLeagueQuickChat/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/cdrenshaw/RocketLeagueQuickChat/actions/workflows/ci.yml?query=branch%3Amain)
[![CodeQL](https://github.com/cdrenshaw/RocketLeagueQuickChat/actions/workflows/github-code-scanning/codeql/badge.svg?branch=main)](https://github.com/cdrenshaw/RocketLeagueQuickChat/actions/workflows/github-code-scanning/codeql)
[![License: MIT](https://img.shields.io/github/license/cdrenshaw/RocketLeagueQuickChat)](LICENSE)

Press a button on your controller, and RL Quick Chat sends one of your own messages in Rocket League.

It opens the chat you picked (All, Team or Party), types the message in a fraction of a second, and presses Enter.

It works with any controller whose software can map a button to a keyboard key. A key on your keyboard works too.

> **Status:** early versions. Please [report](https://github.com/cdrenshaw/RocketLeagueQuickChat/issues) what doesn't work.

Unofficial; not affiliated with Psyonix or Epic Games.

## Why not just use a macro?

If your controller's software can record macros, one of them can type a chat message too. RL Quick Chat does it better:

- **Many keys at once:** a macro usually presses and releases one key at a time. This app sends a whole run of key presses together, without waiting for each key to come up, and then lets go of them all. That takes fewer keystrokes and far less time.
- **Faster:** "This is Fortnite!" is sent in about 0.05 seconds. A macro recorded at normal typing speed takes two seconds or more.
- **Better with long messages:** Rocket League drops part of a long message that arrives all at once, so the app splits it into parts the game can take. Even 95 characters take less than a quarter of a second.
- **Not thrown off by your stick:** while chat is open, the left stick moves the text cursor and can scramble what a macro types. The app puts the cursor back as it goes.
- **Only in Rocket League:** in other programs, your keys work as they always did, unless you turn on **Listen in every app**.
- **Easy to change:** edit the message or pick another chat, with nothing to record again.

It's still automated typing, as a macro is, so read [Is this safe, and is it allowed?](#is-this-safe-and-is-it-allowed) first. [ADR 0005](docs/adr/0005-input-engine.md) explains how the typing works and how it was tested.

## Install

You need Windows 10 or 11 (64-bit). To use a controller button, you also need controller software that can map it to a keyboard key.

1. Download `RocketLeagueQuickChat-win-Setup.exe` from the [newest release](https://github.com/cdrenshaw/RocketLeagueQuickChat/releases) and run it. It installs the app for you alone and needs no administrator rights.
2. In your controller's software, map a button to a keyboard key. F13 to F24 are best, if it offers them.
3. In RL Quick Chat, choose **Add quick chat**, press that button, and type the message.

Closing the window leaves the app in the tray, where it keeps working while you play.

**Windows may say that it doesn't recognize the app,** because few people have downloaded it yet. Check that the publisher it shows isn't "Unknown publisher", then choose **More info → Run anyway**.

If you'd rather not install anything, there's a [portable version](#updates-portable-version-and-uninstalling).

## Is this safe, and is it allowed?

- **What it does:** it listens for the keys you choose, checks which window is in front, and types through standard Windows input.
- **What it doesn't do:** it doesn't open or read the game's process, inject code, use drivers or overlays, run as administrator, or collect data. The only network call is the update check on GitHub.
- **What the game can see:** Windows marks every key this app presses as synthetic, and the game and Easy Anti-Cheat can see that.
- **What the signature means:** it shows who published this app. It is not approval from Epic, Psyonix or Easy Anti-Cheat.
- **The rules:** Psyonix has said gameplay macros break the Code of Conduct. This app only types chat messages, but there is no official ruling on chat macros. **Use it at your own risk.**

The app says the same before you first use it. All of its code is here, and [ADR 0005](docs/adr/0005-input-engine.md) describes exactly how it types.

## Chat keys

The app opens chat with the same keys as you do. Under **Settings → Rocket League**, set them to the ones in the game's own controls:

| Chat | Key at first |
|---|---|
| All | T |
| Team | Y |
| Party | None. Party messages aren't typed until you set it. |

In the game's chat settings, Match Chat must allow at least friends and teammates.

## Typing settings

**Settings → Typing** has three settings. The defaults suit most players.

| Setting | Default | What it does |
|---|---|---|
| Wait for chat to open | 25 ms | The pause after the chat key, before the message. Raise it if a message doesn't post: chat opens empty, the text goes to your car, and your next message starts with a stray letter. |
| Pause in long messages | 10 ms | Long messages are typed in parts. This is the pause between them. Raise it if part of a long message goes missing. |
| Fast typing | On | Holds keys down until each part of the message ends, which types faster. |

**If messages come out with missing or extra letters, or you play at a low frame rate, turn Fast typing off.** Raising the two waits can help too. Lowering them below the defaults is at your own risk: messages may lose letters or reach your car instead of chat.

## Moving your quick chats

**Export…** in the ⋯ menu saves your quick chats to a file. **Import…** brings them in on another PC, or after a fresh start. Both are also under **Settings → Data**.

- **Add to yours** keeps what you have and skips what is there already. A quick chat whose key is taken comes in without one, so give it another.
- **Replace yours** deletes your quick chats first. It can't be undone, so the app offers to export them before it does.

The file holds the messages, their chats and their keys. It doesn't hold your settings or the chat keys. On a new PC, set those first, Party above all if you use it.

## Updates, portable version and uninstalling

**Updates:** the app looks for a new version on GitHub when it starts, and downloads it. It's installed when you choose **Restart to update**, or the next time the app starts. You can turn the check off under **Settings → Updates**.

**Portable version:** unpack `RocketLeagueQuickChat-win-Portable.zip` from the [newest release](https://github.com/cdrenshaw/RocketLeagueQuickChat/releases) into a folder of your own and start `RL Quick Chat.exe`. It updates itself the same way, and keeps your quick chats in `%APPDATA%\RocketLeagueQuickChat` too. To remove it, turn off **Start with Windows**, exit the app and delete the folder.

**Uninstalling:** remove the app under Windows' **Settings → Apps**. Your quick chats stay in `%APPDATA%\RocketLeagueQuickChat`; delete that folder too if you don't want them any more.

## Build from source

You need Windows 10 or 11 and the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet tool restore
dotnet build RocketLeagueQuickChat.slnx -c Release
dotnet test --solution RocketLeagueQuickChat.slnx --no-build -c Release
```

The design decisions are in [docs/adr](docs/adr/README.md), and [docs/releasing](docs/releasing/README.md) says how a release is made.

## License

[MIT](LICENSE)

## Disclaimer

RL Quick Chat is an unofficial, fan-made tool. It is not affiliated with, endorsed, sponsored or approved by Psyonix LLC or Epic Games, Inc. Rocket League, Psyonix and Epic Games are trademarks or registered trademarks of their respective owners. They are used here only to describe what this tool works with.
