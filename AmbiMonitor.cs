using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

// Custom
using System.Collections;
using System.Threading;
using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace AmbiBack
{
    public partial class AmbiMonitor : UserControl
    {
        // Helper objects 
        public CScreenHelper screenHelper = null;
        private CDevice selectedDevice = null;
        public string szLastStatus = ""; 

        public ArrayList m_aDevices;

        // Preview image (updated every 100 ms, guarded by previewLock)
        public Bitmap bmpScreen = null;
        private readonly object previewLock = new object();

        // Latest frame of this monitor for the linked devices
        private readonly FrameBuffer frameBuffer = new FrameBuffer();

        // Private Properties
        private bool _SettingsLoading = false;
        private bool _MonitorEnabled = false; // Monitor always enabled!
        private bool _AmbiBackRunning = false;
        private int _ControlHeight = 0;

        private bool bDirectionControls = false;
        private bool bNumControlls = false;
        private bool bSectorControls = false;
        private bool bControlsEnabled = false;
        private long lScreenLastUpdate = 0; // Ticks in Milliseconds since last Screen Update


        #region Pictures for the devices
        // All monitors, and the joined pictures that devices use; guarded by bmpLock
        private static readonly List<AmbiMonitor> all = new List<AmbiMonitor>();
        private static readonly Dictionary<string, ScreenSpan> spans = new Dictionary<string, ScreenSpan>();

        /// <summary>The picture of these monitors: that of the one, or the joined picture of several.</summary>
        internal static FrameBuffer FrameOf(List<AmbiMonitor> monitors)
        {
            if (monitors.Count == 0) return null;
            if (monitors.Count == 1) return monitors[0].frameBuffer;
            var sorted = monitors.OrderBy(m => m.ScreenKey).ToList();
            string key = string.Join("+", sorted.Select(m => m.ScreenKey));
            lock (CGlobals.bmpLock)
            {
                if (!spans.TryGetValue(key, out ScreenSpan span))
                    spans[key] = span = new ScreenSpan(sorted.Select(m => m.frameBuffer));
                return span;
            }
        }

        /// <summary>Gives a device the picture of the monitors it is assigned to; it keeps the last one without any.</summary>
        private static void SetFrame(CDevice device)
        {
            FrameBuffer frame = FrameOf(all.FindAll(m => m.m_aDevices.Contains(device)));
            if (frame != null) device.Frame = frame;
        }
        #endregion

        #region get/Set functions
        // Properties
        public int Device { get; set; }
        public int ScreenNumber { get; set; }
        /// <summary>Names this monitor in the settings. The number of the monitor alone is not unique with two graphics cards.</summary>
        public int ScreenKey { get { return Device * 100 + ScreenNumber; } }
        public bool MonitorEnabled {
            get { return _MonitorEnabled; }
            set {
                _MonitorEnabled = value;
                // Set CheckBox
                btnEnable.Checked = this._MonitorEnabled;
                // Trigger form events 
                btnEnable_Click(null, null);
            }
        }
        public int GetAdapterCount()
        {
            return (screenHelper == null ? -1 : screenHelper.GetAdapterCount());
        }

        public bool AmbiBackRunning
        {
            get { return _AmbiBackRunning; }
            set { _AmbiBackRunning = value; }
        }
        public void AddDevice(CDevice newDevice) {
            // Add reference to arraylist
            if (newDevice != null)
            {
                // The capture thread enumerates m_aDevices under bmpLock
                lock (CGlobals.bmpLock)
                {
                    if (!m_aDevices.Contains(newDevice)) m_aDevices.Add(newDevice);
                    SetFrame(newDevice);
                }

                // Bind necessary events to Selected Device
                // (unsubscribe first so adding the same device twice never stacks handlers)
                newDevice.DebugOutput -= new EventDebugOutput(this.EventDebugOutput);
                newDevice.DebugOutput += new EventDebugOutput(this.EventDebugOutput);
//                        myDevice.UpdateStatus += new EventUpdateStatus(this.DeviceUpdateStatus);
            }
        }
        public void RemoveDevice(CDevice newDevice)
        {
            if (newDevice != null)
            {
                // The capture thread enumerates m_aDevices under bmpLock
                lock (CGlobals.bmpLock)
                {
                    m_aDevices.Remove(newDevice);
                    SetFrame(newDevice);
                }

                // Counterpart of AddDevice, otherwise toggling a device stacks handlers
                newDevice.DebugOutput -= new EventDebugOutput(this.EventDebugOutput);
            }
        }
        /// <summary>Place and size on the Windows desktop; empty when it is unknown.</summary>
        internal Rectangle Desktop { get { return frameBuffer.Desktop; } }
        internal string DeviceName { get { return screenHelper?.DeviceName; } }
        /// <summary>Size of the picture on the map of the Light page.</summary>
        internal Size MapSize { get; set; }
        internal bool IsSelected { get { return _selected; } }

        /// <summary>The monitors were arranged in another way.</summary>
        internal void UpdateDesktop()
        {
            if (screenHelper == null) return;
            screenHelper.UpdateDesktop();
            frameBuffer.Desktop = screenHelper.Desktop;
        }

        /// <summary>The last picture for the map; darker while the monitor is stopped.</summary>
        internal void DrawPicture(Graphics g, Rectangle target, bool running)
        {
            lock (this.previewLock)
                DrawPreview(g, target, !running);
        }

        /// <summary>Title shown on the card, e.g. "Monitor 1".</summary>
        public string Title { get { return lblTitel.Text; } }

        public void SetTitel(string szTitel) {
            lblTitel.Text = szTitel; 
        }
        public ArrayList GetDevices() {
            return m_aDevices;
        }
        public CDevice GetSelectedDevice()
        {
            return selectedDevice;
        }
        public void SetControlsBySelectedDevice()
        {
            // Do not write back to controller yet
            this._SettingsLoading = true;

            // Check which controls to show / enable
            if (selectedDevice == null) {
                bNumControlls = false;
                bDirectionControls = false;
            } else if (selectedDevice is ILedStripLayout stripDevice && !stripDevice.UsesStripLayout) {
                // One-color modes and Nanoleaf panels (regions from the panel positions): no strip layout
                bNumControlls = false;
                bDirectionControls = false;
            } else if (selectedDevice is ILedStripLayout nodeMcuManagerDevice) {
                // AmbiBack controllers and network strips: LEDs per side, start corner and direction
                bNumControlls = true;
                bDirectionControls = true;

                // Get properties from Device
                cbLedsHori.Text = nodeMcuManagerDevice.PixelHori.ToString();
                cbLedsVert.Text = nodeMcuManagerDevice.PixelVert.ToString();
            } else if (selectedDevice is CDeviceHueEntertainment) {
                // Scan regions come from the light positions of the entertainment area
                bNumControlls = false;
                bDirectionControls = false;
            } else if (selectedDevice.GetDeviceType() == DeviceType.PhilipsHueColorLight)
            {
                bNumControlls = false;
                bDirectionControls = false; 
            }
            
            // Set visible controls
            this.SetControlsVisibility();

            // Do not write back to controller yet
            this._SettingsLoading = false;

            // Set direction buttons after _SettingsLoading
            this.SetDirectionButtons();

            // The screen areas of a lamp are shown on the cards of all monitors
            CGlobals.mainForm?.ShowAreas();
        }

        /// <summary>The 12 areas at the edge with the ones the selected lamp follows here; null hides them.</summary>
        internal void ShowAreas(int? mask)
        {
            this._SettingsLoading = true;
            CheckBox[] boxes = { rbSector0, rbSector1, rbSector2, rbSector3, rbSector4, rbSector5, rbSector6, rbSector7, rbSector8, rbSector9, rbSector10, rbSector11 };
            for (int i = 0; i < boxes.Length; i++)
                boxes[i].Checked = mask.HasValue && (mask.Value & 1 << i) != 0;
            this._SettingsLoading = false;
            bSectorControls = mask.HasValue;
            this.SetControlsVisibility();
            this.Invalidate();
        }
        public void SetControlsVisibility()
        {
            // The areas of the selected lamp take the place of the layout of this monitor's last strip
            bool bStrip = !lampView && !bSectorControls;
            lblLedsHori.Visible = bNumControlls && bStrip;
            cbLedsHori.Visible = bNumControlls && bStrip;
            lblLedsVert.Visible = bNumControlls && bStrip;
            cbLedsVert.Visible = bNumControlls && bStrip;

            // Set Sector Controls
            bool bSectors = bSectorControls && !lampView;
            if (bSectors)
            {
                tblSectors.Top = monPreview.Top;
                tblSectors.Left = monPreview.Left;
                tblSectors.Height = monPreview.Height;
                tblSectors.Width = monPreview.Width;
            }
            tblSectors.Visible = bSectors;

            // Set direction controls
            chkTopLeft.Visible = bDirectionControls && bStrip;
            chkTopRight.Visible = bDirectionControls && bStrip;
            chkBottomLeft.Visible = bDirectionControls && bStrip;
            chkBottomRight.Visible = bDirectionControls && bStrip;
        }
        public void SetControlsEnabledDisabled(bool bEnabled)
        {
            this.bControlsEnabled = bEnabled; 
            lblLedsHori.Enabled = bEnabled;
            cbLedsHori.Enabled = bEnabled;
            lblLedsVert.Enabled = bEnabled;
            cbLedsVert.Enabled = bEnabled;

            chkTopLeft.Enabled = bEnabled;
            chkTopRight.Enabled = bEnabled;
            chkBottomLeft.Enabled = bEnabled;
            chkBottomRight.Enabled = bEnabled;
        }
        public void SetSelectedDevice(CDevice newDevice)
        {
            // Set selected device reference
            selectedDevice = newDevice;

            // Update Control Stuff
            this.SetControlsBySelectedDevice(); 

            // Update Control
            this.Refresh();
        }
        #endregion

        #region Threading helpers
        delegate void ScreenHelperReceivedScreenshotCallback(object sender, EventArgs e, Bitmap bmpScreenshot);
        delegate void ScreenHelperUpdateStatusCallback(object sender, EventArgs e, string szStatus);
        delegate void EventDebugOutputCallback(object sender, System.EventArgs e, string szDebug);
        #endregion

        #region Callback event functions
        private void EventDebugOutput(object sender, EventArgs e, string szDebug)
        {
            // --- Threading stuff
            if (this.InvokeRequired && !CGlobals.appIsStopping)
            {
                try
                {
                    EventDebugOutputCallback myCallBack = new EventDebugOutputCallback(EventDebugOutput);
                    // Not Invoke: a thread that is ending reports from its exit path, and this window may be waiting for its end
                    this.BeginInvoke(myCallBack, new object[] { sender, e, szDebug });
                }
                catch (ThreadInterruptedException ex)
                {
                    // Handles by upper function
                    throw (ex);
                }
                catch (InvalidAsynchronousStateException ex)
                {
                    Debug.WriteLine("EventDebugOutput callback failed: " + ex.ToString());
                }
                catch (Exception ex)
                {
                    // Ignore exception on shutdown
                    CGlobals.DebugOutput(ex);
                }
            }
            else
            {
                CGlobals.DebugOutput(szDebug);
            }
        }
        private void ScreenHelperUpdateStatus(object sender, EventArgs e, string szStatus)
        {
            // --- Threading stuff
            if (this.InvokeRequired && !CGlobals.appIsStopping)
            {
                ScreenHelperUpdateStatusCallback myCallBack = new ScreenHelperUpdateStatusCallback(ScreenHelperUpdateStatus);
                this.BeginInvoke(myCallBack, new object[] { sender, e, szStatus });   // see EventDebugOutput
            }
            else
            {
                // Get Screen reference
                CScreenHelper myScreen = (CScreenHelper)sender;
                this.szLastStatus = szStatus;
                this.UpdateStatusText();
            }
        }
        private void ScreenHelperReceivedScreenshot(object sender, EventArgs e, Bitmap bmpScreenshot)
        {
            // Get Screen reference
            CScreenHelper myScreen = (CScreenHelper)sender;

            // --- Threading stuff
            if (this.InvokeRequired && !CGlobals.appIsStopping)
            {
                // Doing the bitmap handling in calling thread now!
                if (myScreen.bmpScreenshot != null)
                {
                    if (myScreen.GetNumOutput() == ScreenNumber)
                    {
                        // One copy per frame into the monitor's buffer; the devices read it from there
                        this.frameBuffer.Desktop = myScreen.Desktop;
                        this.frameBuffer.Update(bmpScreenshot);

                        // Only update the preview every 100ms
                        long lCurrentTimeTicks = DateTime.Now.Ticks / TimeSpan.TicksPerMillisecond;
                        if (lCurrentTimeTicks > (this.lScreenLastUpdate + 100))
                        {
                            lock (this.previewLock)
                            {
                                // Kept in the size of the preview; only the capture thread writes it, Paint reads it under previewLock
                                Size size = new Size(Math.Max(monPreview.Width, MapSize.Width), Math.Max(monPreview.Height, MapSize.Height));
                                if (this.bmpScreen == null || this.bmpScreen.Size != size)
                                {
                                    if (this.bmpScreen != null) this.bmpScreen.Dispose();
                                    this.bmpScreen = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                                }
                                using (Graphics gCopy = Graphics.FromImage(this.bmpScreen))
                                {
                                    gCopy.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighSpeed;
                                    gCopy.DrawImage(bmpScreenshot, 0, 0, this.bmpScreen.Width, this.bmpScreen.Height);
                                }

                                // Draw Preview Screen - NOW IN this thread! The Graphics must be disposed every frame.
                                using (Graphics g = (tblSectors.Visible ? tblSectors.CreateGraphics() : monPreview.CreateGraphics()))
                                    DrawPreview(g, 0, 0);
                            }

                            // Set new Last Update
                            this.lScreenLastUpdate = DateTime.Now.Ticks / TimeSpan.TicksPerMillisecond;
                        }
                    }
                }
            }
            else
            {
                try
                {
/*                    // Draw Preview Screen
                    Graphics g = (tblSectors.Visible ? tblSectors.CreateGraphics() : monPreview.CreateGraphics());
                    g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighSpeed;

                    // Draw on PB Box
                    g.DrawImage(bmpScreen, 0, 0, monPreview.Width, monPreview.Height);
                    */

                }
                catch (Exception ex)
                {
                    CGlobals.DebugOutput(ex);
                }
            }
        }
        #endregion

        public AmbiMonitor(int iDevice, int iScreenMonitor)
        {
            Device = iDevice;
            ScreenNumber = iScreenMonitor;
            
            // Create Arraylist for connected devices
            m_aDevices = new ArrayList();
            
            frameBuffer.Key = ScreenKey;
            frameBuffer.Running = () => _MonitorEnabled && _AmbiBackRunning;
            lock (CGlobals.bmpLock)
            {
                all.Add(this);
                spans.Clear();
            }
            Disposed += (s, e) => { lock (CGlobals.bmpLock) all.Remove(this); };

            // Set new LastUpdate
            lScreenLastUpdate = DateTime.Now.Ticks / TimeSpan.TicksPerMillisecond;

            InitializeComponent();
            // Here, not on Load: a monitor whose capture could not be set up still shows its areas
            CheckBox[] sectors = { rbSector0, rbSector1, rbSector2, rbSector3, rbSector4, rbSector5, rbSector6, rbSector7, rbSector8, rbSector9, rbSector10, rbSector11 };
            for (int i = 0; i < sectors.Length; i++)
                sectors[i].Tag = i;
            ApplyStyle();
        }

        #region User Control Functions
        private void DrawDirection(Graphics g, CheckBox chkFrom, CheckBox chkTo, ArrowDirection arrowDirection, bool bStart = false)
        {
            Pen pen = new Pen( (CGlobals.mainForm.selectedAmbiScreen != null && CGlobals.mainForm.selectedAmbiScreen.Name == this.Name ? Color.PaleVioletRed : Color.Gray) );
            pen.StartCap = LineCap.RoundAnchor;
            pen.EndCap = LineCap.ArrowAnchor;
            pen.Width = 6;

            int iStartLeft = 0;
            int iStartTop = 0;
            int iEndLeft = 0;
            int iEndTop = 0;
            if (arrowDirection == ArrowDirection.Left)
            {
                iStartLeft = (bStart ? chkFrom.Left - (chkFrom.Width / 2) : chkFrom.Left + (chkFrom.Width / 2));
                iStartTop = chkFrom.Top + (chkFrom.Height / 2);
                iEndLeft = chkTo.Left + chkTo.Width;
                iEndTop = chkTo.Top + (chkTo.Height / 2);
            } else if (arrowDirection == ArrowDirection.Right) {
                iStartLeft = (bStart ? chkFrom.Left + chkFrom.Width + (chkFrom.Width / 2) : chkFrom.Left + (chkFrom.Width / 2));
                iStartTop = chkFrom.Top + (chkFrom.Height / 2);
                iEndLeft = chkTo.Left;
                iEndTop = chkTo.Top + (chkTo.Height / 2);
            } else if (arrowDirection == ArrowDirection.Up) {
                iStartLeft = chkFrom.Left + (chkFrom.Width / 2);
                iStartTop = (bStart ? chkFrom.Top - (chkFrom.Height / 2): chkFrom.Top + (chkFrom.Height / 2));
                iEndLeft = chkTo.Left + (chkTo.Width / 2);
                iEndTop = chkTo.Top + chkTo.Height;
            } else if (arrowDirection == ArrowDirection.Down) {
                iStartLeft = chkFrom.Left + (chkFrom.Width / 2);
                iStartTop = (bStart ? chkFrom.Top + chkFrom.Height + (chkFrom.Height / 2) : chkFrom.Top + (chkFrom.Height / 2));
                iEndLeft = chkTo.Left + (chkTo.Width / 2);
                iEndTop = chkTo.Top;
            }
            
            // Draw Arrow
            try
            {
                g.DrawLine(pen, iStartLeft,
                                iStartTop,
                                iEndLeft,
                                iEndTop);
            }
            finally
            {
                pen.Dispose();
            }
        }
        private void SetDirectionButtons()
        {
            if (selectedDevice != null && !this._SettingsLoading)
            {
                if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                {
                    // Get properties from Device

                    // Default all buttons to FALSE first
                    chkBottomLeft.Checked = false;
                    chkTopLeft.Checked = false;
                    chkTopRight.Checked = false;
                    chkBottomRight.Checked = false;

                    if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Right_Cclock_bottom_right_up) {
                        // CounterClockWise Bottom Right To Up
                        chkBottomRight.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Top_Cclock_top_right_left)
                    {
                        // CounterClockWise Top Right to Left
                        chkTopRight.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Left_Cclock_top_left_down)
                    {
                        // CounterClockWise Top Left to Down
                        chkTopLeft.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Bottom_Cclock_bottom_left_right)
                    {
                        // CounterClockWise Bottom Left to Right
                        chkBottomLeft.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Right_Clock_top_right_down)
                    {
                        // ClockWise Top Right To Down
                        chkTopRight.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Top_Clock_top_left_right)
                    {
                        // ClockWise Top Left to Right
                        chkTopLeft.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Left_Clock_bottom_left_up)
                    {
                        // ClockWise Bottom Left to Up
                        chkBottomLeft.Checked = true;
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Bottom_Clock_bottom_right_left)
                    {
                        // ClockWise Bottom Right to Left
                        chkBottomRight.Checked = true;
                    }
                }

            }
        }
        private void DrawDirections()
        {
            // Abort if controls are hidden
            if (!chkTopLeft.Visible)
                return; 
            using (Graphics g = this.CreateGraphics())
                DrawDirectionsOn(g);
        }
        /// <summary>Two light bars: an arrow left and right of the picture, from the first segment of the bar to the last.</summary>
        private void DrawBarsOn(Graphics g)
        {
            if (lampView || bSectorControls || !(selectedDevice is CDeviceGovee govee) || !govee.TwoBars)
                return;
            DrawBar(g, chkTopLeft, chkBottomLeft, govee.LeftBarFlipped);
            DrawBar(g, chkTopRight, chkBottomRight, govee.RightBarFlipped);
        }
        private void DrawBar(Graphics g, CheckBox chkTop, CheckBox chkBottom, bool flipped)
        {
            if (flipped)
                DrawDirection(g, chkBottom, chkTop, ArrowDirection.Up, true);
            else
                DrawDirection(g, chkTop, chkBottom, ArrowDirection.Down, true);
        }
        private void DrawDirectionsOn(Graphics g)
        {
            if (selectedDevice != null && !this._SettingsLoading)
            {
                if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                {
                    // Get properties from Device

                    if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Right_Cclock_bottom_right_up)
                    {
                        // CounterClockWise Bottom Right To Up
                        DrawDirection(g, chkBottomRight, chkTopRight, ArrowDirection.Up, true);
                        DrawDirection(g, chkTopRight, chkTopLeft, ArrowDirection.Left);
                        DrawDirection(g, chkTopLeft, chkBottomLeft, ArrowDirection.Down);
                        DrawDirection(g, chkBottomLeft, chkBottomRight, ArrowDirection.Right);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Top_Cclock_top_right_left)
                    {
                        // CounterClockWise Top Right to Left
                        DrawDirection(g, chkTopRight, chkTopLeft, ArrowDirection.Left, true);
                        DrawDirection(g, chkTopLeft, chkBottomLeft, ArrowDirection.Down);
                        DrawDirection(g, chkBottomLeft, chkBottomRight, ArrowDirection.Right);
                        DrawDirection(g, chkBottomRight, chkTopRight, ArrowDirection.Up);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Left_Cclock_top_left_down)
                    {
                        // CounterClockWise Top Left to Down
                        DrawDirection(g, chkTopLeft, chkBottomLeft, ArrowDirection.Down, true);
                        DrawDirection(g, chkBottomLeft, chkBottomRight, ArrowDirection.Right);
                        DrawDirection(g, chkBottomRight, chkTopRight, ArrowDirection.Up);
                        DrawDirection(g, chkTopRight, chkTopLeft, ArrowDirection.Left);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Bottom_Cclock_bottom_left_right)
                    {
                        // CounterClockWise Bottom Left to Right
                        DrawDirection(g, chkBottomLeft, chkBottomRight, ArrowDirection.Right, true);
                        DrawDirection(g, chkBottomRight, chkTopRight, ArrowDirection.Up);
                        DrawDirection(g, chkTopRight, chkTopLeft, ArrowDirection.Left);
                        DrawDirection(g, chkTopLeft, chkBottomLeft, ArrowDirection.Down);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Right_Clock_top_right_down)
                    {
                        // ClockWise Top Right To Down
                        DrawDirection(g, chkTopRight, chkBottomRight, ArrowDirection.Down, true);
                        DrawDirection(g, chkBottomRight, chkBottomLeft, ArrowDirection.Left);
                        DrawDirection(g, chkBottomLeft, chkTopLeft, ArrowDirection.Up);
                        DrawDirection(g, chkTopLeft, chkTopRight, ArrowDirection.Right);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Top_Clock_top_left_right)
                    {
                        // ClockWise Top Left to Right
                        DrawDirection(g, chkTopLeft, chkTopRight, ArrowDirection.Right, true);
                        DrawDirection(g, chkTopRight, chkBottomRight, ArrowDirection.Down);
                        DrawDirection(g, chkBottomRight, chkBottomLeft, ArrowDirection.Left);
                        DrawDirection(g, chkBottomLeft, chkTopLeft, ArrowDirection.Up);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Left_Clock_bottom_left_up)
                    {
                        // ClockWise Bottom Left to Up
                        DrawDirection(g, chkBottomLeft, chkTopLeft, ArrowDirection.Up, true);
                        DrawDirection(g, chkTopLeft, chkTopRight, ArrowDirection.Right);
                        DrawDirection(g, chkTopRight, chkBottomRight, ArrowDirection.Down);
                        DrawDirection(g, chkBottomRight, chkBottomLeft, ArrowDirection.Left);
                    }
                    else if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Bottom_Clock_bottom_right_left)
                    {
                        // ClockWise Bottom Right to Left
                        DrawDirection(g, chkBottomRight, chkBottomLeft, ArrowDirection.Left, true);
                        DrawDirection(g, chkBottomLeft, chkTopLeft, ArrowDirection.Up);
                        DrawDirection(g, chkTopLeft, chkTopRight, ArrowDirection.Right);
                        DrawDirection(g, chkTopRight, chkBottomRight, ArrowDirection.Down);
                    }
                }

            }
        }
        private void AmbiMonitor_Load(object sender, EventArgs e)
        {
            try
            {
                // Set selectedDevice to 0 first time
                this.SetSelectedDevice(null); 

                // Create screenhelper if not set from outside
                if (screenHelper == null) {
                    screenHelper = new CScreenHelper(Device, ScreenNumber);
                }
                frameBuffer.Desktop = screenHelper.Desktop;
                screenHelper.SetPreviewPB(this.monPreview);
                monPreview.Visible = true; /* BackColor is transparent as we draw on parent */

                // Bind events 
                screenHelper.ReceivedScreenshot += new ScreenHelperReceivedScreenshot(this.ScreenHelperReceivedScreenshot);
                screenHelper.DebugOutput += new EventDebugOutput(this.EventDebugOutput);
                screenHelper.UpdateStatus += new EventUpdateStatus(this.ScreenHelperUpdateStatus);
                screenHelper.CaptureStateChanged += lost => this.frameBuffer.SetCaptureLost(lost);

                // Allow more LEDs than DreamScreen!

                object[] numbers = new object[60];
                for (int i = 1; i <= 60; i++)
                    numbers[i - 1] = i;
                cbLedsVert.Enabled = false;
                cbLedsVert.Items.AddRange(numbers);
                cbLedsVert.Enabled = true;

                numbers = new object[120];
                for (int i = 1; i <= 120; i++)
                    numbers[i - 1] = i;
                cbLedsHori.Enabled = false;
                cbLedsHori.Items.AddRange(numbers);
                cbLedsHori.Enabled = true;


                // Store initial Height
                this._ControlHeight = this.Height; 
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput("Failed to init AmbiMonitor: " + ex.ToString());
            }

            // Set form defaults
            this.MonitorEnabled = true; 

        }
        public void btnStart_Click(object sender, EventArgs e)
        {
            try
            {
                this.Enabled = false;
                this.btnStart.Enabled = false;
                this.btnStop.Enabled = true;
                
                // Set AmbiBack State to running
                this.AmbiBackRunning = true;
                this.UpdateStatusText();

                // --- Start Device Thread(s)
                foreach (CDevice myDevice in m_aDevices)
                {
                    if (myDevice.GetType().ToString() == "AmbiBack.CDeviceAmbiBack")
                    {
                        CDeviceAmbiBack nodeMcuManagerDevice = (CDeviceAmbiBack)myDevice;
                        // TODO, check set device settings 

                        // Start Device Handling Thread!
                        myDevice.StartThread();
                    } else if (myDevice.GetType().ToString() == "AmbiBack.CDevicePhilipsHueLight") {
                        CDevicePhilipsHueLight philipsHueLight = (CDevicePhilipsHueLight)myDevice;
                        // TODO, check set device settings 

                        // Start Device Handling Thread!
                        myDevice.StartThread();
                    } else if (myDevice is CDeviceHueEntertainment || myDevice is CDeviceLedStrip) {
                        // Entertainment streaming (DTLS), WLED/DDP and Govee streaming
                        myDevice.StartThread();
                    }
                }
            }
            catch (Exception ex)
            {
                // Output Debug
                CGlobals.DebugOutput(ex);
            }
            finally
            {
                this.Enabled = true;
            }
        }
        public void btnStop_Click(object sender, EventArgs e)
        {
            try
            {
                this.Enabled = false;
                this.btnStart.Enabled = true;
                this.btnStop.Enabled = false;

                // Set AmbiBack State to stopped
                this.AmbiBackRunning = false;
                this.UpdateStatusText();

                // --- Start Device Thread(s)
                foreach (CDevice myDevice in m_aDevices)
                {
                    // Stop/Pause sender thread, unless it goes on with another monitor
                    if (myDevice != null && !all.Exists(m => m != this && m.MonitorEnabled && m.AmbiBackRunning && m.m_aDevices.Contains(myDevice)))
                        myDevice.SleepThread();
                }
            }
            catch (Exception ex)
            {
                // Output Debug
                CGlobals.DebugOutput(ex);
            }
            finally
            {
                this.Enabled = true;
            }
        }
        private void btnEnable_Click(object sender, EventArgs e)
        {
            if (btnEnable.CheckState == CheckState.Checked) {
                // Start Screenhelper Thread (screenHelper is null after a failed init in AmbiMonitor_Load)
                if (screenHelper != null)
                    screenHelper.StartThread();
                // Set Screen to enabled
                this._MonitorEnabled = true;

                btnStart.Enabled = true;
                btnStop.Enabled = false;
                SetEnableGlyph(true);
            }
            else {
                // Stop Screenhelper threads
                if (screenHelper != null)
                    screenHelper.SleepThread();

                // Make sure threads are being stopped / paused
                btnStop_Click(null, e);

                this._MonitorEnabled = false;
                btnStart.Enabled = false;
                btnStop.Enabled = false;
                SetEnableGlyph(false);
            }
        }
        private void cbLedsHori_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {   
                if (selectedDevice != null && !this._SettingsLoading)
                {
                    if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                    {
                        nodeMcuManagerDevice.SetPixelHori((byte) Int32.Parse(cbLedsHori.Text));
                        nodeMcuManagerDevice.SendLedHorizontal();
                    }
                }
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput("Failed to set PixelHori: " + ex.ToString());
            }
        }
        private void cbLedsVert_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                if (selectedDevice != null && !this._SettingsLoading)
                {
                    if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                    {
                        nodeMcuManagerDevice.SetPixelVert((byte)Int32.Parse(cbLedsVert.Text));
                        nodeMcuManagerDevice.SendLedVertical();
                    }
                }
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput("Failed to set PixelHori: " + ex.ToString());
            }
        }
        private void AmbiMonitor_Enter(object sender, EventArgs e)
        {
            // Restore height
//            this.Height = this._ControlHeight;
        }
        private void AmbiMonitor_Leave(object sender, EventArgs e)
        {
            // fold together
            //            this.Height = tsMain.Height + lblTitel.Height; 
        }
        private void rbSector_CheckedChanged(object sender, EventArgs e)
        {
            CheckBox myCheckbox = (CheckBox)sender;
            int iNum = (int) myCheckbox.Tag;

            if (!this._SettingsLoading)
                CGlobals.mainForm?.SetArea(this, iNum, myCheckbox.Checked);
        }
        private void AmbiMonitor_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.Clear(this.BackColor); 

            DrawDirections();
            DrawBarsOn(e.Graphics);
            if (CGlobals.mainForm.selectedAmbiScreen != null && 
                CGlobals.mainForm.selectedAmbiScreen.Name != this.Name
                ) {
                if (this.bControlsEnabled)
                    SetControlsEnabledDisabled(false);
// NOT NEEDED ANYMORE
//                ControlPaint.DrawGrid(e.Graphics, new Rectangle(0, 0, this.Width, this.Height), new Size(2, 2), this.BackColor);
            }
            else {
                if (!this.bControlsEnabled)
                    SetControlsEnabledDisabled(true);
            }

            // While the screen does not change there are no new pictures, so the last one is drawn again here.
            // The preview and the areas are transparent and get it from this card too
            if (e.ClipRectangle.IntersectsWith(monPreview.Bounds))
                lock (this.previewLock)
                    DrawPreview(e.Graphics, monPreview.Left, monPreview.Top);
        }

        /// <summary>The last picture of this monitor, darker while another monitor is selected. Call under previewLock.</summary>
        private void DrawPreview(Graphics g, int x, int y)
        {
            AmbiMonitor selected = CGlobals.mainForm?.selectedAmbiScreen;
            DrawPreview(g, new Rectangle(x, y, monPreview.Width, monPreview.Height), selected != null && selected.Name != this.Name);
        }

        private void DrawPreview(Graphics g, Rectangle target, bool darker)
        {
            if (this.bmpScreen == null) return;
            using (var attributes = new System.Drawing.Imaging.ImageAttributes())
            {
                if (darker)
                {
                    const float dim = 160 / 255f;
                    attributes.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix00 = dim, Matrix11 = dim, Matrix22 = dim });
                }
                g.DrawImage(this.bmpScreen, target, 0, 0, this.bmpScreen.Width, this.bmpScreen.Height, GraphicsUnit.Pixel, attributes);
            }
        }
        private void chkBottomLeft_Click(object sender, EventArgs e)
        {
            // Set Checked States
            chkBottomLeft.Checked = true;
            chkTopLeft.Checked = false;
            chkTopRight.Checked = false;
            chkBottomRight.Checked = false;

            if (selectedDevice != null && !this._SettingsLoading)
            {
                if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                {
                    // Get properties from Device
                    if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Left_Clock_bottom_left_up)
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Bottom_Cclock_bottom_left_right); 
                    else
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Left_Clock_bottom_left_up);
                    nodeMcuManagerDevice.SendLedDirection();
                }
            }

            // Update Control
            this.Refresh();
        }
        private void chkTopLeft_Click(object sender, EventArgs e)
        {
            // Set Checked States
            chkBottomLeft.Checked = false;
            chkTopLeft.Checked = true;
            chkTopRight.Checked = false;
            chkBottomRight.Checked = false;

            if (selectedDevice != null && !this._SettingsLoading)
            {
                if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                {
                    // Get properties from Device
                    if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Top_Clock_top_left_right)
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Left_Cclock_top_left_down);
                    else
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Top_Clock_top_left_right);
                    nodeMcuManagerDevice.SendLedDirection();
                }
            }

            // Update Control
            this.Refresh();
        }
        private void chkTopRight_Click(object sender, EventArgs e)
        {
            // Set Checked States
            chkBottomLeft.Checked = false;
            chkTopLeft.Checked = false;
            chkTopRight.Checked = true;
            chkBottomRight.Checked = false;

            if (selectedDevice != null && !this._SettingsLoading)
            {
                if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                {
                    // Get properties from Device
                    if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Right_Clock_top_right_down)
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Top_Cclock_top_right_left);
                    else
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Right_Clock_top_right_down);
                    nodeMcuManagerDevice.SendLedDirection();
                }
            }

            // Update Control
            this.Refresh();
        }
        private void chkBottomRight_Click(object sender, EventArgs e)
        {
            // Set Checked States
            chkBottomLeft.Checked = false;
            chkTopLeft.Checked = false;
            chkTopRight.Checked = false;
            chkBottomRight.Checked = true;

            if (selectedDevice != null && !this._SettingsLoading)
            {
                if (selectedDevice is ILedStripLayout nodeMcuManagerDevice)
                {
                    // Get properties from Device
                    if (nodeMcuManagerDevice.FlexSetupPort1 == (byte)DsFlexSetups.Bottom_Clock_bottom_right_left)
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Right_Cclock_bottom_right_up);
                    else
                        nodeMcuManagerDevice.SetFlexPort1((byte)DsFlexSetups.Bottom_Clock_bottom_right_left);
                    nodeMcuManagerDevice.SendLedDirection(); 
                }
            }

            // Update Control
            this.Refresh();
        }

        #endregion

    }
}
