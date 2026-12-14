﻿using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AmbiBack
{
    /// <summary>
    /// Settings of one AmbiBack controller, with the same three views as the AmbiBack Manager for Android:
    /// "Control" (power, mode, brightness, color, scenes, health scenes, status) built natively,
    /// "All settings" (the AmbiBack web app shipped with this program, run on the device's origin)
    /// and "Device page" (the page the controller serves itself).
    /// </summary>
    public partial class frmDeviceAmbiBack : Form
    {
        public CDeviceAmbiBack abDevice = null;

        /// <summary>Path the bundled web app is served under, on the device's own origin (no CORS, no mixed content).</summary>
        internal const string WebUiPath = "/ambiback-pc-ui/";

        private string host;
        private AmbiBackApi api;
        private readonly CancellationTokenSource closing = new CancellationTokenSource();

        // Header
        private readonly Panel header = new Panel { Dock = DockStyle.Top };
        private readonly Label lblTitle = new Label { AutoSize = false, AutoEllipsis = true };
        private readonly Label lblSub = new Label { AutoSize = false, AutoEllipsis = true };
        private readonly Button btnReload = new Button();
        private readonly Button btnClose = new Button();
        private readonly Label lblMessage = new Label { Dock = DockStyle.Bottom, Visible = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };

        // Tabs
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly TabPage tabQuick = new TabPage();
        private readonly TabPage tabFull = new TabPage();
        private readonly TabPage tabWeb = new TabPage();
        private Control fullView, webView;
        private bool fullLoaded, webLoaded;

        // Quick control
        private readonly Panel quickScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly Label lblQuickState = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
        private readonly Button btnRetry = new Button { Visible = false };
        private readonly List<SectionCard> cards = new List<SectionCard>();
        private SectionCard cardPower, cardBrightness, cardColor, cardScenes, cardHealth, cardPhoneColors, cardStatus;
        // Colours of a phone running AmbiBack Cam 0.2 or newer
        private SliderRow sldSaturation, sldWarmth, sldBlack;
        private readonly ToggleSwitch tglAutoBlack = new ToggleSwitch();
        private bool hasPhoneColors;
        private readonly ToggleSwitch tglPower = new ToggleSwitch();
        private readonly TileGrid gridModes = new TileGrid { MinTileWidth = 110, TileHeight = 34, MaxColumns = 3 };
        private readonly RadioButton rbAmbient = new RadioButton(), rbVideo = new RadioButton(), rbCam = new RadioButton();
        private SliderRow sldBrightness, sldSpeed, sldIntensity, sldHealthDepth;
        private readonly TileGrid gridColors = new TileGrid { MinTileWidth = 84, TileHeight = 40, MaxColumns = 6 };
        private readonly TileGrid gridScenes = new TileGrid { MinTileWidth = 120, TileHeight = 46 };
        private readonly TileGrid gridHealth = new TileGrid { MinTileWidth = 140, TileHeight = 46, MaxColumns = 4 };
        private readonly MetricRow metrics = new MetricRow();
        private readonly System.Windows.Forms.Timer statusTimer = new System.Windows.Forms.Timer { Interval = 5000 };

        private bool hasCamera;
        private bool updatingUi;
        private bool flickerAcknowledged;
        private int commandsRunning;
        private int ledMode = -1;
        private int lastOnMode = AmbiBackApi.ModeAmbient;
        private int preset;
        /// <summary>Until then the user expects Ambient: a device that stays in Video gets explained.</summary>
        private DateTime ambientWantedUntil = DateTime.MinValue;
        private bool messageFromStatus;

        private const int HealthPresetStart = 12;

        public frmDeviceAmbiBack()
        {
            BuildUi();
        }

        private int Px(int v) { return DialogStyle.Px(this, v); }

        #region Layout
        private void BuildUi()
        {
            SuspendLayout();
            Theme.ApplyForm(this);
            // Built in code: the size is set for the monitor's DPI in the Load handler
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;

            // Header: name, address and firmware; reload and close on the right
            header.BackColor = Theme.Card;
            header.Height = 64;
            lblTitle.Font = Theme.TitleFont;
            lblTitle.ForeColor = Theme.PrimaryText;
            lblSub.ForeColor = Theme.SecondaryText;
            Theme.StyleSecondary(btnReload);
            Theme.StylePrimary(btnClose);
            btnReload.Click += (s, e) => ReloadCurrentTab();
            btnClose.Click += (s, e) => Close();
            header.Controls.AddRange(new Control[] { lblTitle, lblSub, btnReload, btnClose });
            header.Resize += (s, e) => LayoutHeader();
            header.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Separator))
                    e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            lblMessage.BackColor = Color.FromArgb(0xFF, 0xF4, 0xE5);
            lblMessage.ForeColor = Theme.Warning;
            lblMessage.Click += (s, e) => lblMessage.Visible = false;

            tabs.TabPages.AddRange(new[] { tabQuick, tabFull, tabWeb });
            foreach (TabPage p in tabs.TabPages) { p.UseVisualStyleBackColor = false; p.BackColor = Theme.Surface; }
            tabs.SelectedIndexChanged += (s, e) => OnTabChanged();

            BuildQuickControl();

            Controls.Add(tabs);
            Controls.Add(lblMessage);
            Controls.Add(header);

            ApplyTexts();
            ResumeLayout(true);

            Load += frmDeviceAmbiBack_Load;
            FormClosed += (s, e) =>
            {
                statusTimer.Stop();
                closing.Cancel();
            };
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.F5) ReloadCurrentTab();
            };
        }

        private void LayoutHeader()
        {
            int pad = Px(16), bw = Px(96), bh = Px(30);
            header.Height = Px(64);
            btnClose.SetBounds(header.Width - pad - bw, (header.Height - bh) / 2, bw, bh);
            btnReload.SetBounds(btnClose.Left - Px(8) - bw, btnClose.Top, bw, bh);
            int w = Math.Max(10, btnReload.Left - pad - Px(8));
            lblTitle.SetBounds(pad, Px(9), w, Px(26));
            lblSub.SetBounds(pad, Px(36), w, Px(20));
        }

        private void BuildQuickControl()
        {
            quickScroll.BackColor = Theme.Surface;
            tabQuick.Controls.Add(quickScroll);
            quickScroll.Controls.Add(lblQuickState);
            quickScroll.Controls.Add(btnRetry);
            lblQuickState.ForeColor = Theme.SecondaryText;
            Theme.StyleSecondary(btnRetry);
            btnRetry.Click += async (s, e) => await LoadQuickControlAsync();

            // Power and mode
            cardPower = AddCard();
            tglPower.CheckedChanged += async (s, e) =>
            {
                if (updatingUi) return;
                await RunAsync(() => api.SetModeAsync(tglPower.Checked ? lastOnMode : AmbiBackApi.ModeOff), true);
            };
            cardPower.Controls.Add(tglPower);
            foreach (var rb in new[] { rbAmbient, rbVideo, rbCam })
            {
                Theme.StyleSegment(rb);
                rb.AutoSize = false;
                gridModes.Controls.Add(rb);
            }
            rbAmbient.Tag = AmbiBackApi.ModeAmbient;
            rbVideo.Tag = AmbiBackApi.ModeVideo;
            rbCam.Tag = AmbiBackApi.ModeCam;
            foreach (var rb in new[] { rbAmbient, rbVideo, rbCam })
            {
                RadioButton r = rb;
                r.CheckedChanged += async (s, e) =>
                {
                    if (updatingUi || !r.Checked) return;
                    int mode = (int)r.Tag;
                    lastOnMode = mode;
                    if (mode == AmbiBackApi.ModeAmbient) ambientWantedUntil = DateTime.Now.AddSeconds(15);
                    SetPowerSilently(true);
                    await RunAsync(() => api.SetModeAsync(mode), true);
                };
            }
            cardPower.Controls.Add(gridModes);

            // Brightness
            cardBrightness = AddCard();
            sldBrightness = new SliderRow("", 0, 255, v => (int)Math.Round(v * 100 / 255.0) + " %");
            sldBrightness.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setbrightness", sldBrightness.Value), false);
            cardBrightness.Controls.Add(sldBrightness);

            // Color (Ambient with the Solid scene, so a running scene does not paint over it)
            cardColor = AddCard();
            var colors = new[]
            {
                Tuple.Create("q_c_warm", Color.FromArgb(255, 147, 41)),
                Tuple.Create("q_c_white", Color.FromArgb(255, 255, 255)),
                Tuple.Create("q_c_red", Color.FromArgb(255, 0, 0)),
                Tuple.Create("q_c_orange", Color.FromArgb(255, 110, 0)),
                Tuple.Create("q_c_yellow", Color.FromArgb(255, 210, 0)),
                Tuple.Create("q_c_green", Color.FromArgb(0, 255, 0)),
                Tuple.Create("q_c_cyan", Color.FromArgb(0, 255, 255)),
                Tuple.Create("q_c_blue", Color.FromArgb(0, 0, 255)),
                Tuple.Create("q_c_purple", Color.FromArgb(140, 0, 255)),
                Tuple.Create("q_c_pink", Color.FromArgb(255, 0, 140)),
            };
            foreach (var c in colors)
            {
                var tile = new SceneTile(c.Item1, c.Item2) { Value = c.Item2.ToArgb(), Tag = c.Item1 };
                tile.Click += async (s, e) => await SetColorAsync(Color.FromArgb(tile.Value));
                gridColors.Controls.Add(tile);
            }
            var more = new SceneTile("q_c_more", Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta) { Tag = "q_c_more" };
            more.Click += async (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = lastColor })
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        await SetColorAsync(dlg.Color);
            };
            gridColors.Controls.Add(more);
            cardColor.Controls.Add(gridColors);

            // Scenes 1-11 (0 = Solid is the color above)
            cardScenes = AddCard();
            AddScene(gridScenes, 0, "sc_solid", false, Color.FromArgb(0xD0, 0xD0, 0xD0), Color.White);
            AddScene(gridScenes, 1, "sc_fire", false, Color.FromArgb(0xBB, 0, 0), Color.FromArgb(0xFF, 0x66, 0), Color.FromArgb(0xFF, 0xCC, 0));
            AddScene(gridScenes, 2, "sc_christmas", false, Color.FromArgb(0xCC, 0, 0), Color.FromArgb(0, 0xAA, 0));
            AddScene(gridScenes, 3, "sc_halloween", false, Color.FromArgb(0xFF, 0x66, 0), Color.FromArgb(0x44, 0, 0x88));
            AddScene(gridScenes, 4, "sc_ocean", false, Color.FromArgb(0, 0x1A, 0x66), Color.FromArgb(0, 0x77, 0xCC), Color.FromArgb(0, 0xCC, 0xCC));
            AddScene(gridScenes, 5, "sc_sunset", false, Color.FromArgb(0xFF, 0x33, 0x66), Color.FromArgb(0xFF, 0x77, 0), Color.FromArgb(0x66, 0x33, 0xCC));
            AddScene(gridScenes, 6, "sc_aurora", false, Color.FromArgb(0, 0xCC, 0x66), Color.FromArgb(0, 0x99, 0x99), Color.FromArgb(0, 0x33, 0xCC));
            AddScene(gridScenes, 7, "sc_candle", false, Color.FromArgb(0xCC, 0x55, 0), Color.FromArgb(0xFF, 0x99, 0), Color.FromArgb(0xFF, 0xCC, 0x44));
            AddScene(gridScenes, 8, "sc_rainbow", false, Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta);
            AddScene(gridScenes, 9, "sc_thunder", false, Color.FromArgb(0, 0x11, 0x33), Color.FromArgb(0x44, 0x55, 0x66), Color.FromArgb(0x66, 0x88, 0xBB));
            AddScene(gridScenes, 10, "sc_party2", false, Color.FromArgb(0xFF, 0, 0x99), Color.FromArgb(0xFF, 0x66, 0));
            AddScene(gridScenes, 11, "sc_party", false, Color.FromArgb(0, 0xFF, 0xCC), Color.FromArgb(0xFF, 0, 0xFF));
            cardScenes.Controls.Add(gridScenes);
            sldSpeed = new SliderRow("", 1, 10, null);
            sldSpeed.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setambientspeed", sldSpeed.Value), false);
            cardScenes.Controls.Add(sldSpeed);
            sldIntensity = new SliderRow("", 1, 100, null);
            sldIntensity.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setambientintensity", sldIntensity.Value), false);
            cardScenes.Controls.Add(sldIntensity);

            // Health scenes 12-15
            cardHealth = AddCard();
            AddScene(gridHealth, 12, "sc_gamma40", true, Color.FromArgb(0, 0x11, 0x66), Color.FromArgb(0, 0x44, 0xCC), Color.FromArgb(0, 0x11, 0x66));
            AddScene(gridHealth, 13, "sc_alpha10", true, Color.FromArgb(0, 0x33, 0x99), Color.FromArgb(0x66, 0x99, 0xFF), Color.FromArgb(0, 0x33, 0x99));
            AddScene(gridHealth, 14, "sc_gamma34", true, Color.FromArgb(0x66, 0, 0), Color.FromArgb(0xCC, 0, 0), Color.FromArgb(0x66, 0, 0));
            AddScene(gridHealth, 15, "sc_redevening", false, Color.FromArgb(0x33, 0, 0), Color.FromArgb(0x88, 0, 0), Color.FromArgb(0x33, 0, 0));
            cardHealth.Controls.Add(gridHealth);
            sldHealthDepth = new SliderRow("", 1, 100, null);
            sldHealthDepth.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setambienthealthintensity", sldHealthDepth.Value), false);
            cardHealth.Controls.Add(sldHealthDepth);

            // Colours of a phone (AmbiBack Cam 0.2): the same settings as on its Light page
            cardPhoneColors = AddCard();
            sldSaturation = new SliderRow("", 0, 200, v => v + " %");
            sldSaturation.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setphonesaturation", sldSaturation.Value), false);
            cardPhoneColors.Controls.Add(sldSaturation);
            sldWarmth = new SliderRow("", -50, 50, v => v > 0 ? "+" + v : v.ToString());
            sldWarmth.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setphonewarmth", sldWarmth.Value), false);
            cardPhoneColors.Controls.Add(sldWarmth);
            tglAutoBlack.CheckedChanged += async (s, e) =>
            {
                if (updatingUi) return;
                sldBlack.Enabled = !tglAutoBlack.Checked;
                await RunAsync(() => api.SetParamAsync("setphoneautoblack", tglAutoBlack.Checked ? 1 : 0), false);
            };
            cardPhoneColors.Controls.Add(tglAutoBlack);
            sldBlack = new SliderRow("", 0, 64, null);
            sldBlack.Committed += async (s, e) => await RunAsync(() => api.SetParamAsync("setphoneblacklevel", sldBlack.Value), false);
            cardPhoneColors.Controls.Add(sldBlack);

            // Status
            cardStatus = AddCard();
            metrics.Add("wifi", "");
            metrics.Add("ledfps", "");
            metrics.Add("netfps", "");
            metrics.Add("heap", "");
            metrics.Add("uptime", "");
            metrics.Add("network", "");
            metrics.Add("firmware", "");
            cardStatus.Controls.Add(metrics);

            foreach (var row in new[] { sldBrightness, sldSpeed, sldIntensity, sldHealthDepth, sldSaturation, sldWarmth, sldBlack }) row.Height = 36;
            tglPower.Height = tglAutoBlack.Height = 32;

            quickScroll.Layout += (s, e) => LayoutQuick();
            statusTimer.Tick += async (s, e) => await PollStatusAsync();
            ShowQuickState(L.T("q_connecting"), false);
        }

        private SectionCard AddCard()
        {
            var card = new SectionCard("") { Visible = false };
            cards.Add(card);
            quickScroll.Controls.Add(card);
            return card;
        }

        private void AddScene(TileGrid grid, int value, string key, bool flickers, params Color[] gradient)
        {
            var tile = new SceneTile(key, gradient) { Value = value, Flickers = flickers, Tag = key };
            tile.Click += async (s, e) => await ChooseSceneAsync(tile);
            grid.Controls.Add(tile);
        }

        /// <summary>Stacks the cards in the scroll panel; up to 720 pixels wide, centered.</summary>
        private void LayoutQuick()
        {
            int margin = Px(16), gap = Px(12);
            int avail = quickScroll.ClientSize.Width - 2 * margin;
            int w = Math.Min(avail, Px(760));
            int x = margin + Math.Max(0, (avail - w) / 2);
            int y = margin + quickScroll.AutoScrollPosition.Y;
            int scaledRow = Px(36);
            foreach (var row in new Control[] { sldBrightness, sldSpeed, sldIntensity, sldHealthDepth, sldSaturation, sldWarmth, sldBlack }) row.Height = scaledRow;
            tglPower.Height = tglAutoBlack.Height = Px(32);
            foreach (var card in cards)
            {
                if (!card.Visible) continue;
                card.Width = w;
                card.PerformLayout();
                card.SetBounds(x, y, w, card.NeededHeight());
                card.PerformLayout();
                y += card.Height + gap;
            }
            lblQuickState.SetBounds(margin, margin + Px(40), Math.Max(10, avail), Px(60));
            btnRetry.SetBounds((quickScroll.ClientSize.Width - Px(120)) / 2, lblQuickState.Bottom + Px(8), Px(120), Px(32));
            quickScroll.AutoScrollMinSize = new Size(0, y - quickScroll.AutoScrollPosition.Y + margin - gap);
        }

        private void ApplyTexts()
        {
            Text = L.T("dev_title");
            btnReload.Text = L.T("dev_reload");
            btnClose.Text = L.T("close");
            tabQuick.Text = L.T("q_tab_control");
            tabFull.Text = L.T("q_tab_full");
            tabWeb.Text = L.T("q_tab_web");
            btnRetry.Text = L.T("q_retry");

            cardPower.Title = L.T("q_power");
            tglPower.Text = L.T("q_leds");
            rbAmbient.Text = L.T("q_mode_ambient");
            rbVideo.Text = L.T("q_mode_video");
            rbCam.Text = L.T("q_mode_cam");
            cardBrightness.Title = L.T("q_brightness");
            sldBrightness.Title = L.T("q_brightness");
            cardColor.Title = L.T("q_color");
            cardColor.Subtitle = L.T("q_color_desc");
            cardScenes.Title = L.T("q_scenes");
            cardScenes.Subtitle = L.T("q_scenes_desc");
            sldSpeed.Title = L.T("q_speed");
            sldIntensity.Title = L.T("q_intensity");
            cardHealth.Title = L.T("q_health");
            cardHealth.Subtitle = L.T("q_health_desc");
            sldHealthDepth.Title = L.T("q_health_depth");
            cardPhoneColors.Title = L.T("q_phone_colors");
            cardPhoneColors.Subtitle = L.T("q_phone_colors_desc");
            sldSaturation.Title = L.T("q_saturation");
            sldWarmth.Title = L.T("q_warmth");
            tglAutoBlack.Text = L.T("q_auto_black");
            sldBlack.Title = L.T("q_black_level");
            cardStatus.Title = L.T("q_status");
            metrics.Rename("wifi", L.T("q_st_wifi"));
            metrics.Rename("ledfps", L.T("q_st_ledfps"));
            metrics.Rename("netfps", L.T("q_st_netfps"));
            metrics.Rename("heap", L.T("q_st_heap"));
            metrics.Rename("uptime", L.T("q_st_uptime"));
            metrics.Rename("network", L.T("q_st_network"));
            metrics.Rename("firmware", L.T("q_st_firmware"));
            foreach (var grid in new[] { gridColors, gridScenes, gridHealth })
                foreach (Control c in grid.Controls)
                    if (c.Tag is string) { c.Text = L.T((string)c.Tag); c.AccessibleName = c.Text; }
        }
        #endregion

        #region Loading
        private void frmDeviceAmbiBack_Load(object sender, EventArgs e)
        {
            if (Owner != null) Icon = Owner.Icon;
            Rectangle work = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Px(560), Px(480));
            Size = new Size(Math.Min(Px(900), work.Width), Math.Min(Px(780), work.Height));
            if (Owner != null)
                Location = new Point(
                    Math.Max(work.Left, Math.Min(work.Right - Width, Owner.Left + (Owner.Width - Width) / 2)),
                    Math.Max(work.Top, Math.Min(work.Bottom - Height, Owner.Top + (Owner.Height - Height) / 2)));
            LayoutHeader();
            if (abDevice == null || abDevice.GetIPAddress() == null)
            {
                ShowQuickState(L.T("q_no_address"), false);
                return;
            }
            host = abDevice.HttpHost;
            api = new AmbiBackApi(host);
            UpdateHeader();
            var ignored = LoadQuickControlAsync();
        }

        private void UpdateHeader()
        {
            lblTitle.Text = abDevice.GetDeviceName();
            var parts = new List<string> { host };
            if (!string.IsNullOrEmpty(abDevice.FirmwareVersion)) parts.Add(L.F("q_firmware", abDevice.FirmwareVersion));
            parts.Add(abDevice.IsSerial() ? L.F("st_usb", abDevice.szSerialPort) : abDevice.IsOnline() ? L.T("st_online") : L.T("st_offline"));
            lblSub.Text = string.Join("  ·  ", parts);
        }

        private void ShowQuickState(string text, bool retry)
        {
            foreach (var c in cards) c.Visible = false;
            lblQuickState.Text = text;
            lblQuickState.Visible = true;
            btnRetry.Visible = retry;
            quickScroll.PerformLayout();
        }

        private async Task LoadQuickControlAsync()
        {
            ShowQuickState(L.F("q_connecting_to", host), false);
            Dictionary<string, string> p;
            try
            {
                p = await api.GetParametersAsync(closing.Token);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                ShowQuickState(L.F("q_load_failed", host, ex.Message), true);
                return;
            }
            if (IsDisposed) return;
            ApplyParameters(p);
            lblQuickState.Visible = false;
            btnRetry.Visible = false;
            cardPower.Visible = cardBrightness.Visible = cardStatus.Visible = true;
            cardColor.Visible = cardScenes.Visible = cardHealth.Visible = !hasCamera;
            cardPhoneColors.Visible = hasPhoneColors;
            quickScroll.PerformLayout();
            await PollStatusAsync();
            if (tabs.SelectedTab == tabQuick) statusTimer.Start();
        }

        private void ApplyParameters(Dictionary<string, string> p)
        {
            updatingUi = true;
            try
            {
                // Only camera controllers report cammode (the web UI decides it the same way)
                hasCamera = p.ContainsKey("cammode");
                rbAmbient.Visible = rbVideo.Visible = !hasCamera;
                rbCam.Visible = hasCamera;
                gridModes.Visible = true;
                lastOnMode = hasCamera ? AmbiBackApi.ModeCam : AmbiBackApi.ModeAmbient;

                string version = AmbiBackApi.GetString(p, "deviceversion");
                if (!string.IsNullOrEmpty(version) && version != abDevice.FirmwareVersion)
                {
                    abDevice.FirmwareVersion = version;
                    UpdateHeader();
                }
                metrics.Set("firmware", string.IsNullOrEmpty(version) ? abDevice.FirmwareVersion : version);

                sldBrightness.Value = AmbiBackApi.GetInt(p, "brightness", 255);
                sldSpeed.Value = AmbiBackApi.GetInt(p, "ambientspeed", 5);
                sldIntensity.Value = AmbiBackApi.GetInt(p, "ambientintensity", 50);
                sldHealthDepth.Value = AmbiBackApi.GetInt(p, "ambienthealthintensity", 80);
                // A phone with AmbiBack Cam 0.2 or newer reports its colours
                hasPhoneColors = p.ContainsKey("phonesaturation");
                if (hasPhoneColors)
                {
                    sldSaturation.Value = AmbiBackApi.GetInt(p, "phonesaturation", 100);
                    sldWarmth.Value = AmbiBackApi.GetInt(p, "phonewarmth", 0);
                    sldBlack.Value = AmbiBackApi.GetInt(p, "phoneblacklevel", 0);
                    tglAutoBlack.Checked = AmbiBackApi.GetInt(p, "phoneautoblack", 0) == 1;
                    sldBlack.Enabled = !tglAutoBlack.Checked;
                }
                foreach (var s in new[] { sldBrightness, sldSpeed, sldIntensity, sldHealthDepth, sldSaturation, sldWarmth, sldBlack }) s.ResetCommitted();
                SetPreset(AmbiBackApi.GetInt(p, "ambientpreset", 0));
                ApplyMode(AmbiBackApi.GetInt(p, "ledmode", AmbiBackApi.ModeAmbient));
            }
            finally
            {
                updatingUi = false;
            }
        }

        private async Task PollStatusAsync()
        {
            if (api == null || commandsRunning > 0 || IsDisposed) return;
            Dictionary<string, string> s;
            try
            {
                s = await api.GetStatusAsync(closing.Token);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !closing.IsCancellationRequested) ShowMessage(L.F("q_status_failed", ex.Message), true);
                return;
            }
            if (IsDisposed || commandsRunning > 0) return;
            if (messageFromStatus) lblMessage.Visible = false;
            int rssi = AmbiBackApi.GetInt(s, "wifirssi", 0);
            metrics.Set("wifi", rssi != 0 ? rssi + " dBm" : null);
            metrics.Set("ledfps", AmbiBackApi.GetString(s, "ledfps"));
            metrics.Set("netfps", AmbiBackApi.GetString(s, "netfps"));
            metrics.Set("heap", FormatBytes(AmbiBackApi.GetLong(s, "freeheap", 0)));
            long up = AmbiBackApi.GetLong(s, "uptime", -1);
            metrics.Set("uptime", up >= 0 ? FormatUptime(up) : null);
            metrics.Set("network", AmbiBackApi.GetString(s, "wifinetwork"));
            int mode = AmbiBackApi.ModeFromName(AmbiBackApi.GetString(s, "modestatus"));
            if (mode >= 0)
            {
                updatingUi = true;
                try { ApplyMode(mode); }
                finally { updatingUi = false; }
            }
            // The firmware goes back to Video while a source (this PC, a TV app ...) streams to it
            int netFps = AmbiBackApi.GetInt(s, "netfps", 0);
            if (mode == AmbiBackApi.ModeVideo && netFps > 0 && DateTime.Now < ambientWantedUntil)
            {
                ambientWantedUntil = DateTime.MinValue;
                ShowMessage(L.F("q_video_busy", netFps));
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return null;
            if (bytes >= 1024 * 1024) return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
            return (bytes / 1024) + " KB";
        }

        private static string FormatUptime(long seconds)
        {
            var t = TimeSpan.FromSeconds(seconds);
            if (t.TotalDays >= 1) return L.F("q_uptime_days", (int)t.TotalDays, t.Hours);
            if (t.TotalHours >= 1) return L.F("q_uptime_hours", t.Hours, t.Minutes);
            return L.F("q_uptime_minutes", Math.Max(0, t.Minutes));
        }
        #endregion

        #region State in the controls
        private void ApplyMode(int mode)
        {
            ledMode = mode;
            tglPower.Checked = mode != AmbiBackApi.ModeOff;
            if (mode != AmbiBackApi.ModeOff) lastOnMode = mode;
            rbAmbient.Checked = mode == AmbiBackApi.ModeAmbient;
            rbVideo.Checked = mode == AmbiBackApi.ModeVideo;
            rbCam.Checked = mode == AmbiBackApi.ModeCam;
            if (mode == AmbiBackApi.ModeOff)
                foreach (var rb in new[] { rbAmbient, rbVideo, rbCam }) rb.Checked = false;
            UpdateSceneSelection();
        }

        private void SetPowerSilently(bool on)
        {
            bool old = updatingUi;
            updatingUi = true;
            try { tglPower.Checked = on; }
            finally { updatingUi = old; }
        }

        private void SetPreset(int value)
        {
            preset = value;
            UpdateSceneSelection();
        }

        /// <summary>A scene is shown as selected while the device runs Ambient with it.</summary>
        private void UpdateSceneSelection()
        {
            bool ambient = ledMode == AmbiBackApi.ModeAmbient;
            foreach (var grid in new[] { gridScenes, gridHealth })
                foreach (Control c in grid.Controls)
                {
                    var t = c as SceneTile;
                    if (t != null) t.Selected = ambient && t.Value == preset;
                }
        }

        private void ShowMessage(string text, bool fromStatus = false)
        {
            lblMessage.Text = text;
            lblMessage.Padding = new Padding(Px(12), Px(6), Px(12), Px(6));
            int width = Math.Max(Px(100), ClientSize.Width - Px(24));
            lblMessage.Height = Math.Max(Px(32), TextRenderer.MeasureText(text, lblMessage.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak).Height + Px(12));
            lblMessage.Visible = true;
            messageFromStatus = fromStatus;
        }
        #endregion

        #region Commands
        private Color lastColor = Color.FromArgb(255, 147, 41);

        private async Task SetColorAsync(Color color)
        {
            lastColor = color;
            ambientWantedUntil = DateTime.Now.AddSeconds(15);
            updatingUi = true;
            try
            {
                SetPreset(0);
                ApplyMode(AmbiBackApi.ModeAmbient);
            }
            finally { updatingUi = false; }
            await RunAsync(async () =>
            {
                await api.SetModeAsync(AmbiBackApi.ModeAmbient);
                await api.SetParamAsync("setambientpreset", 0);
                await api.SetColorAsync(color);
            }, true);
        }

        private async Task ChooseSceneAsync(SceneTile tile)
        {
            if (tile.Flickers && !flickerAcknowledged)
            {
                var answer = MessageBox.Show(this, L.F("q_flicker_text", tile.Text), L.T("q_flicker_title"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.OK) return;
                flickerAcknowledged = true;
            }
            ambientWantedUntil = DateTime.Now.AddSeconds(15);
            updatingUi = true;
            try
            {
                SetPreset(tile.Value);
                ApplyMode(AmbiBackApi.ModeAmbient);
            }
            finally { updatingUi = false; }
            await RunAsync(async () =>
            {
                await api.SetModeAsync(AmbiBackApi.ModeAmbient);
                await api.SetParamAsync("setambientpreset", tile.Value);
            }, true);
        }

        /// <summary>
        /// Sends a command. The controls keep the value the user chose; on an error the message is shown
        /// and the status is read again, so the controls show what the device really does.
        /// </summary>
        private async Task RunAsync(Func<Task> command, bool refreshAfter)
        {
            if (api == null) return;
            commandsRunning++;
            Cursor = Cursors.AppStarting;
            Exception error = null;
            try
            {
                await command();
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                commandsRunning--;
                if (commandsRunning == 0) Cursor = Cursors.Default;
            }
            if (IsDisposed) return;
            if (error != null)
            {
                CGlobals.DebugOutput("frmDeviceAmbiBack: command failed: " + error.Message);
                ShowMessage(L.F("q_command_failed", error.Message));
                await PollStatusAsync();
                return;
            }
            lblMessage.Visible = false;
            if (refreshAfter)
            {
                // The controller switches modes asynchronously
                await Task.Delay(800);
                await PollStatusAsync();
            }
        }
        #endregion

        #region Tabs with web views
        private void OnTabChanged()
        {
            if (tabs.SelectedTab == tabQuick)
            {
                if (api != null && cardPower.Visible) { statusTimer.Start(); var ignored = PollStatusAsync(); }
            }
            else
            {
                statusTimer.Stop();
            }
            if (host == null) return;
            if (tabs.SelectedTab == tabFull && !fullLoaded) { fullLoaded = true; var ignored = OpenFullControlAsync(); }
            if (tabs.SelectedTab == tabWeb && !webLoaded) { webLoaded = true; var ignored = OpenDevicePageAsync(); }
        }

        private void ReloadCurrentTab()
        {
            if (host == null) return;
            if (tabs.SelectedTab == tabQuick)
            {
                var ignored = LoadQuickControlAsync();
                return;
            }
            Control view = tabs.SelectedTab == tabFull ? fullView : webView;
            var edge = view as WebView2;
            if (edge != null && edge.CoreWebView2 != null) edge.CoreWebView2.Reload();
            else if (view is WebBrowser) ((WebBrowser)view).Refresh();
        }

        /// <summary>The AmbiBack web app shipped in the "webui" folder, served on the device's own origin.</summary>
        private async Task OpenFullControlAsync()
        {
            string folder = Path.Combine(Application.StartupPath, "webui");
            if (WebViewHost.RuntimeVersion == null || !File.Exists(Path.Combine(folder, "index.html")))
            {
                AddHint(tabFull, WebViewHost.RuntimeVersion == null ? L.T("q_no_webview") : L.T("q_no_webui"));
                return;
            }
            var edge = await CreateWebView2Async(tabFull);
            if (edge == null) { AddHint(tabFull, L.T("q_no_webview")); return; }
            fullView = edge;
            string prefix = "http://" + host + WebUiPath;
            edge.CoreWebView2.AddWebResourceRequestedFilter(prefix + "*", CoreWebView2WebResourceContext.All);
            edge.CoreWebView2.WebResourceRequested += (s, e) =>
            {
                try
                {
                    string path = new Uri(e.Request.Uri).AbsolutePath.Substring(WebUiPath.Length);
                    e.Response = WebUiResponse(edge.CoreWebView2.Environment, folder, path);
                }
                catch (Exception ex)
                {
                    CGlobals.DebugOutput(ex);
                }
            };
            // embed=1: the web app leaves out its own header, this dialog shows the device already
            edge.CoreWebView2.Navigate(prefix + "index.html?embed=1");
        }

        /// <summary>A file of the web app; index.html gets the flag that it runs on the device's origin.</summary>
        internal static CoreWebView2WebResourceResponse WebUiResponse(CoreWebView2Environment env, string folder, string path)
        {
            if (string.IsNullOrEmpty(path)) path = "index.html";
            string root = Path.GetFullPath(folder + Path.DirectorySeparatorChar);
            string file = Path.GetFullPath(Path.Combine(root, Uri.UnescapeDataString(path).Replace('/', Path.DirectorySeparatorChar)));
            if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                return env.CreateWebResourceResponse(null, 404, "Not Found", "");
            byte[] data = File.ReadAllBytes(file);
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext == ".html")
            {
                string html = Encoding.UTF8.GetString(data);
                const string flag = "<script>window.__AMBIBACK_SAME_ORIGIN__=true;window.__AMBIBACK_PC__=true;</script>";
                int at = html.IndexOf("<script", StringComparison.OrdinalIgnoreCase);
                html = at >= 0 ? html.Insert(at, flag + "\n    ") : html.Replace("</head>", flag + "</head>");
                data = Encoding.UTF8.GetBytes(html);
            }
            string type;
            switch (ext)
            {
                case ".html": type = "text/html; charset=utf-8"; break;
                case ".js": type = "text/javascript; charset=utf-8"; break;
                case ".css": type = "text/css; charset=utf-8"; break;
                case ".svg": type = "image/svg+xml"; break;
                case ".png": type = "image/png"; break;
                case ".json": case ".webmanifest": type = "application/json"; break;
                default: type = "application/octet-stream"; break;
            }
            return env.CreateWebResourceResponse(new MemoryStream(data), 200, "OK",
                "Content-Type: " + type + "\r\nCache-Control: no-cache");
        }

        /// <summary>The page the controller serves itself (http://address/).</summary>
        private async Task OpenDevicePageAsync()
        {
            var uri = new Uri("http://" + host + "/");
            var edge = WebViewHost.RuntimeVersion != null ? await CreateWebView2Async(tabWeb) : null;
            if (edge != null)
            {
                webView = edge;
                edge.CoreWebView2.Navigate(uri.ToString());
                return;
            }
            try
            {
                // No WebView2 runtime: the old Internet Explorer control as fallback
                var ie = new WebBrowser { Dock = DockStyle.Fill, ScriptErrorsSuppressed = true };
                tabWeb.Controls.Add(ie);
                webView = ie;
                ie.Navigate(uri);
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
                AddHint(tabWeb, L.T("q_no_webview"));
            }
        }

        private async Task<WebView2> CreateWebView2Async(TabPage page)
        {
            var edge = new WebView2 { Dock = DockStyle.Fill };
            page.Controls.Add(edge);
            try
            {
                await WebViewHost.InitAsync(edge);
                return IsDisposed ? null : edge;
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
                page.Controls.Remove(edge);
                edge.Dispose();
                return null;
            }
        }

        private void AddHint(TabPage page, string text)
        {
            var link = new LinkLabel
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = text + "\n\n" + L.T("q_open_browser"),
                ForeColor = Theme.SecondaryText,
                LinkColor = Theme.Accent,
            };
            string open = L.T("q_open_browser");
            link.LinkArea = new LinkArea(link.Text.Length - open.Length, open.Length);
            link.LinkClicked += (s, e) =>
            {
                try { Process.Start("http://" + host + "/"); }
                catch (Exception ex) { CGlobals.DebugOutput(ex); }
            };
            page.Controls.Add(link);
        }
        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                statusTimer.Dispose();
                closing.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
