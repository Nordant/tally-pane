// Calendar: month grid, totals, times for the selected day and manual corrections.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TallyPane
{
    sealed class MonthGrid : Control
    {
        readonly Tracker tracker;
        readonly Font small = Theme.Font(11.5f, FontStyle.Regular), day = Theme.Semi(13), total = Theme.Semi(16);
        static readonly string[] Names = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        int hover = -1;
        public DateTime Month { get; set; }
        public DateTime Selected { get; set; }
        public event Action SelectionChanged;

        public MonthGrid(Tracker t)
        {
            tracker = t;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            AccessibleName = Lang.T("Month calendar");
        }

        DateTime First { get { return Month.AddDays(-(((int)Month.DayOfWeek + 6) % 7)); } }
        int HeadH { get { return Theme.S(24); } }
        Rectangle Cell(int i)
        {
            int cw = Width / 7, ch = (Height - HeadH) / 6, gap = Theme.S(4);
            return new Rectangle(i % 7 * cw, HeadH + i / 7 * ch, cw - gap, ch - gap);
        }
        int At(Point p)
        {
            for (int i = 0; i < 42; i++) if (Cell(i).Contains(p)) return i;
            return -1;
        }
        bool Usable(int i) { DateTime d = First.AddDays(i); return d.Month == Month.Month && d.Year == Month.Year && d <= tracker.Today; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Back);
            Theme.Prepare(g);
            int cw = Width / 7;
            for (int i = 0; i < 7; i++)
                Theme.Write(g, Lang.T(Names[i]), small, Theme.Muted, new RectangleF(i * cw + Theme.S(8), 0, cw - Theme.S(16), HeadH - Theme.S(4)), StringAlignment.Near);
            for (int i = 0; i < 42; i++)
            {
                DateTime d = First.AddDays(i);
                if (d.Month != Month.Month) continue;
                Rectangle r = Cell(i);
                long sum = tracker.Journal.DayTotal(d);
                bool has = sum > 0, sel = d == Selected, future = d > tracker.Today;
                Color back = has ? Theme.Raised : Theme.Panel;
                if (future) back = Theme.Back;
                else if (i == hover && !sel) back = ControlPaint.Light(back, 0.15f);
                Theme.Fill(g, r, Theme.S(7), back);
                if (sel) Theme.Stroke(g, new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), Theme.S(7), Theme.Text, 2 * Theme.Scale);
                int pad = Theme.S(8);
                bool today = d == tracker.Today;
                Theme.Write(g, d.Day.ToString(), day, future ? Theme.Faint : today ? Theme.Text : Theme.Muted,
                    new RectangleF(r.X + pad, r.Y + Theme.S(5), r.Width - pad * 2, Theme.S(16)), StringAlignment.Near);
                if (today) Theme.Write(g, Lang.T("today"), small, Theme.Muted, new RectangleF(r.X + pad, r.Y + Theme.S(5), r.Width - pad * 2, Theme.S(16)), StringAlignment.Far);
                if (!has) continue;
                Theme.Write(g, TimeText.Short(sum), total, Theme.Text, new RectangleF(r.X + pad, r.Y + Theme.S(21), r.Width - pad * 2, Theme.S(20)), StringAlignment.Near);
                DrawBar(g, d, sum, r.X + pad, r.Bottom - Theme.S(8), r.Width - pad * 2, Theme.S(3));
            }
        }

        /// Bar showing each timer's share of the day.
        void DrawBar(Graphics g, DateTime d, long sum, float x, float y, float w, float h)
        {
            List<TimerInfo> parts = tracker.Journal.Timers.FindAll(delegate(TimerInfo t) { return tracker.Get(d, t.Id) >= 1000; });
            float gap = Theme.S(2), min = Theme.S(2), free = w - gap * (parts.Count - 1) - min * parts.Count;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            foreach (TimerInfo t in parts)
            {
                float pw = min + Math.Max(0, free) * (tracker.Get(d, t.Id) / 1000 * 1000) / sum;
                using (SolidBrush b = new SolidBrush(Theme.Accent[t.Color])) g.FillRectangle(b, x, y, pw, h);
                x += pw + gap;
            }
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        }

        void Choose(DateTime d)
        {
            if (d > tracker.Today) return;
            Selected = d;
            Month = new DateTime(d.Year, d.Month, 1);
            Invalidate();
            if (SelectionChanged != null) SelectionChanged();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = At(e.Location);
            if (i >= 0 && Usable(i)) Choose(First.AddDays(i));
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = At(e.Location);
            if (i >= 0 && !Usable(i)) i = -1;
            if (i != hover) { hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -7 : e.KeyCode == Keys.Down ? 7 : 0;
            if (step != 0) { Choose(Selected.AddDays(step)); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { small.Dispose(); day.Dispose(); total.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// One timer on the selected day: color, name, and its time or an edit box.
    sealed class DayRow : Control
    {
        public readonly TimerInfo Timer;
        public readonly TextBox Box;
        public string Before;
        readonly Font name = Theme.Font(13, FontStyle.Regular), time = Theme.Semi(15);
        string shown = "";

        public DayRow(TimerInfo t, bool edit, string value)
        {
            Timer = t;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            shown = Before = value;
            if (!edit) return;
            Box = Ui.Box(this, 8, 15);
            Box.Text = value;
            Box.AccessibleName = t.Name;
            Box.TextAlign = HorizontalAlignment.Right;
        }

        public void Show(string value) { if (shown != value) { shown = value; Invalidate(); } }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Box != null) Box.SetBounds(Width - Theme.S(88), (Height - Box.Height) / 2, Theme.S(84), Box.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Panel);
            Theme.Prepare(g);
            int right = Theme.S(88);
            Theme.Fill(g, new RectangleF(0, Height / 2f - Theme.S(5), Theme.S(10), Theme.S(10)), Theme.S(3), Theme.Accent[Timer.Color]);
            Theme.WriteName(g, Timer.Name, name, Timer.Active ? Theme.Text : Theme.Muted, new RectangleF(Theme.S(14), 0, Width - right - Theme.S(18), Height), StringAlignment.Near);
            if (Box == null) Theme.Write(g, shown, time, Theme.Text, new RectangleF(Width - right, 0, right - Theme.S(4), Height), StringAlignment.Far);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { name.Dispose(); time.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// Month totals per timer; doubles as the legend for the bar colors.
    sealed class MonthLegend : Control
    {
        const int Cols = 3, MaxRows = 4;
        readonly Tracker tracker;
        readonly Font name = Theme.Font(12.5f, FontStyle.Regular), time = Theme.Semi(12.5f);
        public DateTime Month { get; set; }

        public MonthLegend(Tracker t)
        {
            tracker = t;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Back);
            Theme.Prepare(g);
            Dictionary<int, long> sums = new Dictionary<int, long>();
            foreach (KeyValuePair<DateTime, Dictionary<int, long>> d in tracker.Journal.Days)
                if (d.Key.Year == Month.Year && d.Key.Month == Month.Month)
                    foreach (KeyValuePair<int, long> v in d.Value)
                    {
                        long s;
                        sums.TryGetValue(v.Key, out s);
                        sums[v.Key] = s + v.Value / 1000 * 1000;
                    }
            List<TimerInfo> list = tracker.Journal.Timers.FindAll(delegate(TimerInfo t) { long s; return sums.TryGetValue(t.Id, out s) && s > 0; });
            int cw = Width / Cols, rh = Theme.S(22), shown = list.Count <= Cols * MaxRows ? list.Count : Cols * MaxRows - 1;
            for (int i = 0; i < shown; i++)
            {
                int x = i % Cols * cw, y = i / Cols * rh, tw = Theme.S(66);
                Theme.Fill(g, new RectangleF(x, y + Theme.S(6), Theme.S(10), Theme.S(10)), Theme.S(3), Theme.Accent[list[i].Color]);
                Theme.WriteName(g, list[i].Name, name, Theme.Muted, new RectangleF(x + Theme.S(13), y, cw - tw - Theme.S(32), rh), StringAlignment.Near);
                Theme.Write(g, TimeText.Full(sums[list[i].Id]), time, Theme.Text, new RectangleF(x + cw - tw - Theme.S(18), y, tw, rh), StringAlignment.Far);
            }
            if (shown < list.Count)
                Theme.Write(g, string.Format(Lang.T("and {0} more, all in Excel"), list.Count - shown), name, Theme.Muted, new RectangleF((Cols - 1) * cw, (MaxRows - 1) * rh, cw, rh), StringAlignment.Near);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { name.Dispose(); time.Dispose(); }
            base.Dispose(disposing);
        }
    }

    sealed class CalendarWindow : Form
    {
        const int H = 606, SideX = 592, SideW = 280;
        readonly Tracker tracker;
        readonly MonthGrid grid;
        readonly MonthLegend legend;
        readonly Panel list;
        readonly Label month, monthTotal, message, dayTitle, daySub, dayTotal;
        readonly Button next, edit, save, cancel;
        readonly List<DayRow> rows = new List<DayRow>();
        string rowsKey, status = "";
        bool editing;
        DateTime editDay;

        public event Action Edited, OpenExcel;

        public CalendarWindow(Tracker t, Icon icon)
        {
            tracker = t;
            Text = Program.Name + ": " + Lang.T("calendar");
            Icon = icon;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Back; ForeColor = Theme.Text;
            Font = Theme.Font(13, FontStyle.Regular);
            ClientSize = new Size(Theme.S(SideX + SideW), Theme.S(H));
            KeyPreview = true;

            month = Ui.Label(this, 20, 16, 200, 32, Theme.Semi(22), Theme.Text);
            Button prev = Ui.Arrow(this, -1, 224, 18, 32, 30); prev.AccessibleName = Lang.T("Previous month"); prev.Click += delegate { Shift(-1); };
            next = Ui.Arrow(this, 1, 260, 18, 32, 30); next.AccessibleName = Lang.T("Next month"); next.Click += delegate { Shift(1); };
            Button today = Ui.Button(this, Lang.T("Today"), 300, 18, 90, 30, null); today.Click += delegate { GoToday(); };
            monthTotal = Ui.Label(this, 396, 18, 180, 30, Theme.Semi(14), Theme.Text);
            monthTotal.TextAlign = ContentAlignment.MiddleRight;

            grid = new MonthGrid(t);
            grid.SetBounds(Theme.S(20), Theme.S(64), Theme.S(560), Theme.S(432));
            grid.SelectionChanged += delegate { EndEdit(); RefreshAll(); };
            Controls.Add(grid);
            legend = new MonthLegend(t);
            legend.SetBounds(Theme.S(20), Theme.S(506), Theme.S(560), Theme.S(90));
            Controls.Add(legend);

            Panel side = new Panel();
            side.BackColor = Theme.Panel;
            side.SetBounds(Theme.S(SideX), 0, Theme.S(SideW), Theme.S(H));
            Controls.Add(side);
            int w = SideW - 40;
            dayTitle = Ui.Label(side, 20, 18, w, 30, Theme.Semi(20), Theme.Text);
            daySub = Ui.Label(side, 20, 48, w, 20, Theme.Font(13, FontStyle.Regular), Theme.Muted);
            list = new Panel();
            list.AutoScroll = true;
            list.SetBounds(Theme.S(20), Theme.S(80), Theme.S(w + 14), Theme.S(306));
            side.Controls.Add(list);
            Ui.Label(side, 20, 392, 90, 34, Theme.Semi(12), Theme.Muted).Text = Lang.T("TOTAL");
            dayTotal = Ui.Label(side, 110, 392, w - 94, 34, Theme.Semi(22), Theme.Text);
            dayTotal.TextAlign = ContentAlignment.MiddleRight;
            edit = Ui.Button(side, Lang.T("Edit time"), 20, 434, w, 36, null); edit.Click += delegate { BeginEdit(); };
            save = Ui.Button(side, Lang.T("Save"), 20, 434, w / 2 - 4, 36, Theme.Accent[0]); save.Click += delegate { SaveEdit(); };
            cancel = Ui.Button(side, Lang.T("Cancel"), 20 + w / 2 + 4, 434, w / 2 - 4, 36, null); cancel.Click += delegate { EndEdit(); RefreshAll(); };
            save.Visible = cancel.Visible = false;
            message = Ui.Label(side, 20, 478, w, 62, Theme.Font(12.5f, FontStyle.Regular), Theme.Muted);
            message.TextAlign = ContentAlignment.TopLeft;
            Button xl = Ui.Button(side, Lang.T("Open Excel"), 20, 550, w, 36, null); xl.Click += delegate { if (OpenExcel != null) OpenExcel(); };

            grid.Selected = tracker.Today;
            grid.Month = FirstOf(tracker.Today);
            RefreshAll();
            ActiveControl = grid;
        }

        public DateTime SelectedDay { get { return grid.Selected; } }

        public void GoTo(DateTime day)
        {
            grid.Selected = day;
            grid.Month = FirstOf(day);
            RefreshAll();
        }

        static DateTime FirstOf(DateTime d) { return new DateTime(d.Year, d.Month, 1); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkTitle(Handle); }

        void Shift(int n)
        {
            EndEdit();
            DateTime m = grid.Month.AddMonths(n);
            if (m > tracker.Today) return;
            grid.Month = m;
            grid.Selected = m == FirstOf(tracker.Today) ? tracker.Today : m;
            RefreshAll();
        }

        void GoToday()
        {
            EndEdit();
            grid.Selected = tracker.Today;
            grid.Month = FirstOf(tracker.Today);
            RefreshAll();
        }

        static void Put(Control c, string s) { if (c.Text != s) c.Text = s; }

        public void SetStatus(string s) { status = s ?? ""; if (!editing) Say(status, false); }
        void Say(string s, bool bad) { message.ForeColor = bad ? Theme.Danger : Theme.Muted; Put(message, s); }

        /// The list of timers changed (added, renamed or deleted).
        public void TimersChanged() { EndEdit(); rowsKey = null; RefreshAll(); }

        /// Called every second while a timer is running.
        public void RefreshAll()
        {
            DateTime d = grid.Selected, m = grid.Month;
            long sum = 0;
            foreach (DateTime x in tracker.Journal.Days.Keys) if (x.Year == m.Year && x.Month == m.Month) sum += tracker.Journal.DayTotal(x);
            Put(month, TimeText.MonthYear(m));
            Put(monthTotal, Lang.T("Month total") + " " + TimeText.Full(sum));
            next.Enabled = m.AddMonths(1) <= tracker.Today;
            Put(dayTitle, TimeText.LongDate(d));
            Put(daySub, TimeText.WeekDay(d) + (d == tracker.Today ? ", " + Lang.T("today") : ""));
            Put(dayTotal, TimeText.Full(tracker.Journal.DayTotal(d)));
            FillRows(d);
            legend.Month = m;
            legend.Invalidate();
            grid.Invalidate();
        }

        /// Viewing: timers that have time on that day. Editing: all active timers as well.
        void FillRows(DateTime d)
        {
            List<TimerInfo> show = tracker.Journal.Active().FindAll(delegate(TimerInfo t) { return editing || tracker.Get(d, t.Id) >= 1000; });
            show.AddRange(tracker.Journal.Timers.FindAll(delegate(TimerInfo t) { return !t.Active && tracker.Get(d, t.Id) >= 1000; }));
            string key = d.ToString("yyyyMMdd") + editing;
            foreach (TimerInfo t in show) key += "," + t.Id;
            if (key == rowsKey)
            {
                if (!editing) foreach (DayRow r in rows) r.Show(TimeText.Full(tracker.Get(d, r.Timer.Id)));
                return;
            }
            rowsKey = key;
            list.SuspendLayout();
            list.AutoScrollPosition = Point.Empty;
            while (list.Controls.Count > 0) list.Controls[0].Dispose();
            rows.Clear();
            int h = Theme.S(34);
            foreach (TimerInfo t in show)
            {
                DayRow r = new DayRow(t, editing, TimeText.Full(tracker.Get(d, t.Id)));
                // Leave room for the scroll bar when the rows do not fit.
                r.SetBounds(0, rows.Count * h, show.Count * h > list.Height ? list.Width - SystemInformation.VerticalScrollBarWidth - Theme.S(2) : Theme.S(SideW - 40), h);
                list.Controls.Add(r);
                rows.Add(r);
            }
            if (show.Count == 0)
                Ui.Label(list, 0, 0, SideW - 40, 34, Theme.Font(13, FontStyle.Regular), Theme.Muted).Text = Lang.T(editing ? "Add a timer on the widget first." : "No time on this day.");
            list.ResumeLayout();
        }

        void Mode(bool on)
        {
            editing = on;
            save.Visible = cancel.Visible = on;
            edit.Visible = !on;
            AcceptButton = on ? save : null;
        }

        void BeginEdit()
        {
            editDay = grid.Selected;
            Mode(true);
            FillRows(editDay);
            Say(Lang.T("Hours:minutes or hours:minutes:seconds, for example 2:35"), false);
            if (rows.Count > 0) { rows[0].Box.Focus(); rows[0].Box.SelectAll(); }
        }

        void EndEdit()
        {
            if (!editing) return;
            Mode(false);
            Say(status, false);
            grid.Focus();
        }

        void SaveEdit()
        {
            long sum = 0;
            long[] ms = new long[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                DayRow r = rows[i];
                if (r.Box.Text == r.Before) ms[i] = tracker.Get(editDay, r.Timer.Id);
                else if (!TimeText.TryParse(r.Box.Text, out ms[i]))
                {
                    Say(Lang.T("Cannot read this time. Example: 2:35 or 2:35:10"), true);
                    r.Box.Focus(); r.Box.SelectAll();
                    return;
                }
                sum += ms[i];
            }
            if (sum > 24L * 3600 * 1000) { Say(Lang.T("That adds up to more than 24 hours in a day."), true); return; }
            // Leave untouched fields alone: their timer may have kept running meanwhile.
            for (int i = 0; i < rows.Count; i++) if (rows[i].Box.Text != rows[i].Before) tracker.Set(editDay, rows[i].Timer.Id, ms[i]);
            EndEdit();
            RefreshAll();
            if (Edited != null) Edited();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { if (editing) { EndEdit(); RefreshAll(); } else Close(); e.Handled = true; }
            base.OnKeyDown(e);
        }
    }
}
