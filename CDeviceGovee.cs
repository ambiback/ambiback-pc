using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Xml;
using Newtonsoft.Json.Linq;

namespace AmbiBack
{
    /// <summary>
    /// Govee Wi-Fi light controlled over the Govee LAN API (UDP; "LAN Control" must be switched on for the
    /// device in the Govee Home app). Discovery: a "scan" request to the multicast group 239.255.255.250
    /// port 4001, the devices answer to port 4002. Commands go to the device on port 4003.
    ///
    /// Three modes:
    /// - Segments: the "razer" command (the protocol behind Govee's DreamView / Razer Chroma support) takes
    ///   up to 255 colors per frame, which the device spreads over its segments. Not every model supports it.
    /// - Single color: the documented "colorwc" command with the average screen color; works on every model
    ///   with LAN Control, but is meant for occasional changes, so it is sent at most 10 times per second.
    /// - Two bars: the "razer" command for models that are two light bars but one device; one half of the
    ///   segments follows the left edge of the picture, the other half the right edge.
    /// </summary>
    [Serializable]
    public class CDeviceGovee : CDeviceLedStripUdp
    {
        public const int ScanPort = 4001;
        public const int ResponsePort = 4002;
        public const int ControlPort = 4003;
        public static readonly IPAddress MulticastGroup = IPAddress.Parse("239.255.255.250");

        public const byte ModeSegments = 0;
        public const byte ModeSingleColor = 1;
        /// <summary>Two light bars that are one device (e.g. H6056): one half of the segments left, the other right.</summary>
        public const byte ModeTwoBars = 2;
        /// <summary>Colors per razer frame (the count is one byte).</summary>
        public const int MaxSegments = 255;
        public const int MaxBarSegments = 30;

        /// <summary>The device leaves razer mode after about a minute without data; enable it again regularly.</summary>
        private const int RazerEnableIntervalMs = 20000;
        private const int SingleColorMinIntervalMs = 100;
        private const int SingleColorRefreshMs = 1000;

        private readonly Stopwatch sinceEnable = new Stopwatch();
        private readonly Stopwatch sinceColor = new Stopwatch();
        private int lastColor = -1;
        /// <summary>Mode the stream was started with; the mode can be changed while streaming.</summary>
        private byte activeMode;
        /// <summary>Status of the light before the stream started; null when it did not answer.</summary>
        [NonSerialized]
        private GoveeStatus stateBefore;
        /// <summary>
        /// Pause before and between the commands at the end: a light drops a command that comes right after
        /// the previous one (seen on an H619A: the color sent 10 ms after the last frame was lost).
        /// </summary>
        private const int CommandGapMs = 150;
        private readonly Stopwatch sinceSend = new Stopwatch();

        public CDeviceGovee()
        {
            this.SetDeviceType(DeviceType.GoveeLan);
            this.SetDeviceName("Govee");
            this.InitClass();
        }

        public CDeviceGovee(string szDeviceName, IPAddress ipAddress)
        {
            this.SetDeviceType(DeviceType.GoveeLan);
            this.SetDeviceName(szDeviceName);
            this.SetIPAddress(ipAddress);
            this.InitClass();
        }

        protected override int DefaultPort { get { return ControlPort; } }
        /// <summary><see cref="ModeSegments"/>, <see cref="ModeSingleColor"/> or <see cref="ModeTwoBars"/>.</summary>
        public override string[] ModeTextKeys { get { return new[] { "govee_mode_segments", "govee_mode_single", "govee_mode_bars" }; } }
        public override bool UsesStripLayout { get { return this.Mode == ModeSegments; } }
        public override bool OneColor { get { return this.Mode == ModeSingleColor; } }
        public bool TwoBars { get { return this.Mode == ModeTwoBars; } }

        #region Two bars
        private byte barSegments = 6;
        private bool barsSwapped, leftBarFlipped, rightBarFlipped;

        /// <summary>Segments of one bar.</summary>
        public byte BarSegments
        {
            get { return barSegments; }
            set { barSegments = (byte)Math.Max(1, Math.Min(MaxBarSegments, (int)value)); this.bInitDone = false; }
        }
        /// <summary>The first half of the segments is the right bar, not the left one.</summary>
        public bool BarsSwapped { get { return barsSwapped; } set { barsSwapped = value; this.bInitDone = false; } }
        /// <summary>The first segment of the bar is at the bottom, not at the top.</summary>
        public bool LeftBarFlipped { get { return leftBarFlipped; } set { leftBarFlipped = value; this.bInitDone = false; } }
        public bool RightBarFlipped { get { return rightBarFlipped; } set { rightBarFlipped = value; this.bInitDone = false; } }

        /// <summary>Segments per bar of models that are two bars, as reported by users; 0 for other models.</summary>
        public static byte BarSegmentsOf(string sku)
        {
            switch ((sku ?? "").ToUpperInvariant())
            {
                case "H6056": return 6;
                case "H6047": return 5;
                default: return 0;
            }
        }

        /// <summary>
        /// Segments of a model where they are known (measured, stated by Govee or reported by users, see the
        /// list in docs/en/govee.md); 0 for other models. The LAN API does not report them.
        /// </summary>
        public static int SegmentsOf(string sku)
        {
            switch ((sku ?? "").ToUpperInvariant())
            {
                case "H619A": return 20;
                case "H61F5": return 50;
                case "H61C3": return 42;
                case "H61D3":
                case "H6020":
                case "H7025":
                case "H7076": return 15;
                case "H60A4": return 11;
                default: return 2 * BarSegmentsOf(sku);
            }
        }

        /// <summary>Fills in the segments of a known model; a layout the user has set is kept.</summary>
        private void UseModelSegments()
        {
            this.UseSegments(SegmentsOf(this.Sku));
        }

        /// <summary>Stores a segment count; the layout follows it while the user has not changed it. True when it is new.</summary>
        private bool UseSegments(int count)
        {
            if (count <= 0 || count > MaxSegments || count == this.ReceiverLedCount)
                return false;
            bool followCount = this.HasUntouchedLayout();
            this.ReceiverLedCount = count;
            if (followCount)
                this.SuggestLayout(count);
            if (!TwoBars && count > 1)
                this.BarSegments = (byte)Math.Min(MaxBarSegments, count / 2);    // ready when the user chooses two bars
            return true;
        }

        /// <summary>Screen regions of a picture of this size (self test).</summary>
        internal Rectangle[] BarRegions(int width, int height)
        {
            var regions = new Rectangle[this.ColorCount];
            CalcScanRegions(width, height, regions);
            return regions;
        }

        /// <summary>Colors of the test light, RGB per segment: left bar blue, right bar orange, the top of both white.</summary>
        public byte[] BarTestColors()
        {
            int n = this.BarSegments;
            var colors = new byte[2 * n * 3];
            for (int i = 0; i < 2 * n; i++)
            {
                bool left = (i < n) != BarsSwapped;
                bool flipped = left ? LeftBarFlipped : RightBarFlipped;
                bool top = i % n == (flipped ? n - 1 : 0);
                Color c = top && n > 1 ? Color.White : left ? Color.FromArgb(0, 40, 255) : Color.FromArgb(255, 70, 0);
                colors[i * 3] = c.R;
                colors[i * 3 + 1] = c.G;
                colors[i * 3 + 2] = c.B;
            }
            return colors;
        }

        public const int BarTestSeconds = 15;
        private readonly object barTestLock = new object();
        private DateTime barTestEnd = DateTime.MinValue;
        private bool barTestRuns;

        private bool BarTestActive { get { lock (barTestLock) return DateTime.UtcNow < barTestEnd; } }

        /// <summary>
        /// Shows <see cref="BarTestColors"/> on the lamp for some seconds, also while nothing runs. Changes of
        /// the settings show at once.
        /// </summary>
        public void ShowBarTest(int seconds = BarTestSeconds)
        {
            IPAddress ip = this.GetIPAddress();
            lock (barTestLock)
            {
                barTestEnd = DateTime.UtcNow.AddSeconds(seconds);
                if (barTestRuns || StreamActive || ip == null) return;    // a running stream shows the colors itself
                barTestRuns = true;
            }
            System.Threading.Tasks.Task.Run(() => RunBarTest(ip));
        }

        /// <summary>Before a stream starts: the lamp is put back first, so the stream reads its real status.</summary>
        private void EndBarTest()
        {
            lock (barTestLock)
            {
                if (!barTestRuns) return;
                barTestEnd = DateTime.MinValue;
            }
            for (int i = 0; i < 40; i++)
            {
                lock (barTestLock) if (!barTestRuns) return;
                Thread.Sleep(100);
            }
        }

        private void RunBarTest(IPAddress ip)
        {
            try
            {
                GoveeStatus before = QueryStatus(ip);
                using (var socket = new UdpClient())
                {
                    socket.Connect(ip, this.Port);
                    Action<string> send = json => { byte[] d = Encoding.UTF8.GetBytes(json); socket.Send(d, d.Length); };
                    send(TurnCommand(true));
                    Thread.Sleep(CommandGapMs);
                    if (before != null && before.Brightness != 100)
                    {
                        send(BrightnessCommand(100));
                        Thread.Sleep(CommandGapMs);
                    }
                    send(RazerCommand(RazerEnablePacket(true)));
                    while (BarTestActive)
                    {
                        Thread.Sleep(CommandGapMs);
                        byte[] colors = BarTestColors();
                        send(RazerCommand(RazerColorPacket(colors, colors.Length / 3)));
                    }
                    foreach (string command in RestoreCommands(before, ModeTwoBars))
                    {
                        Thread.Sleep(CommandGapMs);
                        send(command);
                    }
                }
            }
            catch (SocketException ex)
            {
                CGlobals.DebugOutput("Govee test light: " + ex.SocketErrorCode);
            }
            finally
            {
                lock (barTestLock) barTestRuns = false;
            }
        }

        protected override int ColorCount { get { return TwoBars ? 2 * this.BarSegments : base.ColorCount; } }

        protected override void CalcScanRegions(int width, int height, Rectangle[] regions)
        {
            // The regions were allocated for the count of that moment; a change since then starts over
            byte n = (byte)(regions.Length / 2);
            if (!TwoBars || n == 0)
            {
                base.CalcScanRegions(width, height, regions);
                return;
            }
            this.CalcLeftRectangles(n, 1, 0, 0, width, height, 0, LeftBarFlipped ? System.Windows.Forms.FlowDirection.BottomUp : System.Windows.Forms.FlowDirection.TopDown, regions, BarsSwapped ? n : 0);
            this.CalcRightRectangles(n, 1, 0, 0, width, height, 0, RightBarFlipped ? System.Windows.Forms.FlowDirection.BottomUp : System.Windows.Forms.FlowDirection.TopDown, regions, BarsSwapped ? 0 : n);
        }
        #endregion

        protected override byte DefaultFramesPerSecond { get { return 30; } }
        // 16 segments around the screen; set it to the segments of the device
        protected override byte DefaultPixelHori { get { return 5; } }
        protected override byte DefaultPixelVert { get { return 3; } }

        /// <summary>
        /// Name last taken from the Govee Home app (<see cref="GoveeCloud"/>). The device name follows the app
        /// only while it is this name or the model name, so a name given in AmbiBack is kept.
        /// </summary>
        public string CloudName { get; set; } = "";

        protected override void WriteStripXml(XmlWriter writer)
        {
            this.WriteXmlElement(writer, "Mode", this.Mode);
            writer.WriteElementString("CloudName", this.CloudName ?? "");
            this.WriteXmlElement(writer, "BarSegments", this.BarSegments);
            this.WriteXmlElement(writer, "BarsSwapped", (byte)(this.BarsSwapped ? 1 : 0));
            this.WriteXmlElement(writer, "LeftBarFlipped", (byte)(this.LeftBarFlipped ? 1 : 0));
            this.WriteXmlElement(writer, "RightBarFlipped", (byte)(this.RightBarFlipped ? 1 : 0));
        }

        protected override void ReadStripXml(XmlReader reader)
        {
            this.Mode = this.ReadXmlElementAsByte(reader, "Mode", ModeSegments);
            if (this.Mode > ModeTwoBars)
                this.Mode = ModeSegments;
            // Missing in settings of older versions
            if (reader.IsStartElement("CloudName"))
                this.CloudName = reader.ReadElementContentAsString("CloudName", "");
            if (reader.IsStartElement("BarSegments"))
            {
                this.BarSegments = this.ReadXmlElementAsByte(reader, "BarSegments", 6);
                this.BarsSwapped = this.ReadXmlElementAsByte(reader, "BarsSwapped", 0) != 0;
                this.LeftBarFlipped = this.ReadXmlElementAsByte(reader, "LeftBarFlipped", 0) != 0;
                this.RightBarFlipped = this.ReadXmlElementAsByte(reader, "RightBarFlipped", 0) != 0;
            }
            else
            {
                // Settings of an older version: two bars could only run as a strip around the screen. A layout
                // the user has set for them stays
                bool untouched = this.HasUntouchedLayout() && this.FlexSetupPort1 == (byte)DsFlexSetups.Left_Clock_bottom_left_up;
                this.UseModelSegments();
                if (untouched && this.Mode == ModeSegments && BarSegmentsOf(this.Sku) > 0)
                    this.Mode = ModeTwoBars;
            }
        }

        /// <summary>Model from <see cref="CDeviceLedStrip.ReceiverInfo"/> ("H619A, Wi-Fi 1.02.03").</summary>
        public string Sku
        {
            get
            {
                string info = this.ReceiverInfo ?? "";
                int comma = info.IndexOf(',');
                return (comma >= 0 ? info.Substring(0, comma) : info).Trim();
            }
        }

        /// <summary>
        /// Takes the name from the Govee Home app (unless the device was renamed in AmbiBack) and the segment
        /// count of a strip; the layout follows the count while the user has not changed it.
        /// True when something changed.
        /// </summary>
        public bool ApplyCloud(GoveeCloud.CloudDevice cloud)
        {
            if (cloud == null)
                return false;
            bool changed = false;
            string sku = !string.IsNullOrEmpty(cloud.Sku) ? cloud.Sku : this.Sku;
            string name = this.GetDeviceName() ?? "";
            string cloudName = cloud.Name ?? "";
            // The Govee app names a new device after its model: nothing to take then
            bool hasOwnName = cloudName.Length > 0 && !string.Equals(cloudName, sku, StringComparison.OrdinalIgnoreCase);
            bool nameFromAmbiBack = name.Length == 0 || name == "Govee" || name == "Govee " + sku
                || (!string.IsNullOrEmpty(this.CloudName) && name == this.CloudName);
            if (hasOwnName && nameFromAmbiBack && name != cloudName)
            {
                this.SetDeviceName(cloudName);
                changed = true;
            }
            if (hasOwnName && this.CloudName != cloudName)
            {
                this.CloudName = cloudName;
                changed = true;
            }
            // The cloud also counts segments that do not exist (H6056: 15 instead of 12), so known models win
            if (this.UseSegments(SegmentsOf(sku) > 0 ? SegmentsOf(sku) : cloud.Segments))
                changed = true;
            return changed;
        }

        #region Sending
        protected override void OnStreamStart()
        {
            // Remember how the light was, to put it back at the stop. Full brightness only when the old one
            // is known: the sliders of AmbiBack set the brightness then, not the one set in the Govee app.
            EndBarTest();
            IPAddress ip = this.GetIPAddress();
            stateBefore = ip != null ? QueryStatus(ip) : null;
            DoDebugOutput("CDeviceGovee|OnStreamStart|Status before: " + (stateBefore != null ? stateBefore.ToString() : "no answer"));
            Send(TurnCommand(true));
            if (stateBefore != null && stateBefore.Brightness != 100)
                Send(BrightnessCommand(100));
            StartMode(this.Mode);
        }

        protected override void OnStreamStop()
        {
            // Segments: the light goes back to the scene or color set in the Govee app by itself. Brightness,
            // the color of single color mode and "off" come from the status read at the start.
            List<string> commands = RestoreCommands(stateBefore, activeMode);
            foreach (string command in commands)
            {
                long wait = CommandGapMs - sinceSend.ElapsedMilliseconds;
                if (sinceSend.IsRunning && wait > 0)
                    Thread.Sleep((int)wait);
                Send(command);
            }
            stateBefore = null;
        }

        /// <summary>
        /// Commands at the end of a stream that put the light back as it was before (<paramref name="before"/>
        /// from devStatus; null when it did not answer, then only razer mode is ended).
        /// </summary>
        public static List<string> RestoreCommands(GoveeStatus before, byte mode)
        {
            var commands = new List<string>();
            if (mode != ModeSingleColor)
                commands.Add(RazerCommand(RazerEnablePacket(false)));
            if (before == null)
                return commands;
            if (before.Brightness >= 1 && before.Brightness <= 100)
                commands.Add(BrightnessCommand(before.Brightness));
            if (mode == ModeSingleColor)
                commands.Add(before.ColorTemInKelvin > 0
                    ? ColorCommand(0, 0, 0, before.ColorTemInKelvin)
                    : ColorCommand(before.R, before.G, before.B));
            if (!before.On)
                commands.Add(TurnCommand(false));
            return commands;
        }

        private void StartMode(byte mode)
        {
            activeMode = mode;
            if (mode != ModeSingleColor)
            {
                Send(RazerCommand(RazerEnablePacket(true)));
                sinceEnable.Restart();
            }
            lastColor = -1;
            sinceColor.Reset();
        }

        protected override void SendFrame(byte[] colors, int bytes)
        {
            byte mode = this.Mode;
            if (mode != activeMode)
            {
                // Changed in the settings while streaming
                if (activeMode != ModeSingleColor)
                    Send(RazerCommand(RazerEnablePacket(false)));
                StartMode(mode);
            }
            if (mode == ModeSingleColor)
            {
                SendSingleColor(colors, bytes);
                return;
            }
            if (sinceEnable.ElapsedMilliseconds >= RazerEnableIntervalMs)
            {
                Send(RazerCommand(RazerEnablePacket(true)));
                sinceEnable.Restart();
            }
            if (mode == ModeTwoBars && BarTestActive)
            {
                colors = BarTestColors();
                bytes = colors.Length;
            }
            Send(RazerCommand(RazerColorPacket(colors, bytes / 3)));
        }

        private void SendSingleColor(byte[] colors, int bytes)
        {
            int color = AverageColor(colors, bytes / 3);
            bool due = !sinceColor.IsRunning
                || (color != lastColor && sinceColor.ElapsedMilliseconds >= SingleColorMinIntervalMs)
                || sinceColor.ElapsedMilliseconds >= SingleColorRefreshMs;
            if (!due)
                return;
            Send(ColorCommand((byte)(color >> 16), (byte)(color >> 8), (byte)color));
            lastColor = color;
            sinceColor.Restart();
        }

        private void Send(string json)
        {
            SendDatagram(Encoding.UTF8.GetBytes(json));
            sinceSend.Restart();
        }
        #endregion

        #region Protocol
        /// <summary>Razer mode on or off: BB 00 01 B1 [on] [xor].</summary>
        public static byte[] RazerEnablePacket(bool on)
        {
            return WithChecksum(new byte[] { 0xBB, 0x00, 0x01, 0xB1, (byte)(on ? 1 : 0) });
        }

        /// <summary>
        /// Colors for razer mode: BB [length hi] [length lo] B0 [gradient 0] [count] RGB*count [xor], the
        /// length counting the gradient byte, the count byte and the RGB bytes (2 + 3 * count). At most
        /// <see cref="MaxSegments"/> colors; further LEDs of the layout are left out.
        /// </summary>
        public static byte[] RazerColorPacket(byte[] colors, int count)
        {
            count = Math.Max(0, Math.Min(MaxSegments, count));
            int payload = 2 + 3 * count;
            byte[] p = new byte[4 + payload + 1];
            p[0] = 0xBB;
            p[1] = (byte)(payload >> 8);
            p[2] = (byte)payload;
            p[3] = 0xB0;
            p[4] = 0x00;            // no gradient: show the colors as they are
            p[5] = (byte)count;
            Buffer.BlockCopy(colors, 0, p, 6, count * 3);
            p[p.Length - 1] = Xor(p, p.Length - 1);
            return p;
        }

        private static byte[] WithChecksum(byte[] data)
        {
            byte[] p = new byte[data.Length + 1];
            Buffer.BlockCopy(data, 0, p, 0, data.Length);
            p[data.Length] = Xor(data, data.Length);
            return p;
        }

        private static byte Xor(byte[] data, int length)
        {
            byte x = 0;
            for (int i = 0; i < length; i++)
                x ^= data[i];
            return x;
        }

        public static string RazerCommand(byte[] packet)
        {
            return "{\"msg\":{\"cmd\":\"razer\",\"data\":{\"pt\":\"" + Convert.ToBase64String(packet) + "\"}}}";
        }

        public static string TurnCommand(bool on)
        {
            return "{\"msg\":{\"cmd\":\"turn\",\"data\":{\"value\":" + (on ? 1 : 0) + "}}}";
        }

        /// <summary>Color, or with a color temperature (2000..9000 K) white of that temperature.</summary>
        public static string ColorCommand(byte r, byte g, byte b, int colorTemInKelvin = 0)
        {
            if (colorTemInKelvin != 0)
                colorTemInKelvin = Math.Max(2000, Math.Min(9000, colorTemInKelvin));
            return "{\"msg\":{\"cmd\":\"colorwc\",\"data\":{\"color\":{\"r\":" + r + ",\"g\":" + g + ",\"b\":" + b
                + "},\"colorTemInKelvin\":" + colorTemInKelvin + "}}}";
        }

        /// <summary>Brightness of the light in percent, 1..100.</summary>
        public static string BrightnessCommand(int percent)
        {
            return "{\"msg\":{\"cmd\":\"brightness\",\"data\":{\"value\":" + Math.Max(1, Math.Min(100, percent)) + "}}}";
        }

        /// <summary>Asks for the status; the light answers to port 4002.</summary>
        public const string StatusCommand = "{\"msg\":{\"cmd\":\"devStatus\",\"data\":{}}}";

        /// <summary>What a Govee light answers to devStatus.</summary>
        public class GoveeStatus
        {
            public bool On;
            /// <summary>1..100 percent.</summary>
            public int Brightness;
            public byte R, G, B;
            /// <summary>0 when the light shows a color, else 2000..9000.</summary>
            public int ColorTemInKelvin;

            public override string ToString()
            {
                return (On ? "on" : "off") + ", brightness " + Brightness + " %, "
                    + (ColorTemInKelvin > 0 ? ColorTemInKelvin + " K" : "color " + R + "," + G + "," + B);
            }
        }

        /// <summary>Parses a devStatus answer (the "msg" object); null when it is not one.</summary>
        public static GoveeStatus ParseStatusMessage(JObject msg)
        {
            if (msg == null || (string)msg["cmd"] != "devStatus")
                return null;
            JObject data = msg["data"] as JObject;
            if (data == null || data["onOff"] == null)
                return null;
            JObject color = data["color"] as JObject;
            return new GoveeStatus
            {
                On = (int?)data["onOff"] == 1,
                Brightness = (int?)data["brightness"] ?? 0,
                R = ToByte(color?["r"]),
                G = ToByte(color?["g"]),
                B = ToByte(color?["b"]),
                ColorTemInKelvin = (int?)data["colorTemInKelvin"] ?? 0,
            };
        }

        private static byte ToByte(JToken value)
        {
            int v = value != null && value.Type == JTokenType.Integer ? (int)value : 0;
            return (byte)Math.Max(0, Math.Min(255, v));
        }

        public const string ScanCommand = "{\"msg\":{\"cmd\":\"scan\",\"data\":{\"account_topic\":\"reserve\"}}}";

        #endregion

        #region Discovery
        /// <summary>What a Govee device answers to the scan request.</summary>
        public class GoveeInfo
        {
            public IPAddress Address;
            /// <summary>Device id, e.g. "1F:80:C5:32:32:36:72:4E".</summary>
            public string DeviceId;
            /// <summary>Model, e.g. "H6199".</summary>
            public string Sku;
            public string WifiVersion;
            public string BleVersion;
        }

        /// <summary>Parses a scan answer; null when it is not one.</summary>
        public static GoveeInfo ParseScanResponse(string json)
        {
            return ParseScanMessage(JObject.Parse(json)["msg"] as JObject);
        }

        /// <summary>Parses a scan answer (the "msg" object); null when it is not one.</summary>
        public static GoveeInfo ParseScanMessage(JObject msg)
        {
            if (msg == null || (string)msg["cmd"] != "scan")
                return null;
            JObject data = msg["data"] as JObject;
            IPAddress ip;
            if (data == null || !IPAddress.TryParse((string)data["ip"] ?? "", out ip))
                return null;
            return new GoveeInfo
            {
                Address = ip,
                DeviceId = (string)data["device"] ?? "",
                Sku = (string)data["sku"] ?? "",
                WifiVersion = (string)data["wifiVersionSoft"] ?? "",
                BleVersion = (string)data["bleVersionSoft"] ?? "",
            };
        }

        /// <summary>
        /// Govee devices with LAN Control that answer the scan request: sent to the multicast group on every
        /// network interface, and to <paramref name="target"/> directly when given. Answers arrive on port 4002.
        /// </summary>
        public static List<GoveeInfo> Discover(int timeoutMs = 2000, IPAddress target = null)
        {
            var result = new List<GoveeInfo>();
            byte[] scan = Encoding.UTF8.GetBytes(ScanCommand);
            using (var targetFound = new ManualResetEventSlim(false))
            {
                Action<IPAddress, JObject> onAnswer = (from, msg) =>
                {
                    GoveeInfo info = ParseScanMessage(msg);
                    if (info == null)
                        return;
                    lock (result)
                    {
                        if (result.Exists(i => i.DeviceId == info.DeviceId && i.Address.Equals(info.Address)))
                            return;
                        result.Add(info);
                    }
                    if (target != null && info.Address.Equals(target))
                        targetFound.Set();
                };
                UdpClient socket = Responses.Open(onAnswer);
                try
                {
                    var groupEndPoint = new IPEndPoint(MulticastGroup, ScanPort);
                    foreach (IPAddress local in AmbiBack.PhilipsHue.HueDiscovery.LocalIPv4Addresses())
                    {
                        try
                        {
                            Responses.Send(socket, scan, groupEndPoint, local);
                        }
                        catch (SocketException ex)
                        {
                            CGlobals.DebugOutput("Govee scan on " + local + ": " + ex.SocketErrorCode);
                        }
                    }
                    if (target != null)
                        Responses.Send(socket, scan, new IPEndPoint(target, ScanPort));
                    targetFound.Wait(timeoutMs);
                }
                finally
                {
                    Responses.Close(onAnswer);
                }
            }
            lock (result)
                return new List<GoveeInfo>(result);
        }

        /// <summary>
        /// Status of the light (on/off, brightness, color), null when it does not answer. Sent from port 4002,
        /// so that the answer arrives there whether the light answers to 4002 or to the port that asked.
        /// </summary>
        public static GoveeStatus QueryStatus(IPAddress ip, int timeoutMs = 1000, int attempts = 2)
        {
            GoveeStatus status = null;
            byte[] request = Encoding.UTF8.GetBytes(StatusCommand);
            using (var answered = new ManualResetEventSlim(false))
            {
                Action<IPAddress, JObject> onAnswer = (from, msg) =>
                {
                    if (!from.Equals(ip))
                        return;
                    GoveeStatus s = ParseStatusMessage(msg);
                    if (s == null)
                        return;
                    status = s;
                    answered.Set();
                };
                UdpClient socket;
                try
                {
                    socket = Responses.Open(onAnswer);
                }
                catch (SocketException ex)
                {
                    CGlobals.DebugOutput("Govee status: port " + ResponsePort + ": " + ex.SocketErrorCode);
                    return null;
                }
                try
                {
                    for (int i = 0; i < attempts && !answered.IsSet; i++)
                    {
                        try
                        {
                            Responses.Send(socket, request, new IPEndPoint(ip, ControlPort));
                        }
                        catch (SocketException ex)
                        {
                            CGlobals.DebugOutput("Govee status to " + ip + ": " + ex.SocketErrorCode);
                        }
                        answered.Wait(Math.Max(1, timeoutMs / Math.Max(1, attempts)));
                    }
                }
                finally
                {
                    Responses.Close(onAnswer);
                }
            }
            return status;
        }

        /// <summary>
        /// Port 4002 of this PC, where Govee lights send their answers. Discovery and status queries share one
        /// socket: with two sockets on the port, each would get only part of the answers.
        /// </summary>
        private static class Responses
        {
            private static readonly object sync = new object();
            private static readonly List<Action<IPAddress, JObject>> handlers = new List<Action<IPAddress, JObject>>();
            private static UdpClient socket;

            /// <summary>Opens the port for the first user; the handler gets every answer until <see cref="Close"/>.</summary>
            public static UdpClient Open(Action<IPAddress, JObject> handler)
            {
                lock (sync)
                {
                    if (socket == null)
                    {
                        var s = new UdpClient(AddressFamily.InterNetwork);
                        try
                        {
                            // Port 4002 may be used by another Govee tool on this PC as well
                            s.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                            s.Client.Bind(new IPEndPoint(IPAddress.Any, ResponsePort));
                        }
                        catch
                        {
                            s.Close();
                            throw;
                        }
                        socket = s;
                        new Thread(() => ReceiveLoop(s)) { IsBackground = true, Name = "Govee answers" }.Start();
                    }
                    handlers.Add(handler);
                    return socket;
                }
            }

            /// <summary>Removes the handler; the last one closes the port.</summary>
            public static void Close(Action<IPAddress, JObject> handler)
            {
                UdpClient closing = null;
                lock (sync)
                {
                    handlers.Remove(handler);
                    if (handlers.Count == 0 && socket != null)
                    {
                        closing = socket;
                        socket = null;
                    }
                }
                try
                {
                    closing?.Close();
                }
                catch (Exception ex)
                {
                    CGlobals.DebugOutput(ex);
                }
            }

            /// <summary>Sends from port 4002, over <paramref name="multicastInterface"/> when given.</summary>
            public static void Send(UdpClient s, byte[] data, IPEndPoint to, IPAddress multicastInterface = null)
            {
                lock (sync)
                {
                    if (multicastInterface != null)
                        s.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, multicastInterface.GetAddressBytes());
                    s.Send(data, data.Length, to);
                }
            }

            private static void ReceiveLoop(UdpClient s)
            {
                while (true)
                {
                    byte[] data;
                    IPEndPoint from = null;
                    try
                    {
                        data = s.Receive(ref from);
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                    catch (SocketException)
                    {
                        lock (sync)
                        {
                            if (socket != s)
                                return;     // closed
                        }
                        Thread.Sleep(50);   // e.g. an ICMP "port unreachable" of an earlier send
                        continue;
                    }
                    JObject msg;
                    try
                    {
                        msg = JObject.Parse(Encoding.UTF8.GetString(data))["msg"] as JObject;
                    }
                    catch (Newtonsoft.Json.JsonException)
                    {
                        continue;
                    }
                    if (msg == null)
                        continue;
                    Action<IPAddress, JObject>[] current;
                    lock (sync)
                        current = handlers.ToArray();
                    foreach (var handler in current)
                    {
                        try
                        {
                            handler(from.Address, msg);
                        }
                        catch (Exception ex) when (ex is Newtonsoft.Json.JsonException || ex is FormatException
                            || ex is InvalidCastException || ex is OverflowException || ex is ArgumentException)
                        {
                            CGlobals.DebugOutput("Govee answer from " + from + ": " + ex.Message);
                        }
                    }
                }
            }
        }

        /// <summary>The device at this address, null when it does not answer (no Govee, or LAN Control off).</summary>
        public static GoveeInfo QueryInfo(IPAddress ip, int timeoutMs = 2000)
        {
            return Discover(timeoutMs, ip).Find(i => i.Address.Equals(ip));
        }

        /// <summary>New device from a scan answer: model as name, device id for the id.</summary>
        public static CDeviceGovee FromInfo(GoveeInfo info)
        {
            string id = (info.DeviceId ?? "").Replace(":", "").ToLowerInvariant();
            var device = new CDeviceGovee("Govee " + info.Sku, info.Address)
            {
                ReceiverInfo = (info.Sku + (string.IsNullOrEmpty(info.WifiVersion) ? "" : ", Wi-Fi " + info.WifiVersion)).Trim(),
                InternalNetworkMAC = id.Length > 0 ? id : null,
            };
            device.UseModelSegments();
            if (BarSegmentsOf(info.Sku) > 0)
                device.Mode = ModeTwoBars;
            device.SetDeviceID();
            device.SetIsOnline(true);
            return device;
        }

        /// <summary>
        /// Command line test (--govee-test host [seconds] [single]): asks the device for its scan answer,
        /// then streams a moving test picture through the normal device thread. True when frames were sent.
        /// </summary>
        public static bool RunStreamTest(string host, int seconds, bool singleColor, Action<string> output)
        {
            IPAddress ip = ResolveHost(host, output);
            if (ip == null)
                return false;

            GoveeInfo info = QueryInfo(ip);
            CDeviceGovee device;
            if (info != null)
            {
                device = FromInfo(info);
                output("Govee " + info.Sku + " (id " + info.DeviceId + ", Wi-Fi " + info.WifiVersion + ") at " + info.Address);
            }
            else
            {
                device = new CDeviceGovee(host, ip);
                output("No scan answer from " + ip + " (is LAN Control on in the Govee Home app?), sending anyway");
            }
            if (singleColor)
                device.Mode = ModeSingleColor;
            output(singleColor ? "Mode: single color" : device.TwoBars ? "Mode: two bars, " + device.BarSegments + " colors each" : "Mode: segments, " + device.PixelTotal + " colors (layout " + device.PixelHori + " x " + device.PixelVert + ")");

            GoveeStatus before = QueryStatus(ip);
            output("Status before: " + (before != null ? before.ToString() : "no answer to devStatus"));
            int framesReported = StreamTestPicture(device, seconds, output);
            Thread.Sleep(300);
            GoveeStatus after = QueryStatus(ip);
            output("Status after:  " + (after != null ? after.ToString() : "no answer to devStatus"));
            output(framesReported > 0 ? "Done." : "No frames were sent.");
            return framesReported > 0;
        }
        #endregion
    }
}
