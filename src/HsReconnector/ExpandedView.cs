using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    public partial class MainForm : IMessageFilter
    {
        private Size _expandedBase;
        private int _captionHeight;
        private Button _minimize, _close;
        private bool _layingOut;
        private ExpandedItem[] _items;
        private Font _guideFont;

        // Always scale from the original DPI-adjusted layout, never from a previous resize.
        private sealed class ExpandedItem
        {
            internal readonly Control Control;
            internal readonly Rectangle Bounds;
            internal readonly Font Original;
            internal Font Scaled;

            internal ExpandedItem(Control control)
            {
                Control = control;
                Bounds = control.Bounds;
                Original = control.Font;
                control.AutoSize = false;
            }

            internal void Apply(float x, float y, int caption)
            {
                float scale = Math.Min(x, y);
                float points = (float)Math.Round(Original.SizeInPoints * scale * 4) / 4;
                if (points != Control.Font.SizeInPoints)
                {
                    var previous = Scaled;
                    Scaled = points == Original.SizeInPoints ? null :
                        new Font(Original.FontFamily, points, Original.Style, GraphicsUnit.Point);
                    Control.Font = Scaled ?? Original;
                    previous?.Dispose();
                }
                Control.SetBounds((int)Math.Round(Bounds.X*x), caption+(int)Math.Round(Bounds.Y*y),
                    (int)Math.Round(Bounds.Width*x), (int)Math.Round(Bounds.Height*y));
            }
        }

        private void InitializeExpanded()
        {
            _captionHeight = Math.Max(26, 30 * DeviceDpi / 96);
            _guideFont = _instructions.Font;
            _items = new ExpandedItem[Controls.Count];
            for (int i = 0; i < _items.Length; i++) _items[i] = new ExpandedItem(Controls[i]);
            _expandedBase = new Size(ClientSize.Width, ClientSize.Height + _captionHeight);
            _minimize = CaptionButton("Minimize", false);
            _close = CaptionButton("Close", true);
            _minimize.Click += (s,e) => MinimizeWindow();
            _close.Click += (s,e) => CaptionClose();
            MinimumSize = _expandedBase;
            SizeChanged += (s,e) => LayoutExpanded();
            RestoreExpanded();
            LayoutExpanded();
            FocusReconnect();
            Activated += (s,e) => FocusReconnect();
            MouseDown += FocusFromBackground;
            _statusLabel.MouseDown += FocusFromBackground;
            Application.AddMessageFilter(this);
            Disposed += (s,e) =>
            {
                Application.RemoveMessageFilter(this);
                foreach (var item in _items) item.Scaled?.Dispose();
            };
        }

        // Replace the system caption with just its existing minimize and close actions.
        private Button CaptionButton(string name, bool close)
        {
            var button = DarkUi.ActionButton("");
            button.AccessibleName = name;
            button.TabStop = false;
            button.BackColor = DarkUi.Canvas;
            button.FlatAppearance.BorderSize = 0;
            if (close) button.FlatAppearance.MouseOverBackColor = Color.FromArgb(153, 48, 57);
            button.Paint += (s,e) =>
            {
                int x = button.Width/2, y = button.Height/2, d = Math.Max(4, button.Height/6);
                using (var pen = new Pen(DarkUi.Ink, Math.Max(1f, DeviceDpi/96f)))
                {
                    if (close)
                    {
                        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        e.Graphics.DrawLine(pen,x-d,y-d,x+d,y+d);
                        e.Graphics.DrawLine(pen,x-d,y+d,x+d,y-d);
                    }
                    else e.Graphics.DrawLine(pen,x-d,y,x+d,y);
                }
            };
            Controls.Add(button);
            return button;
        }

        private static string VersionText => "  v" + Updater.Running +
            (Updater.Installed > Updater.Running ? " → v" + Updater.Installed : "");

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_close == null) return;
            int inset = _captionHeight/3;
            TextRenderer.DrawText(e.Graphics, Text + VersionText, _guideFont,
                new Rectangle(inset,0,Math.Max(1,_minimize.Left-inset),_captionHeight),
                DarkUi.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private void LayoutExpanded()
        {
            if (_layingOut || _close == null || WindowState != FormWindowState.Normal ||
                ClientSize.Height <= _captionHeight || ClientSize.Width < 1) return;
            _layingOut = true;
            SuspendLayout();
            try
            {
                int w = ClientSize.Width, h = _captionHeight, cw = h*3/2;
                _close.SetBounds(w-cw,0,cw,h);
                _minimize.SetBounds(w-2*cw,0,cw,h);
                float sx = (float)w/_expandedBase.Width;
                float sy = (float)(ClientSize.Height-h)/(_expandedBase.Height-h);
                foreach (var item in _items) item.Apply(sx,sy,h);
                _reconnectButton.FlatAppearance.BorderSize = Math.Max(2, (int)Math.Round(2*Math.Min(sx,sy)));
                Invalidate();
            }
            finally { ResumeLayout(false); _layingOut = false; }
        }

        private void RestoreExpanded()
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            var size = new Size(Math.Max(_expandedBase.Width, _view.ExpandedSize.Width),
                Math.Max(_expandedBase.Height, _view.ExpandedSize.Height));
            Point location = _view.Expanded ?? (_view.Button.IsEmpty
                ? new Point(area.Right-size.Width-20, area.Bottom-size.Height-20)
                : _view.Button.Location);
            Bounds = MinimalView.Fit(new Rectangle(location,size));
        }

        private void RememberExpanded()
        {
            if (_expandedBase.IsEmpty || WindowState != FormWindowState.Normal || IsDisposed) return;
            var bounded = MinimalView.Fit(Bounds);
            if (Visible && Bounds != bounded) Bounds = bounded;
            _view.Expanded = bounded.Location;
            _view.ExpandedSize = bounded.Size;
            _view.Save();
        }

        private void ResetExpanded()
        {
            var area = Screen.FromControl(this).WorkingArea;
            Bounds = MinimalView.Fit(new Rectangle(area.Right-_expandedBase.Width-20,
                area.Bottom-_expandedBase.Height-20,_expandedBase.Width,_expandedBase.Height), area);
            RememberExpanded();
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp);

        // Only messages belonging to this form. Intercept modified drags before a child
        // button sees mouse-down, so a drag cannot trigger a click.
        bool IMessageFilter.PreFilterMessage(ref Message m)
        {
            if (!Visible || IsDisposed || WindowState != FormWindowState.Normal) return false;
            const int mouseDown=0x201, doubleClick=0x203;
            if (m.Msg != mouseDown && m.Msg != doubleClick) return false;
            if (!_view.Options.Drag(ModifierKeys,true) && !_view.Options.Drag(ModifierKeys,false)) return false;
            var child = Control.FromHandle(m.HWnd);
            if (child == null || child.FindForm() != this) return false;
            Point screen = child.PointToScreen(new Point(unchecked((short)m.LParam.ToInt64()),
                unchecked((short)(m.LParam.ToInt64() >> 16))));
            int hit = CompactForm.ResizeHit(PointToClient(screen),ClientSize,DeviceDpi);
            if (!_view.Options.Drag(ModifierKeys,hit == 2)) return true;
            int packed = (screen.X & 0xffff) | (screen.Y << 16);
            SendMessage(Handle, 0x00A1, (IntPtr)hit, (IntPtr)packed);
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (LocalCommand(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void FocusReconnect()
        {
            ActiveControl = _reconnectButton.Enabled ? _reconnectButton : null;
        }

        private void FocusFromBackground(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                FocusReconnect();
        }

        private bool ExpandedMessage(ref Message m)
        {
            if (_captionHeight == 0) return false;
            const int WM_NCLBUTTONDOWN = 0x00A1, HTCAPTION = 2;
            if (m.Msg == WM_NCLBUTTONDOWN && m.WParam == (IntPtr)HTCAPTION)
                FocusReconnect();
            if (m.Msg == 0x00A3 || (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xfff0) == 0xf030))
            {
                m.Result = IntPtr.Zero;
                return true;
            }
            if (m.Msg != 0x0084) return false;
            Point pos = PointToClient(new Point(unchecked((short)m.LParam.ToInt64()),
                unchecked((short)(m.LParam.ToInt64() >> 16))));
            if (!ClientRectangle.Contains(pos)) return false;
            int hit = CompactForm.ResizeHit(pos,ClientSize,DeviceDpi);
            if (_view.Options.Drag(ModifierKeys,hit == 2))
                m.Result = (IntPtr)hit;
            else if (pos.Y < _captionHeight) m.Result = (IntPtr)2;
            else return false;
            return true;
        }
    }
}
