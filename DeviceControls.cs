using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>Helpers for the controls below: pixels at the control's DPI.</summary>
    internal static class Dpi
    {
        public static int Px(Control c, int v) { return (int)Math.Round(v * (c.IsHandleCreated ? c.DeviceDpi : 96) / 96.0); }
    }

    /// <summary>
    /// White card with a heading. Its children are stacked from top to bottom at the full inner width;
    /// the card takes the height they need.
    /// </summary>
    internal class SectionCard : Panel
    {
        private string title;
        private string subtitle;

        public SectionCard(string title, string subtitle = null)
        {
            this.title = title;
            this.subtitle = subtitle;
            DoubleBuffered = true;
            BackColor = Theme.Card;
            ResizeRedraw = true;
        }

        public string Title { get { return title; } set { title = value; Invalidate(); PerformLayout(); } }
        public string Subtitle { get { return subtitle; } set { subtitle = value; Invalidate(); PerformLayout(); } }

        private int Pad { get { return Dpi.Px(this, 14); } }

        private int HeaderHeight
        {
            get
            {
                int h = TextRenderer.MeasureText("Ag", Theme.SectionFont).Height;
                if (!string.IsNullOrEmpty(subtitle))
                    h += Dpi.Px(this, 2) + MeasureSubtitle(Math.Max(10, Width - 2 * Pad)).Height;
                return h + Dpi.Px(this, 8);
            }
        }

        private Size MeasureSubtitle(int width)
        {
            return TextRenderer.MeasureText(subtitle, Theme.SmallFont, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
        }

        /// <summary>Height the card needs at its current width.</summary>
        public int NeededHeight()
        {
            int y = Pad + HeaderHeight;
            foreach (Control c in Controls)
                if (c.Visible) y += c.Height + Dpi.Px(this, 6);
            return y + Pad - Dpi.Px(this, 6);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int y = Pad + HeaderHeight, w = Math.Max(10, Width - 2 * Pad);
            foreach (Control c in Controls)
            {
                if (!c.Visible) continue;
                var grid = c as TileGrid;
                c.SetBounds(Pad, y, w, grid != null ? grid.HeightFor(w) : c.Height);
                y += c.Height + Dpi.Px(this, 6);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Theme.Separator))
            using (var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Dpi.Px(this, 8)))
                g.DrawPath(p, path);
            int y = Pad;
            int th = TextRenderer.MeasureText("Ag", Theme.SectionFont).Height;
            TextRenderer.DrawText(g, title, Theme.SectionFont, new Rectangle(Pad, y, Width - 2 * Pad, th), Theme.PrimaryText,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(subtitle))
            {
                y += th + Dpi.Px(this, 2);
                int w = Width - 2 * Pad;
                TextRenderer.DrawText(g, subtitle, Theme.SmallFont, new Rectangle(Pad, y, w, MeasureSubtitle(w).Height), Theme.SecondaryText,
                    TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>Lays its children out in equal columns; as many columns as fit with the minimum tile width.</summary>
    internal class TileGrid : Panel
    {
        public int MinTileWidth { get; set; } = 130;
        public int TileHeight { get; set; } = 44;
        public int MaxColumns { get; set; } = 6;

        public TileGrid()
        {
            BackColor = Theme.Card;
        }

        private int Columns(int width)
        {
            int gap = Dpi.Px(this, 8);
            int cols = Math.Max(1, (width + gap) / (Dpi.Px(this, MinTileWidth) + gap));
            return Math.Min(cols, MaxColumns);
        }

        public int HeightFor(int width)
        {
            int n = 0;
            foreach (Control c in Controls) if (c.Visible) n++;
            if (n == 0) return 0;
            int cols = Columns(width), rows = (n + cols - 1) / cols, gap = Dpi.Px(this, 8);
            return rows * Dpi.Px(this, TileHeight) + (rows - 1) * gap;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int gap = Dpi.Px(this, 8), cols = Columns(Width), h = Dpi.Px(this, TileHeight);
            int w = (Width - (cols - 1) * gap) / cols;
            int i = 0;
            foreach (Control c in Controls)
            {
                if (!c.Visible) continue;
                int col = i % cols, row = i / cols;
                c.SetBounds(col * (w + gap), row * (h + gap), w, h);
                i++;
            }
        }
    }

    /// <summary>Button with a color strip on top, as the scene buttons of the AmbiBack apps.</summary>
    internal class SceneTile : Button
    {
        private readonly Color[] gradient;
        private bool selected;
        private bool hover;

        public SceneTile(string text, params Color[] gradient)
        {
            Text = text;
            this.gradient = gradient;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
        }

        /// <summary>Value sent to the device (ambient preset, color as ARGB ...).</summary>
        public int Value { get; set; }

        /// <summary>True for the fast flicker scenes, which get a warning before they start.</summary>
        public bool Flickers { get; set; }

        public bool Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                AccessibleDescription = value ? L.T("q_selected") : null;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            int radius = Dpi.Px(this, 6);
            Color back = selected ? Theme.SelectedBack : hover && Enabled ? Theme.HoverBack : Theme.Surface;
            using (var path = Theme.RoundedRect(r, radius))
            {
                using (var b = new SolidBrush(back)) g.FillPath(b, path);
                // Color strip along the top edge, clipped to the rounded shape
                if (gradient != null && gradient.Length > 0)
                {
                    var strip = new Rectangle(0, 0, Width, Dpi.Px(this, 7));
                    var oldClip = g.Clip;
                    g.SetClip(path);
                    if (gradient.Length == 1)
                        using (var b = new SolidBrush(gradient[0])) g.FillRectangle(b, strip);
                    else
                        using (var lb = new LinearGradientBrush(strip, gradient[0], gradient[gradient.Length - 1], LinearGradientMode.Horizontal))
                        {
                            var blend = new ColorBlend(gradient.Length);
                            for (int i = 0; i < gradient.Length; i++)
                            {
                                blend.Colors[i] = gradient[i];
                                blend.Positions[i] = (float)i / (gradient.Length - 1);
                            }
                            lb.InterpolationColors = blend;
                            g.FillRectangle(lb, strip);
                        }
                    g.Clip = oldClip;
                }
                using (var p = new Pen(selected ? Theme.Accent : Theme.Separator, selected ? Dpi.Px(this, 2) : 1))
                    g.DrawPath(p, path);
            }
            var textRect = new Rectangle(Dpi.Px(this, 4), Dpi.Px(this, 7), Width - Dpi.Px(this, 8), Height - Dpi.Px(this, 7));
            TextRenderer.DrawText(g, Text, selected ? Theme.CardTitleFont : Font, textRect,
                Enabled ? Theme.PrimaryText : Theme.SecondaryText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
            {
                var fr = Rectangle.Inflate(r, -Dpi.Px(this, 3), -Dpi.Px(this, 3));
                ControlPaint.DrawFocusRectangle(g, fr);
            }
        }
    }

    /// <summary>On/off switch (a CheckBox drawn as a switch with its text on the left).</summary>
    internal class ToggleSwitch : CheckBox
    {
        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
            AutoSize = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int tw = Dpi.Px(this, 40), th = Dpi.Px(this, 20);
            var track = new Rectangle(Width - tw - 1, (Height - th) / 2, tw, th);
            Color fill = Checked ? (Enabled ? Theme.Accent : Theme.AccentDisabled) : Theme.Card;
            using (var path = Theme.RoundedRect(track, th / 2))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(Checked ? fill : Theme.ControlBorder)) g.DrawPath(p, path);
            }
            int d = th - Dpi.Px(this, 8);
            int x = Checked ? track.Right - d - Dpi.Px(this, 4) : track.X + Dpi.Px(this, 4);
            using (var b = new SolidBrush(Checked ? Color.White : Theme.ControlBorder))
                g.FillEllipse(b, x, track.Y + (th - d) / 2, d, d);
            var textRect = new Rectangle(0, 0, track.X - Dpi.Px(this, 8), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.PrimaryText : Theme.SecondaryText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(track, Dpi.Px(this, 2), Dpi.Px(this, 2)));
        }
    }

    /// <summary>
    /// Name, slider and value in one row. Committed fires once the user is done (mouse released,
    /// or a short pause after keyboard and wheel steps), so a drag sends one value, not hundreds.
    /// </summary>
    internal class SliderRow : Panel
    {
        private readonly Label name = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Label value = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
        private readonly TrackBar bar = new TrackBar { TickStyle = TickStyle.None, AutoSize = false };
        private readonly Timer settle = new Timer { Interval = 400 };
        private readonly Func<int, string> format;
        private bool setting;

        public event EventHandler Committed;

        public SliderRow(string title, int min, int max, Func<int, string> format)
        {
            this.format = format ?? (v => v.ToString());
            BackColor = Theme.Card;
            name.Text = title;
            name.ForeColor = Theme.PrimaryText;
            value.ForeColor = Theme.SecondaryText;
            bar.Minimum = min;
            bar.Maximum = max;
            bar.SmallChange = 1;
            bar.LargeChange = Math.Max(1, (max - min) / 10);
            bar.BackColor = Theme.Card;
            bar.AccessibleName = title;
            Controls.Add(name);
            Controls.Add(bar);
            Controls.Add(value);
            bar.ValueChanged += (s, e) =>
            {
                value.Text = this.format(bar.Value);
                if (setting) return;
                settle.Stop();
                if ((MouseButtons & MouseButtons.Left) == 0) settle.Start();   // keyboard or wheel
            };
            bar.MouseUp += (s, e) => { settle.Stop(); Commit(); };
            settle.Tick += (s, e) => { settle.Stop(); Commit(); };
            Height = 36;
            value.Text = this.format(bar.Value);
        }

        public string Title { get { return name.Text; } set { name.Text = value; bar.AccessibleName = value; } }

        public int Value
        {
            get { return bar.Value; }
            set
            {
                setting = true;
                try { bar.Value = Math.Max(bar.Minimum, Math.Min(bar.Maximum, value)); }
                finally { setting = false; }
                this.value.Text = format(bar.Value);
            }
        }

        /// <summary>True while the user drags or the commit is pending: the polled status must not move the knob.</summary>
        public bool IsInteracting { get { return settle.Enabled || ((MouseButtons & MouseButtons.Left) != 0 && bar.Capture); } }

        private int lastCommitted = int.MinValue;

        private void Commit()
        {
            if (bar.Value == lastCommitted) return;
            lastCommitted = bar.Value;
            Committed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Forget the last sent value (after a new value came from the device).</summary>
        public void ResetCommitted() { lastCommitted = bar.Value; }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            name.ForeColor = Enabled ? Theme.PrimaryText : Theme.SecondaryText;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int nameW = Math.Min(Dpi.Px(this, 150), Width / 3), valueW = Dpi.Px(this, 52);
            name.SetBounds(0, 0, nameW, Height);
            value.SetBounds(Width - valueW, 0, valueW, Height);
            int bh = Dpi.Px(this, 30);
            bar.SetBounds(nameW + Dpi.Px(this, 6), (Height - bh) / 2, Math.Max(10, Width - nameW - valueW - Dpi.Px(this, 12)), bh);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) settle.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Label pairs (value above, name below) in equal columns, for the device status.</summary>
    internal class MetricRow : TileGrid
    {
        private readonly Dictionary<string, Label[]> items = new Dictionary<string, Label[]>();

        public MetricRow()
        {
            MinTileWidth = 110;
            TileHeight = 42;
        }

        public void Add(string key, string name)
        {
            var p = new Panel { BackColor = Theme.Card };
            var v = new Label { Dock = DockStyle.Top, Height = TextRenderer.MeasureText("Ag", Theme.CardTitleFont).Height + 4, Font = Theme.CardTitleFont, ForeColor = Theme.PrimaryText, Text = "—", AutoEllipsis = true };
            var n = new Label { Dock = DockStyle.Fill, Font = Theme.SmallFont, ForeColor = Theme.SecondaryText, Text = name, AutoEllipsis = true };
            p.Controls.Add(n);
            p.Controls.Add(v);
            Controls.Add(p);
            items[key] = new[] { v, n };
        }

        public void Set(string key, string value)
        {
            Label[] l;
            if (items.TryGetValue(key, out l)) l[0].Text = string.IsNullOrEmpty(value) ? "—" : value;
        }

        public void Rename(string key, string name)
        {
            Label[] l;
            if (items.TryGetValue(key, out l)) l[1].Text = name;
        }
    }
}
