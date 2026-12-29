using System;
using System.Drawing;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal static class UiLanguage
    {
        internal static string Theme(CompactForm.Skin skin, bool ru)
        {
            if (skin == CompactForm.Skin.Hearthlight) return "Hearthstone";
            if (!ru) return skin.ToString();
            switch (skin)
            {
                case CompactForm.Skin.Graphite: return "Графит";
                case CompactForm.Skin.Tavern: return "Таверна";
                case CompactForm.Skin.Arcane: return "Магия";
                default: return skin.ToString();
            }
        }

        internal static string Updates(bool ru) => ru ? "Проверить обновления" : "Check for updates";

        internal static void TranslateMenu(ContextMenuStrip menu, bool minimal, bool ru)
        {
            var items = menu.Items;
            items["mode"].Text = minimal ? (ru ? "Расширенный режим" : "Expanded mode")
                : (ru ? "Компактный режим" : "Minimal mode");
            items["auto"].Text = ru ? "Авто-реконнект" : "Auto reconnect";
            items["pin"].Text = ru ? "Поверх всех окон" : "Always on top";
            items["reset"].Text = ru ? "Сбросить оформление" : "Reset appearance";
            items["settings"].Text = ru ? "Настройки" : "Settings";
            items["help"].Text = ru ? "Инструкция" : "Instructions";
            items["updates"].Text = Updates(ru);
            items["hideToTray"].Text = ru ? "Свернуть в трей" : "Minimize to tray";
            items["exit"].Text = ru ? "Выход" : "Exit";
            var lang = (ToolStripMenuItem)items["language"];
            lang.Text = ru ? "Язык" : "Language";
            ((ToolStripMenuItem)lang.DropDownItems["ru"]).Checked = ru;
            ((ToolStripMenuItem)lang.DropDownItems["en"]).Checked = !ru;
            if (items["themes"] is ToolStripMenuItem themes)
            {
                themes.Text = ru ? "Оформление" : "Appearance";
                foreach (ToolStripMenuItem option in themes.DropDownItems)
                    option.Text = Theme((CompactForm.Skin)option.Tag, ru);
            }
        }

        internal static string Display(string text, bool ru)
        {
            if (!ru || string.IsNullOrEmpty(text)) return text;
            switch (text)
            {
                case "RECONNECT": return "ПЕРЕПОДКЛЮЧИТЬ";
                case "WORKING…": return "ПОДОЖДИТЕ…";
                case "HS NOT RUNNING": return "ИГРА НЕ ЗАПУЩЕНА";
                case "RECONNECTING…": return "ПОДКЛЮЧЕНИЕ…";
                case "FAILED": return "ОШИБКА";
                case "Hearthstone: checking…": return "Проверка Hearthstone…";
                case "Hearthstone: running": return "Hearthstone запущен";
                case "Restart Hearthstone to enable match tracking": return "Перезапустите Hearthstone для слежения за матчем";
                case "Hearthstone: not running": return "Hearthstone не запущен";
                case "Not elevated — restart as admin!":
                case "Not elevated — run as administrator": return "Запустите от администратора";
                case "hosts write blocked — 15s stall stays": return "Запись в hosts запрещена (+15 с)";
                case "No game-server connection — are you in a match?": return "Нет связи с игрой. Вы в матче?";
                case "No active connections found": return "Нет активных подключений";
                case "Access denied — run as administrator": return "Нужны права администратора";
                case "Invalid parameter": return "Неверный параметр";
                case "Not supported": return "Не поддерживается";
                case "Unknown error": return "Неизвестная ошибка";
                case "Failed to load iphlpapi.dll": return "Не удалось загрузить iphlpapi.dll";
            }
            if (text.StartsWith("Closed ", StringComparison.Ordinal))
                return text.Replace("Closed ", "Закрыто: ").Replace("game server ", "")
                    .Replace("unrecognised game connection", "игровое соединение")
                    .Replace("port ", "порт ").Replace(" connection", "");
            const string from = "AUTO FROM TURN ", left = "AUTO IN ";
            if (text.StartsWith(from, StringComparison.Ordinal)) return "АВТО С БОЯ " + text.Substring(from.Length);
            if (text.StartsWith(left, StringComparison.Ordinal))
            {
                int fights = int.Parse(text.Split(' ')[2]);   // 1 to 14
                return $"АВТО ЧЕРЕЗ {fights} {(fights == 1 ? "БОЙ" : fights < 5 ? "БОЯ" : "БОЁВ")}";
            }
            if (text.StartsWith("AUTO", StringComparison.Ordinal)) return "АВТО" + text.Substring(4);
            const string ready = "Ready — DNS primed ";
            if (text.StartsWith(ready, StringComparison.Ordinal)) return "Готово · DNS " + text.Substring(ready.Length);
            if (text.StartsWith("Error ", StringComparison.Ordinal)) return "Ошибка " + text.Substring(6);
            if (text.StartsWith("Failed to resolve ", StringComparison.Ordinal))
                return text.Replace("Failed to resolve ", "Не найдена функция ");
            return text;
        }
    }

    public partial class MainForm
    {
        private string _captionSource = "RECONNECT", _statusSource = "Hearthstone: checking…";
        private string L(string en, string ru) => _view.Russian ? ru : en;
        private string CaptionText
        {
            set { _captionSource = value; _reconnectButton.Text = UiLanguage.Display(value, _view.Russian); }
        }
        private string StatusText
        {
            set { _statusSource = value; _statusLabel.Text = UiLanguage.Display(value, _view.Russian); }
        }

        private void SetLanguage(bool ru)
        {
            if (ru == _view.Russian) return;
            bool reopen = _help != null && !_help.IsDisposed;
            _help?.Close();
            _view.Russian = ru;
            ApplyLanguage();
            _view.Save();
            if (reopen) ShowInstructions();
        }

        private void ApplyLanguage()
        {
            bool ru = _view.Russian;
            _settings.Text = L("&Settings","&Настройки");
            if (_minimize != null) _minimize.AccessibleName = L("Minimize", "Свернуть");
            if (_close != null) _close.AccessibleName = L("Close", "Закрыть");
            CaptionText = _captionSource;
            StatusText = _statusSource;
            UpdateShortcutText();
            UiLanguage.TranslateMenu(ContextMenuStrip, false, ru);
            if (_compact != null) UiLanguage.TranslateMenu(_compact.ContextMenuStrip, true, ru);
        }

        private void RefreshMenuKeys(ContextMenuStrip menu)
        {
            void Key(string name, Command action)
            {
                if (menu.Items[name] is ToolStripMenuItem item)
                    item.ShortcutKeyDisplayString = UserOptions.Name(_view.Options[action]);
            }
            Key("exit", Command.Exit);
            Key("mode", Command.Switch);
            Key("pin", Command.Pin);
            Key("reset", Command.Reset);
            Key("language", Command.Language);
            Key("themes", Command.Theme);
        }

        private void UpdateShortcutText()
        {
            bool ok = ReconnectAvailable && SwitchAvailable;
            _instructions.Text = L("&Instructions", "&Инструкция") + (ok ? "" : "   !");
            _instructions.ForeColor = ok ? DarkUi.Ink : DarkUi.Gold;
            _instructions.AccessibleDescription = ok ? L("Controls and shortcuts", "Управление и горячие клавиши") :
                L("Shortcut unavailable. Open Instructions to retry.", "Сочетание занято. Откройте инструкцию для повтора.");
        }
    }
}
