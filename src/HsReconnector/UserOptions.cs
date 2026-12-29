using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HsReconnectorApp
{
    internal enum Command
    {
        Reconnect, Switch, Exit, Pin, Language, Theme, Reset
    }

    internal sealed class UserOptions
    {
        private const string Path = @"Software\HS Reconnector\Minimal";
        internal bool CloseToTray, MinimizeToTray;
        internal bool HideOutside = true, Auto, AutoUpdate = true;
        internal int AutoFrom = 6;   // 0 and 1 both mean every fight
        internal Keys Move = Keys.Control, Resize = Keys.Control;
        internal const int MaxFrom = 15;
        internal readonly Keys[] Bindings = new Keys[7];
        internal Keys this[Command command] => Bindings[(int)command];

        internal UserOptions()
        {
            Bindings[0] = Keys.Control | Keys.F12;
            Bindings[1] = Keys.Control | Keys.Shift | Keys.F11;
            Bindings[2] = Keys.Control | Keys.W;
        }

        internal bool Drag(Keys held, bool center) => held != Keys.None && held == (center ? Move : Resize);

        internal static string Name(Keys keys)
        {
            string s = ((keys & Keys.Control) != 0 ? "Ctrl+" : "") +
                ((keys & Keys.Alt) != 0 ? "Alt+" : "") + ((keys & Keys.Shift) != 0 ? "Shift+" : "");
            Keys code = keys & Keys.KeyCode;
            if (code == Keys.None) return s.TrimEnd('+');
            int n = (int)code;
            return s + (n >= 48 && n <= 57 ? (n - 48).ToString() : code.ToString());
        }

        internal static bool ValidKey(Keys keys, bool global)
        {
            int k = (int)(keys & Keys.KeyCode);
            if ((keys & ~(Keys.Control | Keys.Alt | Keys.Shift | Keys.KeyCode)) != 0) return false;
            if (keys == (Keys.Alt | Keys.F4) || keys == (Keys.Control | Keys.Alt | Keys.Delete)) return false;
            bool function = k >= 112 && k <= 135;
            if (global && !function && (keys & (Keys.Control | Keys.Alt)) == 0) return false;
            return function || (k >= 48 && k <= 57) || (k >= 65 && k <= 90) ||
                (k >= 96 && k <= 111) || (k >= 33 && k <= 40) || k == 45 || k == 46 ||
                (k >= 186 && k <= 192) || (k >= 219 && k <= 222);
        }

        internal static bool Modifier(Keys value) =>
            value == Keys.Control || value == Keys.Shift || value == Keys.Alt;

        internal bool Valid()
        {
            if (!Modifier(Move) || (Resize != Keys.None && !Modifier(Resize))) return false;
            for (int i = 0; i < Bindings.Length; i++)
            {
                if (Bindings[i] == Keys.None) continue;
                if (!ValidKey(Bindings[i], i < 2) || Array.IndexOf(Bindings, Bindings[i]) != i) return false;
            }
            return true;
        }

        internal string Encode()
        {
            return (CloseToTray ? "1" : "0") + "," + (MinimizeToTray ? "1" : "0") + "," +
                (int)Move + "," + (int)Resize + "," + string.Join(",", Array.ConvertAll(Bindings, k => (int)k)) + "," +
                (HideOutside ? "1" : "0") + "," + (Auto ? "1" : "0") + "," + AutoFrom + "," + (AutoUpdate ? "1" : "0");
        }

        internal static UserOptions Decode(string data)
        {
            var result = new UserOptions();
            if (string.IsNullOrEmpty(data) || data.Length > 200) return result;
            var parts = data.Split(',');
            int old = result.Bindings.Length + 4; // as written by v1.1.0
            if (parts.Length != old && parts.Length != old + 4) return result;
            int[] n = new int[old];
            for (int i = 0; i < n.Length; i++)
                if (!int.TryParse(parts[i], out n[i]) || n[i] < 0 || (i < 2 && n[i] > 1)) return result;
            result.CloseToTray = n[0] == 1;
            result.MinimizeToTray = n[1] == 1;
            result.Move = (Keys)n[2];
            result.Resize = (Keys)n[3];
            for (int i = 0; i < result.Bindings.Length; i++) result.Bindings[i] = (Keys)n[i+4];
            if (!result.Valid()) return new UserOptions();
            // A bad value here resets only these four, not the hotkeys.
            if (parts.Length > old && Flag(parts[old], out bool hide) && Flag(parts[old+1], out bool auto) &&
                int.TryParse(parts[old+2], out int from) && from >= 0 && from <= MaxFrom && Flag(parts[old+3], out bool update))
            {
                result.HideOutside = hide;
                result.Auto = auto;
                result.AutoFrom = from;
                result.AutoUpdate = update;
            }
            return result;
        }

        private static bool Flag(string text, out bool value)
        {
            value = text == "1";
            return value || text == "0";
        }

        private static bool StorageError(Exception ex) => ex is System.IO.IOException ||
            ex is UnauthorizedAccessException || ex is System.Security.SecurityException;

        internal static UserOptions Load()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(Path))
                    return Decode(key?.GetValue("Options2") as string);
            }
            catch (Exception ex) when (StorageError(ex)) { return new UserOptions(); }
        }

        internal bool Save()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Path))
                {
                    if (key == null) return false;
                    key.SetValue("Options2", Encode());
                    return true;
                }
            }
            catch (Exception ex) when (StorageError(ex)) { return false; }
        }
    }

    public partial class MainForm
    {
        private readonly Button _settings = DarkUi.ActionButton("Settings");
        private bool _editing;
        private static uint ModifiersFor(Keys k) => MOD_NOREPEAT |
            ((k & Keys.Control) != 0 ? MOD_CONTROL : 0u) |
            ((k & Keys.Alt) != 0 ? 1u : 0u) | ((k & Keys.Shift) != 0 ? 4u : 0u);

        private bool Bind(int id, Keys k) => k != Keys.None && RegisterHotKey(Handle, id, ModifiersFor(k), (uint)(k & Keys.KeyCode));

        private void ReleaseBindings()
        {
            if (_hotkeyRegistered) UnregisterHotKey(Handle, HOTKEY_ID);
            if (_modeRegistered) UnregisterHotKey(Handle, ModeHotkey);
            _hotkeyRegistered = _modeRegistered = false;
        }

        private void OpenSettings()
        {
            if (_editing || _switching) return;
            bool reopen = _help != null && !_help.IsDisposed;
            _help?.Close();
            _editing = true;
            bool hadReconnect = _hotkeyRegistered, hadSwitch = _modeRegistered;
            var old = _view.Options;
            string Apply(UserOptions draft, bool ru)
            {
                if (!draft.Valid()) return ru ? "Проверьте сочетания клавиш." : "Check the shortcut assignments.";
                ReleaseBindings();
                _hotkeyRegistered = Bind(HOTKEY_ID, draft[Command.Reconnect]);
                _modeRegistered = Bind(ModeHotkey, draft[Command.Switch]);
                int failed = draft.Bindings[0] != Keys.None && !_hotkeyRegistered && (hadReconnect || old.Bindings[0] != draft.Bindings[0]) ? 0 :
                    draft.Bindings[1] != Keys.None && !_modeRegistered && (hadSwitch || old.Bindings[1] != draft.Bindings[1]) ? 1 : -1;
                if (failed >= 0 || !draft.Save())
                {
                    ReleaseBindings();
                    return failed >= 0 ? UserOptions.Name(draft.Bindings[failed]) +
                        (ru ? " недоступно. Выберите другое сочетание." : " unavailable. Choose another shortcut.") :
                        (ru ? "Не удалось сохранить настройки." : "Could not save settings.");
                }
                _view.Options = draft;
                _view.Russian = ru;
                _view.Save();
                return null;
            }
            try
            {
                using (var dialog = new SettingsForm(_guideFont ?? _settings.Font, old, _view.Russian,
                    Apply, ReleaseBindings, UpdateInstalled))
                    dialog.ShowDialog(ActiveView);
            }
            finally
            {
                _editing = false;
                if (_tray != null)   // null once the app is closing, e.g. to restart after an update
                {
                    RegisterShortcuts();
                    ApplyLanguage();
                    if (Visible) FocusReconnect();
                    if (reopen) ShowInstructions();
                }
            }
        }

        private void MinimizeWindow()
        {
            if (_view.Options.MinimizeToTray) HideToTray();
            else WindowState = FormWindowState.Minimized;
        }

        private void CaptionClose()
        {
            if (_view.Options.CloseToTray) HideToTray();
            else Close();
        }

        private bool ReconnectAvailable => _hotkeyRegistered || _view.Options[Command.Reconnect] == Keys.None;
        private bool SwitchAvailable => _modeRegistered || _view.Options[Command.Switch] == Keys.None;

        private bool LocalCommand(Keys key)
        {
            if (_editing || key == Keys.None) return false;
            int index = Array.IndexOf(_view.Options.Bindings, key);
            if (index < 2) return false; // Reconnect and Switch use WM_HOTKEY.
            switch ((Command)index)
            {
                case Command.Exit: Close(); break;
                case Command.Pin: ActiveView.ContextMenuStrip.Items["pin"].PerformClick(); break;
                case Command.Language: SetLanguage(!_view.Russian); break;
                case Command.Reset: ResetAppearance(); break;
                case Command.Theme:
                    _view.Theme = (_view.Theme+1)%4;
                    _compact?.SelectSkin((CompactForm.Skin)_view.Theme);
                    _view.Save();
                    break;
            }
            return true;
        }
    }
}
