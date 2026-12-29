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
        private readonly Button _general, _battle, _keys, _save, _cancel, _defaults, _updates, _from;
        private readonly ContextMenuStrip _fights = new ContextMenuStrip();
        private readonly Panel _list, _choices;
        private readonly Button[] _pairs = new Button[8];
        private readonly Label[] _titles = new Label[4];
        private readonly Label _note;
        private readonly Action _release;
        private readonly int _count;
        private bool _ru;
        private int _page, _capture = -1; // pages: General, Battlegrounds, Hotkeys
        private string T(string en, string ru) => _ru ? ru : en;
        private static readonly string[] English = { "Reconnect · global", "Switch mode · global", "Exit",
            "Always on top", "Switch language", "Next theme", "Reset appearance" };
        private static readonly string[] Russian = { "Переподключение · глобально", "Смена режима · глобально", "Выход",
            "Поверх всех окон", "Смена языка", "Следующая тема", "Сбросить оформление" };

        internal SettingsForm(Font font, UserOptions current, bool ru,
            Func<UserOptions,bool,string> apply, Action release, Action updated)
        {
            _draft = UserOptions.Decode(current.Encode());
            _release = release;
            _ru = ru;
            _count = _draft.Bindings.Length;
            _names = new Label[_count+2];
            _values = new Button[_count+2];
            SuspendLayout();
            Font = font;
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
            _general = Add(this,16,14,140,() => Page(0));
            _battle = Add(this,164,14,140,() => Page(1));
            _keys = Add(this,312,14,140,() => Page(2));
            _list = new Panel { Bounds = new Rectangle(16,58,436,292), AutoScroll = true };
            Controls.Add(_list);
            _choices = new Panel { Bounds = _list.Bounds };
            Controls.Add(_choices);
            for (int i = 0; i < _titles.Length; i++)
            {
                int row = i;
                int y = i * 78;
                _titles[i] = new Label { ForeColor = DarkUi.Ink, Bounds = new Rectangle(0,y,436,23),
                    TextAlign = ContentAlignment.MiddleLeft };
                _choices.Controls.Add(_titles[i]);
                _pairs[2*i] = Add(_choices,0,y+26,214,() => SelectChoice(row,false));
                _pairs[2*i+1] = Add(_choices,222,y+26,214,() => SelectChoice(row,true));
            }
            // Takes the place of the third pair on the Battlegrounds page.
            _from = Add(_choices,0,182,214,ShowFights);
            _from.TextAlign = ContentAlignment.MiddleLeft;
            _from.Paint += (s,e) =>
            {
                int d = _from.Height/8, x = _from.Width-3*d, y = _from.Height/2;
                using (var ink = new SolidBrush(_from.ForeColor))
                    e.Graphics.FillPolygon(ink,new[] { new Point(x-d,y-d/2), new Point(x+d,y-d/2), new Point(x,y+d-d/2) });
            };
            DarkUi.Style(_fights);
            for (int i=0; i<=UserOptions.MaxFrom; i++)
            {
                int fight = i;
                _fights.Items.Add(new ToolStripMenuItem("",null,(s,e) => { _draft.AutoFrom = fight; RefreshLabels(); }));
            }
            Disposed += (s,e) => _fights.Dispose();
            for (int i=0; i<_values.Length; i++)
            {
                int row = i;
                _names[i] = new Label { ForeColor = DarkUi.Ink, TextAlign = ContentAlignment.MiddleLeft,
                    Bounds = new Rectangle(0,i*40,227,32) };
                _list.Controls.Add(_names[i]);
                _values[i] = Add(_list,230,i*40,181,() => Choose(row));
            }
            _note = new Label { Bounds = new Rectangle(16,359,436,48), ForeColor = DarkUi.Ink };
            Controls.Add(_note);
            _defaults = Add(this,16,416,172,() =>
            {
                var defaults = new UserOptions();
                defaults.Bindings.CopyTo(_draft.Bindings,0);
                _draft.Move = _draft.Resize = Keys.Control;
                RefreshLabels();
            });
            _updates = Add(this,16,416,172,() =>
            {
                using (var dialog = new UpdateForm(Font,_ru,updated)) dialog.ShowDialog(this);
            });
            _cancel = Add(this,210,416,112,() => DialogResult = DialogResult.Cancel);
            _save = Add(this,330,416,122,() =>
            {
                string error = apply(_draft,_ru);
                if (error == null) DialogResult = DialogResult.OK;
                else Error(error);
            });
            CancelButton = _cancel;
            ClientSize = new Size(468,464);
            Page(0);
            // Last, so the finished window is scaled once. Set earlier, labels are scaled again as they are added.
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(true);
        }

        private void Page(int page)
        {
            _page = page;
            _list.AutoScrollPosition = Point.Empty;
            RefreshLabels();
        }

        private void SelectChoice(int row, bool second)
        {
            if (_page == 0)
            {
                if (row == 0) _ru = second;
                if (row == 1) _draft.CloseToTray = second;
                if (row == 2) _draft.MinimizeToTray = second;
                if (row == 3) _draft.AutoUpdate = !second;
            }
            else
            {
                if (row == 0) _draft.HideOutside = !second;
                if (row == 1) _draft.Auto = second;
            }
            RefreshLabels();
        }

        private string Fight(int from) => from == 0 ? T("0 · every fight","0 · в каждом бою") : from.ToString();

        private void ShowFights()
        {
            for (int i=0; i<_fights.Items.Count; i++)
            {
                var item = (ToolStripMenuItem)_fights.Items[i];
                item.Text = Fight(i);
                item.Checked = i == _draft.AutoFrom;
            }
            _fights.Show(_from,0,_from.Height);
            _fights.Items[_draft.AutoFrom].Select();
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
            _battle.Text = T("Battlegrounds","Поле боя");
            _keys.Text = T("Hotkeys","Горячие клавиши");
            bool hotkeys = _page == 2;
            Highlight(_general,_page == 0);
            Highlight(_battle,_page == 1);
            Highlight(_keys,hotkeys);
            _list.Visible = hotkeys;
            _choices.Visible = !hotkeys;
            string on = T("On","Вкл."), off = T("Off","Выкл.");
            if (_page == 0)
            {
                string tray = T("Minimize to tray","Свернуть в трей");
                Choice(0,T("Language","Язык"),"English","Русский",_ru);
                Choice(1,T("Close button ×","Кнопка закрытия ×"),T("Exit","Выход"),tray,_draft.CloseToTray);
                Choice(2,T("Minimize button −","Кнопка сворачивания −"),T("Taskbar","Панель задач"),tray,_draft.MinimizeToTray);
                Choice(3,T("Automatic updates","Автообновление"),on,off,!_draft.AutoUpdate);
            }
            else if (_page == 1)
            {
                Choice(0,T("Compact button outside a match","Компактная кнопка вне матча"),
                    T("Hide","Скрывать"),T("Always show","Показывать всегда"),!_draft.HideOutside);
                Choice(1,T("Auto reconnect","Авто-реконнект"),off,on,_draft.Auto);
                _titles[2].Text = T("Start from turn","Начинать с боя");
                _from.Text = Fight(_draft.AutoFrom);
                _from.AccessibleName = _titles[2].Text + " " + _from.Text;
            }
            _from.Visible = _page == 1 && _draft.Auto;
            _titles[2].Visible = _page == 0 || _from.Visible;
            for (int i=4; i<8; i++) _pairs[i].Visible = _page == 0;
            _titles[3].Visible = _page == 0;
            _save.Text = T("Save","Сохранить");
            _cancel.Text = T("Cancel","Отмена");
            _defaults.Text = T("Reset hotkeys","Сбросить клавиши");
            _defaults.Visible = hotkeys;
            _updates.Text = UiLanguage.Updates(_ru);
            _updates.Visible = _page == 0;
            _note.ForeColor = DarkUi.Ink;
            _note.Text = hotkeys
                ? T("Repeat a binding to clear it. Esc cancels. Scroll for more.",
                    "Повтор снимает назначение. Esc — отмена. Ниже есть ещё команды.")
                : _page == 1
                ? (!_draft.Auto ? T("Auto reconnect works","Авто-реконнект работает") : _draft.AutoFrom < 2
                    ? T("Reconnects by itself in every fight,","Программа сама переподключается в каждом бою,")
                    : T($"Reconnects by itself in every fight from turn {_draft.AutoFrom} on,",
                        $"Программа сама переподключается с боя {_draft.AutoFrom} и дальше,")) +
                  T(" in solo Battlegrounds only."," только в одиночном режиме Поля боя.")
                : T("The highlighted option is selected. Exit always closes the app.",
                    "Выбранный вариант выделен. «Выход» всегда закрывает приложение.");
            for (int i=0; i<_values.Length; i++)
            {
                Highlight(_values[i],false);
                if (i < _count)
                {
                    _names[i].Text = (_ru ? Russian : English)[i];
                    if (i < 2 && _draft.Bindings[i] == Keys.None)
                        _names[i].Text = _names[i].Text.Split('·')[0].Trim();
                    _values[i].Text = _draft.Bindings[i] == Keys.None ? T("Not set","Не назначено") :
                        UserOptions.Name(_draft.Bindings[i]);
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
            if (_page != 2 || _capture == row) return;
            RefreshLabels();
            _release?.Invoke();
            _capture = row;
            _values[row].Text = T("Press keys…","Нажмите клавиши…");
            Highlight(_values[row],true);
            _note.Text = row < _count
                ? T("Press a key combination. Repeat to clear. Global shortcuts pause until Settings closes.",
                    "Нажмите сочетание клавиш. Повтор — сброс. Глобальные команды на паузе до закрытия настроек.")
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
