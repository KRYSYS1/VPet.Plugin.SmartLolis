using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VPet.Plugin.SmartLolis
{
    internal static class Player2Provider
    {
        internal const string BaseUrl = "http://127.0.0.1:4315/v1";
        internal static string LocalBase(string value)
        {
            if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != "http" ||
                !(uri.Host == "127.0.0.1" || uri.Host == "localhost" || uri.Host == "[::1]" || uri.Host == "::1") || uri.Port != 4315 ||
                uri.AbsolutePath.TrimEnd('/') != "/v1" || !string.IsNullOrEmpty(uri.UserInfo + uri.Query + uri.Fragment))
                throw new InvalidOperationException("Player2 URL must be http://localhost:4315/v1 (or 127.0.0.1 / [::1]).");
            return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        }
        internal static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(60) };
        internal static bool IsRequest(HttpRequestMessage request) => request.Headers.Contains("player2-game-key");
        internal static void Authorize(HttpRequestMessage request, string gameId)
        {
            if (!Guid.TryParse(gameId?.Trim(), out var id) || id == Guid.Empty)
                throw new InvalidOperationException("Player2: enter your own public Game Client ID from player2.game/profile/developer (not an API key).");
            request.Headers.Remove("Authorization");
            request.Headers.Add("player2-game-key", id.ToString());
        }
        internal static HttpRequestMessage Chat(IReadOnlyList<ConversationMessage> messages, string prompt, int tokens, string gameId, string apiUrl = BaseUrl)
        {
            using var generic = new OpenAiCompatibleProvider().BuildRequest(BaseUrl, messages, prompt, "", tokens, false, "");
            var body = JObject.Parse(generic.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            body.Remove("model"); body.Remove("stream");
            var request = new HttpRequestMessage(HttpMethod.Post, LocalBase(apiUrl) + "/chat/completions");
            try
            {
                Authorize(request, gameId);
                request.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
                return request;
            }
            catch { request.Dispose(); throw; }
        }
        internal static string Error(int status) => status switch
        {
            401 => "Player2: sign in to the Player2 application.",
            403 => "Player2: check the Game Client ID and authorize this game in Player2.",
            402 => "Player2: insufficient credits or unavailable model.",
            429 => "Player2: rate limit reached. Try again later.",
            _ => "Player2 request failed (HTTP " + status + "). Check the running Player2 app."
        };

        internal static byte[] DecodeAudio(string data)
        {
            if (string.IsNullOrWhiteSpace(data) || data.Length > 48 * 1024 * 1024) throw new InvalidOperationException("Player2 returned invalid or oversized audio.");
            if (data.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                int comma = data.IndexOf(',');
                if (comma < 0 || !(data.Substring(0, comma).StartsWith("data:audio/", StringComparison.OrdinalIgnoreCase) || data.Substring(0, comma).Equals("data:application/octet-stream;base64", StringComparison.OrdinalIgnoreCase)) || !data.Substring(0, comma).EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Player2 returned an invalid audio data URI.");
                data = data.Substring(comma + 1);
            }
            data = System.Text.RegularExpressions.Regex.Replace(data, @"\s+", "").Replace('-', '+').Replace('_', '/');
            if (data.Length % 4 == 1) throw new InvalidOperationException("Player2 returned invalid audio base64.");
            var bytes = Convert.FromBase64String(data.PadRight((data.Length + 3) / 4 * 4, '='));
            if (bytes.Length == 0 || bytes.Length > 32 * 1024 * 1024) throw new InvalidOperationException("Player2 returned empty or oversized audio.");
            return bytes;
        }
    }
}
