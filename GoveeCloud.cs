using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using Newtonsoft.Json.Linq;

namespace AmbiBack
{
    /// <summary>
    /// Optional names and segment counts from the Govee cloud. The LAN API reports only model, device id and
    /// firmware; the name given in the Govee Home app and the segments of a strip are known to the Govee
    /// Developer API only (GET /router/api/v1/user/devices, header Govee-API-Key). The user applies for the
    /// key in the Govee Home app; without a key nothing is sent to Govee. The colors always go over the LAN.
    /// </summary>
    public static class GoveeCloud
    {
        public const string DefaultUrl = "https://openapi.api.govee.com/router/api/v1/user/devices";
        /// <summary>The device list allows 30 requests per minute; one search asks at most once.</summary>
        private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(60);
        private const int TimeoutMs = 8000;

        /// <summary>One device of the Govee account.</summary>
        public class CloudDevice
        {
            /// <summary>Device id as the LAN scan reports it, e.g. "1F:80:C5:32:32:36:72:4E".</summary>
            public string DeviceId;
            public string Sku;
            /// <summary>Name in the Govee Home app; empty when the answer has none.</summary>
            public string Name;
            /// <summary>Segments of a strip (segment color capability), 0 when unknown or no strip.</summary>
            public int Segments;
        }

        private static readonly object cacheLock = new object();
        private static List<CloudDevice> cache;
        private static DateTime cacheTime;
        private static string cacheKey;

        /// <summary>Last error of <see cref="GetDevices"/> (for the options dialog), empty after success.</summary>
        public static string LastError { get; private set; } = "";

        /// <summary>The API key from the settings, null when none is set.</summary>
        public static string ApiKey
        {
            get { return AmbiBack.PhilipsHue.HueSecrets.Unprotect(Properties.Settings.Default.szGoveeApiKey, AmbiBack.PhilipsHue.HueSecrets.GoveeApiKey); }
            set
            {
                Properties.Settings.Default.szGoveeApiKey = string.IsNullOrWhiteSpace(value) ? "" : AmbiBack.PhilipsHue.HueSecrets.Protect(value.Trim(), AmbiBack.PhilipsHue.HueSecrets.GoveeApiKey);
                lock (cacheLock)
                    cache = null;
            }
        }

        /// <summary>Device id without separators, lower case: the form <see cref="CDeviceGovee"/> keeps.</summary>
        public static string NormalizeId(string id)
        {
            return (id ?? "").Replace(":", "").Replace("-", "").Trim().ToLowerInvariant();
        }

        /// <summary>Parses the device list; throws on a JSON error, empty when the answer has no devices.</summary>
        public static List<CloudDevice> Parse(string json)
        {
            var result = new List<CloudDevice>();
            JToken root = JToken.Parse(json);
            JToken data = root is JObject obj ? obj["data"] : root;
            // Older API version: data.devices
            if (data is JObject dataObj && dataObj["devices"] is JArray older)
                data = older;
            if (!(data is JArray list))
                return result;
            foreach (JToken entry in list)
            {
                if (!(entry is JObject device))
                    continue;
                string id = (string)device["device"];
                if (string.IsNullOrEmpty(id))
                    continue;
                result.Add(new CloudDevice
                {
                    DeviceId = id,
                    Sku = (string)device["sku"] ?? (string)device["model"] ?? "",
                    Name = ((string)device["deviceName"] ?? "").Trim(),
                    Segments = SegmentCount(device["capabilities"] as JArray),
                });
            }
            return result;
        }

        /// <summary>
        /// Segments of a strip from its segment color capability: the field "segment" lists the allowed
        /// segment numbers (options 0..n-1); some answers give a range (elementRange or size) instead.
        /// </summary>
        public static int SegmentCount(JArray capabilities)
        {
            int count = 0;
            if (capabilities == null)
                return 0;
            foreach (JToken cap in capabilities)
            {
                string type = (string)cap["type"] ?? "";
                if (!type.EndsWith("segment_color_setting", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!(cap["parameters"]?["fields"] is JArray fields))
                    continue;
                foreach (JToken field in fields)
                {
                    if (!string.Equals((string)field["fieldName"], "segment", StringComparison.OrdinalIgnoreCase))
                        continue;
                    count = Math.Max(count, FieldCount(field));
                }
            }
            return count;
        }

        private static int FieldCount(JToken field)
        {
            if (field["options"] is JArray options && options.Count > 0)
            {
                int max = -1;
                foreach (JToken option in options)
                    if (option["value"] != null && option["value"].Type == JTokenType.Integer)
                        max = Math.Max(max, (int)option["value"]);
                return Math.Max(options.Count, max + 1);
            }
            foreach (string name in new[] { "elementRange", "range" })
            {
                if (field[name] is JObject range && range["max"] != null && range["max"].Type == JTokenType.Integer)
                {
                    int min = range["min"] != null && range["min"].Type == JTokenType.Integer ? (int)range["min"] : 0;
                    return Math.Max(0, (int)range["max"] - min + 1);
                }
            }
            if (field["size"] is JObject size && size["max"] != null && size["max"].Type == JTokenType.Integer)
                return Math.Max(0, (int)size["max"]);
            return 0;
        }

        /// <summary>Asks the Govee cloud for the devices of the account; null with an error text on failure.</summary>
        public static List<CloudDevice> Fetch(string apiKey, out string error, string url = DefaultUrl)
        {
            error = "";
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.Timeout = TimeoutMs;
                request.ReadWriteTimeout = TimeoutMs;
                request.Accept = "application/json";
                request.Headers["Govee-API-Key"] = apiKey;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    JObject root = JToken.Parse(body) as JObject;
                    int code = root != null && root["code"] != null && root["code"].Type == JTokenType.Integer ? (int)root["code"] : 200;
                    if (code != 200)
                    {
                        error = "Govee: " + code + " " + (string)root["message"];
                        return null;
                    }
                    return Parse(body);
                }
            }
            catch (WebException ex)
            {
                var status = (ex.Response as HttpWebResponse)?.StatusCode;
                error = status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden ? "key"
                    : status == (HttpStatusCode)429 ? "Govee: too many requests"
                    : "Govee: " + ex.Message;
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is Newtonsoft.Json.JsonException || ex is UriFormatException)
            {
                error = "Govee: " + ex.Message;
                return null;
            }
        }

        /// <summary>
        /// The devices of the account with the stored key, at most one request per minute; null when no key is
        /// set or the request failed (see <see cref="LastError"/>).
        /// </summary>
        public static List<CloudDevice> GetDevices(bool force = false)
        {
            string key = ApiKey;
            if (string.IsNullOrEmpty(key))
                return null;
            lock (cacheLock)
            {
                if (!force && cache != null && cacheKey == key && DateTime.UtcNow - cacheTime < CacheTime)
                    return cache;
                string url = Environment.GetEnvironmentVariable("AMBIBACK_GOVEE_API_URL");
                List<CloudDevice> devices = Fetch(key, out string error, string.IsNullOrEmpty(url) ? DefaultUrl : url);
                LastError = error;
                if (devices == null)
                {
                    CGlobals.DebugOutput("GoveeCloud: " + error);
                    return null;
                }
                cache = devices;
                cacheKey = key;
                cacheTime = DateTime.UtcNow;
                return devices;
            }
        }

        /// <summary>The cloud entry of a device id, null when the account has no such device.</summary>
        public static CloudDevice Find(List<CloudDevice> devices, string deviceId)
        {
            string id = NormalizeId(deviceId);
            if (devices == null || id.Length == 0)
                return null;
            return devices.Find(d => NormalizeId(d.DeviceId) == id);
        }

        /// <summary>
        /// Command line test (--govee-cloud key): lists the devices of the account with name and segments.
        /// </summary>
        public static bool RunListTest(string apiKey, Action<string> output)
        {
            string url = Environment.GetEnvironmentVariable("AMBIBACK_GOVEE_API_URL");
            List<CloudDevice> devices = Fetch(apiKey, out string error, string.IsNullOrEmpty(url) ? DefaultUrl : url);
            if (devices == null)
            {
                output(error == "key" ? "The API key was refused." : error);
                return false;
            }
            output(devices.Count + " device(s)");
            foreach (CloudDevice d in devices)
                output("  " + d.DeviceId + "  " + d.Sku + "  \"" + d.Name + "\"" + (d.Segments > 0 ? "  " + d.Segments + " segments" : ""));
            return true;
        }
    }
}
