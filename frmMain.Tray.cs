using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>
    /// Tray icon: the icon shows whether a capture runs (green dot), a left click shows or hides the window,
    /// the menu has the status, Start/Stop All, every monitor, the mode, Options, Show and Exit.
    /// </summary>
    public partial class frmMain
    {
        private ToolStripMenuItem trayStatus, trayStart, trayStop, trayMode, trayModeEasy, trayModeAdvanced, trayOptions;
        private ToolStripSeparator trayMonitorsStart, trayMonitorsEnd;
        private readonly System.Collections.Generic.List<ToolStripMenuItem> trayMonitorItems = new System.Collections.Generic.List<ToolStripMenuItem>();
        private Icon trayIconIdle, trayIconRunning;
        private bool? trayShowsRunning;

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private void InitTray()
        {
            trayIconIdle = nficon.Icon;

            trayStatus = new ToolStripMenuItem { Enabled = false };
            trayStart = new ToolStripMenuItem(null, null, (s, e) => StartStopAll(true));
            trayStop = new ToolStripMenuItem(null, null, (s, e) => StartStopAll(false));
            trayMonitorsStart = new ToolStripSeparator();
            trayMonitorsEnd = new ToolStripSeparator();
            trayModeEasy = new ToolStripMenuItem(null, null, (s, e) => SetMode(false));
            trayModeAdvanced = new ToolStripMenuItem(null, null, (s, e) => SetMode(true));
            trayMode = new ToolStripMenuItem();
            trayMode.DropDownItems.AddRange(new ToolStripItem[] { trayModeEasy, trayModeAdvanced });
            trayMode.DropDown.Renderer = contextMenuTaskIcon.Renderer;
            trayOptions = new ToolStripMenuItem(null, Properties.Resources.preferences, (s, e) =>
            {
                ShowFromTray();
                optionsToolStripMenuItem_Click(s, e);
            });

            // Status, Start/Stop All, the monitors, mode and Options; Show and Exit from the designer stay last
            var top = new ToolStripItem[] {
                trayStatus, new ToolStripSeparator(), trayStart, trayStop, trayMonitorsStart, trayMonitorsEnd,
                trayMode, trayOptions, new ToolStripSeparator() };
            for (int i = 0; i < top.Length; i++)
                contextMenuTaskIcon.Items.Insert(i, top[i]);
            showToolStripMenuItem.Font = new Font(showToolStripMenuItem.Font, FontStyle.Bold);   // what a click does
            contextMenuTaskIcon.Opening += (s, e) => UpdateTrayMenu();

            nficon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ToggleFromTray(); };
            nficon.DoubleClick += (s, e) => ShowFromTray();
        }

        private void ApplyTrayTexts()
        {
            showToolStripMenuItem.Text = L.T("tray_show");
            exitFromTaskIcon.Text = L.T("tray_exit");
            trayStart.Text = L.T("tray_start");
            trayStop.Text = L.T("tray_stop");
            trayMode.Text = L.T("tray_mode");
            trayModeEasy.Text = L.T("m_easy");
            trayModeAdvanced.Text = L.T("m_advanced");
            trayOptions.Text = L.T("m_options");
        }

        /// <summary>Bring the window to the front, also when it was minimized.</summary>
        internal void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
        }

        /// <summary>Left click: hide the open window, otherwise show it. A double click always shows it.</summary>
        private void ToggleFromTray()
        {
            if (Visible && WindowState != FormWindowState.Minimized && Enabled)
                Hide();
            else
                ShowFromTray();
        }

        private void UpdateTrayMenu()
        {
            int total, running = RunningMonitors(out total);
            trayStatus.Text = running > 0 ? L.F("tray_running", running, total) : L.T("tray_idle");
            trayStop.Enabled = running > 0;

            // One entry per monitor, checked while it runs; a click starts or stops only that monitor
            foreach (var item in trayMonitorItems)
            {
                contextMenuTaskIcon.Items.Remove(item);
                item.Dispose();
            }
            trayMonitorItems.Clear();
            // A single monitor needs no own entry: Start/Stop All is that monitor
            var monitors = GetMonitors();
            trayStart.Enabled = monitors.Exists(m => !m.AmbiBackRunning && CanStart(m));
            trayMonitorsStart.Visible = monitors.Count > 1;
            if (monitors.Count > 1)
            {
                int at = contextMenuTaskIcon.Items.IndexOf(trayMonitorsEnd);
                foreach (AmbiMonitor mon in monitors)
                {
                    var m = mon;
                    var item = new ToolStripMenuItem(m.Title, null, (s, e) => StartStopMonitor(m))
                    {
                        Checked = m.AmbiBackRunning,
                        Enabled = m.AmbiBackRunning || CanStart(m),
                        ToolTipText = m.AmbiBackRunning ? m.szLastStatus : L.T("mon_idle"),
                    };
                    contextMenuTaskIcon.Items.Insert(at++, item);
                    trayMonitorItems.Add(item);
                }
            }

            trayModeEasy.Checked = !advancedMode;
            trayModeAdvanced.Checked = advancedMode;
            // While a dialog of the window is open, Options and the mode wait for it
            trayOptions.Enabled = trayMode.Enabled = Enabled;
        }

        private void StartStopMonitor(AmbiMonitor mon)
        {
            if (mon.AmbiBackRunning)
                mon.btnStop_Click(this, EventArgs.Empty);
            else if (CanStart(mon))
                mon.btnStart_Click(this, EventArgs.Empty);
            UpdateDeviceSummary();
        }

        /// <summary>Same rule as <see cref="StartStopAll"/>: only an enabled monitor with linked devices starts.</summary>
        private static bool CanStart(AmbiMonitor mon)
        {
            return mon.MonitorEnabled && mon.GetDevices().Count > 0;
        }

        /// <summary>Tooltip and icon: the app icon, with a green dot while at least one monitor runs.</summary>
        private void UpdateTrayIcon(int running, int total)
        {
            string tip = L.T("app") + " – " + (running > 0 ? L.F("tray_running", running, total) : L.T("tray_idle"));
            nficon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            bool isRunning = running > 0;
            if (trayIconIdle == null || trayShowsRunning == isRunning) return;
            if (isRunning && trayIconRunning == null)
                trayIconRunning = CreateRunningIcon(trayIconIdle);
            nficon.Icon = isRunning ? trayIconRunning : trayIconIdle;
            trayShowsRunning = isRunning;
        }

        private static Icon CreateRunningIcon(Icon baseIcon)
        {
            Size size = SystemInformation.SmallIconSize;
            using (var bmp = new Bitmap(size.Width, size.Height))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var sized = new Icon(baseIcon, size))
                        g.DrawIcon(sized, new Rectangle(Point.Empty, size));
                    // Dot in the lower right corner with a white ring, readable on light and dark taskbars
                    int d = Math.Max(6, size.Width * 9 / 16);
                    var r = new Rectangle(size.Width - d, size.Height - d, d - 1, d - 1);
                    using (var ring = new SolidBrush(Color.White))
                        g.FillEllipse(ring, r);
                    r.Inflate(-Math.Max(1, d / 7), -Math.Max(1, d / 7));
                    using (var dot = new SolidBrush(Color.FromArgb(0x22, 0xC5, 0x5E)))
                        g.FillEllipse(dot, r);
                }
                IntPtr h = bmp.GetHicon();
                try
                {
                    using (var tmp = Icon.FromHandle(h))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    DestroyIcon(h);
                }
            }
        }
    }
}
