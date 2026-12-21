using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HsReconnectorApp
{
    internal enum Command
    {
        Reconnect, Switch, Exit, Menu, Pin, Language, Theme, Reset
    }

    internal sealed class UserOptions
    {
        private const string Path = @"Software\HS Reconnector\Minimal";
        internal bool CloseToTray, MinimizeToTray;
        internal Keys Move = Keys.Control, Resize = Keys.Control;
        internal readonly Keys[] Bindings = new Keys[8];
        internal Keys this[Command command] => Bindings[(int)command];

        internal UserOptions()
        {
            Bindings[0] = Keys.Control | Keys.F12;
            Bindings[1] = Keys.Control | Keys.Shift | Keys.F11;
            Bindings[2] = Keys.Control | Keys.W;
        }

        internal bool ReplacesPrimary => Array.IndexOf(Bindings, Keys.LButton) > 0;
        internal static bool Mouse(Keys k) => k == Keys.LButton || k == Keys.RButton;
        internal static bool IsGlobal(Keys k) => k != Keys.None && !Mouse(k);
        internal bool Drag(Keys held, bool center) => held != Keys.None && held == (center ? Move : Resize);

        internal static string Name(Keys keys, bool ru = false)
        {
            if (keys == Keys.LButton) return ru ? "ЛКМ" : "LMB";
            if (keys == Keys.RButton) return ru ? "ПКМ" : "RMB";
            string s = ((keys & Keys.Control) != 0 ? "Ctrl+" : "") +
                ((keys & Keys.Alt) != 0 ? "Alt+" : "") + ((keys & Keys.Shift) != 0 ? "Shift+" : "");
            Keys code = keys & Keys.KeyCode;
            if (code == Keys.None) return s.TrimEnd('+');
            int n = (int)code;
            return s + (n >= 48 && n <= 57 ? (n - 48).ToString() : code.ToString());
        }

        internal static bool ValidKey(Keys keys, bool global)
        {
            if (Mouse(keys)) return true;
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
                (int)Move + "," + (int)Resize + "," + string.Join(",", Array.ConvertAll(Bindings, k => (int)k));
        }

        internal static UserOptions Decode(string data)
        {
            var result = new UserOptions();
            if (string.IsNullOrEmpty(data) || data.Length > 200) return result;
            var parts = data.Split(',');
            // Earlier settings included extra bindings after the eight shared commands.
            if (parts.Length == 15 || parts.Length == 13) Array.Resize(ref parts,12);
            if (parts.Length != result.Bindings.Length + 4) return result;
            int[] n = new int[parts.Length];
            for (int i = 0; i < n.Length; i++)
                if (!int.TryParse(parts[i], out n[i]) || n[i] < 0 || (i < 2 && n[i] > 1)) return result;
            result.CloseToTray = n[0] == 1;
            result.MinimizeToTray = n[1] == 1;
            result.Move = (Keys)n[2];
            result.Resize = (Keys)n[3];
            for (int i = 0; i < result.Bindings.Length; i++) result.Bindings[i] = (Keys)n[i+4];
            return result.Valid() ? result : new UserOptions();
        }

        private static bool StorageError(Exception ex) => ex is System.IO.IOException ||
            ex is UnauthorizedAccessException || ex is System.Security.SecurityException;

        internal static UserOptions Load()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(Path))
                    return Decode(key?.GetValue("Options2") as string ?? key?.GetValue("Options1") as string);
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

        private bool Bind(int id, Keys k) => UserOptions.IsGlobal(k) && RegisterHotKey(Handle, id, ModifiersFor(k), (uint)(k & Keys.KeyCode));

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
                int failed = UserOptions.IsGlobal(draft.Bindings[0]) && !_hotkeyRegistered && (hadReconnect || old.Bindings[0] != draft.Bindings[0]) ? 0 :
                    UserOptions.IsGlobal(draft.Bindings[1]) && !_modeRegistered && (hadSwitch || old.Bindings[1] != draft.Bindings[1]) ? 1 : -1;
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
                    Apply, ReleaseBindings))
                    dialog.ShowDialog(ActiveView);
            }
            finally
            {
                _editing = false;
                if (!IsDisposed && !Disposing)
                {
                    RegisterShortcuts();
                    ApplyLanguage();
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

        private bool ReconnectAvailable => _hotkeyRegistered || !UserOptions.IsGlobal(_view.Options.Bindings[0]);
        private bool SwitchAvailable => _modeRegistered || !UserOptions.IsGlobal(_view.Options.Bindings[1]);

        private void PrimaryClick()
        {
            if (!LocalCommand(Keys.LButton)) DoReconnect();
        }

        private bool LocalCommand(Keys key)
        {
            if (_editing || key == Keys.None) return false;
            int index = Array.IndexOf(_view.Options.Bindings, key);
            // Let Windows place an ordinary right-click menu at the pointer.
            if (index == (int)Command.Menu && key == Keys.RButton) return false;
            if (index < 0 || (index < 2 && !UserOptions.Mouse(key))) return false;
            var view = ActiveView;
            var menu = view.ContextMenuStrip;
            switch ((Command)index)
            {
                case Command.Reconnect: DoReconnect(); break;
                case Command.Switch: SwitchMode(view == this); break;
                case Command.Exit: Close(); break;
                case Command.Menu: menu.Show(view, new System.Drawing.Point(view.Width/2,view.Height/2)); break;
                case Command.Pin: menu.Items["pin"].PerformClick(); break;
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
