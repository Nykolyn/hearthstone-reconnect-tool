# HS Reconnector: Hearthstone Reconnect Tool for Windows

[![Build](https://github.com/Nykolyn/hearthstone-reconnect-tool/actions/workflows/build.yml/badge.svg)](https://github.com/Nykolyn/hearthstone-reconnect-tool/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/Nykolyn/hearthstone-reconnect-tool)](https://github.com/Nykolyn/hearthstone-reconnect-tool/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Nykolyn/hearthstone-reconnect-tool/total)](https://github.com/Nykolyn/hearthstone-reconnect-tool/releases)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-blue)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

A free, open-source **Hearthstone reconnect tool** that lets you **skip Battlegrounds combat
animations**. Press one button, or **Ctrl+F12** in game, and Hearthstone reconnects to the match
you're already in. It can also reconnect by itself in every solo fight. It's a standalone app and
doesn't need Hearthstone Deck Tracker.

**[⬇ Download HsReconnector.exe](https://github.com/Nykolyn/hearthstone-reconnect-tool/releases/latest/download/HsReconnector.exe)**
(about 260 KB, nothing to install)

![HS Reconnector main window with the RECONNECT button, the status line, Settings and Instructions](docs/images/hs-reconnector.png)

## How to use it

1. [Download the exe](https://github.com/Nykolyn/hearthstone-reconnect-tool/releases/latest/download/HsReconnector.exe)
   and put it in a folder of its own. `C:\Program Files\HS Reconnector\` is the
   [safest place](SECURITY.md#where-to-keep-the-exe).
2. Run it and accept the administrator prompt. If SmartScreen says *"Windows protected your PC"*,
   click **More info → Run anyway**. The exe isn't code-signed, but you can
   [check it yourself](#is-the-download-safe).
3. Start a Battlegrounds game. When combat begins, press **RECONNECT** or **Ctrl+F12**.
   Hearthstone shows *Reconnecting…* and comes back at the end of the fight.

You need Windows 10 (1903 or newer) or Windows 11.

v1.0.0 and v1.1.0 can't update themselves, so download v1.2.0 by hand. After that the app updates
itself.

On the first start the app may ask you to restart Hearthstone, so that
[match tracking](docs/usage.md#match-tracking) can work.

## Features

- Reconnects with one click, or with a global hotkey while Hearthstone has focus.
- Can [reconnect by itself](docs/usage.md#auto-reconnect) in every solo Battlegrounds fight from
  the one you choose. Off by default.
- Shows the compact button [only during a Battlegrounds match](docs/usage.md#hiding-outside-a-match).
  On by default, and you can turn it off.
- [Updates itself](docs/usage.md#updates) from GitHub releases. You can turn that off too.
- Closes only the game-server connection. You stay logged in to Battle.net.
- Removes the [15-second wait](docs/how-it-works.md#the-15-second-reconnect-delay-reverse-dns)
  Hearthstone normally adds to every reconnect.
- Waits 4 seconds between reconnects, because reconnecting twice in a row can crash the game.
- Has a compact button with four themes, adjustable opacity and any size you like.
- Lets you change the hotkeys and hide the app in the tray.
- Speaks English and Russian. The first launch follows your Windows language.

### Compact mode

Right-click the window and choose **Minimal mode**, or press **Ctrl+Shift+F11**. Hold **Ctrl** and
drag to move the button, and use the mouse wheel to change its opacity.

![The compact RECONNECT button in four themes: Hearthstone, Graphite, Tavern and Arcane](docs/images/compact-themes.png)

### Settings

![The Battlegrounds page in Settings with auto reconnect on from turn 6](docs/images/settings-battlegrounds.png)

The [usage guide](docs/usage.md) covers every control, shortcut and status message.

## How it works

The app finds the current game server in Hearthstone's own network log and closes that one
connection. Hearthstone then rejoins the match by itself. The Battle.net connection is never
touched. To know when a match or a fight is on, it reads Hearthstone's log files.
[How it works](docs/how-it-works.md) has the technical details.

## Troubleshooting

| Problem | Fix |
|---|---|
| **Instructions** shows an exclamation mark | Another program is using one of the hotkeys. Close it, or pick another shortcut in **Settings → Hotkeys**. |
| Reconnecting takes about 15 seconds | Something blocked the change to the hosts file, usually an antivirus. Allow it, or run [`tools/prime-dns.ps1`](tools/prime-dns.ps1) as administrator. |
| The game crashes after several reconnects in one match | This is a Hearthstone bug, and frequent reconnects can trigger it. Wait a few seconds between them, or start auto reconnect from a later fight. |
| The compact button disappeared | It hides outside a Battlegrounds match. Click the tray icon, or turn this off in **Settings → Battlegrounds**. |
| `Restart Hearthstone to enable match tracking` | Restart Hearthstone. If the message stays, [add the log settings by hand](docs/usage.md#match-tracking). |
| The antivirus flags or deletes the exe | Closing connections, editing the hosts file and replacing its own exe look suspicious to it. [Verify the file](#is-the-download-safe), then add an exception. |

## Is the download safe?

The app runs as administrator, so don't take the exe on trust:

- **Check where it was built.** GitHub Actions builds every release from this source code and signs
  it. With the [GitHub CLI](https://cli.github.com/):
  ```powershell
  gh attestation verify HsReconnector.exe --repo Nykolyn/hearthstone-reconnect-tool
  ```
- **Check the hash.** Compare `Get-FileHash HsReconnector.exe` with `SHA256SUMS.txt` from the same
  release.
- **Build it yourself.** See [Building from source](#building-from-source).

The app has no telemetry. Its only network requests go to GitHub, to check for a new version and
download it. It changes these things on your PC:

- **The game connection.** It closes only the game-server connection that belongs to `Hearthstone.exe`.
- **The hosts file.** It adds one block marked `# BEGIN HsReconnector` / `# END HsReconnector` and
  backs up the original once to `hosts.hsreconnector.bak`. To undo it, run
  `tools\prime-dns.ps1 -Remove` or delete the block.
- **Hearthstone's log settings.** It turns on the game's `Power.log` in
  `%LocalAppData%\Blizzard\Hearthstone\log.config` and removes the log size limit in
  `client.config` in the Hearthstone folder. `Power.log` can then grow to 100-200 MB per session.
  [How to undo it](docs/usage.md#match-tracking).
- **Its own exe,** when it installs an update.
- **The registry.** It keeps your settings in `HKEY_CURRENT_USER\Software\HS Reconnector`.

[SECURITY.md](SECURITY.md) has the full list.

## FAQ

**Can I get banned for this?**
The app doesn't read or change game memory. It reads the game's log files and changes two of its
settings files: `log.config`, to turn on `Power.log`, and `client.config` in the Hearthstone folder,
to remove the log size limit. To reconnect it closes one network connection, much like your Wi-Fi
dropping for a moment. Forcing disconnects is still a gray area in Blizzard's Terms of Service.
Blizzard may also judge automatic reconnects differently from a button you press yourself. Use it at
your own risk.

**Why does it need administrator rights?**
Windows only lets an elevated program close another program's connection or edit the hosts file.

**Does it work alongside Hearthstone Deck Tracker?**
Yes. The two run side by side.

**What happened to the HDT plugin?**
HDT stopped supporting plugins on November 30, 2026, starting with version 1.61. The
[old plugin](https://github.com/Nykolyn/hearthstone-reconnect-hdt-plugin) is no longer maintained,
and this app replaces it.

**Is there a Mac or Linux version?**
No. The app relies on Windows-only APIs.

## What's next

HS Reconnector is the first piece of something bigger. I'm planning a full set of standalone
Hearthstone tools with its own plugin support and many more features, and none of it will depend on
HDT. There's no release date yet. To hear about it, click **Watch → Custom → Releases** at the top
of this page.

If there's a feature or a plugin you miss, [open an issue](../../issues/new) and tell me about it.

## Building from source

You need the [.NET SDK](https://dotnet.microsoft.com/download), version 8 or newer.

```powershell
git clone https://github.com/Nykolyn/hearthstone-reconnect-tool.git
cd hearthstone-reconnect-tool
powershell -ExecutionPolicy Bypass -File build.ps1
```

The exe lands in `artifacts\`. Add `-Package` to get the release zip and checksums too. The build is
deterministic, but a byte-identical exe also needs the same .NET SDK version as the release, which
is shown in the workflow log.

To publish a release, bump `<Version>` in [`Directory.Build.props`](Directory.Build.props), update
[CHANGELOG.md](CHANGELOG.md), commit, and push a tag such as `v1.2.3`. CI builds and publishes it.

## Contributing

Bug reports and pull requests are welcome. Please use the
[bug report form](../../issues/new?template=bug_report.yml) and remove personal data from logs.
Report security issues privately, as described in [SECURITY.md](SECURITY.md).

Thanks to [GlebTerehov](https://github.com/GlebTerehov) for the 1.1 interface.

[HDT-Reconnector](https://github.com/haoruan/HDT-Reconnector) and
[HsReconnectTool](https://github.com/Vaiz/HsReconnectTool) use the same `SetTcpEntry` technique.

## License

[MIT](LICENSE). Not affiliated with or endorsed by Blizzard Entertainment. Hearthstone® is a
trademark of Blizzard Entertainment, Inc.
