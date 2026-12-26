using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// Custom
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Xml;
using System.Xml.Schema;    
using System.Xml.Serialization;
using System.Net;
using System.Net.Sockets;
using System.IO.Ports;
using AmbiBack.Properties;

namespace AmbiBack
{
    [Serializable]
    public class CDeviceAmbiBack : CDevice, ILedStripLayout
    {
        public static readonly int SERIAL_HEADLEN = 14;

        // Packet headers: network 00 FF 13 37; serial = BinaryWriter string "%LEDDATA:" (length byte + ASCII) and 0x00
        private static readonly byte[] NetworkPacketHeader = { 0x00, 0xFF, 0x13, 0x37 };
        private static readonly byte[] SerialPacketHeader = BuildSerialPacketHeader();
        private static byte[] BuildSerialPacketHeader()
        {
            byte[] text = Encoding.ASCII.GetBytes("%LEDDATA:");
            byte[] header = new byte[text.Length + 2];
            header[0] = (byte)text.Length;
            Buffer.BlockCopy(text, 0, header, 1, text.Length);
            header[header.Length - 1] = 0x00;
            return header;
        }

        // Reused per frame instead of MemoryStream/BinaryWriter/ToArray
        private byte[] sendBuffer;
        private readonly byte[] tcpResponse = new byte[64];
        public static readonly int TCP_HEADLEN = 8;
        public static readonly int TCP_CHUNKSIZE = 4;

        bool bFirstTime = true;
        bool bInitDone = false;
        bool bForceReload = false;
        byte[] bData = null; 

        public int m_iPort = 1337;
        private UdpClient m_clientUdp = null;
        private TcpClient m_clientTcp = null;

        // Set by the discovery thread when the controller got a new IP; the device thread then
        // drops its network clients so they are rebuilt for the new address.
        private volatile bool m_bNetworkEndpointChanged = false;
        private SerialPort m_clientSerial = null;

        private byte _pixelVert = 8;
        private byte _pixelHori = 16;

        #region public get/set variables
        public string GroupName { get; set; }
        public byte GroupNumber { get; set; }
        public byte Mode { get; set; }

        public byte Brightness { get; set; }
        public Color AmbientColor { get; set; }
        public byte AmbientScene { get; set; }
        /// <summary>Firmware version the controller reports in its discovery packet (e.g. "0.5.241"), null when unknown.</summary>
        public string FirmwareVersion { get; set; }

        public const int DefaultHttpPort = 80;
        private int m_iHttpPort = DefaultHttpPort;
        /// <summary>
        /// Port of the device's web server. Controllers always use 80; a phone running AmbiBack Cam
        /// reports another one ("HttpPort" in its discovery packet).
        /// </summary>
        public int HttpPort
        {
            get { return m_iHttpPort; }
            set { m_iHttpPort = value >= 1 && value <= 65535 ? value : DefaultHttpPort; }
        }

        /// <summary>Address of the web server for URLs: the IP, with ":port" unless it is port 80. Null without an address.</summary>
        public string HttpHost
        {
            get
            {
                IPAddress ip = this.GetIPAddress();
                if (ip == null) return null;
                return m_iHttpPort == DefaultHttpPort ? ip.ToString() : ip.ToString() + ":" + m_iHttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// The "HttpPort" of a discovery packet; 80 when it is missing or not a port. The packet is not
        /// authenticated, so only ports a phone app can open are taken (1024 and above).
        /// </summary>
        internal static int ParseHttpPort(string szValue)
        {
            int iPort;
            if (szValue != null && int.TryParse(szValue.Trim(), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out iPort) && iPort >= 1024 && iPort <= 65535)
                return iPort;
            return DefaultHttpPort;
        }

        public byte HDMIInput { get; set; }
        public string HDMIInputName1 { get; set; }
        public string HDMIInputName2 { get; set; }
        public string HDMIInputName3 { get; set; }
        public byte HDMIActiveChannels { get; set; }

        public byte FlexSetupPort1 { get; set; } = (byte)DsFlexSetups.Left_Clock_bottom_left_up;
        public byte FlexSetupPort2 { get; set; } = (byte)DsFlexSetups.Left_Clock_bottom_left_up;
        public byte PixelTotalPort1 { get; set; } = 48;
        public byte PixelTotalPort2 { get; set; } = 48;
        public byte PixelVert
        {
            get => _pixelVert;
            set => _pixelVert = value;
        }
        public byte PixelHori {
            get => _pixelHori;
            set => _pixelHori = value;
        }
        public void SetInnerSizePercent(byte bNew)
        {
            this.InnerSizePercent = bNew;
            // redo Pixel Init
            this.bInitDone = false;
        }

        public void SetConnectionType(ConnectionTypes newType)
        {
            // Set new Connection Type and Force reload
            this.ConnectionType = (byte)newType;
            this.bForceReload = true;
        }

        public void SetPixelHori(byte bNew)
        {
            this.PixelHori = bNew;

            /* Currently hardcoded to all 4 sides */
            this.PixelTotalPort1 = (byte)(this.PixelHori * 2 + this.PixelVert * 2);
            this.PixelTotalPort2 = (byte)(this.PixelHori * 2 + this.PixelVert * 2);
            // redo Pixel Init
            this.bInitDone = false;
        }
        public void SetPixelVert(byte bNew)
        {
            this.PixelVert = bNew;

            /* Currently hardcoded to all 4 sides */
            this.PixelTotalPort1 = (byte)(this.PixelHori * 2 + this.PixelVert * 2);
            this.PixelTotalPort2 = (byte)(this.PixelHori * 2 + this.PixelVert * 2);

            // redo Pixel Init
            this.bInitDone = false;
        }

        public void SetFlexPort1(byte bNew)
        {
            this.FlexSetupPort1 = bNew;
            // redo Pixel Init
            this.bInitDone = false;
        }

        public byte MaxBytesPerPacket { get; set; } = 196;
        public bool SplitPackets { get; set; } = false;
        #endregion

        // Constructor
        public CDeviceAmbiBack()
        {
            // Set defaults 
            this.SetDeviceType(DeviceType.AmbiBackController);
            this.SetDeviceName("Unknown Controller");
            this.InitClass();
        }
        public CDeviceAmbiBack(DeviceType newDeviceType, string szDeviceName)
        {
            // Set device params
            this.SetDeviceType(newDeviceType);
            this.SetDeviceName(szDeviceName);
            this.InitClass();
        }

        #region Virtual Public functions
        public override void InitClass()
        {
            this.SetDeviceID();

            // Set other defaults
            this.SerialFramesPerSecond = 60;
            this.FramesPerSecond = 30;
            this.MaxFramesPerSecond = 60;

            this.FrameDelay = 60;
            this.MinFrameDelay = 10;
            this.MaxFrameDelay = 1000;
            this.StepFrameDelay = 10;

            // Enable supported 
            this.EditColorRedPercent = true;
            this.EditColorGreenPercent = true;
            this.EditColorBluePercent = true;
            this.EditColorBoostPercent = true;
            this.EditValueGainPercent = true;
            this.MaxValueGainPercent = 500;     // limit of the firmware
            this.EditMaxBrightnessPercent = true;
            this.EditMinimumLuminosityPercent = true;

            // Now Device supported!
            this.UseDeviceValueGainPercent = true;
            this.UseDeviceColorBoostPercent = true;

            this.EditDeviceName = true;
            this.EditFrameDelay = true;
            this.EditFramesPerSecond = true;

            this.DebugSupport = true;
        }

        // Process Payload data for devices
        public override void ProcessPayloadData(byte[] bData)
        {
            // TODO 
        }

        // Write Child XML Elements
        public override void WriteChildXml(XmlWriter writer)
        {
            try
            {
                // Write Common Device properties 
                writer.WriteElementString("GroupName", this.GroupName);
                this.WriteXmlElement(writer, "GroupNumber", this.GroupNumber);
                this.WriteXmlElement(writer, "Mode", this.Mode);

                this.WriteXmlElement(writer, "Brightness", this.Brightness);
                this.WriteXmlElement(writer, "AmbientColor", this.AmbientColor.ToArgb());
                this.WriteXmlElement(writer, "AmbientScene", this.AmbientScene);

                this.WriteXmlElement(writer, "FlexSetupPort1", this.FlexSetupPort1);
                this.WriteXmlElement(writer, "FlexSetupPort2", this.FlexSetupPort2);
                this.WriteXmlElement(writer, "PixelTotalPort1", this.PixelTotalPort1);
                this.WriteXmlElement(writer, "PixelTotalPort2", this.PixelTotalPort2);
                this.WriteXmlElement(writer, "PixelVert", this.PixelVert);
                this.WriteXmlElement(writer, "PixelHori", this.PixelHori);

                this.WriteXmlElement(writer, "FramesPerSecond", this.FramesPerSecond);
                this.WriteXmlElement(writer, "InnerSizePercent", this.InnerSizePercent);
                this.WriteXmlElement(writer, "ColorBoostPercent", this.ColorBoostPercent);

                this.WriteXmlElement(writer, "ColorRedPercent", this.ColorRedPercent);
                this.WriteXmlElement(writer, "ColorGreenPercent", this.ColorGreenPercent);
                this.WriteXmlElement(writer, "ColorBluePercent", this.ColorBluePercent);
                this.WriteXmlElement(writer, "MaxBrightnessPercent", this.MaxBrightnessPercent);
                this.WriteXmlElement(writer, "MinimumLuminosityPercent", this.MinimumLuminosityPercent);
                this.WriteXmlElement(writer, "FrameLength", this.FrameLength);
                this.WriteXmlElement(writer, "FrameDelay", this.FrameDelay);
                this.WriteXmlElement(writer, "ValueGainPercent", this.ValueGainPercent);
                writer.WriteElementString("InternalDeviceID", this.InternalDeviceID);
                this.WriteXmlElement(writer, "ConnectionType", this.ConnectionType);
                writer.WriteElementString("InternalNetworkMAC", this.InternalNetworkMAC);
                if (!string.IsNullOrEmpty(this.FirmwareVersion))
                    writer.WriteElementString("FirmwareVersion", this.FirmwareVersion);
                if (this.HttpPort != DefaultHttpPort)
                    this.WriteXmlElement(writer, "HttpPort", this.HttpPort);
            }
            catch (Exception ex)
            {
                CGlobals.HandleException("WriteXml", ex);
            }
        }
        public override void ReadChildXml(XmlReader reader)
        {
            try
            {
                // Read Common Device properties 
                this.GroupName = reader.ReadElementContentAsString("GroupName", "");
                this.GroupNumber = this.ReadXmlElementAsByte(reader, "GroupNumber", 0);
                this.Mode = this.ReadXmlElementAsByte(reader, "Mode", 0);

                this.Brightness = this.ReadXmlElementAsByte(reader, "Brightness", 100);
                this.AmbientColor = Color.FromArgb((reader.ReadElementContentAsInt("AmbientColor", "")));
                this.AmbientScene = this.ReadXmlElementAsByte(reader, "AmbientScene", 0);

                this.FlexSetupPort1 = this.ReadXmlElementAsByte(reader, "FlexSetupPort1", 50);
                this.FlexSetupPort2 = this.ReadXmlElementAsByte(reader, "FlexSetupPort2", 50);
                this.PixelTotalPort1 = this.ReadXmlElementAsByte(reader, "PixelTotalPort1", 50);
                this.PixelTotalPort2 = this.ReadXmlElementAsByte(reader, "PixelTotalPort2", 50);
                this.PixelVert = this.ReadXmlElementAsByte(reader, "PixelVert", 0);
                this.PixelHori = this.ReadXmlElementAsByte(reader, "PixelHori", 0);

                this.FramesPerSecond = this.ReadXmlElementAsByte(reader, "FramesPerSecond", 30);
                this.InnerSizePercent = this.ReadXmlElementAsByte(reader, "InnerSizePercent", 15);
                this.ColorBoostPercent = this.ReadXmlElementAsByte(reader, "ColorBoostPercent", 0);

                this.ColorRedPercent = this.ReadXmlElementAsByte(reader, "ColorRedPercent", 100);
                this.ColorGreenPercent = this.ReadXmlElementAsByte(reader, "ColorGreenPercent", 100);
                this.ColorBluePercent = this.ReadXmlElementAsByte(reader, "ColorBluePercent", 100);
                this.MaxBrightnessPercent = this.ReadXmlElementAsByte(reader, "MaxBrightnessPercent", 100);
                this.MinimumLuminosityPercent = this.ReadXmlElementAsByte(reader, "MinimumLuminosityPercent", 0);
                this.FrameLength = this.ReadXmlElementAsByte(reader, "FrameLength", 10);
                this.FrameDelay = this.ReadXmlElementAsInt(reader, "FrameDelay", 60);
                this.SetValueGainPercent(this.ReadXmlElementAsInt(reader, "ValueGainPercent", 100));
                InternalDeviceID = reader.ReadElementContentAsString("InternalDeviceID", "");
                this.SetConnectionType((ConnectionTypes)this.ReadXmlElementAsByte(reader, "ConnectionType", (byte)ConnectionTypes.UDP));
                InternalNetworkMAC = reader.ReadElementContentAsString("InternalNetworkMAC", "");
                // Optional, written since 1.1.4
                if (reader.IsStartElement("FirmwareVersion"))
                    this.FirmwareVersion = reader.ReadElementContentAsString("FirmwareVersion", "");
                // Optional, only written for devices whose web server is not on port 80
                if (reader.IsStartElement("HttpPort"))
                    this.HttpPort = reader.ReadElementContentAsInt("HttpPort", "");
            }
            catch (Exception ex)
            {
                CGlobals.HandleException("ReadXml", ex);
            }
            finally
            {
                // Correct internal parameters
                this.CheckInternalValues();
            }
        }
        public override void UpdateFrom(CDevice devCopyFrom)
        {
            CDeviceAmbiBack myDevCopyFrom = (CDeviceAmbiBack)devCopyFrom;

            // Internal Properties
            this.bIsOnline = myDevCopyFrom.bIsOnline;
            IPAddress ipOld = this.GetIPAddress();
            IPAddress ipNew = myDevCopyFrom.GetIPAddress();
            this.SetIPAddress( ipNew );
            this.HttpPort = myDevCopyFrom.HttpPort;
            if (ipOld != null && ipNew != null && !ipOld.Equals(ipNew))
            {
                // The open UDP/TCP clients still point to the old address
                CGlobals.DebugOutput("CDeviceAmbiBack|UpdateFrom|IP changed " + ipOld + " -> " + ipNew);
                m_bNetworkEndpointChanged = true;
            }
            if (!this.bIsSerial)
            {   // Only Update if not already set!
                this.bIsSerial = myDevCopyFrom.bIsSerial;
                this.szSerialPort = myDevCopyFrom.szSerialPort;
            }

            // Copy Common properties
            this.Brightness = myDevCopyFrom.Brightness;

            this.ColorRedPercent = myDevCopyFrom.ColorRedPercent;
            this.ColorGreenPercent = myDevCopyFrom.ColorGreenPercent;
            this.ColorBluePercent = myDevCopyFrom.ColorBluePercent;
            this.MaxBrightnessPercent = myDevCopyFrom.MaxBrightnessPercent;
            this.MinimumLuminosityPercent = myDevCopyFrom.MinimumLuminosityPercent;
            this.FrameLength = myDevCopyFrom.FrameLength;
            this.FrameDelay = myDevCopyFrom.FrameDelay;

            this.InternalDeviceID = myDevCopyFrom.InternalDeviceID;
            this.InternalNetworkMAC = myDevCopyFrom.InternalNetworkMAC;
            if (!string.IsNullOrEmpty(myDevCopyFrom.FirmwareVersion))
                this.FirmwareVersion = myDevCopyFrom.FirmwareVersion;

            // The name is kept (the user may have changed it), except when it was broken by an older version
            if (IsNameBrokenByAscii(this.GetDeviceName(), myDevCopyFrom.GetDeviceName()))
                this.SetDeviceName(myDevCopyFrom.GetDeviceName());
        }

        /// <summary>
        /// Up to 1.1.2 the name a device reports was decoded as ASCII, so "Büro" was stored as "B??ro".
        /// True when szStored is exactly that broken form of szReported.
        /// </summary>
        internal static bool IsNameBrokenByAscii(string szStored, string szReported)
        {
            return szStored != null && szReported != null && szStored != szReported &&
                szStored == Encoding.ASCII.GetString(Encoding.UTF8.GetBytes(szReported));
        }

        public override void CopyFrom(CDevice devCopyFrom)
        {
            CDeviceAmbiBack myDevCopyFrom = (CDeviceAmbiBack)devCopyFrom;

            // Internal Properties
            this.bIsOnline = myDevCopyFrom.bIsOnline;

            // Copy Common properties
            this.GroupName = myDevCopyFrom.GroupName;
            this.GroupNumber = myDevCopyFrom.GroupNumber;
            this.Mode = myDevCopyFrom.Mode;

            this.Brightness = myDevCopyFrom.Brightness;
            this.AmbientColor = Color.FromArgb(myDevCopyFrom.AmbientColor.ToArgb());
            this.AmbientScene = myDevCopyFrom.AmbientScene;

            this.FlexSetupPort1 = myDevCopyFrom.FlexSetupPort1;
            this.FlexSetupPort2 = myDevCopyFrom.FlexSetupPort2;
            this.PixelTotalPort1 = myDevCopyFrom.PixelTotalPort1;
            this.PixelTotalPort2 = myDevCopyFrom.PixelTotalPort2;
            this.PixelVert = myDevCopyFrom.PixelVert;
            this.PixelHori = myDevCopyFrom.PixelHori;

            this.MaxBytesPerPacket = myDevCopyFrom.MaxBytesPerPacket;
            this.SplitPackets = myDevCopyFrom.SplitPackets;
            this.FramesPerSecond = myDevCopyFrom.FramesPerSecond;
            this.SerialFramesPerSecond = myDevCopyFrom.SerialFramesPerSecond;
            this.InnerSizePercent = myDevCopyFrom.InnerSizePercent;
            this.ConnectionType = myDevCopyFrom.ConnectionType;
            this.ColorBoostPercent = myDevCopyFrom.ColorBoostPercent;

            this.ColorRedPercent = myDevCopyFrom.ColorRedPercent;
            this.ColorGreenPercent = myDevCopyFrom.ColorGreenPercent;
            this.ColorBluePercent = myDevCopyFrom.ColorBluePercent;
            this.MaxBrightnessPercent = myDevCopyFrom.MaxBrightnessPercent;
            this.MinimumLuminosityPercent = myDevCopyFrom.MinimumLuminosityPercent;
            this.FrameLength = myDevCopyFrom.FrameLength;
            this.FrameDelay = myDevCopyFrom.FrameDelay;
            this.ValueGainPercent = myDevCopyFrom.ValueGainPercent;
            this.InternalDeviceID = myDevCopyFrom.InternalDeviceID;
            this.InternalNetworkMAC = myDevCopyFrom.InternalNetworkMAC;
            this.FirmwareVersion = myDevCopyFrom.FirmwareVersion;
            this.HttpPort = myDevCopyFrom.HttpPort;
        }
        public override void SetDeviceID()
        {
            /* Generate Device ID from these values */
            /* New we also integrate the MAC ID! */
            szDeviceID = CGlobals.DEVICETYPES[(int)this.GetDeviceType()] + "_" +
                             (  InternalDeviceID != null ? 
                                this.InternalDeviceID : 
                                (this.GetIPAddress() != null ? 
                                    this.GetIPAddress().ToString() : 
                                    this.GetDeviceName()
                                )
                              ) + 
                              ( InternalNetworkMAC != null && InternalNetworkMAC.Length > 0 ? 
                                "_" + this.InternalNetworkMAC : 
                                ""
                              )
                              ;
        }
        #endregion

        #region Virtual Public Threading functions
        public override void HandleThread()
        {
            CGlobals.DebugOutput("CDeviceAmbiBack|HandleThread|Begin Thread");

            while (bAbortThread == false)
            {
                try
                {
                    // Framerate Control helpers (Stopwatch deadlines, see FramePacer)
                    FramePacer pacer = new FramePacer();

                    while (true)
                    {
                        // (RE)Init Helper Variables!
                        if (!this.bInitDone)
                        {
                            try
                            {
                                InitHelpers();

                                // Only performed ONCE per running session!
                                if (!bFirstTime)
                                {
                                    InitSettingsFromController();
                                    bFirstTime = false;
                                }
                            }
                            catch (Exception ex)
                            {
                                CGlobals.DebugOutput(ex);
                            }

                            // Init failed (e.g. no screenshot yet): there is nothing to send, wait and retry
                            // instead of letting SendLEDData fail and end this thread for good
                            if (!this.bInitDone)
                            {
                                Thread.Sleep(1000);
                                continue;
                            }
                        }

                        // Colors of all LEDs from the monitor's frame buffer; skipped when there is no new frame
                        if (this.rectScanPixels != null)
                            this.CalcColorsFromFrame(this.PixelTotalPort1, this.brPixels, this.UpdateScanAreas);

                        // Finally send calced pixels to DS!
                        this.SendLEDData();

                        // Do Frame time Processing: wait for the next frame, report the rate once per second
                        int iFramesPerSec = pacer.FrameDone(bIsSerial ? SerialFramesPerSecond : FramesPerSecond);
                        if (iFramesPerSec >= 0)
                            DoUpdateStatus("Framerate send: " + iFramesPerSec + " - Target: " + this.GetDeviceName());

                        // Loop to avoid running wenn Monitor is turned off or the capture is interrupted
                        // (stop sending, so the controller does not keep the colors of a stale frame)
                        while (!CGlobals.monitorPowerStatus || this.CaptureInterrupted)
                        {
                            // Wait for monitor to come back online
                            CGlobals.DebugOutput("CDeviceAmbiBack:HandleThread:WaitForMonitorLoop");

                            // Sleep for a second
                            Thread.Sleep(1000);
                        }
                    }
                }
                catch (ThreadInterruptedException)
                {
                    // Interrupted
                    DoDebugOutput("CDeviceAmbiBack|HandleThread|Interrupted");

                    while (bSleepThread)
                    {
                        // Use Sleep instead of SpinWait 
                        Thread.Sleep(1);
                        // Thread.SpinWait(10000000);
                    }

                    // Interrupted
                    DoDebugOutput("CDeviceAmbiBack|HandleThread|Restart");

                    // this.SetAbortThread(true);
                }
                catch (ThreadAbortException)
                {
                    // Aborted
                    DoDebugOutput("CDeviceAmbiBack|HandleThread|Aborted");

                    this.SetAbortThread(true);
                }
                catch (Exception ex)
                {
                    CGlobals.DebugOutput(ex);
                    DoDebugOutput("CDeviceAmbiBack|HandleThread|Exception: " + ex.ToString());

                    this.SetAbortThread(true);
                }
                finally
                {
                    // nothing todo..
                }
            }

            CGlobals.DebugOutput("CDeviceAmbiBack|HandleThread|Finished Thread");
        }
        public override void StartThread()
        {
            try
            {
                // Reset Abort Thread
                this.SetAbortThread(false);
                this.SetSleepThread(false);

                // A finished thread cannot be restarted (e.g. the loop ended after an error), use a new one
                if (myThread != null &&
                    (myThread.ThreadState == System.Threading.ThreadState.Stopped ||
                     myThread.ThreadState == System.Threading.ThreadState.Aborted))
                {
                    myThread = null;
                }

                // Create new Thread each time we start!
                CreateThread();

                if (myThread.ThreadState == System.Threading.ThreadState.Unstarted)
                {
                    // Start the Thread
                    myThread.Start();
                }
                else if (myThread.ThreadState == System.Threading.ThreadState.Stopped)
                {
                    myThread.Join(500);    // Wait max 1 second until the thread is gone...
                }
                else if (myThread.ThreadState == System.Threading.ThreadState.Running)
                {
                    // Continue thread
                    this.SetSleepThread(false);
                }

                else if (myThread.ThreadState == System.Threading.ThreadState.Aborted)
                {
                    // Start the Thread
                    myThread.Start();
                }
                else
                {
                    CGlobals.DebugOutput("CDeviceAmbiBack|StartThread|Unexpected Thread STATE: " + myThread.ThreadState.ToString());
                }
            }
            catch (System.InvalidOperationException)
            {
                // Bla we don't care
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
                CGlobals.DebugOutput("CDeviceAmbiBack|StartThread|Exception: " + ex.ToString());
            }
        }

        public void OpenSerial(bool bFastMode = true)
        {
            // Use Serial connection!
            if (m_clientSerial == null)
            {
                m_clientSerial = new SerialPort();
                m_clientSerial.PortName = this.szSerialPort;
                m_clientSerial.BaudRate = (int)SerialSpeed.Normal;
                m_clientSerial.Open();
                m_clientSerial.ReadTimeout = CGlobals.SerialReadTimeout;
                m_clientSerial.WriteTimeout = CGlobals.SerialWriteTimeout;

                if (bFastMode) {
                    // Make sure to switch to fast Data Mode!
                    m_clientSerial.Write("%STARTLEDDATA:");
                    m_clientSerial.Close();
                    m_clientSerial.BaudRate = this.GetMaxBaudRate();
                    m_clientSerial.Open();
                }
                // BInd serial events
                m_clientSerial.DataReceived += SerialPort_DataReceived;
                m_clientSerial.ErrorReceived += SerialPort_ErrorReceived;
            }
        }
        public void CloseSerial()
        {
            if (m_clientSerial != null)
            {
                m_clientSerial.Close();
                m_clientSerial = null;
            }
        }

        public void WriteSerialCommand(byte[] bIn)
        {
            try
            {
                if (m_clientSerial != null) {
                    m_clientSerial.Write(bIn, 0, bIn.Length);
                } else {
                    this.WriteSerialCommandDirect(bIn);
                }
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
                throw (ex);
            }
        }

        public void WriteSerialCommandDirect(byte[] bIn)
        {
            try
            {
                if ((this.ConnectionType == (byte)ConnectionTypes.USB) && this.IsSerial())
                {
                    CGlobals.DebugOutput("CDeviceAmbiBack|WriteSerialCommand:AUTO");
                    bData = bIn; 
                } else
                {
                    CGlobals.DebugOutput("CDeviceAmbiBack|WriteSerialCommand:MANUAL");
                    // Create tmp Serial connection!
                    SerialPort clientSerial = new SerialPort();
                    try
                    {
                        clientSerial.PortName = this.szSerialPort;
                        clientSerial.BaudRate = (int)SerialSpeed.Normal;
                        clientSerial.Open();
                        clientSerial.ReadTimeout = CGlobals.SerialReadTimeout;
                        clientSerial.WriteTimeout = CGlobals.SerialWriteTimeout;

                        // Now we are ready to send SERIAL Data!/

                        // Check if there is data queued!
                        if (bIn != null)
                            clientSerial.Write(bIn, 0, bIn.Length);
                    }
                    finally
                    {
                        // Always release the COM port, otherwise later OpenSerial calls fail
                        clientSerial.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
                throw (ex);
            }
        }
        private void CloseClientTCP()
        {
            if (m_clientTcp != null)
            {
                m_clientTcp.Close();
                m_clientTcp = null;
            }
        }
        private void CloseClientUDP()
        {
            if (m_clientUdp != null)
            {
                m_clientUdp.Close();
                m_clientUdp = null;
            }
        }

        public void SendLEDData()
        {
            try
            {
                // Discovery reported a new IP: rebuild the network clients for the new address
                if (m_bNetworkEndpointChanged)
                {
                    m_bNetworkEndpointChanged = false;
                    CloseClientTCP();
                    CloseClientUDP();
                }

                if ((Properties.Settings.Default.bPreferSerialConnection || this.ConnectionType == (byte)ConnectionTypes.USB) && this.IsSerial())
                {
                    // Close Network Connections in Serial Mode
                    CloseClientTCP();
                    CloseClientUDP();

                    if (bForceReload)
                    {
                        DoDebugOutput("CDeviceAmbiBack|SendLEDData|ForceSerialReload");
                        if (m_clientSerial != null)
                        {
                            try
                            {
                                m_clientSerial.Write("%ENDLEDDATA:");
                            }
                            catch (Exception ex)
                            {
                                DoDebugOutput("CDeviceAmbiBack|SendLEDData|Exception:ForceSerialReload Unexpected " + ex.ToString());
                            }

                            m_clientSerial.Close();
                            m_clientSerial = null;
                        }
                        bForceReload = false;
                    }

                    // Use function to OpenSerial Connection - error handeled in exception block here
                    this.OpenSerial();

                    // Check if there is data queued!
                    if (bData != null)
                    {
                        m_clientSerial.Write(bData, 0, bData.Length);
                        m_clientSerial.Close();
                        m_clientSerial = null;
                        bData = null;
                        // Give time to process DATA!
                        Thread.Sleep(1000);
                    }
                }
                else if (this.ConnectionType == (byte)ConnectionTypes.UDP)
                {
                    // Close Network Connection in Serial Mode FIRST!
                    CloseClientTCP();
                    if (!this.IsSerialDebug())
                        CloseSerial();

                    // Use Network connection!
                    if (m_clientUdp == null)
                    {
                        m_clientUdp = new UdpClient(this.GetIPAddress().ToString(), m_iPort);
                        m_clientUdp.DontFragment = false;
                    }
                }
                else // TCP IS DEFAULT
                {
                    // Close Network Connection in Serial Mode FIRST!
                    CloseClientUDP();
                    if (!this.IsSerialDebug())
                        CloseSerial();

                        // Use Network connection!
                        if (m_clientTcp == null) {
                        m_clientTcp = new TcpClient(this.GetIPAddress().ToString(), m_iPort);
                    } else {
                        // Recreate IP Client if not connected!
                        if (!m_clientTcp.Connected)
                            m_clientTcp = new TcpClient(this.GetIPAddress().ToString(), m_iPort);
                    }
                }
            }
            catch (ThreadInterruptedException ex)
            {
                // Handles by upper function
                throw (ex);
            }
            catch (SocketException ex)
            {
                DoDebugOutput("CDeviceAmbiBack|SendLEDData|Exception: TcpClient " + ex.ToString());
            }
            catch (System.UnauthorizedAccessException ex)
            {
                DoDebugOutput("CDeviceAmbiBack|SendLEDData|Exception: SerialClient ACCESS denied on Port " + szSerialPort + " - DISABLE SERIAL on this Device, details: " + ex.ToString());
                CloseSerial();

                // Disable serial connection until next discovery!
                this.SetIsSerial(false);
                this.szSerialPort = "";

                // trigger display Update!
                CGlobals.deviceController.HandleDiscoveredDevice(this);

                return;
            }
            catch (Exception ex)
            {
                DoDebugOutput("CDeviceAmbiBack|SendLEDData|Exception: Unexpected " + ex.ToString());
            }

            // Abort if not connected!
            if (this.IsSerial() && (m_clientSerial != null && !m_clientSerial.IsOpen))
            {
                // Recreate next time!
                DoDebugOutput("CDeviceAmbiBack|SendLEDData|SerialClient not connected, retry next loop!");
                if (!this.IsSerialDebug())
                    CloseSerial();
                return;
            }
            else if (!this.IsSerial() && (m_clientTcp != null && !m_clientTcp.Connected) )
            {
                // Recreate next time!
                DoDebugOutput("CDeviceAmbiBack|SendLEDData|Network Client not connected, retry next loop!");
                CloseClientTCP();
                return;
            }

            byte bPixelStart = 0x00; // StartIndex is 0x00 (where user configured his start! 
            try
            {
                bool bSerial = (Properties.Settings.Default.bPreferSerialConnection || this.ConnectionType == (byte)ConnectionTypes.USB) && m_clientSerial != null;
                int iCrcBytePos = bSerial ? SERIAL_HEADLEN : TCP_HEADLEN - 1; // Default is 7!
                int iCrOoffset = bSerial ? SERIAL_HEADLEN : TCP_HEADLEN;       // Offset for checksum calc!

                // Build the packet in a reused buffer (same bytes as the former BinaryWriter output)
                byte[] bHeader = bSerial ? SerialPacketHeader : NetworkPacketHeader;
                int iLength = bHeader.Length + 4 + this.PixelTotalPort1 * 4;
                if (sendBuffer == null || sendBuffer.Length != iLength)
                    sendBuffer = new byte[iLength];
                byte[] bData = sendBuffer;
                Buffer.BlockCopy(bHeader, 0, bData, 0, bHeader.Length);
                int i = bHeader.Length;

                // 4 Byte Package Header
                bData[i++] = this.PixelTotalPort1;   // Length
                bData[i++] = bPixelStart;            // StartIndex
                bData[i++] = 0x01;                   // If set to 0x01 we use CheckSum Check
                bData[i++] = 0x00;                   // Set to Checksum later!

                // add pixels to array! (white, red, green, blue)
                Look.Begin(this.PixelTotalPort1);
                for (byte bPixelCurrent = 0; bPixelCurrent < this.PixelTotalPort1; bPixelCurrent++)
                {
                    Look.Apply(bPixelCurrent, brPixels[bPixelCurrent], out float fRed, out float fGreen, out float fBlue);
                    bData[i++] = 0x00;
                    bData[i++] = LightLook.ToByte(fRed);
                    bData[i++] = LightLook.ToByte(fGreen);
                    bData[i++] = LightLook.ToByte(fBlue);
                }

                bData[iCrcBytePos] = CGlobals.crc_8(bData, bData.Length, iCrOoffset);

                if ((Properties.Settings.Default.bPreferSerialConnection || this.ConnectionType == (byte)ConnectionTypes.USB) && m_clientSerial != null) {
                    // Send byte area to serial
                    if (m_clientSerial != null) 
                        m_clientSerial.Write(bData, 0, bData.Length);
                }
                else if (m_clientUdp != null)
                {
//CGlobals.DebugOutput("CDeviceAmbiBack|SendLEDData|Send UDP " + bData.Length);
                    m_clientUdp.Send(bData, bData.Length);
                }
                else if (m_clientTcp != null)
                {
                    // Get Network Stream
                    NetworkStream netStream = m_clientTcp.GetStream();

                    // A controller that stops answering must not block this thread forever
                    netStream.ReadTimeout = 1000;

                    // Send pixels to DS as UDP Packet
                    netStream.Write(bData, 0, bData.Length);

                    // Wait for the controller's answer (reused buffer, content not needed)
                    netStream.Read(tcpResponse, 0, tcpResponse.Length);

                    // Device is ONLINE
                    this.SetIsOnline(true);
                }
                else
                {
                    // TODO: Handle USB Failure!
                    throw (new Exception("ERROR UNKNOWN CONNECTIONTYPE"));
                }
            }
            catch (ThreadAbortException ex)
            {
                // Aborted
                DoDebugOutput("CDeviceAmbiBack|SendLEDData|Aborted");
                throw (ex);
            }
            catch (IOException ex)
            {
                // IO: Exception, happens on disconnect or when the read timed out
                CGlobals.HandleException("SendLEDData", ex);

                // Drop the TCP connection so the next frame reconnects
                CloseClientTCP();
            }
            catch (ObjectDisposedException)
            {
                // Something is not right, close all objects
                CloseClientTCP();
                CloseClientUDP();
                CloseSerial();
            }
            catch(SocketException)
            {
                // Something is not right, close all objects
                CloseClientTCP();
                CloseClientUDP();
                CloseSerial();
            }
            catch (Exception ex)
            {
                // Something is not right, close all objects
                CloseClientTCP();
                CloseClientUDP();
                CloseSerial();

                if (brPixels == null)
                    throw (new Exception("ERROR PIXELS NOT INITIALIZED"));

                CGlobals.DebugOutput(ex);
            }
        }

        private void SerialPort_ErrorReceived(object sender, SerialErrorReceivedEventArgs e)
        {
            // TODO: Disable SerialPort!
            SerialPort sp = (SerialPort)sender;
            DoDebugOutput("CDeviceAmbiBack|SerialPort: ErrorReceived '" + e.ToString() + "'\r\n");
            this.bForceReload = true;
        }

        private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            SerialPort sp = (SerialPort)sender;
            StringBuilder builder = new StringBuilder();
            bool bCmd = false;
            bool bData = false;
#pragma warning disable CS0219 // only read by the disabled reload check below
            bool bValid = false;
#pragma warning restore CS0219
            string indata = "";
            if (sp.IsOpen)
            {
                try
                {
                    // indata = (sp.IsOpen ? sp.ReadExisting().Replace("\n", "\r\n") : null);
                    indata = sp.ReadLine().Replace("\n", "\r\n");
                    string szCmd = null;
                    string szData = "";

                    if (indata == null) {
                        CGlobals.DebugOutput("CDeviceAmbiBack|SerialPort: Data received but Port is closed!\r\n", "SerialPort_DataReceived", "Error");
                        return;
                    }

                    //                    DoDebugOutput("SerialPort(" + this.szSerialPort + "): '" + indata.Trim() + "'\r\n");
                    //                    return;

                    foreach (char c in indata) {
                        if (bCmd) {
                            if (c == ':')
                            {
                                bCmd = false;
                                bData = true;
                                szCmd = builder.ToString();
                                builder.Clear();
                            }
                            else
                                builder.Append(c);
                        } else if (bData) {
                            if (c == '%')
                            {
                                bCmd = true;
                                bData = false;
                                bValid = true;
                                szData = builder.ToString();
                                builder.Clear();
                                DoDebugOutput("SerialPort(" + this.szSerialPort + "): " + szCmd.Trim() + ": '" + szData.Trim() + "'\r\n");
                            }
                            else if (c == '\0' || c == '\n')
                            {
                                bCmd = false;
                                bData = false;
                                bValid = true;
                                szData = builder.ToString();
                                builder.Clear();
                                DoDebugOutput("SerialPort(" + this.szSerialPort + "): " + szCmd.Trim() + ": '" + szData.Trim() + "'\r\n");
                            }
                            else
                                builder.Append(c);
                        }
                        else if (c == '%') {
                            // Message starts
                            builder.Clear();
                            bCmd = true;
                        }
                    }

                    // received incomplete data
                    if (bCmd || bData) {
                        bValid = true;
                        Application.DoEvents();
                        szData = builder.ToString();
                        szData += sp.ReadTo("\n");
                        DoDebugOutput("SerialPort(" + this.szSerialPort + "): " + (szCmd != null ? szCmd.Trim() : "debug") + ": '" + szData.Trim() + "'\r\n");
                    } else {
                        DoDebugOutput("SerialPort(" + this.szSerialPort + "): " + "debug: '" + (indata != null ? indata.Trim() : "") + "'\r\n");
                    }
                }
                catch (Exception)
                {   if (indata.Length == 0) {
                        indata = sp.ReadExisting();
                    }

                    DoDebugOutput("SerialPort(" + this.szSerialPort + "): " + "debug: '" + (indata != null ? indata.Trim() : "") + "'\r\n");
                    bValid = false;
//                    CGlobals.HandleException("SerialPort_DataReceived", ex);
                }

            }
/*
            if (!bValid)
            {
                try
                {
                    CGlobals.DebugOutput("CDeviceAmbiBack|SerialPort: Invalid Data received '" + indata.Trim() + "' - Force Serial Reload!\r\n");
                    this.bForceReload = true; 
                }
                catch (Exception ex)
                {
                    CGlobals.DebugOutput(ex);
                }
            }
*/
        }
        #endregion

        #region Read / Save Config variables
        public void ReadOptionsFromDevice()
        {
            // Read LED Setup
            this.ReadAllOptions();
        }
        public int ReadOption(string szUrl, int iDefault)
        {
            int iResult = iDefault;

            try
            {
                // Send prepared URL to controller
                WebRequest request = WebRequest.Create(szUrl.ToString());
                WebResponse response = request.GetResponse();
                Stream dataStream = response.GetResponseStream();
                StreamReader reader = new StreamReader(dataStream);
                string szResult = reader.ReadToEnd();

                JSONNode jsonResults = JSON.Parse(szResult);

                if (jsonResults.Count > 0)
                {
                    iResult = jsonResults[0].AsInt;
                }
                CGlobals.DebugOutput(szResult);

                reader.Close();
                response.Close();
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }

            // return 
            return iResult;
        }
        public byte ReadOption(string szUrl, byte bDefault)
        {
            byte bResult = bDefault;

            try
            {
                // Send prepared URL to controller
                WebRequest request = WebRequest.Create(szUrl.ToString());
                request.Timeout = 1000;
                WebResponse response = request.GetResponse();
                Stream dataStream = response.GetResponseStream();
                StreamReader reader = new StreamReader(dataStream);

                string szResult = reader.ReadToEnd();

                JSONNode jsonResults = JSON.Parse(szResult);

                if (jsonResults.Count > 0)
                {
                    bResult = (byte)jsonResults[0].AsInt;
                }
                CGlobals.DebugOutput(szResult);

                reader.Close();
                response.Close();
            }
            catch (System.Net.WebException ex)
            {
                if (ex.Status == WebExceptionStatus.Timeout)
                    throw (ex);
                else
                    CGlobals.DebugOutput(ex);
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }

            // return 
            return bResult;
        }
        public void ReadAllOptions()
        {
            try
            {
                // Send prepared URL to controller
                WebRequest request = WebRequest.Create("http://" + this.HttpHost + "/getparamatersasjson");
                request.Timeout = 1000;
                WebResponse response = request.GetResponse();
                Stream dataStream = response.GetResponseStream();
                StreamReader reader = new StreamReader(dataStream);

                string szResult = reader.ReadToEnd();
                JSONNode jsonResults = JSON.Parse(szResult);
                if (jsonResults.Count > 0)
                {
                    // Process data from json stream!

                    // Read Default Vars
                    if (jsonResults["devicename"] != null)
                        this.SetDeviceName (jsonResults["devicename"]);

                    // Read LED Setup
                    if (jsonResults["vertical"] != null)
                        this.SetPixelVert((byte)jsonResults["vertical"].AsInt);
                    if (jsonResults["horizontal"] != null)
                        this.SetPixelHori((byte)jsonResults["horizontal"].AsInt);
                    if (jsonResults["direction"] != null)
                        this.SetFlexPort1((byte)jsonResults["direction"].AsInt);

                    // Read Color Properties from device now
                    // Convert to BYTE max 255
                    if (jsonResults["colorred"] != null)
                        this.ColorRedPercent = (byte)((jsonResults["colorred"].AsInt + 1) * 100 / 256);
                    if (jsonResults["colorgreen"] != null)
                        this.ColorGreenPercent = (byte)((jsonResults["colorgreen"].AsInt + 1) * 100 / 256);
                    if (jsonResults["colorblue"] != null)
                        this.ColorBluePercent = (byte)((jsonResults["colorblue"].AsInt + 1) * 100 / 256);
                    if (jsonResults["brightness"] != null)
                        this.MaxBrightnessPercent = (byte)((jsonResults["brightness"].AsInt + 1) * 100 / 256);
                    if (jsonResults["minimumluminosity"] != null)
                        this.MinimumLuminosityPercent = (byte)((jsonResults["minimumluminosity"].AsInt+1) * 100 / 256);
                    if (jsonResults["colorvaluegain"] != null) {
                        SetValueGainPercent(jsonResults["colorvaluegain"].AsInt);
                    }
                    if (jsonResults["colorboost"] != null)
                        this.ColorBoostPercent = (byte)Math.Max(0, Math.Min(100, jsonResults["colorboost"].AsInt));   // percent, unlike the colors above

                    // Read Other Properties from device now
                    if (jsonResults["framelength"] != null)
                        this.FrameLength = (byte)((jsonResults["framelength"].AsInt * 100) / 256);
                    if (jsonResults["framedelay"] != null)
                        this.FrameDelay = jsonResults["framedelay"].AsInt;

                }
                CGlobals.DebugOutput(szResult);

                reader.Close();
                response.Close();
            }
            catch (System.Net.WebException ex)
            {
                if (ex.Status == WebExceptionStatus.Timeout)
                    throw (ex);
                else
                    CGlobals.DebugOutput(ex);
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }
        }
        public void SetValueGainPercent(int iValue)
        {
            if (iValue < 100)
                iValue = 100;
            else if (iValue > MaxValueGainPercent)
                iValue = MaxValueGainPercent;
            this.ValueGainPercent = iValue;
        }

        /*
        public void ReadLedSetup()
        {
            // Read LED Setup Values from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getvertical", (byte)(this.PixelVert));
            this.SetPixelVert(bValue);
            bValue = ReadOption("http://" + this.HttpHost + "/gethorizontal", (byte)(this.PixelHori));
            this.SetPixelHori(bValue);
            bValue = ReadOption("http://" + this.HttpHost + "/getdirection", (byte)(this.FlexSetupPort1));
            this.SetFlexPort1(bValue);
        }
        public void ReadColorRedPercent()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getcolorred", (byte)((this.ColorRedPercent * 256) / 100));
            // Convert to BYTE max 255
            this.ColorRedPercent = (byte)((bValue * 100) / 256);
        }
        public void ReadColorGreenPercent()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getcolorgreen", (byte)((this.ColorGreenPercent * 256) / 100));
            // Convert to BYTE max 255
            this.ColorGreenPercent = (byte)((bValue * 100) / 256);
        }
        public void ReadColorBluePercent()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getcolorblue", (byte)((this.ColorBluePercent * 256) / 100));
            // Convert to BYTE max 255
            this.ColorBluePercent = (byte)((bValue * 100) / 256);
        }
        public void ReadMaxBrightness()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getbrightness", (byte)((this.MaxBrightnessPercent * 256) / 100));
            // Convert to BYTE max 255
            this.MaxBrightnessPercent = (byte)((bValue * 100) / 256);
        }
        public void ReadMinimumLuminosity()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getminimumluminosity", (byte)((this.MinimumLuminosityPercent * 256) / 100));
            // Convert to BYTE max 255
            this.MinimumLuminosityPercent = (byte)((bValue * 100) / 256);
        }
        public void ReadValueGain()
        {
            // Read Value from device
            int iValue = ReadOption("http://" + this.HttpHost + "/getcolorvaluegain", (this.ValueGainPercent));
            if (iValue < 100)
                iValue = 100;
            else if (iValue > 300)
                iValue = 300;
            this.ValueGainPercent = iValue;
        }
        public void ReadColorBoost()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getcolorboost", (byte)(this.ColorBoostPercent));
            // Convert to BYTE max 255
            this.ColorBoostPercent = (byte)(bValue);
        }
        public void ReadFrameLength()
        {
            // Read Value from device
            byte bValue = ReadOption("http://" + this.HttpHost + "/getframelength", this.FrameLength);
            // Convert to BYTE max 255
            // Can  be between 10 and 100
            this.FrameLength = (byte)((bValue * 100) / 255);
        }
        public void ReadFrameDelay()
        {
            // Read Value from device
            int iValue = ReadOption("http://" + this.HttpHost + "/getframedelay", this.FrameDelay);
            // Can  be between 10 and 1000
            this.FrameDelay = iValue;
        }
        */

        public void WriteOption(string szUrl)
        {
            try
            {
                // Send prepared URL to controller
                WebRequest request = WebRequest.Create(szUrl.ToString());
                WebResponse response = request.GetResponse();
                Stream dataStream = response.GetResponseStream();
                StreamReader reader = new StreamReader(dataStream);
                string szResult = reader.ReadToEnd();
                CGlobals.DebugOutput(szResult);
                reader.Close();
                response.Close();
            }
            catch (Exception ex)
            {
                CGlobals.DebugOutput(ex);
            }
        }
        public void SendColorRedPercent()
        {
            // Convert to BYTE max 255
            byte bValue = (byte)((this.ColorRedPercent * 255) / 100);
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setcolorred?value=" + bValue.ToString());
        }
        public void SendColorGreenPercent()
        {
            // Convert to BYTE max 255
            byte bValue = (byte)((this.ColorGreenPercent * 255) / 100);
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setcolorgreen?value=" + bValue.ToString());
        }
        public void SendColorBluePercent()
        {
            // Convert to BYTE max 255
            byte bValue = (byte)((this.ColorBluePercent * 255) / 100);
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setcolorblue?value=" + bValue.ToString());
        }
        public void SendMaxBrightness()
        {
            // Convert to BYTE max 255
            byte bValue = (byte)((this.MaxBrightnessPercent * 255) / 100);
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setbrightness?value=" + bValue.ToString());
        }
        public void SendMinimumLuminosity()
        {
            // Convert to BYTE max 255
            byte bValue = (byte)((this.MinimumLuminosityPercent * 255) / 100);
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setminimumluminosity?value=" + bValue.ToString());
        }
        public void SendValueGain()
        {
            // Convert to BYTE max 255
            int iValue = this.ValueGainPercent;
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setcolorvaluegain?value=" + iValue.ToString());
        }
        public void SendColorBoost()
        {
            // Convert to BYTE max 255
            byte bValue = this.ColorBoostPercent;
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setcolorboost?value=" + bValue.ToString());
        }
        public void SendFrameLength()
        {
            // max 255
            byte bValue = this.FrameLength;
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setframelength?value=" + bValue.ToString());
        }
        public void SendFrameDelay()
        {
            // max 1000
            int iValue = this.FrameDelay;
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setframedelay?value=" + iValue.ToString());
        }
        public void SendDeviceName()
        {
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setdevicename?value=" + Uri.EscapeDataString(this.GetDeviceName() ?? ""));
        }
        public void SendLedVertical()
        {
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setvertical?value=" + this.PixelVert.ToString());
        }
        public void SendLedHorizontal()
        {
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/sethorizontal?value=" + this.PixelHori.ToString());
        }
        /// <summary>The controller always uses its strip layout.</summary>
        public bool UsesStripLayout { get { return true; } }

        public void SendLedDirection()
        {
            // Build URL and send to Controller
            WriteOption("http://" + this.HttpHost + "/setdirection?value=" + this.FlexSetupPort1.ToString());
        }

        public void StartSyslogDebugging(string szServer, string szPort)
        {
            // Enable Syslog debugging on controller!
            WriteOption("http://" + this.HttpHost + "/setdebugsyslogserver?value=" + szServer);
            WriteOption("http://" + this.HttpHost + "/setdebugsyslogport?value=" + szPort);
            WriteOption("http://" + this.HttpHost + "/setdebugsyslog?value=1");
        }
        public void StopSyslogDebugging()
        {
            // Disable Syslog debugging on controller!
            WriteOption("http://" + this.HttpHost + "/setdebugsyslog?value=0");
        }
        #endregion

        #region Pixel Processing functions 
        // WE NOW CALC FROM FRONT VIEW
        public void CalcRectangles(int iLeftOffset, int iTopOffset, int iScanWidth, int iScanHeight, int iIntoImagePx, System.Drawing.Rectangle[] rectPixels)
        {
            this.CalcStripRectangles(this.FlexSetupPort1, this.PixelVert, this.PixelHori, this.PixelTotalPort1, iLeftOffset, iTopOffset, iScanWidth, iScanHeight, iIntoImagePx, rectPixels);
        }
        #endregion

        #region public functions
        public void InitSettingsFromController()
        {
            try
            {
                // Try to refresh values from device FIRST!
                this.ReadOptionsFromDevice();
                DoDebugOutput("CDeviceAmbiBack|InitSettingsFromController SUCCESS");
            }
            catch (WebException exweb)
            {
                DoDebugOutput("CDeviceAmbiBack|InitSettingsFromController FAILED with Timeout");
                if (exweb.Status == WebExceptionStatus.Timeout)
                {
                    // Device OFFLINE
                    this.SetIsOnline(false);
                }
            }
            catch (Exception ex)
            {
                CGlobals.HandleException("HandleThread", ex);
            }
        }

        /// <summary>Scan rectangles for a screenshot of this size (also after a resolution change).</summary>
        private void UpdateScanAreas(int iScreenWidth, int iScreenHeight)
        {
            this.CalcRectangles(0, 0, iScreenWidth, iScreenHeight, 0, this.rectScanPixels);
            this.CalcCorners(this.PixelTotalPort1, this.rectScanPixels);
            this.iScanAreaWidth = iScreenWidth;
            this.iScanAreaHeight = iScreenHeight;
        }

        public void InitHelpers()
        {
            // Wait for first screenshot
            int iWait = 0;
            while ((this.Frame == null || this.Frame.Pixels == null) && iWait <= 300)
            {
                Thread.Sleep(100);
                iWait++;
            }

            /* Calc rectPixels from base image */
            if (this.Frame != null && this.Frame.Pixels != null)
            {
                try
                {
                    int iScreenWidth;
                    int iScreenHeight;
                    lock (this.Frame.Sync)
                    {
                        iScreenWidth = this.Frame.Width;
                        iScreenHeight = this.Frame.Height;
                    }

                    // Init Pixels Brush helper variables which will contain the color codes!
                    brPixels = new Color[this.PixelTotalPort1];
                    lColorsFrameNumber = -1;   // new (black) colors: calculate on the next call

                    // Init Screen Scan Areas
                    rectScanPixels = new Rectangle[this.PixelTotalPort1];
                    this.UpdateScanAreas(iScreenWidth, iScreenHeight);

                    // Init finished
                    this.bInitDone = true;
                }
                catch (Exception ex)
                {
                    CGlobals.DebugOutput(ex);
                    throw (ex);
                }
            }
            else
                throw (new Exception("ERROR COULD NOT GRAB SCREENSHOT"));
        }

        public int GetMaxBaudRate()
        {
            if (m_DeviceType == DeviceType.AmbiBack_Cam_m5_Controller ||
                m_DeviceType == DeviceType.AmbiBack_Cam_5x_Controller ||
                m_DeviceType == DeviceType.AmbiBack_Cam_5tx_Controller ||
                m_DeviceType == DeviceType.AmbiBack_Pc_M5AL_Controller ||
                m_DeviceType == DeviceType.AmbiBack_Pc_M5AX_Controller ||
                m_DeviceType == DeviceType.AmbiBack_Led_M5A1_Controller
                ) {
                return (int)SerialSpeed.FastM5Stack;
            } else {
                return (int)SerialSpeed.FastESP32;
            }
        }

        #endregion
    }
}

