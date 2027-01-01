// The window on the desktop: timer tiles, from one up to 3x3.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TallyPane
{
    sealed class Widget : Form
    {
        const int TileW = 146, TileH = 90, Gap = 8, Edge = 10, HeadH = 36, MinW = 220;
        // Tile i: i * 2 is Start, i * 2 + 1 is Pause.
        const int HitNone = -1, HitAdd = 100, HitCalendar = 101, HitHide = 102;
        static readonly int[] HeadHits = { HitAdd, HitCalendar, HitHide };

        readonly Tracker tracker;
        readonly Font title = Theme.Semi(12), digits = Theme.Semi(25), button = Theme.Semi(12), head = Theme.Font(12, FontStyle.Regular);
        readonly ToolTip tip = new ToolTip();
        readonly ContextMenu menu = new ContextMenu();
        List<TimerInfo> tiles = new List<TimerInfo>();
        int cols = 1, rows = 1, width = MinW;
        int hover = HitNone, pressed = HitNone;
        int menuTimer;
        string tipText = "";
        bool dragging; Point dragFrom;
        bool raised;

        public bool IsRaised { get { return raised; } }
        public event Action<int> StartClicked, RenameClicked, DeleteClicked, EraseClicked;
        public event Action PauseClicked, AddClicked, CalendarClicked, HideClicked, Moved;
        public string Warning;

        public Widget(Tracker tracker)
        {
            this.tracker = tracker;
            Text = Program.Name;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Back;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            ApplyLanguage();
            Rebuild();
        }

        public void ApplyLanguage()
        {
            menu.MenuItems.Clear();
            menu.MenuItems.Add(Lang.T("Rename\u2026"), delegate { Fire(RenameClicked, menuTimer); });
            menu.MenuItems.Add(Lang.T("Delete\u2026"), delegate { Fire(DeleteClicked, menuTimer); });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(Lang.T("Erase with history\u2026"), delegate { Fire(EraseClicked, menuTimer); });
            Invalidate();
        }

        /// Rereads the list of timers and fits the window to it.
        public void Rebuild()
        {
            tiles = tracker.Journal.Active();
            int n = tiles.Count;
            cols = n <= 3 ? Math.Max(1, n) : n == 4 ? 2 : 3;
            rows = Math.Max(1, (n + cols - 1) / cols);
            width = Math.Max(MinW, Edge * 2 + cols * TileW + (cols - 1) * Gap);
            ClientSize = new Size(Theme.S(width), Theme.S(HeadH + rows * TileH + (rows - 1) * Gap + Edge));
            hover = pressed = HitNone;
            Invalidate();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80 | 0x08000000;  // not in Alt+Tab, never takes focus
                p.ExStyle &= ~0x40000;           // no taskbar button
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        /// true: the desktop is raised (Win+D), so show above it. false: lie beneath every window.
        public void SetRaised(bool up)
        {
            if (!IsHandleCreated || up == raised) return;
            raised = up;
            if (up) Native.SetZ(Handle, Native.TopMost); else Sink();
        }

        public void Sink()
        {
            raised = false;
            Native.SetZ(Handle, Native.NoTopMost);
            Native.SetZ(Handle, Native.Bottom);
        }

        protected override void WndProc(ref Message m)
        {
            if (Native.IsWindows)
            {
                if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // WM_MOUSEACTIVATE: do not activate
                if (m.Msg == 0x46 && !raised) // WM_WINDOWPOSCHANGING: always at the bottom
                {
                    Native.WindowPos p = (Native.WindowPos)Marshal.PtrToStructure(m.LParam, typeof(Native.WindowPos));
                    p.after = Native.Bottom;
                    p.flags &= ~Native.NoZOrder;
                    Marshal.StructureToPtr(p, m.LParam, false);
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Fire(HideClicked); }
            base.OnFormClosing(e);
        }

        static void Fire(Action a) { if (a != null) a(); }
        static void Fire(Action<int> a, int id) { if (a != null) a(id); }

        static Rectangle R(float x, float y, float w, float h) { return new Rectangle(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h)); }

        int TileWidth { get { return tiles.Count <= 1 ? width - Edge * 2 : TileW; } }
        int TileX(int i) { return Edge + i % cols * (TileW + Gap); }
        int TileY(int i) { return HeadH + i / cols * (TileH + Gap); }
        Rectangle TileRect(int i) { return R(TileX(i), TileY(i), TileWidth, TileH); }

        Rectangle HitRect(int hit)
        {
            if (hit >= HitAdd) return R(width - 6 - 30 * (HitHide - hit + 1), 5, 28, 26);
            int i = hit / 2, w = (TileWidth - 16 - 6) / 2;
            return R(TileX(i) + 8 + hit % 2 * (w + 6), TileY(i) + 57, w, 26);
        }

        bool Usable(int hit)
        {
            if (hit == HitAdd) return tiles.Count < Journal.MaxActive;
            if (hit >= HitAdd) return true;
            bool runs = tracker.Running == tiles[hit / 2].Id;
            return hit % 2 == 0 ? !runs : runs;
        }

        int HitTest(Point p)
        {
            foreach (int h in HeadHits) if (HitRect(h).Contains(p)) return h;
            for (int i = 0; i < tiles.Count * 2; i++) if (HitRect(i).Contains(p)) return i;
            return HitNone;
        }

        int TileAt(Point p)
        {
            for (int i = 0; i < tiles.Count; i++) if (TileRect(i).Contains(p)) return i;
            return -1;
        }

        /// Only the running tile is repainted every second.
        public void RefreshRunning()
        {
            for (int i = 0; i < tiles.Count; i++) if (tiles[i].Id == tracker.Running) Invalidate(TileRect(i));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Back);
            Theme.Prepare(g);
            if (e.ClipRectangle.Top < Theme.S(HeadH))
            {
                string left = Warning ?? TimeText.DayMonth(tracker.Today);
                Theme.WriteName(g, left, head, Warning != null ? Theme.Danger : Theme.Muted, R(11, 5, width - 6 - 90 - 14, 26), StringAlignment.Near);
                foreach (int h in HeadHits) DrawHeadButton(g, h);
            }
            for (int i = 0; i < tiles.Count; i++) if (e.ClipRectangle.IntersectsWith(TileRect(i))) DrawTile(g, i);
            if (tiles.Count == 0)
            {
                Theme.Write(g, Lang.T("No timers yet."), title, Theme.Text, R(Edge, HeadH + 22, width - Edge * 2, 20), StringAlignment.Center);
                Theme.Write(g, Lang.T("Add the first one with +"), head, Theme.Muted, R(Edge, HeadH + 44, width - Edge * 2, 20), StringAlignment.Center);
            }
            if (!Native.IsWindows || Environment.OSVersion.Version.Build < 22000)
                using (Pen p = new Pen(Theme.Line)) { g.SmoothingMode = SmoothingMode.None; g.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
        }

        void DrawHeadButton(Graphics g, int hit)
        {
            Rectangle r = HitRect(hit);
            bool on = Usable(hit), hot = hover == hit && on;
            if (hot) Theme.Fill(g, r, Theme.S(6), Theme.Raised);
            float u = Theme.Scale, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (Pen p = new Pen(hot ? Theme.Text : on ? Theme.Muted : Theme.Line, 1.5f * u))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                if (hit == HitAdd) { g.DrawLine(p, cx - 5.5f * u, cy, cx + 5.5f * u, cy); g.DrawLine(p, cx, cy - 5.5f * u, cx, cy + 5.5f * u); return; }
                if (hit == HitHide) { g.DrawLine(p, cx - 5 * u, cy + 3 * u, cx + 5 * u, cy + 3 * u); return; }
                g.DrawRectangle(p, cx - 6 * u, cy - 5 * u, 12 * u, 11 * u);
                g.DrawLine(p, cx - 6 * u, cy - 1.5f * u, cx + 6 * u, cy - 1.5f * u);
                g.DrawLine(p, cx - 3 * u, cy - 7 * u, cx - 3 * u, cy - 5 * u);
                g.DrawLine(p, cx + 3 * u, cy - 7 * u, cx + 3 * u, cy - 5 * u);
            }
        }

        void DrawTile(Graphics g, int i)
        {
            TimerInfo t = tiles[i];
            Rectangle r = TileRect(i);
            bool runs = tracker.Running == t.Id;
            Theme.Fill(g, r, Theme.S(9), runs ? Theme.ActiveBack(t.Color) : Theme.Panel);
            if (runs) Theme.Stroke(g, new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), Theme.S(9), Theme.Accent[t.Color], Theme.Scale);
            Theme.WriteName(g, t.Name, title, Theme.Accent[t.Color], new RectangleF(r.X + Theme.S(4), r.Y + Theme.S(4), r.Width - Theme.S(8), Theme.S(19)), StringAlignment.Center);
            Theme.Write(g, TimeText.Full(tracker.Get(tracker.Today, t.Id)), digits, runs ? Color.White : Theme.Text,
                new RectangleF(r.X, r.Y + Theme.S(22), r.Width, Theme.S(33)), StringAlignment.Center);
            DrawButton(g, i * 2, Lang.T("Start"), t.Color);
            DrawButton(g, i * 2 + 1, Lang.T("Pause"), t.Color);
        }

        void DrawButton(Graphics g, int hit, string text, int color)
        {
            Rectangle r = HitRect(hit);
            if (Usable(hit))
            {
                Color c = Theme.Accent[color];
                if (pressed == hit) c = ControlPaint.Dark(c, 0.02f);
                else if (hover == hit) c = ControlPaint.Light(c, 0.5f);
                Theme.Fill(g, r, Theme.S(6), c);
                Theme.Write(g, text, button, Theme.Ink, r, StringAlignment.Center);
            }
            else
            {
                bool onColor = tracker.Running == tiles[hit / 2].Id; // faint text gets lost on the colored background
                Theme.Stroke(g, new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), Theme.S(6), onColor ? Theme.Faint : Theme.Line, 1);
                Theme.Write(g, text, button, onColor ? Theme.Muted : Theme.Faint, r, StringAlignment.Center);
            }
        }

        string TipFor(Point p, int hit)
        {
            if (hit == HitAdd) return Usable(hit) ? Lang.T("Add a timer") : string.Format(Lang.T("{0} timers is the maximum"), Journal.MaxActive);
            if (hit == HitCalendar) return Lang.T("Calendar");
            if (hit == HitHide) return Lang.T("Hide to tray");
            int i = hit == HitNone ? TileAt(p) : -1; // the tooltip shows over the name only, so it never covers the time
            return i >= 0 && p.Y < TileRect(i).Y + Theme.S(23) ? tiles[i].Name + "\n" + Lang.T("Right-click to rename or delete") : "";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                Point s = PointToScreen(e.Location);
                Location = new Point(s.X - dragFrom.X, s.Y - dragFrom.Y);
                return;
            }
            int h = HitTest(e.Location);
            string t = TipFor(e.Location, h);
            if (t != tipText) { tipText = t; tip.SetToolTip(this, t); }
            if (h == hover) return;
            hover = h;
            Cursor = h != HitNone && Usable(h) ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { hover = HitNone; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            pressed = HitTest(e.Location);
            if (pressed == HitNone) { dragging = true; dragFrom = e.Location; }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && !dragging)
            {
                int i = TileAt(e.Location);
                if (i < 0) return;
                menuTimer = tiles[i].Id;
                Native.Activate(Handle);
                menu.Show(this, e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            int was = pressed, h = HitTest(e.Location);
            pressed = HitNone;
            if (dragging) { dragging = false; Fire(Moved); return; }
            if (was != HitNone && was == h && Usable(h))
            {
                if (h >= HitAdd) hover = HitNone;
                if (h == HitAdd) Fire(AddClicked);
                else if (h == HitCalendar) Fire(CalendarClicked);
                else if (h == HitHide) Fire(HideClicked);
                else if (h % 2 == 0) Fire(StartClicked, tiles[h / 2].Id);
                else Fire(PauseClicked);
                Cursor = Cursors.Default;
            }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { title.Dispose(); digits.Dispose(); button.Dispose(); head.Dispose(); tip.Dispose(); menu.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
