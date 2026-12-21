using System;
using System.Drawing;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal sealed class SettingsForm : Form
    {
        private readonly UserOptions _draft;
        private readonly Button[] _values;
        private readonly Label[] _names;
        private readonly Button _general, _keys, _save, _cancel, _defaults;
        private readonly Panel _list, _choices;
        private readonly Button[] _pairs = new Button[6];
        private readonly Label[] _titles = new Label[3];
        private readonly Label _note;
        private readonly Action _release;
        private readonly int _count;
        private bool _ru, _hotkeys;
        private int _capture = -1;
        private string T(string en, string ru) => _ru ? ru : en;
        private static readonly string[] English = { "Reconnect · global", "Switch mode · global", "Exit",
            "Context menu", "Always on top", "Switch language", "Next theme", "Reset appearance" };
        private static readonly string[] Russian = { "Переподключение · глобально", "Смена режима · глобально", "Выход",
            "Контекстное меню", "Поверх всех окон", "Смена языка", "Следующая тема", "Сбросить оформление" };

        internal SettingsForm(Font font, UserOptions current, bool ru,
            Func<UserOptions,bool,string> apply, Action release)
        {
            _draft = UserOptions.Decode(current.Encode());
            _release = release;
            _ru = ru;
            _count = 8;
            _names = new Label[_count+2];
            _values = new Button[_count+2];
            SuspendLayout();
            Font = font;
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = DarkUi.Canvas;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            Shown += (s,e) => Bounds = MinimalView.Fit(Bounds);
            HandleCreated += (s,e) => DarkUi.Title(this);
            Button Add(Control parent, int x, int y, int width, Action action)
            {
                var b = DarkUi.ActionButton("");
                b.SetBounds(x,y,width,32);
                b.Click += (s,e) => action();
                parent.Controls.Add(b);
                return b;
            }
            _general = Add(this,16,14,214,() => Page(false));
            _keys = Add(this,238,14,214,() => Page(true));
            _list = new Panel { Bounds = new Rectangle(16,58,436,246), AutoScroll = true };
            Controls.Add(_list);
            _choices = new Panel { Bounds = _list.Bounds };
            Controls.Add(_choices);
            for (int i = 0; i < 3; i++)
            {
                int row = i;
                int y = i * 78;
                _titles[i] = new Label { ForeColor = DarkUi.Ink, Bounds = new Rectangle(0,y,436,23),
                    TextAlign = ContentAlignment.MiddleLeft };
                _choices.Controls.Add(_titles[i]);
                _pairs[2*i] = Add(_choices,0,y+26,214,() => SelectChoice(row,false));
                _pairs[2*i+1] = Add(_choices,222,y+26,214,() => SelectChoice(row,true));
            }
            for (int i=0; i<_values.Length; i++)
            {
                int row = i;
                _names[i] = new Label { ForeColor = DarkUi.Ink, TextAlign = ContentAlignment.MiddleLeft,
                    Bounds = new Rectangle(0,i*40,227,32) };
                _list.Controls.Add(_names[i]);
                _values[i] = Add(_list,230,i*40,181,() => Choose(row));
                _values[i].MouseUp += (s,e) =>
                {
                    if (_capture == row && e.Button == MouseButtons.Right && _values[row].ClientRectangle.Contains(e.Location))
                        Assign(Keys.RButton);
                };
            }
            _note = new Label { Bounds = new Rectangle(16,313,436,48), ForeColor = DarkUi.Ink };
            Controls.Add(_note);
            _defaults = Add(this,16,370,172,() =>
            {
                var defaults = new UserOptions();
                defaults.Bindings.CopyTo(_draft.Bindings,0);
                _draft.Move = _draft.Resize = Keys.Control;
                RefreshLabels();
            });
            _cancel = Add(this,210,370,112,() => DialogResult = DialogResult.Cancel);
            _save = Add(this,330,370,122,() =>
            {
                string error = apply(_draft,_ru);
                if (error == null) DialogResult = DialogResult.OK;
                else Error(error);
            });
            CancelButton = _cancel;
            ClientSize = new Size(468,418);
            Page(false);
            ResumeLayout(true);
        }

        private void Page(bool hotkeys)
        {
            _hotkeys = hotkeys;
            _list.AutoScrollPosition = Point.Empty;
            RefreshLabels();
        }

        private void SelectChoice(int row, bool second)
        {
            if (row == 0) _ru = second;
            if (row == 1) _draft.CloseToTray = second;
            if (row == 2) _draft.MinimizeToTray = second;
            RefreshLabels();
        }

        private static void Highlight(Button button, bool selected)
        {
            button.ForeColor = selected ? DarkUi.Gold : DarkUi.Ink;
            button.BackColor = selected ? DarkUi.Highlight : DarkUi.Surface;
            button.FlatAppearance.BorderColor = selected ? DarkUi.Gold : DarkUi.Line;
            button.AccessibleRole = AccessibleRole.PushButton;
        }

        private void Choice(int row, string label, string first, string second, bool selected)
        {
            _titles[row].Text = label;
            for (int i=0; i<2; i++)
            {
                var b = _pairs[2*row+i];
                b.Text = i == 0 ? first : second;
                bool active = selected == (i == 1);
                Highlight(b,active);
                b.AccessibleName = label + " " + b.Text + (active ? T(" selected"," выбрано") : "");
            }
        }

        private void RefreshLabels()
        {
            _capture = -1;
            Text = T("Settings","Настройки");
            _general.Text = T("General","Общие");
            _keys.Text = T("Hotkeys","Горячие клавиши");
            Highlight(_general,!_hotkeys);
            Highlight(_keys,_hotkeys);
            _list.Visible = _hotkeys;
            _choices.Visible = !_hotkeys;
            string tray = T("Minimize to tray","Свернуть в трей");
            Choice(0,T("Language","Язык"),"English","Русский",_ru);
            Choice(1,T("Close button ×","Кнопка закрытия ×"),T("Exit","Выход"),tray,_draft.CloseToTray);
            Choice(2,T("Minimize button −","Кнопка сворачивания −"),T("Taskbar","Панель задач"),tray,_draft.MinimizeToTray);
            _save.Text = T("Save","Сохранить");
            _cancel.Text = T("Cancel","Отмена");
            _defaults.Text = T("Reset hotkeys","Сбросить клавиши");
            _defaults.Visible = _hotkeys;
            _note.ForeColor = DarkUi.Ink;
            _note.Text = _hotkeys
                ? T("Repeat a binding to clear it. Esc cancels. Mouse buttons apply only to RECONNECT. Scroll for more.",
                    "Повтор снимает назначение. Esc — отмена. ЛКМ и ПКМ работают только на кнопке переподключения. Ниже есть ещё команды.")
                : T("The highlighted option is selected. Exit always closes the app.",
                    "Выбранный вариант выделен. «Выход» всегда закрывает приложение.");
            for (int i=0; i<_values.Length; i++)
            {
                Highlight(_values[i],false);
                if (i < _count)
                {
                    _names[i].Text = (_ru ? Russian : English)[i];
                    if (i < 2 && !UserOptions.IsGlobal(_draft.Bindings[i]))
                        _names[i].Text = _names[i].Text.Split('·')[0].Trim();
                    _values[i].Text = _draft.Bindings[i] == Keys.None ? T("Not set","Не назначено") :
                        UserOptions.Name(_draft.Bindings[i],_ru);
                }
                else
                {
                    _names[i].Text = i == _count ? T("Drag to move","Перемещение мышью") : T("Drag to resize","Изменение размера");
                    Keys modifier = i == _count ? _draft.Move : _draft.Resize;
                    _values[i].Text = modifier == Keys.None ? T("Not set","Не назначено") : UserOptions.Name(modifier);
                }
                _values[i].AccessibleName = _names[i].Text + " " + _values[i].Text;
            }
        }

        private void Choose(int row)
        {
            if (!_hotkeys) return;
            if (_capture == row) { Assign(Keys.LButton); return; }
            RefreshLabels();
            _release?.Invoke();
            _capture = row;
            _values[row].Text = T("Press keys…","Нажмите клавиши…");
            Highlight(_values[row],true);
            _note.Text = row < _count
                ? T("Press keys or left/right-click the highlighted button. Repeat to clear. Global shortcuts pause until Settings closes.",
                    "Нажмите клавиши или ЛКМ/ПКМ по выделенной кнопке. Повтор — сброс. Глобальные команды на паузе до закрытия настроек.")
                : T("Press Ctrl, Shift or Alt. Repeat to disable resizing. Moving always needs a modifier.",
                    "Нажмите Ctrl, Shift или Alt. Повтор отключает изменение размера. Для перемещения клавиша обязательна.");
        }

        private void Error(string text)
        {
            _note.ForeColor = Color.Salmon;
            _note.Text = text;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys data)
        {
            if (_capture < 0) return base.ProcessCmdKey(ref msg,data);
            if ((msg.LParam.ToInt64() & 0x40000000L) == 0) Assign(data);
            return true;
        }

        private void Assign(Keys data)
        {
            if (_capture < 0) return;
            Keys code = data & Keys.KeyCode;
            if (data == Keys.Escape) { RefreshLabels(); return; }
            bool clear = data == Keys.Back;
            Keys mod = code == Keys.ControlKey ? Keys.Control :
                code == Keys.ShiftKey ? Keys.Shift : code == Keys.Menu ? Keys.Alt : Keys.None;
            if (_capture >= _count)
            {
                if (!clear && mod == Keys.None)
                {
                    Error(T("Use Ctrl, Shift or Alt.", "Используйте Ctrl, Shift или Alt."));
                    return;
                }
                if (_capture == _count)
                {
                    if (!clear) _draft.Move = mod;
                }
                else _draft.Resize = clear || _draft.Resize == mod ? Keys.None : mod;
                RefreshLabels();
                return;
            }
            if (mod != Keys.None) return;
            if (clear || data == _draft.Bindings[_capture]) data = Keys.None;
            else if (!UserOptions.ValidKey(data, _capture < 2))
            {
                Error(T("Try a function key or Ctrl/Alt with a letter or digit.",
                    "Попробуйте F-клавишу или Ctrl/Alt с буквой или цифрой."));
                return;
            }
            int other = Array.IndexOf(_draft.Bindings,data);
            if (data != Keys.None && other >= 0 && other != _capture)
            {
                Error(T("Already assigned to ", "Уже назначено для команды «") +
                    (_ru ? Russian : English)[other] + T(".", "»."));
                return;
            }
            _draft.Bindings[_capture] = data;
            RefreshLabels();
        }
    }
}
