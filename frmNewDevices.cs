using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AmbiBack
{
    /// <summary>Asks for new devices which monitor they follow, and for lamps with one color where they stand.</summary>
    public class frmNewDevices : Form
    {
        internal class Row
        {
            public CDevice Device;
            public ComboBox Monitor;
            /// <summary>Null for strips: they have their layout.</summary>
            public ComboBox Place;
        }

        internal readonly List<Row> Rows = new List<Row>();
        private readonly List<List<AmbiMonitor>> choices;
        private readonly Button cmdOK = new Button();
        private readonly Button cmdCancel = new Button();

        /// <summary><paramref name="preselect"/>: the choice of monitors suggested for a device, -1 for none.</summary>
        internal frmNewDevices(List<CDevice> devices, List<List<AmbiMonitor>> choices, Func<CDevice, bool> canPlace, Func<CDevice, int> preselect, ImageList images)
        {
            this.choices = choices;
            Theme.ApplyForm(this);
            bool one = devices.Count == 1;
            Text = L.T("app");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;   // sizes are scaled with DialogStyle.Px

            int pad = Px(16), rowH = Px(44), comboW = Px(170);
            ClientSize = new Size(Px(620), Px(300));
            var title = new Label();
            Controls.Add(title);
            DialogStyle.Header(this, title, null, one ? L.T("new_heading_one") : L.F("new_heading", devices.Count));

            var intro = new Label { Text = L.T(one ? "new_intro_one" : "new_intro"), AutoSize = true, MaximumSize = new Size(ClientSize.Width - 2 * pad, 0), Location = new Point(pad, title.Bottom + pad) };
            Controls.Add(intro);

            var list = new Panel { BackColor = Theme.Card, BorderStyle = BorderStyle.FixedSingle, AutoScroll = true };
            list.Location = new Point(pad, intro.Bottom + Px(30));
            list.Size = new Size(ClientSize.Width - 2 * pad, Math.Min(6, devices.Count) * rowH + Px(6));
            Controls.Add(list);

            int right = list.ClientSize.Width - (devices.Count > 6 ? SystemInformation.VerticalScrollBarWidth : 0) - Px(8);
            int placeX = right - comboW, monitorX = placeX - Px(8) - comboW, y = Px(3);
            AddHeading(L.T("dev_monitor"), list.Left + monitorX, list.Top);
            if (devices.Exists(d => canPlace(d))) AddHeading(L.T("lamp_place"), list.Left + placeX, list.Top);

            foreach (CDevice device in devices)
            {
                var row = new Row { Device = device };
                string key = CGlobals.GetImageKey(device.GetDeviceType());
                if (images != null && images.Images.ContainsKey(key))
                    list.Controls.Add(new PictureBox { Image = images.Images[key], SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(Px(8), y + Px(10), Px(24), Px(24)) });
                list.Controls.Add(new Label
                {
                    Text = device.GetDeviceName(),
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Bounds = new Rectangle(Px(40), y, monitorX - Px(48), rowH),
                });

                row.Monitor = Box(monitorX, y + Px(9), comboW, L.T("dev_monitor") + ", " + device.GetDeviceName());
                foreach (List<AmbiMonitor> choice in choices) row.Monitor.Items.Add(frmMain.MonitorText(choice));
                row.Monitor.Items.Add(L.T("follows_none"));
                list.Controls.Add(row.Monitor);

                if (canPlace(device))
                {
                    row.Place = Box(placeX, y + Px(9), comboW, L.T("lamp_place") + ", " + device.GetDeviceName());
                    for (int i = 1; i < frmHueLamps.PlaceKeys.Length; i++) row.Place.Items.Add(L.T("hue_pos_" + frmHueLamps.PlaceKeys[i]));
                    row.Place.SelectedIndex = row.Place.Items.Count - 1;   // around the screen, as without a choice
                    list.Controls.Add(row.Place);
                }
                row.Monitor.SelectedIndexChanged += (s, e) =>
                {
                    if (row.Place != null) row.Place.Enabled = Chosen(row) != null;
                    cmdOK.Enabled = Rows.Exists(r => Chosen(r) != null);
                };
                Rows.Add(row);
                int suggested = preselect(device);
                row.Monitor.SelectedIndex = suggested >= 0 && suggested < choices.Count ? suggested : choices.Count;
                y += rowH;
            }

            var hint = new Label { Text = L.T("new_hint"), AutoSize = true, MaximumSize = new Size(ClientSize.Width - 2 * pad, 0), Location = new Point(pad, list.Bottom + Px(10)) };
            Theme.StyleHint(hint);
            Controls.Add(hint);

            Controls.Add(cmdOK);
            Controls.Add(cmdCancel);
            int bottom = hint.Bottom + pad;
            DialogStyle.Buttons(this, cmdOK, L.T("new_ok"), cmdCancel, bottom);
            cmdCancel.Text = L.T("new_later");
            cmdOK.DialogResult = DialogResult.OK;
            cmdCancel.DialogResult = DialogResult.Cancel;
            AcceptButton = cmdOK;
            CancelButton = cmdCancel;
            ClientSize = new Size(ClientSize.Width, bottom + cmdOK.Height + Px(14));
        }

        /// <summary>The monitors chosen for a device, null for none.</summary>
        internal List<AmbiMonitor> Chosen(Row row)
        {
            int i = row.Monitor.SelectedIndex;
            return i >= 0 && i < choices.Count ? choices[i] : null;
        }

        private int Px(int v) { return DialogStyle.Px(this, v); }

        private void AddHeading(string text, int left, int bottom)
        {
            var label = new Label { Text = text, AutoSize = true };
            Theme.StyleHint(label);
            Controls.Add(label);
            label.Location = new Point(left - Px(3), bottom - label.Height - Px(3));
        }

        private static ComboBox Box(int left, int top, int width, string name)
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(left, top), Width = width, AccessibleName = name };
        }
    }
}
