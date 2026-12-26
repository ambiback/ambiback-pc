using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace AmbiBack.PhilipsHue
{
    /// <summary>
    /// Self test of the Hue streaming building blocks without a bridge. Run with
    /// "AmbiBack.exe --hue-selftest [report.txt]". "--hue-dtls-interop host port identity pskhex [report.txt]"
    /// runs a handshake against any DTLS 1.2 PSK server (e.g. openssl s_server) and sends a few frames.
    /// </summary>
    public static class HueSelfTest
    {
        public static bool Run(StringBuilder report)
        {
            var tests = new List<KeyValuePair<string, Action>>
            {
                Test("HMAC-SHA256 RFC 4231 case 1", () => Hmac("0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b", Encoding.ASCII.GetBytes("Hi There"),
                    "b0344c61d8db38535ca8afceaf0bf12b881dc200c9833da726e9376c2e32cff7")),
                Test("HMAC-SHA256 RFC 4231 case 2", () => Hmac(TlsPrf.ToHex(Encoding.ASCII.GetBytes("Jefe")), Encoding.ASCII.GetBytes("what do ya want for nothing?"),
                    "5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843")),
                Test("TLS 1.2 PRF SHA-256 (IETF TLS WG test vector)", TestPrf),
                Test("AES-GCM NIST/McGrew-Viega case 1 (empty)", () => Gcm("00000000000000000000000000000000", "000000000000000000000000", "", "", "", "58e2fccefa7e3061367f1d57a4e7455a")),
                Test("AES-GCM NIST/McGrew-Viega case 2", () => Gcm("00000000000000000000000000000000", "000000000000000000000000",
                    "00000000000000000000000000000000", "", "0388dace60b6a392f328c2b971b2fe78", "ab6e47d42cec13bdf53a67b21257bddf")),
                Test("AES-GCM NIST/McGrew-Viega case 3", () => Gcm("feffe9928665731c6d6a8f9467308308", "cafebabefacedbaddecaf888",
                    "d9313225f88406e5a55909c5aff5269a86a7a9531534f7da2e4c303d8a318a721c3c0c95956809532fcf0e2449a6b525b16aedf5aa0de657ba637b391aafd255", "",
                    "42831ec2217774244b7221b784d0d49ce3aa212f2c02a4e035c17e2329aca12e21d514b25466931c7d8f6a5aac84aa051ba30b396a0aac973d58e091473f5985",
                    "4d5c2af327cd64a62cf35abd2ba6fab4")),
                Test("AES-GCM NIST/McGrew-Viega case 4 (with AAD)", () => Gcm("feffe9928665731c6d6a8f9467308308", "cafebabefacedbaddecaf888",
                    "d9313225f88406e5a55909c5aff5269a86a7a9531534f7da2e4c303d8a318a721c3c0c95956809532fcf0e2449a6b525b16aedf5aa0de657ba637b39",
                    "feedfacedeadbeeffeedfacedeadbeefabaddad2",
                    "42831ec2217774244b7221b784d0d49ce3aa212f2c02a4e035c17e2329aca12e21d514b25466931c7d8f6a5aac84aa051ba30b396a0aac973d58e091",
                    "5bc94fbc3221a5db94fae95ae7121a47")),
                Test("PSK premaster secret layout (RFC 4279)", TestPremaster),
                Test("Finished verify_data length and label separation", TestFinished),
                Test("HueStream v2 message layout", TestHueStream),
                Test("Channel position to screen region", TestScanRectangle),
                Test("Channel list round trip", TestChannelFormat),
                Test("Client key DPAPI round trip", TestSecrets),
                Test("Bridge certificate: CN matches the stored bridge id", TestBridgeCertMatch),
                Test("Bridge certificate: CN mismatch is refused", TestBridgeCertMismatch),
                Test("Bridge certificate: no stored id keeps working (trust on first use)", TestBridgeCertNoStoredId),
                Test("Light list from CLIP v2, old saved ids still match", TestClipLights),
                Test("HTTP fallback only for bridges without HTTPS", TestHttpFallback),
                Test("Entertainment device XML round trip", TestDeviceXml),
                Test("New area: light positions", TestNewAreaPositions),
                Test("Only color lights are listed", TestColorLight),
                Test("Light position from screen sectors", TestPositionFromSectors),
                Test("mDNS query for _hue._tcp.local", TestMdnsQuery),
                Test("Light assistant: automatic places", TestAutoPlaces),
                Test("Hue color pipeline: value gain and minimum brightness", TestLightSettings),
                Test("Light: 100 % and Normal keep every color", TestLookNeutral),
                Test("Light: brightness, vivid and calm look", TestLookModes),
                Test("WLED: DDP packet layout", TestDdpPacket),
                Test("WLED: DDP split of long strips", TestDdpSplit),
                Test("WLED: /json/info parsing", TestWledInfo),
                Test("WLED: device XML round trip", TestWledXml),
                Test("WLED: layout for the reported LED count", TestWledLayout),
                Test("Strip regions: AmbiBack controller and WLED match", TestStripRectangles),
                Test("AmbiBack: device name with umlauts", TestAmbiBackName),
                Test("AmbiBack: firmware version (XML, update from discovery)", TestAmbiBackFirmwareVersion),
                Test("AmbiBack: device API answers", TestAmbiBackApiJson),
                Test("Govee: razer on/off packets", TestGoveeRazerEnable),
                Test("Govee: razer segment colors", TestGoveeRazerColors),
                Test("Govee: segments of known models", TestGoveeModelSegments),
                Test("Govee: two bars", TestGoveeTwoBars),
                Test("Easy: levels", TestLevels),
                Test("Govee: LAN commands as JSON", TestGoveeCommands),
                Test("Govee: scan answer parsing", TestGoveeScan),
                Test("Govee: status answer and brightness command", TestGoveeStatus),
                Test("Govee: state put back after the stream", TestGoveeRestore),
                Test("Govee: status query over the loopback", TestGoveeStatusQuery),
                Test("Govee: device XML round trip", TestGoveeXml),
                Test("Govee: cloud device list (names, segments)", TestGoveeCloudList),
                Test("Govee: cloud name and segments on a device", TestGoveeCloudApply),
                Test("OpenRGB: packet header", TestOpenRgbHeader),
                Test("OpenRGB: UPDATELEDS layout", TestOpenRgbUpdateLeds),
                Test("OpenRGB: controller data, protocol 4 and 0", TestOpenRgbControllerData),
                Test("OpenRGB: device XML round trip", TestOpenRgbXml),
                Test("Nanoleaf: extControl v2 frame", TestNanoleafFrame),
                Test("Nanoleaf: device info and panel layout", TestNanoleafInfo),
                Test("Nanoleaf: panel places on the screen", TestNanoleafPlaces),
                Test("Nanoleaf: device XML round trip (token protected)", TestNanoleafXml),
                Test("LIFX: message header", TestLifxHeader),
                Test("LIFX: RGB to HSBK", TestLifxHsbk),
                Test("LIFX: SetColor and SetExtendedColorZones payloads", TestLifxPayloads),
                Test("LIFX: device XML round trip", TestLifxXml),
                Test("mDNS query for _wled._tcp.local", () => Equal("000000000001000000000000" + "055f776c6564" + "045f746370" + "056c6f63616c" + "00" + "000c8001",
                    TlsPrf.ToHex(HueDiscovery.BuildMdnsQuery("_wled")))),
                Test("Monitors: joined picture", TestScreenArrange),
                Test("Monitors: areas of a lamp", TestScreenAreas),
                Test("Monitors: a stopped monitor is black", TestScreenSpan),
                Test("Monitors: chosen areas in the settings", TestScreenAreasXml),
                Test("Monitors: colors at the common edge", TestLampRegionsOnPart),
            };

            int failed = 0;
            foreach (var t in tests)
            {
                try
                {
                    t.Value();
                    report.AppendLine("PASS  " + t.Key);
                }
                catch (Exception ex)
                {
                    failed++;
                    report.AppendLine("FAIL  " + t.Key + ": " + ex.Message);
                }
            }
            report.AppendLine(failed == 0 ? "All " + tests.Count + " tests passed." : failed + " of " + tests.Count + " tests failed.");
            return failed == 0;
        }

        /// <summary>Handshake and a few HueStream frames against a DTLS 1.2 PSK server.</summary>
        public static bool RunInterop(string host, int port, string identity, string pskHex, StringBuilder report)
        {
            try
            {
                IPAddress ip = Dns.GetHostAddresses(host)[0];
                using (var client = new HueDtlsClient(new IPEndPoint(ip, port), identity, TlsPrf.FromHex(pskHex)))
                {
                    client.Log = s => report.AppendLine(s);
                    client.Connect(10000);
                    report.AppendLine("PASS  handshake");

                    byte[] buffer = new byte[HueStreamMessage.HeaderSize + HueStreamMessage.ChannelSize * 2];
                    byte[] ids = { 0, 1 };
                    for (int i = 0; i < 5; i++)
                    {
                        ushort v = (ushort)(i * 0x3333);
                        int size = HueStreamMessage.Build(buffer, (byte)i, "00000000-0000-0000-0000-000000000000", ids,
                            new ushort[] { v, 0, 0, 0, v, 0 }, 2);
                        client.Send(buffer, 0, size);
                        Thread.Sleep(40);
                    }
                    if (!client.Poll())
                        throw new Exception("connection closed by peer");
                    report.AppendLine("PASS  5 frames sent");
                    client.Close();
                    report.AppendLine("PASS  close_notify sent");
                }
                return true;
            }
            catch (Exception ex)
            {
                report.AppendLine("FAIL  " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Test against a real bridge: pairing (link button, up to 90 s) unless credFile already holds
        /// DPAPI protected credentials, list areas, stream a color cycle to one area, stop.
        /// Never prints the user name or client key.
        /// </summary>
        public static bool RunBridgeTest(string ip, string credFile, int areaIndex, int seconds, bool simulateLoss, Action<string> output)
        {
            try
            {
                Configuration.DeviceIP = IPAddress.Parse(ip);
                Configuration.AppID = "AmbiBack.PC#selftest";
                string[] cred = System.IO.File.Exists(credFile) ? (HueSecrets.Unprotect(System.IO.File.ReadAllText(credFile)) ?? "").Split('\n') : new string[0];
                if (cred.Length == 2)
                {
                    Configuration.Username = cred[0];
                    Configuration.ClientKey = cred[1];
                    output("using stored credentials");
                }
                else
                {
                    output("PRESS THE LINK BUTTON NOW (waiting up to 90 s)");
                    var wait = System.Diagnostics.Stopwatch.StartNew();
                    while (true)
                    {
                        try
                        {
                            if (Configuration.RegisterNewUser())
                                break;
                        }
                        catch (HueException ex) when (ex.ErrorType == 101)
                        {
                            // link button not pressed yet
                        }
                        if (wait.ElapsedMilliseconds > 90000)
                            throw new Exception("link button was not pressed within 90 s");
                        Thread.Sleep(2000);
                    }
                    if (string.IsNullOrEmpty(Configuration.ClientKey))
                        throw new Exception("bridge returned no client key");
                    System.IO.File.WriteAllText(credFile, HueSecrets.Protect(Configuration.Username + "\n" + Configuration.ClientKey));
                    output("PASS  paired, client key received (" + Configuration.ClientKey.Length + " hex chars), stored DPAPI protected");
                }

                List<EntertainmentArea> areas = HueClipV2.GetEntertainmentAreas();
                output("PASS  CLIP v2: " + areas.Count + " entertainment area(s)");
                for (int i = 0; i < areas.Count; i++)
                {
                    output(string.Format("      [{0}] {1}: {2} channels, type {3}, status {4}", i, areas[i].Name, areas[i].Channels.Count, areas[i].ConfigurationType, areas[i].Status));
                    foreach (EntertainmentChannel ch in areas[i].Channels)
                        output("          channel " + ch);
                }
                if (areas.Count == 0)
                    throw new Exception("no entertainment area on the bridge");
                EntertainmentArea area = areas[Math.Min(areaIndex, areas.Count - 1)];

                using (var session = new HueEntertainmentSession(area.ID, output))
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (!session.EnsureConnected())
                    {
                        if (clock.ElapsedMilliseconds > 20000)
                            throw new Exception("could not connect: " + session.LastError);
                        Thread.Sleep(200);
                    }
                    output("PASS  streaming connected after " + clock.ElapsedMilliseconds + " ms");
                    output("      bridge status now: " + HueClipV2.GetEntertainmentArea(area.ID).Status);

                    int n = Math.Min(session.Area.Channels.Count, HueStreamMessage.MaxChannels);
                    byte[] ids = new byte[n];
                    for (int i = 0; i < n; i++)
                        ids[i] = session.Area.Channels[i].ID;
                    ushort[] rgb = new ushort[n * 3];
                    int frames = 0;
                    clock.Restart();
                    bool interrupted = false;
                    int reconnects = 0;
                    bool wasStreaming = true;
                    while (clock.ElapsedMilliseconds < seconds * 1000)
                    {
                        // Halfway: end streaming mode from outside (like another app or a bridge reset)
                        if (simulateLoss && !interrupted && clock.ElapsedMilliseconds > seconds * 500)
                        {
                            interrupted = true;
                            HueClipV2.SetStreaming(area.ID, false);
                            output("      streaming stopped from outside at " + clock.ElapsedMilliseconds + " ms");
                        }
                        bool streaming = session.EnsureConnected();
                        if (streaming && !wasStreaming)
                        {
                            reconnects++;
                            output("PASS  reconnected at " + clock.ElapsedMilliseconds + " ms");
                        }
                        wasStreaming = streaming;
                        if (!streaming)
                        {
                            if (!simulateLoss)
                                throw new Exception("connection lost while streaming: " + session.LastError);
                            Thread.Sleep(100);
                            continue;
                        }
                        // Hue wheel, channels phase shifted, one turn every 5 s
                        double t = clock.ElapsedMilliseconds / 5000.0;
                        for (int i = 0; i < n; i++)
                        {
                            Color c = Wheel((t + (double)i / Math.Max(1, n)) % 1.0);
                            rgb[i * 3] = (ushort)(c.R * 257);
                            rgb[i * 3 + 1] = (ushort)(c.G * 257);
                            rgb[i * 3 + 2] = (ushort)(c.B * 257);
                        }
                        session.Send(ids, rgb, n);
                        frames++;
                        if (frames == 50)
                        {
                            foreach (string light in session.Area.LightServices)
                            {
                                bool? on = (bool?)HueClipV2.Send("GET", "/clip/v2/resource/light/" + light, null)["data"]?[0]?["on"]?["on"];
                                output("      while streaming: light " + light.Substring(0, 8) + "… on = " + on);
                            }
                        }
                        Thread.Sleep(20);
                    }
                    output(string.Format("PASS  {0} frames in {1} s ({2:0.0} fps), state {3}", frames, seconds, frames / (double)seconds, session.State));
                    if (simulateLoss && reconnects == 0)
                        throw new Exception("no reconnect after the simulated loss");
                    session.Stop();
                }
                Thread.Sleep(500);
                output("PASS  stopped, bridge status now: " + HueClipV2.GetEntertainmentArea(area.ID).Status);
                foreach (string light in HueClipV2.GetEntertainmentArea(area.ID).LightServices)
                {
                    bool? on = (bool?)HueClipV2.Send("GET", "/clip/v2/resource/light/" + light, null)["data"]?[0]?["on"]?["on"];
                    output((on == false ? "PASS" : "FAIL") + "  light " + light.Substring(0, 8) + "… on = " + on);
                }
                return true;
            }
            catch (Exception ex)
            {
                output("FAIL  " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        private static Color Wheel(double h)
        {
            double r = Math.Max(0, Math.Min(1, Math.Abs(h * 6 - 3) - 1));
            double g = Math.Max(0, Math.Min(1, 2 - Math.Abs(h * 6 - 2)));
            double b = Math.Max(0, Math.Min(1, 2 - Math.Abs(h * 6 - 4)));
            return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
        }

        private static KeyValuePair<string, Action> Test(string name, Action body)
        {
            return new KeyValuePair<string, Action>(name, body);
        }

        private static void Hmac(string keyHex, byte[] data, string expected)
        {
            using (var h = new HMACSHA256(TlsPrf.FromHex(keyHex)))
                Equal(expected, TlsPrf.ToHex(h.ComputeHash(data)));
        }

        private static void TestPrf()
        {
            byte[] secret = TlsPrf.FromHex("9bbe436ba940f017b17652849a71db35");
            byte[] seed = TlsPrf.FromHex("a0ba9f936cda311827a6f796ffd5198c");
            byte[] output = TlsPrf.Compute(secret, "test label", seed, 100);
            Equal("e3f229ba727be17b8d122620557cd453c2aab21d07c3d495329b52d4e61edb5a6b301791e90d35c9c9a46b4e14baf9af0fa022f7077def17abfd3797c0564bab"
                + "4fbc91666e9def9b97fce34f796789baa48082d122ee42c5a72e5a5110fff70187347b66", TlsPrf.ToHex(output));
        }

        private static void Gcm(string keyHex, string ivHex, string ptHex, string aadHex, string ctHex, string tagHex)
        {
            byte[] key = TlsPrf.FromHex(keyHex), iv = TlsPrf.FromHex(ivHex), pt = TlsPrf.FromHex(ptHex);
            byte[] aad = aadHex.Length == 0 ? null : TlsPrf.FromHex(aadHex);
            byte[] ct = new byte[pt.Length], tag = new byte[16], back = new byte[pt.Length];
            using (var gcm = new AesGcmCng(key))
            {
                gcm.Encrypt(iv, pt, 0, pt.Length, ct, 0, tag, 0, aad);
                Equal(ctHex, TlsPrf.ToHex(ct));
                Equal(tagHex, TlsPrf.ToHex(tag));
                True(gcm.Decrypt(iv, ct, 0, ct.Length, tag, 0, back, 0, aad), "decrypt rejected a valid tag");
                Equal(ptHex, TlsPrf.ToHex(back));
                tag[0] ^= 1;
                True(!gcm.Decrypt(iv, ct, 0, ct.Length, tag, 0, back, 0, aad), "decrypt accepted a modified tag");
                if (ct.Length > 0)
                {
                    tag[0] ^= 1;
                    ct[ct.Length - 1] ^= 0x80;
                    True(!gcm.Decrypt(iv, ct, 0, ct.Length, tag, 0, back, 0, aad), "decrypt accepted modified ciphertext");
                }
            }
        }

        private static void TestPremaster()
        {
            byte[] pms = TlsPrf.PskPremaster(TlsPrf.FromHex("00112233445566778899aabbccddeeff"));
            Equal("0010" + "00000000000000000000000000000000" + "0010" + "00112233445566778899aabbccddeeff", TlsPrf.ToHex(pms));
        }

        private static void TestFinished()
        {
            byte[] master = new byte[48];
            byte[] transcript = Encoding.ASCII.GetBytes("handshake messages");
            byte[] client = HueDtlsClient.FinishedVerifyData(master, "client finished", transcript);
            byte[] server = HueDtlsClient.FinishedVerifyData(master, "server finished", transcript);
            True(client.Length == 12 && server.Length == 12, "verify_data must be 12 bytes");
            True(TlsPrf.ToHex(client) != TlsPrf.ToHex(server), "labels must give different values");
            byte[] hash;
            using (var sha = SHA256.Create())
                hash = sha.ComputeHash(transcript);
            Equal(TlsPrf.ToHex(TlsPrf.Compute(master, "client finished", hash, 12)), TlsPrf.ToHex(client));
        }

        private static void TestHueStream()
        {
            string id = "1A8D99CC-967B-44F2-9202-43F976C0FA6B";
            byte[] buffer = new byte[200];
            int size = HueStreamMessage.Build(buffer, 7, id, new byte[] { 0, 5 }, new ushort[] { 0xFFFF, 0x0102, 0, 0x1234, 0x8000, 0x00FF }, 2);
            Equal(66, size);
            Equal("HueStream", Encoding.ASCII.GetString(buffer, 0, 9));
            Equal("0200" + "07" + "0000" + "00" + "00", TlsPrf.ToHex(Slice(buffer, 9, 7)));
            Equal(id.ToLowerInvariant(), Encoding.ASCII.GetString(buffer, 16, 36));
            Equal("00" + "ffff" + "0102" + "0000", TlsPrf.ToHex(Slice(buffer, 52, 7)));
            Equal("05" + "1234" + "8000" + "00ff", TlsPrf.ToHex(Slice(buffer, 59, 7)));
        }

        private static void TestScanRectangle()
        {
            // Center light, 20 % region of a 640x360 frame
            Equal(new Rectangle(256, 144, 128, 72), CDeviceHueEntertainment.ScanRectangle(new EntertainmentChannel { X = 0, Z = 0 }, 640, 360, 20));
            // Top left corner stays inside the frame
            Equal(new Rectangle(0, 0, 128, 72), CDeviceHueEntertainment.ScanRectangle(new EntertainmentChannel { X = -1, Z = 1 }, 640, 360, 20));
            // Bottom right
            Equal(new Rectangle(512, 288, 128, 72), CDeviceHueEntertainment.ScanRectangle(new EntertainmentChannel { X = 1, Z = -1 }, 640, 360, 20));
            // Out of range positions are clamped
            Equal(new Rectangle(512, 0, 128, 72), CDeviceHueEntertainment.ScanRectangle(new EntertainmentChannel { X = 3, Z = 2 }, 640, 360, 20));
            // Lights never placed in the Hue app (all at 0/0/0) are spread from left to right
            var unplaced = new List<EntertainmentChannel> { new EntertainmentChannel { ID = 0 }, new EntertainmentChannel { ID = 1 } };
            List<EntertainmentChannel> spread = CDeviceHueEntertainment.EffectivePositions(unplaced);
            Equal(-0.5, spread[0].X);
            Equal(0.5, spread[1].X);
            Equal((byte)1, spread[1].ID);
            var placed = new List<EntertainmentChannel> { new EntertainmentChannel { ID = 0, X = -1 }, new EntertainmentChannel { ID = 1, X = 1 } };
            True(ReferenceEquals(placed, CDeviceHueEntertainment.EffectivePositions(placed)), "placed lights must keep their positions");
        }

        private static void TestChannelFormat()
        {
            var list = new List<EntertainmentChannel>
            {
                new EntertainmentChannel { ID = 0, X = -0.5, Y = 0.8, Z = 0.25 },
                new EntertainmentChannel { ID = 12, X = 1, Y = -1, Z = -0.125 },
            };
            string text = EntertainmentChannel.Format(list);
            Equal("0:-0.5:0.8:0.25;12:1:-1:-0.125", text);
            Equal(text, EntertainmentChannel.Format(EntertainmentChannel.Parse(text)));
        }

        private static void TestSecrets()
        {
            string secret = "0123456789abcdef0123456789ABCDEF";
            string stored = HueSecrets.Protect(secret);
            True(stored.StartsWith("dpapi:", StringComparison.Ordinal) && !stored.Contains(secret), "secret stored in plain text");
            Equal(secret, HueSecrets.Unprotect(stored));
            True(HueSecrets.Unprotect(secret) == null, "plain value must not be accepted");
        }

        private static void TestHttpFallback()
        {
            // Old pairing never confirmed over HTTPS (no id): may still be a first generation bridge
            True(Configuration.HttpFallbackAllowed(false, ""), "old pairing without id: no fallback");
            True(Configuration.HttpFallbackAllowed(false, null), "old pairing without id: no fallback");
            // Paired over HTTP: stays on HTTP
            True(Configuration.HttpFallbackAllowed(true, "001788fffe23bfc2"), "HTTP pairing: no fallback");
            // HTTPS confirmed or discovered id with HTTPS pairing: never HTTP again
            True(!Configuration.HttpFallbackAllowed(false, "001788fffe23bfc2"), "HTTPS pairing falls back to HTTP");
            // Only a closed port counts, never a refused certificate or a timeout
            True(Configuration.IsNoHttps(WebExceptionStatus.ConnectFailure), "connection refused not detected");
            True(!Configuration.IsNoHttps(WebExceptionStatus.TrustFailure), "certificate error treated as no HTTPS");
            True(!Configuration.IsNoHttps(WebExceptionStatus.SecureChannelFailure), "TLS error treated as no HTTPS");
            True(!Configuration.IsNoHttps(WebExceptionStatus.Timeout), "timeout treated as no HTTPS");
        }

        private static void TestClipLights()
        {
            JToken lights = JToken.Parse(@"{""data"":[
                {""id"":""l1"",""id_v1"":""/lights/3"",""owner"":{""rid"":""d1""},""metadata"":{""name"":""Lamp left""},
                 ""dimming"":{},""color_temperature"":{},""color"":{}},
                {""id"":""l2"",""id_v1"":""/lights/4"",""owner"":{""rid"":""d2""},""metadata"":{""name"":""Desk""},""dimming"":{}},
                {""id"":""l3"",""id_v1"":""/lights/5"",""owner"":{""rid"":""d3""},""metadata"":{""name"":""Strip A""},""color"":{}},
                {""id"":""l4"",""id_v1"":""/lights/6"",""owner"":{""rid"":""d3""},""metadata"":{""name"":""Strip B""},""color"":{}}]}");
            JToken devices = JToken.Parse(@"{""data"":[{""id"":""d1"",""product_data"":{""model_id"":""LCT015""}},
                {""id"":""d2"",""product_data"":{""model_id"":""LWB010""}},{""id"":""d3"",""product_data"":{""model_id"":""X""}}]}");
            JToken zigbee = JToken.Parse(@"{""data"":[{""owner"":{""rid"":""d1""},""mac_address"":""00:17:88:01:10:5C:AD:6B""},
                {""owner"":{""rid"":""d3""},""mac_address"":""00:17:88:01:00:00:00:01""}]}");
            List<Light> list = LightCollection.Parse(lights, devices, zigbee);
            Equal(4, list.Count);
            Light left = list[0];
            Equal("3", left.ID);
            Equal("Lamp left", left.Name);
            Equal("Extended color light", left.Type);
            Equal("LCT015", left.ModelID);
            Equal("00:17:88:01:10:5c:ad:6b", left.UniqueID);
            True(left.IsColorLight, "color light not detected");
            Equal("Dimmable light", list[1].Type);
            True(!list[1].IsColorLight, "white light listed as color light");
            Equal("clip:l2", list[1].UniqueID);
            Equal("Color light", list[2].Type);
            Equal("00:17:88:01:00:00:00:01#5", list[2].UniqueID);

            var collection = new LightCollection(list);
            True(collection.Find("00:17:88:01:10:5c:ad:6b") == left, "new id not found");
            True(collection.Find("00:17:88:01:10:5c:ad:6b-0b") == left, "old API id not found");
            True(collection.Find("00:17:88:01:00:00:00:01#6") == list[3], "multi light id not found");
            True(collection.Find("00:17:88:01:00:00:00:01-0b") == null, "ambiguous old id matched");
            True(collection.Find("00:17:88:01:ff:ff:ff:ff-0b") == null, "unknown id matched");
            True(collection.Find(null) == null, "empty id matched");
        }

        private static void TestBridgeCertMatch()
        {
            True(HueClipV2.IsTrustedBridgeCertificate("001788fffe23bfc2", "001788fffe23bfc2"), "same id refused");
            // /api/0/config reports the id in upper case, the certificate in lower case
            True(HueClipV2.IsTrustedBridgeCertificate("001788FFFE23BFC2", "001788fffe23bfc2"), "case difference refused");
            Equal("001788fffe23bfc2", Configuration.NormalizeBridgeId(" 001788FFFE23BFC2 "));
        }

        private static void TestBridgeCertMismatch()
        {
            True(!HueClipV2.IsTrustedBridgeCertificate("001788fffe23bfc2", "001788fffe23bfc3"), "other bridge id accepted");
            True(!HueClipV2.IsTrustedBridgeCertificate("001788fffe23bfc2", "192.168.0.2"), "IP address as CN accepted");
            True(!HueClipV2.IsTrustedBridgeCertificate("001788fffe23bfc2", ""), "empty CN accepted");
            True(!HueClipV2.IsTrustedBridgeCertificate("001788fffe23bfc2", null), "missing CN accepted");
            True(!HueClipV2.IsTrustedBridgeCertificate("001788fffe23bfc2", "001788fffe23bfc2x"), "longer CN accepted");
        }

        private static void TestBridgeCertNoStoredId()
        {
            True(HueClipV2.IsTrustedBridgeCertificate(null, "001788fffe23bfc2"), "no stored id: certificate refused");
            True(HueClipV2.IsTrustedBridgeCertificate("", "anything"), "empty stored id: certificate refused");
            True(Configuration.NormalizeBridgeId("not-a-bridge-id") == null, "invalid id accepted");
            True(Configuration.NormalizeBridgeId("001788fffe23bfc") == null, "15 characters accepted");
        }

        private static void TestNewAreaPositions()
        {
            // auto, left, auto, top right: the two auto lights spread over the width
            List<EntertainmentChannel> p = frmHueCreateArea.ResolvePositions(new[] { 0, 1, 0, 4 });
            Equal(-0.5, p[0].X); Equal(0.0, p[0].Z);
            Equal(-1.0, p[1].X); Equal(0.0, p[1].Z);
            Equal(0.5, p[2].X);
            Equal(1.0, p[3].X); Equal(1.0, p[3].Z);
            Equal(1.0, p[3].Y);
        }

        private static void TestLightSettings()
        {
            Color dark = Color.FromArgb(40, 30, 20);
            // Neutral settings keep the color
            Equal(dark.ToArgb(), CDeviceHueEntertainment.ApplyLightSettings(dark, 100, 0, 100, 100, 100, 100).ToArgb());
            // Value gain 200 % doubles the brightness
            Equal(Color.FromArgb(80, 60, 40).ToArgb(), CDeviceHueEntertainment.ApplyLightSettings(dark, 200, 0, 100, 100, 100, 100).ToArgb());
            // ... and is capped at 255 per channel
            Equal(Color.FromArgb(255, 255, 100).ToArgb(), CDeviceHueEntertainment.ApplyLightSettings(Color.FromArgb(200, 150, 50), 200, 0, 100, 100, 100, 100).ToArgb());
            // Minimum brightness 20 % = 51 as lower limit per channel (after the gain, like the firmware)
            Equal(Color.FromArgb(51, 51, 51).ToArgb(), CDeviceHueEntertainment.ApplyLightSettings(Color.Black, 300, 20, 100, 100, 100, 100).ToArgb());
            // Maximum brightness and color shares last
            Equal(Color.FromArgb(40, 15, 0).ToArgb(), CDeviceHueEntertainment.ApplyLightSettings(Color.FromArgb(80, 60, 0), 100, 0, 100, 50, 100, 50).ToArgb());
        }

        private static void TestLookNeutral()
        {
            WithLook(100, LightLookMode.Normal, () =>
            {
                var look = new LightLook();
                for (int v = 0; v < 256; v++)
                {
                    look.Begin(1);
                    look.Apply(0, Color.FromArgb(v, 255 - v, v / 2), out float r, out float g, out float b);
                    Equal(v + "," + (255 - v) + "," + v / 2, LightLook.ToByte(r) + "," + LightLook.ToByte(g) + "," + LightLook.ToByte(b));
                    Equal(v * 257, (int)(ushort)(r * 257 + 0.5f));   // 16 bit for Hue
                }
            });
        }

        private static void TestLookModes()
        {
            float r, g, b;
            WithLook(50, LightLookMode.Normal, () =>
            {
                var look = new LightLook();
                look.Begin(1, 0);
                look.Apply(0, Color.FromArgb(200, 100, 0), out r, out g, out b);
                Equal("100,50,0", LightLook.ToByte(r) + "," + LightLook.ToByte(g) + "," + LightLook.ToByte(b));
                Equal(Color.FromArgb(200, 100, 0).ToArgb(), look.Samples()[0]);   // shown without the dimming
            });
            WithLook(100, LightLookMode.Vivid, () =>
            {
                var look = new LightLook();
                look.Begin(2, 0);
                look.Apply(0, Color.FromArgb(200, 100, 20), out r, out g, out b);
                Equal("200,60,0", LightLook.ToByte(r) + "," + LightLook.ToByte(g) + "," + LightLook.ToByte(b));
                look.Apply(1, Color.FromArgb(90, 90, 90), out r, out g, out b);               // gray stays gray
                Equal("90,90,90", LightLook.ToByte(r) + "," + LightLook.ToByte(g) + "," + LightLook.ToByte(b));
            });
            WithLook(100, LightLookMode.Calm, () =>
            {
                var look = new LightLook();
                look.Begin(1, 0);
                look.Apply(0, Color.Black, out r, out g, out b);
                look.Begin(1, 33);
                look.Apply(0, Color.White, out r, out g, out b);
                True(r > 0 && r < 30, "the first step is small");                      // one frame: only a small step
                for (int i = 0; i < 150; i++)
                {
                    look.Begin(1, 33);
                    look.Apply(0, Color.White, out r, out g, out b);
                }
                Equal(255, (int)LightLook.ToByte(r));       // ... but it arrives
            });
        }

        private static void WithLook(int brightness, LightLookMode mode, Action body)
        {
            int oldBrightness = LightLook.Brightness;
            LightLookMode oldMode = LightLook.Mode;
            try
            {
                LightLook.Brightness = brightness;
                LightLook.Mode = mode;
                body();
            }
            finally
            {
                LightLook.Brightness = oldBrightness;
                LightLook.Mode = oldMode;
            }
        }

        private static void TestAutoPlaces()
        {
            Equal("3", string.Join(",", frmHueLamps.AutoPlaces(1)));          // top
            Equal("1,5", string.Join(",", frmHueLamps.AutoPlaces(2)));        // left, right
            Equal("1,3,5", string.Join(",", frmHueLamps.AutoPlaces(3)));
            Equal("1,3,5,7", string.Join(",", frmHueLamps.AutoPlaces(4)));
            Equal(10, frmHueLamps.AutoPlaces(10).Length);
        }

        private static void TestMdnsQuery()
        {
            Equal("000000000001000000000000" + "045f687565" + "045f746370" + "056c6f63616c" + "00" + "000c8001",
                TlsPrf.ToHex(HueDiscovery.BuildMdnsQuery()));
        }

        private static void TestPositionFromSectors()
        {
            // Sectors 0-2: right edge -> x = 1, z = 0
            EntertainmentChannel right = HuePcGroup.PositionFromSectors(new byte[] { 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
            Equal(1.0, right.X); Equal(0.0, Math.Round(right.Z, 3));
            // Sector 4: top center
            EntertainmentChannel top = HuePcGroup.PositionFromSectors(new byte[] { 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0 });
            Equal(0.0, top.X); Equal(1.0, top.Z);
            // Sectors 6-8: left edge
            Equal(-1.0, HuePcGroup.PositionFromSectors(new byte[] { 0, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 0 }).X);
            True(HuePcGroup.AreaName.StartsWith("AmbiBack PC ") && HuePcGroup.AreaName.Length <= 32, "area name");
        }

        private static void TestColorLight()
        {
            True(new Light { Type = "Extended color light" }.IsColorLight, "extended color light");
            True(new Light { Type = "Color light" }.IsColorLight, "color light");
            True(!new Light { Type = "On/Off plug-in unit" }.IsColorLight, "plug must be left out");
            True(!new Light { Type = "Dimmable light" }.IsColorLight, "white only light must be left out");
            True(!new Light { Type = "Color temperature light" }.IsColorLight, "color temperature light must be left out");
        }

        /// <summary>Read only: streaming capable lights (CLIP v2) and the v1 light types. Prints no secrets.</summary>
        public static bool RunBridgeInfo(string ip, string credFile, Action<string> output)
        {
            try
            {
                Configuration.DeviceIP = IPAddress.Parse(ip);
                string[] cred = (HueSecrets.Unprotect(System.IO.File.ReadAllText(credFile)) ?? "").Split('\n');
                if (cred.Length != 2)
                    throw new Exception("no stored credentials, run --hue-bridge-test first");
                Configuration.Username = cred[0];
                Configuration.ClientKey = cred[1];
                List<StreamingLight> lights = HueClipV2.GetStreamingLights();
                output("PASS  " + lights.Count + " streaming capable light(s):");
                foreach (StreamingLight l in lights)
                    output("      " + l.Name + " (" + l.Product + ")");
                output("      v1 lights:");
                foreach (Light l in new LightCollection())
                    output("      " + l.Name + ": " + l.Type + (l.IsColorLight ? "" : "  -> not listed"));
                return true;
            }
            catch (Exception ex)
            {
                output("FAIL  " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        private static void TestScreenArrange()
        {
            float columns, rows;
            // 4K right of Full HD, moved down: the same height, no gap
            Rectangle[] a = ScreenSpan.Arrange(new[] { new Rectangle(1920, 300, 3840, 2160), new Rectangle(0, 0, 1920, 1080) }, out columns, out rows);
            Equal(new Rectangle(960, 0, 960, 540), a[0]);
            Equal(new Rectangle(0, 0, 960, 540), a[1]);
            True(columns == 2 && rows == 1, "side by side");
            a = ScreenSpan.Arrange(new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(200, -1080, 1920, 1080) }, out columns, out rows);
            Equal(new Rectangle(0, 270, 480, 270), a[0]);
            Equal(new Rectangle(0, 0, 480, 270), a[1]);
            True(columns == 1 && rows == 2, "one above the other");
            // Two beside each other and one above: as in Windows
            a = ScreenSpan.Arrange(new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 1920, 1080), new Rectangle(0, -1080, 1920, 1080) }, out columns, out rows);
            Equal(new Rectangle(480, 270, 480, 270), a[1]);
            True(columns == 2 && rows == 2, "corner");
            a = ScreenSpan.Arrange(new[] { Rectangle.Empty, Rectangle.Empty }, out columns, out rows);
            Equal(new Rectangle(480, 0, 480, 270), a[1]);
        }

        /// <summary>A lamp at the edge between two monitors is only drawn on the monitor it follows.</summary>
        private static void TestLampRegionsOnPart()
        {
            // 960 x 270 picture of two monitors side by side, a lamp on the right edge of the first one
            var joined = new List<LampRegion> { new LampRegion { Area = new RectangleF(0.45f, 0, 0.05f, 1), Color = Color.Lime } };
            List<LampRegion> first = AmbiMonitor.OnPart(joined, new RectangleF(0, 0, 480, 270), 960, 270);
            List<LampRegion> second = AmbiMonitor.OnPart(joined, new RectangleF(480, 0, 480, 270), 960, 270);
            Equal(1, first.Count);
            Equal(0, second.Count);
            Equal(Color.Lime, AmbiMonitor.ColorAt(first, 0.97f, 0.5f));

            // A region over both monitors is drawn on both, up to their edge
            joined[0] = new LampRegion { Area = new RectangleF(0.4f, 0, 0.2f, 0.1f), Color = Color.Red };
            Equal(1, AmbiMonitor.OnPart(joined, new RectangleF(0, 0, 480, 270), 960, 270).Count);
            second = AmbiMonitor.OnPart(joined, new RectangleF(480, 0, 480, 270), 960, 270);
            Equal(Color.Red, AmbiMonitor.ColorAt(second, 0.03f, 0.03f));
            Equal(0f, second[0].Area.X);
        }

        private static void TestScreenAreas()
        {
            // The same rectangles as before for a single monitor
            var lamp = new CDevicePhilipsHueLight();
            var all = new Rectangle[12];
            lamp.CalcRectangles(0, 0, 480, 271, 0, all);
            for (int i = 0; i < 12; i++)
                Equal(all[i], ScreenAreas.SectorRectangle(new Rectangle(0, 0, 480, 271), i, lamp.InnerSizePercent));

            var two = new[]
            {
                new ScreenPart { Key = 0, Area = new Rectangle(0, 0, 480, 270), Active = true },
                new ScreenPart { Key = 1, Area = new Rectangle(480, 0, 480, 270), Active = true },
            };
            Equal("1:7", ScreenAreas.FromJoined(0x007, two).ToString());                       // right
            Equal("0:448", ScreenAreas.FromJoined(0x1C0, two).ToString());                     // left
            Equal("0:8;1:32", ScreenAreas.FromJoined(0x010, two).ToString());                  // top middle: where they meet
            Equal("0:" + 0xFF8 + ";1:" + 0xE3F, ScreenAreas.FromJoined(0xFFF, two).ToString()); // the whole edge
            Equal("1:16", ScreenAreas.FromJoined(0x010, new[] { two[1] }).ToString());

            ScreenAreas areas = ScreenAreas.Of(0, 1 << 6).With(1, 2, true);
            Equal("0:64;1:4", areas.ToString());
            Equal(2, areas.Rectangles(two, 15).Count);
            two[0].Active = false;
            Equal(new Rectangle(960 - 72, 0, 72, 90), areas.Rectangles(two, 15)[0]);
            Equal(1, areas.Rectangles(two, 15).Count);
            Equal("0:64", areas.With(1, 2, false).ToString());
            Equal("0:0", areas.With(1, 2, false).With(0, 6, false).ToString());
            Equal("1:4", ScreenAreas.Of(0, 0).With(1, 2, true).ToString());
            Equal("0:64", ScreenAreas.Parse("0:64;1:4").MovedTo(new[] { 0 }).ToString());       // a monitor less keeps the rest
            Equal("0:64;1:4", ScreenAreas.Parse("0:64;1:4").MovedTo(new[] { 1, 0 }).ToString());
            Equal("1:4;2:68", ScreenAreas.Parse("0:64;1:4").MovedTo(new[] { 1, 2 }).ToString());
            Equal("2:448", ScreenAreas.Of(0, 448).MovedTo(new[] { 2 }).ToString());             // "left" moves along
            True(ScreenAreas.Of(0, 0).MovedTo(new[] { 1 }).IsEmpty, "nothing chosen");
            Equal("0:64;1:4", ScreenAreas.Parse("0:64;1:4;x;2:").ToString());
            True(ScreenAreas.Parse("").IsEmpty && ScreenAreas.Parse(null).IsEmpty, "empty");
        }

        private static FrameBuffer TestScreen(int key, int left, Color color, Func<bool> running)
        {
            var f = new FrameBuffer { Key = key, Desktop = new Rectangle(left, 0, 1920, 1080), Running = running };
            using (var bmp = new Bitmap(480, 270, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp)) g.Clear(color);
                f.Update(bmp);
            }
            return f;
        }

        private static void TestScreenSpan()
        {
            bool second = true;
            var span = new ScreenSpan(new[] { TestScreen(0, 1920, Color.Red, null), TestScreen(1, 0, Color.Blue, () => second) });
            Func<int, string> at = x => span.Pixels[x * 4 + 2] + "," + span.Pixels[x * 4 + 1] + "," + span.Pixels[x * 4];
            Equal(960, span.Width);
            Equal("0,0,255", at(10));
            Equal("255,0,0", at(900));
            long frame = span.FrameNumber;
            int layout = span.Layout;
            span.Refresh();
            Equal(frame, span.FrameNumber);

            // A strip goes around both, its regions are as deep as on one monitor
            var strip = new CDeviceWled("t", IPAddress.Loopback) { Frame = span };
            strip.SetPixelHori(4);
            strip.SetPixelVert(2);
            var r = new Rectangle[12];
            strip.CalcStripRectangles((byte)DsFlexSetups.Left_Clock_bottom_left_up, 2, 4, 12, 0, 0, span.Width, span.Height, 0, r);
            Equal(new Rectangle(0, 135, 72, 135), r[0]);
            Equal(new Rectangle(0, 0, 240, 40), r[2]);

            second = false;
            span.Refresh();
            Equal("0,0,0", at(10));
            Equal("255,0,0", at(900));
            True(span.Layout != layout && span.FrameNumber != frame && !span.IsCaptureInterrupted(), "change is reported");
            second = true;
            span.Refresh();
            Equal("0,0,255", at(10));
        }

        private static void TestScreenAreasXml()
        {
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceLifx));
            var lamp = new CDeviceLifx("Lamp", IPAddress.Loopback) { Areas = ScreenAreas.Parse("0:64;1:4") };
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, lamp);
            Equal("0:64;1:4", ((CDeviceLifx)serializer.Deserialize(new System.IO.StringReader(writer.ToString()))).Areas.ToString());
            // Without a choice the file is the same as before; an unknown last element does no harm
            string text = writer.ToString().Replace("ScreenAreas", "FutureSetting");
            var copy = (CDeviceLifx)serializer.Deserialize(new System.IO.StringReader(text));
            True(copy.Areas.IsEmpty && copy.GetDeviceName() == "Lamp", "unknown element");

            serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDevicePhilipsHueLight));
            var hue = new CDevicePhilipsHueLight(DeviceType.PhilipsHueColorLight, "Hue") { InGroup = true, Areas = ScreenAreas.Of(1, 7) };
            writer = new System.IO.StringWriter();
            serializer.Serialize(writer, hue);
            var hueCopy = (CDevicePhilipsHueLight)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            True(hueCopy.InGroup, "member");
            Equal("1:7", hueCopy.Areas.ToString());
        }

        private static void TestDeviceXml()
        {
            var area = new EntertainmentArea { ID = "1a8d99cc-967b-44f2-9202-43f976c0fa6b", Name = "TV" };
            area.Channels.Add(new EntertainmentChannel { ID = 0, X = -1, Y = 1, Z = 0.5 });
            area.Channels.Add(new EntertainmentChannel { ID = 1, X = 1, Y = 1, Z = 0.5 });
            var device = new CDeviceHueEntertainment(area) { FramesPerSecond = 40, InnerSizePercent = 30, ColorBluePercent = 80, ValueGainPercent = 250 };
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceHueEntertainment));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            var copy = (CDeviceHueEntertainment)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            copy.SetDeviceID();
            Equal(device.GetDeviceID(), copy.GetDeviceID());
            Equal(area.ID, copy.HueConfigID);
            Equal("TV", copy.GetDeviceName());
            Equal(device.HueChannels, copy.HueChannels);
            Equal((byte)40, copy.FramesPerSecond);
            Equal((byte)30, copy.InnerSizePercent);
            Equal((byte)80, copy.ColorBluePercent);
            Equal(250, copy.ValueGainPercent);
        }

        private static void TestDdpPacket()
        {
            var packets = new List<byte[]>();
            CDeviceWled.BuildDdpPackets(new byte[] { 1, 2, 3, 4, 5, 6 }, 6, 7, packets);
            Equal(1, packets.Count);
            // flags v1 + push, sequence, RGB 8 bit, id 1, offset 0, length 6, data
            Equal("41070b01" + "00000000" + "0006" + "010203040506", TlsPrf.ToHex(packets[0]));
        }

        private static void TestDdpSplit()
        {
            var packets = new List<byte[]>();
            byte[] data = new byte[600 * 3];
            data[1440] = 0xAB;
            CDeviceWled.BuildDdpPackets(data, data.Length, 1, packets);
            Equal(2, packets.Count);
            Equal((byte)0x40, packets[0][0]);   // no push on the first packet
            Equal((byte)0x41, packets[1][0]);   // push on the last
            Equal(CDeviceWled.DdpHeaderLength + 1440, packets[0].Length);
            Equal(CDeviceWled.DdpHeaderLength + 360, packets[1].Length);
            Equal("000005a0" + "0168", TlsPrf.ToHex(Slice(packets[1], 4, 6)));   // offset 1440, length 360
            Equal((byte)0xAB, packets[1][CDeviceWled.DdpHeaderLength]);
        }

        private static void TestWledInfo()
        {
            IPAddress ip = IPAddress.Parse("192.168.0.42");
            CDeviceWled.WledInfo info = CDeviceWled.ParseInfo(ip,
                "{\"ver\":\"0.15.0\",\"leds\":{\"count\":120,\"rgbw\":false},\"name\":\"TV strip\",\"brand\":\"WLED\",\"mac\":\"a8:03:2a:12:34:56\"}");
            Equal("TV strip", info.Name);
            Equal("0.15.0", info.Version);
            Equal(120, info.LedCount);
            Equal("a8032a123456", info.Mac);
            True(CDeviceWled.ParseInfo(ip, "{\"name\":\"Other\"}") == null, "a device without brand WLED must be left out");

            CDeviceWled device = CDeviceWled.FromInfo(info);
            Equal("WledDdp_a8032a123456", device.GetDeviceID());
            Equal(ip, device.GetIPAddress());
            Equal(120, device.PixelTotal);
        }

        private static void TestWledXml()
        {
            var device = new CDeviceWled("Desk", IPAddress.Parse("10.0.0.7"))
            {
                PixelHori = 30, PixelVert = 17, FlexSetupPort1 = (byte)DsFlexSetups.Top_Clock_top_left_right,
                Port = 4049, FramesPerSecond = 40, FrameDelay = 120, ValueGainPercent = 150, ColorRedPercent = 90,
                ReceiverLedCount = 94, ReceiverInfo = "WLED 0.15.0", InternalNetworkMAC = "a8032a123456",
            };
            device.SetDeviceID();
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceWled));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            var copy = (CDeviceWled)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            copy.SetDeviceID();
            Equal(device.GetDeviceID(), copy.GetDeviceID());
            Equal("Desk", copy.GetDeviceName());
            Equal(IPAddress.Parse("10.0.0.7"), copy.GetIPAddress());
            Equal((byte)30, copy.PixelHori);
            Equal((byte)17, copy.PixelVert);
            Equal((byte)DsFlexSetups.Top_Clock_top_left_right, copy.FlexSetupPort1);
            Equal(4049, copy.Port);
            Equal((byte)40, copy.FramesPerSecond);
            Equal(120, copy.FrameDelay);
            Equal(150, copy.ValueGainPercent);
            Equal((byte)90, copy.ColorRedPercent);
            Equal(94, copy.ReceiverLedCount);
            Equal("WLED 0.15.0", copy.ReceiverInfo);
        }

        private static void TestGoveeRazerEnable()
        {
            // Bytes and base64 as used by Govee's DreamView / Razer integration
            Equal("bb0001b1010a", TlsPrf.ToHex(CDeviceGovee.RazerEnablePacket(true)));
            Equal("bb0001b1000b", TlsPrf.ToHex(CDeviceGovee.RazerEnablePacket(false)));
            Equal("uwABsQEK", Convert.ToBase64String(CDeviceGovee.RazerEnablePacket(true)));
            Equal("uwABsQAL", Convert.ToBase64String(CDeviceGovee.RazerEnablePacket(false)));
        }

        private static void TestGoveeRazerColors()
        {
            byte[] colors = { 0xFF, 0x00, 0x00, 0x00, 0x80, 0x40 };
            byte[] p = CDeviceGovee.RazerColorPacket(colors, 2);
            // BB, length 2 + 3 * 2 = 8, B0, no gradient, 2 colors, RGB RGB, XOR of all bytes before
            byte xor = 0;
            for (int i = 0; i < p.Length - 1; i++)
                xor ^= p[i];
            Equal("bb0008b00002ff0000008040", TlsPrf.ToHex(p).Substring(0, 24));
            Equal(13, p.Length);
            Equal(xor, p[p.Length - 1]);

            // More LEDs than one frame takes: capped at 255, length in two bytes
            byte[] big = CDeviceGovee.RazerColorPacket(new byte[300 * 3], 300);
            Equal(255, (int)big[5]);
            Equal(2 + 3 * 255, big[1] << 8 | big[2]);
            Equal(4 + 2 + 3 * 255 + 1, big.Length);
        }

        private static void TestGoveeCommands()
        {
            Equal("{\"msg\":{\"cmd\":\"razer\",\"data\":{\"pt\":\"uwABsQEK\"}}}", CDeviceGovee.RazerCommand(CDeviceGovee.RazerEnablePacket(true)));
            Equal("{\"msg\":{\"cmd\":\"turn\",\"data\":{\"value\":1}}}", CDeviceGovee.TurnCommand(true));
            var color = Newtonsoft.Json.Linq.JObject.Parse(CDeviceGovee.ColorCommand(10, 20, 30));
            Equal("colorwc", (string)color["msg"]["cmd"]);
            Equal(20, (int)color["msg"]["data"]["color"]["g"]);
            Equal(0, (int)color["msg"]["data"]["colorTemInKelvin"]);
            Equal(0x0A141E, CDeviceGovee.AverageColor(new byte[] { 0, 0, 0, 20, 40, 60 }, 2));
        }

        private static void TestGoveeStatus()
        {
            var msg = Newtonsoft.Json.Linq.JObject.Parse("{\"msg\":{\"cmd\":\"devStatus\",\"data\":{\"onOff\":0,\"brightness\":40,\"color\":{\"r\":255,\"g\":128,\"b\":0},\"colorTemInKelvin\":0}}}")["msg"] as Newtonsoft.Json.Linq.JObject;
            var status = CDeviceGovee.ParseStatusMessage(msg);
            True(!status.On, "off");
            Equal(40, status.Brightness);
            Equal((byte)128, status.G);
            Equal(0, status.ColorTemInKelvin);
            var scan = Newtonsoft.Json.Linq.JObject.Parse("{\"msg\":{\"cmd\":\"scan\",\"data\":{\"ip\":\"10.0.0.2\"}}}")["msg"] as Newtonsoft.Json.Linq.JObject;
            True(CDeviceGovee.ParseStatusMessage(scan) == null, "only devStatus answers count");
            Equal("{\"msg\":{\"cmd\":\"brightness\",\"data\":{\"value\":100}}}", CDeviceGovee.BrightnessCommand(100));
            Equal("{\"msg\":{\"cmd\":\"brightness\",\"data\":{\"value\":1}}}", CDeviceGovee.BrightnessCommand(0));
            Equal("{\"msg\":{\"cmd\":\"devStatus\",\"data\":{}}}", CDeviceGovee.StatusCommand);
            var white = Newtonsoft.Json.Linq.JObject.Parse(CDeviceGovee.ColorCommand(0, 0, 0, 12000));
            Equal(9000, (int)white["msg"]["data"]["colorTemInKelvin"]);
            // Card text: off, on with color, on with white, no answer
            Equal(L.T("govee_state_off"), frmMain.GoveeStateText(status));
            status.On = true;
            string color = frmMain.GoveeStateText(status);
            True(color.Contains("40 %") && color.Contains("#FF8000"), color);
            status.ColorTemInKelvin = 2700;
            string kelvin = frmMain.GoveeStateText(status);
            True(kelvin.Contains("2700 K") && !kelvin.Contains("#"), kelvin);
            Equal(L.T("govee_state_none"), frmMain.GoveeStateText(null));
        }

        private static void TestGoveeRestore()
        {
            string razerOff = CDeviceGovee.RazerCommand(CDeviceGovee.RazerEnablePacket(false));
            // No answer at the start: only razer mode ends, as before
            var none = CDeviceGovee.RestoreCommands(null, CDeviceGovee.ModeSegments);
            Equal(1, none.Count);
            Equal(razerOff, none[0]);
            Equal(0, CDeviceGovee.RestoreCommands(null, CDeviceGovee.ModeSingleColor).Count);
            // Was off with a color: brightness, color, then off
            var off = new CDeviceGovee.GoveeStatus { On = false, Brightness = 40, R = 1, G = 2, B = 3 };
            var single = CDeviceGovee.RestoreCommands(off, CDeviceGovee.ModeSingleColor);
            Equal(3, single.Count);
            Equal(CDeviceGovee.BrightnessCommand(40), single[0]);
            Equal(CDeviceGovee.ColorCommand(1, 2, 3), single[1]);
            Equal(CDeviceGovee.TurnCommand(false), single[2]);
            // Was on in white: segments mode leaves the color to the light (its scene comes back)
            var on = new CDeviceGovee.GoveeStatus { On = true, Brightness = 80, ColorTemInKelvin = 4000 };
            var segments = CDeviceGovee.RestoreCommands(on, CDeviceGovee.ModeSegments);
            Equal(2, segments.Count);
            Equal(razerOff, segments[0]);
            Equal(CDeviceGovee.BrightnessCommand(80), segments[1]);
            Equal(CDeviceGovee.ColorCommand(0, 0, 0, 4000), CDeviceGovee.RestoreCommands(on, CDeviceGovee.ModeSingleColor)[1]);
        }

        private static void TestGoveeStatusQuery()
        {
            // A light on the loopback: answers devStatus to the port that asked, like the real ones to 4002
            using (var light = new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback, CDeviceGovee.ControlPort)))
            {
                var answering = new Thread(() =>
                {
                    try
                    {
                        light.Client.ReceiveTimeout = 3000;
                        IPEndPoint from = null;
                        byte[] request = light.Receive(ref from);
                        if (Encoding.UTF8.GetString(request).Contains("devStatus"))
                        {
                            byte[] answer = Encoding.UTF8.GetBytes("{\"msg\":{\"cmd\":\"devStatus\",\"data\":{\"onOff\":1,\"brightness\":55,\"color\":{\"r\":9,\"g\":8,\"b\":7},\"colorTemInKelvin\":0}}}");
                            light.Send(answer, answer.Length, from);
                        }
                    }
                    catch (System.Net.Sockets.SocketException)
                    {
                    }
                }) { IsBackground = true };
                answering.Start();
                var status = CDeviceGovee.QueryStatus(IPAddress.Loopback, 2000, 1);
                answering.Join(3000);
                True(status != null, "the light answered");
                Equal(55, status.Brightness);
                Equal((byte)9, status.R);
            }
        }

        private static void TestGoveeScan()
        {
            var info = CDeviceGovee.ParseScanResponse("{\"msg\":{\"cmd\":\"scan\",\"data\":{\"ip\":\"192.168.1.23\",\"device\":\"1F:80:C5:32:32:36:72:4E\",\"sku\":\"H6199\",\"bleVersionHard\":\"3.01.01\",\"bleVersionSoft\":\"1.03.01\",\"wifiVersionHard\":\"1.00.10\",\"wifiVersionSoft\":\"1.02.03\"}}}");
            Equal(IPAddress.Parse("192.168.1.23"), info.Address);
            Equal("H6199", info.Sku);
            Equal("1.02.03", info.WifiVersion);
            var device = CDeviceGovee.FromInfo(info);
            Equal("GoveeLan_1f80c5323236724e", device.GetDeviceID());
            Equal("Govee H6199", device.GetDeviceName());
            True(CDeviceGovee.ParseScanResponse("{\"msg\":{\"cmd\":\"devStatus\",\"data\":{}}}") == null, "only scan answers count");
        }

        private static void TestGoveeModelSegments()
        {
            CDeviceGovee New(string sku) => CDeviceGovee.FromInfo(new CDeviceGovee.GoveeInfo { Address = IPAddress.Parse("10.0.0.5"), DeviceId = "1F:80", Sku = sku });
            // Known model: count and layout are filled in, 20 colors for 20 segments
            CDeviceGovee device = New("H619A");
            Equal(20, device.ReceiverLedCount);
            Equal(20, device.PixelTotal);
            Equal(CDeviceGovee.ModeSegments, device.Mode);
            // The cloud does not change it; for other models it does
            device.ApplyCloud(new GoveeCloud.CloudDevice { Sku = "H619A", Name = "", Segments = 15 });
            Equal(20, device.ReceiverLedCount);
            CDeviceGovee bars = New("H6056");
            bars.ApplyCloud(new GoveeCloud.CloudDevice { Sku = "H6056", Name = "", Segments = 15 });
            Equal(12, bars.ReceiverLedCount);
            Equal((byte)6, bars.BarSegments);
            Equal((byte)5, New("H6047").BarSegments);
            CDeviceGovee other = New("H6199");
            Equal(0, other.ReceiverLedCount);
            Equal(16, other.PixelTotal);
            other.ApplyCloud(new GoveeCloud.CloudDevice { Sku = "H6199", Name = "", Segments = 10 });
            Equal(10, other.ReceiverLedCount);
            Equal((byte)5, other.BarSegments);

            // Settings of an older version: filled in too, but a layout set by the user stays
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceGovee));
            CDeviceGovee Older(byte hori, byte vert)
            {
                CDeviceGovee stored = New("H619A");
                stored.ReceiverLedCount = 0;
                stored.PixelHori = hori;
                stored.PixelVert = vert;
                var writer = new System.IO.StringWriter();
                serializer.Serialize(writer, stored);
                string old = System.Text.RegularExpressions.Regex.Replace(writer.ToString(), "<(BarSegments|BarsSwapped|LeftBarFlipped|RightBarFlipped)>.*?</\\1>", "");
                return (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(old));
            }
            Equal(20, Older(5, 3).PixelTotal);
            CDeviceGovee own = Older(9, 2);
            True(own.PixelHori == 9 && own.PixelVert == 2 && own.ReceiverLedCount == 20, "a layout set by the user stays");
        }

        private static void TestLevels()
        {
            int[][] Single(int[] v) => Array.ConvertAll(v, x => new[] { x });
            int[][] boost = Single(frmMain.Levels.Boost);
            Equal(2, frmMain.Levels.Find(boost, new[] { 30 }, 1));
            Equal(2, frmMain.Levels.Find(boost, new[] { 29 }, 1));
            Equal(-1, frmMain.Levels.Find(boost, new[] { 40 }, 1));
            Equal(1, frmMain.Levels.Find(frmMain.Levels.Tone, new[] { 100, 100, 100 }, 1));
            Equal(-1, frmMain.Levels.Find(frmMain.Levels.Tone, new[] { 100, 88, 100 }, 1));

            // A controller keeps 255 steps: the level must be found again after reading it back
            foreach (int[] levels in new[] { frmMain.Levels.Brightness, frmMain.Levels.Minimum, new[] { 70, 85, 88, 93, 100 } })
                foreach (int percent in levels)
                    True(Math.Abs((percent * 255 / 100 + 1) * 100 / 256 - percent) <= 1, "read back " + percent);

            // A new device starts on a level, never between two
            foreach (CDevice d in new CDevice[] { new CDeviceAmbiBack(), new CDeviceGovee(), new CDeviceWled(), new CDeviceNanoleaf(), new CDeviceLifx(), new CDeviceOpenRgb() })
            {
                True(frmMain.Levels.Find(Single(frmMain.Levels.Smoothing(d)), new[] { d.FrameDelay }, 10) >= 0, d.GetType().Name + " smoothing " + d.FrameDelay);
                Equal(1, frmMain.Levels.Find(Single(frmMain.Levels.Area(d)), new[] { (int)d.InnerSizePercent }, 1));
            }
        }

        private static void TestGoveeTwoBars()
        {
            // The model starts with two bars, others as before
            CDeviceGovee device = CDeviceGovee.FromInfo(new CDeviceGovee.GoveeInfo { Address = IPAddress.Parse("10.0.0.5"), DeviceId = "1F:80", Sku = "H6056", WifiVersion = "1.00.27" });
            Equal(CDeviceGovee.ModeTwoBars, device.Mode);
            Equal((byte)6, device.BarSegments);
            True(!device.UsesStripLayout && !device.OneColor, "two bars are neither a strip nor one color");
            Equal(CDeviceGovee.ModeSegments, CDeviceGovee.FromInfo(new CDeviceGovee.GoveeInfo { Address = IPAddress.Parse("10.0.0.6"), DeviceId = "1F:81", Sku = "H619A" }).Mode);

            // First bar left, second right, each from the top
            System.Drawing.Rectangle[] r = device.BarRegions(1920, 1080);
            Equal(12, r.Length);
            True(r[0].Left == 0 && r[0].Top == 0 && r[5].Left == 0 && r[5].Bottom == 1080, "left bar from the top");
            True(r[6].Right == 1920 && r[6].Top == 0 && r[11].Right == 1920 && r[11].Bottom == 1080, "right bar from the top");
            device.LeftBarFlipped = true;
            r = device.BarRegions(1920, 1080);
            True(r[0].Left == 0 && r[0].Bottom == 1080 && r[5].Top == 0 && r[6].Top == 0, "only the left bar is upside down");
            device.BarsSwapped = true;
            device.BarSegments = 4;
            r = device.BarRegions(1920, 1080);
            Equal(8, r.Length);
            True(r[0].Right == 1920 && r[0].Top == 0 && r[4].Left == 0 && r[4].Bottom == 1080, "swapped: the first half is the right bar");

            // Test light: blue where the picture is left, orange right, white at the top; like the screen regions
            foreach (bool swapped in new[] { false, true })
                foreach (bool flipped in new[] { false, true })
                {
                    device.BarsSwapped = swapped;
                    device.RightBarFlipped = flipped;
                    byte[] test = device.BarTestColors();
                    r = device.BarRegions(1920, 1080);
                    Equal(r.Length * 3, test.Length);
                    for (int i = 0; i < r.Length; i++)
                    {
                        bool white = test[i * 3] == 255 && test[i * 3 + 1] == 255;
                        True(white == (r[i].Top == 0), "white at the top " + i);
                        if (!white) True((test[i * 3 + 2] == 255) == (r[i].Left == 0), "blue is left " + i);
                    }
                }
            device.BarsSwapped = true;
            device.RightBarFlipped = false;

            // Stored and read again
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceGovee));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            string xml = writer.ToString();
            var copy = (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(xml));
            True(copy.TwoBars && copy.BarSegments == 4 && copy.BarsSwapped && copy.LeftBarFlipped && !copy.RightBarFlipped, "the settings of the bars are kept");

            // Settings of older versions: the model gets its bars, unless a single color was chosen
            string old = System.Text.RegularExpressions.Regex.Replace(xml, "<(BarSegments|BarsSwapped|LeftBarFlipped|RightBarFlipped)>.*?</\\1>", "");
            True(!old.Contains("Bar") && old.Contains("<Mode>02</Mode>"), old);
            copy = (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(old.Replace("<Mode>02</Mode>", "<Mode>00</Mode>")));
            True(copy.TwoBars && copy.BarSegments == 6 && !copy.BarsSwapped, "an older H6056 as strip gets two bars");
            copy = (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(old.Replace("<Mode>02</Mode>", "<Mode>01</Mode>")));
            Equal(CDeviceGovee.ModeSingleColor, copy.Mode);
            // A layout set by hand for the two bars stays as it is
            string byHand = System.Text.RegularExpressions.Regex.Replace(old.Replace("<Mode>02</Mode>", "<Mode>00</Mode>"), "<PixelHori>.*?</PixelHori>", "<PixelHori>01</PixelHori>");
            True(byHand.Contains("<PixelHori>01<"), byHand);
            copy = (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(byHand));
            True(copy.Mode == CDeviceGovee.ModeSegments && copy.PixelHori == 1, "a layout set by hand stays");

            // The end of the stream leaves razer mode, like for segments
            Equal(CDeviceGovee.RazerCommand(CDeviceGovee.RazerEnablePacket(false)), CDeviceGovee.RestoreCommands(null, CDeviceGovee.ModeTwoBars)[0]);
        }

        private static void TestGoveeXml()
        {
            var device = new CDeviceGovee("TV light bars", IPAddress.Parse("10.0.0.9"))
            {
                PixelHori = 6, PixelVert = 4, Mode = CDeviceGovee.ModeSingleColor, FramesPerSecond = 20,
                FrameDelay = 200, ColorBluePercent = 80, ReceiverInfo = "H6046", InternalNetworkMAC = "1f80c5323236724e",
                CloudName = "TV light bars",
            };
            device.SetDeviceID();
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceGovee));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            var copy = (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            copy.SetDeviceID();
            Equal(device.GetDeviceID(), copy.GetDeviceID());
            Equal(IPAddress.Parse("10.0.0.9"), copy.GetIPAddress());
            Equal((byte)6, copy.PixelHori);
            Equal((byte)4, copy.PixelVert);
            Equal(CDeviceGovee.ModeSingleColor, copy.Mode);
            Equal(CDeviceGovee.ControlPort, copy.Port);
            Equal((byte)20, copy.FramesPerSecond);
            Equal(200, copy.FrameDelay);
            Equal((byte)80, copy.ColorBluePercent);
            Equal("H6046", copy.ReceiverInfo);
            Equal("TV light bars", copy.CloudName);

            // Settings of older versions have no CloudName
            string old = writer.ToString().Replace("<CloudName>TV light bars</CloudName>", "");
            var older = (CDeviceGovee)serializer.Deserialize(new System.IO.StringReader(old));
            Equal("", older.CloudName);
            Equal("H6046", older.ReceiverInfo);
        }

        private static void TestGoveeCloudList()
        {
            // Shape of GET /router/api/v1/user/devices (developer.govee.com), with a segment strip
            string json = "{\"code\":200,\"message\":\"success\",\"data\":["
                + "{\"sku\":\"H619A\",\"device\":\"1F:80:C5:32:32:36:72:4E\",\"deviceName\":\"Schreibtisch\",\"type\":\"devices.types.light\",\"capabilities\":["
                + "{\"type\":\"devices.capabilities.on_off\",\"instance\":\"powerSwitch\",\"parameters\":{\"dataType\":\"ENUM\"}},"
                + "{\"type\":\"devices.capabilities.segment_color_setting\",\"instance\":\"segmentedColorRgb\",\"parameters\":{\"dataType\":\"STRUCT\",\"fields\":["
                + "{\"fieldName\":\"segment\",\"dataType\":\"Array\",\"options\":[{\"value\":0},{\"value\":1},{\"value\":2},{\"value\":3},{\"value\":4},{\"value\":5},{\"value\":6},{\"value\":7},{\"value\":8},{\"value\":9},{\"value\":10},{\"value\":11},{\"value\":12},{\"value\":13},{\"value\":14}],\"required\":true},"
                + "{\"fieldName\":\"rgb\",\"dataType\":\"INTEGER\",\"range\":{\"min\":0,\"max\":16777215,\"precision\":1},\"reauired\":true}]}}]},"
                + "{\"sku\":\"H6008\",\"device\":\"AA:BB:CC:DD:EE:FF:00:11\",\"deviceName\":\"H6008\",\"capabilities\":[]},"
                + "{\"sku\":\"H6199\",\"device\":\"11:22:33:44:55:66:77:88\",\"capabilities\":[{\"type\":\"devices.capabilities.segment_color_setting\",\"instance\":\"segmentedBrightness\",\"parameters\":{\"fields\":[{\"fieldName\":\"segment\",\"elementRange\":{\"min\":0,\"max\":9}}]}}]}"
                + "]}";
            var list = GoveeCloud.Parse(json);
            Equal(3, list.Count);
            Equal("Schreibtisch", list[0].Name);
            Equal("H619A", list[0].Sku);
            Equal(15, list[0].Segments);
            Equal(0, list[1].Segments);
            Equal("", list[2].Name);
            Equal(10, list[2].Segments);
            True(GoveeCloud.Find(list, "1f80c5323236724e") == list[0], "the LAN id form must find the cloud entry");
            True(GoveeCloud.Find(list, "0000") == null, "an unknown id must find nothing");

            // Older API version: data.devices with model
            var older = GoveeCloud.Parse("{\"code\":200,\"data\":{\"devices\":[{\"device\":\"11:22\",\"model\":\"H6159\",\"deviceName\":\"Bett\"}]}}");
            Equal(1, older.Count);
            Equal("H6159", older[0].Sku);
            Equal("Bett", older[0].Name);
        }

        private static void TestGoveeCloudApply()
        {
            var info = new CDeviceGovee.GoveeInfo { Address = IPAddress.Parse("10.0.0.5"), DeviceId = "1F:80:C5:32:32:36:72:4E", Sku = "H6199", WifiVersion = "1.02.03" };
            var cloud = new GoveeCloud.CloudDevice { DeviceId = info.DeviceId, Sku = "H6199", Name = "Schreibtisch", Segments = 15 };

            // New device: name and layout from the cloud
            CDeviceGovee device = CDeviceGovee.FromInfo(info);
            Equal("H6199", device.Sku);
            True(device.ApplyCloud(cloud), "a new device must take the cloud data");
            Equal("Schreibtisch", device.GetDeviceName());
            Equal(15, device.ReceiverLedCount);
            CDeviceLedStrip.SuggestedLayout(15, out int hori, out int vert);
            Equal((byte)hori, device.PixelHori);
            Equal((byte)vert, device.PixelVert);
            True(!device.ApplyCloud(cloud), "the same data again changes nothing");

            // Renamed in the Govee app: follows; renamed in AmbiBack: kept
            cloud.Name = "Desk";
            True(device.ApplyCloud(cloud), "a new name in the Govee app must be taken");
            Equal("Desk", device.GetDeviceName());
            device.SetDeviceName("Mein Streifen");
            cloud.Name = "Desk 2";
            device.ApplyCloud(cloud);
            Equal("Mein Streifen", device.GetDeviceName());

            // A layout the user set is kept, the count is still updated
            device.PixelHori = 9;
            device.PixelVert = 2;
            cloud.Segments = 20;
            True(device.ApplyCloud(cloud), "a new segment count must be stored");
            Equal(20, device.ReceiverLedCount);
            Equal((byte)9, device.PixelHori);
            Equal((byte)2, device.PixelVert);

            // The Govee app names a new device after its model: keep "Govee H6199"
            CDeviceGovee plain = CDeviceGovee.FromInfo(info);
            plain.ApplyCloud(new GoveeCloud.CloudDevice { DeviceId = info.DeviceId, Sku = "H6199", Name = "H6199" });
            Equal("Govee H6199", plain.GetDeviceName());
            True(!plain.ApplyCloud(null), "no cloud entry changes nothing");
        }

        private static void TestOpenRgbHeader()
        {
            byte[] p = CDeviceOpenRgb.BuildPacket(3, CDeviceOpenRgb.PacketRequestProtocolVersion, BitConverter.GetBytes(4u));
            // "ORGB", device 3, id 40, length 4 (little endian), then the version
            Equal("4f524742" + "03000000" + "28000000" + "04000000" + "04000000", TlsPrf.ToHex(p));
        }

        private static void TestOpenRgbUpdateLeds()
        {
            byte[] colors = { 0x10, 0x20, 0x30, 0x40, 0x50, 0x60 };
            byte[] p = new byte[16 + 6 + 4 * 3];
            CDeviceOpenRgb.FillUpdateLeds(p, 1, colors, 2, 3, false);
            // header: id 1050 = 0x41A, length 18; data size 18, 3 colors, R G B 0 each, third LED dark
            Equal("4f524742" + "01000000" + "1a040000" + "12000000" + "12000000" + "0300" + "10203000" + "40506000" + "00000000", TlsPrf.ToHex(p));
            CDeviceOpenRgb.FillUpdateLeds(p, 1, colors, 2, 3, true);
            Equal("28384800" + "28384800" + "28384800", TlsPrf.ToHex(p).Substring(2 * 22));
        }

        /// <summary>Controller data as an OpenRGB server writes it (one mode, two zones, one with a segment).</summary>
        private static byte[] OpenRgbControllerBlob(uint version)
        {
            var b = new List<byte>();
            Action<uint> u32 = v => b.AddRange(BitConverter.GetBytes(v));
            Action<int> u16 = v => b.AddRange(BitConverter.GetBytes((ushort)v));
            Action<string> str = s => { byte[] t = System.Text.Encoding.UTF8.GetBytes(s + " "); u16(t.Length); b.AddRange(t); };
            u32(0);                 // data size, filled below
            u32(4);                 // type: LED strip
            str("ARGB Strip");
            if (version >= 1) str("Acme");
            str("desc"); str("1.0"); str("SN123"); str("HID: /dev/x");
            u16(1); u32(0);         // one mode, active 0
            str("Direct"); u32(0); u32(0x20); u32(0); u32(0);
            if (version >= 3) { u32(0); u32(100); }
            u32(0); u32(0); u32(0);
            if (version >= 3) u32(100);
            u32(0); u32(1); u16(1); u32(0x00FF0000);
            u16(2);                 // zones
            str("Top"); u32(1); u32(0); u32(30); u32(30);
            u16(8 + 4 * 2); u32(1); u32(2); u32(0); u32(1);     // matrix 1 x 2
            if (version >= 4) { u16(1); str("Seg"); u32(0); u32(0); u32(10); }
            str("Side"); u32(1); u32(0); u32(20); u32(20); u16(0);
            if (version >= 4) u16(0);
            u16(50);                // LEDs
            for (int i = 0; i < 50; i++) { str("LED " + i); u32((uint)i); }
            u16(50);
            for (int i = 0; i < 50; i++) u32(0);
            byte[] data = b.ToArray();
            BitConverter.GetBytes((uint)data.Length).CopyTo(data, 0);
            return data;
        }

        private static void TestOpenRgbControllerData()
        {
            var info = CDeviceOpenRgb.ParseControllerData(OpenRgbControllerBlob(4), 4);
            Equal("ARGB Strip", info.Name);
            Equal("Acme", info.Vendor);
            Equal("SN123", info.Serial);
            Equal("HID: /dev/x", info.Location);
            Equal(CDeviceOpenRgb.DeviceTypeLedStrip, info.Type);
            Equal(50, info.LedCount);
            Equal("Top (30), Side (20)", string.Join(", ", info.Zones));
            var old = CDeviceOpenRgb.ParseControllerData(OpenRgbControllerBlob(0), 0);
            Equal("", old.Vendor);
            Equal(50, old.LedCount);
            var device = CDeviceOpenRgb.FromInfo(info, IPAddress.Loopback);
            Equal(CDeviceOpenRgb.ModeStrip, device.Mode);
            Equal("OpenRgb_" + CDeviceOpenRgb.StableId(info), device.GetDeviceID());
            Equal((byte)16, device.PixelHori);   // 50 LEDs: 16 + 9 per half
            Equal((byte)9, device.PixelVert);
        }

        private static void TestOpenRgbXml()
        {
            var device = new CDeviceOpenRgb("Mainboard", IPAddress.Parse("192.168.1.5"))
            {
                ControllerName = "ASUS Aura", ControllerLocation = "I2C: /dev/i2c-1", ControllerSerial = "", ControllerIndex = 2,
                Mode = CDeviceOpenRgb.ModeSingleColor, PixelHori = 10, PixelVert = 6, FramesPerSecond = 25, InternalNetworkMAC = "abcdef012345",
            };
            device.SetDeviceID();
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceOpenRgb));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            var copy = (CDeviceOpenRgb)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            copy.SetDeviceID();
            Equal(device.GetDeviceID(), copy.GetDeviceID());
            Equal("ASUS Aura", copy.ControllerName);
            Equal("I2C: /dev/i2c-1", copy.ControllerLocation);
            Equal(2, copy.ControllerIndex);
            Equal(CDeviceOpenRgb.ModeSingleColor, copy.Mode);
            Equal(CDeviceOpenRgb.SdkPort, copy.Port);
            Equal((byte)10, copy.PixelHori);
            Equal((byte)25, copy.FramesPerSecond);
        }

        private static void TestNanoleafFrame()
        {
            var panels = new List<CDeviceNanoleaf.Panel> { new CDeviceNanoleaf.Panel { Id = 0x1234 }, new CDeviceNanoleaf.Panel { Id = 7 } };
            byte[] colors = { 10, 20, 30, 40, 50, 60 };
            byte[] frame = new byte[2 + 8 * 2];
            CDeviceNanoleaf.FillFrameV2(frame, panels, colors, 2, false);
            // 2 panels; id, R G B, W 0, transition 0 (big endian)
            Equal("0002" + "1234" + "0a141e" + "00" + "0000" + "0007" + "28323c" + "00" + "0000", TlsPrf.ToHex(frame));
            CDeviceNanoleaf.FillFrameV2(frame, panels, colors, 2, true);
            Equal("19232d", TlsPrf.ToHex(frame).Substring(8, 6));
        }

        private const string NanoleafInfoJson = "{\"name\":\"Shapes 4C2A\",\"serialNo\":\"S21311A0123\",\"manufacturer\":\"Nanoleaf\",\"firmwareVersion\":\"9.2.4\",\"model\":\"NL42\","
            + "\"effects\":{\"select\":\"Northern Lights\",\"effectsList\":[\"Northern Lights\"]},"
            + "\"panelLayout\":{\"globalOrientation\":{\"value\":30,\"max\":360,\"min\":0},\"layout\":{\"numPanels\":4,\"sideLength\":134,\"positionData\":["
            + "{\"panelId\":101,\"x\":0,\"y\":0,\"o\":0,\"shapeType\":7},{\"panelId\":102,\"x\":116,\"y\":67,\"o\":60,\"shapeType\":7},"
            + "{\"panelId\":103,\"x\":232,\"y\":0,\"o\":0,\"shapeType\":7},{\"panelId\":0,\"x\":116,\"y\":-30,\"o\":0,\"shapeType\":12}]}}}";

        private static void TestNanoleafInfo()
        {
            var info = CDeviceNanoleaf.ParseInfo(NanoleafInfoJson);
            Equal("Shapes 4C2A", info.Name);
            Equal("S21311A0123", info.SerialNo);
            Equal("NL42", info.Model);
            Equal("Northern Lights", info.SelectedEffect);
            Equal(30, info.Orientation);
            Equal("101:0:0;102:116:67;103:232:0", CDeviceNanoleaf.FormatPanels(info.Panels));   // controller left out
            var device = CDeviceNanoleaf.FromInfo(info, IPAddress.Parse("192.168.1.30"), "tok123");
            Equal("Nanoleaf_s21311a0123", device.GetDeviceID());
            Equal(CDeviceNanoleaf.ModePositions, device.Mode);
            True(!device.UsesStripLayout, "Nanoleaf has no strip layout");
        }

        private static void TestNanoleafPlaces()
        {
            var panels = CDeviceNanoleaf.ParsePanels("1:0:0;2:100:0;3:0:100");
            System.Drawing.PointF[] p = CDeviceNanoleaf.ScreenPlaces(panels, 0);
            // y of the layout points up: (0,0) is bottom left, (0,100) top left
            Equal("0,1 1,1 0,0", string.Join(" ", System.Linq.Enumerable.Select(p, q => q.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + q.Y.ToString(System.Globalization.CultureInfo.InvariantCulture))));
            p = CDeviceNanoleaf.ScreenPlaces(panels, 90);
            // turned clockwise by 90 degrees: the panel on the right moves to the bottom, the top one to the right
            True(Math.Abs(p[1].Y - 1) < 0.001 && Math.Abs(p[0].Y - p[2].Y) < 0.001 && p[2].X > p[0].X, "rotation by 90 degrees");
            Equal(new System.Drawing.Rectangle(0, 0, 80, 45), CDeviceNanoleaf.PanelRegion(new System.Drawing.PointF(0, 0), 320, 180, 25));
            Equal(new System.Drawing.Rectangle(120, 68, 80, 45), CDeviceNanoleaf.PanelRegion(new System.Drawing.PointF(0.5f, 0.5f), 320, 180, 25));
        }

        private static void TestNanoleafXml()
        {
            var device = CDeviceNanoleaf.FromInfo(CDeviceNanoleaf.ParseInfo(NanoleafInfoJson), IPAddress.Parse("10.0.0.40"), "secret-token");
            device.Mode = CDeviceNanoleaf.ModeSingleColor;
            device.FrameDelay = 200;
            True(device.AuthTokenProtected.StartsWith("dpapi:", StringComparison.Ordinal), "the token must be stored protected");
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceNanoleaf));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            True(writer.ToString().IndexOf("secret-token", StringComparison.Ordinal) < 0, "the token must not be in the XML in plain text");
            var copy = (CDeviceNanoleaf)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            copy.SetDeviceID();
            Equal(device.GetDeviceID(), copy.GetDeviceID());
            Equal("secret-token", copy.AuthToken);
            Equal("101:0:0;102:116:67;103:232:0", CDeviceNanoleaf.FormatPanels(copy.Panels));
            Equal(30, copy.GlobalOrientation);
            Equal(CDeviceNanoleaf.ModeSingleColor, copy.Mode);
            Equal(CDeviceNanoleaf.StreamPort, copy.Port);
            Equal(200, copy.FrameDelay);
        }

        private static void TestLifxHeader()
        {
            // GetService as broadcast: size 36, protocol 1024 + addressable + tagged = 0x3400, source, no target, res_required, seq 1, type 2
            byte[] m = CDeviceLifx.BuildMessage(CDeviceLifx.MsgGetService, new byte[0], new byte[8], true, true, 1, 0x01020304);
            Equal("2400" + "0034" + "04030201" + "0000000000000000" + "000000000000" + "01" + "01" + "0000000000000000" + "0200" + "0000", TlsPrf.ToHex(m));
            // Unicast to a light: target = MAC + 2 zero bytes, not tagged
            byte[] t = CDeviceLifx.MacTarget("d073d5123456");
            byte[] set = CDeviceLifx.BuildMessage(CDeviceLifx.MsgSetColor, new byte[13], t, false, false, 9, 7);
            Equal("3100" + "0014", TlsPrf.ToHex(set).Substring(0, 8));   // size 49, protocol 1024 + addressable, not tagged
            Equal("d073d51234560000", TlsPrf.ToHex(set).Substring(16, 16));
            Equal("d073d5123456", CDeviceLifx.MacText(set));
            Equal((ushort)102, CDeviceLifx.MessageType(set));
        }

        private static void TestLifxHsbk()
        {
            ushort h, s, b;
            CDeviceLifx.RgbToHsbk(255, 0, 0, out h, out s, out b);
            Equal("0,65535,65535", h + "," + s + "," + b);
            CDeviceLifx.RgbToHsbk(0, 255, 0, out h, out s, out b);
            Equal("21845,65535,65535", h + "," + s + "," + b);
            CDeviceLifx.RgbToHsbk(0, 0, 128, out h, out s, out b);
            Equal("43690,65535,32896", h + "," + s + "," + b);
            CDeviceLifx.RgbToHsbk(255, 255, 255, out h, out s, out b);
            Equal(0, (int)s);
            CDeviceLifx.RgbToHsbk(0, 0, 0, out h, out s, out b);
            Equal(0, (int)b);
        }

        private static void TestLifxPayloads()
        {
            // SetColor: reserved, H S B K, duration 50 ms
            Equal("00" + "0000" + "ffff" + "ffff" + "ac0d" + "32000000", TlsPrf.ToHex(CDeviceLifx.ColorPayload(255, 0, 0, 50)));
            Equal("ffff" + "f4010000", TlsPrf.ToHex(CDeviceLifx.PowerPayload(true, 500)));
            // Zones 1 and 2 of a strip: duration, apply, first zone 1, 2 colors, then 82 slots
            byte[] colors = { 0, 0, 0, 255, 0, 0, 0, 255, 0 };
            byte[] p = new byte[8 + 82 * 8];
            CDeviceLifx.FillExtendedZones(p, colors, 1, 2, 50);
            Equal("32000000" + "01" + "0100" + "02", TlsPrf.ToHex(p).Substring(0, 16));
            Equal("0000ffffffffac0d" + "5555ffffffffac0d", TlsPrf.ToHex(p).Substring(16, 32));
            Equal(664, p.Length);
        }

        private static void TestLifxXml()
        {
            var device = CDeviceLifx.FromInfo(new CDeviceLifx.LifxInfo { Address = IPAddress.Parse("10.0.0.50"), Mac = "d073d5aabbcc", Label = "TV Strip", Product = 32, Zones = 40 });
            Equal("Lifx_d073d5aabbcc", device.GetDeviceID());
            Equal(CDeviceLifx.ModeStrip, device.Mode);
            True(device.UsesStripLayout && device.ModeTextKeys != null, "a multizone light runs as strip");
            var bulb = CDeviceLifx.FromInfo(new CDeviceLifx.LifxInfo { Address = IPAddress.Parse("10.0.0.51"), Mac = "d073d5000001", Label = "", Product = 27, Zones = 0 });
            True(!bulb.UsesStripLayout && bulb.ModeTextKeys == null, "a bulb has one color and no modes");
            Equal("LIFX 000001", bulb.GetDeviceName());
            device.FramesPerSecond = 15;
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceLifx));
            var writer = new System.IO.StringWriter();
            serializer.Serialize(writer, device);
            var copy = (CDeviceLifx)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            copy.SetDeviceID();
            Equal(device.GetDeviceID(), copy.GetDeviceID());
            Equal(40, copy.ZoneCount);
            Equal(32, copy.ProductId);
            Equal(CDeviceLifx.ModeStrip, copy.Mode);
            Equal((byte)15, copy.FramesPerSecond);
            Equal(CDeviceLifx.LanPort, copy.Port);
        }

        private static void TestWledLayout()
        {
            var device = new CDeviceWled();
            device.SuggestLayout(120);
            Equal((byte)38, device.PixelHori);
            Equal((byte)22, device.PixelVert);
            device.SuggestLayout(1000);   // capped to what the monitor preview offers
            Equal((byte)CDeviceWled.MaxPixelHori, device.PixelHori);
            Equal((byte)CDeviceWled.MaxPixelVert, device.PixelVert);
        }

        private static void TestStripRectangles()
        {
            foreach (DsFlexSetups setup in Enum.GetValues(typeof(DsFlexSetups)))
            {
                var ambiBack = new CDeviceAmbiBack();
                ambiBack.SetPixelVert(9);
                ambiBack.SetPixelHori(16);
                ambiBack.SetFlexPort1((byte)setup);
                var expected = new Rectangle[ambiBack.PixelTotalPort1];
                ambiBack.CalcRectangles(0, 0, 1920, 1080, 0, expected);

                var wled = new CDeviceWled { PixelVert = 9, PixelHori = 16, FlexSetupPort1 = (byte)setup, InnerSizePercent = ambiBack.InnerSizePercent };
                var actual = new Rectangle[wled.PixelTotal];
                wled.CalcStripRectangles(wled.FlexSetupPort1, wled.PixelVert, wled.PixelHori, actual.Length, 0, 0, 1920, 1080, 0, actual);

                Equal(expected.Length, actual.Length);
                for (int i = 0; i < expected.Length; i++)
                    Equal(expected[i], actual[i]);
            }
            // First LED of "clockwise from bottom left up": left side, bottom
            var d = new CDeviceWled { PixelVert = 9, PixelHori = 16, FlexSetupPort1 = (byte)DsFlexSetups.Left_Clock_bottom_left_up };
            var rects = new Rectangle[d.PixelTotal];
            d.CalcStripRectangles(d.FlexSetupPort1, d.PixelVert, d.PixelHori, rects.Length, 0, 0, 1920, 1080, 0, rects);
            Equal(0, rects[0].Left);
            Equal(8 * 120, rects[0].Top);
        }

        private static void TestAmbiBackName()
        {
            const string name = "B\u00fcro";
            string text = CDevicesController.DecodeDeviceInfo(Encoding.UTF8.GetBytes("{\"DeviceName\": \"" + name + "\"}\0"));
            Equal(name, JSON.Parse(text)["DeviceName"].Value);

            // LED data on the same port is not a device info packet
            True(CDevicesController.IsDeviceInfoPacket(Encoding.UTF8.GetBytes("{\"DeviceName\": \"x\"}\0")), "device info packet");
            True(!CDevicesController.IsDeviceInfoPacket(new byte[] { 0x02, 0x01, 0x7D, 0xFF, 0x00, 0x7D }), "LED data packet");
            True(!CDevicesController.IsDeviceInfoPacket(new byte[0]), "empty packet");

            // A name stored by an older version is repaired, a name set by the user is kept
            var found = new CDeviceAmbiBack();
            found.SetDeviceName(name);
            foreach (string stored in new[] { "B??ro", "My light", "B?ro", "??", name })
            {
                var known = new CDeviceAmbiBack();
                known.SetDeviceName(stored);
                known.UpdateFrom(found);
                Equal(stored == "B??ro" ? name : stored, known.GetDeviceName());
            }
        }

        private static void TestAmbiBackFirmwareVersion()
        {
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(CDeviceAmbiBack));
            Func<CDeviceAmbiBack, CDeviceAmbiBack> roundTrip = d =>
            {
                var writer = new System.IO.StringWriter();
                serializer.Serialize(writer, d);
                return (CDeviceAmbiBack)serializer.Deserialize(new System.IO.StringReader(writer.ToString()));
            };
            var device = new CDeviceAmbiBack { FirmwareVersion = "0.5.241", InternalNetworkMAC = "AA:BB", ColorBluePercent = 70 };
            device.SetIPAddress(IPAddress.Parse("10.0.0.7"));
            var copy = roundTrip(device);
            Equal("0.5.241", copy.FirmwareVersion);
            Equal("AA:BB", copy.InternalNetworkMAC);
            Equal((byte)70, copy.ColorBluePercent);

            // Configurations of older versions have no FirmwareVersion element
            device.FirmwareVersion = null;
            copy = roundTrip(device);
            Equal(null, copy.FirmwareVersion);
            Equal("AA:BB", copy.InternalNetworkMAC);

            // A discovery packet brings the version, one without it keeps the known version
            var found = new CDeviceAmbiBack { FirmwareVersion = "0.5.242" };
            copy.UpdateFrom(found);
            Equal("0.5.242", copy.FirmwareVersion);
            copy.UpdateFrom(new CDeviceAmbiBack());
            Equal("0.5.242", copy.FirmwareVersion);
        }

        private static void TestAmbiBackApiJson()
        {
            // As the firmware writes it: numbers as strings, camera points as array, spaces in keys
            var p = AmbiBackApi.ParseFlat("{ \"deviceversion\": \"0.5.241\", \"brightness\": \"128\",\r\n\t \"cammode\": \"2\",\r\n" +
                "\"camerapoint\": [ { \"x\": \"1\", \"y\": \"2\" } ], \"ambientpreset\": \"13\" }");
            Equal("0.5.241", AmbiBackApi.GetString(p, "deviceversion"));
            Equal(128, AmbiBackApi.GetInt(p, "brightness", 0));
            Equal(13, AmbiBackApi.GetInt(p, "ambientpreset", 0));
            True(p.ContainsKey("cammode"), "cammode missing");
            True(!p.ContainsKey("camerapoint"), "array taken as value");
            Equal(7, AmbiBackApi.GetInt(p, "missing", 7));
            Equal(5, AmbiBackApi.GetInt(AmbiBackApi.ParseFlat("{\"ambientspeed\": \"x\"}"), "ambientspeed", 5));
            Equal(AmbiBackApi.ModeAmbient, AmbiBackApi.ModeFromName("Ambient"));
            Equal(AmbiBackApi.ModeOff, AmbiBackApi.ModeFromName(" off "));
            Equal(AmbiBackApi.ModeCam, AmbiBackApi.ModeFromName("Cam"));
            Equal(-1, AmbiBackApi.ModeFromName("Relay"));
            var s = AmbiBackApi.ParseFlat("{\"uptime\": \"5000000000\", \"wifirssi\": \"-61\"}");
            Equal(5000000000L, AmbiBackApi.GetLong(s, "uptime", 0));
            Equal(-61, AmbiBackApi.GetInt(s, "wifirssi", 0));
            bool thrown = false;
            try { AmbiBackApi.ParseFlat("ERROR, invalid value"); }
            catch (AmbiBackApiException) { thrown = true; }
            True(thrown, "no error for a text answer");
        }

        private static byte[] Slice(byte[] a, int offset, int length)
        {
            byte[] r = new byte[length];
            Buffer.BlockCopy(a, offset, r, 0, length);
            return r;
        }

        private static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception("expected " + expected + ", got " + actual);
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
        }
    }
}
