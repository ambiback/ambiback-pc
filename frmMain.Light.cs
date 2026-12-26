using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Windows.Forms;
using AmbiBack.PhilipsHue;

namespace AmbiBack
{
    /// <summary>
    /// The Light page: brightness and look of all lamps, below it the lamps. Easy shows a list with one
    /// checkbox per lamp for on and off; Expert keeps the list of all devices with its columns.
    /// </summary>
    public partial class frmMain
    {
        private Panel pnlLight;
        private Label lblAllLamps, lblLightTitle, lblBrightness, lblLook, lblLookHint, lblOwnValues, lblLamps, lblLightLevelHint;
        private TrackBar tbLight;
        private readonly RadioButton[] rbLook = new RadioButton[3];   // index = LightLookMode
        private Panel pnlLook;
        private ListView lvLights;
        private Panel pnlLamp;
        private Label lblLampName, lblLampMonitor, lblLampPlace;
        private ComboBox cbLampMonitor, cbLampPlace;
        private LinkLabel lnkLampMore;
        private Timer lampTimer, lightSaveTimer;
        private bool syncingLights;
        private int pendingToggles;

        /// <summary>Monitor a lamp had before it was switched off, by device id; stored with the other settings.</summary>
        private readonly Dictionary<string, string> lastMonitors = new Dictionary<string, string>();

        private class BufferedListView : ListView
        {
            public BufferedListView() { DoubleBuffered = true; }
        }

        #region Building
        private void InitLightPage()
        {
            LightLook.Brightness = Properties.Settings.Default.nLightBrightness;
            LightLook.Mode = (LightLookMode)Properties.Settings.Default.nLightLook;
            LoadLastMonitors();

            pnlLight = new Panel { BackColor = Theme.Card };
            lblLightTitle = new Label { AutoSize = true, Font = Theme.TitleFont, ForeColor = Theme.PrimaryText };
            lblBrightness = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            tbLight = new TrackBar
            {
                AutoSize = false,
                Height = Px(30),
                Minimum = LightLook.MinBrightness,
                Maximum = 100,
                SmallChange = 5,
                LargeChange = 10,
                TickStyle = TickStyle.None,
                Value = LightLook.Brightness,
            };
            lblAllLamps = new Label { AutoSize = true, Font = Theme.SectionFont, ForeColor = Theme.PrimaryText };
            pnlLight.Controls.AddRange(new Control[] { lblAllLamps, lblBrightness, tbLight });
            AddSliderValue(tbLight, " %");
            tbLight.ValueChanged += (s, e) =>
            {
                LightLook.Brightness = tbLight.Value;
                SaveLightSoon();
            };

            lblLightLevelHint = new Label { AutoSize = true, ForeColor = Theme.SecondaryText, Visible = false };
            pnlLight.Controls.Add(lblLightLevelHint);
            InitLightLevels();

            lblLook = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            pnlLook = new Panel { BackColor = Theme.Card };
            for (int i = 0; i < rbLook.Length; i++)
            {
                var look = (LightLookMode)i;
                var rb = new RadioButton { AutoSize = false, Checked = LightLook.Mode == look };
                Theme.StyleSegment(rb);
                rb.CheckedChanged += (s, e) =>
                {
                    if (!rb.Checked) return;
                    LightLook.Mode = look;
                    ShowLookHint();
                    SaveLightSoon();
                };
                rbLook[i] = rb;
                pnlLook.Controls.Add(rb);
            }
            lblLookHint = new Label { AutoSize = true, ForeColor = Theme.SecondaryText };
            lblOwnValues = new Label { AutoSize = true, ForeColor = Theme.SecondaryText, Visible = false };
            lblLamps = new Label { AutoSize = true, Font = Theme.SectionFont, ForeColor = Theme.PrimaryText };
            pnlLight.Controls.AddRange(new Control[] { lblLook, pnlLook, lblLookHint, lblOwnValues });
            lblLightTitle.BackColor = lblLamps.BackColor = Theme.Card;
            tsConMain.ContentPanel.Controls.AddRange(new Control[] { lblLightTitle, lblLamps, pnlLight });
            InitMap();

            lvLights = new BufferedListView
            {
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                BorderStyle = BorderStyle.None,
                OwnerDraw = true,
                SmallImageList = ILDevicesSmall,
                ContextMenuStrip = contextMenuDevices,
                Visible = false,
            };
            lvLights.DrawColumnHeader += (s, e) => e.DrawDefault = true;
            lvLights.DrawSubItem += DrawLightCell;
            KeepSelectionColor(lvLights);
            lvLights.ItemChecked += LightChecked;
            lvLights.SelectedIndexChanged += (s, e) =>
            {
                if (!syncingLights && lvLights.SelectedItems.Count > 0)
                    SelectDevice(lvLights.SelectedItems[0].Tag as CDevice);
            };
            tsConMain.ContentPanel.Controls.Add(lvLights);

            // Below the list: where the selected lamp is
            pnlLamp = new Panel { BackColor = Theme.Card, Visible = false };
            pnlLamp.Paint += (s, e) => { using (var p = new Pen(Theme.Separator)) e.Graphics.DrawLine(p, 0, 0, pnlLamp.Width, 0); };
            lblLampName = new Label { AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Font = Theme.SectionFont, ForeColor = Theme.PrimaryText, TextAlign = ContentAlignment.MiddleLeft };
            lblLampMonitor = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            cbLampMonitor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cbLampMonitor.SelectionChangeCommitted += (s, e) => AssignFrom(cbLampMonitor);
            lblLampPlace = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            cbLampPlace = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cbLampPlace.SelectionChangeCommitted += (s, e) => PlaceFromPage(cbLampPlace);
            lnkLampMore = new LinkLabel { AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.AccentHover };
            lnkLampMore.LinkClicked += (s, e) => { if (SelectedDevice != null) ShowSystem(FamilyOf(SelectedDevice)); };
            pnlLamp.Controls.AddRange(new Control[] { lblLampName, lblLampMonitor, cbLampMonitor, lblLampPlace, cbLampPlace, lnkLampMore });
            tsConMain.ContentPanel.Controls.Add(pnlLamp);

            lightSaveTimer = new Timer { Interval = 800 };
            lightSaveTimer.Tick += (s, e) => SaveLight();
            lampTimer = new Timer { Interval = 150 };
            lampTimer.Tick += (s, e) => ShowLampColors();
            lampTimer.Start();
            Disposed += (s, e) => { lampTimer.Dispose(); lightSaveTimer.Dispose(); };
        }

        private void ApplyLightTexts()
        {
            lblLightTitle.Text = L.T("nav_light");
            lblAllLamps.Text = L.T("light_all");
            ApplyMapTexts();
            lblBrightness.Text = tbLight.AccessibleName = L.T("light_brightness");
            lblLook.Text = pnlLook.AccessibleName = L.T("light_look");
            rbLook[(int)LightLookMode.Calm].Text = L.T("look_calm");
            rbLook[(int)LightLookMode.Normal].Text = L.T("look_normal");
            rbLook[(int)LightLookMode.Vivid].Text = L.T("look_vivid");
            lblOwnValues.Text = L.T("light_own_values");
            lvLights.AccessibleName = L.T("light_lamps");
            lblLampMonitor.Text = cbLampMonitor.AccessibleName = L.T("dev_monitor");
            lblLampPlace.Text = cbLampPlace.AccessibleName = L.T("lamp_place");
            lnkLampMore.Text = L.T("lamp_more");
            ShowListTitle();
            ShowLookHint();
            lvLights.Columns.Clear();   // built again with the new texts
            RefreshLights();
            LayoutPage();
        }

        /// <summary>Easy: the lamps. Expert: the checkboxes belong to the selected monitor, so it is named.</summary>
        private void ShowListTitle()
        {
            lblLamps.Text = advancedMode && selectedAmbiScreen != null ? L.F("light_devices_on", selectedAmbiScreen.Title) : L.T("light_lamps");
        }

        private void ShowLookHint()
        {
            LightLookMode m = LightLook.Mode;
            lblLookHint.Text = L.T(m == LightLookMode.Calm ? "look_calm_hint" : m == LightLookMode.Vivid ? "look_vivid_hint" : "look_normal_hint");
        }

        /// <summary>The settings file is written once the slider rests, not with every step.</summary>
        private void SaveLightSoon()
        {
            Properties.Settings.Default.nLightBrightness = LightLook.Brightness;
            Properties.Settings.Default.nLightLook = (int)LightLook.Mode;
            lightSaveTimer.Stop();
            lightSaveTimer.Start();
        }

        private void SaveLight()
        {
            lightSaveTimer.Stop();
            Properties.Settings.Default.Save();
        }
        #endregion

        #region Lamps on and off
        /// <summary>On: a single Hue light is in the PC group, everything else is assigned to a monitor.</summary>
        private bool LightIsOn(CDevice device)
        {
            return device is CDevicePhilipsHueLight lamp ? lamp.InGroup : MonitorOf(device) != null;
        }

        private void LightChecked(object sender, ItemCheckedEventArgs e)
        {
            var device = e.Item.Tag as CDevice;
            if (syncingLights || device == null || e.Item.Checked == LightIsOn(device)) return;
            // Windows also reports checks while it builds the list again: switch only what is still
            // different afterwards
            ListViewItem item = e.Item;
            pendingToggles++;
            BeginInvoke((Action)(() =>
            {
                pendingToggles--;
                if (IsDisposed) return;
                if (item.ListView != null && item.Checked != LightIsOn(device))
                    SwitchLight(device, item.Checked);
                RefreshLights();
            }));
        }

        private void SwitchLight(CDevice device, bool on)
        {
            if (device is CDevicePhilipsHueLight)
            {
                ListViewItem item = ListItemOf(device);   // its checkbox is the membership in the PC group
                if (item != null) item.Checked = on;
                return;
            }
            if (!on)
            {
                AssignMonitors(device, new List<AmbiMonitor>());
                return;
            }
            List<AmbiMonitor> target = MonitorsToSwitchOn(device);
            if (target.Count > 0) AssignMonitors(device, target);
        }

        /// <summary>The monitors a device had before it was switched off, otherwise the selected one.</summary>
        private List<AmbiMonitor> MonitorsToSwitchOn(CDevice device)
        {
            List<AmbiMonitor> monitors = GetMonitors();
            var target = new List<AmbiMonitor>();
            if (lastMonitors.TryGetValue(device.GetDeviceID(), out string screens))
                target = monitors.FindAll(m => Array.IndexOf(screens.Split(','), m.ScreenKey.ToString()) >= 0);
            if (target.Count == 0 && (selectedAmbiScreen != null || monitors.Count > 0))
                target.Add(selectedAmbiScreen ?? monitors[0]);
            return target;
        }

        private void LoadLastMonitors()
        {
            StringCollection stored = Properties.Settings.Default.szLastMonitors;
            if (stored == null) return;
            foreach (string line in stored)
            {
                int at = line.LastIndexOf('=');
                if (at > 0) lastMonitors[line.Substring(0, at)] = line.Substring(at + 1);
            }
        }

        /// <summary>Called when the monitors and their devices are saved.</summary>
        private void StoreLastMonitors()
        {
            var lines = new StringCollection();
            foreach (var entry in lastMonitors) lines.Add(entry.Key + "=" + entry.Value);
            Properties.Settings.Default.szLastMonitors = lines;
        }
        #endregion

        #region List and layout
        /// <summary>Color or brightness values of its own, which the common settings leave as they are.</summary>
        private static bool HasOwnValues(CDevice d)
        {
            if (d.MaxBrightnessPercent < 99) return true;   // a controller reports 255 steps, rounded
            if (d is CDeviceAmbiBack) return false;         // the rest is the normal setup of a controller
            return d.ColorRedPercent != 100 || d.ColorGreenPercent != 100 || d.ColorBluePercent != 100 ||
                d.ColorBoostPercent != 0 || d.ValueGainPercent > 100 || d.MinimumLuminosityPercent != 0;
        }

        private void RefreshLights()
        {
            if (pnlLight == null || pendingToggles > 0) return;
            var devices = new List<CDevice>();
            foreach (ListViewItem item in LVDevices.Items)
                if (item.Tag is CDevice d) devices.Add(d);
            // The PC group only sends the colors of its lights, which are listed themselves
            if (HuePcGroup.Members().Count > 0) devices.RemoveAll(d => d is CDeviceHueEntertainment area && area.PcGroup);

            bool own = devices.Exists(HasOwnValues);
            bool layout = own != ownValues;
            ownValues = own;

            syncingLights = true;
            try
            {
                if (lvLights.Columns.Count == 0)
                {
                    lvLights.Columns.Add(L.T("col_name"));
                    lvLights.Columns.Add(L.T("dev_monitor"));
                    lvLights.Columns.Add(L.T("col_status"));
                    layout = true;
                }
                bool same = lvLights.Items.Count == devices.Count;
                for (int i = 0; same && i < devices.Count; i++)
                    same = lvLights.Items[i].Tag == devices[i];
                if (!same)
                {
                    lvLights.BeginUpdate();
                    lvLights.Items.Clear();
                    foreach (CDevice d in devices)
                    {
                        var item = new ListViewItem { Tag = d, ImageKey = CGlobals.GetImageKey(d.GetDeviceType()) };
                        item.SubItems.Add("");
                        item.SubItems.Add("");
                        lvLights.Items.Add(item);
                    }
                    lvLights.EndUpdate();
                    layout = true;
                }
                CDevice selected = SelectedDevice;
                foreach (ListViewItem item in lvLights.Items)
                {
                    var d = (CDevice)item.Tag;
                    bool on = LightIsOn(d);
                    if (item.Checked != on) item.Checked = on;
                    SetCell(item, 0, d.GetDeviceName());
                    SetCell(item, 1, on ? FollowsText(d) : "");
                    SetCell(item, 2, !on ? L.T("light_off") : d.IsSerial() ? L.F("st_usb", d.szSerialPort) : L.T(d.IsOnline() ? "st_online" : "st_offline"));
                    if (item.Selected != (d == selected)) item.Selected = d == selected;
                }
            }
            finally
            {
                syncingLights = false;
            }
            if (ShowLampSettings()) layout = true;
            if (layout) LayoutPage();
        }

        private CDevice shownLamp;
        private bool shownPlace;

        /// <summary>Name, monitor and place of the selected lamp; true when the rows below the list changed.</summary>
        private bool ShowLampSettings()
        {
            if (currentSystem != null) return false;
            CDevice device = SelectedDevice;
            bool place = device != null && CanPlace(device), changed = place != shownPlace || (device == null) != (shownLamp == null);
            shownLamp = device;
            shownPlace = place;
            if (device != null)
            {
                lblLampName.Text = device.GetDeviceName();
                FillMonitorBox(cbLampMonitor, device);
                FillPlace(cbLampPlace, device);
            }
            MarkSelectedLamp();
            return changed;
        }

        /// <summary>Height of the settings of the selected lamp; 0 without one.</summary>
        private int LampHeight()
        {
            CDevice device = SelectedDevice;
            return device == null ? 0 : Px(52) + cbLampMonitor.Height + Px(8) + (CanPlace(device) ? cbLampPlace.Height + Px(8) : 0) + lnkLampMore.Height;
        }

        private void LayoutLamp(int width)
        {
            CDevice device = SelectedDevice;
            if (device == null) return;
            int label = Px(100), box = width - label, y = Px(10);
            lblLampName.SetBounds(-Px(3), y, width, Px(24));
            y += Px(30);
            lblLampMonitor.SetBounds(0, y, label, cbLampMonitor.Height);
            cbLampMonitor.SetBounds(label, y, box, cbLampMonitor.Height);
            y += cbLampMonitor.Height + Px(8);
            lblLampPlace.Visible = cbLampPlace.Visible = CanPlace(device);
            if (CanPlace(device))
            {
                lblLampPlace.SetBounds(0, y, label, cbLampPlace.Height);
                cbLampPlace.SetBounds(label, y, box, cbLampPlace.Height);
                y += cbLampPlace.Height + Px(8);
            }
            lnkLampMore.Location = new Point(label - Px(3), y);
        }

        private bool ownValues;

        /// <summary>Places the settings for all lamps; returns their height.</summary>
        private int LayoutLight(int width)
        {
            int label = Px(100), w = width - label, y = Px(2), row = Px(30);
            lblAllLamps.Location = new Point(-Px(3), y);
            y = lblAllLamps.Bottom + Px(4);

            Label value = sliderValues[tbLight];
            int valueWidth = Px(50);
            lblBrightness.SetBounds(0, y, label, row);
            tbLight.SetBounds(label - Px(8), y, w - valueWidth + Px(8), row);
            value.SetBounds(width - valueWidth, y, valueWidth, row);
            lightLevels.Label.SetBounds(0, y, label, row);
            lightLevels.Panel.SetBounds(label, y, w, row);
            lblBrightness.Visible = tbLight.Visible = value.Visible = advancedMode;
            lightLevels.Label.Visible = lightLevels.Panel.Visible = !advancedMode;
            y += row + Px(advancedMode ? 4 : 8);
            bool ownLevel = !advancedMode && lightLevels.Selected < 0;
            lblLightLevelHint.Visible = ownLevel;
            if (ownLevel)
            {
                lblLightLevelHint.MaximumSize = new Size(w, 0);
                lblLightLevelHint.Location = new Point(label - Px(3), y - Px(4));
                y = lblLightLevelHint.Bottom + Px(6);
            }

            lblLook.SetBounds(0, y, label, row);
            pnlLook.SetBounds(label, y, w, row);
            LayoutSegments(pnlLook, rbLook);
            y += row + Px(4);
            lblLookHint.MaximumSize = lblOwnValues.MaximumSize = new Size(w, 0);
            lblLookHint.Location = new Point(label - Px(3), y);
            y = lblLookHint.Bottom;
            lblOwnValues.Visible = ownValues;
            if (ownValues)
            {
                lblOwnValues.Location = new Point(label - Px(3), y + Px(2));
                y = lblOwnValues.Bottom;
            }
            return y + Px(10);
        }

        private void FitLampColumns(int width)
        {
            if (lvLights.Columns.Count != 3) return;
            width -= SystemInformation.VerticalScrollBarWidth;
            int[] shares = { 50, 27, 23 };
            for (int i = 0; i < shares.Length; i++)
            {
                int w = width * shares[i] / 100;
                if (lvLights.Columns[i].Width != w) lvLights.Columns[i].Width = w;
            }
        }
        #endregion

        #region Current colors
        private bool mapRunning;
        private readonly Dictionary<CDevice, int[]> lampColors = new Dictionary<CDevice, int[]>();

        /// <summary>The colors a lamp shows right now; null while it is off or nothing runs.</summary>
        private int[] CurrentColors(CDevice device, List<AmbiMonitor> monitors)
        {
            CDevice sender = device;
            if (device is CDevicePhilipsHueLight lamp)
            {
                if (!lamp.InGroup) return null;
                sender = null;   // the PC group sends its color
                foreach (AmbiMonitor mon in monitors)
                    foreach (CDevice d in mon.GetDevices())
                        if (d is CDeviceHueEntertainment area && area.PcGroup) sender = d;
            }
            if (sender == null || !monitors.Exists(m => m.AmbiBackRunning && m.MonitorEnabled && m.GetDevices().Contains(sender)))
                return null;
            int[] samples = device.Look.Samples();
            return samples.Length > 0 ? samples : null;
        }

        private void ShowLampColors()
        {
            if (currentSystem != null || !Visible || WindowState == FormWindowState.Minimized) return;
            List<AmbiMonitor> monitors = GetMonitors();
            bool running = monitors.Exists(m => m.AmbiBackRunning && m.MonitorEnabled);
            if (running || mapRunning) map.Invalidate();
            mapRunning = running;
            if (!lvLights.Visible) return;
            foreach (ListViewItem item in lvLights.Items)
            {
                var d = (CDevice)item.Tag;
                int[] now = CurrentColors(d, monitors);
                bool had = lampColors.TryGetValue(d, out int[] before);
                if (now == null ? !had : had && System.Linq.Enumerable.SequenceEqual(now, before)) continue;
                if (now == null) lampColors.Remove(d); else lampColors[d] = now;
                if (item.SubItems.Count > 2) lvLights.Invalidate(item.SubItems[2].Bounds);
            }
        }

        /// <summary>Status: the current colors of the lamp while it runs, otherwise a dot for online or offline.</summary>
        private void DrawLightCell(object sender, DrawListViewSubItemEventArgs e)
        {
            var device = e.Item.Tag as CDevice;
            if (e.ColumnIndex != 2 || device == null)
            {
                DrawTextCell(lvLights, e);
                return;
            }
            bool live = lampColors.TryGetValue(device, out int[] colors), on = LightIsOn(device);
            Color color = !on ? Theme.ControlBorder : device.IsSerial() ? Theme.Accent : device.IsOnline() ? Theme.Success : Theme.ControlBorder;
            bool active = e.Item.Selected;
            using (var b = new SolidBrush(active ? Theme.Accent : lvLights.BackColor))
                e.Graphics.FillRectangle(b, e.Bounds);
            int box = Px(24), x = e.Bounds.X + Px(6), middle = e.Bounds.Y + e.Bounds.Height / 2;
            if (live)
            {
                var bar = new Rectangle(x, middle - Px(6), box, Px(12));
                for (int i = 0; i < colors.Length; i++)
                    using (var b = new SolidBrush(Color.FromArgb(colors[i])))
                        e.Graphics.FillRectangle(b, bar.X + box * i / colors.Length, bar.Y, box * (i + 1) / colors.Length - box * i / colors.Length, bar.Height);
                using (var p = new Pen(active ? Color.White : Theme.ControlBorder)) e.Graphics.DrawRectangle(p, bar);
            }
            else
                Theme.DrawStatusDot(e.Graphics, active ? Color.White : color, x + (box - Px(8)) / 2, middle, Px(8));
            var r = new Rectangle(x + box + Px(6), e.Bounds.Y, e.Bounds.Width - box - Px(14), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, lvLights.Font, r,
                active ? Color.White : on ? Theme.PrimaryText : Theme.SecondaryText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        #endregion
    }
}
