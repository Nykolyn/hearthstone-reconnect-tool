using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal static class DarkUi
    {
        internal static readonly Color Canvas = Color.FromArgb(26, 26, 34);
        internal static readonly Color Surface = Color.FromArgb(39, 40, 51);
        internal static readonly Color Highlight = Color.FromArgb(56, 59, 73);
        internal static readonly Color Line = Color.FromArgb(74, 77, 94);
        internal static readonly Color Ink = Color.FromArgb(222, 226, 236);
        internal static readonly Color Gold = Color.FromArgb(255, 190, 65);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal static void Title(Form form)
        {
            if (SystemInformation.HighContrast) return;
            try
            {
                int dark = 1, caption = ColorTranslator.ToWin32(Canvas), text = ColorTranslator.ToWin32(Ink);
                DwmSetWindowAttribute(form.Handle, 20, ref dark, 4);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, 4);
                DwmSetWindowAttribute(form.Handle, 36, ref text, 4);
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        internal static Button ActionButton(string title)
        {
            var button = new Button
            {
                Text = title, BackColor = Surface, ForeColor = Ink, FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = Line;
            button.FlatAppearance.MouseOverBackColor = Highlight;
            button.FlatAppearance.MouseDownBackColor = Canvas;
            return button;
        }

        internal static ContextMenuStrip Menu(bool minimal, bool pinned, bool ru)
        {
            var menu = new ContextMenuStrip { ShowItemToolTips = false };
            Style(menu);
            menu.Items.Add(new ToolStripMenuItem(minimal ? "Expanded mode" : "Minimal mode") { Name = "mode" });
            menu.Items.Add(new ToolStripMenuItem("Always on top")
                { Name = "pin", CheckOnClick = true, Checked = pinned });
            var language = new ToolStripMenuItem("Language") { Name = "language" };
            Style(language.DropDown);
            language.DropDownItems.Add(new ToolStripMenuItem("Русский") { Name = "ru" });
            language.DropDownItems.Add(new ToolStripMenuItem("English") { Name = "en" });
            menu.Items.Add(language);
            if (minimal)
            {
                var themes = new ToolStripMenuItem("Appearance") { Name = "themes" };
                Style(themes.DropDown);
                menu.Items.Add(themes);
            }
            menu.Items.Add(new ToolStripMenuItem("Reset appearance") { Name = "reset" });
            menu.Items.Add(new ToolStripMenuItem("Settings") { Name = "settings" });
            menu.Items.Add(new ToolStripMenuItem("Instructions") { Name = "help" });
            menu.Items.Add(new ToolStripMenuItem("Minimize to tray") { Name = "hideToTray" });
            menu.Items.Add(new ToolStripMenuItem("Exit") { Name = "exit" });
            UiLanguage.TranslateMenu(menu, minimal, ru);
            return menu;
        }

        internal static void Style(ToolStripDropDown menu)
        {
            menu.BackColor = Surface;
            menu.ForeColor = Ink;
            menu.ShowItemToolTips = false;
            menu.Renderer = new MenuRenderer();
        }

        private sealed class MenuRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) =>
                e.Graphics.Clear(Surface);
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var pen = new Pen(Line))
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                using (var b = new SolidBrush(e.Item.Selected ? Highlight : Surface))
                    e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Selected ? Gold : Ink;
                base.OnRenderItemText(e);
            }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = Gold;
                base.OnRenderArrow(e);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                var r = e.ImageRectangle;
                using (var b = new SolidBrush(Gold))
                    e.Graphics.FillEllipse(b, r.X+r.Width/4, r.Y+r.Height/4, r.Width/2, r.Height/2);
            }
        }
    }

    // Keep the native disabled state during cooldown, but render its caption on dark backgrounds.
    internal sealed class ReconnectButton : Button
    {
        internal Func<bool> RightAction;
        protected override void WndProc(ref Message m)
        {
            // WM_CONTEXTMENU from a mouse, not Shift+F10 or the keyboard menu key.
            if (m.Msg == 0x007B && m.LParam != (IntPtr)(-1) && RightAction?.Invoke() == true) return;
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled || SystemInformation.HighContrast) { base.OnPaint(e); return; }
            e.Graphics.Clear(BackColor);
            int w = FlatAppearance.BorderSize;
            Color edge = FlatAppearance.BorderColor;
            const ButtonBorderStyle line = ButtonBorderStyle.Solid;
            ControlPaint.DrawBorder(e.Graphics, ClientRectangle,
                edge, w, line, edge, w, line, edge, w, line, edge, w, line);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    internal sealed class InstructionsForm : Form
    {
        internal InstructionsForm(Font font, bool reconnect, bool mode, bool ru, UserOptions options)
        {
            string T(string en, string russian) => ru ? russian : en;
            SuspendLayout();
            Text = T("Instructions", "Инструкция");
            Font = font;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = DarkUi.Canvas;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            StartPosition = FormStartPosition.Manual;
            HandleCreated += (s,e) => DarkUi.Title(this);
            var bold = new Font(font, FontStyle.Bold);
            Disposed += (s,e) => bold.Dispose();
            int top = 14;
            void Pair(string key, string action, bool primary = false, bool active = true)
            {
                int height = primary ? 36 : 26;
                Color fill = primary ? DarkUi.Highlight : BackColor;
                var left = new Label
                {
                    Text = key, UseMnemonic = false, Font = primary ? bold : font,
                    ForeColor = active ? DarkUi.Gold : Color.Salmon, BackColor = fill,
                    Bounds = new Rectangle(14, top, 260, height), TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(9,0,0,0)
                };
                var right = new Label
                {
                    Text = action, UseMnemonic = false, ForeColor = DarkUi.Ink, BackColor = fill,
                    Bounds = new Rectangle(274, top, 349, height), TextAlign = ContentAlignment.MiddleLeft
                };
                Controls.Add(left);
                Controls.Add(right);
                top += height + (primary ? 3 : 0);
            }
            string K(Command c) => options[c] == Keys.None ? T("Not set","Не назначено") : UserOptions.Name(options[c],ru);
            string WithKey(Command c, string label) => options[c] == Keys.None ||
                (c == Command.Menu && options[c] == Keys.RButton) ? label : label + " · " + K(c);
            bool remappedRight = Array.IndexOf(options.Bindings, Keys.RButton) >= 0 && options[Command.Menu] != Keys.RButton;
            Pair(WithKey(Command.Menu, remappedRight ? T("Tray menu","Меню в трее") : T("Right-click", "Правая кнопка мыши")),
                T("Switch modes, change settings or exit", "Смена режима, настройки и выход"), true);
            Pair(K(Command.Reconnect), reconnect
                ? T("Reconnect to the Hearthstone server", "Переподключиться к серверу Hearthstone")
                : T("Unavailable. Use the button or menu.", "Недоступно. Используйте кнопку или меню."), true, reconnect);
            Pair(K(Command.Switch), mode
                ? T("Switch between Expanded and Minimal", "Смена расширенного и компактного режимов")
                : T("Unavailable. Use the tray menu.", "Недоступно. Используйте меню в трее."), true, mode);
            top += 8;
            Pair(WithKey(Command.Pin, T("Always on top","Поверх всех окон")), T("Keeps the app above other windows", "Оставляет приложение поверх других окон"));
            Pair(WithKey(Command.Language, T("Language","Язык")), T("Changes the language of the entire interface", "Меняет язык всего интерфейса"));
            Pair(WithKey(Command.Theme, T("Theme","Тема")), T("Changes the look of the compact button", "Меняет оформление компактной кнопки"));
            Pair(WithKey(Command.Reset, T("Reset appearance","Сбросить оформление")), T("Restore defaults for the current view", "Вернуть исходные настройки текущего окна"));
            Pair(UserOptions.Name(options.Move) + T(" + drag"," + перетаскивание"), T("Drag from the center to move the window", "Тяните за центр, чтобы переместить окно"));
            if (options.Resize != Keys.None)
                Pair(UserOptions.Name(options.Resize) + T(" + edge drag"," + край окна"), T("Drag an edge or corner to resize", "Тяните за край или угол, чтобы изменить размер"));
            Pair(T("Mouse wheel","Колесо мыши"), T("Adjust background opacity in Minimal mode", "Прозрачность фона в компактном режиме"));
            Pair(K(Command.Exit), T("Exit while either window has focus", "Выход, когда одно из окон активно"));
            var close = DarkUi.ActionButton(T("Close","Закрыть"));
            close.Bounds = new Rectangle(518,top+9,105,30);
            close.Click += (s,e) => Close();
            Controls.Add(close);
            CancelButton = close;
            ClientSize = new Size(637, top+53);
            ResumeLayout(false);
        }
    }
}
