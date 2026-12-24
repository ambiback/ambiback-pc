using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using AmbiBack.PhilipsHue;

namespace AmbiBack
{
    /// <summary>
    /// Which monitors a device follows: one, or several joined to one picture (<see cref="ScreenSpan"/>). A lamp
    /// with one color can also follow single areas of each monitor (<see cref="CDevice.Areas"/>); then it is
    /// assigned to exactly these monitors. Single Hue lights stream through the PC group, which is
    /// assigned to all monitors its lights need.
    /// </summary>
    public partial class frmMain
    {
        #region Choices and names
        internal List<AmbiMonitor> MonitorsOf(CDevice device)
        {
            return device == null ? new List<AmbiMonitor>() : GetMonitors().FindAll(m => m.GetDevices().Contains(device));
        }

        private List<AmbiMonitor> MonitorsOf(ScreenAreas areas)
        {
            return GetMonitors().FindAll(m => areas.Keys.Contains(m.ScreenKey));
        }

        /// <summary>The monitors a light follows; for a single Hue light those of its areas or of the PC group.</summary>
        private List<AmbiMonitor> FollowedMonitors(CDevice device)
        {
            if (!(device is CDevicePhilipsHueLight lamp)) return MonitorsOf(device);
            List<AmbiMonitor> group = MonitorsOf(HuePcGroup.FindDevice());
            List<AmbiMonitor> own = MonitorsOf(lamp.Areas);
            return own.Count > 0 && group.Count > 0 ? own : group;
        }

        /// <summary>Each monitor, then the combinations: all of them with up to three monitors, otherwise pairs and all.</summary>
        internal List<List<AmbiMonitor>> MonitorChoices()
        {
            List<AmbiMonitor> monitors = GetMonitors();
            int n = monitors.Count;
            var choices = new List<List<AmbiMonitor>>();
            for (int size = 1; size <= n; size++)
                if (size <= 2 || size == n)
                    for (int bits = 1; bits < 1 << Math.Min(n, 16); bits++)
                    {
                        List<AmbiMonitor> choice = monitors.Where((m, i) => i < 16 && (bits & 1 << i) != 0).ToList();
                        if (choice.Count == size) choices.Add(choice);
                    }
            return choices;
        }

        /// <summary>"Monitor 1", "Monitor 1 + 2".</summary>
        internal static string MonitorText(List<AmbiMonitor> monitors)
        {
            string word = L.F("mon_title", "").Trim() + " ";
            return string.Join(" + ", monitors.Select((m, i) => i > 0 && m.Title.StartsWith(word) ? m.Title.Substring(word.Length) : m.Title));
        }
        #endregion

        #region Assigning
        private static bool Runs(List<AmbiMonitor> monitors)
        {
            return monitors.Exists(m => m.MonitorEnabled && m.AmbiBackRunning);
        }

        /// <summary>Links a device to exactly these monitors; it runs as long as one of them does.</summary>
        private void SetMonitors(CDevice device, List<AmbiMonitor> monitors)
        {
            List<AmbiMonitor> before = MonitorsOf(device);
            foreach (AmbiMonitor mon in monitors.Except(before)) mon.AddDevice(device);
            foreach (AmbiMonitor mon in before.Except(monitors)) mon.RemoveDevice(device);
            if (Runs(monitors) && !Runs(before)) device.StartThread();
            if (Runs(before) && !Runs(monitors)) device.AbortThread();
            foreach (ListViewItem item in LVDevices.Items)
                if (item.Tag == device && selectedAmbiScreen != null && item.Checked != monitors.Contains(selectedAmbiScreen))
                    item.Checked = monitors.Contains(selectedAmbiScreen);
        }

        /// <summary>Assigns a device to one or several monitors, or to none with an empty list.</summary>
        internal void AssignMonitors(CDevice device, List<AmbiMonitor> monitors)
        {
            if (device is CDevicePhilipsHueLight lamp)
                AssignHueLight(lamp, monitors);
            else
            {
                if (device is CDeviceHueEntertainment area && area.PcGroup && monitors.Count > 0)
                    foreach (CDevicePhilipsHueLight member in HuePcGroup.Members()) member.Areas = ScreenAreas.None;
                // Chosen areas stay while they fit, also when a lamp is only switched off
                else if (monitors.Count > 0 && !device.Areas.IsEmpty && !monitors.Select(m => m.ScreenKey).OrderBy(k => k).SequenceEqual(device.Areas.Keys))
                    // A place such as "left" moves along to the other monitors
                    device.Areas = PlaceMask(device) is int mask && mask != 0 ? ScreenAreas.OnEach(monitors.Select(m => m.ScreenKey), mask) : ScreenAreas.None;
                SetMonitors(device, monitors);
            }
            ShowAreas();
            UpdateDeviceSummary();
        }

        private void AssignHueLight(CDevicePhilipsHueLight lamp, List<AmbiMonitor> monitors)
        {
            if (monitors.Count > 0)
            {
                FixGroupAreas(MonitorsOf(HuePcGroup.FindDevice()));
                // The same places on each monitor. On the joined picture a lamp at the right would only follow the right monitor
                lamp.Areas = ScreenAreas.OnEach(monitors.Select(m => m.ScreenKey), PlaceMask(lamp) ?? ScreenAreas.ToMask(lamp.ScreenSectors));
            }
            ListViewItem item = ListItemOf(lamp);   // its checkbox is the membership in the PC group
            if (item != null) item.Checked = monitors.Count > 0;
            if (monitors.Count > 0) UpdateHueGroup();
        }

        /// <summary>For the assistant: the group follows these monitors; lights with their own areas keep them.</summary>
        internal void AssignHueGroup(CDevice group, List<AmbiMonitor> monitors)
        {
            if (HuePcGroup.Members().TrueForAll(m => m.Areas.IsEmpty))
                AssignMonitors(group, monitors);
            else
            {
                FixGroupAreas(monitors);
                UpdateHueGroup();
                ShowAreas();
                UpdateDeviceSummary();
            }
        }

        /// <summary>Lights without own areas get those they have now, so they stay when the monitors of the group change.</summary>
        private static void FixGroupAreas(List<AmbiMonitor> monitors)
        {
            if (monitors.Count == 0) return;
            foreach (CDevicePhilipsHueLight member in HuePcGroup.Members())
                if (member.Areas.IsEmpty) member.Areas = UsualAreas(member, monitors);
        }

        /// <summary>The PC group follows all monitors its lights need.</summary>
        private void UpdateHueGroup()
        {
            CDeviceHueEntertainment group = HuePcGroup.FindDevice();
            if (group == null) return;   // created soon, see HueGroupAdded
            List<CDevicePhilipsHueLight> members = HuePcGroup.Members();
            var keys = new HashSet<int>(members.SelectMany(m => m.Areas.Keys));
            List<AmbiMonitor> monitors = GetMonitors().FindAll(m => keys.Contains(m.ScreenKey));
            if (monitors.Count == 0) return;
            // All as usual on one monitor: back to the plain setting, which also follows a later change of the group
            if (monitors.Count == 1 && members.TrueForAll(m => m.Areas.IsEmpty || m.Areas.ToString() == UsualAreas(m, monitors).ToString()))
                foreach (CDevicePhilipsHueLight member in members) member.Areas = ScreenAreas.None;
            SetMonitors(group, monitors);
        }

        /// <summary>A light with its own areas joined or left: the group needs other monitors now.</summary>
        private void HueMembersChanged()
        {
            if (HuePcGroup.Members().TrueForAll(m => m.Areas.IsEmpty)) return;
            List<AmbiMonitor> monitors = MonitorsOf(HuePcGroup.FindDevice());
            if (monitors.Count == 0) return;
            FixGroupAreas(monitors);
            UpdateHueGroup();
        }

        /// <summary>The group was created after monitors were chosen for its first lights.</summary>
        private void HueGroupAdded()
        {
            if (!CGlobals.appIsStarting && MonitorsOf(HuePcGroup.FindDevice()).Count == 0) UpdateHueGroup();
        }
        #endregion

        #region Screen areas on the monitor cards
        /// <summary>The areas of a lamp without its own choice: a Hue light its sectors, any other the whole edge.</summary>
        private static ScreenAreas UsualAreas(CDevice device, List<AmbiMonitor> monitors)
        {
            int mask = device is CDevicePhilipsHueLight lamp ? ScreenAreas.ToMask(lamp.ScreenSectors) : ScreenAreas.AllSectors;
            return monitors.Count == 0 ? ScreenAreas.None : ScreenAreas.FromJoined(mask, AmbiMonitor.FrameOf(monitors).Parts);
        }

        private ScreenAreas CurrentAreas(CDevice device)
        {
            if (!device.Areas.IsEmpty) return device.Areas;
            List<AmbiMonitor> monitors = FollowedMonitors(device);
            if (monitors.Count == 0 && device is CDevicePhilipsHueLight && selectedAmbiScreen != null)
                monitors.Add(selectedAmbiScreen);
            return UsualAreas(device, monitors);
        }

        private bool HasAreas(CDevice device)
        {
            return advancedMode && CanPlace(device);
        }

        /// <summary>Lamps with one color follow a place at the edge of the screen; strips have their layout.</summary>
        private static bool CanPlace(CDevice device)
        {
            return device is CDevicePhilipsHueLight || device is CDeviceLedStrip strip && strip.OneColor;
        }

        /// <summary>The areas of a lamp when they are the same on each of its monitors, otherwise null.</summary>
        private static int? PlaceMask(CDevice device)
        {
            if (device.Areas.IsEmpty)
                return device is CDevicePhilipsHueLight lamp ? ScreenAreas.ToMask(lamp.ScreenSectors) : ScreenAreas.AllSectors;
            List<int> masks = device.Areas.Keys.Select(k => device.Areas.Mask(k)).Distinct().ToList();
            return masks.Count == 1 ? masks[0] : (int?)null;
        }

        /// <summary>Puts a lamp at a place, on each of its monitors.</summary>
        private void SetPlace(CDevice device, int mask)
        {
            if (device is CDevicePhilipsHueLight lamp)
            {
                lamp.ScreenSectors = ScreenAreas.ToSectors(mask);
                if (!lamp.Areas.IsEmpty)
                {
                    lamp.Areas = ScreenAreas.OnEach(lamp.Areas.Keys, mask);
                    if (lamp.InGroup) UpdateHueGroup();
                }
            }
            else
            {
                List<AmbiMonitor> monitors = MonitorsOf(device);
                if (monitors.Count == 0) return;
                device.Areas = mask == ScreenAreas.AllSectors ? ScreenAreas.None : ScreenAreas.OnEach(monitors.Select(m => m.ScreenKey), mask);
            }
            ShowAreas();
            RefreshSystemPage();
            UpdateDeviceSummary();
        }

        /// <summary>Light page: the monitor cards mark the places of the selected lamp in the selection color.</summary>
        private void MarkSelectedLamp()
        {
            CDevice device = SelectedDevice;
            ScreenAreas areas = device != null && LightIsOn(device) && FollowedMonitors(device).Count > 0 ? CurrentAreas(device) : ScreenAreas.None;
            foreach (AmbiMonitor mon in GetMonitors()) mon.MarkedAreas = areas.Mask(mon.ScreenKey);
            ShowMapFor(device);
        }

        /// <summary>Expert, page of a system: every monitor card shows which of its areas the selected lamp follows.</summary>
        internal void ShowAreas()
        {
            CDevice device = SelectedDevice;
            ScreenAreas areas = HasAreas(device) ? CurrentAreas(device) : null;
            foreach (AmbiMonitor mon in GetMonitors())
                mon.ShowAreas(areas?.Mask(mon.ScreenKey));
        }

        /// <summary>A click on an area. The lamp is assigned to the monitors with at least one area.</summary>
        internal void SetArea(AmbiMonitor monitor, int sector, bool on)
        {
            CDevice device = SelectedDevice;
            if (!HasAreas(device)) return;
            SetAreas(device, CurrentAreas(device).With(monitor.ScreenKey, sector, on), false);
        }

        /// <summary>Gives a lamp its own areas. With assign, a Hue light that is off is switched on.</summary>
        private void SetAreas(CDevice device, ScreenAreas areas, bool assign)
        {
            if (device is CDevicePhilipsHueLight lamp)
            {
                List<AmbiMonitor> group = MonitorsOf(HuePcGroup.FindDevice());
                assign &= !lamp.InGroup || group.Count == 0;
                bool plain = !assign && lamp.Areas.IsEmpty && group.Count <= 1 && areas.Keys.Count == 1 && (group.Count == 0 || areas.Keys.Contains(group[0].ScreenKey));
                if (areas.Keys.Count == 1) lamp.ScreenSectors = ScreenAreas.ToSectors(areas.Union);
                if (!plain)
                {
                    FixGroupAreas(group);
                    lamp.Areas = areas;
                    if (assign && ListItemOf(lamp) is ListViewItem item) item.Checked = true;   // the membership in the PC group
                    if (lamp.InGroup && (assign || group.Count > 0)) UpdateHueGroup();
                }
            }
            else
            {
                List<AmbiMonitor> monitors = MonitorsOf(areas);
                device.Areas = areas.ToString() == UsualAreas(device, monitors).ToString() ? ScreenAreas.None : areas;
                SetMonitors(device, monitors);
            }
            ShowAreas();
            RefreshSystemPage();
            UpdateDeviceSummary();
        }
        #endregion
    }
}
