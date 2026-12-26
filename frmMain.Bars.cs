using System;
using System.Drawing;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>Rows of the Device tab for two light bars that are one device (<see cref="CDeviceGovee.ModeTwoBars"/>).</summary>
    public partial class frmMain
    {
        private Label[] barLabels;
        private Control[] barControls;
        private ComboBox cbBarSegments;
        private CheckBox chkBarsSwapped, chkLeftFlipped, chkRightFlipped;
        private Button btnBarTest;
        private Label lblBarTest;
        private bool barRows, barCountRow, barsLoading;

        private void InitBarRows()
        {
            cbBarSegments = new ComboBox { Name = "cbBarSegments", DropDownStyle = ComboBoxStyle.DropDownList };
            for (int i = 1; i <= CDeviceGovee.MaxBarSegments; i++) cbBarSegments.Items.Add(i.ToString());
            chkBarsSwapped = new CheckBox { Name = "chkBarsSwapped" };
            chkLeftFlipped = new CheckBox { Name = "chkLeftFlipped" };
            chkRightFlipped = new CheckBox { Name = "chkRightFlipped" };
            btnBarTest = new Button { Name = "btnBarTest" };
            Theme.StyleSecondary(btnBarTest);
            btnBarTest.Click += (s, e) => (currentSelectedDevice as CDeviceGovee)?.ShowBarTest();
            lblBarTest = new Label { AutoSize = false, TextAlign = ContentAlignment.TopLeft };
            // The test first: it shows which of the rows below is needed
            barControls = new Control[] { btnBarTest, lblBarTest, chkBarsSwapped, chkLeftFlipped, chkRightFlipped, cbBarSegments };
            barLabels = new Label[barControls.Length];
            for (int i = 0; i < barControls.Length; i++)
            {
                barLabels[i] = new Label { TextAlign = lblConnectionType.TextAlign, Visible = false, TabIndex = cbConnectionType.TabIndex + 1 + 2 * i };
                barControls[i].Visible = false;
                barControls[i].TabIndex = cbConnectionType.TabIndex + 2 + 2 * i;
                tabAdvanced.Controls.Add(barLabels[i]);
                tabAdvanced.Controls.Add(barControls[i]);
            }
            cbBarSegments.SelectedIndexChanged += (s, e) => StoreBars();
            chkBarsSwapped.CheckedChanged += (s, e) => StoreBars();
            chkLeftFlipped.CheckedChanged += (s, e) => StoreBars();
            chkRightFlipped.CheckedChanged += (s, e) => StoreBars();
            ApplyBarTexts();
        }

        private void ApplyBarTexts()
        {
            if (barControls == null) return;
            string[] labels = { "bars_test", null, "bars_sides", "bars_left", "bars_right", "bars_segments" };
            for (int i = 0; i < barLabels.Length; i++) barLabels[i].Text = labels[i] == null ? "" : L.T(labels[i]);
            btnBarTest.Text = L.T("bars_test_button");
            lblBarTest.Text = L.F("bars_test_hint", CDeviceGovee.BarTestSeconds);
            chkBarsSwapped.Text = L.T("bars_swap");
            chkLeftFlipped.Text = chkRightFlipped.Text = L.T("bars_flip");
            cbBarSegments.AccessibleName = L.T("bars_segments");
            chkBarsSwapped.AccessibleName = L.T("bars_swap");
            chkLeftFlipped.AccessibleName = L.T("bars_left") + ": " + L.T("bars_flip");
            chkRightFlipped.AccessibleName = L.T("bars_right") + ": " + L.T("bars_flip");
        }

        /// <summary>Fills the rows for the device; without two bars they are hidden by the next layout.</summary>
        private void ShowBarRows(CDeviceLedStrip strip)
        {
            if (barControls == null) return;
            var govee = strip as CDeviceGovee;
            barRows = govee != null && govee.TwoBars;
            if (!barRows) return;
            // Known model with the right count: nothing to set in Easy
            barCountRow = govee.BarSegments != CDeviceGovee.BarSegmentsOf(govee.Sku);
            for (int i = 0; i < barControls.Length; i++)
            {
                barLabels[i].Bounds = lblConnectionType.Bounds;
                barLabels[i].Font = lblConnectionType.Font;
                barLabels[i].ForeColor = lblConnectionType.ForeColor;
                barControls[i].Bounds = cbConnectionType.Bounds;
                barControls[i].Anchor = cbConnectionType.Anchor;
                barControls[i].Font = cbConnectionType.Font;
                barControls[i].ForeColor = cbConnectionType.ForeColor;
            }
            lblBarTest.Height = Px(34);
            lblBarTest.ForeColor = Theme.SecondaryText;
            btnBarTest.Height = Px(28);
            cbBarSegments.FlatStyle = cbConnectionType.FlatStyle;
            cbBarSegments.BackColor = cbConnectionType.BackColor;
            barsLoading = true;
            cbBarSegments.SelectedIndex = govee.BarSegments - 1;
            chkBarsSwapped.Checked = govee.BarsSwapped;
            chkLeftFlipped.Checked = govee.LeftBarFlipped;
            chkRightFlipped.Checked = govee.RightBarFlipped;
            barsLoading = false;
        }

        private void PlaceBarRows(ref int y)
        {
            if (barControls == null) return;
            for (int i = 0; i < barControls.Length; i++) PlaceRow(barLabels[i], barControls[i], barRows && (barControls[i] != cbBarSegments || advancedMode || barCountRow), ref y);
        }

        private void StoreBars()
        {
            if (barsLoading || !(currentSelectedDevice is CDeviceGovee govee) || !govee.TwoBars) return;
            govee.BarSegments = (byte)(cbBarSegments.SelectedIndex + 1);
            govee.BarsSwapped = chkBarsSwapped.Checked;
            govee.LeftBarFlipped = chkLeftFlipped.Checked;
            govee.RightBarFlipped = chkRightFlipped.Checked;
            selectedAmbiScreen?.Invalidate();   // the arrows next to the picture
        }
    }
}
