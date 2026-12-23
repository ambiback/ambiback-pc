using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace AmbiBack
{
    /// <summary>
    /// The latest captured frame of one monitor as BGRA bytes. The capture thread writes it once per
    /// frame; the device threads read it. Replaces one Bitmap clone per device and frame. All access
    /// goes through <see cref="Sync"/>, a lock per monitor instead of the global bmpLock.
    /// </summary>
    public class FrameBuffer
    {
        public readonly object Sync = new object();

        /// <summary>Pixels, 4 bytes per pixel (B, G, R, A), rows of Width * 4 bytes without padding.</summary>
        public byte[] Pixels { get; protected set; }
        public int Width { get; protected set; }
        public int Height { get; protected set; }

        /// <summary>Incremented with every new frame; readers can skip work when it did not change.</summary>
        public long FrameNumber { get; protected set; }

        /// <summary>Number that names the monitor in the settings (<see cref="AmbiMonitor.ScreenKey"/>).</summary>
        public int Key { get; set; }
        /// <summary>Place and size of the monitor on the Windows desktop; empty until it is known.</summary>
        public Rectangle Desktop { get; set; }
        /// <summary>Whether the light runs on this monitor; null counts as yes.</summary>
        public Func<bool> Running { get; set; }
        public bool IsRunning { get { return Running == null || Running(); } }

        /// <summary>The monitors in this picture: one, or several in a <see cref="ScreenSpan"/>.</summary>
        public virtual IList<ScreenPart> Parts
        {
            get { return new[] { new ScreenPart { Key = Key, Area = new Rectangle(0, 0, Width, Height), Active = true } }; }
        }
        /// <summary>Incremented when <see cref="Parts"/> change without a change of the size.</summary>
        public int Layout { get; protected set; }
        /// <summary>How many monitors are side by side and one above the other: the depth of the scan regions belongs to one.</summary>
        public float Columns { get; protected set; } = 1;
        public float Rows { get; protected set; } = 1;

        /// <summary>Brings the picture up to date; a single monitor is written by its capture.</summary>
        public virtual void Refresh() { }

        // UTC ticks since when the capture delivers no frames because of an error; 0 = capturing.
        // A static screen also delivers no new frames, so FrameNumber alone cannot tell the two apart.
        private long captureLostSince = 0;

        /// <summary>Set by the monitor when its capture is interrupted (lock screen, display off, DXGI errors) or runs again.</summary>
        public void SetCaptureLost(bool lost)
        {
            if (lost)
                Interlocked.CompareExchange(ref captureLostSince, DateTime.UtcNow.Ticks, 0);
            else
                Interlocked.Exchange(ref captureLostSince, 0);
        }

        /// <summary>
        /// True when the capture has been interrupted for at least minMs. The frame in the buffer is
        /// stale then: devices should not keep showing it (e.g. the colors of the logon screen).
        /// </summary>
        public virtual bool IsCaptureInterrupted(int minMs = 3000)
        {
            long since = Interlocked.Read(ref captureLostSince);
            return since != 0 && (DateTime.UtcNow.Ticks - since) >= minMs * TimeSpan.TicksPerMillisecond;
        }

        /// <summary>Copy a 32 bpp bitmap into the buffer (one LockBits per frame). Called by the capture thread.</summary>
        public void Update(Bitmap source)
        {
            int w = source.Width, h = source.Height;
            BitmapData data = source.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                lock (Sync)
                {
                    if (Pixels == null || Width != w || Height != h)
                    {
                        Pixels = new byte[w * h * 4];
                        Width = w;
                        Height = h;
                    }
                    int row = w * 4;
                    if (data.Stride == row)
                        Marshal.Copy(data.Scan0, Pixels, 0, row * h);
                    else
                        for (int y = 0; y < h; y++)
                            Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), Pixels, y * row, row);
                    FrameNumber++;
                }
            }
            finally
            {
                source.UnlockBits(data);
            }
        }
    }
}
