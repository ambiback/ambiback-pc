using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Xml;

namespace AmbiBack
{
    /// <summary>
    /// Base of the network LED strips whose layout and colors are computed in AmbiBack PC (WLED/DDP,
    /// Govee): the strip runs around the screen like an AmbiBack controller (LEDs per side, start corner and
    /// direction), the device gets the final RGB values. The color sliders and the smoothing (FrameDelay)
    /// are applied here; the subclass connects (<see cref="Connect"/>) and puts the colors on the wire
    /// (<see cref="SendFrame"/>). <see cref="CDeviceLedStripUdp"/> is the base for UDP devices.
    /// </summary>
    [Serializable]
    public abstract class CDeviceLedStrip : CDevice, ILedStripLayout
    {
        /// <summary>Largest LED counts per side the monitor preview offers.</summary>
        public const int MaxPixelHori = 120;
        public const int MaxPixelVert = 60;

        protected bool bInitDone = false;
        private bool connected;
        private IPAddress connectedAddress;
        private bool streaming;
        /// <summary>
        /// A stream has started and was not stopped yet. Unlike the internal streaming flag it survives a lost
        /// connection, so a subclass can tell a reconnect during a stream from a fresh start.
        /// </summary>
        protected bool StreamActive { get; private set; }
        private byte[] rgb;
        private float[] smoothed;

        #region public get/set variables
        public byte PixelHori { get; set; } = 16;
        public byte PixelVert { get; set; } = 8;
        public byte FlexSetupPort1 { get; set; } = (byte)DsFlexSetups.Left_Clock_bottom_left_up;
        public int Port { get; set; }

        /// <summary>LED count the device reported, 0 when unknown.</summary>
        public int ReceiverLedCount { get; set; } = 0;
        /// <summary>What the device reported about itself, e.g. "WLED 0.15.0"; empty when unknown.</summary>
        public string ReceiverInfo { get; set; } = "";

        /// <summary>LEDs of the layout: both sides plus top and bottom.</summary>
        public int PixelTotal { get { return 2 * (Math.Max(1, (int)PixelHori) + Math.Max(1, (int)PixelVert)); } }

        /// <summary>Index into <see cref="ModeTextKeys"/> for devices with modes; stored by the subclass.</summary>
        public byte Mode { get; set; } = 0;
        /// <summary>Localization keys of the modes shown on the Device tab; null when the device has none.</summary>
        public virtual string[] ModeTextKeys { get { return null; } }

        /// <summary>
        /// True when the monitor card shows the strip layout (LEDs per side, start corner, direction) for
        /// this device; false for one-color modes and devices with their own positions (Nanoleaf).
        /// </summary>
        public virtual bool UsesStripLayout { get { return true; } }

        /// <summary>Colors sent per frame: the LEDs of the layout, or e.g. the panels of a Nanoleaf.</summary>
        protected virtual int ColorCount { get { return this.PixelTotal; } }

        /// <summary>Screen region of every color; the strip runs around the screen.</summary>
        protected virtual void CalcScanRegions(int width, int height, Rectangle[] regions)
        {
            this.CalcStripRectangles(this.FlexSetupPort1, Math.Max((byte)1, this.PixelVert), Math.Max((byte)1, this.PixelHori),
                regions.Length, 0, 0, width, height, 0, regions);
        }
        #endregion

        protected CDeviceLedStrip()
        {
            this.Port = this.DefaultPort;
        }

        /// <summary>UDP port of the device.</summary>
        protected abstract int DefaultPort { get; }
        /// <summary>Frame rate of a new device, and after reading an invalid value.</summary>
        protected virtual byte DefaultFramesPerSecond { get { return 50; } }
        protected virtual byte DefaultPixelHori { get { return 16; } }
        protected virtual byte DefaultPixelVert { get { return 8; } }

        #region ILedStripLayout
        public void SetPixelHori(byte bNew)
        {
            this.PixelHori = Math.Max((byte)1, bNew);
            this.bInitDone = false;
        }
        public void SetPixelVert(byte bNew)
        {
            this.PixelVert = Math.Max((byte)1, bNew);
            this.bInitDone = false;
        }
        public void SetFlexPort1(byte bNew)
        {
            this.FlexSetupPort1 = bNew;
            this.bInitDone = false;
        }
        // The layout lives in AmbiBack PC only
        public void SendLedHorizontal() { }
        public void SendLedVertical() { }
        public void SendLedDirection() { }
        #endregion

        /// <summary>Recalculate the scan regions on the next frame (after the region size changed).</summary>
        public void RecalculateScanAreas()
        {
            this.bInitDone = false;
        }

        #region Virtual Public functions
        public override void InitClass()
        {
            this.PixelHori = this.DefaultPixelHori;
            this.PixelVert = this.DefaultPixelVert;
            this.SetDeviceID();

            this.FramesPerSecond = this.DefaultFramesPerSecond;
            this.MaxFramesPerSecond = 60;
            this.StepFramesPerSecond = 5;
            this.InnerSizePercent = 15;

            // Smoothing in ms (0 = off), done here
            this.FrameDelay = 0;
            this.MinFrameDelay = 0;
            this.MaxFrameDelay = 1000;
            this.StepFrameDelay = 10;

            this.EditColorRedPercent = true;
            this.EditColorGreenPercent = true;
            this.EditColorBluePercent = true;
            this.EditColorBoostPercent = true;
            this.EditValueGainPercent = true;      // applied in AdjustColor (UseDeviceValueGainPercent is false)
            this.EditMaxBrightnessPercent = true;
            this.EditMinimumLuminosityPercent = true;
            this.EditDeviceName = true;
            this.EditFramesPerSecond = true;
            this.EditFrameDelay = true;
        }

        public override void ProcessPayloadData(byte[] bData)
        {
        }

        public override void WriteChildXml(XmlWriter writer)
        {
            try
            {
                this.WriteXmlElement(writer, "PixelHori", this.PixelHori);
                this.WriteXmlElement(writer, "PixelVert", this.PixelVert);
                this.WriteXmlElement(writer, "FlexSetupPort1", this.FlexSetupPort1);
                this.WriteXmlElement(writer, "Port", this.Port);
                this.WriteXmlElement(writer, "FramesPerSecond", this.FramesPerSecond);
                this.WriteXmlElement(writer, "InnerSizePercent", this.InnerSizePercent);
                this.WriteXmlElement(writer, "ColorBoostPercent", this.ColorBoostPercent);
                this.WriteXmlElement(writer, "ColorRedPercent", this.ColorRedPercent);
                this.WriteXmlElement(writer, "ColorGreenPercent", this.ColorGreenPercent);
                this.WriteXmlElement(writer, "ColorBluePercent", this.ColorBluePercent);
                this.WriteXmlElement(writer, "MaxBrightnessPercent", this.MaxBrightnessPercent);
                this.WriteXmlElement(writer, "MinimumLuminosityPercent", this.MinimumLuminosityPercent);
                this.WriteXmlElement(writer, "ValueGainPercent", this.ValueGainPercent);
                this.WriteXmlElement(writer, "FrameDelay", this.FrameDelay);
                this.WriteXmlElement(writer, "ReceiverLedCount", this.ReceiverLedCount);
                writer.WriteElementString("ReceiverInfo", this.ReceiverInfo ?? "");
                writer.WriteElementString("InternalNetworkMAC", this.InternalNetworkMAC ?? "");
                this.WriteStripXml(writer);
                this.WriteAreas(writer);
            }
            catch (Exception ex)
            {
                CGlobals.HandleException("WriteXml", ex);
            }
        }

        public override void ReadChildXml(XmlReader reader)
        {
            try
            {
                this.PixelHori = Math.Max((byte)1, this.ReadXmlElementAsByte(reader, "PixelHori", this.DefaultPixelHori));
                this.PixelVert = Math.Max((byte)1, this.ReadXmlElementAsByte(reader, "PixelVert", this.DefaultPixelVert));
                this.FlexSetupPort1 = this.ReadXmlElementAsByte(reader, "FlexSetupPort1", (byte)DsFlexSetups.Left_Clock_bottom_left_up);
                this.Port = this.ReadXmlElementAsInt(reader, "Port", this.DefaultPort);
                this.FramesPerSecond = this.ReadXmlElementAsByte(reader, "FramesPerSecond", this.DefaultFramesPerSecond);
                this.InnerSizePercent = this.ReadXmlElementAsByte(reader, "InnerSizePercent", 15);
                this.ColorBoostPercent = this.ReadXmlElementAsByte(reader, "ColorBoostPercent", 0);
                this.ColorRedPercent = this.ReadXmlElementAsByte(reader, "ColorRedPercent", 100);
                this.ColorGreenPercent = this.ReadXmlElementAsByte(reader, "ColorGreenPercent", 100);
                this.ColorBluePercent = this.ReadXmlElementAsByte(reader, "ColorBluePercent", 100);
                this.MaxBrightnessPercent = this.ReadXmlElementAsByte(reader, "MaxBrightnessPercent", 100);
                this.MinimumLuminosityPercent = this.ReadXmlElementAsByte(reader, "MinimumLuminosityPercent", 0);
                this.ValueGainPercent = Math.Max(100, this.ReadXmlElementAsInt(reader, "ValueGainPercent", 100));
                this.FrameDelay = this.ReadXmlElementAsInt(reader, "FrameDelay", 0);
                this.ReceiverLedCount = this.ReadXmlElementAsInt(reader, "ReceiverLedCount", 0);
                this.ReceiverInfo = reader.ReadElementContentAsString("ReceiverInfo", "");
                string mac = reader.ReadElementContentAsString("InternalNetworkMAC", "");
                this.InternalNetworkMAC = mac.Length > 0 ? mac : null;
                this.ReadStripXml(reader);
                this.ReadAreas(reader);
            }
            catch (Exception ex)
            {
                CGlobals.HandleException("ReadXml", ex);
            }
            finally
            {
                if (this.Port <= 0 || this.Port > 65535)
                    this.Port = this.DefaultPort;
                if (this.FramesPerSecond < 1 || this.FramesPerSecond > this.MaxFramesPerSecond)
                    this.FramesPerSecond = this.DefaultFramesPerSecond;
                this.CheckInternalValues();
            }
        }

        /// <summary>
        /// The whole device shows one color, the mean of its regions. Then single screen areas can be chosen
        /// (<see cref="CDevice.Areas"/>) instead of the edge of the picture.
        /// </summary>
        public virtual bool OneColor { get { return false; } }

        /// <summary>Settings of the subclass, written after the common ones.</summary>
        protected virtual void WriteStripXml(XmlWriter writer) { }
        protected virtual void ReadStripXml(XmlReader reader) { }

        public override void UpdateFrom(CDevice devCopyFrom)
        {
            CDeviceLedStrip other = (CDeviceLedStrip)devCopyFrom;
            this.bIsOnline = other.bIsOnline;
            if (other.GetIPAddress() != null)
                this.SetIPAddress(other.GetIPAddress());
            if (other.ReceiverLedCount > 0)
                this.ReceiverLedCount = other.ReceiverLedCount;
            if (!string.IsNullOrEmpty(other.ReceiverInfo))
                this.ReceiverInfo = other.ReceiverInfo;
            if (!string.IsNullOrEmpty(other.InternalNetworkMAC))
                this.InternalNetworkMAC = other.InternalNetworkMAC;
        }

        public override void CopyFrom(CDevice devCopyFrom)
        {
            // Called when a device with the same id is added again (discovery, add dialog): only refresh
            // what the device reports, keep the layout and the sliders of the stored device
            this.UpdateFrom(devCopyFrom);
        }

        public override void SetDeviceID()
        {
            // The MAC address is stable; the address may change with DHCP
            string id = !string.IsNullOrEmpty(this.InternalNetworkMAC) ? this.InternalNetworkMAC
                : (this.GetIPAddress() != null ? this.GetIPAddress().ToString() : this.GetDeviceName());
            szDeviceID = CGlobals.DEVICETYPES[(int)this.GetDeviceType()] + "_" + id;
        }
        #endregion

        #region Connection and sending, implemented by the subclass
        /// <summary>Opens the connection to the device; throws SocketException or IOException on failure.</summary>
        protected abstract void Connect(IPAddress ip);
        /// <summary>Closes the connection; must not throw.</summary>
        protected abstract void Disconnect();
        /// <summary>Sends one frame: <paramref name="bytes"/> RGB bytes, sliders and smoothing applied.</summary>
        protected abstract void SendFrame(byte[] colors, int bytes);
        /// <summary>Before the first frame, and again after a pause (monitor off or stopped, new address).</summary>
        protected virtual void OnStreamStart() { }
        /// <summary>After the last frame: stop, monitor off, new address.</summary>
        protected virtual void OnStreamStop() { }
        /// <summary>When the device thread ends for good (device stopped, disabled, app exit); not on a pause.</summary>
        protected virtual void OnDeviceStopped() { }
        #endregion

        #region Threading
        public override void HandleThread()
        {
            string name = this.GetType().Name;
            DoDebugOutput(name + "|HandleThread|Begin Thread");
            try
            {
                while (!bAbortThread)
                {
                    try
                    {
                        FramePacer pacer = new FramePacer();
                        while (!bAbortThread)
                        {
                            if (!CGlobals.monitorPowerStatus || this.CaptureInterrupted)
                            {
                                // Monitor off or no capture: stop sending, the device returns to its own effect
                                StopStream();
                                Thread.Sleep(1000);
                                continue;
                            }

                            // No frame from the capture yet (monitor waking, capture restarting): try again
                            if (this.bInitDone && (this.Frame != initFrame || this.Mode != initMode || this.OneColor != initOneColor || this.Areas != initAreas))
                                this.bInitDone = false;
                            if (!this.bInitDone && !InitHelpers())
                                continue;

                            if (this.CalcColorsFromFrame(this.brPixels.Length, this.brPixels, this.UpdateScanAreas) && mergeRegions)
                                MergeRegions();
                            int bytes = BuildColors();
                            if (!EnsureConnected())
                            {
                                Thread.Sleep(500);
                                continue;
                            }
                            SendFrame(rgb, bytes);

                            int iFramesPerSec = pacer.FrameDone(this.FramesPerSecond);
                            if (iFramesPerSec >= 0)
                                DoUpdateStatus("Framerate send: " + iFramesPerSec + " - Target: " + this.GetDeviceName());
                        }
                    }
                    catch (ThreadInterruptedException)
                    {
                        // Stop of the monitor (SleepThread): end the stream, it starts again on resume
                        DoDebugOutput(name + "|HandleThread|Interrupted");
                        StopStream();
                        WaitWhilePaused();
                    }
                    catch (Exception ex) when (ex is SocketException || ex is IOException)
                    {
                        // Device not reachable or connection lost: close and retry
                        DoDebugOutput(name + "|Connection: " + ex.Message);
                        CloseClient();
                        try
                        {
                            Thread.Sleep(1000);
                        }
                        catch (ThreadInterruptedException)
                        {
                            // SleepThread() during the back-off: same as the interrupt in the stream loop above
                            // (the stream is already closed here)
                            WaitWhilePaused();
                        }
                    }
                }
            }
            catch (ThreadAbortException)
            {
                // Flag first: the debug output can Invoke onto the UI thread, and a StartThread that comes in
                // meanwhile must see this thread as ending, or its restart is lost
                this.SetAbortThread(true);
                DoDebugOutput(name + "|HandleThread|Aborted");
            }
            catch (Exception ex)
            {
                this.SetAbortThread(true);
                CGlobals.DebugOutput(ex);
                DoDebugOutput(name + "|HandleThread|Exception: " + ex.Message);
            }
            finally
            {
                StopStream();
                CloseClient();
                bInitDone = false;
                // Very last: the device is really stopped, not just paused
                OnDeviceStopped();
                try
                {
                    DoDebugOutput(name + "|HandleThread|Finished Thread");
                }
                finally
                {
                    // Very last: a start that came in while this thread was still ending
                    FinishThread();
                }
            }
        }

        /// <summary>
        /// Waits while the thread is paused. SleepThread() can interrupt again during the wait (called twice);
        /// that must not leave the wait, an exception here would end the whole thread.
        /// </summary>
        private void WaitWhilePaused()
        {
            while (bSleepThread && !bAbortThread)
            {
                try
                {
                    Thread.Sleep(10);
                }
                catch (ThreadInterruptedException)
                {
                    // Interrupted again: keep waiting until the pause is over
                }
            }
        }

        // Guards the hand-over between a thread that is ending and a start that comes in meanwhile
        private readonly object threadLock = new object();
        // The thread started by StartThread, until its HandleThread is completely done
        private Thread liveThread;
        // StartThread came in while the old thread was still ending: that thread starts the new one itself
        private bool restartPending;

        public override void StartThread()
        {
            bool deferred = false;
            try
            {
                lock (threadLock)
                {
                    // A thread that was told to end but is still in its exit path (restoring the device in the
                    // finally) counts as running, so the restart would be lost. It is not waited for: the exit path
                    // can call into the UI thread (debug output), so a wait on the caller would only time out. The
                    // ending thread starts the new one as its last step. Never a second thread while one is alive
                    // A live thread that is already dead (aborted before FinishThread could release it) would defer
                    // every start forever, so it is dropped and the normal start path is taken
                    if (liveThread != null && !liveThread.IsAlive)
                        liveThread = null;
                    if (liveThread != null && bAbortThread && liveThread != Thread.CurrentThread)
                    {
                        restartPending = true;
                        deferred = true;
                    }
                    else
                        StartDeviceThread();
                }
                if (deferred)
                    DoDebugOutput(this.GetType().Name + "|StartThread|Previous thread still ending, restart follows");
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
                DoDebugOutput(this.GetType().Name + "|StartThread|Exception: " + ex.Message);
            }
        }

        protected override void OnAbortRequested()
        {
            // Stopped for good (device removed, app exit): drop a restart that waits for the ending thread
            lock (threadLock)
                restartPending = false;
        }

        /// <summary>Starts a thread unless one is running; the caller holds <see cref="threadLock"/>.</summary>
        private void StartDeviceThread()
        {
            this.SetAbortThread(false);
            this.SetSleepThread(false);
            // A finished thread (stopped, aborted by AbortThread, or past its exit path) cannot start again, use a
            // new one. A started thread that is not the live one has left HandleThread
            if (myThread != null && myThread.ThreadState != System.Threading.ThreadState.Unstarted &&
                (myThread != liveThread ||
                 myThread.ThreadState == System.Threading.ThreadState.Stopped ||
                 myThread.ThreadState == System.Threading.ThreadState.Aborted))
                myThread = null;
            CreateThread();
            if (myThread.ThreadState == System.Threading.ThreadState.Unstarted)
            {
                myThread.Start();
                liveThread = myThread;
                // A new thread runs now: a restart left over from a thread that died before FinishThread is done
                restartPending = false;
            }
        }

        /// <summary>
        /// Last step of HandleThread. Releases the live thread and, when a start came in while this thread was
        /// ending, starts the new one here (the old thread is gone from the caller's point of view by then).
        /// </summary>
        private void FinishThread()
        {
            bool restarted = false;
            try
            {
                lock (threadLock)
                {
                    if (liveThread != Thread.CurrentThread)
                        return;
                    liveThread = null;
                    // No new thread while the app is closing
                    if (!restartPending || CGlobals.appIsStopping)
                        return;
                    restartPending = false;
                    StartDeviceThread();
                    restarted = true;
                }
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }
            if (restarted)
                DoDebugOutput(this.GetType().Name + "|HandleThread|Restarted by a start during the exit");
        }

        /// <summary>Connects to the current address and starts the stream; false while the address is unknown.</summary>
        private bool EnsureConnected()
        {
            IPAddress ip = this.GetIPAddress();
            if (ip == null)
                return false;
            // The address can change while streaming (DHCP, found again by discovery)
            if (connected && !ip.Equals(connectedAddress))
            {
                StopStream();
                CloseClient();
            }
            if (!connected)
            {
                Connect(ip);
                connected = true;
                connectedAddress = ip;
            }
            if (!streaming)
            {
                OnStreamStart();
                streaming = true;
                StreamActive = true;
            }
            return true;
        }

        private void StopStream()
        {
            // Also when the connection was lost before: the stream is over, the next start is a fresh one
            StreamActive = false;
            if (!streaming)
                return;
            streaming = false;
            try
            {
                if (connected)
                    OnStreamStop();
            }
            catch (Exception ex) when (ex is SocketException || ex is IOException || ex is ObjectDisposedException || ex is WebException)
            {
                DoDebugOutput(this.GetType().Name + "|StopStream: " + ex.Message);
            }
        }

        private void CloseClient()
        {
            try
            {
                Disconnect();
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }
            connected = false;
            streaming = false;
        }

        // What the regions were calculated for
        private FrameBuffer initFrame;
        private byte initMode;
        private bool initOneColor;
        private ScreenAreas initAreas;
        // One color from chosen areas or from several monitors: only the regions with a picture count
        private bool mergeRegions;

        /// <summary>Allocates the buffers once the capture delivers a frame; false when there is none after 30 s (the caller retries).</summary>
        private bool InitHelpers()
        {
            int iWait = 0;
            while ((this.Frame == null || this.Frame.Pixels == null) && iWait <= 300 && !bAbortThread)
            {
                Thread.Sleep(100);
                iWait++;
            }
            if (this.Frame == null || this.Frame.Pixels == null)
            {
                DoDebugOutput(this.GetType().Name + "|InitHelpers|No frame from the capture yet, retrying");
                return false;
            }

            FrameBuffer frame = this.Frame;
            initFrame = frame;
            initMode = this.Mode;
            initOneColor = this.OneColor;
            initAreas = this.Areas;
            int width, height;
            lock (frame.Sync)
            {
                width = frame.Width;
                height = frame.Height;
            }
            int monitors = frame.Parts.Count;
            mergeRegions = initOneColor && (monitors > 1 || !initAreas.IsEmpty);
            int n = Math.Max(0, this.ColorCount);
            if (mergeRegions)
                n = Math.Max(n, ScreenAreas.Sectors * monitors);
            brPixels = new Color[n];
            rectScanPixels = new Rectangle[n];
            rgb = new byte[n * 3];
            smoothed = null;
            lColorsFrameNumber = -1;
            UpdateScanAreas(width, height);
            bInitDone = true;
            return true;
        }

        private void UpdateScanAreas(int width, int height)
        {
            if (mergeRegions)
                CalcMergedRegions(width, height);
            else
                CalcScanRegions(width, height, rectScanPixels);
            // CalcCorners takes a byte count, the strip can be longer
            int n = rectScanPixels.Length;
            aLeft = new int[n];
            aRight = new int[n];
            aTop = new int[n];
            aBottom = new int[n];
            for (int i = 0; i < n; i++)
            {
                aLeft[i] = rectScanPixels[i].Left;
                aRight[i] = rectScanPixels[i].Right;
                aTop[i] = rectScanPixels[i].Top;
                aBottom[i] = rectScanPixels[i].Bottom;
            }
            this.iScanAreaWidth = width;
            this.iScanAreaHeight = height;
        }

        /// <summary>The chosen areas, or the edge as usual; without what lies on a monitor that is off.</summary>
        private void CalcMergedRegions(int width, int height)
        {
            IList<ScreenPart> parts = initFrame.Parts;
            Array.Clear(rectScanPixels, 0, rectScanPixels.Length);
            if (initAreas.IsOn(parts))
            {
                List<Rectangle> areas = initAreas.Rectangles(parts, this.InnerSizePercent);
                areas.CopyTo(0, rectScanPixels, 0, Math.Min(areas.Count, rectScanPixels.Length));
                return;
            }
            var regions = new Rectangle[Math.Max(0, this.ColorCount)];
            CalcScanRegions(width, height, regions);
            for (int i = 0; i < regions.Length && i < rectScanPixels.Length; i++)
            {
                var middle = new Point(regions[i].Left + regions[i].Width / 2, regions[i].Top + regions[i].Height / 2);
                foreach (ScreenPart p in parts)
                    if (p.Active && p.Area.Contains(middle)) rectScanPixels[i] = regions[i];
            }
        }

        /// <summary>Gives every LED the mean of the regions in use; black without one.</summary>
        private void MergeRegions()
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int i = 0; i < brPixels.Length; i++)
            {
                if (rectScanPixels[i].Width <= 0 || rectScanPixels[i].Height <= 0) continue;
                r += brPixels[i].R;
                g += brPixels[i].G;
                b += brPixels[i].B;
                n++;
            }
            Color mean = n > 0 ? Color.FromArgb(255, r / n, g / n, b / n) : Color.FromArgb(255, 0, 0, 0);
            for (int i = 0; i < brPixels.Length; i++) brPixels[i] = mean;
        }

        /// <summary>Final RGB bytes of all LEDs (sliders and smoothing applied); returns the byte count.</summary>
        private int BuildColors()
        {
            int n = brPixels.Length;
            // Smoothing: exponential moving average with a time constant of FrameDelay ms
            float alpha = 1f;
            if (this.FrameDelay > 0)
            {
                float frameMs = 1000f / Math.Max(1, (int)this.FramesPerSecond);
                alpha = frameMs / (frameMs + this.FrameDelay);
            }
            if (smoothed == null || smoothed.Length != n * 3)
            {
                smoothed = new float[n * 3];
                alpha = 1f;
            }
            Look.Begin(n);
            for (int i = 0; i < n; i++)
            {
                // Value gain and color boost were applied with the screen colors (CDevice.AdjustColor)
                Color c = CDeviceHueEntertainment.ApplyLightSettings(brPixels[i], 100, this.MinimumLuminosityPercent,
                    this.ColorRedPercent, this.ColorGreenPercent, this.ColorBluePercent, this.MaxBrightnessPercent);
                Look.Apply(i, c, out float r, out float g, out float b);
                int o = i * 3;
                smoothed[o] += (r - smoothed[o]) * alpha;
                smoothed[o + 1] += (g - smoothed[o + 1]) * alpha;
                smoothed[o + 2] += (b - smoothed[o + 2]) * alpha;
                rgb[o] = LightLook.ToByte(smoothed[o]);
                rgb[o + 1] = LightLook.ToByte(smoothed[o + 1]);
                rgb[o + 2] = LightLook.ToByte(smoothed[o + 2]);
            }
            return n * 3;
        }
        #endregion

        #region Layout and test helpers
        /// <summary>Mean of the colors as 0xRRGGBB.</summary>
        public static int AverageColor(byte[] colors, int count)
        {
            if (count <= 0)
                return 0;
            long r = 0, g = 0, b = 0;
            for (int i = 0; i < count; i++)
            {
                r += colors[i * 3];
                g += colors[i * 3 + 1];
                b += colors[i * 3 + 2];
            }
            return (int)((r + count / 2) / count) << 16 | (int)((g + count / 2) / count) << 8 | (int)((b + count / 2) / count);
        }

        /// <summary>
        /// Splits a strip of the given length around a 16:9 screen (top/bottom : sides = 16 : 9), within the
        /// choices of the monitor preview (<see cref="MaxPixelHori"/>, <see cref="MaxPixelVert"/>).
        /// Leaves the layout unchanged for an unknown count.
        /// </summary>
        public void SuggestLayout(int ledCount)
        {
            if (!SuggestedLayout(ledCount, out int hori, out int vert))
                return;
            this.PixelHori = (byte)hori;
            this.PixelVert = (byte)vert;
            this.bInitDone = false;
        }

        /// <summary>The layout <see cref="SuggestLayout"/> sets for this count; false for an unknown count.</summary>
        public static bool SuggestedLayout(int ledCount, out int hori, out int vert)
        {
            hori = vert = 0;
            if (ledCount < 4)
                return false;
            int half = ledCount / 2;
            hori = Math.Max(1, Math.Min(MaxPixelHori, (int)Math.Round(half * 16.0 / 25.0)));
            vert = Math.Max(1, Math.Min(MaxPixelVert, half - hori));
            return true;
        }

        /// <summary>
        /// Whether the layout is still the one a new device gets, or the one suggested for the LED count
        /// reported before: then the user has not set it, and it may follow a new count.
        /// </summary>
        public bool HasUntouchedLayout()
        {
            if (this.PixelHori == this.DefaultPixelHori && this.PixelVert == this.DefaultPixelVert)
                return true;
            return SuggestedLayout(this.ReceiverLedCount, out int hori, out int vert) && this.PixelHori == hori && this.PixelVert == vert;
        }

        /// <summary>IPv4 address of a host name or address text; null (with a message) when unknown.</summary>
        protected static IPAddress ResolveHost(string host, Action<string> output)
        {
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip))
                return ip;
            try
            {
                ip = Array.Find(Dns.GetHostAddresses(host), a => a.AddressFamily == AddressFamily.InterNetwork);
            }
            catch (SocketException ex)
            {
                output("Cannot resolve " + host + ": " + ex.Message);
                return null;
            }
            if (ip == null)
                output("Cannot resolve " + host);
            return ip;
        }

        /// <summary>
        /// Streams a test picture with a color wheel turning once per 5 s through the normal device thread
        /// (command line tests). Returns how many frame rate reports the thread gave.
        /// </summary>
        protected static int StreamTestPicture(CDeviceLedStrip device, int seconds, Action<string> output)
        {
            int framesReported = 0;
            device.UpdateStatus += (sender, e, status) => { output(status); framesReported++; };
            device.Frame = new FrameBuffer();
            using (var bmp = new Bitmap(320, 180, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                DrawTestPicture(bmp, 0);
                device.Frame.Update(bmp);
                device.StartThread();
                while (clock.ElapsedMilliseconds < seconds * 1000L)
                {
                    Thread.Sleep(33);
                    DrawTestPicture(bmp, clock.ElapsedMilliseconds / 5000.0);
                    device.Frame.Update(bmp);
                }
            }
            device.SetAbortThread(true);
            device.myThread?.Join(2000);
            return framesReported;
        }

        /// <summary>Color wheel around the center, turned by the given fraction of a turn.</summary>
        private static void DrawTestPicture(Bitmap bmp, double turn)
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                int cx = bmp.Width / 2, cy = bmp.Height / 2;
                for (int i = 0; i < 36; i++)
                {
                    double hue = (i * 10 + turn * 360) % 360;
                    using (var brush = new SolidBrush(FromHue(hue)))
                        g.FillPie(brush, cx - bmp.Width, cy - bmp.Width, bmp.Width * 2, bmp.Width * 2, i * 10, 10);
                }
            }
        }

        private static Color FromHue(double hue)
        {
            double h = hue / 60, x = 1 - Math.Abs(h % 2 - 1);
            double r = h < 1 || h >= 5 ? 1 : h < 2 ? x : h >= 4 ? x : 0;
            double g = h < 1 ? x : h < 3 ? 1 : h < 4 ? x : 0;
            double b = h < 2 ? 0 : h < 3 ? x : h < 5 ? 1 : x;
            return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
        }
        #endregion
    }
}
