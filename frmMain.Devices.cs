using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>
    /// Device commands in one place, used by the toolbar, the Devices menu, the context menu of the device list
    /// and the card on the Device tab: add a device of a type, settings, monitor, web interface, address,
    /// rename, delete and the actions of each type (Nanoleaf pairing, layout from the LED count, Wi-Fi setup).
    /// </summary>
    public partial class frmMain
    {
        /// <summary>A family of devices: how one is added and how the list shows it.</summary>
        private class DeviceFamily
        {
            public DeviceType AddType;
            public string Title;
            public string ImageKey;
            public Func<CDevice, bool> Contains;
        }

        private DeviceFamily[] families;
        private readonly List<ToolStripItem> contextItems = new List<ToolStripItem>();

        // Device tab: type, details and the actions of the selected device
        private Panel pnlDeviceCard;
        private Label lblCardTitle, lblCardInfo;
        private FlowLayoutPanel flCardActions;
        private int cardQuery;   // counts the state queries, so an old answer never fills the card of another device

        private DeviceFamily[] Families
        {
            get
            {
                if (families == null)
                    families = new[]
                    {
                        Family(DeviceType.AmbiBackController, null, "ambiback", d => d is CDeviceAmbiBack),
                        Family(DeviceType.PhilipsHueColorLight, "Philips Hue", "PhilipsHueColorLight",
                            d => d is CDevicePhilipsHueLight || d is CDeviceHueEntertainment),
                        Family(DeviceType.WledDdp, null, "wled", d => d is CDeviceWled),
                        Family(DeviceType.GoveeLan, null, "govee", d => d is CDeviceGovee),
                        Family(DeviceType.OpenRgb, null, "openrgb", d => d is CDeviceOpenRgb),
                        Family(DeviceType.Nanoleaf, null, "nanoleaf", d => d is CDeviceNanoleaf),
                        Family(DeviceType.Lifx, null, "lifx", d => d is CDeviceLifx),
                    };
                return families;
            }
        }

        private static DeviceFamily Family(DeviceType type, string title, string imageKey, Func<CDevice, bool> contains)
        {
            return new DeviceFamily
            {
                AddType = type,
                Title = title ?? CGlobals.DEVICETYPESDISPLAYNAME[(int)type],
                ImageKey = imageKey,
                Contains = contains,
            };
        }

        #region Type symbols
        /// <summary>Symbols for the light types that have no picture in the image lists: letter on the type's color.</summary>
        private void AddTypeImages()
        {
            var badges = new[]
            {
                Tuple.Create("wled", "W", Color.FromArgb(0xE6, 0x7E, 0x22)),
                Tuple.Create("govee", "G", Color.FromArgb(0x16, 0xA0, 0x85)),
                Tuple.Create("openrgb", "O", Color.FromArgb(0x8E, 0x44, 0xAD)),
                Tuple.Create("nanoleaf", "N", Color.FromArgb(0x27, 0xAE, 0x60)),
                Tuple.Create("lifx", "L", Color.FromArgb(0x29, 0x80, 0xB9)),
            };
            foreach (ImageList list in new[] { ILDevicesSmall, ILDevicesLarge })
                foreach (var b in badges)
                    if (!list.Images.ContainsKey(b.Item1))
                        list.Images.Add(b.Item1, TypeBadge(list.ImageSize, b.Item2, b.Item3));
        }

        private static Bitmap TypeBadge(Size size, string letter, Color color)
        {
            var bmp = new Bitmap(size.Width, size.Height);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                int inset = Math.Max(1, size.Width / 16);
                var r = new Rectangle(inset, inset, size.Width - 2 * inset - 1, size.Height - 2 * inset - 1);
                int radius = Math.Max(2, r.Width / 4);
                using (var path = new GraphicsPath())
                {
                    path.AddArc(r.X, r.Y, radius * 2, radius * 2, 180, 90);
                    path.AddArc(r.Right - radius * 2, r.Y, radius * 2, radius * 2, 270, 90);
                    path.AddArc(r.Right - radius * 2, r.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
                    path.AddArc(r.X, r.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
                    path.CloseFigure();
                    using (var fill = new SolidBrush(color))
                        g.FillPath(fill, path);
                }
                using (var font = new Font("Segoe UI Semibold", Math.Max(5f, size.Height * 0.42f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(letter, font, Brushes.White, new RectangleF(r.X, r.Y + 0.5f, r.Width + 1, r.Height + 1), format);
            }
            return bmp;
        }

        private Image FamilyImage(DeviceFamily f)
        {
            return ILDevicesSmall.Images.ContainsKey(f.ImageKey) ? ILDevicesSmall.Images[f.ImageKey] : null;
        }
        #endregion

        #region Adding devices
        /// <summary>One entry per type, then the address dialog that detects the type itself.</summary>
        private List<ToolStripItem> BuildAddItems()
        {
            var items = new List<ToolStripItem>();
            foreach (DeviceFamily f in Families)
            {
                var family = f;
                items.Add(new ToolStripMenuItem(AddText(family), FamilyImage(family), (s, e) => AddDeviceOfType(family.AddType)));
            }
            items.Add(new ToolStripSeparator());
            items.Add(new ToolStripMenuItem(L.T("add_by_address"), null, (s, e) => AddDeviceOfType(null)));
            return items;
        }

        private string AddText(DeviceFamily f)
        {
            return f.AddType == DeviceType.PhilipsHueColorLight ? L.T("add_hue") : L.F("add_of_type", FamilyTitle(f));
        }

        /// <summary>Hue: the bridge dialog; every other type: the address dialog with that type chosen.</summary>
        internal void AddDeviceOfType(DeviceType? type)
        {
            if (type == DeviceType.PhilipsHueColorLight)
            {
                connectHueBridgeToolStripMenuItem_Click(this, EventArgs.Empty);
                return;
            }
            try
            {
                using (var form = new frmAddDevice
                {
                    m_ParentForm = this,
                    PresetType = type,
                    PresetName = type.HasValue ? FamilyTitle(Array.Find(Families, f => f.AddType == type)) : null,
                })
                    form.ShowDialog(this);
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }
        }
        #endregion

        #region Commands for one device
        private CDevice SelectedDevice
        {
            get { return LVDevices.SelectedItems.Count > 0 ? LVDevices.SelectedItems[0].Tag as CDevice : null; }
        }

        private void SelectDevice(CDevice device)
        {
            EnsureDeviceList();
            foreach (ListViewItem item in LVDevices.Items)
            {
                if (item.Tag != device) continue;
                if (!item.Selected) item.Selected = true;
                item.Focused = true;
                item.EnsureVisible();
                return;
            }
        }

        /// <summary>
        /// Settings of a device: the AmbiBack window, the Hue bridge dialog (lights and areas), the Device tab
        /// for the network lights.
        /// </summary>
        internal void OpenDeviceSettings(CDevice device)
        {
            if (device == null) return;
            SelectDevice(device);
            if (device is CDevicePhilipsHueLight || device is CDeviceHueEntertainment)
                connectHueBridgeToolStripMenuItem_Click(this, EventArgs.Empty);
            else if (device is CDeviceLedStrip)
            {
                ShowSystem(FamilyOf(device));
                tcMain.SelectedTab = tabAdvanced;
            }
            else
                viewDetailsToolStripMenuItem_Click(this, EventArgs.Empty);
        }

        /// <summary>Address of the device's own web page: AmbiBack controllers and WLED.</summary>
        private static string WebUrl(CDevice device)
        {
            if (device is CDeviceAmbiBack ambiBack && ambiBack.GetIPAddress() != null && !string.IsNullOrEmpty(ambiBack.HttpHost))
                return "http://" + ambiBack.HttpHost + "/";
            if (device is CDeviceWled && device.GetIPAddress() != null)
                return "http://" + device.GetIPAddress() + "/";
            return null;
        }

        private static string Address(CDevice device)
        {
            IPAddress ip = device.GetIPAddress();
            return ip != null && !IPAddress.Any.Equals(ip) && !IPAddress.None.Equals(ip) ? ip.ToString() : null;
        }

        private void OpenWeb(CDevice device)
        {
            string url = WebUrl(device);
            if (url != null) OpenUrl(url);
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { CGlobals.DebugOutput(ex); }
        }

        private void RenameDevice(CDevice device)
        {
            SelectDevice(device);
            if (!txtDeviceName.Enabled) return;
            ShowSystem(FamilyOf(device));
            tcMain.SelectedTab = tabAdvanced;
            txtDeviceName.Focus();
            txtDeviceName.SelectAll();
        }

        private void DeleteDevice(CDevice device)
        {
            SelectDevice(device);
            btnDelete_Click(this, EventArgs.Empty);
        }

        /// <summary>A device streams for one monitor: assign it there, or take it from every monitor.</summary>
        private void AssignMonitor(CDevice device, AmbiMonitor monitor)
        {
            if (monitor != null)
                AssignDeviceToMonitor(device, monitor);
            else
            {
                DetachDeviceFromMonitors(device);
                foreach (ListViewItem item in LVDevices.Items)
                    if (item.Tag == device && item.Checked)
                        item.Checked = false;
            }
            UpdateDeviceSummary();
        }

        /// <summary>LED strips that know their LED count: spread the LEDs over the screen edges again.</summary>
        private static bool CanSuggestLayout(CDevice device)
        {
            return device is CDeviceLedStrip strip && strip.UsesStripLayout && strip.ReceiverLedCount > 0;
        }

        private void SuggestLayout(CDevice device)
        {
            var strip = device as CDeviceLedStrip;
            if (strip == null || strip.ReceiverLedCount <= 0) return;
            strip.SuggestLayout(strip.ReceiverLedCount);
            selectedAmbiScreen?.SetSelectedDevice(strip);
            CGlobals.mainConfig.SaveConfiguration();
            ShowDeviceCard(currentSelectedDevice);
        }

        /// <summary>A Nanoleaf that lost its token (reset, new firmware): pair again and read the panels.</summary>
        private void PairNanoleafAgain(CDeviceNanoleaf device)
        {
            IPAddress ip = device.GetIPAddress();
            if (ip == null)
            {
                MessageBox.Show(this, L.F("add_err_nanoleaf", device.GetDeviceName()), L.T("add_err_nanoleaf_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show(this, L.F("add_nanoleaf_pair", ip), L.T("add_nanoleaf_title"), MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
                return;
            try
            {
                while (true)
                {
                    Cursor = Cursors.WaitCursor;
                    string token = CDeviceNanoleaf.Pair(ip);
                    CDeviceNanoleaf.NanoleafInfo info = token != null ? CDeviceNanoleaf.QueryInfo(ip, token) : null;
                    Cursor = Cursors.Default;
                    if (info != null)
                    {
                        bool streaming = IsStreaming(device);
                        if (streaming) device.AbortThread();
                        device.AuthToken = token;
                        device.Model = info.Model;
                        device.Panels = info.Panels;
                        device.GlobalOrientation = info.Orientation;
                        device.ReceiverLedCount = info.Panels.Count;
                        device.ReceiverInfo = (info.Model + (string.IsNullOrEmpty(info.Firmware) ? "" : ", " + info.Firmware)).Trim();
                        if (streaming) device.StartThread();
                        CGlobals.mainConfig.SaveConfiguration();
                        ShowDeviceCard(currentSelectedDevice);
                        MessageBox.Show(this, L.F("dev_paired", device.GetDeviceName()), L.T("add_nanoleaf_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    if (MessageBox.Show(this, L.F("add_nanoleaf_retry", ip), L.T("add_nanoleaf_title"), MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry)
                        return;
                }
            }
            catch (System.IO.IOException)
            {
                MessageBox.Show(this, L.F("add_err_nanoleaf", ip), L.T("add_err_nanoleaf_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private bool IsStreaming(CDevice device)
        {
            foreach (AmbiMonitor mon in GetMonitors())
                if (mon.MonitorEnabled && mon.AmbiBackRunning && mon.GetDevices().Contains(device))
                    return true;
            return false;
        }

        /// <summary>A command of one device type, shown in the menus and as a button on the Device tab.</summary>
        private class TypeAction
        {
            public string Text;
            public char Glyph;
            public Action Run;
        }

        /// <summary>What only this type can do; the general commands (settings, monitor, rename …) come on top.</summary>
        private List<TypeAction> TypeActions(CDevice device)
        {
            var list = new List<TypeAction>();
            if (WebUrl(device) != null)
                list.Add(new TypeAction { Text = L.T("dev_web"), Glyph = Theme.Glyphs.Globe, Run = () => OpenWeb(device) });
            if (device is CDeviceAmbiBack && device.IsSerial())
                list.Add(new TypeAction { Text = L.T("ctx_wifi"), Glyph = Theme.Glyphs.Settings, Run = () => { SelectDevice(device); connectWifiToolStripMenuItem_Click(this, EventArgs.Empty); } });
            if (device is CDeviceNanoleaf nanoleaf)
                list.Add(new TypeAction { Text = L.T("dev_pair_again"), Glyph = Theme.Glyphs.Add, Run = () => PairNanoleafAgain(nanoleaf) });
            if (CanSuggestLayout(device))
                list.Add(new TypeAction { Text = L.T("dev_layout"), Glyph = Theme.Glyphs.View, Run = () => SuggestLayout(device) });
            return list;
        }

        /// <summary>Menu entries for one device: settings, the type's commands, monitor, address, rename, delete.</summary>
        private List<ToolStripItem> BuildDeviceItems(CDevice device)
        {
            var items = new List<ToolStripItem>();
            var settings = new ToolStripMenuItem(L.T("dev_settings"), Glyph(Theme.Glyphs.Settings), (s, e) => OpenDeviceSettings(device))
            {
                ShortcutKeyDisplayString = L.T("key_enter"),
            };
            settings.Font = new Font(settings.Font, FontStyle.Bold);   // what a double click does
            items.Add(settings);
            foreach (TypeAction a in TypeActions(device))
            {
                var action = a;
                items.Add(new ToolStripMenuItem(action.Text, Glyph(action.Glyph), (s, e) => action.Run()));
            }

            // Single Hue lights stream through the PC group (checkbox in the list), not through a monitor
            var monitors = GetMonitors();
            if (!(device is CDevicePhilipsHueLight) && monitors.Count > 0)
            {
                var monitorMenu = new ToolStripMenuItem(L.T("dev_monitor"));
                monitorMenu.DropDown.Renderer = new FlatToolStripRenderer();
                bool any = false;
                foreach (AmbiMonitor mon in monitors)
                {
                    var m = mon;
                    bool on = m.GetDevices().Contains(device);
                    any |= on;
                    monitorMenu.DropDownItems.Add(new ToolStripMenuItem(m.Title, null, (s, e) => AssignMonitor(device, m)) { Checked = on });
                }
                monitorMenu.DropDownItems.Add(new ToolStripSeparator());
                monitorMenu.DropDownItems.Add(new ToolStripMenuItem(L.T("dev_monitor_none"), null, (s, e) => AssignMonitor(device, null)) { Checked = !any });
                items.Add(new ToolStripSeparator());
                items.Add(monitorMenu);
            }

            string address = Address(device);
            if (address != null)
                items.Add(new ToolStripMenuItem(L.T("dev_copy_ip"), null, (s, e) =>
                {
                    try { Clipboard.SetText(address); }
                    catch (System.Runtime.InteropServices.ExternalException) { }   // clipboard held by another program
                }));

            items.Add(new ToolStripSeparator());
            items.Add(new ToolStripMenuItem(L.T("dev_rename"), null, (s, e) => RenameDevice(device))
            {
                ShortcutKeyDisplayString = "F2",
                Enabled = device.EditDeviceName,
            });
            var delete = new ToolStripMenuItem(L.T("ctx_delete"), Glyph(Theme.Glyphs.Delete, Theme.Destructive), (s, e) => DeleteDevice(device))
            {
                ShortcutKeyDisplayString = L.T("key_delete"),
                ForeColor = Theme.Destructive,
            };
            items.Add(delete);
            return items;
        }

        private Bitmap Glyph(char glyph, Color? color = null)
        {
            return Theme.Glyph(glyph, color ?? Theme.PrimaryText, Px(16));
        }
        #endregion

        #region Context menu, Devices menu and keys
        private void InitDeviceMenus()
        {
            // Context menu of the list: built when it opens, for the device under the mouse or the empty list
            contextMenuDevices.Items.Clear();
            contextMenuDevices.Opening += ContextMenuDevices_Opening;
            contextMenuDevices.Items.Add(new ToolStripMenuItem("-"));   // not empty, so that Opening is raised

            // Devices menu: built when it opens
            devicesToolStripMenuItem.DropDownItems.Clear();
            devicesToolStripMenuItem.DropDownItems.Add(new ToolStripMenuItem("-"));
            devicesToolStripMenuItem.DropDownOpening += (s, e) => FillDevicesMenu();

            // Hue moved to Devices ▸ Philips Hue and to Add Device
            connectHueBridgeToolStripMenuItem.Visible = false;

            LVDevices.DoubleClick -= LVDevices_DoubleClick;
            LVDevices.DoubleClick += (s, e) => OpenDeviceSettings(SelectedDevice);
        }

        private void ContextMenuDevices_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Opened with the mouse: the device under it; with the keyboard: the selected one
            ListView list = currentSystem != null ? lvSystem : lvLights.Visible ? lvLights : LVDevices;
            Point pt = list.PointToClient(Cursor.Position);
            CDevice device = SelectedDevice;
            if (list.ClientRectangle.Contains(pt))
            {
                ListViewItem hit = list.GetItemAt(pt.X, pt.Y);
                if (hit != null && !hit.Selected)
                    hit.Selected = true;
                device = hit?.Tag as CDevice;
            }

            foreach (ToolStripItem old in contextItems)
                old.Dispose();
            contextItems.Clear();
            contextMenuDevices.Items.Clear();

            if (device != null)
            {
                var header = new ToolStripMenuItem(device.GetDeviceName(), ILDevicesSmall.Images[CGlobals.GetImageKey(device.GetDeviceType())]) { Enabled = false };
                contextItems.Add(header);
                contextItems.Add(new ToolStripSeparator());
                contextItems.AddRange(BuildDeviceItems(device));
            }
            else
            {
                contextItems.Add(new ToolStripMenuItem(L.T("tb_find"), Glyph(Theme.Glyphs.Search), btnEnumDevices_Click) { ShortcutKeyDisplayString = "F5" });
                var add = new ToolStripMenuItem(L.T("tb_add_device"), Glyph(Theme.Glyphs.Add));
                add.DropDown.Renderer = new FlatToolStripRenderer();
                add.DropDownItems.AddRange(BuildAddItems().ToArray());
                contextItems.Add(add);
                contextItems.Add(new ToolStripSeparator());
                contextItems.Add(new ToolStripMenuItem(L.T("m_cleanup"), Glyph(Theme.Glyphs.Broom), btnCleanup_Click));
            }
            contextMenuDevices.Items.AddRange(contextItems.ToArray());
            e.Cancel = false;
        }

        /// <summary>
        /// Devices menu: find; a section per type with "Add …" and its devices; the selected device's commands;
        /// remove offline devices.
        /// </summary>
        private void FillDevicesMenu()
        {
            ToolStripItemCollection items = devicesToolStripMenuItem.DropDownItems;
            var old = new List<ToolStripItem>();
            foreach (ToolStripItem i in items) old.Add(i);
            items.Clear();
            foreach (ToolStripItem i in old)
                if (i != addDeviceToolStripMenuItem && i != deleteToolStripMenuItem && i != viewDetailsToolStripMenuItem)
                    i.Dispose();

            items.Add(new ToolStripMenuItem(L.T("m_find"), Glyph(Theme.Glyphs.Search), btnEnumDevices_Click) { ShortcutKeyDisplayString = "F5" });
            items.Add(new ToolStripMenuItem(L.T("add_by_address"), Glyph(Theme.Glyphs.Add), (s, e) => AddDeviceOfType(null)));
            items.Add(new ToolStripSeparator());

            var all = CGlobals.mainConfig.Devices.GetDeviceList();
            foreach (DeviceFamily f in Families)
            {
                var family = f;
                var section = new ToolStripMenuItem(family.Title, FamilyImage(family));
                section.DropDown.Renderer = new FlatToolStripRenderer();
                if (family.AddType == DeviceType.PhilipsHueColorLight)
                    section.DropDownItems.Add(new ToolStripMenuItem(L.T("dev_hue_bridge"), Glyph(Theme.Glyphs.Lightbulb), connectHueBridgeToolStripMenuItem_Click));
                else
                    section.DropDownItems.Add(new ToolStripMenuItem(AddText(family), Glyph(Theme.Glyphs.Add), (s, e) => AddDeviceOfType(family.AddType)));

                int count = 0;
                foreach (CDevice d in all)
                {
                    if (!family.Contains(d)) continue;
                    if (count++ == 0) section.DropDownItems.Add(new ToolStripSeparator());
                    var device = d;
                    var entry = new ToolStripMenuItem(device.GetDeviceName(), null, (s, e) => OpenDeviceSettings(device))
                    {
                        Checked = device == SelectedDevice,
                        ShortcutKeyDisplayString = Address(device) ?? "",
                    };
                    section.DropDownItems.Add(entry);
                }
                if (count > 0)
                    section.Text = family.Title + " (" + count + ")";
                items.Add(section);
            }

            CDevice selected = SelectedDevice;
            if (selected != null)
            {
                items.Add(new ToolStripSeparator());
                var current = new ToolStripMenuItem(L.F("dev_selected", selected.GetDeviceName()));
                current.DropDown.Renderer = new FlatToolStripRenderer();
                current.DropDownItems.AddRange(BuildDeviceItems(selected).ToArray());
                items.Add(current);
            }

            items.Add(new ToolStripSeparator());
            items.Add(new ToolStripMenuItem(L.T("m_cleanup"), Glyph(Theme.Glyphs.Broom), btnCleanup_Click));
        }

        /// <summary>F5 finds devices; in the list Enter opens the settings, F2 renames and Del deletes.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5)
            {
                btnEnumDevices_Click(this, EventArgs.Empty);
                return true;
            }
            if ((LVDevices.Focused || lvSystem.Focused || lvLights.Focused) && SelectedDevice != null)
            {
                switch (keyData)
                {
                    case Keys.Enter: OpenDeviceSettings(SelectedDevice); return true;
                    case Keys.F2: RenameDevice(SelectedDevice); return true;
                    case Keys.Delete: DeleteDevice(SelectedDevice); return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        #endregion

        #region Device tab card
        /// <summary>Below the rows of the Device tab: type, details and the type's commands as buttons.</summary>
        private void InitDeviceCard()
        {
            pnlDeviceCard = new Panel { BackColor = Theme.Card, Visible = false };
            lblCardTitle = new Label { AutoSize = true, Font = Theme.CardTitleFont, ForeColor = Theme.PrimaryText };
            lblCardInfo = new Label { AutoSize = true, ForeColor = Theme.SecondaryText };
            flCardActions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Theme.Card };
            pnlDeviceCard.Controls.AddRange(new Control[] { lblCardTitle, lblCardInfo, flCardActions });
            pnlDeviceCard.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Separator))
                    e.Graphics.DrawLine(pen, 0, 0, pnlDeviceCard.Width, 0);
            };
            pnlDeviceCard.Layout += (s, e) => LayoutDeviceCard();
            tabAdvanced.Controls.Add(pnlDeviceCard);
            tabAdvanced.AutoScroll = true;
            tabAdvanced.Resize += (s, e) => PlaceDeviceCard();
        }

        private void PlaceDeviceCard()
        {
            if (pnlDeviceCard == null) return;
            LayoutDeviceTab();
            int left = lblConnectionType.Left, right = cbConnectionType.Right;
            LayoutDeviceCard();
            pnlDeviceCard.SetBounds(left, deviceRowsBottom + Px(10), Math.Max(Px(100), right - left), pnlDeviceCard.Height);
            pnlDeviceCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        }

        private void LayoutDeviceCard()
        {
            int y = Px(10);
            lblCardTitle.Location = new Point(0, y);
            y = lblCardTitle.Bottom + Px(2);
            lblCardInfo.MaximumSize = new Size(Math.Max(Px(100), pnlDeviceCard.Width), 0);
            lblCardInfo.Location = new Point(0, y);
            y = (lblCardInfo.Text.Length > 0 ? lblCardInfo.Bottom : y) + Px(8);
            flCardActions.MaximumSize = new Size(Math.Max(Px(100), pnlDeviceCard.Width), 0);
            flCardActions.Location = new Point(-Px(3), y);
            int h = (flCardActions.Controls.Count > 0 ? flCardActions.Bottom : y) + Px(4);
            if (pnlDeviceCard.Height != h) pnlDeviceCard.Height = h;
        }

        /// <summary>Card for the selected device; called when the selection or the device changes.</summary>
        private void ShowDeviceCard(CDevice device)
        {
            if (pnlDeviceCard == null) return;
            if (device == null)
            {
                pnlDeviceCard.Visible = false;
                return;
            }

            lblCardTitle.Text = CGlobals.DEVICETYPESDISPLAYNAME[(int)device.GetDeviceType()];
            lblCardInfo.Text = CardInfo(device);
            cardQuery++;
            if (device is CDeviceGovee govee)
                QueryGoveeState(govee);

            foreach (Control c in flCardActions.Controls) c.Dispose();
            flCardActions.Controls.Clear();
            // AmbiBack and Hue have their own windows; the network lights are set up on this tab
            if (!(device is CDeviceLedStrip))
                flCardActions.Controls.Add(CardButton(L.T("dev_settings"), Theme.Glyphs.Settings, () => OpenDeviceSettings(device)));
            foreach (TypeAction a in TypeActions(device))
            {
                var action = a;
                flCardActions.Controls.Add(CardButton(action.Text, action.Glyph, action.Run));
            }

            pnlDeviceCard.Visible = true;
            PlaceDeviceCard();
        }

        private string CardInfo(CDevice device)
        {
            var parts = new List<string>();
            if (device is CDeviceAmbiBack ab && advancedMode && !string.IsNullOrEmpty(ab.FirmwareVersion))
                parts.Add(L.F("card_firmware", ab.FirmwareVersion));
            if (device is CDeviceHueEntertainment area)
            {
                parts.Add(L.F("hue_area_channels", area.ChannelCount));
                if (!string.IsNullOrEmpty(area.StreamStatus)) parts.Add(area.StreamStatus);
            }
            if (device is CDevicePhilipsHueLight)
                parts.Add(L.T("card_hue_light"));
            if (device is CDeviceLedStrip strip)
            {
                if (!string.IsNullOrEmpty(strip.ReceiverInfo)) parts.Add(strip.ReceiverInfo);
                if (strip is CDeviceNanoleaf n && n.Panels.Count > 0) parts.Add(L.F("card_panels", n.Panels.Count));
                else if (strip is CDeviceLifx lifx && lifx.IsMultizone) parts.Add(L.F("card_zones", lifx.ZoneCount));
                else if (strip.ReceiverLedCount > 0) parts.Add(L.F("card_leds", strip.ReceiverLedCount));
            }
            if (device.IsSerial())
                parts.Add(L.F("st_usb", device.szSerialPort));
            string address = Address(device);
            if (advancedMode && address != null && !(device is CDevicePhilipsHueLight)) parts.Add(address);
            return string.Join(" · ", parts);
        }

        /// <summary>Govee: asks the lamp in the background and adds its state (on/off, brightness, color) to the card.</summary>
        private void QueryGoveeState(CDeviceGovee govee)
        {
            IPAddress ip = govee.GetIPAddress();
            if (ip == null) return;
            string info = lblCardInfo.Text.Length > 0 ? lblCardInfo.Text + Environment.NewLine : "";
            lblCardInfo.Text = info + L.T("govee_state_wait");
            int query = cardQuery;
            System.Threading.Tasks.Task.Run(() => CDeviceGovee.QueryStatus(ip)).ContinueWith(t =>
            {
                string state = GoveeStateText(t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? t.Result : null);
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (query != cardQuery || lblCardInfo.IsDisposed) return;
                        lblCardInfo.Text = info + state;
                        PlaceDeviceCard();
                    }));
                }
                catch (InvalidOperationException) { }   // window closed meanwhile
            });
        }

        internal static string GoveeStateText(CDeviceGovee.GoveeStatus status)
        {
            if (status == null) return L.T("govee_state_none");
            if (!status.On) return L.T("govee_state_off");
            string text = L.F("govee_state_on", status.Brightness);
            if (status.ColorTemInKelvin > 0)
                return text + " · " + status.ColorTemInKelvin + " K";
            return text + " · " + L.F("govee_state_color", string.Format("#{0:X2}{1:X2}{2:X2}", status.R, status.G, status.B));
        }

        private Button CardButton(string text, char glyph, Action run)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                Padding = new Padding(Px(6), Px(2), Px(6), Px(2)),
                Margin = new Padding(Px(3), 0, Px(6), Px(6)),
            };
            Theme.StyleSecondary(b);
            Bitmap img = Glyph(glyph);
            if (img != null) b.Image = img;
            b.Click += (s, e) => run();
            return b;
        }
        #endregion
    }
}
