using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Newtonsoft.Json;

namespace VPet.Plugin.SmartLolis
{
    public class SmartLolisTtsService
    {
        private readonly SmartLolisSettings _settings;
        private readonly HttpClient _httpClient;
        private readonly MediaPlayer _mediaPlayer = new();
        private readonly Func<double> _getStereoPan;
        private System.Windows.Threading.DispatcherTimer _panTimer;
        private string _playingFile;
        private readonly Action<bool> _onPlayback;
        private int _localPlaybackCount;
        private readonly object _guestVoiceLock = new();
        private readonly Dictionary<string, Task<string[]>> _guestFishVoices = new();

        public SmartLolisTtsService(SmartLolisSettings settings, Func<double> getStereoPan = null, Action<bool> onPlayback = null)
        {
            _settings = settings;
            _getStereoPan = getStereoPan;
            _onPlayback = onPlayback;
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
            _mediaPlayer.MediaEnded += (_, _) => FinishPlayback();
            if (Application.Current != null) Application.Current.Exit += (_, _) => FinishPlayback(shutdown: true);
            _mediaPlayer.MediaFailed += (_, e) =>
            {
                SmartLolisLog.Error("TTS media playback failed.", e.ErrorException);
                FinishPlayback();
            };
        }

        public async Task SpeakAsync(string text)
        {
            if (!_settings.EnableTts || string.IsNullOrWhiteSpace(text))
            {
                SmartLolisLog.Info("TTS skipped because speech is disabled or text is empty.");
                return;
            }

            if (!_settings.EnableNarrator)
            {
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\*+[^*\r\n]+\*+", " ").Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    SmartLolisLog.Info("TTS skipped because the text contains only narration.");
                    return;
                }
                await SpeakSegmentAsync(text, false);
                return;
            }

            foreach (var (segment, narrator) in SplitNarratorSegments(text))
            {
                if (string.IsNullOrWhiteSpace(segment))
                    continue;
                await SpeakSegmentAsync(segment.Trim(), narrator);
            }
        }

        public async Task TestPetVoiceAsync(string text)
        {
            if (!_settings.EnableTts || string.IsNullOrWhiteSpace(text)) return;
            await SpeakSegmentAsync(text, false);
        }

        internal Task SpeakGuestAsync(string text, int seed, string language = "ru")
        {
            if (!_settings.EnableTts || string.IsNullOrWhiteSpace(text)) return Task.CompletedTask;
            string[] voices = (_settings.TtsProvider ?? "").ToLowerInvariant() switch
            {
                "fish audio" => new[] { "a3b3f0a9c49340bd8fa722d83c81cb08", "5ac6fb7171ba419190700620738209d8", "6717a74323274cb296ea9a0da654c977", "b347db033a6549378b48d00acb0d06cd", "b545c585f631496c914815291da4e893" },
                "openai" => new[] { "nova", "shimmer", "coral" },
                "google" => language switch { "zh" => new[] { "cmn-CN-Standard-A", "cmn-CN-Standard-D" }, "en" => new[] { "en-US-Standard-C", "en-US-Standard-E", "en-US-Standard-F" }, _ => new[] { "ru-RU-Standard-A", "ru-RU-Standard-C", "ru-RU-Standard-E" } },
                "polly" => language switch { "zh" => new[] { "Zhiyu" }, "en" => new[] { "Joanna", "Kendra", "Ivy" }, _ => new[] { "Tatyana" } },
                _ => Array.Empty<string>()
            };
            return SpeakGuestWithCatalogAsync(text, seed, language, voices);
        }

        private async Task SpeakGuestWithCatalogAsync(string text, int seed, string language, string[] fallback)
        {
            string[] voices = fallback;
            if (string.Equals(_settings.TtsProvider, "Fish Audio", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Task<string[]> catalog;
                    lock (_guestVoiceLock)
                    {
                        if (!_guestFishVoices.TryGetValue(language, out catalog))
                            _guestFishVoices[language] = catalog = LoadGuestFishVoicesAsync(language, fallback);
                    }
                    voices = await catalog;
                }
                catch { voices = fallback; }
            }
            string voice = voices.Length == 0 ? null : voices[(int)((uint)seed % voices.Length)];
            if (string.Equals(_settings.TtsProvider, "Fish Audio", StringComparison.OrdinalIgnoreCase))
            {
                if (!Guid.TryParse(voice, out var id) || IsBlockedFishVoice(voice)) voice = SafeFishVoice;
                else voice = id.ToString("N");
                SmartLolisLog.Info($"Night Shift guest Fish Audio reference_id: {voice}");
                await SpeakWithFishAudioAsync(text, voice);
                return;
            }
            await SpeakSegmentAsync(text, false, voice);
        }

        private async Task<string[]> LoadGuestFishVoicesAsync(string language, string[] fallback)
        {
            if (string.IsNullOrWhiteSpace(_settings.FishAudioApiKey)) return fallback;
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            string key = _settings.FishAudioApiKey.Trim();
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            try
            {
                for (int page = 1; page <= 3 && ids.Count < 24; page++)
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.fish.audio/model?self=false&page_size=100&sort_by=task_count&page_number=" + page + "&language=" + Uri.EscapeDataString(language));
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                    using var response = await GuestVoiceCatalogClient.SendAsync(request, budget.Token);
                    if (!response.IsSuccessStatusCode) break;
                    var root = Newtonsoft.Json.Linq.JObject.Parse(await response.Content.ReadAsStringAsync(budget.Token));
                    var values = (root["items"] ?? root["data"]) as Newtonsoft.Json.Linq.JArray;
                    if (values == null || values.Count == 0) break;
                    foreach (var voice in values.OfType<Newtonsoft.Json.Linq.JObject>())
                    {
                        string id = (string)(voice["_id"] ?? voice["id"]);
                        if (!Guid.TryParse(id, out _) || IsBlockedFishVoice(id) || voice.Value<bool?>("dmca_taken_down") == true ||
                            !string.IsNullOrEmpty(voice.Value<string>("takedown_category")) || voice.Value<string>("state") is not (null or "trained") ||
                            voice.Value<string>("type") is not (null or "tts")) continue;
                        string description = voice.Value<string>("description") + " " + voice.Value<string>("title");
                        if (string.Equals(voice.Value<string>("gender"), "female", StringComparison.OrdinalIgnoreCase) ||
                            System.Text.RegularExpressions.Regex.IsMatch(description, @"\b(female|woman|girl)\b|женск|女性|女声", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) ids.Add(id);
                    }
                    if (!SmartLolisFishCatalog.HasMore(root, page, values.Count)) break;
                }
            }
            catch (Exception ex) { SmartLolisLog.Info("Night Shift voice catalog unavailable: " + ex.GetType().Name); }
            var voices = ids.Concat(fallback).Where(id => !IsBlockedFishVoice(id)).Distinct(StringComparer.OrdinalIgnoreCase).Take(24).ToArray();
            Random.Shared.Shuffle(voices.AsSpan());
            return voices;
        }

        private static readonly HttpClient GuestVoiceCatalogClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { MaxResponseContentBufferSize = 4 * 1024 * 1024 };

        private async Task SpeakSegmentAsync(string text, bool narrator, string voiceOverride = null)
        {
            string provider = (_settings.TtsProvider ?? "ElevenLabs").Trim();

            if (narrator)
            {
                voiceOverride = _settings.NarratorVoiceId?.Trim();
                if (string.IsNullOrWhiteSpace(voiceOverride))
                {
                    SmartLolisLog.Info("Narrator segment skipped because the narrator voice is not configured.");
                    return;
                }
                SmartLolisLog.Info($"Speaking narrator segment with voice '{voiceOverride}'. Text length: {text.Length}");
            }

            switch (provider.ToLowerInvariant())
            {
                case "player2":
                    await SpeakWithPlayer2Async(text, voiceOverride);
                    break;
                case "local windows":
                    await SpeakWithLocalWindowsAsync(text, voiceOverride);
                    break;
                case "google":
                    await SpeakWithGoogleAsync(text, voiceOverride);
                    break;
                case "polly":
                    await SpeakWithPollyAsync(text, voiceOverride);
                    break;
                case "fish audio":
                    await SpeakWithFishAudioAsync(text, voiceOverride);
                    break;
                case "openai":
                    await SpeakWithOpenAiTtsAsync(text, voiceOverride);
                    break;
                case "custom":
                    await SpeakWithCustomAsync(text, voiceOverride);
                    break;
                default:
                    await SpeakWithElevenLabsAsync(text, voiceOverride);
                    break;
            }
        }

        private static System.Collections.Generic.IEnumerable<(string Text, bool IsNarrator)> SplitNarratorSegments(string text)
        {
            var result = new List<(string, bool)>();
            var regex = new System.Text.RegularExpressions.Regex(@"\*+([^*\r\n]+)\*+");
            int lastIndex = 0;

            foreach (System.Text.RegularExpressions.Match match in regex.Matches(text))
            {
                if (match.Index > lastIndex)
                    result.Add((text.Substring(lastIndex, match.Index - lastIndex), false));
                result.Add((match.Groups[1].Value, true));
                lastIndex = match.Index + match.Length;
            }

            if (lastIndex < text.Length)
                result.Add((text.Substring(lastIndex), false));

            return result;
        }

        private async Task SpeakWithPlayer2Async(string text, string voiceOverride)
        {
            var body = new Dictionary<string, object> { ["text"] = text, ["play_in_app"] = false, ["speed"] = 1.0, ["audio_format"] = "mp3" };
            string voice = voiceOverride ?? _settings.Player2VoiceId;
            if (!string.IsNullOrWhiteSpace(voice)) body["voice_ids"] = new[] { voice.Trim() };
            using var request = new HttpRequestMessage(HttpMethod.Post, Player2Provider.LocalBase(_settings.Player2ApiUrl) + "/tts/speak");
            Player2Provider.Authorize(request, _settings.Player2GameId);
            request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            using var response = await Player2Provider.Client.SendAsync(request);
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException(Player2Provider.Error((int)response.StatusCode));
            var json = Newtonsoft.Json.Linq.JObject.Parse(await response.Content.ReadAsStringAsync());
            string data = json.Value<string>("data");
            await PlayAudioAsync(Player2Provider.DecodeAudio(data), "mp3");
        }

        private async Task SpeakWithLocalWindowsAsync(string text, string voiceOverride = null)
        {
            try
            {
                string voice = !string.IsNullOrWhiteSpace(voiceOverride)
                    ? voiceOverride
                    : _settings.LocalWindowsVoiceName?.Trim();
                SmartLolisLog.Info($"Sending Local Windows TTS request. Voice: {(string.IsNullOrWhiteSpace(voice) ? "(default)" : voice)} | Text length: {text.Length}");

                var dispatcher = Application.Current.Dispatcher;
                await dispatcher.InvokeAsync(() =>
                {
                    _localPlaybackCount++;
                    _onPlayback?.Invoke(true);
                });
                try { await RunLocalWindowsSpeechAsync(text, voice); }
                finally
                {
                    await dispatcher.InvokeAsync(() =>
                    {
                        if (--_localPlaybackCount == 0 && _playingFile == null) _onPlayback?.Invoke(false);
                    });
                }
                SmartLolisLog.Info("Local Windows TTS playback finished.");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Local Windows TTS playback failed.", ex);
                throw;
            }
        }

        private Task RunLocalWindowsSpeechAsync(string text)
        {
            return RunLocalWindowsSpeechAsync(text, null);
        }

        private Task RunLocalWindowsSpeechAsync(string text, string voiceName)
        {
            var tcs = new TaskCompletionSource<object>();
            var thread = new Thread(() =>
            {
                try
                {
                    Type voiceType = Type.GetTypeFromProgID("SAPI.SpVoice");
                    if (voiceType == null)
                        throw new InvalidOperationException("Windows SAPI voice is not available on this system.");

                    dynamic voice = Activator.CreateInstance(voiceType);
                    if (!string.IsNullOrWhiteSpace(voiceName))
                    {
                        bool matched = false;
                        dynamic voices = voice.GetVoices();
                        int count = voices.Count;
                        for (int i = 0; i < count; i++)
                        {
                            dynamic candidate = voices.Item(i);
                            string description = candidate.GetDescription() as string ?? string.Empty;
                            string id = candidate.Id as string ?? string.Empty;
                            if (string.Equals(description, voiceName, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(id, voiceName, StringComparison.OrdinalIgnoreCase))
                            {
                                voice.Voice = candidate;
                                matched = true;
                                break;
                            }
                        }

                        if (!matched)
                            SmartLolisLog.Error($"Windows local TTS voice not found: {voiceName}");
                    }

                    voice.Volume = Math.Clamp(_settings.TtsVolume, 0, 100);
                    voice.Rate = 0;
                    voice.Speak(text, 0);
                    tcs.SetResult(null);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });

            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return tcs.Task;
        }

        private async Task SpeakWithElevenLabsAsync(string text, string voiceOverride = null)
        {
            string voiceId = string.IsNullOrWhiteSpace(voiceOverride)
                ? _settings.ElevenLabsVoiceId
                : voiceOverride;

            if (string.IsNullOrWhiteSpace(_settings.ElevenLabsApiKey) || string.IsNullOrWhiteSpace(voiceId))
            {
                SmartLolisLog.Error("TTS skipped because ElevenLabs API key or Voice ID is empty.");
                return;
            }

            try
            {
                string url = $"https://api.elevenlabs.io/v1/text-to-speech/{voiceId}";
                var body = new
                {
                    text,
                    model_id = "eleven_multilingual_v2",
                    voice_settings = new
                    {
                        stability = 0.45,
                        similarity_boost = 0.75
                    }
                };

                SmartLolisLog.Info($"Sending ElevenLabs TTS request. Voice ID: {voiceId}");

                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("xi-api-key", _settings.ElevenLabsApiKey);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    SmartLolisLog.Error($"ElevenLabs returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
                    return;
                }

                byte[] audioBytes = await response.Content.ReadAsByteArrayAsync();
                await PlayAudioAsync(audioBytes, "mp3");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("ElevenLabs playback failed.", ex);
                throw;
            }
        }

        private async Task SpeakWithGoogleAsync(string text, string voiceOverride = null)
        {
            if (string.IsNullOrWhiteSpace(_settings.GoogleApiKey))
            {
                SmartLolisLog.Error("TTS skipped because Google API key is empty.");
                return;
            }

            string voiceName = !string.IsNullOrWhiteSpace(voiceOverride)
                ? voiceOverride.Trim()
                : string.IsNullOrWhiteSpace(_settings.GoogleVoiceName)
                    ? "ru-RU-Standard-A"
                    : _settings.GoogleVoiceName.Trim();

            string languageCode = GetGoogleLanguageCode(voiceName);

            try
            {
                string url = $"https://texttospeech.googleapis.com/v1/text:synthesize?key={Uri.EscapeDataString(_settings.GoogleApiKey)}";
                var body = new
                {
                    input = new { text },
                    voice = new
                    {
                        languageCode,
                        name = voiceName
                    },
                    audioConfig = new
                    {
                        audioEncoding = "MP3"
                    }
                };

                SmartLolisLog.Info($"Sending Google TTS request. Voice: {voiceName}");

                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                string responseBody = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    SmartLolisLog.Error($"Google TTS returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{responseBody}");
                    return;
                }

                var googleResponse = JsonConvert.DeserializeObject<GoogleTtsResponse>(responseBody);
                if (string.IsNullOrWhiteSpace(googleResponse?.AudioContent))
                {
                    SmartLolisLog.Error("Google TTS returned an empty audio payload.");
                    return;
                }

                byte[] audioBytes = Convert.FromBase64String(googleResponse.AudioContent);
                await PlayAudioAsync(audioBytes, "mp3");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Google TTS playback failed.", ex);
                throw;
            }
        }

        private async Task SpeakWithPollyAsync(string text, string voiceOverride = null)
        {
            string voiceId = string.IsNullOrWhiteSpace(voiceOverride)
                ? _settings.PollyVoiceId
                : voiceOverride;

            if (string.IsNullOrWhiteSpace(_settings.PollyAccessKey) ||
                string.IsNullOrWhiteSpace(_settings.PollySecretKey) ||
                string.IsNullOrWhiteSpace(_settings.PollyRegion) ||
                string.IsNullOrWhiteSpace(voiceId))
            {
                SmartLolisLog.Error("TTS skipped because Amazon Polly credentials, region, or voice id is empty.");
                return;
            }

            try
            {
                string region = _settings.PollyRegion.Trim();
                string host = $"polly.{region}.amazonaws.com";
                string url = $"https://{host}/v1/speech";
                string amzDate = DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ");
                string dateStamp = DateTime.UtcNow.ToString("yyyyMMdd");
                string payload = JsonConvert.SerializeObject(new
                {
                    OutputFormat = "mp3",
                    Text = text,
                    VoiceId = voiceId.Trim(),
                    TextType = "text"
                });

                string payloadHash = ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
                string canonicalHeaders =
                    $"content-type:application/json\n" +
                    $"host:{host}\n" +
                    $"x-amz-content-sha256:{payloadHash}\n" +
                    $"x-amz-date:{amzDate}\n";
                const string signedHeaders = "content-type;host;x-amz-content-sha256;x-amz-date";
                string canonicalRequest = $"POST\n/v1/speech\n\n{canonicalHeaders}\n{signedHeaders}\n{payloadHash}";
                string credentialScope = $"{dateStamp}/{region}/polly/aws4_request";
                string stringToSign =
                    $"AWS4-HMAC-SHA256\n{amzDate}\n{credentialScope}\n{ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest)))}";

                byte[] signingKey = GetSignatureKey(_settings.PollySecretKey.Trim(), dateStamp, region, "polly");
                string signature = ToHexString(HmacSha256(signingKey, stringToSign));
                string authorizationHeader =
                    $"AWS4-HMAC-SHA256 Credential={_settings.PollyAccessKey.Trim()}/{credentialScope}, SignedHeaders={signedHeaders}, Signature={signature}";

                SmartLolisLog.Info($"Sending Amazon Polly TTS request. Voice ID: {voiceId}");

                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);
                request.Headers.TryAddWithoutValidation("X-Amz-Date", amzDate);
                request.Headers.TryAddWithoutValidation("X-Amz-Content-Sha256", payloadHash);
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    SmartLolisLog.Error($"Amazon Polly returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
                    return;
                }

                byte[] audioBytes = await response.Content.ReadAsByteArrayAsync();
                await PlayAudioAsync(audioBytes, "mp3");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Amazon Polly playback failed.", ex);
                throw;
            }
        }

        private const string SafeFishVoice = "a3b3f0a9c49340bd8fa722d83c81cb08";
        private static bool IsBlockedFishVoice(string id) => Guid.TryParse(id, out var parsed) &&
            parsed == new Guid("aa615eaff73f417e91cfbb4ea0e42df8");

        private async Task SpeakWithFishAudioAsync(string text, string voiceOverride = null)
        {
            if (string.IsNullOrWhiteSpace(_settings.FishAudioApiKey))
            {
                SmartLolisLog.Error("TTS skipped because Fish Audio API key is empty.");
                return;
            }

            try
            {
                var body = new Dictionary<string, object>
                {
                    ["text"] = text,
                    ["format"] = "mp3"
                };
                string voiceId = !string.IsNullOrWhiteSpace(voiceOverride)
                    ? voiceOverride.Trim()
                    : _settings.FishAudioVoiceId?.Trim();
                if (IsBlockedFishVoice(voiceId))
                {
                    SmartLolisLog.Info("Blocked Fish Audio voice replaced with a preset.");
                    voiceId = SafeFishVoice;
                }
                if (!string.IsNullOrWhiteSpace(voiceId))
                    body["reference_id"] = voiceId;

                SmartLolisLog.Info($"Sending Fish Audio TTS request. Voice: {(string.IsNullOrWhiteSpace(voiceId) ? "(default)" : voiceId)}");

                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.fish.audio/v1/tts");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.FishAudioApiKey.Trim());
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));
                string model = _settings.FishAudioModel?.Trim();
                if (!string.IsNullOrWhiteSpace(model))
                    request.Headers.TryAddWithoutValidation("model", model);
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    SmartLolisLog.Error($"Fish Audio returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
                    return;
                }

                byte[] audioBytes = await response.Content.ReadAsByteArrayAsync();
                await PlayAudioAsync(audioBytes, "mp3");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Fish Audio playback failed.", ex);
                throw;
            }
        }

        private async Task SpeakWithOpenAiTtsAsync(string text, string voiceOverride = null)
        {
            if (string.IsNullOrWhiteSpace(_settings.OpenAiTtsApiKey))
            {
                SmartLolisLog.Error("TTS skipped because OpenAI TTS API key is empty.");
                return;
            }

            string model = string.IsNullOrWhiteSpace(_settings.OpenAiTtsModel)
                ? "tts-1"
                : _settings.OpenAiTtsModel.Trim();
            string voice = !string.IsNullOrWhiteSpace(voiceOverride)
                ? voiceOverride.Trim()
                : string.IsNullOrWhiteSpace(_settings.OpenAiTtsVoice)
                    ? "alloy"
                    : _settings.OpenAiTtsVoice.Trim();

            try
            {
                var body = new
                {
                    model,
                    input = text,
                    voice,
                    response_format = "mp3"
                };

                SmartLolisLog.Info($"Sending OpenAI TTS request. Model: {model} | Voice: {voice}");

                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/audio/speech");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.OpenAiTtsApiKey.Trim());
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    SmartLolisLog.Error($"OpenAI TTS returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
                    return;
                }

                byte[] audioBytes = await response.Content.ReadAsByteArrayAsync();
                await PlayAudioAsync(audioBytes, "mp3");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("OpenAI TTS playback failed.", ex);
                throw;
            }
        }

        private async Task SpeakWithCustomAsync(string text, string voiceOverride = null)
        {
            string url = _settings.CustomTtsApiUrl?.Trim();
            if (string.IsNullOrWhiteSpace(url))
            {
                SmartLolisLog.Error("TTS skipped because Custom TTS API URL is empty.");
                return;
            }

            try
            {
                var body = new Dictionary<string, object>
                {
                    ["input"] = text,
                    ["response_format"] = "mp3"
                };
                string model = _settings.CustomTtsModel?.Trim();
                if (!string.IsNullOrWhiteSpace(model))
                    body["model"] = model;
                string voice = !string.IsNullOrWhiteSpace(voiceOverride)
                    ? voiceOverride.Trim()
                    : _settings.CustomTtsVoiceId?.Trim();
                if (!string.IsNullOrWhiteSpace(voice))
                    body["voice"] = voice;

                SmartLolisLog.Info($"Sending Custom TTS request. URL: {url} | Model: {(string.IsNullOrWhiteSpace(model) ? "(omitted)" : model)} | Voice: {(string.IsNullOrWhiteSpace(voice) ? "(omitted)" : voice)}");

                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                string apiKey = _settings.CustomTtsApiKey?.Trim();
                if (!string.IsNullOrEmpty(apiKey))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    SmartLolisLog.Error($"Custom TTS returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
                    return;
                }

                byte[] audioBytes = await response.Content.ReadAsByteArrayAsync();
                await PlayAudioAsync(audioBytes, "mp3");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Custom TTS playback failed.", ex);
                throw;
            }
        }

        private async Task PlayAudioAsync(byte[] audioBytes, string extension)
        {
            string tempFile = Path.Combine(Path.GetTempPath(), $"smartlolis-{Guid.NewGuid():N}.{extension}");
            await File.WriteAllBytesAsync(tempFile, audioBytes);

            SmartLolisLog.Info($"TTS audio saved to temp file: {tempFile}");

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                FinishPlayback();
                _playingFile = tempFile;
                _mediaPlayer.Volume = Math.Clamp(_settings.TtsVolume, 0, 100) / 100.0;
                UpdatePan(false);
                try
                {
                    _mediaPlayer.Open(new Uri(tempFile));
                    _onPlayback?.Invoke(true);
                    _mediaPlayer.Play();
                }
                catch { FinishPlayback(); throw; }
                _panTimer ??= new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(80),
                    System.Windows.Threading.DispatcherPriority.Background, (_, _) => UpdatePan(true), Application.Current.Dispatcher);
                _panTimer.Start();
            });

            SmartLolisLog.Info("MediaPlayer started playback.");
        }

        private void UpdatePan(bool smooth)
        {
            double target = 0;
            if (_settings.EnableStereoPan)
            {
                try { target = _getStereoPan?.Invoke() ?? 0; }
                catch { target = 0; }
            }
            if (!double.IsFinite(target)) target = 0;
            target = Math.Clamp(target, -0.85, 0.85);
            _mediaPlayer.Balance = smooth && _settings.EnableStereoPan
                ? _mediaPlayer.Balance + (target - _mediaPlayer.Balance) * 0.35 : target;
        }

        internal void FinishPlayback(bool shutdown = false)
        {
            _panTimer?.Stop();
            _mediaPlayer.Stop();
            _mediaPlayer.Close();
            if (shutdown || _localPlaybackCount == 0) _onPlayback?.Invoke(false);
            string file = _playingFile;
            _playingFile = null;
            if (file != null)
            {
                try { File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string GetGoogleLanguageCode(string voiceName)
        {
            string[] parts = voiceName.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{parts[0]}-{parts[1]}";

            return "en-US";
        }

        private static byte[] HmacSha256(byte[] key, string data)
        {
            using var hmac = new HMACSHA256(key);
            return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        }

        private static byte[] GetSignatureKey(string key, string dateStamp, string regionName, string serviceName)
        {
            byte[] kDate = HmacSha256(Encoding.UTF8.GetBytes("AWS4" + key), dateStamp);
            byte[] kRegion = HmacSha256(kDate, regionName);
            byte[] kService = HmacSha256(kRegion, serviceName);
            return HmacSha256(kService, "aws4_request");
        }

        private static string ToHexString(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        private sealed class GoogleTtsResponse
        {
            [JsonProperty("audioContent")]
            public string AudioContent { get; set; }
        }
    }
}
