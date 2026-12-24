using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using AmbiBack.PhilipsHue;

namespace AmbiBack
{
    /// <summary>The map of the monitors on the Light page: where the selected lamp stands is chosen by a click.</summary>
    public partial class frmMain
    {
        private MonitorMap map;
        private Label lblMapHint;
        private LinkLabel lnkNumbers, lnkArrange;
        private int cardsWidth;

        private void InitMap()
        {
            map = new MonitorMap(GetMonitors);
            map.AreasClicked += (monitor, areas) => ToggleAreas(SelectedDevice, monitor, areas);
            map.MonitorClicked += monitor => ToggleMonitor(SelectedDevice, monitor);
            map.MonitorSelected += SelectMonitorOnMap;
            map.OneColor = () =>
            {
                CDevice device = SelectedDevice;
                int[] now = device != null && CanPlace(device) ? CurrentColors(device, GetMonitors()) : null;
                return now == null ? (Color?)null : Color.FromArgb(now[0]);
            };
            lblMapHint = new Label { AutoSize = false, AutoEllipsis = true, UseMnemonic = false, ForeColor = Theme.PrimaryText, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft };
            lnkNumbers = new LinkLabel { AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.AccentHover, BackColor = Theme.Card };
            lnkNumbers.LinkClicked += (s, e) => MonitorNumber.ShowAll(this, GetMonitors());
            lnkArrange = new LinkLabel { AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.AccentHover, BackColor = Theme.Card };
            lnkArrange.LinkClicked += (s, e) => OpenUrl("ms-settings:display");
            tsConMain.ContentPanel.Controls.AddRange(new Control[] { map, lblMapHint, lnkNumbers, lnkArrange });

            Shown += (s, e) => LayoutPage();

            // Windows tells it when monitors were moved; the pictures that join several monitors follow
            EventHandler moved = (s, e) =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)(() =>
                {
                    foreach (AmbiMonitor mon in GetMonitors()) mon.UpdateDesktop();
                    MarkSelectedLamp();
                    LayoutPage();
                }));
            };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += moved;
            Disposed += (s, e) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= moved;
        }

        private void ApplyMapTexts()
        {
            map.AccessibleName = L.T("map_name");
            lnkNumbers.Text = L.T("map_numbers");
            lnkArrange.Text = L.T("map_arrange");
        }

        /// <summary>The hint and the kind of click follow the selected lamp.</summary>
        private void ShowMapFor(CDevice device)
        {
            map.Mode = device == null ? MonitorMap.ClickMode.Select : CanPlace(device) ? MonitorMap.ClickMode.Sides : MonitorMap.ClickMode.Monitors;
            map.Device = device;
            map.ShowSelected = advancedMode;
            string text = device == null ? L.T("map_hint_none") : L.F(CanPlace(device) ? "map_hint_sides" : "map_hint_monitors", device.GetDeviceName());
            string now = PlaceNow(device);
            if (now != null) text += Environment.NewLine + now;
            if (lblMapHint.Text != text) lblMapHint.Text = text;
            map.AccessibleDescription = text;
            map.Invalidate();
        }

        /// <summary>Where the lamp is at the moment, in words, from the left monitor to the right one.</summary>
        private string PlaceNow(CDevice device)
        {
            if (device == null) return null;
            List<AmbiMonitor> monitors = LightIsOn(device) ? FollowedMonitors(device) : new List<AmbiMonitor>();
            if (monitors.Count == 0) return L.T("map_now_off");
            if (!CanPlace(device)) return L.F("map_now", MonitorText(monitors));
            ScreenAreas areas = CurrentAreas(device);
            monitors.Sort((a, b) => a.Desktop.X != b.Desktop.X ? a.Desktop.X.CompareTo(b.Desktop.X) : a.Desktop.Y.CompareTo(b.Desktop.Y));
            var parts = new List<string>();
            foreach (AmbiMonitor mon in monitors)
                if (areas.Mask(mon.ScreenKey) != 0)
                    parts.Add(mon.Title + ": " + MonitorMap.PlaceText(areas.Mask(mon.ScreenKey)));
            return L.F("map_now", string.Join(" · ", parts));
        }

        /// <summary>
        /// The Light page has the map; the cards with LED counts and single areas are next to the settings of a
        /// system. They only get narrow: a card creates its capture when it is first shown.
        /// </summary>
        private void ShowCards(bool visible)
        {
            if (!Visible) return;   // until then the column has not got its size for this DPI
            if (panScreens.Width > 0) cardsWidth = panScreens.Width;
            int width = visible ? Math.Max(cardsWidth, Px(360)) : 0;
            if (panScreens.Width != width) panScreens.Width = width;
            panScreens.Enabled = visible;   // no focus on hidden cards
            splitMain.Visible = visible;
        }

        private void SelectMonitorOnMap(AmbiMonitor monitor)
        {
            CDevice device = SelectedDevice;
            if (device != null) monitor.SetSelectedDevice(device);   // the selected lamp stays
            AmbiScreen_Click(monitor, EventArgs.Empty);
        }

        /// <summary>A lamp follows this side or zone of a monitor (a mask of the sectors), or no longer. Without any it is off.</summary>
        internal void ToggleAreas(CDevice device, AmbiMonitor monitor, int bits)
        {
            if (device == null || !CanPlace(device)) return;
            bool on = LightIsOn(device) && FollowedMonitors(device).Count > 0;
            // From "all around", which is also how a new lamp starts, a click on a side chooses just this side.
            // A zone is a box that is only filled or emptied
            bool only = (bits & (bits - 1)) != 0 && PlaceMask(device) == ScreenAreas.AllSectors;
            ScreenAreas areas = on && !only ? CurrentAreas(device) : ScreenAreas.None;
            int mask = areas.Mask(monitor.ScreenKey);
            int next = (mask & bits) == bits ? mask & ~bits : mask | bits;
            for (int i = 0; i < ScreenAreas.Sectors; i++)
                areas = areas.With(monitor.ScreenKey, i, (next & 1 << i) != 0);
            if (areas.Union == 0)
                SwitchLight(device, false);
            else
            {
                lastMonitors.Remove(device.GetDeviceID());
                SetAreas(device, areas, true);
            }
            RefreshLights();
        }

        /// <summary>A strip or controller runs around this monitor too, or no longer.</summary>
        internal void ToggleMonitor(CDevice device, AmbiMonitor monitor)
        {
            if (device == null) return;
            List<AmbiMonitor> monitors = MonitorsOf(device);
            if (!monitors.Remove(monitor)) monitors.Add(monitor);
            if (monitors.Count == 0)
                SwitchLight(device, false);
            else
            {
                lastMonitors.Remove(device.GetDeviceID());
                AssignMonitors(device, monitors);
            }
            RefreshLights();
        }

        /// <summary>
        /// The Light page: on top the map, below it on the left the lamps, on the right the settings for all lamps
        /// and for the selected one. Returns the place of the list.
        /// </summary>
        private Rectangle LayoutLightPage(Size area)
        {
            int left = Px(14), gap = Px(20), y = Px(10);
            lblLightTitle.Location = new Point(left - Px(3), y);
            bool several = GetMonitors().Count > 1;
            lnkNumbers.Visible = lnkArrange.Visible = several;
            int linkTop = y + (lblLightTitle.Height - lnkArrange.Height) / 2;
            lnkArrange.Location = new Point(area.Width - left - lnkArrange.Width, linkTop);
            lnkNumbers.Location = new Point(lnkArrange.Left - Px(16) - lnkNumbers.Width, linkTop);
            y = lblLightTitle.Bottom + Px(6);

            int right = Math.Min(Px(420), Math.Max(Px(330), (area.Width - 2 * left) * 42 / 100));
            int listWidth = Math.Max(Px(260), area.Width - 2 * left - gap - right), x = left + listWidth + gap;
            // The settings need their height; the map takes the rest up to a size that shows enough
            int lamp = LampHeight(), common = LayoutLight(right), hint = Px(44);
            int mapHeight = Math.Max(Px(150), Math.Min(Px(380), area.Height - y - hint - Px(6) - Math.Max(common + lamp, Px(230))));
            map.SetBounds(left, y, area.Width - 2 * left, mapHeight);
            lblMapHint.SetBounds(left - Px(3), map.Bottom, map.Width, hint);
            y = lblMapHint.Bottom + Px(6);

            ShowListTitle();
            lblLamps.Location = new Point(left - Px(3), y + Px(2));
            pnlLight.SetBounds(x, y, right, common);
            pnlLamp.SetBounds(x, y + common, right, lamp);
            LayoutLamp(right);
            int top = lblLamps.Bottom + Px(4);
            return new Rectangle(left - Px(6), top, listWidth + Px(6), Math.Max(0, area.Height - top));
        }
    }
}
