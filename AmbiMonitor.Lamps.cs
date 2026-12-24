using System;
using System.Collections.Generic;
using System.Drawing;

namespace AmbiBack
{
    /// <summary>
    /// On the Light page the picture has a frame with the colors the lamps of this monitor show at that place.
    /// The controls for the strip layout are on the pages of the systems.
    /// </summary>
    public partial class AmbiMonitor
    {
        private const int LampsHori = 16, LampsVert = 9;
        private bool lampView = true, lampsDrawn;

        /// <summary>True on the Light page: colors around the picture instead of the setup controls.</summary>
        internal bool LampView
        {
            get { return lampView; }
            set
            {
                if (lampView == value) return;
                lampView = value;
                lampsDrawn = false;
                SetControlsVisibility();
                Invalidate();
            }
        }

        /// <summary>Called several times per second while the Light page is open.</summary>
        internal void ShowLamps()
        {
            bool draw = lampView && AmbiBackRunning && MonitorEnabled;
            if (draw && IsHandleCreated)
                using (Graphics g = CreateGraphics())
                    DrawLamps(g);
            else if (lampsDrawn)
                Invalidate();
            lampsDrawn = draw;
        }

        private int markedAreas;

        /// <summary>The areas the lamp selected on the Light page follows here, as a mask of the 12 sectors; 0 for none.</summary>
        internal int MarkedAreas
        {
            get { return markedAreas; }
            set
            {
                if (markedAreas == value) return;
                markedAreas = value;
                if (lampView) Invalidate();
            }
        }

        /// <summary>A line in the selection color outside of the places the selected lamp follows.</summary>
        private void DrawMarks(Graphics g)
        {
            if (!lampView || markedAreas == 0) return;
            int line = DialogStyle.Px(this, 3);
            Rectangle outer = Rectangle.Inflate(monPreview.Bounds, DialogStyle.Px(this, 21), DialogStyle.Px(this, 21));
            Rectangle pic = monPreview.Bounds;
            using (var b = new SolidBrush(Theme.Accent))
                for (int i = 0; i < ScreenAreas.Sectors; i++)
                {
                    if ((markedAreas & 1 << i) == 0) continue;
                    Rectangle r = ScreenAreas.SectorRectangle(pic, i, 10);
                    switch (i / 3)
                    {
                        case 0: r = new Rectangle(outer.Right - line, r.Top, line, r.Height); break;
                        case 1: r = new Rectangle(r.Left, outer.Top, r.Width, line); break;
                        case 2: r = new Rectangle(outer.Left, r.Top, line, r.Height); break;
                        default: r = new Rectangle(r.Left, outer.Bottom - line, r.Width, line); break;
                    }
                    g.FillRectangle(b, r);
                }
        }

        private void DrawLamps(Graphics g)
        {
            if (!lampView || !AmbiBackRunning || !MonitorEnabled) return;
            var regions = new List<LampRegion>();
            foreach (CDevice d in m_aDevices)
            {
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

            Rectangle pic = monPreview.Bounds;
            int gap = DialogStyle.Px(this, 5), size = DialogStyle.Px(this, 10);
            for (int i = 0; i < LampsHori; i++)
            {
                int x0 = pic.Left + pic.Width * i / LampsHori, x1 = pic.Left + pic.Width * (i + 1) / LampsHori;
                float x = (i + 0.5f) / LampsHori;
                DrawLamp(g, new Rectangle(x0 + 1, pic.Top - gap - size, x1 - x0 - 2, size), ColorAt(regions, x, 0.03f));
                DrawLamp(g, new Rectangle(x0 + 1, pic.Bottom + gap, x1 - x0 - 2, size), ColorAt(regions, x, 0.97f));
            }
            for (int i = 0; i < LampsVert; i++)
            {
                int y0 = pic.Top + pic.Height * i / LampsVert, y1 = pic.Top + pic.Height * (i + 1) / LampsVert;
                float y = (i + 0.5f) / LampsVert;
                DrawLamp(g, new Rectangle(pic.Left - gap - size, y0 + 1, size, y1 - y0 - 2), ColorAt(regions, 0.03f, y));
                DrawLamp(g, new Rectangle(pic.Right + gap, y0 + 1, size, y1 - y0 - 2), ColorAt(regions, 0.97f, y));
            }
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

        private static void DrawLamp(Graphics g, Rectangle r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillRectangle(b, r);
        }

        /// <summary>Color of the smallest region at this place of the screen edge; a neutral gray where no lamp is.</summary>
        internal static Color ColorAt(List<LampRegion> regions, float x, float y)
        {
            Color best = Theme.Separator;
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
