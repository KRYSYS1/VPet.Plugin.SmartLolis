using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Newtonsoft.Json.Linq;

namespace VPet.Plugin.SmartLolis
{
    internal sealed class SmartLolisSpeechInput
    {
        private const int SampleRate = 16000;
        private const int MaxBytes = SampleRate * 2 * 20;
        private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(45) };
        private static readonly object ModelLock = new();
        private static Vosk.Model _model;
        private static string _modelPath;
        private static bool _voskResolverRegistered;
        private WaveIn _capture;
        private CancellationTokenSource _session;

        internal bool IsActive => _session != null;
        internal bool IsRecording => _capture != null;

        internal void Stop() => _capture?.StopRecording();

        internal void Cancel()
        {
            _session?.Cancel();
            Stop();
        }

        internal async Task<string> RecordAsync(SmartLolisSettings settings, Action processing)
        {
            if (IsActive) return "";
            string provider = settings.SttProvider;
            bool player2 = provider == "Player2";
            string endpoint = player2 ? Player2Provider.LocalBase(settings.Player2ApiUrl) + "/stt/whisper/audio/transcriptions"
                : provider == "OpenAI" ? "https://api.openai.com/v1/audio/transcriptions" : "https://api.groq.com/openai/v1/audio/transcriptions";
            string gameId = settings.Player2GameId;
            string key = (provider == "OpenAI" ? settings.OpenAiSttApiKey : settings.GroqSttApiKey)?.Trim();
            string folder = settings.VoskModelFolder;
            if (provider == "Vosk" ? !Directory.Exists(folder) : !player2 && string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException(provider == "Vosk" ? "Vosk: select an extracted model folder in STT settings." : provider + ": enter an API key in STT settings.");

            using var session = new CancellationTokenSource();
            using var pcm = new MemoryStream();
            var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var deadline = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            deadline.Tick += (_, _) => { deadline.Stop(); Stop(); };
            _session = session;
            try
            {
                using (var capture = new WaveIn { WaveFormat = new WaveFormat(SampleRate, 16, 1) })
                {
                    _capture = capture;
                    capture.DataAvailable += (_, e) => pcm.Write(e.Buffer, 0, Math.Min(e.BytesRecorded, MaxBytes - (int)pcm.Length));
                    capture.RecordingStopped += (_, e) =>
                    {
                        if (e.Exception == null) finished.TrySetResult(true);
                        else finished.TrySetException(e.Exception);
                    };
                    capture.StartRecording();
                    deadline.Start();
                    await finished.Task;
                }
                deadline.Stop();
                _capture = null;
                session.Token.ThrowIfCancellationRequested();
                if (pcm.Length == 0) return "";
                processing();
                byte[] samples = pcm.ToArray();
                string text = provider == "Vosk"
                    ? await Task.Run(() => RecognizeLocally(samples, folder, session.Token), session.Token)
                    : await RecognizeOnlineAsync(samples, provider, endpoint, player2 ? gameId : key, session.Token);
                session.Token.ThrowIfCancellationRequested();
                return text;
            }
            finally { deadline.Stop(); _capture = null; _session = null; }
        }

        private static async Task<string> RecognizeOnlineAsync(byte[] pcm, string provider, string endpoint, string credential, CancellationToken token)
        {
            using var wav = new MemoryStream();
            using (var writer = new WaveFileWriter(wav, new WaveFormat(SampleRate, 16, 1)))
                writer.Write(pcm, 0, pcm.Length);
            bool player2 = provider == "Player2";
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            if (player2) Player2Provider.Authorize(request, credential);
            else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
            var body = new MultipartFormDataContent();
            request.Content = body;
            body.Add(new StringContent(provider == "Groq" ? "whisper-large-v3-turbo" : "whisper-1"), "model");
            body.Add(new StringContent("json"), "response_format");
            var file = new ByteArrayContent(wav.ToArray());
            file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            body.Add(file, "file", "smartlolis-mic.wav");
            using var response = await (player2 ? Player2Provider.Client : Client).SendAsync(request, token);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(player2 ? Player2Provider.Error((int)response.StatusCode) : $"{provider} STT: HTTP {(int)response.StatusCode}. Check your API key and quota.");
            return JObject.Parse(await response.Content.ReadAsStringAsync(token)).Value<string>("text")?.Trim() ?? "";
        }

        private static string RecognizeLocally(byte[] pcm, string folder, CancellationToken token)
        {
            lock (ModelLock)
            {
                token.ThrowIfCancellationRequested();
                string path = Path.GetFullPath(folder);
                if (_model == null || !string.Equals(_modelPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    InitializeVosk();
                    var replacement = new Vosk.Model(path);
                    _model?.Dispose();
                    _model = replacement;
                    _modelPath = path;
                }
                using var recognizer = new Vosk.VoskRecognizer(_model, SampleRate);
                var words = new System.Collections.Generic.List<string>();
                var chunk = new byte[8000];
                void Add(string result)
                {
                    string text = JObject.Parse(result).Value<string>("text")?.Trim();
                    if (!string.IsNullOrEmpty(text)) words.Add(text);
                }
                for (int offset = 0; offset < pcm.Length; offset += chunk.Length)
                {
                    token.ThrowIfCancellationRequested();
                    int length = Math.Min(chunk.Length, pcm.Length - offset);
                    Buffer.BlockCopy(pcm, offset, chunk, 0, length);
                    if (recognizer.AcceptWaveform(chunk, length)) Add(recognizer.Result());
                }
                Add(recognizer.FinalResult());
                return string.Join(" ", words);
            }
        }

        internal static void InitializeVosk()
        {
            lock (ModelLock)
            {
                if (_voskResolverRegistered) return;
                NativeLibrary.SetDllImportResolver(typeof(Vosk.Model).Assembly, (name, assembly, _) =>
                {
                    if (name is not ("libvosk" or "libvosk.dll")) return IntPtr.Zero;
                    string folder = Path.GetDirectoryName(typeof(SmartLolisSpeechInput).Assembly.Location);
                    return NativeLibrary.Load(Path.Combine(folder, "vosk-native", "libvosk.dll"), assembly,
                        DllImportSearchPath.UseDllDirectoryForDependencies | DllImportSearchPath.SafeDirectories);
                });
                _voskResolverRegistered = true;
                Vosk.Vosk.SetLogLevel(-1);
            }
        }
    }
}
