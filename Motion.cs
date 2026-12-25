// What moves on the bar in each theme: leaves, snow, embers, lightning. A picture depends only on the time,
// so nothing has to be remembered from one frame to the next.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace ClaudeMeter
{
    enum Motion
    {
        Sparks, Gleam, Drops, Feathers, Snow, Code, Petals, Tracers,
        Forge, Parchment, Embers, GoldDust, Gauss, Scrap, Warp,
        Leaves, Lightning, Sea, Birds, Wisteria, Wisps, Hexes
    }

    // The bar in layers. The moving shapes go between them, behind the letters and the dial.
    class Scene : IDisposable
    {
        public Bitmap Below, Front;
        public float Scale, Clear;
        public RectangleF Plate;
        public List<RectangleF> Glass = new List<RectangleF>();
        public Theme Theme;

        public Size Size { get { return Below.Size; } }

        // time is in seconds; below 0 nothing moves.
        public Bitmap Render(double time)
        {
            var bmp = (Bitmap)Below.Clone();
            using (var g = Graphics.FromImage(bmp))
            {
                var whole = new Rectangle(0, 0, bmp.Width, bmp.Height);
                if (time >= 0)
                    Theme.Wear(delegate
                    {
                        GraphicsState state = g.Save();
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.ScaleTransform(Scale, Scale);
                        RectangleF inside = RectangleF.Inflate(Plate, -3, -3);
                        using (var edge = ClaudeMeter.Forge.Outline(inside, 6)) g.SetClip(edge);
                        Mover.Draw(g, inside, time);
                        g.Restore(state);
                        Quieten(g);
                    });
                g.DrawImage(Front, whole);
            }
            return bmp;
        }

        // Behind the numbers the shapes only shimmer through the glass, so that the numbers stay easy to read.
        void Quieten(Graphics g)
        {
            using (var look = new ImageAttributes())
            {
                look.SetColorMatrix(new ColorMatrix { Matrix33 = 0.72f * (1 - 0.6f * Clear) });
                foreach (RectangleF r in Glass)
                {
                    var box = Rectangle.Round(new RectangleF(r.X * Scale, r.Y * Scale, r.Width * Scale, r.Height * Scale));
                    box.Inflate(-1, -1);
                    g.DrawImage(Below, box, box.X, box.Y, box.Width, box.Height, GraphicsUnit.Pixel, look);
                }
            }
        }

        public void Dispose() { Below.Dispose(); Front.Dispose(); }
    }

    static class Mover
    {
        // A number from 0 to 1 that is always the same for the same i and k.
        static float Luck(int i, int k)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + k * 668265263 + 97);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static Color Ink(int a, int r, int g, int b) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), r, g, b); }

        static float Sin(double a) { return (float)Math.Sin(a); }

        // One moving thing: where it is, how far it has turned (in degrees), its size, which one it is, and how visible.
        delegate void Shape(Graphics g, float size, int i, float shown);

        static void Put(Graphics g, float x, float y, float turn, float flat, float size, int i, float shown, Shape shape)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(turn);
            if (flat != 1) g.ScaleTransform(1, flat);
            shape(g, size, i, shown);
            g.Restore(state);
        }

        // Things carried along by the wind, bobbing and tumbling. gap is the bar's length for each one.
        static void Blow(Graphics g, RectangleF r, double t, float gap, float speed, float fall, float size, float spin, Shape shape)
        {
            int n = Math.Max(3, (int)(r.Width / gap));
            float length = r.Width + 40;
            for (int i = 0; i < n; i++)
            {
                double way = Luck(i, 1) + t * speed * (0.7 + 0.6 * Luck(i, 2)) / length;
                int lap = (int)Math.Floor(way);
                float along = (float)(way - lap), sway = Sin(t * (0.9 + Luck(i, 3)) + i * 2.1);
                float y = r.Y + r.Height * (0.05f + 0.80f * Luck(i, 40 + lap % 50)) + sway * 5 + (along - 0.5f) * fall;
                float flat = 0.45f + 0.55f * Math.Abs(Sin(t * (0.8 + Luck(i, 6)) + i));
                Put(g, r.X - 20 + along * length, y, (float)(Luck(i, 4) * 360 + t * spin * (Luck(i, 5) - 0.3)) + sway * 25, flat, size * (0.75f + 0.5f * Luck(i, 7)), i, 1, shape);
            }
        }

        // Things that cross the bar from edge to edge: down for speed above 0, up below it. They fade in and out.
        static void Drift(Graphics g, RectangleF r, double t, float gap, float speed, float slant, float size, float spin, Shape shape)
        {
            int n = Math.Max(3, (int)(r.Width / gap));
            for (int i = 0; i < n; i++)
            {
                double way = Luck(i, 1) + t * Math.Abs(speed) * (0.6 + 0.8 * Luck(i, 2)) / (r.Height + 12);
                int lap = (int)Math.Floor(way);
                float down = (float)(way - lap), shown = Math.Min(1, Math.Min(down, 1 - down) * 5);
                float x = r.X + r.Width * ((i + Luck(i, 50 + lap % 50)) / n) + Sin(t * (0.8 + Luck(i, 3)) + i) * 4 + slant * (down - 0.5f);
                float y = speed > 0 ? r.Y - 6 + down * (r.Height + 12) : r.Bottom + 6 - down * (r.Height + 12);
                Put(g, x, y, (float)(Luck(i, 4) * 360 * Math.Sign(spin) + t * spin * (Luck(i, 5) + 0.3)), 1, size * (0.7f + 0.6f * Luck(i, 7)), i, shown, shape);
            }
        }

        // A band of light that crosses the bar, then waits.
        static void Sweep(Graphics g, RectangleF r, double t, float every, float speed, float width, Color c)
        {
            float x = r.X - width - r.Height + (float)(t * speed % (r.Width + width * 2 + r.Height + every * speed));
            if (x > r.Right + r.Height) return;
            using (var b = new LinearGradientBrush(new RectangleF(x - 1, r.Y, width + 2, 10), c, c, 0f))
            {
                Color none = Color.FromArgb(0, c);
                b.InterpolationColors = new ColorBlend { Colors = new[] { none, c, none }, Positions = new[] { 0, 0.5f, 1 } };
                b.MultiplyTransform(new Matrix(1, 0, -0.5f, 1, r.Height * 0.25f + r.Y * 0.5f, 0), MatrixOrder.Append);
                float s = r.Height * 0.5f;
                g.FillPolygon(b, new[] { new PointF(x + s / 2, r.Y), new PointF(x + width + s / 2, r.Y), new PointF(x + width - s / 2, r.Bottom), new PointF(x - s / 2, r.Bottom) });
            }
        }

        // ---- the shapes, all pointing right around 0, 0

        static void LeafShape(Graphics g, float u, int i, float shown)
        {
            var tones = new[] { Ink(235, 96, 190, 62), Ink(235, 150, 214, 74), Ink(235, 58, 150, 58) };
            using (var p = new GraphicsPath())
            {
                p.AddBezier(-u, 0, -u * 0.4f, -u * 0.8f, u * 0.5f, -u * 0.6f, u, 0);
                p.AddBezier(u, 0, u * 0.5f, u * 0.6f, -u * 0.4f, u * 0.8f, -u, 0);
                using (var b = new SolidBrush(tones[i % 3])) g.FillPath(b, p);
                using (var edge = new Pen(Ink(170, 20, 62, 22), 0.6f)) { g.DrawPath(edge, p); g.DrawLine(edge, -u * 1.35f, 0, u * 0.7f, 0); }
            }
        }

        static Shape Petal(Color light, Color dark)
        {
            return (g, u, i, shown) =>
            {
                Color c = i % 2 == 0 ? light : dark;
                using (var p = new GraphicsPath())
                using (var b = new SolidBrush(Color.FromArgb((int)(225 * shown), c)))
                {
                    p.AddBezier(-u, 0, -u * 0.5f, -u, u * 0.8f, -u * 0.8f, u * 0.65f, -u * 0.1f);
                    p.AddBezier(u * 0.65f, -u * 0.1f, u * 0.9f, u * 0.7f, -u * 0.5f, u * 0.8f, -u, 0);
                    g.FillPath(b, p);
                    using (var vein = new Pen(Color.FromArgb((int)(90 * shown), 255, 255, 255), 0.5f)) g.DrawLine(vein, -u * 0.7f, 0, u * 0.3f, -u * 0.05f);
                }
            };
        }

        static void FeatherShape(Graphics g, float u, int i, float shown)
        {
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(Ink(215, 240, 230, 204)))
            using (var quill = new Pen(Ink(220, 116, 100, 70), 0.6f))
            {
                p.AddBezier(-u * 0.8f, 0, -u * 0.3f, -u * 0.55f, u * 0.6f, -u * 0.45f, u, -u * 0.1f);
                p.AddBezier(u, -u * 0.1f, u * 0.6f, u * 0.25f, -u * 0.3f, u * 0.35f, -u * 0.8f, 0);
                g.FillPath(b, p);
                g.DrawLine(quill, -u * 1.3f, u * 0.1f, u * 0.8f, -u * 0.1f);
            }
        }

        static void Flake(Graphics g, float u, int i, float shown)
        {
            using (var pen = new Pen(Ink((int)(220 * shown), 244, 250, 255), 0.7f))
            using (var b = new SolidBrush(Ink((int)(220 * shown), 244, 250, 255)))
                if (i % 3 == 0) for (int k = 0; k < 3; k++) { float x = (float)Math.Cos(k * Math.PI / 3) * u * 1.5f, y = Sin(k * Math.PI / 3) * u * 1.5f; g.DrawLine(pen, -x, -y, x, y); }
                else g.FillEllipse(b, -u * 0.6f, -u * 0.6f, u * 1.2f, u * 1.2f);
        }

        // A point of light with a soft edge.
        static Shape Spark(Color c)
        {
            return (g, u, i, shown) =>
            {
                using (var b = new SolidBrush(Color.FromArgb((int)(60 * shown), c))) g.FillEllipse(b, -u * 2, -u * 2, u * 4, u * 4);
                using (var b = new SolidBrush(Color.FromArgb((int)(240 * shown), Painter.Blend(c, Color.White, 0.35f)))) g.FillEllipse(b, -u * 0.8f, -u * 0.8f, u * 1.6f, u * 1.6f);
            };
        }

        static void DropShape(Graphics g, float u, int i, float shown)
        {
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(Ink((int)(235 * shown), 116, 0, 8)))
            using (var light = new SolidBrush(Ink((int)(190 * shown), 255, 150, 140)))
            {
                p.AddBezier(0, -u * 2, u * 0.2f, -u, u, -u * 0.3f, u, u * 0.3f);
                p.AddArc(-u, -u * 0.7f, u * 2, u * 2, 0, 180);
                p.AddBezier(-u, u * 0.3f, -u, -u * 0.3f, -u * 0.2f, -u, 0, -u * 2);
                g.FillPath(b, p);
                g.FillEllipse(light, -u * 0.55f, -u * 0.1f, u * 0.5f, u * 0.7f);
            }
        }

        static void Paper(Graphics g, float u, int i, float shown)
        {
            using (var b = new SolidBrush(Ink(215, 238, 224, 186)))
            using (var ink = new Pen(Ink(190, 92, 58, 36), 0.6f))
            {
                g.FillPolygon(b, new[] { new PointF(-u * 1.5f, -u * 0.5f), new PointF(u * 1.4f, -u * 0.6f), new PointF(u * 1.6f, u * 0.5f), new PointF(-u * 1.3f, u * 0.6f) });
                g.DrawLine(ink, -u, -u * 0.15f, u, -u * 0.2f);
                g.DrawLine(ink, -u, u * 0.2f, u * 0.6f, u * 0.15f);
            }
        }

        static void ScrapShape(Graphics g, float u, int i, float shown)
        {
            if (i % 2 == 0) { Painter.Gear(g, 0, 0, u, Ink((int)(230 * shown), 214, 190, 150)); return; }
            using (var b = new SolidBrush(Ink((int)(230 * shown), 150, 120, 84)))
            using (var top = new SolidBrush(Ink((int)(230 * shown), 214, 190, 150)))
            {
                g.FillRectangle(b, -u, -u * 0.25f, u * 1.6f, u * 0.5f);
                g.FillRectangle(top, u * 0.5f, -u * 0.6f, u * 0.5f, u * 1.2f);
            }
        }

        static void Bubble(Graphics g, float u, int i, float shown)
        {
            using (var b = new SolidBrush(Ink((int)(60 * shown), 200, 240, 255))) g.FillEllipse(b, -u, -u, u * 2, u * 2);
            using (var pen = new Pen(Ink((int)(220 * shown), 232, 250, 255), 0.7f)) { g.DrawEllipse(pen, -u, -u, u * 2, u * 2); g.DrawArc(pen, -u * 0.6f, -u * 0.6f, u * 1.2f, u * 1.2f, 190, 70); }
        }

        // ---- the themes

        public static void Draw(Graphics g, RectangleF r, double t)
        {
            Theme now = Theme.Now;
            switch (now.Motion)
            {
                case Motion.Sparks:
                    Drift(g, r, t, 20, -9, 14, 1.4f, 0, Spark(Ink(255, 255, 178, 70)));
                    break;
                case Motion.Gleam:
                    Sweep(g, r, t, 2.5f, 170, 70, Ink(120, 190, 226, 255));
                    Drift(g, r, t, 48, -6, 0, 0.9f, 0, Spark(Ink(255, 255, 220, 120)));
                    break;
                case Motion.Drops:
                    Drift(g, r, t, 26, 15, 0, 2.5f, 0, DropShape);
                    break;
                case Motion.Feathers:
                    Blow(g, r, t, 56, 19, 14, 8, 26, FeatherShape);
                    break;
                case Motion.Snow:
                    Drift(g, r, t, 15, 9, 26, 1.7f, 30, Flake);
                    break;
                case Motion.Code: Code(g, r, t, now.Good); break;
                case Motion.Petals:
                    Blow(g, r, t, 34, 21, 18, 4.8f, 70, Petal(Ink(255, 238, 44, 82), Ink(255, 176, 12, 48)));
                    break;
                case Motion.Tracers: Tracers(g, r, t); break;
                case Motion.Forge:
                    Sweep(g, r, t, 3, 150, 60, Ink(130, 255, 250, 214));
                    Drift(g, r, t, 34, 22, 20, 1.1f, 0, Spark(Ink(255, 255, 236, 150)));
                    break;
                case Motion.Parchment:
                    Blow(g, r, t, 92, 16, 12, 4.4f, 24, Paper);
                    Drift(g, r, t, 60, -8, 8, 0.9f, 0, Spark(Ink(255, 255, 196, 110)));
                    break;
                case Motion.Embers:
                    Drift(g, r, t, 15, -17, 22, 1.2f, 0, Spark(Ink(255, 255, 122, 24)));
                    break;
                case Motion.GoldDust:
                    Sweep(g, r, t, 2, 140, 90, Ink(130, 255, 246, 190));
                    Drift(g, r, t, 24, -6, 10, 1, 0, Spark(Ink(255, 255, 240, 150)));
                    break;
                case Motion.Gauss: Gauss(g, r, t, now.Good); break;
                case Motion.Scrap:
                    Drift(g, r, t, 74, 13, 18, 4.2f, 110, ScrapShape);
                    Drift(g, r, t, 34, 26, -16, 0.9f, 0, Spark(Ink(255, 255, 206, 70)));
                    break;
                case Motion.Warp:
                    Drift(g, r, t, 26, -12, 26, 1.2f, 0, Spark(Ink(255, 255, 70, 24)));
                    Wisps(g, r, t, 150, Ink(255, 170, 30, 200), Ink(255, 255, 40, 20));
                    break;
                case Motion.Leaves:
                    Blow(g, r, t, 32, 34, 12, 6.2f, 80, LeafShape);
                    Gusts(g, r, t);
                    break;
                case Motion.Lightning:
                    Rising(g, r, t);
                    Bolts(g, r, t);
                    break;
                case Motion.Sea:
                    Drift(g, r, t, 40, -9, 6, 2, 0, Bubble);
                    Water(g, r, t, 5.5f, 0.10f, 1.5f, Ink(205, 20, 90, 152));
                    Water(g, r, t, 3.5f, 0.14f, -2.0f, Ink(225, 44, 150, 210));
                    break;
                case Motion.Birds: Birds(g, r, t); break;
                case Motion.Wisteria:
                    Ribbon(g, r, t);
                    Drift(g, r, t, 20, 9, 24, 3.4f, 60, Petal(Ink(255, 214, 172, 255), Ink(255, 172, 120, 236)));
                    break;
                case Motion.Wisps:
                    Wisps(g, r, t, 105, Ink(255, 50, 130, 255), Ink(255, 255, 40, 96));
                    Drift(g, r, t, 36, -10, 12, 0.9f, 0, Spark(Ink(255, 150, 130, 255)));
                    break;
                case Motion.Hexes: Hexes(g, r, t); break;
            }
        }

        // Ones and zeros running along the plate, with bright pulses on the lines above and below them.
        static void Code(Graphics g, RectangleF r, double t, Color c)
        {
            using (var f = Fonts.Make(Fonts.Machine, 8))
                for (int row = 0; row < 3; row++)
                {
                    float speed = 14 + row * 7, step = 11, length = r.Width + step * 2;
                    int n = (int)(length / step);
                    for (int i = 0; i < n; i++)
                    {
                        double way = i / (double)n + t * speed / length;
                        int lap = (int)Math.Floor(way);
                        if (Luck(i + row * 100, lap) < 0.5f) continue; // gaps in the stream
                        float x = r.X - step + (float)(way - lap) * length;
                        using (var b = new SolidBrush(Color.FromArgb(60 + (int)(100 * Luck(i, row)), c)))
                            g.DrawString(Luck(i + lap, row + 9) < 0.5f ? "0" : "1", f, b, x, r.Y + 1 + row * (r.Height - 13) / 2, StringFormat.GenericTypographic);
                    }
                }
            foreach (bool top in new[] { true, false }) Pulse(g, r, t + (top ? 0 : 1.7), top ? r.Y + 1.5f : r.Bottom - 1.5f, 120, c);
        }

        static void Pulse(Graphics g, RectangleF r, double t, float y, float speed, Color c)
        {
            float x = r.X - 40 + (float)(t * speed % (r.Width + 80));
            using (var b = new LinearGradientBrush(new RectangleF(x - 31, y - 2, 62, 4), Color.FromArgb(0, c), Color.FromArgb(235, c), 0f)) g.FillRectangle(b, x - 30, y - 1, 60, 2);
            Put(g, x + 30, y, 0, 1, 1.4f, 0, 1, Spark(c));
        }

        static void Tracers(Graphics g, RectangleF r, double t)
        {
            for (int i = 0; i < 4; i++)
            {
                float every = 2.2f + i * 0.7f, length = 34;
                int shot = (int)(t / every);
                float x = r.X - length + (float)(t % every) * 520, y = r.Y + 3 + Luck(shot, i) * (r.Height - 6);
                if (x > r.Right) continue;
                using (var glow = new Pen(Ink(80, 255, 70, 30), 4)) g.DrawLine(glow, x, y, x + length, y);
                using (var b = new LinearGradientBrush(new RectangleF(x - 1, y - 2, length + 2, 4), Ink(0, 255, 120, 50), Ink(255, 255, 226, 180), 0f)) g.FillRectangle(b, x, y - 0.8f, length, 1.6f);
            }
            // Smoke of the battle.
            for (int i = 0; i < 5; i++)
            {
                float w = 90 + 60 * Luck(i, 2), x = r.X - w + (float)((Luck(i, 1) + t * 0.012 * (1 + Luck(i, 3))) % 1) * (r.Width + 2 * w);
                using (var b = new SolidBrush(Ink(16, 236, 234, 210))) for (int k = 1; k < 4; k++) g.FillEllipse(b, x - w * k / 6, r.Y + r.Height * 0.2f - k * 2, w * k / 3, r.Height * 0.4f + k * 5);
            }
        }

        static void Gauss(Graphics g, RectangleF r, double t, Color c)
        {
            Sweep(g, r, t, 1.5f, 110, 46, Color.FromArgb(120, c));
            for (int i = 0; i < Math.Max(2, r.Width / 95); i++)
            {
                // A light that climbs between the plates and turns along them.
                double way = (Luck(i, 1) + t * 0.22 * (0.7 + 0.6 * Luck(i, 2))) % 1;
                float x = r.X + 30 + 46 * (int)(Luck(i, 3) * r.Width / 46), run = (float)way * (r.Height + 40), y = r.Bottom - Math.Min(run, r.Height - 2);
                x += Math.Max(0, run - r.Height + 2);
                using (var pen = new Pen(Color.FromArgb(190, c), 1.2f)) { if (run < r.Height) g.DrawLine(pen, x, y, x, y + 9); else g.DrawLine(pen, x - 9, y, x, y); }
                Put(g, x, y, 0, 1, 1.3f, i, 1, Spark(c));
            }
        }

        // Thin lines of wind.
        static void Gusts(Graphics g, RectangleF r, double t)
        {
            for (int i = 0; i < Math.Max(2, r.Width / 170); i++)
            {
                float x = r.X - 90 + (float)((Luck(i, 11) + t * 70 / (r.Width + 180)) % 1) * (r.Width + 180), y = r.Y + 5 + Luck(i, 12) * (r.Height - 12);
                using (var pen = new Pen(Ink(105, 255, 250, 236), 0.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawBezier(pen, x, y, x + 20, y - 4, x + 36, y + 4, x + 58, y);
                    g.DrawArc(pen, x + 53, y - 6, 9, 6, 90, -250);
                }
            }
        }

        // Streaks of energy going up.
        static void Rising(Graphics g, RectangleF r, double t)
        {
            int n = (int)(r.Width / 12);
            for (int i = 0; i < n; i++)
            {
                double way = Luck(i, 1) + t * (0.7 + 0.8 * Luck(i, 2));
                int lap = (int)Math.Floor(way);
                float up = (float)(way - lap), x = r.X + r.Width * (i + Luck(i, lap % 60 + 3)) / n, len = 7 + 9 * Luck(i, 5), y = r.Bottom + len - up * (r.Height + len * 2);
                using (var pen = new Pen(Ink((int)(190 * (1 - up)), 255, 226, 80), 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, x, y, x, y + len);
            }
        }

        static void Bolts(Graphics g, RectangleF r, double t)
        {
            for (int i = 0; i < 3; i++)
            {
                float every = 1.9f + i * 0.8f;
                int strike = (int)(t / every);
                float since = (float)(t % every);
                if (since > 0.34f) continue;
                float shown = 1 - since / 0.34f, x = r.X + Luck(strike, i) * Math.Max(1, r.Width - 90);
                var pts = new List<PointF>();
                for (int k = 0; k < 9; k++) pts.Add(new PointF(x + k * 11, r.Y + 2 + Luck(strike * 9 + k, i + 20) * (r.Height - 4)));
                foreach (bool glow in new[] { true, false })
                    using (var pen = new Pen(glow ? Ink((int)(110 * shown), 255, 220, 60) : Ink((int)(255 * shown), 255, 254, 220), glow ? 5 : 1.4f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            }
        }

        static void Water(Graphics g, RectangleF r, double t, float height, float bend, float speed, Color c)
        {
            var pts = new List<PointF>();
            for (float x = r.X - 4; x <= r.Right + 4; x += 4) pts.Add(new PointF(x, r.Bottom - height - Sin(x * bend + t * speed) * 2.2f - Sin(x * bend * 0.37 + t * speed * 0.6) * 1.4f));
            PointF[] top = pts.ToArray();
            pts.Add(new PointF(r.Right + 4, r.Bottom + 2));
            pts.Add(new PointF(r.X - 4, r.Bottom + 2));
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts.ToArray());
            using (var foam = new Pen(Ink(215, 232, 248, 255), 1.1f)) g.DrawLines(foam, top);
        }

        // A stroke of water that runs through the bar like a sword cut.
        static void Ribbon(Graphics g, RectangleF r, double t)
        {
            float length = 170, x = r.X - length + (float)(t * 95 % (r.Width + length * 2 + 150));
            if (x > r.Right) return;
            foreach (int band in new[] { 0, 1, 2 })
            {
                var pts = new PointF[24];
                for (int k = 0; k < pts.Length; k++)
                {
                    float at = k / 23f;
                    pts[k] = new PointF(x + at * length, r.Y + r.Height / 2 + Sin(at * 7 + t * 3) * (r.Height * 0.30f) * at + band * 2.6f - 2.6f);
                }
                Color c = band == 0 ? Ink(255, 230, 248, 255) : band == 1 ? Ink(255, 70, 178, 244) : Ink(255, 30, 100, 206);
                using (var b = new LinearGradientBrush(new RectangleF(x - 2, r.Y, length + 4, r.Height), Color.FromArgb(0, c), Color.FromArgb(215, c), 0f))
                using (var pen = new Pen(b, 2.6f) { LineJoin = LineJoin.Round, EndCap = LineCap.Round }) g.DrawCurve(pen, pts);
            }
        }

        static void Birds(Graphics g, RectangleF r, double t)
        {
            // Steam behind, then birds that fly over the walls.
            for (int i = 0; i < Math.Max(3, r.Width / 90); i++)
            {
                float up = (float)((Luck(i, 1) + t * 0.10 * (0.7 + Luck(i, 2))) % 1), x = r.X + r.Width * Luck(i, 3) + up * 26, size = 10 + up * 26;
                using (var b = new SolidBrush(Ink((int)(44 * (1 - up)), 255, 255, 250)))
                {
                    g.FillEllipse(b, x - size / 2, r.Bottom - up * r.Height - size / 3, size, size * 0.6f);
                    g.FillEllipse(b, x - size / 4, r.Bottom - up * r.Height - size / 1.8f, size * 0.8f, size * 0.6f);
                }
            }
            for (int i = 0; i < Math.Max(2, r.Width / 110); i++)
            {
                float x = r.X - 14 + (float)((Luck(i, 6) + t * (24 + 14 * Luck(i, 7)) / (r.Width + 28)) % 1) * (r.Width + 28);
                float y = r.Y + 6 + Luck(i, 8) * (r.Height - 13) + Sin(t * 1.1 + i * 2) * 2.5f, flap = Sin(t * 9 + i * 1.7) * 3.4f, u = 4.6f + 2 * Luck(i, 9);
                using (var pen = new Pen(i % 2 == 0 ? Ink(235, 246, 246, 240) : Ink(235, 122, 182, 240), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawBezier(pen, x - u * 1.5f, y - flap, x - u, y - flap - 1.6f, x - u * 0.5f, y - 1.4f, x, y);
                    g.DrawBezier(pen, x, y, x + u * 0.5f, y - 1.4f, x + u, y - flap - 1.6f, x + u * 1.5f, y - flap);
                }
            }
        }

        // Balls of energy with a tail, in two colours that pass each other.
        static void Wisps(Graphics g, RectangleF r, double t, float gap, Color one, Color two)
        {
            for (int i = 0; i < Math.Max(2, r.Width / gap); i++)
            {
                bool right = i % 2 == 0;
                Color c = right ? one : two;
                float way = (float)((Luck(i, 1) + t * (20 + 16 * Luck(i, 2)) / (r.Width + 80)) % 1) * (r.Width + 80);
                for (int k = 9; k >= 0; k--)
                {
                    float along = way - k * 3.6f, x = right ? r.X - 40 + along : r.Right + 40 - along;
                    float y = r.Y + r.Height / 2 + Sin(along * 0.055 + i * 1.9) * r.Height * 0.36f, size = 5.6f - k * 0.5f;
                    using (var b = new SolidBrush(Color.FromArgb(24 + (9 - k) * 7, c))) g.FillEllipse(b, x - size, y - size, 2 * size, 2 * size);
                    if (k == 0) using (var b = new SolidBrush(Color.FromArgb(230, Painter.Blend(c, Color.White, 0.65f)))) g.FillEllipse(b, x - 2, y - 2, 4, 4);
                }
            }
        }

        // A ring that spreads through the cells of the barrier.
        static void Hexes(Graphics g, RectangleF r, double t)
        {
            const float every = 3.2f;
            int hit = (int)(t / every);
            float reach = (float)(t % every) * 190, cx = r.X + (0.15f + 0.7f * Luck(hit, 1)) * r.Width, cy = r.Y + r.Height / 2;
            for (int row = 0; r.Y + row * 10.4f < r.Bottom + 7; row++)
                for (float x = r.X + row % 2 * 6; x < r.Right + 6; x += 12)
                {
                    float y = r.Y + row * 10.4f, far = Math.Abs((float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - reach), shown = Math.Max(0, 1 - far / 34) * Math.Max(0, 1 - reach / 560);
                    if (shown < 0.04f) continue;
                    var six = new PointF[6];
                    for (int k = 0; k < 6; k++) six[k] = new PointF(x + (float)Math.Cos(k * Math.PI / 3 + Math.PI / 6) * 6.3f, y + Sin(k * Math.PI / 3 + Math.PI / 6) * 6.3f);
                    using (var b = new SolidBrush(Ink((int)(120 * shown), 255, 150, 40))) g.FillPolygon(b, six);
                    using (var pen = new Pen(Ink((int)(240 * shown), 255, 200, 110), 1)) g.DrawPolygon(pen, six);
                }
            Pulse(g, r, t, r.Bottom - 1, 150, Theme.Now.Good);
        }
    }
}
