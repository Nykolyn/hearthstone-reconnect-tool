# Security

HS Reconnector runs **as administrator**. Code with that much access should be easy to audit, so
this page lists everything it does.

## What the app does with administrator rights

| Action | Scope |
|---|---|
| Closes a TCP connection (`SetTcpEntry`, `DELETE_TCB`) | Only connections owned by `Hearthstone.exe`, and never Battle.net (1119) or web ports (443/80). |
| Edits the hosts file | Only inside its own `# BEGIN HsReconnector` / `# END HsReconnector` block. Entries are stub names under the reserved `.invalid` TLD for public game-server ranges, at most four /22 ranges. The original file is backed up once to `hosts.hsreconnector.bak`. |
| Runs `ipconfig /flushdns` | Started by its full System32 path, right after a hosts change. |
| Writes Hearthstone's `log.config` | `%LocalAppData%\Blizzard\Hearthstone\log.config`: five values in the `[Power]` section. Other lines are kept. |
| Writes Hearthstone's `client.config` | In the Hearthstone folder: `FileSizeLimit.Int=-1` in the `[Log]` section. Other lines are kept. |
| Replaces its own exe | When it installs an [update](#updates). |
| Starts the new exe | After an update you install by hand. The new process is also elevated. |

The two Hearthstone files are checked when the app starts and each time Hearthstone starts or
closes, and rewritten if a value differs, whether or not auto reconnect or hiding is on. Nothing is
written if the Hearthstone folder can't be found. A file over 1 MB is left alone. A change is
written to a `.tmp` file next to the original and then swapped in.

## What it reads

- The tail of Hearthstone's `GameNetLogger.log` / `Hearthstone.log`, to find the game-server
  address. Parsed as untrusted input.
- `Power.log` and `GameNetLogger.log` of the newest log session, to follow the match, while the
  game runs and auto reconnect or hiding is on. Parsed as untrusted input.
- `log.config` and `client.config`, to see whether the log settings are there.
- The hosts file, to keep its own block and leave the rest unchanged.
- The Hearthstone install location, from the running process or the uninstall registry key.
- Which process owns the foreground window, to decide whether to show the compact button.
- The list of TCP connections, filtered to Hearthstone's own.

## Updates

On by default. At launch the app asks
`https://api.github.com/repos/Nykolyn/hearthstone-reconnect-tool/releases/latest` for the newest
release. If it is newer, the app downloads `HsReconnector.exe` from that release on `github.com`,
which redirects to GitHub's file servers. These are ordinary HTTPS requests with the header
`User-Agent: HsReconnector`. The app adds nothing about you or your PC, but GitHub sees your IP
address.

The download is installed only if its SHA-256 matches the digest GitHub publishes for that file.
The app writes it to `HsReconnector.exe.new`, renames the running exe to `HsReconnector.exe.old`
and puts the new one in its place. The `.old` file is deleted at the next start. If a power cut
interrupts this and `HsReconnector.exe` is missing, rename `HsReconnector.exe.old` back.

The SHA-256 check catches a damaged or swapped download. It does **not** protect against a
compromised GitHub account: whoever controls the releases could publish a malicious update, and it
would reach everyone with automatic updates on. You can still [verify](#verifying-a-release) the
exe by hand.

To turn automatic updates off, choose **Settings → General → Automatic updates → Off** and save.
**Check for updates** still works when you use it.

## Where settings are stored

The app reads and writes window preferences, language, shortcuts and options under
`HKCU\Software\HS Reconnector\Minimal` in the current user's registry.

## What it never does

- No telemetry. No network requests other than the [update](#updates) check and download.
- No file writes other than the hosts file and its one-time backup, the two Hearthstone settings
  files and its own exe, with the temporary files described above.
- No access to Battle.net credentials or game memory.
- No DLL search outside System32 once `Main` starts (`SetDefaultDllDirectories`).

## Where to keep the exe

Like any program that runs elevated, the exe is only as safe as the folder it sits in. Windows
loads a few DLLs during process start-up, before any of the app's code runs. If a malicious DLL
with the right name sits next to the exe, as can happen in a *Downloads* folder, it would run
with administrator rights. Keep `HsReconnector.exe` in a folder only administrators can write to,
for example `C:\Program Files\HS Reconnector\`.

This matters more now that the app can restart itself after an update. Before the restart it checks
the new exe against the published SHA-256, but not the files next to it. A planted
`HsReconnector.exe.config` or DLL is not covered by that check.

## Verifying a release

Each release is built by GitHub Actions from the tagged commit. Compilation is deterministic
(`Deterministic` + `PathMap`), so the exe carries no machine-specific paths. Reproducing it byte
for byte also requires the same .NET SDK version as the CI run, which is shown in the workflow log.

- **Attestation:** `gh attestation verify HsReconnector.exe --repo Nykolyn/hearthstone-reconnect-tool`
  proves the exe was built by this repository's workflow.
- **Checksum:** compare `Get-FileHash HsReconnector.exe` with `SHA256SUMS.txt` from the same
  release.
- **Source:** build it yourself with `build.ps1`.

## Supported versions

Only the latest release gets fixes.

## Reporting a vulnerability

Please **do not** open a public issue. Use
[private vulnerability reporting](https://github.com/Nykolyn/hearthstone-reconnect-tool/security/advisories/new)
(*Security → Report a vulnerability*). Include the version, your Windows version, and steps to
reproduce. Expect an acknowledgement within a week.
