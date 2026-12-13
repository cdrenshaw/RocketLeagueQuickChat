# RL Quick Chat

RL Quick Chat types your own quick chat messages into Rocket League when you press a key.

Many controllers come with software that maps a controller button to a keyboard key. Bind that key to a message in RL Quick Chat. Pressing the button while Rocket League is in front then opens the chat channel you picked (all, team or party), types the message in a fraction of a second, and sends it.

> **Status:** early development. There is no release yet.

Unofficial; not affiliated with Psyonix or Epic Games.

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

## Build from source

You need Windows 10 or 11 and the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet tool restore
dotnet build RocketLeagueQuickChat.slnx -c Release
dotnet test --solution RocketLeagueQuickChat.slnx --no-build -c Release
```

The design decisions are in [docs/adr](docs/adr/README.md).

## License

[MIT](LICENSE)

## Disclaimer

RL Quick Chat is an unofficial, fan-made tool. It is not affiliated with, endorsed, sponsored or approved by Psyonix LLC or Epic Games, Inc. Rocket League, Psyonix and Epic Games are trademarks or registered trademarks of their respective owners. They are used here only to describe what this tool works with.
