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

**General** has the language and what the close and minimize buttons do. Each button can also hide
the app in the tray.

**Hotkeys** changes the shortcuts. Click a shortcut and press the new keys. Press the current keys
again, or Backspace, to clear it. Esc cancels. Reconnect and mode switching work everywhere; the
others work only while the app has focus. Global hotkeys pause while you're choosing a new one and
come back when you close Settings.

You can also change the Ctrl key used for dragging. Moving always needs a key. Resizing can be
turned off by pressing its current key again.

## Tray and taskbar

Expanded mode sits on the taskbar. Minimal mode sits in the notification area next to the clock:
click its icon to bring the button forward, or right-click it for the menu.

**Minimize to tray** hides either view and keeps the hotkeys working. Click the icon to bring the
same view back, or press **Ctrl+Shift+F11** to open the other one. Restarting the app always opens
a visible window.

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
| `No game-server connection — are you in a match?` | You pressed it outside a match. Nothing was closed. |
| `hosts write blocked — 15s stall stays` | Something, usually an antivirus, blocked the hosts file change. Reconnecting still works, but takes longer. |
| `Not elevated — restart as admin!` | The app is running without administrator rights. |

An exclamation mark on **Instructions** means another program is using one of the global hotkeys.
Close that program and open **Instructions** to try again, or pick another shortcut. You can always
switch views from the right-click menu.
