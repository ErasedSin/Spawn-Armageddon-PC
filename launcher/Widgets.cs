using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace SpawnNative
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(9, 10, 11);
        public static readonly Color Side = Color.FromArgb(14, 16, 17);
        public static readonly Color Panel = Color.FromArgb(22, 24, 26);
        public static readonly Color PanelHot = Color.FromArgb(32, 36, 38);
        public static readonly Color Line = Color.FromArgb(46, 50, 54);
        public static readonly Color Text = Color.FromArgb(234, 236, 238);
        public static readonly Color Dim = Color.FromArgb(138, 144, 150);
        public static readonly Color Green = Color.FromArgb(76, 232, 112);
        public static readonly Color GreenDark = Color.FromArgb(26, 112, 50);
        public static readonly Color Red = Color.FromArgb(220, 40, 44);

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font("Segoe UI", size, style);
        }

        public static Font Heavy(float size)
        {
            try { return new Font("Segoe UI Black", size); }
            catch { return new Font("Segoe UI", size, FontStyle.Bold); }
        }
    }

    class FlatButton : Button
    {
        public bool Primary;
        public bool Selected;
        bool hover;

        public FlatButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Font = Theme.Font(9.5f);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = ClientRectangle;
            Color fill = Primary ? (hover ? Theme.Green : Theme.GreenDark) : (Selected ? Theme.GreenDark : (hover ? Theme.PanelHot : Theme.Panel));
            if (!Enabled) fill = Theme.Panel;
            using (var b = new SolidBrush(fill)) g.FillRectangle(b, r);
            using (var p = new Pen(Primary || Selected ? Theme.Green : Theme.Line)) g.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);
            Color fore = Primary && hover ? Color.Black : Theme.Text;
            if (!Enabled) fore = Theme.Dim;
            TextRenderer.DrawText(g, Text, Font, r, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // A switch with its label on the left.
    class Toggle : Control
    {
        bool on;
        public event EventHandler Changed;

        public Toggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = Theme.Font(10f);
            ForeColor = Theme.Text;
            Height = 28;
        }

        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Back)) g.FillRectangle(bg, ClientRectangle);
            int w = 40, h = 20;
            int x = Width - w - 2, y = (Height - h) / 2;
            using (var path = Round(new Rectangle(x, y, w, h), h / 2))
            {
                using (var b = new SolidBrush(on ? Theme.GreenDark : Theme.Panel)) g.FillPath(b, path);
                using (var p = new Pen(on ? Theme.Green : Theme.Line)) g.DrawPath(p, path);
            }
            int knob = h - 6;
            int kx = on ? x + w - knob - 3 : x + 3;
            using (var b = new SolidBrush(on ? Theme.Green : Theme.Dim)) g.FillEllipse(b, kx, y + 3, knob, knob);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, x - 8, Height), Enabled ? ForeColor : Theme.Dim,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // A label, a bar and the value: drag or use the arrow keys.
    class Slider : Control
    {
        public double Min = 0, Max = 1, Step = 0.01;
        public string Format = "0.00";
        public Func<double, string> Display;
        double value;
        bool dragging;
        public event EventHandler Changed;

        public Slider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Font = Theme.Font(10f);
            ForeColor = Theme.Text;
            Height = 44;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public double Value
        {
            get { return value; }
            set
            {
                double v = Math.Max(Min, Math.Min(Max, Math.Round(value / Step) * Step));
                if (Math.Abs(v - this.value) < 1e-9) return;
                this.value = v;
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
        }

        Rectangle Bar { get { return new Rectangle(8, 30, Width - 16, 6); } }

        void SetFromX(int x)
        {
            Rectangle b = Bar;
            double t = Math.Max(0, Math.Min(1, (x - b.X) / (double)b.Width));
            Value = Min + t * (Max - Min);
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); dragging = true; SetFromX(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) SetFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Value -= Step;
            if (e.KeyCode == Keys.Right) Value += Step;
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Back)) g.FillRectangle(bg, ClientRectangle);
            string shown = Display != null ? Display(value) : value.ToString(Format, CultureInfo.InvariantCulture);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(4, 2, Width - 80, 24), Enabled ? ForeColor : Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, shown, Font, new Rectangle(Width - 84, 2, 80, 24), Theme.Green, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            Rectangle b = Bar;
            using (var p = new SolidBrush(Theme.Panel)) g.FillRectangle(p, b);
            double t = (value - Min) / (Max - Min);
            int fx = b.X + (int)(t * b.Width);
            using (var p = new SolidBrush(Enabled ? Theme.GreenDark : Theme.Line)) g.FillRectangle(p, b.X, b.Y, fx - b.X, b.Height);
            using (var p = new SolidBrush(Enabled ? Theme.Green : Theme.Dim)) g.FillEllipse(p, fx - 8, b.Y - 5, 16, 16);
            if (Focused)
                using (var p = new Pen(Theme.Green)) g.DrawEllipse(p, fx - 11, b.Y - 8, 22, 22);
        }
    }

    // A dark drop-down list.
    class Choice : ComboBox
    {
        public Choice()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            Font = Theme.Font(10f);
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 22;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Theme.GreenDark : Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }
}
