# Using HS Reconnector

The app has two views. Expanded mode is the normal window with a status line. Minimal mode is a
compact button you can leave over the game. Both use the same hotkeys and the same 4-second wait
between reconnects.

The first launch opens Expanded mode, in Russian if Windows is in Russian and in English otherwise.
Later launches restore the last view and language.

## Default controls

| Control | What it does |
|---|---|
| **Ctrl+F12** | Reconnect. Works while Hearthstone has focus. |
| **Ctrl+Shift+F11** | Switch between Expanded and Minimal mode. Also works in game. |
| **Enter** or **Space** | Reconnect in Expanded mode while the button has focus. |
| **Right-click** | Open the menu: switch views, change settings, hide to tray or exit. |
| **Ctrl + drag** from the center | Move the window. |
| **Ctrl + drag** from an edge or corner | Resize the window. |
| **Mouse wheel** in Minimal mode | Change the background opacity. The frame and text stay visible. |
| **Ctrl+W** | Exit while the app has focus. |

The **Instructions** window lists the shortcuts you have now, including any you changed.

## Settings

**General** has the language, what the close and minimize buttons do, automatic updates and
**Check for updates**. Each window button can also hide the app in the tray.

**Battlegrounds** has [hiding outside a match](#hiding-outside-a-match),
[auto reconnect](#auto-reconnect) and the fight it starts from.

**Hotkeys** changes the shortcuts. Click a shortcut and press the new keys. Press the current keys
again, or Backspace, to clear it. Esc cancels. Reconnect and mode switching work everywhere; the
others work only while the app has focus. Global hotkeys pause while you're choosing a new one and
come back when you close Settings.

You can also change the Ctrl key used for dragging. Moving always needs a key. Resizing can be
turned off by pressing its current key again.

## Hiding outside a match

This is on by default. The compact button is visible only while a Battlegrounds match, solo or
Duos, is on and Hearthstone or HS Reconnector is in the foreground. It is hidden while Hearthstone
isn't running. If [match tracking](#match-tracking) isn't ready yet, the button shows whenever the
game or the app is in the foreground. The Expanded window never hides, and the hotkeys keep
working.

While the button is hidden, its icon stays in the tray. Left-click it to show the button, which
stays until it would show on its own again. The same goes for the button you get by switching to
Minimal mode yourself. Right-click the icon for the menu. The first time the button hides after the
app starts, a notification explains this.

To turn it off, choose **Settings → Battlegrounds → Compact button outside a match → Always show**.

## Auto reconnect

This is off by default and works in **solo Battlegrounds only**. Turn it on in
**Settings → Battlegrounds** or from the right-click menu. **Start from turn** appears there once it
is on and sets the turn of the first fight to skip, up to 15. The default is 6. With 0 it skips
every fight, and so it does with 1.

It reconnects once per fight: at least 2 seconds after the fight starts and once the server has
finished computing it, or after 6 seconds at the latest. It never fires more than 15 seconds after
the start. If you press the button or the hotkey during a fight, that fight is used up and auto
reconnect leaves it alone. It needs [match tracking](#match-tracking).

While it is on and a solo game can be tracked, the button shows what comes next:

| Button | Meaning |
|---|---|
| `AUTO FROM TURN 6` | No match yet. |
| `AUTO IN 5 TURNS` | Five more fights without auto reconnect, then it starts. The number drops when a fight begins. |
| `AUTO 1:23` | The estimated time to the next fight, which it will skip. |
| `AUTO` | It will skip the next fight, but there is no estimate. |

The estimate comes from typical round lengths and can be off. It doesn't decide when to reconnect.

Frequent reconnects can crash the game. Automating them may also be judged differently by Blizzard
than pressing a button by hand, so turning it on is at your own risk.

## Match tracking

Hiding and auto reconnect read Hearthstone's `Power.log`. The game writes it in full only with two
settings, which HS Reconnector adds itself. It checks them every time it starts and every time
Hearthstone starts or closes, even with both features off. Hearthstone reads them only when it
starts, so if it was already running when the app wrote them, you see
`Restart Hearthstone to enable match tracking`. Restart the game once. The message is in the
Expanded status line. While the app has a tray icon, as in Minimal mode, a notification also shows
it, once per run of the app.

Without the size limit `Power.log` can grow to 100-200 MB per session. This applies to everyone who
runs the app.

If the message stays after a restart, the app could not write the settings, usually because of an
antivirus or a read-only file. Close Hearthstone and add them by hand. With Hearthstone Deck Tracker
installed they are usually there already.

In `%LocalAppData%\Blizzard\Hearthstone\log.config`:

```ini
[Power]
LogLevel=1
FilePrinting=True
ConsolePrinting=False
ScreenPrinting=False
Verbose=True
```

In `client.config` in the Hearthstone folder:

```ini
[Log]
FileSizeLimit.Int=-1
```

The app writes `log.config` for the account it runs under. If you type another account's password
at the administrator prompt, your game doesn't read that file. The app notices this about a minute
into the first match: the compact button appears and you are asked to restart the game. Restarting
isn't enough here. Add the `[Power]` section to your own account's file by hand, then restart the
game. Until then auto reconnect never fires.

To undo the settings, close HS Reconnector first, or it writes them back. Then delete the `[Power]`
section from `log.config`, unless Deck Tracker or another tool needs it, and the
`FileSizeLimit.Int=-1` line from `client.config`. The app keeps no copy of earlier values. The next
time you start HS Reconnector, it adds them again.

## Updates

Automatic updates are on by default. When the app starts, it checks GitHub for a newer release,
downloads it in the background and checks its SHA-256. The new version starts the next time you
open the app. Until then the Expanded title bar shows both versions.

To update right away, choose **Check for updates** in the right-click menu, the tray menu of a
hidden app or **Settings → General**. **Download and install** installs the new version and
restarts the app at once. If it has already been downloaded, the button is **Restart now**. Changes
in Settings that you haven't saved are lost, so save them first. If you close the dialog during the
download, the new version starts next time.

The check and the download are ordinary HTTPS requests to GitHub with the header
`User-Agent: HsReconnector`. GitHub sees your IP address. To stop the automatic check, choose
**Settings → General → Automatic updates → Off** and save.

The previous version stays next to the app as `HsReconnector.exe.old` until the next start. If a
power cut interrupts an update and `HsReconnector.exe` is missing, rename that file back.
[SECURITY.md](../SECURITY.md#updates) says what the SHA-256 check does and doesn't protect against.

v1.1.0 can't update itself, so download the next version by hand once.

## Tray and taskbar

Expanded mode sits on the taskbar. Minimal mode sits in the notification area next to the clock:
click its icon to bring the button forward, or right-click it for the menu. It can also
[hide outside a match](#hiding-outside-a-match).

**Minimize to tray** hides either view and keeps the hotkeys working. Click the icon to bring the
same view back, or press **Ctrl+Shift+F11** to open the other one. Restarting the app opens the view
you used last. The compact button may then [hide outside a match](#hiding-outside-a-match); its icon
stays in the tray.

## Appearance

In Minimal mode, right-click and open **Appearance** to pick a theme: Hearthstone, Graphite, Tavern
or Arcane.

**Always on top** applies to both views and is turned on at every launch. Each view remembers its own
size and position. **Reset appearance** restores them for the view you're in, and in Minimal mode it
also brings back the Hearthstone theme and 95% opacity.

## Status messages

| Status | Meaning |
|---|---|
| `Hearthstone: not running` | Start the game. |
| `Hearthstone: running` or `Ready — DNS primed x.x.x.x/22` | Ready. The second one means the 15-second fix is active for your server range. |
| `Closed 1 — game server x.x.x.x:3724` | The reconnect has started. |
| `Restart Hearthstone to enable match tracking` | See [match tracking](#match-tracking). |
| `No game-server connection — are you in a match?` | You pressed it outside a match. Nothing was closed. |
| `hosts write blocked — 15s stall stays` | Something, usually an antivirus, blocked the hosts file change. Reconnecting still works, but takes longer. |
| `Not elevated — restart as admin!` | The app is running without administrator rights. |

An exclamation mark on **Instructions** means another program is using one of the global hotkeys.
Close that program and open **Instructions** to try again, or pick another shortcut. You can always
switch views from the right-click menu.
