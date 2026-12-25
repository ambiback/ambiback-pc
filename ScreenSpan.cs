using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace AmbiBack
{
    /// <summary>The place of one monitor in a picture.</summary>
    public struct ScreenPart
    {
        /// <summary><see cref="FrameBuffer.Key"/> of the monitor.</summary>
        public int Key;
        public Rectangle Area;
        /// <summary>False while the monitor is stopped or delivers no picture; its area is black then.</summary>
        public bool Active;
    }

    /// <summary>
    /// The pictures of several monitors joined to one, as they are arranged in Windows. For a device it is a frame
    /// like that of a single monitor: a strip runs around the outside. The picture is put together when a device
    /// asks for it (<see cref="Refresh"/>).
    /// </summary>
    public class ScreenSpan : FrameBuffer
    {
        // The capture reads the screen in a quarter of its size, so the usual case is a plain copy
        private const int Shrink = 2;

        private readonly FrameBuffer[] sources;
        private readonly Rectangle[] desktops;
        private readonly long[] seen;
        private ScreenPart[] parts;

        public ScreenSpan(IEnumerable<FrameBuffer> monitors)
        {
            sources = monitors.ToArray();
            desktops = new Rectangle[sources.Length];
            seen = new long[sources.Length];
            Refresh();
        }

        public override IList<ScreenPart> Parts { get { lock (Sync) return (ScreenPart[])parts.Clone(); } }

        /// <summary>Interrupted when no monitor delivers a picture.</summary>
        public override bool IsCaptureInterrupted(int minMs = 3000)
        {
            return sources.All(s => !s.IsRunning || s.IsCaptureInterrupted(minMs));
        }

        public override void Refresh()
        {
            lock (Sync)
            {
                bool changed = false;
                if (parts == null || sources.Where((s, i) => s.Desktop != desktops[i]).Any())
                {
                    Arrange();
                    changed = true;
                }
                for (int i = 0; i < sources.Length; i++)
                {
                    FrameBuffer source = sources[i];
                    lock (source.Sync)
                    {
                        bool active = source.Pixels != null && source.IsRunning && !source.IsCaptureInterrupted();
                        if (active != parts[i].Active)
                        {
                            parts[i].Active = active;
                            Layout++;
                            seen[i] = -1;
                            changed = true;
                            if (!active) Clear(parts[i].Area);
                        }
                        if (!active || source.FrameNumber == seen[i]) continue;
                        Copy(source, parts[i].Area);
                        seen[i] = source.FrameNumber;
                        changed = true;
                    }
                }
                if (changed) FrameNumber++;
            }
        }

        private void Arrange()
        {
            Rectangle[] now = sources.Select(s => s.Desktop).ToArray();
            Rectangle[] areas = Arrange(now, out float columns, out float rows);
            var placed = new ScreenPart[sources.Length];
            for (int i = 0; i < placed.Length; i++)
            {
                placed[i] = new ScreenPart { Key = sources[i].Key, Area = areas[i] };
                seen[i] = -1;
            }
            int width = areas.Max(a => a.Right), height = areas.Max(a => a.Bottom);
            var pixels = new byte[width * height * 4];
            // Together: the thread of a device that is switched off is aborted, and other devices use this picture too
            try { }
            finally
            {
                parts = placed;
                Width = width;
                Height = height;
                Pixels = pixels;
            }
            Columns = columns;
            Rows = rows;
            Layout++;
            now.CopyTo(desktops, 0);   // last: an interrupted change is done again
        }

        /// <summary>
        /// Places the monitors in the joined picture. Side by side they get the same height, one above the other the
        /// same width, so a different resolution or offset leaves no gap at the edge. Any other arrangement
        /// keeps the places from Windows; what no monitor covers stays black.
        /// </summary>
        public static Rectangle[] Arrange(Rectangle[] desktops, out float columns, out float rows)
        {
            var d = (Rectangle[])desktops.Clone();
            for (int i = 0; i < d.Length; i++)
                if (d[i].Width <= 0 || d[i].Height <= 0)   // unknown: right of the others
                    d[i] = new Rectangle(d.Where((r, k) => k < i || r.Width > 0).Select(r => r.Right).DefaultIfEmpty(0).Max(), 0, 1920, 1080);

            int n = d.Length;
            bool beside = true, above = true;
            for (int i = 0; i < n; i++)
                for (int k = i + 1; k < n; k++)
                {
                    int x = Math.Min(d[i].Right, d[k].Right) - Math.Max(d[i].Left, d[k].Left);
                    int y = Math.Min(d[i].Bottom, d[k].Bottom) - Math.Max(d[i].Top, d[k].Top);
                    beside &= 2 * x < Math.Min(d[i].Width, d[k].Width);
                    above &= 2 * y < Math.Min(d[i].Height, d[k].Height);
                }

            var areas = new Rectangle[n];
            if (beside)
            {
                int h = d.Max(r => r.Height), x = 0;
                foreach (int i in Enumerable.Range(0, n).OrderBy(i => d[i].Left))
                {
                    int w = (int)((long)d[i].Width * h / d[i].Height);
                    areas[i] = new Rectangle(x, 0, w, h);
                    x += w;
                }
                columns = n;
                rows = 1;
            }
            else if (above)
            {
                int w = d.Max(r => r.Width), y = 0;
                foreach (int i in Enumerable.Range(0, n).OrderBy(i => d[i].Top))
                {
                    int h = (int)((long)d[i].Height * w / d[i].Width);
                    areas[i] = new Rectangle(0, y, w, h);
                    y += h;
                }
                columns = 1;
                rows = n;
            }
            else
            {
                int left = d.Min(r => r.Left), top = d.Min(r => r.Top);
                for (int i = 0; i < n; i++)
                    areas[i] = new Rectangle(d[i].Left - left, d[i].Top - top, d[i].Width, d[i].Height);
                columns = (float)(areas.Max(a => a.Right) / areas.Average(a => a.Width));
                rows = (float)(areas.Max(a => a.Bottom) / areas.Average(a => a.Height));
            }
            for (int i = 0; i < n; i++)
                areas[i] = Rectangle.FromLTRB(areas[i].Left >> Shrink, areas[i].Top >> Shrink, Math.Max(1, areas[i].Right >> Shrink), Math.Max(1, areas[i].Bottom >> Shrink));
            return areas;
        }

        private void Clear(Rectangle area)
        {
            for (int y = area.Top; y < area.Bottom; y++)
                Array.Clear(Pixels, (y * Width + area.Left) * 4, area.Width * 4);
        }

        private unsafe void Copy(FrameBuffer source, Rectangle area)
        {
            int w = source.Width, h = source.Height;
            if (w == area.Width && h == area.Height)
            {
                for (int y = 0; y < h; y++)
                    Buffer.BlockCopy(source.Pixels, y * w * 4, Pixels, ((area.Top + y) * Width + area.Left) * 4, w * 4);
                return;
            }
            fixed (byte* from = source.Pixels, to = Pixels)
                for (int y = 0; y < area.Height; y++)
                {
                    uint* s = (uint*)from + (long)(y * h / area.Height) * w;
                    uint* t = (uint*)to + (long)(area.Top + y) * Width + area.Left;
                    for (int x = 0; x < area.Width; x++)
                        t[x] = s[x * w / area.Width];
                }
        }
    }

    /// <summary>
    /// The screen areas a lamp follows: for each monitor a selection of the 12 sectors at the edge (counterclockwise
    /// from the bottom right: three right, three on top, three left, three at the bottom). Never changes; an edit
    /// makes a new object, so the device threads can read it at any time.
    /// </summary>
    public sealed class ScreenAreas
    {
        public const int Sectors = 12;
        public const int AllSectors = (1 << Sectors) - 1;

        /// <summary>No own choice: the lamp follows its usual areas on the picture of its monitor(s).</summary>
        public static readonly ScreenAreas None = new ScreenAreas(new SortedDictionary<int, int>());

        private readonly SortedDictionary<int, int> masks;

        private ScreenAreas(SortedDictionary<int, int> masks) { this.masks = masks; }

        public bool IsEmpty { get { return masks.Count == 0; } }
        public ICollection<int> Keys { get { return masks.Keys; } }
        /// <summary>The sectors of all monitors in one mask.</summary>
        public int Union { get { return masks.Values.Aggregate(0, (a, b) => a | b); } }

        public int Mask(int key)
        {
            return masks.TryGetValue(key, out int mask) ? mask : 0;
        }

        public static ScreenAreas Of(int key, int mask)
        {
            return new ScreenAreas(new SortedDictionary<int, int> { { key, mask & AllSectors } });
        }

        /// <summary>The same sectors on each of these monitors.</summary>
        public static ScreenAreas OnEach(IEnumerable<int> keys, int mask)
        {
            return new ScreenAreas(new SortedDictionary<int, int>(keys.ToDictionary(k => k, k => mask & AllSectors)));
        }

        /// <summary>
        /// The same choice on these monitors. A monitor that is new gets the sectors of all others, so "left" stays left.
        /// </summary>
        public ScreenAreas MovedTo(IEnumerable<int> keys)
        {
            if (Union == 0) return None;
            return new ScreenAreas(new SortedDictionary<int, int>(keys.ToDictionary(k => k, k => Mask(k) != 0 ? Mask(k) : Union)));
        }

        /// <summary>
        /// With one sector switched on or off. A monitor without a sector is left out, except the last one:
        /// then the lamp stays with that monitor and is dark.
        /// </summary>
        public ScreenAreas With(int key, int sector, bool on)
        {
            int mask = on ? Mask(key) | 1 << sector : Mask(key) & ~(1 << sector);
            var next = new SortedDictionary<int, int>();
            foreach (var m in masks)
                if (m.Key != key && m.Value != 0) next[m.Key] = m.Value;
            if (mask != 0 || next.Count == 0) next[key] = mask;
            return new ScreenAreas(next);
        }

        /// <summary>
        /// The same places on the joined picture, as sectors of the single monitors: "left" is the left edge of the
        /// left monitor, "top" the middle third of the whole upper edge.
        /// </summary>
        public static ScreenAreas FromJoined(int mask, IList<ScreenPart> parts)
        {
            if (parts.Count == 1) return Of(parts[0].Key, mask);
            var whole = parts.Select(p => p.Area).Aggregate(Rectangle.Union);
            var result = new SortedDictionary<int, int>();
            foreach (ScreenPart p in parts)
            {
                int own = 0;
                for (int i = 0; i < Sectors; i++)
                {
                    int side = i / 3;
                    bool outside = side == 0 ? p.Area.Right >= whole.Right - 1 : side == 1 ? p.Area.Top <= whole.Top + 1
                        : side == 2 ? p.Area.Left <= whole.Left + 1 : p.Area.Bottom >= whole.Bottom - 1;
                    if (!outside) continue;
                    // The third of the whole edge that has the middle of this sector
                    Rectangle r = SectorRectangle(p.Area, i, 10);
                    int third = side % 2 == 1 ? (r.Left + r.Width / 2 - whole.Left) * 3 / whole.Width : (r.Top + r.Height / 2 - whole.Top) * 3 / whole.Height;
                    third = Math.Max(0, Math.Min(2, third));
                    int joined = side * 3 + (side == 0 || side == 1 ? 2 - third : third);
                    if ((mask & 1 << joined) != 0) own |= 1 << i;
                }
                if (own != 0) result[p.Key] = own;
            }
            if (result.Count == 0) result[parts[0].Key] = 0;
            return new ScreenAreas(result);
        }

        /// <summary>The chosen sectors on the monitors that deliver a picture.</summary>
        public List<Rectangle> Rectangles(IList<ScreenPart> parts, int innerPercent)
        {
            var result = new List<Rectangle>();
            foreach (ScreenPart p in parts)
                for (int i = 0; i < Sectors && p.Active; i++)
                    if ((Mask(p.Key) & 1 << i) != 0)
                        result.Add(SectorRectangle(p.Area, i, innerPercent));
            return result;
        }

        /// <summary>Whether one of the chosen monitors is part of this picture.</summary>
        public bool IsOn(IList<ScreenPart> parts)
        {
            return parts.Any(p => masks.ContainsKey(p.Key));
        }

        public static Rectangle SectorRectangle(Rectangle screen, int sector, int innerPercent)
        {
            int w = screen.Width / 3, h = screen.Height / 3, dx = screen.Width * innerPercent / 100, dy = screen.Height * innerPercent / 100;
            int k = sector % 3;
            switch (sector / 3)
            {
                case 0: return new Rectangle(screen.Right - dx, screen.Top + (2 - k) * h, dx, h);
                case 1: return new Rectangle(screen.Left + (2 - k) * w, screen.Top, w, dy);
                case 2: return new Rectangle(screen.Left, screen.Top + k * h, dx, h);
                default: return new Rectangle(screen.Left + k * w, screen.Bottom - dy, w, dy);
            }
        }

        public static int ToMask(byte[] sectors)
        {
            int mask = 0;
            for (int i = 0; sectors != null && i < sectors.Length && i < Sectors; i++)
                if (sectors[i] == 1) mask |= 1 << i;
            return mask;
        }

        public static byte[] ToSectors(int mask)
        {
            return Enumerable.Range(0, Sectors).Select(i => (byte)(mask >> i & 1)).ToArray();
        }

        /// <summary>For the settings file: "monitor:mask" for each monitor, separated by semicolons.</summary>
        public override string ToString()
        {
            return string.Join(";", masks.Select(m => m.Key + ":" + m.Value));
        }

        public static ScreenAreas Parse(string text)
        {
            var masks = new SortedDictionary<int, int>();
            foreach (string item in (text ?? "").Split(';'))
            {
                string[] v = item.Split(':');
                if (v.Length == 2 && int.TryParse(v[0], out int key) && int.TryParse(v[1], out int mask))
                    masks[key] = mask & AllSectors;
            }
            return masks.Count == 0 ? None : new ScreenAreas(masks);
        }
    }
}
