using System;
using System.Collections.Generic;
using System.Drawing;

namespace AmbiBack
{
    /// <summary>
    /// The map of the Light page shows the picture with the light the lamps of this monitor throw on the wall behind it.
    /// The controls for the strip layout are on the cards next to the pages of the systems.
    /// </summary>
    public partial class AmbiMonitor
    {
        private const int GlowHori = 15, GlowVert = 9;   // light points per side; a zone has a third of them
        private bool lampView = true;

        /// <summary>True while no lamp is being set up: only the picture, without the setup controls.</summary>
        internal bool LampView
        {
            get { return lampView; }
            set
            {
                if (lampView == value) return;
                lampView = value;
                SetControlsVisibility();
                Invalidate();
            }
        }

        /// <summary>The areas the lamp selected on the Light page follows here, as a mask of the 12 sectors; 0 for none.</summary>
        internal int MarkedAreas { get; set; }

        /// <summary>
        /// A line in the selection color outside of the places the selected lamp follows. With zones it is a row of
        /// boxes like checkboxes: filled where the lamp follows the monitor, empty where it could.
        /// </summary>
        internal void DrawMarks(Graphics g, Rectangle pic, bool zones)
        {
            if (MarkedAreas == 0 && !zones) return;
            Rectangle outer = Rectangle.Inflate(pic, DialogStyle.Px(this, zones ? 26 : 21), DialogStyle.Px(this, zones ? 26 : 21));
            using (var on = new SolidBrush(Theme.WallAccent))
            using (var off = new Pen(Theme.ControlBorder))
                for (int i = 0; i < ScreenAreas.Sectors; i++)
                {
                    bool marked = (MarkedAreas & 1 << i) != 0;
                    if (!marked && !zones) continue;
                    int line = DialogStyle.Px(this, zones ? 9 : 3);
                    Rectangle r = ScreenAreas.SectorRectangle(pic, i, 10);
                    switch (i / 3)
                    {
                        case 0: r = new Rectangle(outer.Right - line, r.Top, line, r.Height); break;
                        case 1: r = new Rectangle(r.Left, outer.Top, r.Width, line); break;
                        case 2: r = new Rectangle(outer.Left, r.Top, line, r.Height); break;
                        default: r = new Rectangle(r.Left, outer.Bottom - line, r.Width, line); break;
                    }
                    // A small gap between the zones
                    if (zones) r = i / 3 % 2 == 0 ? Rectangle.Inflate(r, 0, -2) : Rectangle.Inflate(r, -2, 0);
                    if (marked) g.FillRectangle(on, r);
                    else g.DrawRectangle(off, r.X, r.Y, r.Width - 1, r.Height - 1);
                }
        }

        /// <summary>What the lamps of this monitor show, or only one device; empty while nothing runs.</summary>
        internal List<LampRegion> LampRegions(CDevice only)
        {
            var regions = new List<LampRegion>();
            foreach (CDevice d in AmbiBackRunning && MonitorEnabled ? m_aDevices : new System.Collections.ArrayList())
            {
                if (only != null && d != only) continue;
                ScreenSpan span = d.Frame as ScreenSpan;
                if (span == null)
                {
                    d.AddLampRegions(regions);
                    continue;
                }
                // On a picture of several monitors: the part of this one
                var joined = new List<LampRegion>();
                d.AddLampRegions(joined);
                float w = span.Width, h = span.Height;
                foreach (ScreenPart p in span.Parts)
                    if (p.Key == ScreenKey)
                        regions.AddRange(OnPart(joined, p.Area, w, h));
            }
            return regions;
        }

        /// <summary>
        /// The regions of a joined picture (w x h) on one of its monitors. Regions that only touch this monitor
        /// at the common edge belong to its neighbor and are left out.
        /// </summary>
        internal static List<LampRegion> OnPart(List<LampRegion> joined, RectangleF part, float w, float h)
        {
            var result = new List<LampRegion>();
            foreach (LampRegion r in joined)
            {
                var area = new RectangleF((r.Area.X * w - part.X) / part.Width, (r.Area.Y * h - part.Y) / part.Height,
                    r.Area.Width * w / part.Width, r.Area.Height * h / part.Height);
                RectangleF seen = RectangleF.Intersect(area, new RectangleF(0, 0, 1, 1));
                if (seen.Width > 0.005f && seen.Height > 0.005f)
                    result.Add(new LampRegion { Area = seen, Color = r.Color });
            }
            return result;
        }

        /// <summary>
        /// The light this monitor throws on the wall. A lamp with one color shines behind the zones it follows here;
        /// otherwise every place has the color of the device, or without one of all lamps, and none where no lamp is.
        /// </summary>
        internal void AddGlow(LightGlow glow, Rectangle pic, CDevice device, Color? oneColor)
        {
            List<LampRegion> regions = oneColor == null ? LampRegions(device) : null;
            if (!AmbiBackRunning || !MonitorEnabled || regions != null && regions.Count == 0) return;
            Color At(int side, float along, float x, float y)
            {
                if (regions != null) return LampAt(regions, x, y) ?? Color.Empty;
                return (MarkedAreas & 1 << side * 3 + Math.Min(2, (int)(along * 3))) != 0 ? oneColor.Value : Color.Empty;
            }
            // Counted counterclockwise from the bottom right, like the sectors
            float stepX = (float)pic.Width / GlowHori, stepY = (float)pic.Height / GlowVert;
            for (int i = 0; i < GlowHori; i++)
            {
                float a = (i + 0.5f) / GlowHori;
                glow.Add(pic.Right - a * pic.Width, pic.Top, stepX, At(1, a, 1 - a, 0.03f));
                glow.Add(pic.Left + a * pic.Width, pic.Bottom, stepX, At(3, a, a, 0.97f));
            }
            for (int i = 0; i < GlowVert; i++)
            {
                float a = (i + 0.5f) / GlowVert;
                glow.Add(pic.Right, pic.Bottom - a * pic.Height, stepY, At(0, a, 0.97f, 1 - a));
                glow.Add(pic.Left, pic.Top + a * pic.Height, stepY, At(2, a, 0.03f, a));
            }
        }

        /// <summary>Color of the smallest region at this place of the screen edge; a neutral gray where no lamp is.</summary>
        internal static Color ColorAt(List<LampRegion> regions, float x, float y)
        {
            return LampAt(regions, x, y) ?? Theme.WallNoLamp;
        }

        private static Color? LampAt(List<LampRegion> regions, float x, float y)
        {
            Color? best = null;
            float bestArea = float.MaxValue;
            foreach (LampRegion r in regions)
            {
                // Some regions begin a little inside of the edge
                RectangleF a = RectangleF.Inflate(r.Area, 0.04f, 0.04f);
                float area = r.Area.Width * r.Area.Height;
                if (area <= 0 || area >= bestArea || !a.Contains(x, y)) continue;
                best = r.Color;
                bestArea = area;
            }
            return best;
        }
    }
}
