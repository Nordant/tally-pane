// Colors, fonts, icons.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TallyPane
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(24, 27, 36);
        public static readonly Color Panel = Color.FromArgb(34, 38, 50);
        public static readonly Color Raised = Color.FromArgb(47, 53, 69);
        public static readonly Color Line = Color.FromArgb(62, 69, 88);
        public static readonly Color Text = Color.FromArgb(236, 238, 244);
        public static readonly Color Muted = Color.FromArgb(158, 166, 186);
        public static readonly Color Faint = Color.FromArgb(104, 112, 133);
        public static readonly Color Ink = Color.FromArgb(18, 21, 30); // text on colored buttons
        public static readonly Color Danger = Color.FromArgb(255, 132, 112);
        // Nine timer colors, ordered so that neighbors are easy to tell apart.
        public static readonly Color[] Accent = {
            Color.FromArgb(122, 170, 255), Color.FromArgb(255, 132, 112), Color.FromArgb(104, 211, 145),
            Color.FromArgb(246, 196, 83), Color.FromArgb(190, 150, 255), Color.FromArgb(72, 207, 222),
            Color.FromArgb(247, 140, 200), Color.FromArgb(190, 219, 99), Color.FromArgb(214, 184, 160) };
        public static Color ActiveBack(int color)
        {
            Color a = Accent[color];
            return Color.FromArgb(Back.R + (a.R - Back.R) * 24 / 100, Back.G + (a.G - Back.G) * 24 / 100, Back.B + (a.B - Back.B) * 24 / 100);
        }

        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        public static Font Font(float px, FontStyle style) { return new Font("Segoe UI", px * Scale, style, GraphicsUnit.Pixel); }
        public static Font Semi(float px) { return new Font("Segoe UI Semibold", px * Scale, FontStyle.Regular, GraphicsUnit.Pixel); }

        public static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            using (GraphicsPath p = Round(r, rad)) using (Pen b = new Pen(c, w)) g.DrawPath(b, p);
        }

        public static void Write(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h)
        {
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            using (SolidBrush b = new SolidBrush(c))
            {
                sf.Alignment = h; sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                sf.Trimming = StringTrimming.None;
                g.DrawString(s, f, b, r, sf);
            }
        }

        /// A name that may not fit: trimmed with an ellipsis.
        public static void WriteName(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h)
        {
            using (StringFormat sf = new StringFormat())
            using (SolidBrush b = new SolidBrush(c))
            {
                sf.Alignment = h; sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags |= StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(s, f, b, r, sf);
            }
        }

        /// Tray icon. color < 0: gray pause sign. Otherwise a clock in the running timer's color.
        public static Icon TrayIcon(int color, int size)
        {
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Color c = color < 0 ? Color.FromArgb(150, 156, 172) : Accent[color];
                    float u = size / 16f;
                    using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, 0.5f * u, 0.5f * u, 15 * u, 15 * u);
                    using (Pen p = new Pen(Color.FromArgb(20, 23, 31), 1.9f * u))
                    {
                        p.StartCap = p.EndCap = LineCap.Round;
                        if (color < 0)
                        {
                            g.DrawLine(p, 6 * u, 5.2f * u, 6 * u, 10.8f * u);
                            g.DrawLine(p, 10 * u, 5.2f * u, 10 * u, 10.8f * u);
                        }
                        else g.DrawLines(p, new PointF[] { new PointF(8 * u, 4 * u), new PointF(8 * u, 8.3f * u), new PointF(11 * u, 10.3f * u) });
                    }
                }
                IntPtr h = bmp.GetHicon();
                using (Icon tmp = Icon.FromHandle(h))
                {
                    Icon copy = (Icon)tmp.Clone();
                    if (!Native.IsWindows) return copy;
                    // Clone shares the same handle, so make a real copy through a stream.
                    using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                    {
                        WriteIco(bmp, ms);
                        ms.Position = 0;
                        copy.Dispose();
                        Native.FreeIcon(h);
                        return new Icon(ms, size, size);
                    }
                }
            }
        }

        static void WriteIco(Bitmap bmp, System.IO.Stream to)
        {
            int n = bmp.Width, mask = ((n + 31) / 32) * 4 * n, data = 40 + n * n * 4 + mask;
            System.IO.BinaryWriter w = new System.IO.BinaryWriter(to);
            w.Write((short)0); w.Write((short)1); w.Write((short)1);
            w.Write((byte)n); w.Write((byte)n); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(data); w.Write(22);
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) w.Write(bmp.GetPixel(x, y).ToArgb());
            w.Write(new byte[mask]);
            w.Flush();
        }
    }
}
