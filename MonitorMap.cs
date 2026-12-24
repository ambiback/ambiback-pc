using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>
    /// All monitors at the places they have in Windows, with their picture and the colors of the lamps around it.
    /// A click on a side of a monitor says that the selected lamp stands there; for devices that go around whole
    /// monitors the click counts for the monitor.
    /// </summary>
    public sealed class MonitorMap : Control
    {
        public enum ClickMode { Select, Sides, Monitors }

        private sealed class Tile
        {
            public AmbiMonitor Monitor;
            public Rectangle Picture, Caption, Button;
        }

        private readonly Func<List<AmbiMonitor>> monitors;
        private readonly ToolTip tip = new ToolTip();
        private List<Tile> tiles = new List<Tile>();
        private Tile hoverTile;
        private int hoverSide = -1;      // sector number / 3: right, top, left, bottom
        private bool hoverButton;
        private Bitmap play, stop;

        /// <summary>What a click on a monitor means for the selected device.</summary>
        public ClickMode Mode { get; set; }
        /// <summary>Marks the monitor whose devices are listed (Expert).</summary>
        public bool ShowSelected { get; set; }

        public event Action<AmbiMonitor, int> SideClicked;
        public event Action<AmbiMonitor> MonitorClicked, MonitorSelected;

        public MonitorMap(Func<List<AmbiMonitor>> monitors)
        {
            this.monitors = monitors;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = Theme.Surface;
            Font = Theme.BaseFont;
            AccessibleRole = AccessibleRole.Graphic;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tip.Dispose();
                play?.Dispose();
                stop?.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Px(int v) { return DialogStyle.Px(this, v); }

        #region Places
        /// <summary>
        /// Places monitors in an area: all in one scale, as they are arranged in Windows, with room of its own around
        /// each one (margin on every side, caption below) that does not depend on the scale.
        /// </summary>
        internal static Rectangle[] Arrange(IList<Rectangle> desktops, Size area, int margin, int caption, int maxWidth)
        {
            int n = desktops.Count;
            var d = new Rectangle[n];
            for (int i = 0; i < n; i++)
            {
                d[i] = desktops[i];
                bool unknown = d[i].Width <= 0 || d[i].Height <= 0;
                // Two outputs that show the same picture lie on top of each other
                if (unknown || d.Take(i).Any(r => Overlap(r, d[i])))
                    d[i] = new Rectangle(d.Take(i).Concat(desktops.Skip(i + 1)).Where(r => r.Width > 0).Select(r => r.Right).DefaultIfEmpty(0).Max(), 0,
                        unknown ? 1920 : d[i].Width, unknown ? 1080 : d[i].Height);
            }
            if (n == 0) return d;

            // How many monitors are left of and above each one: that many margins come before it
            int[] column = Chain(d, (a, b) => a.Right <= b.Left, r => r.Left), row = Chain(d, (a, b) => a.Bottom <= b.Top, r => r.Top);
            int x0 = d.Min(r => r.Left), y0 = d.Min(r => r.Top), cell = 2 * margin + caption;
            double scale = (double)maxWidth / d.Max(r => r.Width);
            for (int i = 0; i < n; i++)
            {
                scale = Math.Min(scale, (double)(area.Width - 2 * margin * (column[i] + 1)) / (d[i].Right - x0));
                scale = Math.Min(scale, (double)(area.Height - cell * (row[i] + 1)) / (d[i].Bottom - y0));
            }
            scale = Math.Max(scale, 0.005);
            var result = new Rectangle[n];
            for (int i = 0; i < n; i++)
                result[i] = new Rectangle((int)((d[i].Left - x0) * scale) + margin * (2 * column[i] + 1), (int)((d[i].Top - y0) * scale) + cell * row[i] + margin,
                    Math.Max(1, (int)(d[i].Width * scale)), Math.Max(1, (int)(d[i].Height * scale)));
            int dx = (area.Width - result.Max(r => r.Right) - margin) / 2, dy = (area.Height - result.Max(r => r.Bottom) - margin - caption) / 2;
            for (int i = 0; i < n; i++) result[i].Offset(Math.Max(0, dx), Math.Max(0, dy));
            return result;
        }

        private static bool Overlap(Rectangle a, Rectangle b)
        {
            Rectangle both = Rectangle.Intersect(a, b);
            return 2L * both.Width * both.Height > Math.Min((long)a.Width * a.Height, (long)b.Width * b.Height);
        }

        private static int[] Chain(Rectangle[] d, Func<Rectangle, Rectangle, bool> before, Func<Rectangle, int> position)
        {
            var count = new int[d.Length];
            foreach (int i in Enumerable.Range(0, d.Length).OrderBy(i => position(d[i])))
                for (int k = 0; k < d.Length; k++)
                    if (k != i && before(d[k], d[i])) count[i] = Math.Max(count[i], count[k] + 1);
            return count;
        }

        private void PlaceTiles()
        {
            List<AmbiMonitor> list = monitors();
            int caption = Px(28), margin = Px(24);
            Rectangle[] places = Arrange(list.ConvertAll(m => m.Desktop), ClientSize, margin, caption, Px(480));
            var next = new List<Tile>();
            for (int i = 0; i < list.Count; i++)
            {
                Rectangle p = places[i];
                // A small monitor gets a caption that is wider than its picture, so its number can be read
                var c = Rectangle.Inflate(new Rectangle(p.X, p.Bottom + margin - Px(2), p.Width, caption), p.Width < Px(150) ? Px(20) : 0, 0);
                next.Add(new Tile { Monitor = list[i], Picture = p, Caption = c, Button = new Rectangle(c.Right - Px(26), c.Y + (c.Height - Px(26)) / 2, Px(26), Px(26)) });
                list[i].MapSize = p.Size;
            }
            tiles = next;
        }
        #endregion

        #region Painting
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PlaceTiles();
            foreach (Tile t in tiles) PaintTile(e.Graphics, t);
        }

        private void PaintTile(Graphics g, Tile t)
        {
            AmbiMonitor m = t.Monitor;
            bool running = m.AmbiBackRunning && m.MonitorEnabled;
            using (var b = new SolidBrush(Color.FromArgb(0x2A, 0x2F, 0x36))) g.FillRectangle(b, t.Picture);
            m.DrawPicture(g, t.Picture, running);
            m.DrawLampFrame(g, t.Picture);
            m.DrawMarks(g, t.Picture);
            if (hoverTile != null && hoverTile.Monitor == m && !hoverButton) PaintHover(g, t);

            bool selected = ShowSelected && m.IsSelected;
            Rectangle c = t.Caption;
            if (Focused && ShowFocusCues && tiles.IndexOf(t) == Math.Min(current, tiles.Count - 1)) ControlPaint.DrawFocusRectangle(g, c);
            int dot = Px(8), x = c.X + Px(2);
            Theme.DrawStatusDot(g, running ? Theme.Success : Theme.ControlBorder, x, c.Y + c.Height / 2, dot);
            x += dot + Px(6);
            string text = running ? m.Title : m.Title + " · " + L.T("mon_idle");
            Font font = selected ? Theme.CardTitleFont : Font;
            int room = Math.Max(0, t.Button.Left - x);
            if (TextRenderer.MeasureText(g, text, font).Width > room) text = m.Title;   // the dot and the button show the rest
            TextRenderer.DrawText(g, text, font, new Rectangle(x, c.Y, room, c.Height),
                selected ? Theme.Accent : Theme.PrimaryText, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (hoverButton && hoverTile != null && hoverTile.Monitor == m)
                using (var b = new SolidBrush(Theme.PressedBack)) g.FillRectangle(b, t.Button);
            if (play == null) play = Theme.Glyph(Theme.Glyphs.Play, Theme.Success, Px(16)) ?? new Bitmap(Properties.Resources.media_play);
            if (stop == null) stop = Theme.Glyph(Theme.Glyphs.Stop, Theme.Destructive, Px(16)) ?? new Bitmap(Properties.Resources.media_stop);
            Bitmap symbol = running ? stop : play;
            g.DrawImage(symbol, t.Button.X + (t.Button.Width - symbol.Width) / 2, t.Button.Y + (t.Button.Height - symbol.Height) / 2, symbol.Width, symbol.Height);
        }

        /// <summary>What a click here would choose.</summary>
        private void PaintHover(Graphics g, Tile t)
        {
            Rectangle p = t.Picture;
            using (var b = new SolidBrush(Color.FromArgb(110, Theme.Accent)))
            {
                if (Mode == ClickMode.Monitors) g.FillRectangle(b, p);
                else if (Mode == ClickMode.Sides && hoverSide >= 0)
                {
                    int w = Math.Max(1, p.Width / 7), h = Math.Max(1, p.Height / 5);
                    g.FillRectangle(b, hoverSide == 0 ? new Rectangle(p.Right - w, p.Y, w, p.Height) : hoverSide == 1 ? new Rectangle(p.X, p.Y, p.Width, h)
                        : hoverSide == 2 ? new Rectangle(p.X, p.Y, w, p.Height) : new Rectangle(p.X, p.Bottom - h, p.Width, h));
                }
            }
        }
        #endregion

        #region Keyboard
        // The place of a lamp is also in the boxes next to the list; the keys choose a monitor and switch it
        private int current;

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (tiles.Count == 0) return;
            Tile t = tiles[Math.Min(current, tiles.Count - 1)];
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Up) current = Math.Max(0, tiles.IndexOf(t) - 1);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down) current = Math.Min(tiles.Count - 1, tiles.IndexOf(t) + 1);
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Switch(t.Monitor);
            else if (e.KeyCode == Keys.Apps) ShowMenu(t.Monitor, new Point(t.Caption.X, t.Caption.Bottom));
            else return;
            e.Handled = true;
            ShowFocus();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); ShowFocus(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        private void ShowFocus()
        {
            Invalidate();
            if (tiles.Count == 0) return;
            AmbiMonitor m = tiles[Math.Min(current, tiles.Count - 1)].Monitor;
            AccessibleName = m.Title + (m.AmbiBackRunning && m.MonitorEnabled ? "" : ", " + L.T("mon_idle"));
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
        }
        #endregion

        #region Mouse
        /// <summary>The side of a monitor that is closest to a point: the picture is divided by its diagonals.</summary>
        internal static int SideAt(Rectangle picture, Point at)
        {
            double x = (at.X - picture.X - picture.Width / 2.0) / picture.Width, y = (at.Y - picture.Y - picture.Height / 2.0) / picture.Height;
            return Math.Abs(x) >= Math.Abs(y) ? (x > 0 ? 0 : 2) : y > 0 ? 3 : 1;
        }

        private Tile TileAt(Point at, out int side, out bool button)
        {
            side = -1;
            button = false;
            foreach (Tile t in tiles)
            {
                if (t.Caption.Contains(at))
                {
                    button = t.Button.Contains(at);
                    return t;
                }
                if (Rectangle.Inflate(t.Picture, Px(22), Px(22)).Contains(at))
                {
                    side = SideAt(t.Picture, at);
                    return t;
                }
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Tile t = TileAt(e.Location, out int side, out bool button);
            if (t?.Monitor == hoverTile?.Monitor && side == hoverSide && button == hoverButton) return;
            bool wasButton = hoverButton;
            hoverTile = t;
            hoverSide = side;
            hoverButton = button;
            Cursor = button || side >= 0 && Mode != ClickMode.Select || t != null && ShowSelected ? Cursors.Hand : Cursors.Default;
            if (button) tip.SetToolTip(this, L.T(t.Monitor.AmbiBackRunning ? "mon_stop_tip" : "mon_start_tip"));
            else if (wasButton) tip.SetToolTip(this, null);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverTile = null;
            hoverSide = -1;
            hoverButton = false;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Tile t = TileAt(e.Location, out int side, out bool button);
            if (t == null) return;
            if (e.Button == MouseButtons.Right) ShowMenu(t.Monitor, e.Location);
            else if (e.Button == MouseButtons.Left) ClickTile(t.Monitor, side, button);
        }

        internal void ClickTile(AmbiMonitor monitor, int side, bool button)
        {
            if (button) Switch(monitor);
            else if (side >= 0 && Mode == ClickMode.Sides) SideClicked?.Invoke(monitor, side);
            else if (side >= 0 && Mode == ClickMode.Monitors) MonitorClicked?.Invoke(monitor);
            else MonitorSelected?.Invoke(monitor);
            Invalidate();
        }

        private static void Switch(AmbiMonitor monitor)
        {
            if (monitor.AmbiBackRunning && monitor.MonitorEnabled)
            {
                monitor.btnStop_Click(null, EventArgs.Empty);
                return;
            }
            if (!monitor.MonitorEnabled) monitor.MonitorEnabled = true;
            if (!monitor.AmbiBackRunning) monitor.btnStart_Click(null, EventArgs.Empty);
        }

        private void ShowMenu(AmbiMonitor monitor, Point at)
        {
            var menu = new ContextMenuStrip();
            bool running = monitor.AmbiBackRunning && monitor.MonitorEnabled;
            menu.Items.Add(L.T(running ? "mon_stop" : "mon_start"), null, (s, e) => { Switch(monitor); Invalidate(); });
            var use = new ToolStripMenuItem(L.T("mon_enable")) { Checked = monitor.MonitorEnabled };
            use.Click += (s, e) => { monitor.MonitorEnabled = !monitor.MonitorEnabled; Invalidate(); };
            menu.Items.Add(use);
            menu.Closed += (s, e) => BeginInvoke((Action)menu.Dispose);
            menu.Show(this, at);
        }
        #endregion
    }

    /// <summary>Shows the number of each monitor on the monitor itself for a moment.</summary>
    internal sealed class MonitorNumber : Form
    {
        private readonly string number;

        private MonitorNumber(string number, Rectangle screen, int size)
        {
            this.number = number;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Accent;
            Bounds = new Rectangle(screen.X + (screen.Width - size) / 2, screen.Y + (screen.Height - size) / 2, size, size);
            var timer = new Timer { Interval = 2500 };
            timer.Tick += (s, e) => { timer.Dispose(); Close(); };
            timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var f = new Font(Theme.TitleFont.FontFamily, Height * 0.6f, FontStyle.Bold, GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics, number, f, ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        public static void ShowAll(Form owner, List<AmbiMonitor> monitors)
        {
            for (int i = 0; i < monitors.Count; i++)
            {
                string name = monitors[i].DeviceName;
                Screen screen = Array.Find(Screen.AllScreens, s => s.DeviceName == name);
                if (screen != null) new MonitorNumber((i + 1).ToString(), screen.Bounds, DialogStyle.Px(owner, 200)).Show(owner);
            }
        }
    }
}
