# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project
uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.2.0] - 2026-12-29

### Added
- An app icon: a tavern mug whose handle is a return arrow, with a simplified version for the tray.
- Auto reconnect in solo Battlegrounds, from turn 6 by default. Off by default. Frequent
  reconnects can crash the game.
- The button shows when auto reconnect starts and the estimated time to the next fight.
- Updates from GitHub releases, verified by the SHA-256 GitHub publishes. Automatic by default, or
  by hand with **Check for updates**. v1.0.0 and v1.1.0 have no updater, so download this
  version by hand once.
- A **Battlegrounds** page in Settings.

### Changed
- The compact button now shows only during a Battlegrounds match. You can turn this off.
- The app now writes Hearthstone's log settings (`log.config`, and the log size limit in
  `client.config` in the game folder). Restart Hearthstone once for match tracking to work.
  `Power.log` can grow to 100-200 MB per session.
- The app now makes network requests to GitHub for updates. You can turn automatic updates off.

## [1.1.0] - 2026-12-26

New interface by [GlebTerehov](https://github.com/GlebTerehov) in
[#4](https://github.com/Nykolyn/hearthstone-reconnect-tool/pull/4).

### Added
- Minimal mode: a compact button with four themes, adjustable background opacity and any size.
- Ctrl+Shift+F11 to switch between the two views.
- Settings for the language, the close and minimize buttons, hotkeys and drag keys.
- English and Russian interface. The first launch follows the Windows display language.
- Hiding either view in the notification area with the hotkeys still working.
- The app remembers the last view, window positions, sizes, theme and opacity.
- An Instructions window that lists the current shortcuts.
- A message when a second copy is started.

### Changed
- Dark window with its own title bar. The version is now shown there.
- **Always on top** moved to the right-click menu, and hotkey details moved to Instructions.
- Preferences are stored in `HKEY_CURRENT_USER\Software\HS Reconnector`. Version 1.0.0 saved nothing.
- Shorter README, with the details moved to `docs/usage.md`.

## [1.0.0] - 2026-09-19

First public release.

### Added
- Always-on-top window with a **RECONNECT** button and a status line.
- **Global Ctrl+F12 hotkey** that works while Hearthstone has focus.
- **Game-server-only disconnect**: the target is read from `GameNetLogger.log`, falling back
  to port 3724. Battle.net (1119) and web ports (443/80) are never closed.
- **Automatic reverse-DNS priming** in the hosts file (/22 ranges, `.invalid` stub names). It
  removes the ~15 s stall on every reconnect and match join.
- 4-second cooldown against the double-reconnect crash.
- The version is shown in the window.
- `tools/prime-dns.ps1` to apply or remove the hosts-file fix by hand.
- `build.ps1` checks each binary for the admin manifest and embedded local paths, and can
  package a release zip with SHA-256 checksums.
- CI: every push is built, and `v*` tags publish a GitHub Release with build-provenance
  attestation.

### Security
- DLL loading is restricted to System32 from the first line of `Main`, so DLLs planted next to
  the exe (for example in *Downloads*) are not loaded with administrator rights.
- `iphlpapi.dll` and `ipconfig.exe` are loaded only by their full System32 path.
- Hosts-file priming accepts only public unicast ranges, so a tampered Hearthstone log cannot
  steer it into loopback or LAN ranges.
- Without administrator rights the app now stays idle, instead of polling once before it
  notices.
- Deterministic builds: `PathMap` and deterministic compilation keep the build machine's paths
  out of the exe.

### Fixed
- The window now scales with display DPI. At 150% scaling the text used to be clipped.
- An unexpected error during a reconnect is shown on the button instead of crashing the app.
- Holding Ctrl+F12 no longer auto-repeats.
- A disconnect could report "no active connections" when the TCP table grew between the size
  query and the read. The read is now retried.
- Process handles are released after each status poll.

[Unreleased]: https://github.com/Nykolyn/hearthstone-reconnect-tool/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/Nykolyn/hearthstone-reconnect-tool/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/Nykolyn/hearthstone-reconnect-tool/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/Nykolyn/hearthstone-reconnect-tool/releases/tag/v1.0.0
