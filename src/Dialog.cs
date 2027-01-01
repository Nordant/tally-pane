// Shared dark controls and a small dialog: asks for a timer name or a confirmation.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TallyPane
{
    static class Ui
    {
        public static Label Label(Control to, int x, int y, int w, int h, Font f, Color c)
        {
            Label l = new Label();
            l.SetBounds(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h));
            l.Font = f; l.ForeColor = c; l.TextAlign = ContentAlignment.MiddleLeft; l.UseMnemonic = false;
            l.Padding = Padding.Empty; l.Margin = Padding.Empty;
            to.Controls.Add(l);
            return l;
        }

        /// A button with a chevron drawn exactly in its center; a text arrow would sit wherever the font puts it.
        public static Button Arrow(Control to, int direction, int x, int y, int w, int h)
        {
            Button b = Button(to, "", x, y, w, h, null);
            b.Paint += delegate(object sender, PaintEventArgs e)
            {
                float u = Theme.Scale, dx = 2.5f * u * direction, dy = 5 * u, cx = (b.Width - 1) / 2f, cy = (b.Height - 1) / 2f;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen p = new Pen(b.Enabled ? Theme.Text : Theme.Faint, 1.8f * u))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(p, new PointF[] { new PointF(cx - dx, cy - dy), new PointF(cx + dx, cy), new PointF(cx - dx, cy + dy) });
                }
            };
            return b;
        }

        public static Button Button(Control to, string text, int x, int y, int w, int h, Color? fill)
        {
            Button b = new Button();
            b.Text = text;
            b.SetBounds(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h));
            b.FlatStyle = FlatStyle.Flat;
            b.Font = Theme.Semi(13);
            b.BackColor = fill ?? Theme.Raised;
            b.ForeColor = fill.HasValue ? Theme.Ink : Theme.Text;
            b.FlatAppearance.BorderColor = fill ?? Theme.Line;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(b.BackColor, 0.2f);
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            to.Controls.Add(b);
            return b;
        }

        public static TextBox Box(Control to, int max, float px)
        {
            TextBox b = new TextBox();
            b.BorderStyle = BorderStyle.FixedSingle;
            b.BackColor = Theme.Back; b.ForeColor = Theme.Text;
            b.Font = Theme.Semi(px);
            b.MaxLength = max;
            to.Controls.Add(b);
            return b;
        }
    }

    sealed class Dialog : Form
    {
        readonly TextBox box;
        readonly Label error;
        readonly Func<string, string> accept;

        Dialog(string title, string text, string ok, bool danger, string value, Func<string, string> accept)
        {
            this.accept = accept;
            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true; // otherwise the question would hide under the desktop after Win+D
            BackColor = Theme.Panel; ForeColor = Theme.Text;
            Font = Theme.Font(13, FontStyle.Regular);
            const int w = 380;
            Label l = Ui.Label(this, 20, 16, w - 40, 20, Theme.Font(13.5f, FontStyle.Regular), Theme.Text);
            l.TextAlign = ContentAlignment.TopLeft;
            l.Text = text;
            l.Height = TextRenderer.MeasureText(text, l.Font, new Size(l.Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.S(4);
            int y = (int)Math.Ceiling(l.Bottom / Theme.Scale) + 8;
            if (accept != null)
            {
                box = Ui.Box(this, Journal.MaxName, 17);
                box.SetBounds(Theme.S(20), Theme.S(y), Theme.S(w - 40), Theme.S(30));
                box.AccessibleName = text;
                box.Text = value;
                error = Ui.Label(this, 20, y + 36, w - 40, 56, Theme.Font(12.5f, FontStyle.Regular), Theme.Danger);
                error.TextAlign = ContentAlignment.TopLeft;
                y += 92;
            }
            else y += 8;
            Button yes = Ui.Button(this, ok, w - 20 - 112 - 8 - 130, y, 130, 34, danger ? Theme.Danger : Theme.Accent[0]);
            Button no = Ui.Button(this, Lang.T("Cancel"), w - 20 - 112, y, 112, 34, null);
            no.DialogResult = DialogResult.Cancel;
            yes.Click += delegate { Accept(); };
            CancelButton = no;
            // Enter never confirms a destructive action.
            AcceptButton = danger ? no : yes;
            ClientSize = new Size(Theme.S(w), Theme.S(y + 34 + 18));
            ActiveControl = danger ? no : box != null ? (Control)box : yes;
        }

        void Accept()
        {
            string e = accept == null ? null : accept(box.Text);
            if (e == null) { DialogResult = DialogResult.OK; return; }
            error.Text = e;
            box.Focus(); box.SelectAll();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkTitle(Handle); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); if (box != null) box.SelectAll(); }

        bool Run(Rectangle near)
        {
            Rectangle a = Screen.FromRectangle(near).WorkingArea;
            Location = new Point(
                Math.Max(a.Left, Math.Min(near.X + (near.Width - Width) / 2, a.Right - Width)),
                Math.Max(a.Top, Math.Min(near.Y + (near.Height - Height) / 2, a.Bottom - Height)));
            using (this) return ShowDialog() == DialogResult.OK;
        }

        /// accept returns an error message, or null when the name is fine.
        public static bool AskName(Rectangle near, string title, string ok, string value, Func<string, string> accept)
        {
            return new Dialog(title, Lang.T("Timer name"), ok, false, value, accept).Run(near);
        }

        public static bool Confirm(Rectangle near, string title, string text, string ok)
        {
            return new Dialog(title, text, ok, true, null, null).Run(near);
        }
    }
}
