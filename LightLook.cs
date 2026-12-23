using System;
using System.Diagnostics;
using System.Drawing;

namespace AmbiBack
{
    /// <summary>How the light behaves on all lamps; stored as a number in the settings.</summary>
    public enum LightLookMode { Calm = 0, Normal = 1, Vivid = 2 }

    /// <summary>
    /// Brightness and look of all lamps together (Light page). It is the last step before a device sends its
    /// colors, after the settings of the device itself, and never changes those. With 100 % and Normal the
    /// colors pass unchanged. Every device has its own instance: the calm look remembers the last colors.
    /// </summary>
    public class LightLook
    {
        public const int MinBrightness = 5;
        private const double CalmMs = 600;      // time constant of the calm look
        private const float VividFactor = 1.4f;

        private static volatile int brightness = 100;
        private static volatile int mode = (int)LightLookMode.Normal;

        /// <summary>Brightness of all lamps in percent.</summary>
        public static int Brightness
        {
            get { return brightness; }
            set { brightness = Math.Max(MinBrightness, Math.Min(100, value)); }
        }

        public static LightLookMode Mode
        {
            get { return (LightLookMode)mode; }
            set { mode = Enum.IsDefined(typeof(LightLookMode), value) ? (int)value : (int)LightLookMode.Normal; }
        }

        private readonly Stopwatch clock = new Stopwatch();
        private float[] state = new float[0];
        private float alpha = 1f, scale = 1f;
        private bool vivid;
        private volatile int[] shown = new int[0];

        /// <summary>
        /// The colors of the last frame as ARGB, one per LED or channel, before the common brightness (a dimmed
        /// LED still looks colorful, a dimmed pixel does not). Read by the main window while the device sends.
        /// </summary>
        public int[] Shown { get { return shown; } }

        /// <summary>Starts a frame with this many colors.</summary>
        public void Begin(int count)
        {
            Begin(count, clock.IsRunning ? clock.Elapsed.TotalMilliseconds : 0);
            clock.Restart();
        }

        /// <summary>Same with a given time since the last frame (self test).</summary>
        public void Begin(int count, double elapsedMs)
        {
            LightLookMode m = Mode;
            vivid = m == LightLookMode.Vivid;
            scale = Brightness / 100f;
            alpha = m == LightLookMode.Calm ? (float)(1 - Math.Exp(-elapsedMs / CalmMs)) : 1f;
            if (state.Length != count * 3)
            {
                state = new float[count * 3];
                shown = new int[count];
                alpha = 1f;
            }
        }

        /// <summary>Color number <paramref name="index"/> of the frame; the results are 0 to 255.</summary>
        public void Apply(int index, Color c, out float r, out float g, out float b)
        {
            r = c.R;
            g = c.G;
            b = c.B;
            if (vivid)
            {
                // More saturation with the same brightness: the strongest channel stays, the others go down
                float max = Math.Max(r, Math.Max(g, b));
                r = Math.Max(0, max - (max - r) * VividFactor);
                g = Math.Max(0, max - (max - g) * VividFactor);
                b = Math.Max(0, max - (max - b) * VividFactor);
            }
            int o = index * 3;
            if (alpha < 1f)
            {
                r = state[o] + (r - state[o]) * alpha;
                g = state[o + 1] + (g - state[o + 1]) * alpha;
                b = state[o + 2] + (b - state[o + 2]) * alpha;
            }
            state[o] = r;
            state[o + 1] = g;
            state[o + 2] = b;
            shown[index] = 255 << 24 | ToByte(r) << 16 | ToByte(g) << 8 | ToByte(b);
            r *= scale;
            g *= scale;
            b *= scale;
        }

        /// <summary>For a lamp whose color another device sends (Hue light in the PC group).</summary>
        public void Show(int argb)
        {
            if (shown.Length != 1) shown = new int[1];
            shown[0] = argb;
        }

        public static byte ToByte(float value)
        {
            return (byte)Math.Max(0, Math.Min(255, (int)(value + 0.5f)));
        }

        /// <summary>Up to four of the shown colors, spread over the LEDs; a mean of a strip would only be muddy.</summary>
        public int[] Samples()
        {
            int[] colors = shown;
            var samples = new int[Math.Min(4, colors.Length)];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = colors[(2 * i + 1) * colors.Length / (2 * samples.Length)];
            return samples;
        }
    }

    /// <summary>Part of the screen (0 to 1) a lamp or LED takes its color from, and the color it shows.</summary>
    public struct LampRegion
    {
        public RectangleF Area;
        public Color Color;
    }
}
