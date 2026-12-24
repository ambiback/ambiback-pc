using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace AmbiBack
{
    /// <summary>
    /// The light on the wall behind the monitors of the map. Points along the edges of the pictures shine with a soft
    /// falloff; where the light of several points or monitors meets, it adds up. Computed on a coarse grid and drawn enlarged.
    /// </summary>
    internal sealed class LightGlow
    {
        private const float Strength = 0.85f;   // some of the wall stays visible
        private readonly int cell, columns, rows;
        private readonly float sigma;
        private readonly float[] light;         // R, G, B per cell
        private int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;   // the cells with light

        /// <param name="size">Area of the wall.</param>
        /// <param name="cell">Size of a grid cell.</param>
        /// <param name="sigma">How far the light reaches: about 60 % are left at this distance.</param>
        public LightGlow(Size size, int cell, float sigma)
        {
            this.cell = Math.Max(1, cell);
            this.sigma = sigma;
            columns = size.Width / this.cell + 1;
            rows = size.Height / this.cell + 1;
            light = new float[columns * rows * 3];
        }

        /// <summary>A light at a place; spacing is the distance to the next one, so a row has an even brightness.</summary>
        public void Add(float x, float y, float spacing, Color color)
        {
            int max = Math.Max(color.R, Math.Max(color.G, color.B));
            if (max == 0) return;
            // Dark colors a little brighter, a lamp in the room looks like that too
            float k = (float)(Math.Pow(max / 255.0, -0.45) * spacing / (sigma * Math.Sqrt(2 * Math.PI)));
            float r = color.R * k, g = color.G * k, b = color.B * k, reach = 3 * sigma, f = -0.5f / (sigma * sigma);
            int x0 = Math.Max(0, (int)((x - reach) / cell)), x1 = Math.Min(columns - 1, (int)((x + reach) / cell));
            int y0 = Math.Max(0, (int)((y - reach) / cell)), y1 = Math.Min(rows - 1, (int)((y + reach) / cell));
            if (x1 < x0 || y1 < y0) return;
            left = Math.Min(left, x0);
            top = Math.Min(top, y0);
            right = Math.Max(right, x1);
            bottom = Math.Max(bottom, y1);
            var across = new float[x1 - x0 + 1];
            for (int i = x0; i <= x1; i++)
            {
                float d = (i + 0.5f) * cell - x;
                across[i - x0] = (float)Math.Exp(d * d * f);
            }
            for (int j = y0; j <= y1; j++)
            {
                float d = (j + 0.5f) * cell - y, down = (float)Math.Exp(d * d * f);
                int o = (j * columns + x0) * 3;
                for (int i = x0; i <= x1; i++, o += 3)
                {
                    float w = down * across[i - x0];
                    light[o] += r * w;
                    light[o + 1] += g * w;
                    light[o + 2] += b * w;
                }
            }
        }

        public void Draw(Graphics g)
        {
            if (right < left) return;
            int w = right - left + 1, h = bottom - top + 1;
            var pixels = new int[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                int o = ((top + i / w) * columns + left + i % w) * 3;
                float max = Math.Max(light[o], Math.Max(light[o + 1], light[o + 2]));
                if (max < 1) continue;
                // Premultiplied: the brightest channel is the opacity, too much light keeps its hue
                float k = Strength * Math.Min(1, 255 / max);
                pixels[i] = (int)(max * k) << 24 | (int)(light[o] * k) << 16 | (int)(light[o + 1] * k) << 8 | (int)(light[o + 2] * k);
            }
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                bmp.UnlockBits(data);
                GraphicsState state = g.Save();
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(bmp, new Rectangle(left * cell, top * cell, w * cell, h * cell));
                g.Restore(state);
            }
        }
    }
}
