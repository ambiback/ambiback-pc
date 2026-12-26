using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>
    /// Sidebar and pages of the main window: "Light" (monitors and all lights) and one page per system
    /// (AmbiBack, Philips Hue, WLED, Govee …) with its lights, the monitor they follow and their settings.
    /// The device list of the Light page stays the one list of all devices; the system pages show a part of it
    /// and select in it, so selection, discovery and saving work the same on every page.
    /// </summary>
    public partial class frmMain
    {
        private FlowLayoutPanel pnlSide;
        private RadioButton navLight;
        private Label lblSideSystems;
        private Button btnSideAdd;
        private readonly Dictionary<DeviceFamily, RadioButton> navSystems = new Dictionary<DeviceFamily, RadioButton>();
        private DeviceFamily otherFamily;

        private Panel pnlSystem;
        private Label lblSystemTitle, lblSystemInfo, lblSystemSteps, lblAssign, lblPlace, lblAssignHint;
        private FlowLayoutPanel flSystemActions;
        private ListView lvSystem;
        private ComboBox cbAssign, cbPlace;

        private DeviceFamily currentSystem;   // null: the Light page
        private DeviceFamily setupSystem;     // opened to set it up, before it has a device
        private bool syncingSystem;           // the code changes the sidebar or the list, not the user

        #region Building
        private void InitSystems()
        {
            pnlSide = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                Width = Px(188),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Theme.Surface,
                Padding = new Padding(Px(8), Px(10), Px(8), Px(8)),
            };
            navLight = NavButton(NavImage(Theme.Glyph(Theme.Glyphs.Lightbulb, Theme.PrimaryText, Px(20))), null);
            lblSideSystems = new Label
            {
                AutoSize = false,
                Height = Px(26),
                TextAlign = ContentAlignment.BottomLeft,
                ForeColor = Theme.SecondaryText,
                Font = Theme.SmallFont,
                Margin = new Padding(Px(6), Px(8), 0, Px(4)),
            };
            pnlSide.Controls.Add(navLight);
            pnlSide.Controls.Add(lblSideSystems);

            // Devices without an own page, e.g. DreamScreen: shown only when there are any
            otherFamily = new DeviceFamily { Title = "", ImageKey = "", Contains = d => Array.Find(Families, f => f.Contains(d)) == null };
            foreach (DeviceFamily f in AllFamilies())
            {
                RadioButton nav = NavButton(NavImage(FamilyImage(f)), f);
                nav.Visible = false;
                navSystems[f] = nav;
                pnlSide.Controls.Add(nav);
            }

            btnSideAdd = new Button
            {
                Height = Px(34),
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                Image = NavImage(Theme.Glyph(Theme.Glyphs.Add, Theme.PrimaryText, Px(20))),
                Margin = new Padding(0, Px(8), 0, 0),
            };
            Theme.StyleSecondary(btnSideAdd);
            btnSideAdd.BackColor = Theme.Surface;
            btnSideAdd.FlatAppearance.BorderSize = 0;
            var addMenu = new ContextMenuStrip { Renderer = new FlatToolStripRenderer() };
            btnSideAdd.Click += (s, e) =>
            {
                addMenu.Items.Clear();
                foreach (DeviceFamily f in Families)
                {
                    var family = f;
                    addMenu.Items.Add(new ToolStripMenuItem(FamilyTitle(family), FamilyImage(family), (o, a) => SetUpSystem(family)));
                }
                addMenu.Show(btnSideAdd, new Point(0, btnSideAdd.Height));
            };
            Disposed += (s, e) => addMenu.Dispose();
            pnlSide.Controls.Add(btnSideAdd);
            pnlSide.Layout += (s, e) => LayoutSide();

            // Left of the monitor column, below the toolbar
            Controls.Add(pnlSide);
            Controls.SetChildIndex(pnlSide, Controls.GetChildIndex(panScreens) + 1);

            lblSystemTitle = new Label { AutoSize = true, Font = Theme.TitleFont, ForeColor = Theme.PrimaryText };
            lblSystemInfo = new Label { AutoSize = true, ForeColor = Theme.SecondaryText };
            lblSystemSteps = new Label { AutoSize = true, ForeColor = Theme.PrimaryText, Visible = false };
            flSystemActions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Theme.Card };
            lvSystem = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                BorderStyle = BorderStyle.None,
                OwnerDraw = true,
                SmallImageList = ILDevicesSmall,
                ContextMenuStrip = contextMenuDevices,
            };
            lvSystem.DrawColumnHeader += (s, e) => e.DrawDefault = true;
            lvSystem.DrawSubItem += (s, e) => DrawStatusCell(lvSystem, 2, e);
            KeepSelectionColor(lvSystem);
            lvSystem.SelectedIndexChanged += (s, e) =>
            {
                if (!syncingSystem && lvSystem.SelectedItems.Count > 0)
                    SelectOnSystemPage(lvSystem.SelectedItems[0].Tag as CDevice);
            };
            lvSystem.DoubleClick += (s, e) => OpenDeviceSettings(SelectedDevice);
            lblAssign = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            cbAssign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            lblAssignHint = new Label { AutoSize = true, ForeColor = Theme.SecondaryText, Visible = false };
            cbAssign.SelectionChangeCommitted += (s, e) => AssignFromPage();
            lblPlace = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            cbPlace = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cbPlace.SelectionChangeCommitted += (s, e) => PlaceFromPage(cbPlace);

            pnlSystem = new Panel { BackColor = Theme.Card, Visible = false };
            pnlSystem.Controls.AddRange(new Control[] { lblSystemTitle, lblSystemInfo, lblSystemSteps, flSystemActions, lvSystem, lblAssign, cbAssign, lblPlace, cbPlace, lblAssignHint });
            tsConMain.ContentPanel.Controls.Add(pnlSystem);

            // The pages place these two themselves
            LVDevices.Anchor = tcMain.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            tcMain.Visible = false;
            tsConMain.ContentPanel.SizeChanged += (s, e) => LayoutPage();

            InitSliderValues();
            InitLevels();
            InitLightPage();
        }

        private IEnumerable<DeviceFamily> AllFamilies()
        {
            foreach (DeviceFamily f in Families) yield return f;
            yield return otherFamily;
        }

        private DeviceFamily FamilyOf(CDevice device)
        {
            return Array.Find(Families, f => f.Contains(device)) ?? otherFamily;
        }

        private string FamilyTitle(DeviceFamily f)
        {
            if (f == otherFamily) return L.T("nav_other");
            switch (f.AddType)
            {
                case DeviceType.AmbiBackController: return "AmbiBack";
                case DeviceType.WledDdp: return "WLED";
                case DeviceType.GoveeLan: return "Govee";
                default: return f.Title;
            }
        }

        /// <summary>A symbol for the sidebar with some space between it and the text.</summary>
        private Image NavImage(Image symbol)
        {
            if (symbol == null) return null;
            var bmp = new Bitmap(Px(27), Px(20));
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(symbol, new Rectangle(0, 0, Px(20), Px(20)));
            }
            symbol.Dispose();
            return bmp;
        }

        /// <summary>Entry of the sidebar: a radio button, so arrow keys and screen readers work as usual.</summary>
        private RadioButton NavButton(Image image, DeviceFamily family)
        {
            var b = new RadioButton
            {
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                AutoSize = false,
                Height = Px(34),
                Image = image,
                ImageAlign = ContentAlignment.MiddleLeft,
                TextAlign = ContentAlignment.MiddleLeft,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                BackColor = Theme.Surface,
                ForeColor = Theme.PrimaryText,
                Margin = new Padding(0, 0, 0, Px(2)),
                Cursor = Cursors.Hand,
                Checked = family == null,
                Font = family == null ? Theme.CardTitleFont : Theme.BaseFont,
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.CheckedBackColor = Theme.PressedBack;
            b.FlatAppearance.MouseOverBackColor = Theme.HoverBack;
            b.CheckedChanged += (s, e) =>
            {
                b.Font = b.Checked ? Theme.CardTitleFont : Theme.BaseFont;   // the current page, not by color alone
                if (b.Checked && !syncingSystem) ShowSystem(family);
            };
            return b;
        }

        private void LayoutSide()
        {
            int w = pnlSide.ClientSize.Width - pnlSide.Padding.Horizontal;
            foreach (Control c in pnlSide.Controls)
                if (c.Width != w - c.Margin.Horizontal) c.Width = w - c.Margin.Horizontal;
        }

        /// <summary>The value next to each slider.</summary>
        private readonly Dictionary<TrackBar, Label> sliderValues = new Dictionary<TrackBar, Label>();

        private void InitSliderValues()
        {
            foreach (TrackBar tb in new[] { tbRed, tbGreen, tbBlue, tbColorBoost, tbValueGain, tbMaxBrightness, tbMinimumLuminosity, tbInnerPicture })
                AddSliderValue(tb, " %");
            AddSliderValue(tbFramesPerSecond, "");
            AddSliderValue(tbSmoothing, " ms");
        }

        private void AddSliderValue(TrackBar tb, string unit)
        {
            int w = Px(58);
            var l = new Label
            {
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Theme.PrimaryText,
                Bounds = new Rectangle(tb.Right - w, tb.Top, w, tb.Height),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = tb.Value + unit,
            };
            tb.Width -= w;
            tb.Parent.Controls.Add(l);
            tb.ValueChanged += (s, e) => l.Text = tb.Value + unit;
            sliderValues[tb] = l;
        }
        #endregion

        #region Pages
        /// <summary>
        /// Opens the page of a system from "Add System". Without a device it shows how to set the system up,
        /// with the same commands in the same place as later.
        /// </summary>
        private void SetUpSystem(DeviceFamily family)
        {
            setupSystem = family;
            ShowSystem(family);
        }

        /// <summary>Shows the page of a system, or the Light page for null.</summary>
        private void ShowSystem(DeviceFamily family)
        {
            if (family != setupSystem) setupSystem = null;
            if (family != null && family != setupSystem && DevicesOf(family).Count == 0) family = null;
            bool changed = currentSystem != family;
            currentSystem = family;
            if (changed) ShowSideSystems();   // a system that was opened to set it up stays in the sidebar while it is open

            syncingSystem = true;
            (family == null ? navLight : navSystems[family]).Checked = true;
            syncingSystem = false;

            if (family != null && changed)
            {
                BuildSystemColumns();
                FillSystemActions();
            }
            ShowMonitorSetup();
            if (family == null) RefreshLights();
            RefreshSystemPage();
            // A device that was selected before keeps the selection; its monitor becomes the active card
            if (family != null && changed && DevicesOf(family).Count > 0) SelectOnSystemPage(SelectedDevice);
            LayoutPage();
        }

        private List<CDevice> DevicesOf(DeviceFamily family)
        {
            var list = new List<CDevice>();
            foreach (ListViewItem item in LVDevices.Items)
                if (item.Tag is CDevice d && family.Contains(d))
                    list.Add(d);
            return list;
        }

        private AmbiMonitor MonitorOf(CDevice device)
        {
            foreach (AmbiMonitor mon in GetMonitors())
                if (mon.GetDevices().Contains(device))
                    return mon;
            return null;
        }

        /// <summary>Selects a device and the monitor it belongs to, so the card on the left shows its screen areas.</summary>
        private void SelectOnSystemPage(CDevice device)
        {
            if (device == null) return;
            AmbiMonitor mon = MonitorOf(device);
            if (mon != null && (selectedAmbiScreen == null || !selectedAmbiScreen.GetDevices().Contains(device)))
                AmbiScreen_Click(mon, EventArgs.Empty);
            SelectDevice(device);
        }

        private bool selectionPending;

        /// <summary>The selection in the list of all devices changed: from a page, a menu or a monitor card.</summary>
        private void SystemSelectionChanged()
        {
            CDevice device = SelectedDevice;
            if (pnlSystem != null && currentSystem == null && IsHandleCreated && !selectionPending)
            {
                // The settings below the list. Afterwards: a change arrives as "nothing selected" first
                selectionPending = true;
                BeginInvoke((Action)(() =>
                {
                    selectionPending = false;
                    if (!IsDisposed) RefreshLights();
                }));
            }
            if (pnlSystem == null || currentSystem == null || device == null) return;
            if (!currentSystem.Contains(device))
                ShowSystem(FamilyOf(device));
            else
                RefreshSystemPage();
        }

        /// <summary>Sidebar entries and the open page follow the list of all devices.</summary>
        private void RefreshSystems()
        {
            if (pnlSystem == null) return;
            RefreshLights();
            bool found = setupSystem != null && DevicesOf(setupSystem).Count > 0;
            if (found) setupSystem = null;
            ShowSideSystems();
            if (currentSystem != null && currentSystem != setupSystem && DevicesOf(currentSystem).Count == 0)
                ShowSystem(null);   // its last device was deleted
            else if (found)
            {
                RebuildSystemPage();   // the first device is there: its settings take the place of the steps
                ShowMonitorSetup();
            }
            else
                RefreshSystemPage();
        }

        /// <summary>The monitor cards show LED counts and screen areas only next to the settings of a device.</summary>
        private void ShowMonitorSetup()
        {
            bool lamps = currentSystem == null || DevicesOf(currentSystem).Count == 0;
            foreach (AmbiMonitor mon in GetMonitors()) mon.LampView = lamps;
        }

        /// <summary>The sidebar shows the systems with devices, and the one that is being set up.</summary>
        private void ShowSideSystems()
        {
            foreach (var entry in navSystems)
            {
                int count = DevicesOf(entry.Key).Count;
                string text = FamilyTitle(entry.Key) + (count > 0 ? " (" + count + ")" : "");
                if (entry.Value.Text != text) entry.Value.Text = text;
                entry.Value.Visible = count > 0 || entry.Key == setupSystem;
            }
        }

        private bool refreshingSystem;

        private void RefreshSystemPage()
        {
            if (currentSystem == null || refreshingSystem) return;
            refreshingSystem = true;
            try
            {
                List<CDevice> devices = DevicesOf(currentSystem);
                if (devices.Count == 0)
                {
                    lblSystemTitle.Text = FamilyTitle(currentSystem);
                    lblSystemInfo.Text = L.T("sys_not_set_up");
                    lblSystemSteps.Text = L.T("steps_" + GuideName(currentSystem)).Replace("\n", Environment.NewLine + Environment.NewLine);
                    return;
                }
                CDevice selected = SelectedDevice;
                if (selected == null || !currentSystem.Contains(selected))
                {
                    // Prefer a device that answers: selecting a controller reads its settings
                    SelectOnSystemPage(devices.Find(d => d.IsSerial() || d.IsOnline()) ?? devices[0]);
                    selected = SelectedDevice;
                }
                FillSystemList(devices, selected);

                int online = devices.FindAll(d => d.IsSerial() || d.IsOnline()).Count;
                lblSystemTitle.Text = FamilyTitle(currentSystem);
                lblSystemInfo.Text = L.F(devices.Count == 1 ? "devices_summary_one" : "devices_summary", devices.Count, online);
                FillAssign(selected);
            }
            finally
            {
                refreshingSystem = false;
            }
        }

        private void BuildSystemColumns()
        {
            syncingSystem = true;
            lvSystem.BeginUpdate();
            lvSystem.Items.Clear();
            lvSystem.Columns.Clear();
            lvSystem.Columns.Add(L.T("col_name"));
            lvSystem.Columns.Add(L.T("dev_monitor"));
            lvSystem.Columns.Add(L.T("col_status"));
            if (advancedMode)
            {
                lvSystem.Columns.Add(L.T("col_ip"));
                if (currentSystem.AddType == DeviceType.AmbiBackController && currentSystem != otherFamily)
                    lvSystem.Columns.Add(L.T("col_version"));
            }
            lvSystem.EndUpdate();
            syncingSystem = false;
        }

        private void FillSystemList(List<CDevice> devices, CDevice selected)
        {
            syncingSystem = true;
            try
            {
                bool same = lvSystem.Items.Count == devices.Count;
                for (int i = 0; same && i < devices.Count; i++)
                    same = lvSystem.Items[i].Tag == devices[i];
                if (!same)
                {
                    lvSystem.BeginUpdate();
                    lvSystem.Items.Clear();
                    foreach (CDevice d in devices)
                    {
                        var item = new ListViewItem { Tag = d, ImageKey = CGlobals.GetImageKey(d.GetDeviceType()) };
                        for (int c = 1; c < lvSystem.Columns.Count; c++) item.SubItems.Add("");
                        lvSystem.Items.Add(item);
                    }
                    lvSystem.EndUpdate();
                }
                foreach (ListViewItem item in lvSystem.Items)
                {
                    var d = (CDevice)item.Tag;
                    ListViewItem source = ListItemOf(d);
                    SetCell(item, 0, d.GetDeviceName());
                    SetCell(item, 1, FollowsText(d));
                    // Asked now: the list of all devices keeps the text of the last search
                    bool online = d.IsOnline();
                    item.SubItems[2].Tag = d.IsSerial() ? Theme.Accent : online ? Theme.Success : Theme.ControlBorder;
                    SetCell(item, 2, d.IsSerial() ? L.F("st_usb", d.szSerialPort) : L.T(online ? "st_online" : "st_offline"));
                    if (source != null && source.SubItems.Count > 4)
                    {
                        SetCell(item, 3, source.SubItems[2].Text);
                        SetCell(item, 4, source.SubItems[4].Text);
                    }
                    if (item.Selected != (d == selected)) item.Selected = d == selected;
                }
            }
            finally
            {
                syncingSystem = false;
            }
            if (lvSystem.Items.Count != systemRows) LayoutPage();
        }

        private static void SetCell(ListViewItem item, int column, string text)
        {
            if (column < item.SubItems.Count && item.SubItems[column].Text != text)
                item.SubItems[column].Text = text;
        }

        private ListViewItem ListItemOf(CDevice device)
        {
            foreach (ListViewItem item in LVDevices.Items)
                if (item.Tag == device) return item;
            return null;
        }

        /// <summary>What a light follows, in words: monitors, the PC group (a Hue light whose group has no monitor yet) or nothing.</summary>
        private string FollowsText(CDevice device)
        {
            if (!LightIsOn(device)) return L.T("follows_none");
            List<AmbiMonitor> monitors = FollowedMonitors(device);
            return monitors.Count > 0 ? MonitorText(monitors) : L.T("follows_group");
        }

        // What the entries of the monitor box stand for
        private readonly List<List<AmbiMonitor>> assignChoices = new List<List<AmbiMonitor>>();

        /// <summary>The entries of the box for the place; the last one is only there for areas chosen one by one.</summary>
        private void FillPlace(ComboBox box, CDevice device)
        {
            if (device == null || !CanPlace(device)) return;
            var texts = new List<string>();
            for (int i = 1; i < frmHueLamps.PlaceKeys.Length; i++) texts.Add(L.T("hue_pos_" + frmHueLamps.PlaceKeys[i]));
            int? mask = PlaceMask(device);
            int index = mask.HasValue ? Array.FindIndex(PlaceMasks, m => m == mask.Value) : -1;
            if (index < 0)
            {
                index = texts.Count;
                texts.Add(L.T("hue_pos_own"));
            }
            FillBox(box, texts, index);
            box.Enabled = LightIsOn(device);
        }

        private static readonly int[] PlaceMasks = Array.ConvertAll(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Skip(frmHueLamps.PlaceSectors, 1)),
            sectors => System.Linq.Enumerable.Aggregate(sectors, 0, (mask, s) => mask | 1 << s));

        private static void FillBox(ComboBox box, List<string> texts, int index)
        {
            bool same = box.Items.Count == texts.Count;
            for (int i = 0; same && i < texts.Count; i++)
                same = (string)box.Items[i] == texts[i];
            if (!same)
            {
                box.Items.Clear();
                box.Items.AddRange(texts.ToArray());
            }
            if (box.SelectedIndex != index) box.SelectedIndex = index;
        }

        private void PlaceFromPage(ComboBox box)
        {
            CDevice device = SelectedDevice;
            if (device == null || !CanPlace(device) || box.SelectedIndex < 0 || box.SelectedIndex >= PlaceMasks.Length) return;
            if (PlaceMask(device) == PlaceMasks[box.SelectedIndex]) return;
            SetPlace(device, PlaceMasks[box.SelectedIndex]);
        }

        /// <summary>Fills a box with the monitors to choose from; both pages show the same selected device.</summary>
        private void FillMonitorBox(ComboBox box, CDevice device)
        {
            assignChoices.Clear();
            assignChoices.AddRange(MonitorChoices());
            List<string> texts = assignChoices.ConvertAll(MonitorText);
            string follows = device != null ? FollowsText(device) : null;
            if (device != null && LightIsOn(device) && !texts.Contains(follows))
            {
                assignChoices.Add(FollowedMonitors(device));   // three of four monitors, or the PC group without one
                texts.Add(follows);
            }
            assignChoices.Add(new List<AmbiMonitor>());
            texts.Add(L.T("follows_none"));

            FillBox(box, texts, follows != null ? texts.IndexOf(follows) : -1);
            box.Enabled = device != null;
        }

        private void FillAssign(CDevice device)
        {
            FillMonitorBox(cbAssign, device);
            bool place = device != null && CanPlace(device);
            FillPlace(cbPlace, device);
            if (place != placeRow)
            {
                placeRow = place;
                LayoutPage();
            }
            string hint = HasAreas(device) ? L.T("assign_hint_areas") : place ? L.T("assign_hint_easy")
                : device != null && FollowedMonitors(device).Count > 1 && device is ILedStripLayout strip && strip.UsesStripLayout ? L.T("assign_hint_strip") : "";
            if (lblAssignHint.Text != hint)
            {
                lblAssignHint.Text = hint;
                LayoutPage();
            }
        }

        private bool placeRow;

        private void AssignFromPage()
        {
            AssignFrom(cbAssign);
        }

        private void AssignFrom(ComboBox box)
        {
            CDevice device = SelectedDevice;
            if (device == null || box.SelectedIndex < 0) return;
            if (box.Text == FollowsText(device)) return;
            List<AmbiMonitor> monitors = assignChoices[box.SelectedIndex];
            AssignMonitors(device, monitors);
            if (monitors.Count > 0 && !monitors.Contains(selectedAmbiScreen))
                SelectMonitorOnMap(monitors[0]);   // this device stays the selected one
            RefreshSystemPage();
        }

        /// <summary>File name of the guide of a system, also the key of its setup steps.</summary>
        private static string GuideName(DeviceFamily family)
        {
            switch (family.AddType)
            {
                case DeviceType.PhilipsHueColorLight: return "philips-hue";
                case DeviceType.WledDdp: return "wled";
                case DeviceType.GoveeLan: return "govee";
                case DeviceType.OpenRgb: return "openrgb";
                case DeviceType.Nanoleaf: return "nanoleaf";
                case DeviceType.Lifx: return "lifx";
                default: return "ambiback-devices";
            }
        }

        /// <summary>
        /// What can be done with the whole system, in the same order on every page: add (Hue: the bridge),
        /// search while nothing is set up, the account, the guide.
        /// </summary>
        private void FillSystemActions()
        {
            while (flSystemActions.Controls.Count > 0) flSystemActions.Controls[0].Dispose();
            if (currentSystem == null || currentSystem == otherFamily) return;
            DeviceFamily family = currentSystem;
            if (family.AddType == DeviceType.PhilipsHueColorLight)
                flSystemActions.Controls.Add(CardButton(L.T("dev_hue_bridge"), Theme.Glyphs.Lightbulb, () => AddDeviceOfType(family.AddType)));
            else
                flSystemActions.Controls.Add(CardButton(AddText(family), Theme.Glyphs.Add, () => AddDeviceOfType(family.AddType)));
            // The search does not find a Hue Bridge or an unpaired Nanoleaf
            if (DevicesOf(family).Count == 0 && family.AddType != DeviceType.PhilipsHueColorLight && family.AddType != DeviceType.Nanoleaf)
                flSystemActions.Controls.Add(CardButton(L.T("tb_find"), Theme.Glyphs.Search, () => btnEnumDevices_Click(this, EventArgs.Empty)));
            if (family.AddType == DeviceType.GoveeLan)
                flSystemActions.Controls.Add(CardButton(L.T("sys_govee_key"), Theme.Glyphs.Settings, OpenGoveeKey));
            flSystemActions.Controls.Add(CardButton(L.T("sys_guide"), Theme.Glyphs.Globe,
                () => OpenUrl("https://github.com/ambiback/ambiback-pc/blob/main/docs/" + L.Current + "/" + GuideName(family) + ".md")));
        }

        /// <summary>The options with the field for the key ready to type.</summary>
        private void OpenGoveeKey()
        {
            using (var options = new frmOptions { StartWithGoveeKey = true }) options.ShowDialog(this);
        }

        private int systemRows = -1;

        /// <summary>Light: the list of all devices. System: header, its devices, the monitor, then the settings.</summary>
        private void LayoutPage()
        {
            if (pnlLight == null) return;
            ShowCards(currentSystem != null);
            Size area = tsConMain.ContentPanel.ClientSize;
            bool system = currentSystem != null;
            bool setup = system && DevicesOf(currentSystem).Count == 0;
            // Easy: lamps on and off. The list of all devices also has the hint for an empty list
            bool lamps = !system && !advancedMode && lvLights.Items.Count > 0;
            if (!system)
            {
                Rectangle list = LayoutLightPage(area);
                LVDevices.Bounds = lvLights.Bounds = list;
                FitLampColumns(list.Width);
                if (LVDevices.View == View.Details) FitLightColumns(list.Width);
            }
            else
            {
                int left = Px(14), w = Math.Max(Px(200), area.Width - 2 * left), y = Px(12);
                lblSystemTitle.Location = new Point(left - Px(3), y);
                y = lblSystemTitle.Bottom + Px(2);
                lblSystemInfo.Location = new Point(left - Px(3), y);
                y = lblSystemInfo.Bottom + Px(8);
                flSystemActions.MaximumSize = new Size(w, 0);
                flSystemActions.Location = new Point(left - Px(3), y);
                if (flSystemActions.Controls.Count > 0) y = flSystemActions.Bottom + Px(4);
                if (setup)
                {
                    lblSystemSteps.MaximumSize = new Size(w, 0);
                    lblSystemSteps.Location = new Point(left - Px(3), y + Px(8));
                }

                systemRows = lvSystem.Items.Count;
                int row = systemRows > 0 ? Math.Max(Px(20), lvSystem.GetItemRect(0).Height) : Px(34);
                int list = Px(34) + row * Math.Max(1, Math.Min(5, systemRows));
                lvSystem.SetBounds(left, y, w, list);
                FitSystemColumns(w);
                y += list + Px(8);

                int label = Px(130);
                lblAssign.SetBounds(left - Px(3), y, label, cbAssign.Height);
                cbAssign.SetBounds(left + label, y, Math.Min(Px(260), w - label), cbAssign.Height);
                y += cbAssign.Height + Px(12);
                if (placeRow)
                {
                    y -= Px(4);
                    lblPlace.SetBounds(left - Px(3), y, label, cbPlace.Height);
                    cbPlace.SetBounds(left + label, y, cbAssign.Width, cbPlace.Height);
                    y += cbPlace.Height + Px(12);
                }
                if (lblAssignHint.Text.Length > 0 && !setup)
                {
                    lblAssignHint.MaximumSize = new Size(w - label, 0);
                    lblAssignHint.Location = new Point(left + label - Px(3), y - Px(6));
                    y = lblAssignHint.Bottom + Px(8);
                }

                pnlSystem.SetBounds(0, 0, area.Width, setup ? area.Height : y);
                tcMain.SetBounds(Px(8), y, area.Width - 2 * Px(8), Math.Max(0, area.Height - y - Px(4)));
            }
            pnlLight.Visible = map.Visible = lblMapHint.Visible = lblLightTitle.Visible = lblLamps.Visible = !system;
            if (system) lnkNumbers.Visible = lnkArrange.Visible = false;
            pnlLamp.Visible = !system && SelectedDevice != null;
            lvLights.Visible = lamps;
            LVDevices.Visible = !system && !lamps;
            EnsureDeviceList();
            pnlSystem.Visible = system;
            tcMain.Visible = system && !setup;
            lblSystemSteps.Visible = setup;
            lblAssignHint.Visible = system && !setup && lblAssignHint.Text.Length > 0;
            lvSystem.Visible = lblAssign.Visible = cbAssign.Visible = system && !setup;
            lblPlace.Visible = cbPlace.Visible = system && !setup && placeRow;
        }

        /// <summary>
        /// The list of all devices keeps the selection for every page, also while it is hidden (Easy). Without its
        /// window it would not report a selection, and Windows creates that only when the list is first shown.
        /// </summary>
        private void EnsureDeviceList()
        {
            if (IsHandleCreated && !LVDevices.IsHandleCreated) GC.KeepAlive(LVDevices.Handle);
        }

        /// <summary>The list of all devices shows address and firmware in Expert only.</summary>
        private void FitLightColumns(int width)
        {
            width -= SystemInformation.VerticalScrollBarWidth;
            ColumnHeader[] columns = { chDeviceType, chDeviceName, chDeviceVersion, chDeviceIP, chDeviceStatus };
            int[] shares = advancedMode ? new[] { 34, 22, 13, 17, 14 } : new[] { 41, 36, 0, 0, 23 };
            for (int i = 0; i < columns.Length; i++)
            {
                int w = width * shares[i] / 100;
                if (columns[i].Width != w) columns[i].Width = w;
            }
        }

        /// <summary>The columns share the width of the list, so no horizontal scroll bar appears.</summary>
        private void FitSystemColumns(int width)
        {
            int[] shares = lvSystem.Columns.Count == 5 ? new[] { 28, 19, 18, 19, 16 }
                : lvSystem.Columns.Count == 4 ? new[] { 34, 23, 19, 24 } : new[] { 46, 31, 23 };
            if (lvSystem.Columns.Count != shares.Length) return;
            if (systemRows > 5) width -= SystemInformation.VerticalScrollBarWidth;
            for (int i = 0; i < shares.Length; i++)
            {
                int w = (width - Px(4)) * shares[i] / 100;
                if (lvSystem.Columns[i].Width != w) lvSystem.Columns[i].Width = w;
            }
        }

        /// <summary>Texts after a language change.</summary>
        private void ApplySystemTexts()
        {
            navLight.Text = L.T("nav_light");
            lblSideSystems.Text = L.T("nav_systems");
            btnSideAdd.Text = L.T("nav_add");
            lblAssign.Text = L.T("dev_monitor");
            lvSystem.AccessibleName = L.T("nav_systems");
            cbAssign.AccessibleName = L.T("dev_monitor");
            lblPlace.Text = cbPlace.AccessibleName = L.T("lamp_place");
            ApplyLightTexts();
            RebuildSystemPage();
        }

        /// <summary>Columns and commands depend on the mode and the language.</summary>
        private void RebuildSystemPage()
        {
            if (pnlSystem == null || currentSystem == null) return;
            BuildSystemColumns();
            FillSystemActions();
            RefreshSystemPage();
            LayoutPage();
        }
        #endregion

        #region Easy and Expert
        private bool modeRow, connectionRow = true;   // Visible is false for controls on a hidden tab
        private int deviceRowsBottom;

        /// <summary>Rows of the Device tab. Easy: name, mode with the rows for two bars or connection, levels for smoothing and picture area. Expert: sliders and frame rate.</summary>
        private void LayoutDeviceTab()
        {
            int y = Px(12) + tabAdvanced.AutoScrollPosition.Y;
            PlaceRow(label2, txtDeviceName, true, ref y);
            PlaceRow(label3, tbInnerPicture, advancedMode, ref y);
            PlaceRow(lblFrameRate, tbFramesPerSecond, advancedMode, ref y);
            PlaceRow(label1, tbSmoothing, advancedMode, ref y);
            bool connection = connectionRow;
            cbConnectionType.Visible = connection;
            if (cbStripMode != null) cbStripMode.Visible = modeRow;
            PlaceRow(lblConnectionType, modeRow ? cbStripMode : cbConnectionType, modeRow || connection, ref y);
            PlaceBarRows(ref y);
            if (lblDeviceLevelHint != null) PlaceLevels(deviceLevels, lblDeviceLevelHint, cbConnectionType.Right, ref y);
            deviceRowsBottom = y;
        }

        private void PlaceRow(Label label, Control control, bool visible, ref int y)
        {
            label.Visible = control.Visible = visible;
            Label value = control is TrackBar tb && sliderValues.ContainsKey(tb) ? sliderValues[tb] : null;
            if (value != null) value.Visible = visible;
            if (!visible) return;
            int h = Px(30);
            label.Top = y + (h - label.Height) / 2;
            control.Top = y + (h - control.Height) / 2;
            if (value != null) value.Top = control.Top;
            y += h + Px(4);
        }

        /// <summary>Easy or Expert was chosen: columns, rows and commands follow.</summary>
        private void ApplySystemMode()
        {
            if (pnlSystem == null) return;
            LayoutPage();
            LayoutLevels();
            ShowDeviceCard(currentSelectedDevice);
            RebuildSystemPage();
        }
        #endregion
    }
}
