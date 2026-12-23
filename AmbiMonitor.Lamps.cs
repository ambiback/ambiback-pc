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
                        foreach (LampRegion r in joined)
                            regions.Add(new LampRegion
                            {
                                Area = new RectangleF((r.Area.X * w - p.Area.X) / p.Area.Width, (r.Area.Y * h - p.Area.Y) / p.Area.Height,
                                    r.Area.Width * w / p.Area.Width, r.Area.Height * h / p.Area.Height),
                                Color = r.Color,
                            });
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
