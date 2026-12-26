using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>
    /// Easy mode: a few levels to click instead of the sliders. A level sets the slider, which is hidden
    /// meanwhile, so both modes write the same values. A value between the levels marks none of them.
    /// </summary>
    public partial class frmMain
    {
        private class LevelRow
        {
            public string Key;              // text of the label
            public string[] Names;          // texts of the levels
            public TrackBar[] Sliders;      // more than one: color tone
            public Func<CDevice, int[][]> Values;   // per level one value per slider; null: the device has no such setting
            public int Tolerance = 1;       // a controller stores 255 steps, so percent come back rounded
            public Label Label;
            public Panel Panel;
            public RadioButton[] Buttons;
            public int[][] Current;
            public int Selected = -1;
        }

        private readonly List<LevelRow> deviceLevels = new List<LevelRow>(), colorLevels = new List<LevelRow>();
        private LevelRow lightLevels;
        private Label lblDeviceLevelHint, lblColorLevelHint;
        private bool syncingLevels;

        /// <summary>The levels of one setting; the same for every device unless it depends on the default of the device.</summary>
        internal static class Levels
        {
            public static readonly int[] Light = { 25, 50, 75, 100 };
            public static readonly int[] Brightness = { 40, 70, 100 };
            public static readonly int[] Boost = { 0, 15, 30, 50, 75 };
            public static readonly int[] Gain = { 100, 130, 170, 230, 300 };
            public static readonly int[] Minimum = { 0, 5, 10, 20, 30 };
            /// <summary>Red, green and blue in percent: warm, neutral, cool.</summary>
            public static readonly int[][] Tone = { new[] { 100, 88, 70 }, new[] { 100, 100, 100 }, new[] { 85, 93, 100 } };

            /// <summary>Off, light, medium, strong, max in ms. A controller fades between two frames and takes at most 500 ms.</summary>
            public static int[] Smoothing(CDevice device)
            {
                return device is CDeviceAmbiBack ? new[] { 10, 50, 150, 300, 500 } : new[] { 0, 100, 250, 500, 800 };
            }

            /// <summary>Narrow, normal, wide in percent of the picture; normal is the default of the device.</summary>
            public static int[] Area(CDevice device)
            {
                // Hue areas and panels: size of the region around each lamp, not the depth of an edge
                return device is CDeviceHueEntertainment || device is CDeviceNanoleaf ? new[] { 15, 25, 40 }
                    : device is CDeviceAmbiBack ? new[] { 6, 10, 20 } : new[] { 8, 15, 25 };
            }

            /// <summary>Index of the level these values belong to, -1 for values between the levels.</summary>
            public static int Find(int[][] levels, int[] values, int tolerance)
            {
                return Array.FindIndex(levels, l =>
                {
                    for (int i = 0; i < l.Length; i++)
                        if (Math.Abs(l[i] - values[i]) > tolerance) return false;
                    return true;
                });
            }
        }

        private static int[][] Single(int[] values)
        {
            return Array.ConvertAll(values, v => new[] { v });
        }

        private void InitLevels()
        {
            string[] strength = { "level_off", "level_light", "level_medium", "level_strong", "level_max" };
            AddLevels(colorLevels, tabMain, "lbl_level_brightness", new[] { "level_dim", "level_medium", "level_full" },
                d => d.EditMaxBrightnessPercent ? Single(Levels.Brightness) : null, tbMaxBrightness);
            AddLevels(colorLevels, tabMain, "lbl_level_boost", new[] { "level_normal", "level_light", "level_medium", "level_strong", "level_max" },
                d => d.EditColorBoostPercent ? Single(Levels.Boost) : null, tbColorBoost);
            AddLevels(colorLevels, tabMain, "lbl_level_gain", strength,
                d => d.EditValueGainPercent ? Single(Levels.Gain) : null, tbValueGain);
            AddLevels(colorLevels, tabMain, "lbl_level_minimum", strength,
                d => d.EditMinimumLuminosityPercent ? Single(Levels.Minimum) : null, tbMinimumLuminosity);
            AddLevels(colorLevels, tabMain, "lbl_level_tone", new[] { "level_warm", "level_neutral", "level_cool" },
                d => d.EditColorRedPercent ? Levels.Tone : null, tbRed, tbGreen, tbBlue);
            AddLevels(deviceLevels, tabAdvanced, "lbl_smoothing", strength,
                d => d.EditFrameDelay ? Single(Levels.Smoothing(d)) : null, tbSmoothing).Tolerance = 10;
            // The PC group sets the area of its lights
            AddLevels(deviceLevels, tabAdvanced, "lbl_level_area", new[] { "level_narrow", "level_normal", "level_wide" },
                d => d is CDevicePhilipsHueLight ? null : Single(Levels.Area(d)), tbInnerPicture);

            lblDeviceLevelHint = new Label { AutoSize = true, ForeColor = Theme.SecondaryText, Visible = false };
            lblColorLevelHint = new Label { AutoSize = true, ForeColor = Theme.SecondaryText, Visible = false };
            tabAdvanced.Controls.Add(lblDeviceLevelHint);
            tabMain.Controls.Add(lblColorLevelHint);
            tabMain.Resize += (s, e) => LayoutColorTab();
        }

        private LevelRow AddLevels(List<LevelRow> rows, Control parent, string key, string[] names, Func<CDevice, int[][]> values, params TrackBar[] sliders)
        {
            var row = new LevelRow
            {
                Key = key,
                Names = names,
                Sliders = sliders,
                Values = values,
                Label = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Visible = false },
                Panel = new Panel { BackColor = Theme.Card, Visible = false },
                Buttons = new RadioButton[names.Length],
            };
            for (int i = 0; i < names.Length; i++)
            {
                int level = i;
                var rb = new RadioButton { AutoSize = false };
                Theme.StyleSegment(rb);
                rb.CheckedChanged += (s, e) => { if (rb.Checked) ChooseLevel(row, level); };
                row.Buttons[i] = rb;
                row.Panel.Controls.Add(rb);
            }
            row.Panel.Resize += (s, e) => LayoutSegments(row.Panel, row.Buttons);
            foreach (TrackBar tb in sliders) tb.ValueChanged += (s, e) => ShowLevel(row);
            parent.Controls.Add(row.Label);
            parent.Controls.Add(row.Panel);
            rows?.Add(row);
            return row;
        }

        /// <summary>Same width for all segments; neighbors share their border.</summary>
        private static void LayoutSegments(Panel panel, RadioButton[] buttons)
        {
            int n = buttons.Length, w = panel.ClientSize.Width + n - 1;
            for (int i = 0; i < n; i++)
                buttons[i].SetBounds(w * i / n - i, 0, w * (i + 1) / n - w * i / n, panel.ClientSize.Height);
        }

        private void ApplyLevelTexts()
        {
            if (lightLevels == null) return;
            var all = new List<LevelRow>(deviceLevels) { lightLevels };
            all.AddRange(colorLevels);
            foreach (LevelRow row in all)
            {
                row.Label.Text = row.Panel.AccessibleName = L.T(row.Key);
                for (int i = 0; i < row.Buttons.Length; i++) row.Buttons[i].Text = L.T(row.Names[i]);
            }
            lblDeviceLevelHint.Text = lblColorLevelHint.Text = L.T("level_own");
            ShowLightLevel();
        }

        /// <summary>A level was clicked: the slider takes its value and hands it to the device.</summary>
        private void ChooseLevel(LevelRow row, int level)
        {
            if (syncingLevels || row.Current == null) return;
            for (int i = 0; i < row.Sliders.Length; i++) ShowValue(row.Sliders[i], row.Current[level][i]);
            ShowLevel(row);
            LayoutLevels();
        }

        /// <summary>Marks the level that belongs to the sliders, or none.</summary>
        private void ShowLevel(LevelRow row)
        {
            if (row.Current == null) return;
            row.Selected = Levels.Find(row.Current, Array.ConvertAll(row.Sliders, tb => tb.Value), row.Tolerance);
            bool before = syncingLevels;
            syncingLevels = true;
            for (int i = 0; i < row.Buttons.Length; i++) row.Buttons[i].Checked = i == row.Selected;
            // Without a marked level the group must still be reachable with the Tab key
            if (row.Selected < 0) row.Buttons[0].TabStop = true;
            syncingLevels = before;
        }

        /// <summary>The levels of the selected device; called when its values are in the sliders.</summary>
        private void ShowLevels()
        {
            CDevice device = currentSelectedDevice;
            foreach (List<LevelRow> rows in new[] { deviceLevels, colorLevels })
                foreach (LevelRow row in rows)
                {
                    row.Current = device == null ? null : row.Values(device);
                    ShowLevel(row);
                }
            LayoutLevels();
        }

        private void LayoutLevels()
        {
            LayoutColorTab();
            PlaceDeviceCard();
        }

        /// <summary>Places the rows of one tab; returns true when a value lies between the levels.</summary>
        private bool PlaceLevels(List<LevelRow> rows, Label hint, int right, ref int y)
        {
            bool own = false;
            int left = lblConnectionType.Left, box = cbConnectionType.Left, h = Px(28);
            foreach (LevelRow row in rows)
            {
                bool show = !advancedMode && row.Current != null;
                row.Label.Visible = row.Panel.Visible = show;
                if (!show) continue;
                row.Label.SetBounds(left, y, box - left - Px(4), h);
                row.Panel.SetBounds(box, y, Math.Max(Px(150), right - box), h);
                y += h + Px(8);
                own |= row.Selected < 0;
            }
            hint.Visible = own;
            if (own)
            {
                hint.MaximumSize = new Size(Math.Max(Px(150), right - box), 0);
                hint.Location = new Point(box - Px(3), y);
                y = hint.Bottom + Px(8);
            }
            return own;
        }

        /// <summary>Colors tab. Easy: the levels. Expert: the sliders as designed.</summary>
        private void LayoutColorTab()
        {
            if (lblColorLevelHint == null) return;
            tabMain.SuspendLayout();
            foreach (Control c in tabMain.Controls)
                if (c != lblColorLevelHint && !colorLevels.Exists(r => r.Label == c || r.Panel == c))
                    c.Visible = advancedMode;
            int y = Px(12) + tabMain.AutoScrollPosition.Y;
            PlaceLevels(colorLevels, lblColorLevelHint, tabMain.ClientSize.Width - Px(16), ref y);
            tabMain.ResumeLayout();
        }

        #region Light page
        /// <summary>Brightness of all lamps: the slider in Expert, four levels in Easy.</summary>
        private void InitLightLevels()
        {
            lightLevels = AddLevels(null, pnlLight, "light_brightness", new[] { "level_dim", "level_medium", "level_bright", "level_full" }, null, tbLight);
            lightLevels.Tolerance = 0;
            lightLevels.Current = Single(Levels.Light);
            tbLight.ValueChanged += (s, e) => ShowLightLevel();
            ShowLevel(lightLevels);
        }

        /// <summary>A value set with the slider, which no level stands for, is shown in words.</summary>
        private void ShowLightLevel()
        {
            string text = lightLevels.Selected < 0 ? L.F("level_own_light", tbLight.Value) : "";
            bool changed = (lblLightLevelHint.Text.Length > 0) != (text.Length > 0);
            lblLightLevelHint.Text = text;
            if (changed && !advancedMode) LayoutPage();
        }
        #endregion
    }
}
