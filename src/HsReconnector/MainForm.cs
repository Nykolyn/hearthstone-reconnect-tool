using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using ReconnectorCore;

namespace HsReconnectorApp
{
    public partial class MainForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);
        private static readonly uint ShellRestart = RegisterWindowMessage("TaskbarCreated");

        [DllImport("user32.dll")]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint message, uint action, IntPtr changeFilter);
        private const uint MSGFLT_ALLOW = 1;

        private NotifyIcon _tray;

        // app.ico holds a simplified drawing for 16-24 px, so ask for the exact size instead of
        // letting Windows shrink the large one.
        internal static Icon AppIcon(Size size)
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico"))
                return new Icon(stream, size);
        }

        private Form _hiddenView;
        private ContextMenuStrip _hiddenMenu;
        private Form ActiveView => _hiddenView ?? (CompactActive ? (Form)_compact : this);

        private void HideToTray()
        {
            if (_tray == null || _switching || _hiddenView != null || Disposing) return;
            var view = ActiveView;
            _help?.Close();
            if (view == this) RememberExpanded();
            else _compact.Remember();
            _hiddenMenu.Items["restore"].Text = L("Restore", "Восстановить");
            _hiddenMenu.Items["updates"].Text = UiLanguage.Updates(_view.Russian);
            _hiddenMenu.Items["exit"].Text = L("Exit", "Выход");
            // Hide preserves the main HWND and both global hotkey registrations.
            _hiddenView = view;
            _autoHidden = false;
            view.Hide();
            SyncShell(this, EventArgs.Empty);
        }

        private void RestoreFromTray()
        {
            if (_switching || Disposing || IsDisposed) return;
            var view = ActiveView;
            _shownByHand = view == _compact;
            if (view.WindowState == FormWindowState.Minimized)
                view.WindowState = FormWindowState.Normal;
            if (_hiddenView != null || _autoHidden)
            {
                view.Bounds = MinimalView.Fit(view.Bounds);
                view.Show();
                _hiddenView = null;
                _autoHidden = false;
                SyncShell(this, EventArgs.Empty);
            }
            view.Activate();
        }

        private void InitializeTray()
        {
            _tray = new NotifyIcon { Text = Text, Icon = AppIcon(SystemInformation.SmallIconSize) };
            _hiddenMenu = new ContextMenuStrip();
            DarkUi.Style(_hiddenMenu);
            _hiddenMenu.Items.Add(new ToolStripMenuItem { Name = "restore" });
            _hiddenMenu.Items.Add(new ToolStripMenuItem { Name = "updates" });
            _hiddenMenu.Items.Add(new ToolStripMenuItem { Name = "exit" });
            _hiddenMenu.Opening += (s,e) => { if (_editing) e.Cancel = true; };
            _hiddenMenu.Items["restore"].Click += (s,e) => RestoreFromTray();
            _hiddenMenu.Items["updates"].Click += (s,e) => OpenUpdates();
            _hiddenMenu.Items["exit"].Click += (s,e) => Close();
            _tray.MouseClick += (s,e) =>
            {
                if (!_editing && e.Button == MouseButtons.Left) RestoreFromTray();
            };
            Resize += SyncShell;
            VisibleChanged += SyncShell;
            FormClosed += (s,e) => RemoveTray();
            Disposed += (s,e) => RemoveTray();
        }

        private void RemoveTray()
        {
            if (_tray == null) return;
            _tray.Visible = false;
            _tray.ContextMenuStrip = null;
            _tray.Dispose();
            _tray = null;
            _hiddenMenu.Dispose();
        }

        private void SyncShell(object sender, EventArgs e)
        {
            if (_tray == null || _switching || Disposing || IsDisposed) return;
            var view = ActiveView;
            if (view.IsDisposed || view.Disposing || !view.IsHandleCreated) return;
            _tray.ContextMenuStrip = _hiddenView != null ? _hiddenMenu : view.ContextMenuStrip;
            _tray.Visible = _hiddenView != null || _autoHidden || (view.Visible && !view.ShowInTaskbar);
        }

        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 1;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;   // holding the keys fires once, not repeatedly

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly Button _reconnectButton;
        private readonly Label _statusLabel;
        private readonly Timer _cooldownTimer;
        private readonly Timer _statusPollTimer;
        private bool _hotkeyRegistered;

        public MainForm()
        {
            Icon = AppIcon(SystemInformation.IconSize);
            if (!FirstInstance()) return;
            ShowInTaskbar = true;
            SuspendLayout();

            // Every size below is in 96-DPI pixels and gets scaled to the monitor's DPI. The
            // manifest declares the app DPI-aware, so Windows does not stretch it; without this,
            // text (sized in points) grows on a 150% display while the controls around it do
            // not, and the status line gets clipped.
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = "HS Reconnector";
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            DoubleBuffered = true;
            ClientSize = new Size(280, 170);
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = DarkUi.Canvas;

            _reconnectButton = new ReconnectButton
            {
                Text = "RECONNECT",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = DarkUi.Ink,
                BackColor = Color.FromArgb(46, 52, 56),
                FlatStyle = FlatStyle.Flat,
                Bounds = new Rectangle(20, 15, 240, 60),
                Cursor = Cursors.Hand
            };
            _reconnectButton.FlatAppearance.BorderColor = Color.FromArgb(255, 184, 0);
            _reconnectButton.FlatAppearance.BorderSize = 2;
            _reconnectButton.Click += (s, e) => DoReconnect();

            _statusLabel = new Label
            {
                Text = "Hearthstone: checking…",
                ForeColor = Color.Gainsboro,
                Font = new Font("Segoe UI", 9.5f),
                Bounds = new Rectangle(20, 80, 240, 36),   // two lines
                TextAlign = ContentAlignment.MiddleLeft
            };

            Controls.Add(_reconnectButton);
            Controls.Add(_statusLabel);
            InitializeTray();
            AddMinimalMode();

            _cooldownTimer = new Timer { Interval = 4000 };
            _cooldownTimer.Tick += (s, e) =>
            {
                _cooldownTimer.Stop();
                _reconnectButton.Enabled = true;
                if (ActiveControl == null) ActiveControl = _reconnectButton;
                ShowIdleCaption();
            };

            _statusPollTimer = new Timer { Interval = 2000 };
            _statusPollTimer.Tick += (s, e) => UpdateHsStatus();
            _matchTimer.Tick += (s, e) => WatchMatch();

            // Checked before the first poll: without admin rights there is nothing useful to do,
            // and polling would already start reading Hearthstone's logs and the hosts file.
            if (Reconnect.IsElevated())
            {
                _statusPollTimer.Start();
                UpdateHsStatus();
                _matchTimer.Start();
                if (_view.Options.AutoUpdate) UpdateInBackground();
            }
            else
            {
                StatusText = "Not elevated — restart as admin!";
                _statusLabel.ForeColor = Color.OrangeRed;
                _reconnectButton.Enabled = false;
            }

            ResumeLayout(false);
            PerformLayout();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (_duplicate) return;
            InitializeExpanded();
            ApplyLanguage();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!_duplicate)
            {
                // Explorer runs at a lower integrity level than this elevated window.
                if (ShellRestart != 0)
                    ChangeWindowMessageFilterEx(Handle, ShellRestart, MSGFLT_ALLOW, IntPtr.Zero);
                RegisterShortcuts();
            }
            DarkUi.Title(this);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (!_duplicate) RememberExpanded();
            if (_hotkeyRegistered)
                UnregisterHotKey(Handle, HOTKEY_ID);
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (ShellRestart != 0 && m.Msg == ShellRestart && _tray != null)
            {
                _tray.Visible = false;
                BeginInvoke((Action)(() => SyncShell(this, EventArgs.Empty)));
            }
            // The update dialog reads no keys, so the reconnect hotkey keeps working under it.
            if (m.Msg == WM_HOTKEY && _editing && !(_updating && (int)m.WParam == HOTKEY_ID)) return;
            if (m.Msg == WM_HOTKEY && _hotkeyRegistered && (int)m.WParam == HOTKEY_ID)
            {
                DoReconnect();
                return;
            }
            if (m.Msg == WM_HOTKEY && _modeRegistered && (int)m.WParam == ModeHotkey)
            {
                SwitchMode(ActiveView == this);
                return;
            }
            if (!_duplicate && ExpandedMessage(ref m)) return;
            base.WndProc(ref m);
        }

        private void UpdateHsStatus()
        {
            WatchGame();
            if (_gamePids.Length > 0)
            {
                // Keep the game-server address cached in the background so pressing the button
                // (or the hotkey mid-combat) costs no disk I/O before the disconnect. This also
                // primes the reverse-DNS entry that keeps Hearthstone from stalling ~15s on
                // connect (see ReverseDnsPrimer).
                GameServerLocator.BeginRefresh();

                if (ReverseDnsPrimer.LastError != null)
                {
                    StatusText = "hosts write blocked — 15s stall stays";
                    _statusLabel.ForeColor = Color.OrangeRed;
                }
                else if (NeedsLogs && LogsMissing)
                {
                    const string restart = "Restart Hearthstone to enable match tracking";
                    StatusText = restart;
                    _statusLabel.ForeColor = DarkUi.Gold;
                    // Minimal mode has no status line.
                    if (!_restartAsked && _tray?.Visible == true)
                    {
                        _restartAsked = true;
                        ShowBalloon(UiLanguage.Display(restart, _view.Russian));
                    }
                }
                else if (ReverseDnsPrimer.LastPrimedRange != null)
                {
                    StatusText = "Ready — DNS primed " + ReverseDnsPrimer.LastPrimedRange;
                    _statusLabel.ForeColor = Color.LightGreen;
                }
                else
                {
                    StatusText = "Hearthstone: running";
                    _statusLabel.ForeColor = Color.LightGreen;
                }
            }
            else
            {
                StatusText = "Hearthstone: not running";
                _statusLabel.ForeColor = Color.White;
            }
        }

        private async void DoReconnect()
        {
            if (!_reconnectButton.Enabled)
                return;

            _reconnectedAt = DateTime.Now;
            // Avoid moving keyboard focus to the next button during cooldown.
            if (ActiveControl == _reconnectButton) ActiveControl = null;
            _reconnectButton.Enabled = false;
            CaptionText = "WORKING…";

            // async void: an exception escaping here would take the whole app down, so a failure
            // (e.g. the TCP API could not be loaded) is shown on the button instead.
            ReconnectResult result;
            try
            {
                result = await Task.Run(() =>
                {
                    string addr;
                    ushort port;
                    if (!GameServerLocator.TryGetCached(out addr, out port))
                        GameServerLocator.Scan(out addr, out port);
                    return Reconnect.Disconnect(addr, port);
                });
            }
            catch (Exception ex)
            {
                var inner = ex is TypeInitializationException && ex.InnerException != null ? ex.InnerException : ex;
                result = new ReconnectResult { Error = inner.Message };
            }
            // A fight that began while the connection was being closed is used up too.
            _reconnectedAt = DateTime.Now;

            if (!result.HearthstoneRunning)
            {
                CaptionText = "HS NOT RUNNING";
            }
            else if (result.Success)
            {
                CaptionText = "RECONNECTING…";
                StatusText = $"Closed {result.ClosedCount} — {result.Target}";
                _statusLabel.ForeColor = Color.LightGreen;
            }
            else
            {
                CaptionText = "FAILED";
                StatusText = result.Error ?? "Unknown error";
                _statusLabel.ForeColor = Color.OrangeRed;
            }

            _cooldownTimer.Start();
        }
    }
}
