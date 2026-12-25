using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal sealed partial class CompactForm
    {
        // A binary window region cuts off antialiased corners. Present a premultiplied
        // surface instead. The window itself always stays at full opacity.
        private const int WS_EX_LAYERED = 0x80000;
        private bool _basic, _drawing;
        private IntPtr _dc, _dib, _previous;
        private Bitmap _frame;

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public uint Size;
            public int Width, Height;
            public ushort Planes, Bits;
            public uint Compression, Bytes;
            public int Xppm, Yppm;
            public uint Used, Important;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct Blend { public byte Op, Flags, Alpha, Format; }

        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref Header info,
            uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd,
            IntPtr destination, IntPtr position, ref Size size, IntPtr source, ref Point origin,
            uint key, ref Blend blend, uint flags);

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (!_basic) cp.ExStyle |= WS_EX_LAYERED;
                return cp;
            }
        }

        private void ReleaseSurface()
        {
            _frame?.Dispose();
            _frame = null;
            if (_previous != IntPtr.Zero && _previous != new IntPtr(-1)) SelectObject(_dc, _previous);
            if (_dc != IntPtr.Zero) DeleteDC(_dc);
            if (_dib != IntPtr.Zero) DeleteObject(_dib);
            _previous = _dc = _dib = IntPtr.Zero;
        }

        private bool Allocate(Size size)
        {
            if (_frame != null && _frame.Size == size) return true;
            ReleaseSurface();
            if ((long)size.Width * size.Height > 16777216) return false;
            _dc = CreateCompatibleDC(IntPtr.Zero);
            if (_dc == IntPtr.Zero) return false;
            var info = new Header { Size = (uint)Marshal.SizeOf(typeof(Header)),
                Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32 };
            _dib = CreateDIBSection(_dc, ref info, 0, out var bits, IntPtr.Zero, 0);
            if (_dib == IntPtr.Zero || bits == IntPtr.Zero) return false;
            _previous = SelectObject(_dc, _dib);
            if (_previous == IntPtr.Zero || _previous == new IntPtr(-1)) return false;
            _frame = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, bits);
            return true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RedrawButton();
        }

        private bool Present(Size size)
        {
            if (!Allocate(size)) return false;
            using (var g = Graphics.FromImage(_frame))
            {
                g.Clear(Color.Transparent);
                if ((long)size.Width * size.Height <= 180000)
                {
                    using (var hi = new Bitmap(size.Width * 2, size.Height * 2, PixelFormat.Format32bppPArgb))
                    {
                        using (var canvas = Graphics.FromImage(hi))
                        {
                            canvas.ScaleTransform(2, 2);
                            PaintButton(canvas, size);
                        }
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(hi, new Rectangle(Point.Empty, size), 0, 0, hi.Width, hi.Height, GraphicsUnit.Pixel);
                    }
                }
                else PaintButton(g, size);
            }
            var origin = Point.Empty;
            var blend = new Blend { Alpha = 255, Format = 1 };
            return UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, _dc, ref origin, 0, ref blend, 2);
        }

        private void RedrawButton()
        {
            if (_drawing || !IsHandleCreated || !Visible || Disposing || IsDisposed ||
                WindowState == FormWindowState.Minimized || ClientSize.Width < 16 || ClientSize.Height < 16) return;
            if (_basic) { Invalidate(); return; }
            _drawing = true;
            try
            {
                try { if (Present(ClientSize)) return; }
                catch (Exception ex) when (ex is ExternalException || ex is ArgumentException ||
                    ex is OutOfMemoryException || ex is EntryPointNotFoundException) { }
                ReleaseSurface();
                _basic = true;
                RecreateHandle();
                UpdateBasicOutline();
                Invalidate();
            }
            finally { _drawing = false; }
        }

        // Conventional painting has no per-pixel alpha. Keep the outside corners
        // clear even when a large DIB cannot be allocated.
        private void UpdateBasicOutline()
        {
            if (!_basic || ClientSize.Width < 16 || ClientSize.Height < 16) return;
            float w = ClientSize.Width, h = ClientSize.Height;
            float u = Math.Min(w / 210f, h / 56f);
            float a = (_skin == Skin.Arcane ? .5f : .4f) * u;
            float r = (_skin == Skin.Graphite ? 9 : _skin == Skin.Tavern ? 10 :
                _skin == Skin.Arcane ? 11 : 14) * u;
            using (var outline = new GraphicsPath())
            {
                if (_skin == Skin.Arcane)
                {
                    float t = a + r;
                    outline.AddPolygon(new[] { new PointF(t,a), new PointF(w-t,a),
                        new PointF(w-a,t), new PointF(w-a,h-t), new PointF(w-t,h-a),
                        new PointF(t,h-a), new PointF(a,h-t), new PointF(a,t) });
                }
                else
                {
                    float d = 2*r;
                    outline.AddArc(a,a,d,d,180,90);
                    outline.AddArc(w-a-d,a,d,d,270,90);
                    outline.AddArc(w-a-d,h-a-d,d,d,0,90);
                    outline.AddArc(a,h-a-d,d,d,90,90);
                    outline.CloseFigure();
                }
                Region = new Region(outline);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!_basic) return;
            e.Graphics.Clear(Color.FromArgb(29, 30, 38));
            if (ClientSize.Width < 16 || ClientSize.Height < 16) return;
            try { PaintButton(e.Graphics, ClientSize); }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is OutOfMemoryException)
            {
                TextRenderer.DrawText(e.Graphics, _buttonText, Font, ClientRectangle, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
