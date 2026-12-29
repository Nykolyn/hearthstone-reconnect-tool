using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    // Save only view preferences. Expanded and compact have independent anchors.
    internal sealed class MinimalView
    {
        private const string Key = @"Software\HS Reconnector\Minimal";
        internal Rectangle Button;
        internal Point? Expanded;
        internal Size ExpandedSize;
        internal bool Russian = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
        internal bool StartMinimal;
        internal UserOptions Options = new UserOptions();
        internal int Opacity = 95;
        internal int Theme = (int)CompactForm.Skin.Hearthlight;
        private string _last;

        internal static Rectangle Fit(Rectangle desired, Rectangle area)
        {
            int w = Math.Min(desired.Width, area.Width);
            int h = Math.Min(desired.Height, area.Height);
            return new Rectangle(Math.Max(area.Left, Math.Min(area.Right - w, desired.X)),
                Math.Max(area.Top, Math.Min(area.Bottom - h, desired.Y)), w, h);
        }

        // Reserve the bottom game toolbar only for initial placement and reset.
        // Count any taskbar already outside the working area toward that clearance.
        internal static Rectangle DefaultButton(Rectangle desired, Rectangle display, Rectangle area)
        {
            int limit = display.Bottom - (int)Math.Ceiling(display.Height * 0.053);
            if (desired.Bottom > limit) desired.Y = limit - desired.Height;
            return Fit(desired, area);
        }

        internal static Rectangle Fit(Rectangle desired) =>
            Fit(desired, Screen.FromRectangle(desired).WorkingArea);

        internal MinimalView() : this(ReadPreferences()) { Options = UserOptions.Load(); }

        private static string ReadPreferences()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key))
                    return key?.GetValue("View3") as string;
            }
            catch (Exception ex) when (Unavailable(ex)) { return null; }
        }

        private MinimalView(string value)
        {
            _last = value;
            if (_last == null || _last.Length > 150) return;
            string[] parts = _last.Split(',');
            if (parts.Length != 13) return;
            int[] v = new int[parts.Length];
            for (int i = 0; i < v.Length; i++)
                if (!int.TryParse(parts[i], out v[i]) || v[i] < -1000000 || v[i] > 1000000) return;
            if (v[2] >= 120 && v[3] >= 40 && v[2] <= 32768 && v[3] <= 32768)
                Button = Fit(new Rectangle(v[0], v[1], v[2], v[3]));
            if (v[4] >= 20 && v[4] <= 95) Opacity = v[4];
            if (v[5] >= 0 && v[5] < 4) Theme = v[5];
            if (v[6] == 1) Expanded = new Point(v[7], v[8]);
            if (v[9] > 0 && v[10] > 0 && v[9] <= 32768 && v[10] <= 32768)
                ExpandedSize = new Size(v[9], v[10]);
            StartMinimal = v[11] == 1;
            Russian = v[12] == 1;
        }

        private static bool Unavailable(Exception ex) => ex is System.IO.IOException ||
            ex is UnauthorizedAccessException || ex is System.Security.SecurityException;

        private string Encode()
        {
            var pt = Expanded.GetValueOrDefault();
            return string.Join(",", new[] { Button.X, Button.Y, Button.Width, Button.Height,
                Opacity, Theme, Expanded.HasValue ? 1 : 0, pt.X, pt.Y, ExpandedSize.Width, ExpandedSize.Height,
                StartMinimal ? 1 : 0, Russian ? 1 : 0 });
        }

        internal void Save()
        {
            string value = Encode();
            if (_last == value) return;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key))
                {
                    if (key == null) return;
                    key.SetValue("View3", value);
                    _last = value;
                }
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        }
    }

    public partial class MainForm
    {
        private readonly MinimalView _view = new MinimalView();
        private const int ModeHotkey = 2;
        private readonly Button _instructions = DarkUi.ActionButton("&Instructions");
        private bool _switching;
        private bool _duplicate;
        private System.Threading.Mutex _instance;

        // A second process can show another window while the first owns both hotkeys.
        private bool FirstInstance()
        {
            try
            {
                _instance = new System.Threading.Mutex(false, @"Local\HsReconnector.Minimal.v1", out bool created);
                if (created)
                {
                    Disposed += (s,e) => _instance.Dispose();
                    return true;
                }
                _instance.Dispose();
            }
            catch (UnauthorizedAccessException) { }
            catch (System.IO.IOException) { return true; }
            _duplicate = true;
            ShowInTaskbar = false;
            Text = "HS Reconnector";
            BackColor = DarkUi.Canvas;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ClientSize = new Size(340, 90);
            Controls.Add(new Label { Text = L("HS Reconnector is already running.\nClose the other copy before starting this one.",
                "HS Reconnector уже запущен.\nСначала закройте другое окно программы."),
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = DarkUi.Ink });
            return false;
        }

        private InstructionsForm _help;
        private CompactForm _compact;
        private bool _modeRegistered;

        private ContextMenuStrip CreateViewMenu(bool minimal)
        {
            var menu = DarkUi.Menu(minimal, TopMost, _view.Russian);
            var language = (ToolStripMenuItem)menu.Items["language"];
            language.DropDownItems["ru"].Click += (s,e) => SetLanguage(true);
            language.DropDownItems["en"].Click += (s,e) => SetLanguage(false);
            menu.Items["mode"].Click += (s,e) => SwitchMode(!minimal);
            var pin = (ToolStripMenuItem)menu.Items["pin"];
            var auto = (ToolStripMenuItem)menu.Items["auto"];
            menu.Opening += (s,e) =>
            {
                if (_editing) { e.Cancel = true; return; }
                pin.Checked = TopMost;
                auto.Checked = _view.Options.Auto;
                RefreshMenuKeys(menu);
            };
            // Read Options at click time: saving Settings replaces the object.
            auto.Click += (s,e) =>
            {
                _view.Options.Auto = !_view.Options.Auto;
                _view.Options.Save();
            };
            pin.Click += (s,e) =>
            {
                bool on = pin.Checked;
                TopMost = on;
                ((ToolStripMenuItem)ContextMenuStrip.Items["pin"]).Checked = on;
                if (_compact != null && !_compact.IsDisposed)
                {
                    _compact.TopMost = on;
                    ((ToolStripMenuItem)_compact.ContextMenuStrip.Items["pin"]).Checked = on;
                }
            };
            menu.Items["reset"].Click += (s,e) => ResetAppearance();
            menu.Items["settings"].Click += (s,e) => OpenSettings();
            menu.Items["help"].Click += (s,e) => ShowInstructions();
            menu.Items["updates"].Click += (s,e) => OpenUpdates();
            menu.Items["hideToTray"].Click += (s,e) => HideToTray();
            menu.Items["exit"].Click += (s,e) => Close();
            return menu;
        }

        private void AddMinimalMode()
        {
            var instructions = _instructions;
            instructions.Font = new Font("Segoe UI", 9f);
            instructions.Click += (s, e) => ShowInstructions();
            Controls.Add(instructions);
            _settings.Font = instructions.Font;
            _settings.Click += (s,e) => OpenSettings();
            Controls.Add(_settings);
            ContextMenuStrip = CreateViewMenu(false);
            ResizeEnd += (s,e) => RememberExpanded();
            // Align to the right edge of the original button, including at high DPI.
            Load += (s, e) =>
            {
                int gap = Math.Max(4, _reconnectButton.Width / 30);
                int top = _statusLabel.Bottom + gap;
                int height = Math.Max(instructions.PreferredSize.Height, instructions.Font.Height + gap*2);
                _settings.SetBounds(_reconnectButton.Left, top, _reconnectButton.Width, height);
                instructions.SetBounds(_reconnectButton.Left, _settings.Bottom + gap, _reconnectButton.Width, height);
                ClientSize = new Size(ClientSize.Width, instructions.Bottom + gap + gap/2);
            };
            if (_view.StartMinimal)
            {
                // Prevent a flash of the expanded window during WinForms startup.
                Opacity = 0;
                Shown += (s,e) =>
                {
                    try { SwitchMode(true); }
                    finally { Opacity = 1; }
                };
            }
            HandleDestroyed += (s,e) => _modeRegistered = _hotkeyRegistered = false;
            FormClosed += (s, e) =>
            {
                if (_modeRegistered) UnregisterHotKey(Handle, ModeHotkey);
                ContextMenuStrip?.Dispose();
                _help?.Dispose();
                _compact?.Remember();
                _compact?.Dispose();
                _compact = null;
            };
        }

        private void ResetAppearance()
        {
            if (!CompactActive)
            {
                ResetExpanded();
                return;
            }
            Form owner = _compact;
            var screen = Screen.FromControl(owner);
            var area = screen.WorkingArea;
            int dpi = owner.DeviceDpi;
            _view.Button = MinimalView.DefaultButton(new Rectangle(area.Right - 24 - 375*dpi/96,
                area.Bottom - 24 - 100*dpi/96, 375*dpi/96, 100*dpi/96), screen.Bounds, area);
            _view.Theme = (int)CompactForm.Skin.Hearthlight;
            _view.Opacity = 95;
            _compact?.ResetAppearance();
            _view.Save();
        }

        private void ShowInstructions()
        {
            if (_help != null && !_help.IsDisposed) { _help.Activate(); return; }
            Form owner = CompactActive ? (Form)_compact : this;
            RegisterShortcuts();
            var help = new InstructionsForm(_guideFont ?? _instructions.Font, ReconnectAvailable, SwitchAvailable,
                _view.Russian, _view.Options);
            _help = help;
            help.FormClosed += (s,e) => _help = null;
            help.Load += (s,e) =>
            {
                var area = Screen.FromControl(owner).WorkingArea;
                var pos = new Point(owner.Left + (owner.Width - help.Width)/2,
                    owner.Top + (owner.Height - help.Height)/2);
                help.Location = MinimalView.Fit(new Rectangle(pos, help.Size), area).Location;
            };
            help.Show(owner);
        }

        private void RegisterShortcuts()
        {
            if (_editing) return;
            if (!_hotkeyRegistered) _hotkeyRegistered = Bind(HOTKEY_ID, _view.Options[Command.Reconnect]);
            if (!_modeRegistered) _modeRegistered = Bind(ModeHotkey, _view.Options[Command.Switch]);
            UpdateShortcutText();
        }

        private void SwitchMode(bool minimal)
        {
            if (_switching || Disposing || IsDisposed) return;
            _switching = true;
            try
            {
                _hiddenMenu.Close();
                SwitchWindow(minimal);
                if (Visible || (_compact != null && _compact.Visible))
                {
                    _hiddenView = null;
                    _autoHidden = false;
                    // At the start of the app the saved view opens by itself, not by hand.
                    _shownByHand = minimal && !_view.StartMinimal;
                    _view.StartMinimal = _compact != null && _compact.Visible;
                    _view.Save();
                }
            }
            finally { _switching = false; SyncShell(this, EventArgs.Empty); }
        }

        private void SwitchWindow(bool minimal)
        {
            _help?.Close();
            ContextMenuStrip.Close();
            _compact?.ContextMenuStrip.Close();
            if (minimal)
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                RememberExpanded();
                if (_compact == null)
                {
                    _compact = new CompactForm(_view, Bounds, DoReconnect, CreateViewMenu(true), LocalCommand);
                    _compact.Resize += SyncShell;
                    _compact.VisibleChanged += SyncShell;
                    _compact.FormClosed += (s, e) => { _compact = null; Close(); };
                    _statusLabel.ForeColorChanged += (s, e) => SyncMinimal();
                    _reconnectButton.TextChanged += (s, e) => SyncMinimal();
                }
                SyncMinimal();
                _compact.SelectSkin((CompactForm.Skin)_view.Theme);
                _compact.TopMost = TopMost;
                _compact.WindowState = FormWindowState.Normal;
                if (_compact.IsHandleCreated) _compact.Bounds = MinimalView.Fit(_compact.Bounds);
                Hide();
                try
                {
                    _compact.Show();
                    _compact.Activate();
                }
                finally
                {
                    if (_compact == null || !_compact.Visible)
                    {
                        Show();
                    }
                }
            }
            else
            {
                if (_compact != null) _compact.WindowState = FormWindowState.Normal;
                _compact?.Remember();
                _compact?.Hide();
                WindowState = FormWindowState.Normal;
                RestoreExpanded();
                Show();
                Activate();
            }
        }

        private void SyncMinimal()
        {
            _compact?.UpdateState(_reconnectButton.Text, _statusLabel.ForeColor);
        }
    }

    internal sealed partial class CompactForm : Form
    {
        private const int WM_NCHITTEST = 0x0084;

        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private readonly Action _reconnect;
        private readonly Func<Keys,bool> _localCommand;
        private bool _isHovered, _isPressed;
        private string _buttonText = "RECONNECT";
        private bool _alert;
        private readonly MinimalView _view;
        private readonly Rectangle _initialExpanded;
        private bool _placed;
        private int _opacityPercent;
        private int _wheelRemainder;
        private Skin _skin;
        private readonly ToolStripMenuItem _appearance;

        internal CompactForm(MinimalView view, Rectangle initialExpanded, Action reconnect, ContextMenuStrip menu, Func<Keys,bool> localCommand)
        {
            _view = view;
            _initialExpanded = initialExpanded;
            _opacityPercent = view.Opacity;
            _reconnect = reconnect;
            _localCommand = localCommand;
            SuspendLayout();
            DoubleBuffered = true;
            ResizeRedraw = true;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "HS Reconnector";
            Icon = MainForm.AppIcon(SystemInformation.IconSize);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(120, 40);
            ClientSize = new Size(375, 100);
            BackColor = Color.Black;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            ContextMenuStrip = menu;
            _appearance = (ToolStripMenuItem)menu.Items["themes"];
            foreach (Skin skin in Enum.GetValues(typeof(Skin)))
            {
                var option = new ToolStripMenuItem(UiLanguage.Theme(skin, view.Russian)) { Tag = skin };
                option.Click += (s, e) => SelectSkin((Skin)option.Tag);
                _appearance.DropDownItems.Add(option);
            }
            SelectSkin((Skin)view.Theme);
            VisibleChanged += (s, e) =>
            {
                if (Disposing || IsDisposed) return;
                _isHovered = _isPressed = false;
                RedrawButton();
            };
            ResumeLayout();
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        // Shows the button over the game without taking the focus. Show() activates a TopMost form
        // whatever ShowWithoutActivation says. WinForms updates Visible from WM_SHOWWINDOW.
        internal void ShowQuietly()
        {
            const int showNoActivate = 4;
            WindowState = FormWindowState.Normal;
            Bounds = MinimalView.Fit(Bounds);
            ShowWindow(Handle, showNoActivate);
        }

        internal void ResetAppearance()
        {
            _wheelRemainder = 0;
            _opacityPercent = _view.Opacity;
            Bounds = _view.Button;
            SelectSkin((Skin)_view.Theme);
        }

        internal void SelectSkin(Skin skin)
        {
            _skin = skin;
            _view.Theme = (int)skin;
            UpdateBasicOutline();
            if (_placed) _view.Save();
            foreach (ToolStripMenuItem item in _appearance.DropDownItems)
                item.Checked = (Skin)item.Tag == skin;
            RedrawButton();
        }

        internal void UpdateState(string text, Color color)
        {
            _buttonText = AccessibleName = text;
            _alert = color == Color.OrangeRed || text == "FAILED" || text == "ОШИБКА";
            RedrawButton();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                ReleaseSurface();
                ContextMenuStrip?.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_localCommand(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool DragHeld() => _view.Options.Drag(ModifierKeys,true) || _view.Options.Drag(ModifierKeys,false);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _isPressed = e.Button == MouseButtons.Left && !DragHeld();
            RedrawButton();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool click = _isPressed && e.Button == MouseButtons.Left && !DragHeld()
                && ClientRectangle.Contains(e.Location);
            _isPressed = false;
            RedrawButton();
            base.OnMouseUp(e);
            if (click) _reconnect();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            RedrawButton();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = _isPressed = false;
            RedrawButton();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!_placed)
            {
                var screen = Screen.FromRectangle(_initialExpanded);
                Bounds = _view.Button.IsEmpty
                    ? MinimalView.DefaultButton(new Rectangle(_initialExpanded.Right - Width,
                        _initialExpanded.Bottom - Height, Width, Height), screen.Bounds, screen.WorkingArea)
                    : MinimalView.Fit(_view.Button);
                _placed = true;
                Remember();
            }
            RedrawButton();
        }

        internal void Remember()
        {
            if (!_placed || IsDisposed || WindowState != FormWindowState.Normal) return;
            _view.Button = Bounds;
            _view.Opacity = _opacityPercent;
            _view.Save();
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (_placed && WindowState == FormWindowState.Normal)
            {
                Bounds = MinimalView.Fit(Bounds);
                Remember();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Remember();
            base.OnFormClosing(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RedrawButton();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateBasicOutline();
            RedrawButton();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_basic || !ClientRectangle.Contains(e.Location)) return;
            _wheelRemainder += e.Delta;
            int steps = _wheelRemainder / 120;
            _wheelRemainder %= 120;
            AdjustOpacity(steps);
        }

        internal void AdjustOpacity(int steps)
        {
            if (_basic || steps == 0) return;
            int next = Math.Max(20, Math.Min(95, _opacityPercent + 5 * steps));
            if (next == _opacityPercent) return;
            _opacityPercent = next;
            RedrawButton();
            Remember();
        }

        internal static int ResizeHit(Point pos, Size size, int dpi)
        {
            // Corners scale with the artwork. Transparent pixels never receive hit tests.
            // Keep a straight section on each side, even on a short, wide button.
            double scale = Math.Min(size.Width / 210.0, size.Height / 56.0);
            int edge = Math.Max((int)Math.Ceiling(0.5 * scale) + 5, 10 * dpi / 96);
            int corner = Math.Max(edge, (int)Math.Ceiling(16 * scale));
            int cx = Math.Min(size.Width / 3, Math.Max(corner, 14 * dpi / 96));
            int cy = Math.Min(size.Height / 3, Math.Max(corner, 14 * dpi / 96));
            int right = size.Width - 1 - pos.X;
            int bottom = size.Height - 1 - pos.Y;

            if (pos.Y < cy && pos.X < cx) return HTTOPLEFT;
            if (pos.Y < cy && right < cx) return HTTOPRIGHT;
            if (bottom < cy && pos.X < cx) return HTBOTTOMLEFT;
            if (bottom < cy && right < cx) return HTBOTTOMRIGHT;
            if (pos.X < Math.Min(edge, cx)) return HTLEFT;
            if (right < Math.Min(edge, cx)) return HTRIGHT;
            if (pos.Y < Math.Min(edge, cy)) return HTTOP;
            if (bottom < Math.Min(edge, cy)) return HTBOTTOM;
            return HTCAPTION;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && DragHeld())
            {
                Point pos = PointToClient(new Point(unchecked((short)m.LParam.ToInt64()), unchecked((short)(m.LParam.ToInt64() >> 16))));
                int hit = ResizeHit(pos, ClientSize, DeviceDpi);
                if (_view.Options.Drag(ModifierKeys,hit == HTCAPTION))
                {
                    m.Result = (IntPtr)hit;
                    return;
                }
            }

            base.WndProc(ref m);
        }

    }
}
