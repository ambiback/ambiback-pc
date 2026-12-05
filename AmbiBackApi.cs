using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AmbiBack
{
    /// <summary>
    /// HTTP API of an AmbiBack controller (the calls the AmbiBack Manager for Android uses for its
    /// quick control): parameters, status, LED mode, color and single parameters. All calls are async
    /// and time out after a few seconds, so the UI never waits for a device that is gone.
    /// </summary>
    internal sealed class AmbiBackApi
    {
        // LED modes of /setcolormode (firmware LED_MODE_*)
        public const int ModeOff = 0;
        public const int ModeVideo = 1;
        public const int ModeAmbient = 2;
        public const int ModeCam = 3;

        private static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        private readonly string baseUrl;

        public AmbiBackApi(string host)
        {
            baseUrl = "http://" + host;
        }

        /// <summary>All settings of the device (GET /getparamatersasjson), keys in lower case.</summary>
        public async Task<Dictionary<string, string>> GetParametersAsync(CancellationToken ct = default(CancellationToken))
        {
            return ParseFlat(await GetAsync("/getparamatersasjson", ct).ConfigureAwait(false));
        }

        /// <summary>Live status (GET /getstatusasjson): FPS, Wi-Fi, memory, mode.</summary>
        public async Task<Dictionary<string, string>> GetStatusAsync(CancellationToken ct = default(CancellationToken))
        {
            return ParseFlat(await GetAsync("/getstatusasjson", ct).ConfigureAwait(false));
        }

        public Task SetModeAsync(int mode)
        {
            return CommandAsync("/setcolormode?mode=" + mode.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Static color, sent as WWRRGGBB (white channel 0 for RGB strips).</summary>
        public Task SetColorAsync(System.Drawing.Color c)
        {
            return CommandAsync("/setcolor?color=" + string.Format(CultureInfo.InvariantCulture, "00{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B));
        }

        /// <summary>One parameter, e.g. setbrightness, setambientpreset, setambientspeed.</summary>
        public Task SetParamAsync(string param, int value)
        {
            return CommandAsync("/setparam?param=" + Uri.EscapeDataString(param) + "&value=" + value.ToString(CultureInfo.InvariantCulture));
        }

        private async Task CommandAsync(string pathAndQuery)
        {
            string answer = await GetAsync(pathAndQuery, CancellationToken.None).ConfigureAwait(false);
            // The firmware answers errors with HTTP 200 and a text such as "ERROR, invalid value"
            string trimmed = (answer ?? "").Trim().Trim('"', '{', '}', ' ');
            if (trimmed.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase) || answer.IndexOf("\"ERROR", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new AmbiBackApiException(trimmed);
        }

        private async Task<string> GetAsync(string pathAndQuery, CancellationToken ct)
        {
            try
            {
                using (var response = await http.GetAsync(baseUrl + pathAndQuery, ct).ConfigureAwait(false))
                {
                    if ((int)response.StatusCode == 403)
                        throw new AmbiBackApiException(L.T("api_claimed"));
                    if (!response.IsSuccessStatusCode)
                        throw new AmbiBackApiException(L.F("api_http", (int)response.StatusCode));
                    byte[] body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    return Encoding.UTF8.GetString(body);
                }
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new AmbiBackApiException(L.T("api_timeout"));
            }
            catch (HttpRequestException)
            {
                throw new AmbiBackApiException(L.T("api_unreachable"));
            }
        }

        /// <summary>
        /// Values of a flat JSON object as strings (the firmware writes numbers as strings, too).
        /// Nested objects and arrays (camera points) are skipped.
        /// </summary>
        internal static Dictionary<string, string> ParseFlat(string json)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            JSONNode root;
            try { root = JSON.Parse(json); }
            catch (Exception ex) { throw new AmbiBackApiException(L.T("api_invalid"), ex); }
            var obj = root as JSONObject;
            if (obj == null)
                throw new AmbiBackApiException(L.T("api_invalid"));
            foreach (KeyValuePair<string, JSONNode> kv in obj.Linq)
            {
                if (kv.Value is JSONObject || kv.Value is JSONArray) continue;
                result[kv.Key.Trim()] = kv.Value.Value;
            }
            return result;
        }

        internal static int GetInt(Dictionary<string, string> d, string key, int fallback)
        {
            string s;
            int v;
            return d != null && d.TryGetValue(key, out s) && int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        internal static long GetLong(Dictionary<string, string> d, string key, long fallback)
        {
            string s;
            long v;
            return d != null && d.TryGetValue(key, out s) && long.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        internal static string GetString(Dictionary<string, string> d, string key)
        {
            string s;
            return d != null && d.TryGetValue(key, out s) ? (s ?? "").Trim() : "";
        }

        /// <summary>LED mode from the status text ("Off", "Video", "Ambient", "Cam"), -1 when unknown.</summary>
        internal static int ModeFromName(string name)
        {
            switch ((name ?? "").Trim().ToLowerInvariant())
            {
                case "off": return ModeOff;
                case "video": return ModeVideo;
                case "ambient": return ModeAmbient;
                case "cam": return ModeCam;
                default: return -1;
            }
        }
    }

    internal sealed class AmbiBackApiException : Exception
    {
        public AmbiBackApiException(string message) : base(message) { }
        public AmbiBackApiException(string message, Exception inner) : base(message, inner) { }
    }
}
