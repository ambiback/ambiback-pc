using System;
using System.Collections.Generic;
using System.Windows.Forms;
using AmbiBack.PhilipsHue;

namespace AmbiBack
{
    /// <summary>
    /// Devices that were not in the list before: asks once which monitor they follow. The question waits until
    /// the search is quiet and the user is in this window, so it never covers a game or appears from the tray.
    /// </summary>
    public partial class frmMain
    {
        private readonly List<CDevice> newDevices = new List<CDevice>();
        private readonly HashSet<CDevice> addedByHand = new HashSet<CDevice>();
        private Timer newDevicesTimer;

        /// <summary>Hue has its own assistant after connecting the bridge; a phone films the TV itself.</summary>
        private static bool AskForMonitor(CDevice device)
        {
            return !(device is CDevicePhilipsHueLight) && !(device is CDeviceHueEntertainment)
                && device.GetDeviceType() != DeviceType.AmbiBack_Cam_Phone_Controller;
        }

        private static bool HasCamera(CDevice device)
        {
            DeviceType type = device.GetDeviceType();
            return type >= DeviceType.AmbiBack_Cam_wr_Controller && type <= DeviceType.AmbiBack_Cam_5tx_Controller;
        }

        private void NewDeviceFound(CDevice device, bool byHand)
        {
            if (CGlobals.appIsStopping || !AskForMonitor(device) || newDevices.Contains(device)) return;
            newDevices.Add(device);
            if (byHand) addedByHand.Add(device);
            if (newDevicesTimer == null)
            {
                newDevicesTimer = new Timer();
                newDevicesTimer.Tick += (s, e) =>
                {
                    // Another dialog or program is in front, or the user is in the middle of a click
                    if (ActiveForm == this && WindowState != FormWindowState.Minimized && MouseButtons == MouseButtons.None) AskForNewDevices();
                };
                Disposed += (s, e) => newDevicesTimer.Dispose();
            }
            newDevicesTimer.Stop();   // counts from the last one found
            newDevicesTimer.Interval = byHand ? 200 : 2000;
            newDevicesTimer.Start();
        }

        private void AskForNewDevices()
        {
            newDevicesTimer.Stop();
            if (CGlobals.appIsStopping) return;
            using (frmNewDevices form = NewDevicesForm())
                if (form != null && form.ShowDialog(this) == DialogResult.OK)
                    ApplyNewDevices(form);
        }

        /// <summary>The question for the devices found so far, null when nothing is left to ask.</summary>
        private frmNewDevices NewDevicesForm()
        {
            List<CDevice> devices = newDevices.FindAll(d => LVDevices.Items.ContainsKey(d.GetDeviceID()) && MonitorsOf(d).Count == 0);
            var byHand = new HashSet<CDevice>(addedByHand);
            newDevices.Clear();
            addedByHand.Clear();
            List<List<AmbiMonitor>> choices = MonitorChoices();
            if (devices.Count == 0 || choices.Count == 0) return null;
            int selected = Math.Max(0, choices.FindIndex(c => c.Count == 1 && c[0] == selectedAmbiScreen));
            // A search also finds lamps of other rooms, so only a single one gets a monitor suggested
            return new frmNewDevices(devices, choices, CanPlace,
                d => byHand.Contains(d) || devices.Count == 1 && !HasCamera(d) ? selected : -1, ILDevicesSmall);
        }

        private void ApplyNewDevices(frmNewDevices form)
        {
            var assigned = new List<CDevice>();
            foreach (frmNewDevices.Row row in form.Rows)
            {
                List<AmbiMonitor> monitors = form.Chosen(row);
                if (monitors == null || !LVDevices.Items.ContainsKey(row.Device.GetDeviceID())) continue;
                AssignMonitors(row.Device, monitors);
                if (row.Place != null) SetPlace(row.Device, PlaceMasks[row.Place.SelectedIndex]);
                assigned.Add(row.Device);
            }
            RefreshSystemPage();
            if (assigned.Count != 1) return;
            // One device: selected; a strip opens its page, the layout is the next step
            SelectDevice(assigned[0]);
            if (!CanPlace(assigned[0])) ShowSystem(FamilyOf(assigned[0]));
        }
    }
}
