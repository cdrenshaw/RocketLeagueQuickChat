# RL Quick Chat

RL Quick Chat types your own quick chat messages into Rocket League when you press a key.

Many controllers come with software that maps a controller button to a keyboard key. Bind that key to a message in RL Quick Chat. Pressing the button while Rocket League is in front then opens the chat channel you picked (all, team or party), types the message with human-like timing, and sends it.

> **Status:** early development. There is no release yet.

Unofficial; not affiliated with Psyonix or Epic Games.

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
