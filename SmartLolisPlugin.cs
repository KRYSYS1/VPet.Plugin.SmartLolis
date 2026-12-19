using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using VPet_Simulator.Core;
using VPet_Simulator.Windows.Interface;

namespace VPet.Plugin.SmartLolis
{
    public class SmartLolisPlugin : MainPlugin
    {
        public static SmartLolisPlugin Instance { get; private set; }
        private static readonly Random _rng = new();
        public SmartLolisSettings PluginSettings { get; private set; }
        public SmartLolisService LlmService { get; private set; }
        public SmartLolisTtsService TtsService { get; private set; }
        public SmartLolisTalkBox TalkBoxInstance { get; private set; }
        public Task<string> GenerateNightShiftGuestLineAsync(string guest) => LlmService.GenerateNightShiftGuestLineAsync(guest);
        public Task<string> GenerateNightShiftGuestLineAsync(string guest, string language) => LlmService.GenerateNightShiftGuestLineAsync(guest, language);
        public Task<string> GenerateNightShiftReactionAsync(string context, string language) => LlmService.GenerateNightShiftGuestLineAsync(context, language, reaction: true);
        public Task<string> GenerateNightShiftOrderAsync(string catalog, string language) => LlmService.GenerateNightShiftGuestLineAsync(catalog, language, order: true);
        public Task SpeakNightShiftGuestLineAsync(string text) => TtsService?.SpeakAsync(text) ?? Task.CompletedTask;
        public Task SpeakNightShiftGuestLineAsync(string text, int seed) => TtsService?.SpeakGuestAsync(text, seed) ?? Task.CompletedTask;
        public Task SpeakNightShiftGuestLineAsync(string text, int seed, string language) => TtsService?.SpeakGuestAsync(text, seed, language) ?? Task.CompletedTask;
        public bool NightShiftAiAvailable => PluginSettings?.EnableLlm == true;
        internal SmartLolisVoiceOverlayManager VoiceOverlayManager { get; private set; }
        private Action<SayInfo> _globalSayHook;
        private double? _musicThresholdBeforeSpeech;
        private Action<Main> _pausedMusicHandler;

        private void OnTtsPlayback(bool playing)
        {
            if (playing && _musicThresholdBeforeSpeech == null)
            {
                _musicThresholdBeforeSpeech = MW.Set.MusicCatch;
                // VPet's detector reads a normalized system audio peak in [0, 1].
                MW.Set.MusicCatch = 1;
                // Suspend only the game's music callback, leaving other ticks intact.
                var field = typeof(Main).GetField("TimeHandle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (field?.GetValue(MW.Main) is Action<Main> handlers)
                {
                    _pausedMusicHandler = handlers.GetInvocationList().OfType<Action<Main>>()
                        .FirstOrDefault(handler => ReferenceEquals(handler.Target, MW) && handler.Method.Name == "Handle_Music");
                    if (_pausedMusicHandler != null) MW.Main.TimeHandle -= _pausedMusicHandler;
                }
                if (MW.Main.DisplayType?.Name == "music") MW.Main.DisplayToNomal();
            }
            else if (!playing && _musicThresholdBeforeSpeech is double previous)
            {
                if (MW.Set.MusicCatch == 1) MW.Set.MusicCatch = previous;
                if (_pausedMusicHandler != null) MW.Main.TimeHandle += _pausedMusicHandler;
                _pausedMusicHandler = null;
                _musicThresholdBeforeSpeech = null;
            }
        }

        private SmartLolisSettingsWindow _settingsWindow;
        private SmartLolisChatHistoryWindow _chatHistoryWindow;
        private SmartLolisCommandInfoWindow _commandInfoWindow;
        private SmartLolisLogWindow _logWindow;
        private Timer _initiativeTimer;
        private Timer _activityPollTimer;
        private string _lastPolledActivity = string.Empty;
        private string _currentWorkName = string.Empty;
        private string _currentWorkType = string.Empty;
        private Delegate _workStartHandler;
        private readonly object _workLock = new();

        public override string PluginName => "SmartLolis";

        public SmartLolisPlugin(IMainWindow mainwin) : base(mainwin)
        {
        }

        public override void LoadPlugin()
        {
            Instance = this;
            PluginSettings = SmartLolisSettings.Load(this);
            LlmService = new SmartLolisService(PluginSettings);
            LlmService.SetPersistPath(ExtensionValue.BaseDirectory + $"\\SmartLolisChatHistory{MW.PrefixSave}.json");
            LlmService.SetPetStatsProvider(() => MW.Core.Save);
            LlmService.SetAvailableWorksProvider(() => GetAvailableWorksDescription());
            TtsService = new SmartLolisTtsService(PluginSettings, () =>
            {
                var pet = MW.Main;
                if (!pet.IsVisible || !pet.IsLoaded || pet.ActualWidth <= 0) return 0;
                var point = pet.PointToScreen(new System.Windows.Point(pet.ActualWidth / 2, pet.ActualHeight / 2));
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X, (int)point.Y));
                return SmartLolisStereoPan.Calculate(point.X, screen.Bounds.Left, screen.Bounds.Width);
            }, OnTtsPlayback);
            SmartLolisLog.Info("SmartLolis plugin loaded.");

            TalkBoxInstance = new SmartLolisTalkBox(this);
            LlmService.SetShopCatalogProvider(() => MW.Dispatcher.Invoke(() => string.Join("\n", (MW.Foods ?? new System.Collections.Generic.List<Food>()).Where(f => f != null && f.CanUse).Select(f => f.TranslateName + " | " + f.Price))));
            MW.TalkAPI.Add(TalkBoxInstance);
            VoiceOverlayManager = new SmartLolisVoiceOverlayManager(this);
            VoiceOverlayManager.Start();
            _globalSayHook = sayInfo => _ = HandleGlobalSayAsync(sayInfo);
            MW.Main.SayProcess.Add(_globalSayHook);
            RefreshInitiativeTimer();
            StartActivityPoll();

            var menuItem = new System.Windows.Controls.MenuItem()
            {
                Header = "Smart Lolis",
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            menuItem.Click += (_, _) => Setting();
            MW.Main.ToolBar.MenuMODConfig.Items.Add(menuItem);
        }

        public override void Setting()
        {
            if (_settingsWindow != null)
            {
                try
                {
                    if (_settingsWindow.IsVisible)
                    {
                        if (_settingsWindow.WindowState == WindowState.Minimized)
                            _settingsWindow.WindowState = WindowState.Normal;
                        _settingsWindow.Activate();
                        return;
                    }
                }
                catch { }
            }
            _settingsWindow = new SmartLolisSettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }

        public void OpenCodingEditor(bool project)
        {
            if (!PluginSettings.EnableCoding)
                throw new InvalidOperationException(PluginSettings.UiLanguage switch { "ru" => "Режим программиста выключен.", "zh" => "编程模式已关闭。", _ => "Programmer mode is disabled." });
            SmartLolisVsCode.Open(project ? PluginSettings.CodingProjectFolder : null, PluginSettings.UiLanguage);
        }

        public void ShowChatHistoryWindow(string uiLanguage)
        {
            if (_chatHistoryWindow != null)
            {
                try
                {
                    if (_chatHistoryWindow.IsVisible)
                    {
                        if (_chatHistoryWindow.WindowState == WindowState.Minimized)
                            _chatHistoryWindow.WindowState = WindowState.Normal;
                        _chatHistoryWindow.Activate();
                        return;
                    }
                }
                catch { }
            }
            _chatHistoryWindow = new SmartLolisChatHistoryWindow(this, uiLanguage);
            _chatHistoryWindow.Closed += (_, _) => _chatHistoryWindow = null;
            _chatHistoryWindow.Show();
        }

        public void ShowCommandInfoWindow(string uiLanguage)
        {
            if (_commandInfoWindow != null)
            {
                try
                {
                    if (_commandInfoWindow.IsVisible)
                    {
                        if (_commandInfoWindow.WindowState == WindowState.Minimized)
                            _commandInfoWindow.WindowState = WindowState.Normal;
                        _commandInfoWindow.Activate();
                        return;
                    }
                }
                catch { }
            }
            _commandInfoWindow = new SmartLolisCommandInfoWindow(uiLanguage);
            _commandInfoWindow.Closed += (_, _) => _commandInfoWindow = null;
            _commandInfoWindow.Show();
        }

        public void ShowLogWindow()
        {
            if (_logWindow != null)
            {
                try
                {
                    if (_logWindow.IsVisible)
                    {
                        if (_logWindow.WindowState == WindowState.Minimized)
                            _logWindow.WindowState = WindowState.Normal;
                        _logWindow.Activate();
                        return;
                    }
                }
                catch { }
            }
            _logWindow = new SmartLolisLogWindow();
            _logWindow.Closed += (_, _) => _logWindow = null;
            _logWindow.Show();
        }

        public override void Save()
        {
            PluginSettings ??= new SmartLolisSettings();
            PluginSettings.Save(this);
            TalkBoxInstance?.RefreshUiFromSettings();
            VoiceOverlayManager?.RefreshUiFromSettings();
            RefreshInitiativeTimer();
            SmartLolisLog.Info("SmartLolis settings saved.");
        }

        public override void EndGame() => MW.Dispatcher.Invoke(() => TtsService?.FinishPlayback(shutdown: true));

        public void ResetSettings()
        {
            var fresh = new SmartLolisSettings();
            fresh.EnsureDefaults();
            PluginSettings.LlmProvider = fresh.LlmProvider;
            PluginSettings.LlmProviderConfigs = fresh.LlmProviderConfigs;
            PluginSettings.TtsProvider = fresh.TtsProvider;
            PluginSettings.ElevenLabsApiKey = fresh.ElevenLabsApiKey;
            PluginSettings.ElevenLabsVoiceId = fresh.ElevenLabsVoiceId;
            PluginSettings.GoogleApiKey = fresh.GoogleApiKey;
            PluginSettings.GoogleVoiceName = fresh.GoogleVoiceName;
            PluginSettings.LocalWindowsVoiceName = fresh.LocalWindowsVoiceName;
            PluginSettings.PollyAccessKey = fresh.PollyAccessKey;
            PluginSettings.PollySecretKey = fresh.PollySecretKey;
            PluginSettings.PollyRegion = fresh.PollyRegion;
            PluginSettings.PollyVoiceId = fresh.PollyVoiceId;
            PluginSettings.FishAudioApiKey = fresh.FishAudioApiKey;
            PluginSettings.FishAudioModel = fresh.FishAudioModel;
            PluginSettings.FishAudioVoiceId = fresh.FishAudioVoiceId;
            PluginSettings.FishRegionalVoices = fresh.FishRegionalVoices;
            PluginSettings.FishVoiceLanguage = fresh.FishVoiceLanguage;
            PluginSettings.ShowProviderIcons = fresh.ShowProviderIcons;
            PluginSettings.Player2GameId = fresh.Player2GameId;
            PluginSettings.Player2VoiceId = fresh.Player2VoiceId;
            PluginSettings.Player2ApiUrl = fresh.Player2ApiUrl;
            PluginSettings.OpenAiTtsApiKey = fresh.OpenAiTtsApiKey;
            PluginSettings.OpenAiTtsModel = fresh.OpenAiTtsModel;
            PluginSettings.OpenAiTtsVoice = fresh.OpenAiTtsVoice;
            PluginSettings.CustomTtsApiUrl = fresh.CustomTtsApiUrl;
            PluginSettings.CustomTtsApiKey = fresh.CustomTtsApiKey;
            PluginSettings.CustomTtsModel = fresh.CustomTtsModel;
            PluginSettings.CustomTtsVoiceId = fresh.CustomTtsVoiceId;
            PluginSettings.UiLanguage = fresh.UiLanguage;
            PluginSettings.SystemPrompt = fresh.SystemPrompt;
            PluginSettings.MaxTokens = fresh.MaxTokens;
            PluginSettings.MaxHistoryMessages = fresh.MaxHistoryMessages;
            PluginSettings.EnableLlm = fresh.EnableLlm;
            PluginSettings.EnableStreaming = fresh.EnableStreaming;
            PluginSettings.EnableTts = fresh.EnableTts;
            PluginSettings.EnableStereoPan = fresh.EnableStereoPan;
            PluginSettings.EnableNarrator = fresh.EnableNarrator;
            PluginSettings.NarratorVoiceId = fresh.NarratorVoiceId;
            PluginSettings.EnableCommandMode = fresh.EnableCommandMode;
            PluginSettings.EnableVision = fresh.EnableVision;
            PluginSettings.VisionAutoMode = fresh.VisionAutoMode;
            PluginSettings.EnableSelfManagement = fresh.EnableSelfManagement;
            PluginSettings.EnableImageGeneration = fresh.EnableImageGeneration;
            PluginSettings.EnablePcControl = fresh.EnablePcControl;
            PluginSettings.EnableCoding = fresh.EnableCoding;
            PluginSettings.CodingProjectFolder = fresh.CodingProjectFolder;
            PluginSettings.CodingActivityName = fresh.CodingActivityName;
            PluginSettings.ObserveVsCode = fresh.ObserveVsCode;
            PluginSettings.EnableCodingActivity = fresh.EnableCodingActivity;
            PluginSettings.EnableVoiceInputButton = fresh.EnableVoiceInputButton;
            PluginSettings.SttProvider = fresh.SttProvider;
            PluginSettings.OpenAiSttApiKey = fresh.OpenAiSttApiKey;
            PluginSettings.GroqSttApiKey = fresh.GroqSttApiKey;
            PluginSettings.VoskModelFolder = fresh.VoskModelFolder;
            PluginSettings.EnableAutoMemoryCompression = fresh.EnableAutoMemoryCompression;
            PluginSettings.MemoryCompressionThreshold = fresh.MemoryCompressionThreshold;
            PluginSettings.EnableInitiative = fresh.EnableInitiative;
            PluginSettings.InitiativeIntervalMinutes = fresh.InitiativeIntervalMinutes;
            PluginSettings.TtsVolume = fresh.TtsVolume;
            Save();
            SmartLolisLog.Info("SmartLolis settings reset to defaults.");
        }

        private async Task HandleGlobalSayAsync(SayInfo sayInfo)
        {
            if (sayInfo == null || sayInfo.IsGenVoice)
                return;

            string text;
            try
            {
                text = await sayInfo.GetSayText();
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to read SayInfo text for global TTS.", ex);
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
                return;

            if (!LlmService.WasLastLlmResponse(text))
            {
                LlmService.AddExternalPetSpeech(text);
            }

            if (!PluginSettings.EnableTts)
                return;

            sayInfo.IsGenVoice = true;
            try
            {
                SmartLolisLog.Info($"Global SayRnd TTS started. Text length: {text.Length}");
                await TtsService.SpeakAsync(text);
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Global SayRnd TTS failed.", ex);
            }
        }

        public void RefreshInitiativeTimer()
        {
            StopInitiativeTimer();
            if (PluginSettings.EnableInitiative && PluginSettings.InitiativeIntervalMinutes > 0)
                StartInitiativeTimer();
        }

        private void StartInitiativeTimer()
        {
            int interval = GetRandomizedInterval();
            _initiativeTimer = new Timer(OnInitiativeTick, null, TimeSpan.FromMinutes(interval), Timeout.InfiniteTimeSpan);
            SmartLolisLog.Info($"Initiative timer started. Next tick in {interval} min.");
        }

        private int GetRandomizedInterval()
        {
            int baseMinutes = PluginSettings.InitiativeIntervalMinutes;
            if (baseMinutes < 5) baseMinutes = 5;
            double variation = baseMinutes * 0.3;
            int min = Math.Max(5, (int)(baseMinutes - variation));
            int max = (int)(baseMinutes + variation);
            return _rng.Next(min, max + 1);
        }

        private void StopInitiativeTimer()
        {
            if (_initiativeTimer != null)
            {
                _initiativeTimer.Dispose();
                _initiativeTimer = null;
                SmartLolisLog.Info("Initiative timer stopped.");
            }
        }

        private void OnInitiativeTick(object state)
        {
            if (!PluginSettings.EnableLlm || !PluginSettings.EnableInitiative)
                return;

            var llmConfig = PluginSettings.GetActiveLlmConfig();
            if (PluginSettings.RequiresLlmApiKey() && string.IsNullOrWhiteSpace(llmConfig.ApiKey))
                return;

            try
            {
                var task = Task.Run(async () =>
                {
                    string message = await LlmService.GenerateInitiativeMessageAsync();
                    if (string.IsNullOrWhiteSpace(message))
                        return;

                    SmartLolisLog.Info($"Initiative message generated: {message}");

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        TalkBoxInstance?.DisplayInitiativeMessage(message);
                    });
                });
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Initiative message generation failed.", ex);
            }

            try
            {
                int nextInterval = GetRandomizedInterval();
                _initiativeTimer?.Change(TimeSpan.FromMinutes(nextInterval), Timeout.InfiniteTimeSpan);
                SmartLolisLog.Info($"Initiative timer rescheduled. Next tick in {nextInterval} min.");
            }
            catch (ObjectDisposedException) { }
        }

        private void StartActivityPoll()
        {
            _activityPollTimer = new Timer(OnActivityPollTick, null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
            SmartLolisLog.Info("Activity poll timer started.");
            SubscribeWorkStart();
        }

        private void SubscribeWorkStart()
        {
            try
            {
                var field = MW.Main.GetType().GetField("Event_WorkStart", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field == null) { SmartLolisLog.Info("Event_WorkStart field not found."); return; }

                var eventType = field.FieldType;
                SmartLolisLog.Info($"Event_WorkStart type: {eventType.FullName}");

                var handlerType = typeof(Action<GraphHelper.Work>);
                var handler = (Action<GraphHelper.Work>)OnWorkStarted;

                _workStartHandler = handler;
                var existing = (Delegate)field.GetValue(MW.Main);
                field.SetValue(MW.Main, Delegate.Combine(existing, handler));

                SmartLolisLog.Info("Subscribed to Event_WorkStart.");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("SubscribeWorkStart failed.", ex);
            }
        }

        private void OnWorkStarted(GraphHelper.Work work)
        {
            TalkBoxInstance?.CodingActivityChanged();
            try
            {
                if (work != null)
                {
                    string workName = work.NameTrans ?? work.Name ?? "";
                    string workType = work.Type == GraphHelper.Work.WorkType.Study ? "Study"
                                    : work.Type == GraphHelper.Work.WorkType.Work ? "Work"
                                    : work.Type == GraphHelper.Work.WorkType.Play ? "Play"
                                    : "Activity";
                    string activity = $"{workType}: {workName}";
                    lock (_workLock)
                    {
                        _currentWorkName = workName;
                        _currentWorkType = workType;
                        _lastPolledActivity = activity;
                    }
                    LlmService.SetCurrentActivity(activity);
                    SmartLolisLog.Info($"Work started event: {activity}");
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("OnWorkStarted failed.", ex);
            }
        }

        private void OnActivityPollTick(object state)
        {
            try
            {
                string currentActivity = string.Empty;

                bool isWorking = false;

                MW.Dispatcher.Invoke(() =>
                {
                    isWorking = MW.Main.State == Main.WorkingState.Work;
                    ObserveEditorTick();
                });

                if (isWorking)
                {
                    lock (_workLock)
                    {
                        if (!string.IsNullOrEmpty(_currentWorkName))
                            currentActivity = $"{_currentWorkType}: {_currentWorkName}";
                        else
                            currentActivity = "Working";
                    }
                }
                else
                {
                    var workState = MW.Main.State;
                    if (workState == Main.WorkingState.Sleep)
                        currentActivity = "Sleeping";

                    lock (_workLock)
                    {
                        _currentWorkName = string.Empty;
                        _currentWorkType = string.Empty;
                    }
                }

                bool changed;
                lock (_workLock)
                {
                    changed = currentActivity != _lastPolledActivity;
                    if (changed)
                        _lastPolledActivity = currentActivity;
                }

                if (changed)
                {
                    if (string.IsNullOrEmpty(currentActivity))
                    {
                        LlmService.ClearCurrentActivity();
                        TalkBoxInstance?.ClearLlmStartedActivity();
                    }
                    else
                        LlmService.SetCurrentActivity(currentActivity);
                    SmartLolisLog.Info($"Activity poll detected change: {(string.IsNullOrEmpty(currentActivity) ? "(idle)" : currentActivity)}");
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Activity poll failed.", ex);
            }
        }

        private long _editorActiveSince;
        private long _lastEditorCommentAttempt;
        private int _observedEditorProcess;
        private bool _editorCommentPending;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LastInputInfo info);

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo { public uint Size, Time; }

        private bool CanObserveEditor() => PluginSettings.EnableLlm && PluginSettings.EnableCoding && PluginSettings.ObserveVsCode
            && MW.Main.IsVisible && MW.Main.State == Main.WorkingState.Nomal && TalkBoxInstance?.CanShowEditorComment == true;

        private static int ActiveEditorProcess()
        {
            var input = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
            if (!GetLastInputInfo(ref input) || unchecked((uint)Environment.TickCount - input.Time) > 60000) return 0;
            if (GetWindowThreadProcessId(GetForegroundWindow(), out int pid) == 0 || pid <= 0) return 0;
            try
            {
                using var process = System.Diagnostics.Process.GetProcessById(pid);
                return process.ProcessName is "Code" or "Code - Insiders" ? pid : 0;
            }
            catch (ArgumentException) { return 0; }
            catch (InvalidOperationException) { return 0; }
            catch (System.ComponentModel.Win32Exception) { return 0; }
        }

        private void ObserveEditorTick()
        {
            int editor = CanObserveEditor() ? ActiveEditorProcess() : 0;
            long now = Environment.TickCount64;
            if (editor != _observedEditorProcess)
            {
                _observedEditorProcess = editor;
                _editorActiveSince = now;
            }
            if (editor == 0 || _editorCommentPending || now - _editorActiveSince < 90000 ||
                (_lastEditorCommentAttempt != 0 && now - _lastEditorCommentAttempt < 900000)) return;
            if (PluginSettings.RequiresLlmApiKey() && string.IsNullOrWhiteSpace(PluginSettings.GetActiveLlmConfig().ApiKey)) return;

            _lastEditorCommentAttempt = now;
            _editorCommentPending = true;
            long editorSessionStarted = _editorActiveSince;
            _ = CommentAsync();
            async Task CommentAsync()
            {
                try
                {
                    string text = await LlmService.GenerateEditorCommentAsync();
                    if (!string.IsNullOrWhiteSpace(text) && CanObserveEditor() && ActiveEditorProcess() == editor &&
                        _editorActiveSince == editorSessionStarted)
                        MW.Main.Say(text);
                }
                catch (Exception ex) { SmartLolisLog.Error("VS Code activity comment failed.", ex); }
                finally { _editorCommentPending = false; }
            }
        }

        private string GetAvailableWorksDescription()
        {
            try
            {
                var works = MW.Core.Graph.GraphConfig.Works;
                if (works == null || works.Count == 0)
                    return "";

                var sb = new System.Text.StringBuilder();
                foreach (var w in works)
                {
                    string typeLabel = w.Type switch
                    {
                        GraphHelper.Work.WorkType.Study => "study",
                        GraphHelper.Work.WorkType.Work => "work",
                        GraphHelper.Work.WorkType.Play => "play",
                        _ => "activity"
                    };
                    sb.AppendLine($"- {w.NameTrans} ({typeLabel}, internal: {w.Name})");
                }
                return sb.ToString().TrimEnd();
            }
            catch
            {
                return "";
            }
        }
    }
}
