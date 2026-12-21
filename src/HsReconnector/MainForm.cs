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
        // Keep both HWNDs stable. Toggling ShowInTaskbar at runtime recreates the
        // form handle, which also owns the global shortcuts or layered surface.
        [ComImport, Guid("56FDF342-FD6D-11D0-958A-006097C9A090"),
            InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ITaskbarList
        {
            void HrInit();
            void AddTab(IntPtr window);
            void DeleteTab(IntPtr window);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);
        private static readonly uint ShellRestart = RegisterWindowMessage("TaskbarCreated");
        private NotifyIcon _tray;
        private IntPtr _taskbarWindow;
        private Form _hiddenView;
        private ContextMenuStrip _hiddenMenu;
        private Form ActiveView => _hiddenView ?? (_compact != null && _compact.Visible ? (Form)_compact : this);

        private void HideToTray()
        {
            if (_tray == null || _switching || _hiddenView != null || Disposing) return;
            var view = ActiveView;
            _help?.Close();
            if (view == this) RememberExpanded();
            else _compact.Remember();
            _hiddenMenu.Items["restore"].Text = L("Restore", "Восстановить");
            _hiddenMenu.Items["exit"].Text = L("Exit", "Выход");
            // Hide preserves the main HWND and both global hotkey registrations.
            _hiddenView = view;
            view.Hide();
            SyncShell(this, EventArgs.Empty);
        }

        private void RestoreFromTray()
        {
            if (_switching || Disposing || IsDisposed) return;
            var view = ActiveView;
            if (view.WindowState == FormWindowState.Minimized)
                view.WindowState = FormWindowState.Normal;
            if (_hiddenView != null)
            {
                view.Bounds = MinimalView.Fit(view.Bounds);
                view.Show();
                _hiddenView = null;
                SyncShell(this, EventArgs.Empty);
            }
            view.Activate();
        }

        private static bool SetTaskbarTab(IntPtr window, bool add)
        {
            ITaskbarList list = null;
            try
            {
                var clsid = new Guid("56FDF344-FD6D-11D0-958A-006097C9A090");
                list = (ITaskbarList)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid));
                list.HrInit();
                if (add) list.AddTab(window);
                else list.DeleteTab(window);
                return true;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException ||
                ex is System.Reflection.TargetInvocationException || ex is UnauthorizedAccessException)
            {
                return false;
            }
            finally { if (list != null) Marshal.ReleaseComObject(list); }
        }

        private void InitializeTray()
        {
            _tray = new NotifyIcon { Text = Text, Icon = Icon ?? SystemIcons.Application };
            _hiddenMenu = new ContextMenuStrip();
            DarkUi.Style(_hiddenMenu);
            _hiddenMenu.Items.Add(new ToolStripMenuItem { Name = "restore" });
            _hiddenMenu.Items.Add(new ToolStripMenuItem { Name = "exit" });
            _hiddenMenu.Items["restore"].Click += (s,e) => RestoreFromTray();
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
            if (_taskbarWindow != IntPtr.Zero) SetTaskbarTab(_taskbarWindow, false);
            _taskbarWindow = IntPtr.Zero;
        }

        internal static IntPtr TaskbarTarget(IntPtr handle, bool visible, FormWindowState state)
            => visible && state == FormWindowState.Minimized ? handle : IntPtr.Zero;

        internal static bool ShowTrayIcon(bool visible, bool hidden, IntPtr taskbarWindow)
            => hidden || (visible && taskbarWindow == IntPtr.Zero);

        private void SyncShell(object sender, EventArgs e)
        {
            if (_tray == null || _switching || Disposing || IsDisposed) return;
            var view = ActiveView;
            if (view.IsDisposed || view.Disposing || !view.IsHandleCreated) return;
            var target = _hiddenView != null ? IntPtr.Zero : TaskbarTarget(view.Handle, view.Visible, view.WindowState);
            if (_taskbarWindow != target)
            {
                if (_taskbarWindow != IntPtr.Zero) SetTaskbarTab(_taskbarWindow, false);
                _taskbarWindow = IntPtr.Zero;
                if (target != IntPtr.Zero && SetTaskbarTab(target, true)) _taskbarWindow = target;
            }
            // Keep a restore path in the notification area if Explorer rejects AddTab.
            _tray.ContextMenuStrip = _hiddenView != null ? _hiddenMenu : view.ContextMenuStrip;
            _tray.Visible = ShowTrayIcon(view.Visible, _hiddenView != null, _taskbarWindow);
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
            ShowInTaskbar = false;
            if (!FirstInstance()) return;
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
            _reconnectButton.Click += (s, e) => PrimaryClick();
            ((ReconnectButton)_reconnectButton).RightAction = () => LocalCommand(Keys.RButton);

            _statusLabel = new Label
            {
                Text = "Hearthstone: checking…",
                ForeColor = Color.Gainsboro,
                Font = new Font("Segoe UI", 9.5f),
                Bounds = new Rectangle(20, 85, 240, 22),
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
                CaptionText = "RECONNECT";
            };

            _statusPollTimer = new Timer { Interval = 2000 };
            _statusPollTimer.Tick += (s, e) => UpdateHsStatus();

            // Checked before the first poll: without admin rights there is nothing useful to do,
            // and polling would already start reading Hearthstone's logs and the hosts file.
            if (Reconnect.IsElevated())
            {
                _statusPollTimer.Start();
                UpdateHsStatus();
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
            if (!_duplicate) RegisterShortcuts();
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
                _taskbarWindow = IntPtr.Zero;
                BeginInvoke((Action)(() => SyncShell(this, EventArgs.Empty)));
            }
            if (m.Msg == WM_HOTKEY && _editing) return;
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
            if (Reconnect.IsHearthstoneRunning())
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
