using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace HsReconnectorApp
{
    internal sealed partial class CompactForm
    {
        internal enum Skin { Graphite, Tavern, Arcane, Hearthlight }

        // Vector masters are 210 x 56. Preserve the ornament proportions at the ends
        // while extending the center. The caption is measured independently.
        private void PaintButton(Graphics g, Size size) =>
            PaintVector(g, size, _skin, _isHovered, _isPressed, _buttonText, _alert, _basic ? 100 : _opacityPercent);

        private static void PaintVector(Graphics g, Size size, Skin _skin, bool _isHovered,
            bool _isPressed, string _buttonText, bool _alert, int opacity)
        {
            float w = size.Width, h = size.Height;
            float unit = Math.Min(w / 210f, h / 56f);
            bool hot = _isHovered && !_isPressed;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float X(float x) => x < 70 ? x * unit : x > 140 ? w - (210 - x) * unit : w / 2 + (x - 105) * unit;
            float Y(float y) => y <= 14 ? y * unit : y >= 42 ? h - (56 - y) * unit : h / 2 + (y - 28) * unit;
            // The rim consists of nested solid fills. Replace the center pixels
            // so that no opaque undercoat remains behind the translucent glass.
            int alpha = 255;
            void SetGlass(bool active)
            {
                alpha = active ? (opacity * 255 + 50) / 100 : 255;
                g.CompositingMode = active && alpha < 255 ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
            }
            void Fill(GraphicsPath path, string palette)
            {
                var colors = Array.ConvertAll(palette.Split(' '), v =>
                    Color.FromArgb(alpha, Color.FromArgb(int.Parse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture))));
                if (colors.Length == 1)
                {
                    using (var solid = new SolidBrush(colors[0])) g.FillPath(solid, path);
                    return;
                }
                var stops = new float[colors.Length];
                for (int i = 0; i < stops.Length; i++) stops[i] = (float)i / (stops.Length - 1);
                using (var brush = new LinearGradientBrush(path.GetBounds(), colors[0], colors[colors.Length-1], LinearGradientMode.Vertical))
                {
                    brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = stops };
                    g.FillPath(brush, path);
                }
            }
            void Poly(string palette, params float[] coords)
            {
                var points = new PointF[coords.Length / 2];
                for (int i = 0; i < points.Length; i++) points[i] = new PointF(X(coords[2*i]), Y(coords[2*i+1]));
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(points);
                    Fill(path, palette);
                }
            }
            void Box(string palette, float x, float y, float width, float height, float radius)
            {
                float l = X(x), t = Y(y), r = X(x + width), b = Y(y + height);
                float d = Math.Min(2 * radius * unit, Math.Min(r-l, b-t));
                using (var path = new GraphicsPath())
                {
                    path.AddArc(l,t,d,d,180,90);
                    path.AddArc(r-d,t,d,d,270,90);
                    path.AddArc(r-d,b-d,d,d,0,90);
                    path.AddArc(l,b-d,d,d,90,90);
                    path.CloseFigure();
                    Fill(path, palette);
                }
            }

            switch (_skin)
            {
                case Skin.Graphite:
                    Box(hot ? "a39780 776746 4f4434" : "81818c 535561 323441", 0.4f, 0.4f, 209.2f, 55.2f, 9f);
                    SetGlass(true);
                    Box(hot ? "4a4650 39353a 29262b" : "393942 272732 1a1b24", 1.4f, 1.4f, 207.2f, 53.2f, 8f);
                    SetGlass(false);
                    Box(hot ? "ffbf50" : "827761", 73f, 50f, 64f, 1.6f, 0.8f);
                    break;
                case Skin.Tavern:
                    Box("43221a 281415 1c0d0d", 0.4f, 0.4f, 209.2f, 55.2f, 10f);
                    Box("ffe399 b97a37 814225 e3a64d 754325", 1.6f, 1.6f, 206.8f, 52.8f, 8.8f);
                    Box("633820 381b13 241214", 3.6f, 3.6f, 202.8f, 48.8f, 6.8f);
                    Box("edac59 8b5427 c48035", 5f, 5f, 200f, 46f, 5.6f);
                    SetGlass(true);
                    Box(hot ? "753920 b95821 95431f 4a1d18" : "4b231d 783a22 60291c 301520", 6f, 6f, 198f, 44f, 4.5f);
                    SetGlass(false);
                    Poly("ffc56a 935022", 5f, 10f, 11f, 5f, 35f, 5f, 27f, 8f, 14f, 8f, 8f, 15f, 8f, 20f, 5f, 25f);
                    Poly("ffc56a 935022", 205f, 10f, 199f, 5f, 175f, 5f, 183f, 8f, 196f, 8f, 202f, 15f, 202f, 20f, 205f, 25f);
                    Poly("7e411e f2aa4e", 5f, 46f, 11f, 51f, 35f, 51f, 27f, 48f, 14f, 48f, 8f, 41f, 8f, 36f, 5f, 31f);
                    Poly("7e411e f2aa4e", 205f, 46f, 199f, 51f, 175f, 51f, 183f, 48f, 196f, 48f, 202f, 41f, 202f, 36f, 205f, 31f);
                    Poly("edac56 774021", 8f, 28f, 16f, 17f, 24f, 28f, 16f, 39f);
                    Poly("edac56 774021", 202f, 28f, 194f, 17f, 186f, 28f, 194f, 39f);
                    Poly("391824", 10f, 28f, 16f, 20f, 22f, 28f, 16f, 36f);
                    Poly("391824", 200f, 28f, 194f, 20f, 188f, 28f, 194f, 36f);
                    Poly(hot ? "ffffff ffd74a f67915" : "fff1aa ff8d20 ab300f", 12f, 28f, 16f, 22f, 20f, 28f, 16f, 34f);
                    Poly(hot ? "ffffff ffd74a f67915" : "fff1aa ff8d20 ab300f", 198f, 28f, 194f, 22f, 190f, 28f, 194f, 34f);
                    Poly("ffdd79", 12f, 28f, 16f, 22f, 16f, 28f);
                    Poly("ffdd79", 198f, 28f, 194f, 22f, 194f, 28f);
                    Poly("6e3519 f5b84d", 71f, 5f, 96f, 3f, 105f, 1f, 114f, 3f, 139f, 5f, 115f, 6f, 105f, 11f, 95f, 6f);
                    Poly("ffe9a2 cc7423", 99f, 5f, 105f, 1.5f, 111f, 5f, 105f, 9f);
                    Poly(hot ? "fff5b7 ff8c28" : "ffb535 952414", 101.5f, 5f, 105f, 3f, 108.5f, 5f, 105f, 7.6f);
                    Poly("9e5729 e3a952", 73f, 50f, 96f, 49f, 105f, 45.6f, 114f, 49f, 137f, 50f, 114f, 51f, 105f, 54f, 96f, 51f);
                    Poly(hot ? "ffdc6e" : "552523", 101f, 50f, 105f, 48f, 109f, 50f, 105f, 52f);
                    break;
                case Skin.Arcane:
                    Poly("21334e 101429 131426", 11.5f, 0.5f, 198.5f, 0.5f, 209.5f, 11.5f, 209.5f, 44.5f, 198.5f, 55.5f, 11.5f, 55.5f, 0.5f, 44.5f, 0.5f, 11.5f);
                    Poly(hot ? "c8ffff 4ab9ff 6064b3 88d9ff 4d5b9b" : "aadcfb 4674ae 303763 88b6f4 453665", 11.5f, 1.5f, 198.5f, 1.5f, 208.5f, 11.5f, 208.5f, 44.5f, 198.5f, 54.5f, 11.5f, 54.5f, 1.5f, 44.5f, 1.5f, 11.5f);
                    Poly("0f1d3c 312856 171937", 12f, 3f, 198f, 3f, 207f, 12f, 207f, 44f, 198f, 53f, 12f, 53f, 3f, 44f, 3f, 12f);
                    Poly(hot ? "568bd6 566cd2 6483ec" : "4367a9 293769 5165ac", 13f, 5f, 197f, 5f, 205f, 13f, 205f, 43f, 197f, 51f, 13f, 51f, 5f, 43f, 5f, 13f);
                    SetGlass(true);
                    Poly(hot ? "203968 264e8c 34347c 191d48" : "192946 223159 271f4a 15172d", 13f, 6f, 197f, 6f, 204f, 13f, 204f, 43f, 197f, 50f, 13f, 50f, 6f, 43f, 6f, 13f);
                    SetGlass(false);
                    Poly("8ed2fc 344b98", 1.5f, 12f, 12f, 1.5f, 43f, 1.5f, 33f, 5f, 15f, 5f, 6f, 15f, 6f, 22f, 1.5f, 28f);
                    Poly("8ed2fc 344b98", 208.5f, 12f, 198f, 1.5f, 167f, 1.5f, 177f, 5f, 195f, 5f, 204f, 15f, 204f, 22f, 208.5f, 28f);
                    Poly("405291 91c4fa", 1.5f, 44f, 12f, 54.5f, 43f, 54.5f, 33f, 51f, 15f, 51f, 6f, 41f, 6f, 34f, 1.5f, 28f);
                    Poly("405291 91c4fa", 208.5f, 44f, 198f, 54.5f, 167f, 54.5f, 177f, 51f, 195f, 51f, 204f, 41f, 204f, 34f, 208.5f, 28f);
                    Poly("86d9ff 4972bc 86ceff", 5f, 28f, 15f, 13f, 21f, 24f, 28f, 28f, 21f, 32f, 15f, 43f);
                    Poly("86d9ff 4972bc 86ceff", 205f, 28f, 195f, 13f, 189f, 24f, 182f, 28f, 189f, 32f, 195f, 43f);
                    Poly("0f2043", 7f, 28f, 15f, 16f, 20f, 25f, 25f, 28f, 20f, 31f, 15f, 40f);
                    Poly("0f2043", 203f, 28f, 195f, 16f, 190f, 25f, 185f, 28f, 190f, 31f, 195f, 40f);
                    Poly(hot ? "edffff 4ffaff 7d95ff" : "7deeff 159ee8 5558f6", 9f, 28f, 15f, 19f, 21f, 28f, 15f, 37f);
                    Poly(hot ? "edffff 4ffaff 7d95ff" : "7deeff 159ee8 5558f6", 201f, 28f, 195f, 19f, 189f, 28f, 195f, 37f);
                    Poly("d9ffff", 9f, 28f, 15f, 19f, 15f, 28f);
                    Poly("d9ffff", 201f, 28f, 195f, 19f, 195f, 28f);
                    Poly(hot ? "53b8ff" : "385acf", 9f, 28f, 15f, 28f, 15f, 37f);
                    Poly(hot ? "53b8ff" : "385acf", 201f, 28f, 195f, 28f, 195f, 37f);
                    Poly("8fd8ff", 35f, 6f, 80f, 5f, 96f, 5f, 87f, 7f, 48f, 7f);
                    Poly("8fd8ff", 175f, 6f, 130f, 5f, 114f, 5f, 123f, 7f, 162f, 7f);
                    Poly("5978bf", 35f, 50f, 80f, 51f, 96f, 51f, 87f, 49f, 48f, 49f);
                    Poly("5978bf", 175f, 50f, 130f, 51f, 114f, 51f, 123f, 49f, 162f, 49f);
                    Poly(hot ? "9fffff" : "82b5fc", 92f, 6f, 102f, 4.4f, 105f, 1f, 108f, 4.4f, 118f, 6f, 108f, 7.6f, 105f, 11f, 102f, 7.6f);
                    Poly(hot ? "3698f8" : "202b5a", 101f, 6f, 105f, 3f, 109f, 6f, 105f, 9f);
                    Poly(hot ? "9fffff" : "82b5fc", 92f, 50f, 102f, 48.4f, 105f, 45f, 108f, 48.4f, 118f, 50f, 108f, 51.6f, 105f, 55f, 102f, 51.6f);
                    Poly(hot ? "3698f8" : "202b5a", 101f, 50f, 105f, 47f, 109f, 50f, 105f, 53f);
                    break;
                case Skin.Hearthlight:
                    Box("4c2b19 1e1010 351805", 0.4f, 0.4f, 209.2f, 55.2f, 14f);
                    Box("fff3a0 e9a744 895220 633217 c48732", 1.3f, 1.3f, 207.4f, 53.4f, 13f);
                    Box("ffdf72 bc8028 814519 efb343 874315", 2.4f, 2.4f, 205.2f, 51.2f, 12f);
                    Box("7e441d 321814 603014 ffe58f", 5f, 5f, 200f, 46f, 10f);
                    Box("251628 713913 3d2131", 6.6f, 6.6f, 196.8f, 42.8f, 9f);
                    Box("192644 091528 142341", 7.7f, 7.7f, 194.6f, 40.6f, 8f);
                    SetGlass(true);
                    Box(hot ? "315d92 174c83 144681 142955 264c80" : "283f67 1b3054 132543 0d1934 192e56", 10f, 10f, 190f, 36f, 6f);
                    SetGlass(false);
                    Poly("fffac2 fcc351", 9f, 5f, 15f, 1.4f, 70f, 1.4f, 54f, 2.7f, 18f, 3.8f);
                    Poly("fffac2 fcc351", 201f, 5f, 195f, 1.4f, 140f, 1.4f, 156f, 2.7f, 192f, 3.8f);
                    Poly("4f2817 b6782a", 13f, 50f, 59f, 51f, 70f, 54f, 14f, 53f);
                    Poly("4f2817 b6782a", 197f, 50f, 151f, 51f, 140f, 54f, 196f, 53f);
                    Poly("fff297 c1802a", 15f, 50f, 64f, 50f, 51f, 51.7f, 22f, 52f);
                    Poly("fff297 c1802a", 195f, 50f, 146f, 50f, 159f, 51.7f, 188f, 52f);
                    Poly("5b2b10", 53f, 5f, 95f, 3f, 105f, 1f, 115f, 3f, 157f, 5f, 118f, 8f, 105f, 14f, 92f, 8f);
                    Poly("fff4aa ebad3d 8a4418", 54f, 5f, 96f, 4f, 105f, 1.4f, 114f, 4f, 156f, 5f, 116f, 7f, 105f, 12f, 94f, 7f);
                    Poly("603626", 98f, 5f, 105f, 2.5f, 112f, 5f, 105f, 10.4f);
                    Poly(hot ? "ffffff 56ffff 1992ff" : "b4f7ff 139ee4 234a94", 100f, 5f, 105f, 3.7f, 110f, 5f, 105f, 9f);
                    Poly("5b2b10", 53f, 51f, 95f, 53f, 105f, 55f, 115f, 53f, 157f, 51f, 118f, 48f, 105f, 42f, 92f, 48f);
                    Poly("fff4aa ebad3d 8a4418", 54f, 51f, 96f, 52f, 105f, 54.6f, 114f, 52f, 156f, 51f, 116f, 49f, 105f, 44f, 94f, 49f);
                    Poly("603626", 98f, 51f, 105f, 53.5f, 112f, 51f, 105f, 45.6f);
                    Poly(hot ? "ffffff 56ffff 1992ff" : "b4f7ff 139ee4 234a94", 100f, 51f, 105f, 52.3f, 110f, 51f, 105f, 47f);
                    Poly("431c10", 32.5f, 28.0f, 25.37f, 24.88f, 25.37f, 31.12f);
                    Poly("431c10", 177.5f, 28.0f, 184.63f, 24.88f, 184.63f, 31.12f);
                    Poly("fffca8 b8701b", 31.7f, 28.0f, 25.59f, 25.48f, 26.0f, 28.0f);
                    Poly("fffca8 b8701b", 178.3f, 28.0f, 184.41f, 25.48f, 184.0f, 28.0f);
                    Poly("edb44e 81441b", 31.7f, 28.0f, 25.59f, 30.52f, 26.0f, 28.0f);
                    Poly("edb44e 81441b", 178.3f, 28.0f, 184.41f, 30.52f, 184.0f, 28.0f);
                    Poly("431c10", 26.91f, 36.91f, 25.41f, 31.01f, 21.01f, 35.41f);
                    Poly("431c10", 183.09f, 36.91f, 184.59f, 31.01f, 188.99f, 35.41f);
                    Poly("fffca8 b8701b", 26.34f, 36.34f, 25.15f, 31.59f, 23.66f, 33.66f);
                    Poly("fffca8 b8701b", 183.66f, 36.34f, 184.85f, 31.59f, 186.34f, 33.66f);
                    Poly("edb44e 81441b", 26.34f, 36.34f, 21.59f, 35.15f, 23.66f, 33.66f);
                    Poly("edb44e 81441b", 183.66f, 36.34f, 188.41f, 35.15f, 186.34f, 33.66f);
                    Poly("431c10", 18.0f, 42.5f, 21.12f, 35.37f, 14.88f, 35.37f);
                    Poly("431c10", 192.0f, 42.5f, 188.88f, 35.37f, 195.12f, 35.37f);
                    Poly("fffca8 b8701b", 18.0f, 41.7f, 20.52f, 35.59f, 18.0f, 36.0f);
                    Poly("fffca8 b8701b", 192.0f, 41.7f, 189.48f, 35.59f, 192.0f, 36.0f);
                    Poly("edb44e 81441b", 18.0f, 41.7f, 15.48f, 35.59f, 18.0f, 36.0f);
                    Poly("edb44e 81441b", 192.0f, 41.7f, 194.52f, 35.59f, 192.0f, 36.0f);
                    Poly("431c10", 9.09f, 36.91f, 14.99f, 35.41f, 10.59f, 31.01f);
                    Poly("431c10", 200.91f, 36.91f, 195.01f, 35.41f, 199.41f, 31.01f);
                    Poly("fffca8 b8701b", 9.66f, 36.34f, 14.41f, 35.15f, 12.34f, 33.66f);
                    Poly("fffca8 b8701b", 200.34f, 36.34f, 195.59f, 35.15f, 197.66f, 33.66f);
                    Poly("edb44e 81441b", 9.66f, 36.34f, 10.85f, 31.59f, 12.34f, 33.66f);
                    Poly("edb44e 81441b", 200.34f, 36.34f, 199.15f, 31.59f, 197.66f, 33.66f);
                    Poly("431c10", 3.5f, 28.0f, 10.63f, 31.12f, 10.63f, 24.88f);
                    Poly("431c10", 206.5f, 28.0f, 199.37f, 31.12f, 199.37f, 24.88f);
                    Poly("fffca8 b8701b", 4.3f, 28.0f, 10.41f, 30.52f, 10.0f, 28.0f);
                    Poly("fffca8 b8701b", 205.7f, 28.0f, 199.59f, 30.52f, 200.0f, 28.0f);
                    Poly("edb44e 81441b", 4.3f, 28.0f, 10.41f, 25.48f, 10.0f, 28.0f);
                    Poly("edb44e 81441b", 205.7f, 28.0f, 199.59f, 25.48f, 200.0f, 28.0f);
                    Poly("431c10", 9.09f, 19.09f, 10.59f, 24.99f, 14.99f, 20.59f);
                    Poly("431c10", 200.91f, 19.09f, 199.41f, 24.99f, 195.01f, 20.59f);
                    Poly("fffca8 b8701b", 9.66f, 19.66f, 10.85f, 24.41f, 12.34f, 22.34f);
                    Poly("fffca8 b8701b", 200.34f, 19.66f, 199.15f, 24.41f, 197.66f, 22.34f);
                    Poly("edb44e 81441b", 9.66f, 19.66f, 14.41f, 20.85f, 12.34f, 22.34f);
                    Poly("edb44e 81441b", 200.34f, 19.66f, 195.59f, 20.85f, 197.66f, 22.34f);
                    Poly("431c10", 18.0f, 13.5f, 14.88f, 20.63f, 21.12f, 20.63f);
                    Poly("431c10", 192.0f, 13.5f, 195.12f, 20.63f, 188.88f, 20.63f);
                    Poly("fffca8 b8701b", 18.0f, 14.3f, 15.48f, 20.41f, 18.0f, 20.0f);
                    Poly("fffca8 b8701b", 192.0f, 14.3f, 194.52f, 20.41f, 192.0f, 20.0f);
                    Poly("edb44e 81441b", 18.0f, 14.3f, 20.52f, 20.41f, 18.0f, 20.0f);
                    Poly("edb44e 81441b", 192.0f, 14.3f, 189.48f, 20.41f, 192.0f, 20.0f);
                    Poly("431c10", 26.91f, 19.09f, 21.01f, 20.59f, 25.41f, 24.99f);
                    Poly("431c10", 183.09f, 19.09f, 188.99f, 20.59f, 184.59f, 24.99f);
                    Poly("fffca8 b8701b", 26.34f, 19.66f, 21.59f, 20.85f, 23.66f, 22.34f);
                    Poly("fffca8 b8701b", 183.66f, 19.66f, 188.41f, 20.85f, 186.34f, 22.34f);
                    Poly("edb44e 81441b", 26.34f, 19.66f, 25.15f, 24.41f, 23.66f, 22.34f);
                    Poly("edb44e 81441b", 183.66f, 19.66f, 184.85f, 24.41f, 186.34f, 22.34f);
                    Box("542807", 7.5f, 17.5f, 21.0f, 21.0f, 10.5f);
                    Box("542807", 181.5f, 17.5f, 21.0f, 21.0f, 10.5f);
                    Box("fffdb8 f3bd4d 894314 fcc959", 8.2f, 18.2f, 19.6f, 19.6f, 9.8f);
                    Box("fffdb8 f3bd4d 894314 fcc959", 182.2f, 18.2f, 19.6f, 19.6f, 9.8f);
                    Box("6f3a15 321421 ffdd79", 9.9f, 19.9f, 16.2f, 16.2f, 8.1f);
                    Box("6f3a15 321421 ffdd79", 183.9f, 19.9f, 16.2f, 16.2f, 8.1f);
                    Box("182149 164097 1f225a", 11f, 21f, 14f, 14f, 7f);
                    Box("182149 164097 1f225a", 185f, 21f, 14f, 14f, 7f);
                    Poly(hot ? "00baff" : "0568c2", 15.59f, 33.56f, 13.99f, 32.97f, 12.79f, 31.74f, 12.0f, 30.21f, 11.67f, 28.53f, 11.82f, 26.83f, 12.43f, 25.27f, 13.43f, 23.94f, 14.73f, 22.96f, 16.23f, 22.38f, 17.79f, 22.23f, 19.31f, 22.52f, 20.65f, 23.19f, 21.73f, 24.18f, 22.48f, 25.39f, 22.85f, 26.72f, 22.84f, 28.05f, 22.47f, 29.29f, 21.8f, 30.33f, 20.9f, 31.11f, 19.87f, 31.58f, 18.8f, 31.73f, 17.79f, 31.57f, 16.93f, 31.16f, 16.27f, 30.54f, 15.86f, 29.81f, 15.72f, 29.05f, 15.84f, 28.36f, 16.19f, 27.81f, 16.92f, 27.57f, 17.41f, 27.77f, 17.68f, 27.97f, 17.72f, 28.05f, 17.72f, 28.13f, 17.73f, 28.23f, 17.77f, 28.34f, 17.84f, 28.47f, 17.97f, 28.59f, 18.14f, 28.68f, 18.37f, 28.71f, 18.63f, 28.68f, 18.91f, 28.56f, 19.16f, 28.33f, 19.36f, 28.02f, 19.47f, 27.61f, 19.46f, 27.15f, 19.3f, 26.67f, 18.99f, 26.2f, 18.52f, 25.82f, 17.91f, 25.55f, 17.2f, 25.46f, 16.43f, 25.58f, 15.67f, 25.93f, 14.98f, 26.52f, 14.44f, 27.33f, 14.12f, 28.32f, 14.07f, 29.45f, 14.34f, 30.63f, 14.94f, 31.8f, 15.8f, 33.08f);
                    Poly(hot ? "00baff" : "0568c2", 194.41f, 33.56f, 196.01f, 32.97f, 197.21f, 31.74f, 198.0f, 30.21f, 198.33f, 28.53f, 198.18f, 26.83f, 197.57f, 25.27f, 196.57f, 23.94f, 195.27f, 22.96f, 193.77f, 22.38f, 192.21f, 22.23f, 190.69f, 22.52f, 189.35f, 23.19f, 188.27f, 24.18f, 187.52f, 25.39f, 187.15f, 26.72f, 187.16f, 28.05f, 187.53f, 29.29f, 188.2f, 30.33f, 189.1f, 31.11f, 190.13f, 31.58f, 191.2f, 31.73f, 192.21f, 31.57f, 193.07f, 31.16f, 193.73f, 30.54f, 194.14f, 29.81f, 194.28f, 29.05f, 194.16f, 28.36f, 193.81f, 27.81f, 193.08f, 27.57f, 192.59f, 27.77f, 192.32f, 27.97f, 192.28f, 28.05f, 192.28f, 28.13f, 192.27f, 28.23f, 192.23f, 28.34f, 192.16f, 28.47f, 192.03f, 28.59f, 191.86f, 28.68f, 191.63f, 28.71f, 191.37f, 28.68f, 191.09f, 28.56f, 190.84f, 28.33f, 190.64f, 28.02f, 190.53f, 27.61f, 190.54f, 27.15f, 190.7f, 26.67f, 191.01f, 26.2f, 191.48f, 25.82f, 192.09f, 25.55f, 192.8f, 25.46f, 193.57f, 25.58f, 194.33f, 25.93f, 195.02f, 26.52f, 195.56f, 27.33f, 195.88f, 28.32f, 195.93f, 29.45f, 195.66f, 30.63f, 195.06f, 31.8f, 194.2f, 33.08f);
                    Poly(hot ? "56ffff" : "00caff", 15.63f, 33.47f, 14.18f, 32.74f, 13.09f, 31.52f, 12.4f, 30.06f, 12.15f, 28.49f, 12.33f, 26.93f, 12.92f, 25.51f, 13.86f, 24.33f, 15.06f, 23.47f, 16.42f, 22.98f, 17.82f, 22.88f, 19.15f, 23.16f, 20.33f, 23.77f, 21.26f, 24.66f, 21.89f, 25.73f, 22.19f, 26.89f, 22.16f, 28.05f, 21.82f, 29.1f, 21.23f, 29.99f, 20.46f, 30.64f, 19.58f, 31.02f, 18.67f, 31.13f, 17.82f, 30.99f, 17.1f, 30.63f, 16.56f, 30.11f, 16.23f, 29.5f, 16.11f, 28.87f, 16.2f, 28.3f, 16.48f, 27.84f, 17.01f, 27.61f, 17.31f, 27.73f, 17.39f, 27.94f, 17.35f, 28.11f, 17.34f, 28.31f, 17.37f, 28.53f, 17.48f, 28.77f, 17.66f, 28.99f, 17.93f, 29.17f, 18.27f, 29.27f, 18.66f, 29.27f, 19.07f, 29.15f, 19.47f, 28.9f, 19.8f, 28.52f, 20.03f, 28.02f, 20.12f, 27.44f, 20.04f, 26.81f, 19.77f, 26.18f, 19.31f, 25.62f, 18.67f, 25.17f, 17.89f, 24.91f, 17.01f, 24.86f, 16.1f, 25.07f, 15.23f, 25.54f, 14.48f, 26.27f, 13.93f, 27.23f, 13.64f, 28.36f, 13.67f, 29.6f, 14.03f, 30.84f, 14.75f, 32.02f, 15.76f, 33.17f);
                    Poly(hot ? "56ffff" : "00caff", 194.37f, 33.47f, 195.82f, 32.74f, 196.91f, 31.52f, 197.6f, 30.06f, 197.85f, 28.49f, 197.67f, 26.93f, 197.08f, 25.51f, 196.14f, 24.33f, 194.94f, 23.47f, 193.58f, 22.98f, 192.18f, 22.88f, 190.85f, 23.16f, 189.67f, 23.77f, 188.74f, 24.66f, 188.11f, 25.73f, 187.81f, 26.89f, 187.84f, 28.05f, 188.18f, 29.1f, 188.77f, 29.99f, 189.54f, 30.64f, 190.42f, 31.02f, 191.33f, 31.13f, 192.18f, 30.99f, 192.9f, 30.63f, 193.44f, 30.11f, 193.77f, 29.5f, 193.89f, 28.87f, 193.8f, 28.3f, 193.52f, 27.84f, 192.99f, 27.61f, 192.69f, 27.73f, 192.61f, 27.94f, 192.65f, 28.11f, 192.66f, 28.31f, 192.63f, 28.53f, 192.52f, 28.77f, 192.34f, 28.99f, 192.07f, 29.17f, 191.73f, 29.27f, 191.34f, 29.27f, 190.93f, 29.15f, 190.53f, 28.9f, 190.2f, 28.52f, 189.97f, 28.02f, 189.88f, 27.44f, 189.96f, 26.81f, 190.23f, 26.18f, 190.69f, 25.62f, 191.33f, 25.17f, 192.11f, 24.91f, 192.99f, 24.86f, 193.9f, 25.07f, 194.77f, 25.54f, 195.52f, 26.27f, 196.07f, 27.23f, 196.36f, 28.36f, 196.33f, 29.6f, 195.97f, 30.84f, 195.25f, 32.02f, 194.24f, 33.17f);
                    Poly(hot ? "ffffff" : "9bffff", 15.66f, 33.38f, 14.34f, 32.54f, 13.36f, 31.33f, 12.76f, 29.93f, 12.57f, 28.45f, 12.79f, 27.02f, 13.37f, 25.73f, 14.25f, 24.67f, 15.36f, 23.92f, 16.59f, 23.51f, 17.84f, 23.46f, 19.02f, 23.73f, 20.04f, 24.3f, 20.84f, 25.09f, 21.36f, 26.04f, 21.6f, 27.05f, 21.55f, 28.04f, 21.25f, 28.94f, 20.73f, 29.68f, 20.06f, 30.21f, 19.32f, 30.52f, 18.56f, 30.6f, 17.86f, 30.47f, 17.26f, 30.16f, 16.82f, 29.73f, 16.55f, 29.23f, 16.46f, 28.71f, 16.53f, 28.24f, 16.74f, 27.87f, 17.1f, 27.64f, 17.23f, 27.7f, 17.13f, 27.91f, 17.03f, 28.16f, 16.99f, 28.47f, 17.04f, 28.81f, 17.21f, 29.15f, 17.5f, 29.46f, 17.9f, 29.69f, 18.39f, 29.8f, 18.92f, 29.77f, 19.47f, 29.57f, 19.97f, 29.21f, 20.38f, 28.69f, 20.64f, 28.03f, 20.71f, 27.28f, 20.57f, 26.5f, 20.2f, 25.75f, 19.6f, 25.09f, 18.81f, 24.6f, 17.87f, 24.33f, 16.84f, 24.32f, 15.8f, 24.61f, 14.84f, 25.2f, 14.04f, 26.06f, 13.47f, 27.15f, 13.21f, 28.4f, 13.3f, 29.73f, 13.77f, 31.04f, 14.59f, 32.23f, 15.72f, 33.26f);
                    Poly(hot ? "ffffff" : "9bffff", 194.34f, 33.38f, 195.66f, 32.54f, 196.64f, 31.33f, 197.24f, 29.93f, 197.43f, 28.45f, 197.21f, 27.02f, 196.63f, 25.73f, 195.75f, 24.67f, 194.64f, 23.92f, 193.41f, 23.51f, 192.16f, 23.46f, 190.98f, 23.73f, 189.96f, 24.3f, 189.16f, 25.09f, 188.64f, 26.04f, 188.4f, 27.05f, 188.45f, 28.04f, 188.75f, 28.94f, 189.27f, 29.68f, 189.94f, 30.21f, 190.68f, 30.52f, 191.44f, 30.6f, 192.14f, 30.47f, 192.74f, 30.16f, 193.18f, 29.73f, 193.45f, 29.23f, 193.54f, 28.71f, 193.47f, 28.24f, 193.26f, 27.87f, 192.9f, 27.64f, 192.77f, 27.7f, 192.87f, 27.91f, 192.97f, 28.16f, 193.01f, 28.47f, 192.96f, 28.81f, 192.79f, 29.15f, 192.5f, 29.46f, 192.1f, 29.69f, 191.61f, 29.8f, 191.08f, 29.77f, 190.53f, 29.57f, 190.03f, 29.21f, 189.62f, 28.69f, 189.36f, 28.03f, 189.29f, 27.28f, 189.43f, 26.5f, 189.8f, 25.75f, 190.4f, 25.09f, 191.19f, 24.6f, 192.13f, 24.33f, 193.16f, 24.32f, 194.2f, 24.61f, 195.16f, 25.2f, 195.96f, 26.06f, 196.53f, 27.15f, 196.79f, 28.4f, 196.7f, 29.73f, 196.23f, 31.04f, 195.41f, 32.23f, 194.28f, 33.26f);
                    break;
            }

            bool hearth = _skin == Skin.Hearthlight;
            bool plain = _skin == Skin.Graphite;
            var ink = _alert ? Color.FromArgb(255,166,138) : plain ? Color.GhostWhite :
                _skin == Skin.Tavern ? Color.FromArgb(255,235,189) : Color.FromArgb(226,247,255);
            using (var glyphs = Caption(_buttonText, plain))
            using (var matrix = new Matrix())
            {
                var box = CaptionBox(_buttonText, plain);
                if (box.Width <= 0 || box.Height <= 0) return;
                float scale = CaptionScale(_buttonText, _skin, size);
                if (_isPressed) scale *= .965f;
                float dx = w / 2 - (box.Left + box.Width / 2) * scale;
                float dy = h / 2 - (box.Top + box.Height / 2) * scale + (_isPressed ? unit : 0);
                matrix.Scale(scale, scale);
                matrix.Translate(dx, dy, MatrixOrder.Append);
                glyphs.Transform(matrix);
                var state = g.Save();
                g.TranslateTransform(0, Math.Max(1,unit));
                using (var shadow = new SolidBrush(Color.FromArgb(185, 10, 9, 18))) g.FillPath(shadow, glyphs);
                g.Restore(state);
                if (hearth && !_alert)
                {
                    void Glow(float width, int alpha, int green, int blue)
                    {
                        using (var pen = new Pen(Color.FromArgb(hot ? alpha : alpha / 2, 0, green, blue), width * unit))
                        {
                            pen.LineJoin = LineJoin.Round;
                            g.DrawPath(pen, glyphs);
                        }
                    }
                    Glow(12, 20, 138, 255);
                    Glow(9, 31, 154, 255);
                    Glow(6, 56, 154, 255);
                    Glow(4, 77, 186, 255);
                    Glow(2, 128, 221, 255);
                    Glow(1, 204, 112, 219);
                    var bottom = hot ? Color.FromArgb(129,250,255) : Color.FromArgb(87,190,255);
                    using (var light = new LinearGradientBrush(glyphs.GetBounds(), Color.White, bottom, LinearGradientMode.Vertical))
                    {
                        light.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Color.White, hot ? Color.Azure : Color.FromArgb(188,252,255), bottom },
                            Positions = new[] { 0f, .5f, 1f }
                        };
                        g.FillPath(light, glyphs);
                    }
                    return;
                }
                using (var paint = new SolidBrush(ink)) g.FillPath(paint, glyphs);
            }
        }

        // Caption outlines at 100 px. Georgia's own digits differ in height and look like small
        // letters, so its captions take their digits from a font where all are as tall as capitals.
        private static GraphicsPath Caption(string text, bool plain)
        {
            var path = new GraphicsPath();
            using (var letters = new Font(plain ? "Segoe UI" : "Georgia", 100f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var digits = new Font(plain ? "Segoe UI" : "Cambria", 100f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            using (var screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float Ascent(Font f) => f.Size * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style);
                float x = 0;
                foreach (string run in Regex.Split(text, "([0-9]+)"))
                {
                    if (run.Length == 0) continue;
                    var font = char.IsDigit(run[0]) ? digits : letters;
                    path.AddString(run, font.FontFamily, (int)font.Style, font.Size,
                        new PointF(x, Ascent(letters) - Ascent(font)), format);
                    x += screen.MeasureString(run, font, PointF.Empty, format).Width;
                }
            }
            return path;
        }

        internal static float CaptionScale(string text, Skin skin, Size size)
        {
            bool plain = skin == Skin.Graphite, hearth = skin == Skin.Hearthlight;
            float w = size.Width, h = size.Height, unit = Math.Min(w / 210f, h / 56f);
            // The turns count down too: all of them get the size of the longest one.
            text = Regex.Replace(text, "^AUTO IN .*", "AUTO IN 00 TURNS");
            text = Regex.Replace(text, "^АВТО ЧЕРЕЗ .*", "АВТО ЧЕРЕЗ 00 БОЁВ");
            var box = CaptionBox(text, plain);
            float scale = Math.Min((w - (plain ? 20 : hearth ? 70 : 58) * unit) / box.Width, (plain ? 0.29f : hearth ? .265f : 0.25f) * h / box.Height);
            return Math.Min(scale, (plain ? 21f : hearth ? 20f : 19f) * Math.Min(w / 210f + .08f, h / 56f) / 100);
        }

        // The space a caption is fitted into. It ignores which digits and accents the caption has,
        // so a countdown keeps its size and place.
        private static RectangleF CaptionBox(string text, bool plain)
        {
            using (var wide = Caption(Regex.Replace(text, "[0-9]", "0"), plain))
            using (var tall = Caption("O", plain))
            {
                RectangleF width = wide.GetBounds(), height = tall.GetBounds();
                return new RectangleF(width.X, height.Y, width.Width, height.Height);
            }
        }
    }
}
