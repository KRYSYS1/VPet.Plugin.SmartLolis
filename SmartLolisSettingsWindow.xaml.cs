using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Threading.Tasks;
using System.Windows.Media;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Windows.Input;

namespace VPet.Plugin.SmartLolis
{
    public partial class SmartLolisSettingsWindow : Window
    {
        private readonly SmartLolisPlugin _plugin;
        private string _currentUiLanguage = "ru";
        private string _currentLlmProvider = "Groq";
        private string _currentTtsProvider = "ElevenLabs";
        private string _currentImageGenProvider = "LLM";

        private readonly List<Button> _llmProviderButtons = new();
        private readonly List<Button> _ttsProviderButtons = new();
        private readonly List<Button> _imageGenProviderButtons = new();

        private static readonly Dictionary<string, string[]> ImageGenProviderModels = new(StringComparer.OrdinalIgnoreCase)
        {
            ["LLM"] = Array.Empty<string>(),
            ["OpenAI"] = new[] { "dall-e-3", "dall-e-2" },
            ["Together AI"] = new[] { "black-forest-labs/FLUX.1-schnell", "black-forest-labs/FLUX.1-dev", "stabilityai/stable-diffusion-xl-base-1.0" },
            ["HuggingFace"] = new[] { "black-forest-labs/FLUX.1-schnell", "stabilityai/stable-diffusion-3.5-large", "stabilityai/stable-diffusion-xl-base-1.0" },
            ["Stability AI"] = new[] { "sd3.5-large", "sd3.5-medium", "sd3-large", "sdxl", "flux-1-schnell" },
            ["Eden AI"] = new[] { "openai/dall-e-3", "stabilityai/stable-diffusion-xl-base-1.0", "black-forest-labs/flux-1-schnell" },
            ["Replicate"] = new[] { "black-forest-labs/flux-1-schnell", "stability-ai/sdxl" },
            ["Cloudflare"] = new[] { "@cf/black-forest-labs/flux-1-schnell", "@cf/stabilityai/stable-diffusion-xl-base-1.0" },
            ["Pollinations"] = new[] { "flux", "turbo" },
            ["Custom"] = Array.Empty<string>(),
        };

        private static readonly Dictionary<string, string> ImageGenProviderUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["OpenAI"] = "https://api.openai.com/v1/images/generations",
            ["Together AI"] = "https://api.together.xyz/v1/images/generations",
            ["HuggingFace"] = "https://api-inference.huggingface.co/models/",
            ["Stability AI"] = "https://api.stability.ai/v2beta/stable-image/generate/core",
            ["Eden AI"] = "https://api.edenai.run/v1/image/generation",
            ["Replicate"] = "https://api.replicate.com/v1/predictions",
            ["Cloudflare"] = "https://api.cloudflare.com/client/v4/accounts/YOUR_ACCOUNT_ID/ai/run/",
            ["Pollinations"] = "https://image.pollinations.ai/prompt/",
            ["Custom"] = "",
        };

        private static readonly Dictionary<string, string> ImageGenProviderKeyUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["OpenAI"] = "https://platform.openai.com/api-keys",
            ["Together AI"] = "https://api.together.xyz/settings/api-keys",
            ["HuggingFace"] = "https://huggingface.co/settings/tokens",
            ["Stability AI"] = "https://platform.stability.ai/account/keys",
            ["Eden AI"] = "https://app.edenai.run/admin/account/settings",
            ["Replicate"] = "https://replicate.com/account/api-tokens",
            ["Cloudflare"] = "https://dash.cloudflare.com/profile/api-tokens",
            ["Pollinations"] = "",
            ["Custom"] = "",
        };

        private static readonly Dictionary<string, string> ImageGenProviderModelsUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["OpenAI"] = "https://platform.openai.com/docs/models",
            ["Together AI"] = "https://docs.together.ai/docs/image-models",
            ["HuggingFace"] = "https://huggingface.co/models?pipeline_tag=text-to-image",
            ["Stability AI"] = "https://platform.stability.ai/docs/api-reference#tag/v2beta-Stable-Image",
            ["Eden AI"] = "https://docs.edenai.co/reference/image-generation",
            ["Replicate"] = "https://replicate.com/collections/image-generation",
            ["Cloudflare"] = "https://developers.cloudflare.com/workers-ai/models/",
            ["Pollinations"] = "https://pollinations.ai/models",
            ["Custom"] = "",
        };

        private static readonly Dictionary<string, string> TtsKeyUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ElevenLabs"] = "https://elevenlabs.io/app/settings/api-keys",
            ["Google"] = "https://console.cloud.google.com/apis/credentials",
            ["Polly"] = "https://aws.amazon.com/polly/",
            ["Fish Audio"] = "https://fish.audio/app/api-keys/",
            ["OpenAI"] = "https://platform.openai.com/api-keys",
        };

        private static readonly Dictionary<string, string> TtsVoiceUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ElevenLabs"] = "https://elevenlabs.io/app/voice-lab",
            ["Fish Audio"] = "https://fish.audio/discovery",
            ["OpenAI"] = "https://platform.openai.com/docs/guides/text-to-speech/voices",
        };

        private static readonly Dictionary<string, string> ProviderKeyUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Ollama"] = "",
            ["OpenAI"] = "https://platform.openai.com/api-keys",
            ["Groq"] = "https://console.groq.com/keys",
            ["NVIDIA"] = "https://build.nvidia.com/",
            ["Google"] = "https://aistudio.google.com/app/apikey",
            ["GitHub"] = "https://github.com/settings/tokens",
            ["Cohere"] = "https://dashboard.cohere.com/api-keys",
            ["Cerebras"] = "https://cloud.cerebras.ai/",
            ["Mistral"] = "https://console.mistral.ai/api-keys/",
            ["OpenRouter"] = "https://openrouter.ai/keys",
            ["Amazon Bedrock"] = "https://console.aws.amazon.com/bedrock/home#/api-keys",
            ["Azure OpenAI"] = "https://ai.azure.com/",
            ["Anthropic"] = "https://platform.claude.com/settings/keys",
            ["xAI"] = "https://console.x.ai/",
            ["Together AI"] = "https://api.together.ai/settings/api-keys",
            ["DeepSeek"] = "https://platform.deepseek.com/api_keys",
            ["DashScope"] = "https://bailian.console.aliyun.com/",
            ["Zhipu"] = "https://open.bigmodel.cn/usercenter/apikeys",
            ["SiliconFlow"] = "https://cloud.siliconflow.cn/account/ak",
            ["Kimi"] = "https://platform.kimi.ai/console/api-keys",
            ["LM Studio"] = "",
            ["Custom"] = "",
        };

        private static readonly Dictionary<string, string> ProviderModelsUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Ollama"] = "https://ollama.com/library",
            ["OpenAI"] = "https://platform.openai.com/docs/models",
            ["Groq"] = "https://console.groq.com/docs/models",
            ["NVIDIA"] = "https://build.nvidia.com/explore/discover",
            ["Google"] = "https://ai.google.dev/gemini-api/docs/models",
            ["GitHub"] = "https://github.com/marketplace/models",
            ["Cohere"] = "https://docs.cohere.com/docs/models",
            ["Cerebras"] = "https://inference.cerebras.ai/",
            ["Mistral"] = "https://docs.mistral.ai/getting-started/models/models_overview",
            ["OpenRouter"] = "https://openrouter.ai/models",
            ["Amazon Bedrock"] = "https://docs.aws.amazon.com/bedrock/latest/userguide/model-cards.html",
            ["Azure OpenAI"] = "https://ai.azure.com/",
            ["Anthropic"] = "https://platform.claude.com/docs/en/about-claude/models/overview",
            ["xAI"] = "https://docs.x.ai/developers/models",
            ["Together AI"] = "https://docs.together.ai/docs/serverless-models",
            ["DeepSeek"] = "https://api-docs.deepseek.com/quick_start/pricing",
            ["DashScope"] = "https://help.aliyun.com/zh/model-studio/models",
            ["Zhipu"] = "https://docs.bigmodel.cn/",
            ["SiliconFlow"] = "https://cloud.siliconflow.cn/models",
            ["Kimi"] = "https://platform.kimi.ai/docs/pricing/chat",
            ["LM Studio"] = "",
            ["Custom"] = "",
        };

        private static readonly Dictionary<string, string[]> ProviderModelPresets = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Ollama"] = new[] { "llama3.1:8b", "llama3.1:70b", "gemma2:9b", "mistral:7b" },
            ["OpenAI"] = new[] { "gpt-4o-mini", "gpt-4o", "gpt-3.5-turbo" },
            ["Groq"] = new[] { "llama-3.3-70b-versatile", "llama-3.1-8b-instant", "mixtral-8x7b-32768", "gemma2-9b-it" },
            ["NVIDIA"] = new[] { "meta/llama3-70b-instruct", "meta/llama3-8b-instruct" },
            ["Google"] = new[] { "gemini-1.5-flash", "gemini-1.5-pro" },
            ["GitHub"] = new[] { "gpt-4o-mini", "Phi-3-medium-128k-instruct" },
            ["Cohere"] = new[] { "command-r", "command-r-plus" },
            ["Cerebras"] = new[] { "llama-3.3-70b", "llama-3.1-8b" },
            ["Mistral"] = new[] { "pixtral-12b-2409", "mistral-large-latest", "mistral-small-latest", "codestral-latest" },
            ["OpenRouter"] = new[] { "openrouter/free", "meta-llama/llama-3.3-8b-instruct:free", "google/gemma-4-31b-it:free" },
            ["Amazon Bedrock"] = new[] { "openai.gpt-oss-120b-1:0", "openai.gpt-oss-20b-1:0" },
            ["Anthropic"] = new[] { "claude-sonnet-4-6", "claude-opus-4-6", "claude-haiku-4-5-20251001" },
            ["xAI"] = new[] { "grok-4", "grok-4-1-fast-non-reasoning" },
            ["Together AI"] = new[] { "openai/gpt-oss-120b", "openai/gpt-oss-20b" },
            ["DeepSeek"] = new[] { "deepseek-chat", "deepseek-reasoner" },
            ["DashScope"] = new[] { "qwen-plus", "qwen-turbo", "deepseek-v3" },
            ["Zhipu"] = new[] { "glm-4-flash", "glm-4-plus", "glm-4.5-air" },
            ["SiliconFlow"] = new[] { "Qwen/Qwen2.5-72B-Instruct", "deepseek-ai/DeepSeek-V3", "THUDM/GLM-4-9B-0414" },
            ["Kimi"] = new[] { "kimi-k3.1-pro", "kimi-k3.1-pro-highspeed", "kimi-k3" },
            ["LM Studio"] = Array.Empty<string>(),
            ["Custom"] = Array.Empty<string>(),
        };

        private SmartLolisSettings _snapshot;
        private readonly Dictionary<string, bool> _passwordVisible = new();

        public SmartLolisSettingsWindow(SmartLolisPlugin plugin)
        {
            InitializeComponent();
            ArrangeBehaviorSettings();
            _plugin = plugin;
            InitProviderButtons();
            LoadLocalWindowsVoices();
            LoadSettings();
            TakeSnapshot();
            WireChangeTracking();
            foreach (var field in new[] { txtLlmModelCustom, txtImageGenModelCustom, txtLlmApiUrl, txtImageGenApiUrl })
                field.TextChanged += (_, _) => UpdateModelFieldIcons();
            cmbLlmModel.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, _) => UpdateModelFieldIcons()));
            cmbImageGenModel.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, _) => UpdateModelFieldIcons()));
            Loaded += (_, _) => UpdateModelFieldIcons();
            foreach (var voiceCombo in new[] { cmbFishAudioVoiceId, cmbNarratorVoice, cmbPlayer2Voice })
            {
                voiceCombo.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, _) => UpdateVoiceNameOverlays()));
                voiceCombo.GotKeyboardFocus += (_, _) => UpdateVoiceNameOverlays();
                voiceCombo.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(new Action(UpdateVoiceNameOverlays));
                voiceCombo.SelectionChanged += (_, _) => Dispatcher.BeginInvoke(new Action(UpdateVoiceNameOverlays));
            }
            Loaded += (_, _) => UpdateVoiceNameOverlays();
        }

        private void InitProviderButtons()
        {
            _llmProviderButtons.Add(btnProvPlayer2);
            _llmProviderButtons.Add(btnProvOllama);
            _llmProviderButtons.Add(btnProvLMStudio);
            _llmProviderButtons.Add(btnProvOpenAI);
            _llmProviderButtons.Add(btnProvGroq);
            _llmProviderButtons.Add(btnProvNVIDIA);
            _llmProviderButtons.Add(btnProvGoogle);
            _llmProviderButtons.Add(btnProvGitHub);
            _llmProviderButtons.Add(btnProvCohere);
            _llmProviderButtons.Add(btnProvCerebras);
            _llmProviderButtons.Add(btnProvMistral);
            _llmProviderButtons.Add(btnProvOpenRouter);
            _llmProviderButtons.Add(btnProvBedrock);
            _llmProviderButtons.Add(btnProvAzure);
            _llmProviderButtons.Add(btnProvAnthropic);
            _llmProviderButtons.Add(btnProvXai);
            _llmProviderButtons.Add(btnProvTogether);
            _llmProviderButtons.Add(btnProvDeepSeek);
            _llmProviderButtons.Add(btnProvDashScope);
            _llmProviderButtons.Add(btnProvZhipu);
            _llmProviderButtons.Add(btnProvSiliconFlow);
            _llmProviderButtons.Add(btnProvKimi);
            _llmProviderButtons.Add(btnProvCustom);

            _ttsProviderButtons.Add(btnTtsElevenLabs);
            _ttsProviderButtons.Add(btnTtsGoogle);
            _ttsProviderButtons.Add(btnTtsLocalWindows);
            _ttsProviderButtons.Add(btnTtsPolly);
            _ttsProviderButtons.Add(btnTtsFishAudio);
            _ttsProviderButtons.Add(btnTtsOpenAI);
            _ttsProviderButtons.Add(btnTtsCustom);
            _ttsProviderButtons.Add(btnTtsPlayer2);

            _imageGenProviderButtons.Add(btnImgProvLLM);
            _imageGenProviderButtons.Add(btnImgProvOpenAI);
            _imageGenProviderButtons.Add(btnImgProvTogether);
            _imageGenProviderButtons.Add(btnImgProvHuggingFace);
            _imageGenProviderButtons.Add(btnImgProvStability);
            _imageGenProviderButtons.Add(btnImgProvEdenAI);
            _imageGenProviderButtons.Add(btnImgProvReplicate);
            _imageGenProviderButtons.Add(btnImgProvCloudflare);
            _imageGenProviderButtons.Add(btnImgProvPollinations);
            _imageGenProviderButtons.Add(btnImgProvCustom);
        }

        private string _loadedCodingActivity = "";

        private void LoadSettings()
        {
            SmartLolisBrandIcons.Enabled = _plugin.PluginSettings.ShowProviderIcons;
            chkProviderIcons.IsChecked = _plugin.PluginSettings.ShowProviderIcons;
            var s = _plugin.PluginSettings;
            txtPlayer2GameId.Text = string.IsNullOrWhiteSpace(s.Player2GameId)
                ? new SmartLolisSettings().Player2GameId : s.Player2GameId;
            cmbPlayer2Voice.Text = s.Player2VoiceId ?? "";
            s.EnsureDefaults();
            SelectLlmProvider(string.IsNullOrWhiteSpace(s.LlmProvider) ? "Groq" : s.LlmProvider);
            SelectTtsProvider(string.IsNullOrWhiteSpace(s.TtsProvider) ? "ElevenLabs" : s.TtsProvider);
            txtElevenLabsApiKey.Password = s.ElevenLabsApiKey ?? string.Empty;
            txtElevenLabsApiKeyVisible.Text = s.ElevenLabsApiKey ?? string.Empty;
            cmbElevenLabsVoiceId.Text = s.ElevenLabsVoiceId ?? string.Empty;
            txtGoogleApiKey.Password = s.GoogleApiKey ?? string.Empty;
            txtGoogleApiKeyVisible.Text = s.GoogleApiKey ?? string.Empty;
            cmbGoogleVoiceName.Text = string.IsNullOrWhiteSpace(s.GoogleVoiceName) ? "ru-RU-Standard-A" : s.GoogleVoiceName;
            cmbLocalWindowsVoiceName.Text = s.LocalWindowsVoiceName ?? string.Empty;
            txtPollyAccessKey.Text = s.PollyAccessKey ?? string.Empty;
            txtPollySecretKey.Password = s.PollySecretKey ?? string.Empty;
            txtPollySecretKeyVisible.Text = s.PollySecretKey ?? string.Empty;
            cmbPollyRegion.Text = string.IsNullOrWhiteSpace(s.PollyRegion) ? "us-east-1" : s.PollyRegion;
            cmbPollyVoiceId.Text = string.IsNullOrWhiteSpace(s.PollyVoiceId) ? "Tatyana" : s.PollyVoiceId;
            txtFishAudioApiKey.Password = s.FishAudioApiKey ?? string.Empty;
            txtFishAudioApiKeyVisible.Text = s.FishAudioApiKey ?? string.Empty;
            cmbFishAudioModel.Text = s.FishAudioModel ?? string.Empty;
            cmbFishAudioVoiceId.Text = s.FishAudioVoiceId ?? string.Empty;
            chkFishRegional.IsChecked = s.FishRegionalVoices;
            cmbFishLanguage.SelectedIndex = 0;
            foreach (ComboBoxItem languageItem in cmbFishLanguage.Items)
                if (string.Equals(languageItem.Tag?.ToString(), s.FishVoiceLanguage, StringComparison.OrdinalIgnoreCase)) cmbFishLanguage.SelectedItem = languageItem;
            foreach (ComboBoxItem item in cmbFishAudioVoiceId.Items) item.Tag ??= item.Content?.ToString();
            txtOpenAiTtsApiKey.Password = s.OpenAiTtsApiKey ?? string.Empty;
            txtOpenAiTtsApiKeyVisible.Text = s.OpenAiTtsApiKey ?? string.Empty;
            cmbOpenAiTtsModel.Text = string.IsNullOrWhiteSpace(s.OpenAiTtsModel) ? "tts-1" : s.OpenAiTtsModel;
            cmbOpenAiTtsVoice.Text = string.IsNullOrWhiteSpace(s.OpenAiTtsVoice) ? "alloy" : s.OpenAiTtsVoice;
            txtCustomTtsApiUrl.Text = s.CustomTtsApiUrl ?? string.Empty;
            txtCustomTtsApiKey.Password = s.CustomTtsApiKey ?? string.Empty;
            txtCustomTtsApiKeyVisible.Text = s.CustomTtsApiKey ?? string.Empty;
            txtCustomTtsModel.Text = s.CustomTtsModel ?? string.Empty;
            txtCustomTtsVoiceId.Text = s.CustomTtsVoiceId ?? string.Empty;
            SelectUiLanguage(string.IsNullOrWhiteSpace(s.UiLanguage) ? SmartLolisSettings.GetDefaultUiLanguage() : s.UiLanguage);
            txtMaxTokens.Text = (s.MaxTokens > 0 ? s.MaxTokens : 512).ToString();
            txtMaxHistory.Text = (s.MaxHistoryMessages > 0 ? s.MaxHistoryMessages : 20).ToString();
            chkLlm.IsChecked = s.EnableLlm;
            chkStreaming.IsChecked = s.EnableStreaming;
            chkTts.IsChecked = s.EnableTts;
            chkStereoPan.IsChecked = s.EnableStereoPan;
            chkCommandMode.IsChecked = s.EnableCommandMode;
            chkVision.IsChecked = s.EnableVision;
            chkVisionAuto.IsChecked = s.VisionAutoMode;
            chkSelfManagement.IsChecked = s.EnableSelfManagement;
            chkImageGen.IsChecked = s.EnableImageGeneration;
            SelectImageGenProvider(string.IsNullOrWhiteSpace(s.ImageGenProvider) ? "LLM" : s.ImageGenProvider);
            txtImageGenApiUrl.Text = s.ImageGenApiUrl ?? "";
            LoadImageGenApiKey(_currentImageGenProvider);
            cmbImageGenModel.Text = s.ImageGenModel ?? "dall-e-3";
            txtImageGenModelCustom.Text = s.ImageGenModel ?? "dall-e-3";
            cmbImageGenSize.Text = s.ImageGenSize ?? "1024x1024";
            txtImageGenStyle.Text = s.ImageGenStylePrompt ?? "";
            chkVoiceInputButton.IsChecked = s.EnableVoiceInputButton;
            _currentSttProvider = s.SttProvider is "Player2" or "OpenAI" or "Groq" or "Vosk" ? s.SttProvider : "Windows";
            pwdSttOpenAi.Password = s.OpenAiSttApiKey ?? "";
            pwdSttGroq.Password = s.GroqSttApiKey ?? "";
            txtVoskFolder.Text = s.VoskModelFolder ?? "";
            UpdateSttUi();
            chkAutoMemoryCompression.IsChecked = s.EnableAutoMemoryCompression;
            txtCompressionThreshold.Text = (s.MemoryCompressionThreshold > 0 ? s.MemoryCompressionThreshold : 20).ToString();
            chkInitiative.IsChecked = s.EnableInitiative;
            txtInitiativeInterval.Text = (s.InitiativeIntervalMinutes > 0 ? s.InitiativeIntervalMinutes : 30).ToString();
            sldTtsVolume.Value = s.TtsVolume;
            txtTtsVolumeValue.Text = s.TtsVolume.ToString();
            chkNarrator.IsChecked = s.EnableNarrator;
            chkPcControl.IsChecked = s.EnablePcControl;
            chkCoding.IsChecked = s.EnableCoding;
            txtCodingFolder.Text = s.CodingProjectFolder ?? "";
            chkCodingActivity.IsChecked = s.EnableCodingActivity;
            chkObserveVsCode.IsChecked = s.ObserveVsCode;
            cmbCodingActivity.Items.Clear();
            foreach (var activity in _plugin.MW.Core.Graph.GraphConfig.Works)
            {
                var item = new ComboBoxItem { Content = activity.NameTrans ?? activity.Name, Tag = activity.Name };
                cmbCodingActivity.Items.Add(item);
                bool defaultActivity = string.IsNullOrEmpty(s.CodingActivityName) && activity.Type == VPet_Simulator.Core.GraphHelper.Work.WorkType.Work &&
                    new[] { "copywrit", "копирайт", "文案" }.Any(k => ((activity.Name ?? "") + " " + (activity.NameTrans ?? "")).Contains(k, StringComparison.OrdinalIgnoreCase));
                if (activity.Name == s.CodingActivityName || defaultActivity) cmbCodingActivity.SelectedItem = item;
            }
            _loadedCodingActivity = (cmbCodingActivity.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            cmbNarratorVoice.Text = s.NarratorVoiceId ?? string.Empty;
            UpdateMemoryCompressionVisibility();
            UpdateInitiativeVisibility();
            txtSystemPrompt.Text = s.SystemPrompt ?? string.Empty;
            icoLlmApiKey.Data = EyeClosedGeo;
            icoElevenLabsApiKey.Data = EyeClosedGeo;
            icoGoogleApiKey.Data = EyeClosedGeo;
            icoPollySecretKey.Data = EyeClosedGeo;
            icoFishAudioApiKey.Data = EyeClosedGeo;
            icoOpenAiTtsApiKey.Data = EyeClosedGeo;
            icoCustomTtsApiKey.Data = EyeClosedGeo;
            icoImageGenApiKey.Data = EyeClosedGeo;
            icoLlmApiUrlLock.Data = LockClosedGeo;
            icoPlayer2GameIdLock.Data = LockClosedGeo;
            icoImageGenApiUrlLock.Data = LockClosedGeo;
        }

        private void SnapshotCurrentLlmConfig()
        {
            var s = _plugin.PluginSettings;
            s.EnsureDefaults();
            if (_currentLlmProvider == "Player2") { s.Player2ApiUrl = txtLlmApiUrl.Text.Trim(); return; }
            if (!s.LlmProviderConfigs.TryGetValue(_currentLlmProvider, out var config))
            {
                config = new LlmProviderConfig();
                s.LlmProviderConfigs[_currentLlmProvider] = config;
            }
            config.ApiUrl = txtLlmApiUrl.Text ?? "";
            config.ApiKey = GetLlmPasswordText();
            config.Model = GetLlmModelText() ?? "";
        }

        private void LoadLlmProviderConfig(string provider)
        {
            if (provider == "Player2")
            {
                btnModelsList.Visibility = Visibility.Collapsed;
                btnGetApiKey.Visibility = Visibility.Collapsed;
                txtLlmApiUrl.Text = _plugin.PluginSettings.Player2ApiUrl;
                txtLlmApiKey.Password = ""; txtLlmApiKeyVisible.Text = "";
                cmbLlmModel.Items.Clear();
                cmbLlmModel.Text = ""; txtLlmModelCustom.Text = "";
                cmbLlmModel.Visibility = Visibility.Collapsed; txtLlmModelCustom.Visibility = Visibility.Visible;
                return;
            }
            btnGetApiKey.Visibility = Visibility.Visible;
            var s = _plugin.PluginSettings;
            s.EnsureDefaults();
            if (!s.LlmProviderConfigs.TryGetValue(provider, out var config))
            {
                config = new LlmProviderConfig();
                s.LlmProviderConfigs[provider] = config;
            }

            txtLlmApiUrl.Text = config.ApiUrl ?? "";
            txtLlmApiKey.Password = config.ApiKey ?? "";
            txtLlmApiKeyVisible.Text = config.ApiKey ?? "";

            bool isCustom = string.Equals(provider, "Custom", StringComparison.OrdinalIgnoreCase);
            bool isLocal = string.Equals(provider, "Ollama", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(provider, "LM Studio", StringComparison.OrdinalIgnoreCase);
            bool urlLocked = !(isCustom || isLocal);
            if (!_urlLockState.ContainsKey("LlmApiUrl"))
                _urlLockState["LlmApiUrl"] = false;
            bool urlEditable = isCustom || isLocal || (provider == "Azure OpenAI" && string.IsNullOrWhiteSpace(config.ApiUrl)) || _urlLockState.GetValueOrDefault("LlmApiUrl", false);
            txtLlmApiUrl.IsReadOnly = !urlEditable;
            txtLlmApiUrl.Opacity = urlEditable ? 1.0 : 0.6;
            icoLlmApiUrlLock.Data = _urlLockState.GetValueOrDefault("LlmApiUrl", false) ? LockOpenGeo : LockClosedGeo;

            if (ProviderKeyUrls.TryGetValue(provider, out var keyUrl) && !string.IsNullOrEmpty(keyUrl))
            {
                btnGetApiKey.Visibility = Visibility.Visible;
                btnGetApiKey.Tag = keyUrl;
            }
            else
            {
                btnGetApiKey.Visibility = Visibility.Collapsed;
            }

            if (ProviderModelsUrls.TryGetValue(provider, out var modelsUrl) && !string.IsNullOrEmpty(modelsUrl))
            {
                btnModelsList.Visibility = Visibility.Visible;
                btnModelsList.Tag = modelsUrl;
            }
            else
            {
                btnModelsList.Visibility = Visibility.Collapsed;
            }

            cmbLlmModel.Items.Clear();
            bool hasLlmModelPresets = ProviderModelPresets.TryGetValue(provider, out var presets) && presets.Length > 0;
            if (hasLlmModelPresets)
            {
                foreach (var p in presets)
                    cmbLlmModel.Items.Add(new ComboBoxItem { Content = p });
            }
            cmbLlmModel.IsEditable = true;
            cmbLlmModel.Visibility = hasLlmModelPresets ? Visibility.Visible : Visibility.Collapsed;
            txtLlmModelCustom.Visibility = hasLlmModelPresets ? Visibility.Collapsed : Visibility.Visible;
            cmbLlmModel.Text = config.Model ?? "";
            SmartLolisBrandIcons.DecorateModels(cmbLlmModel);
            txtLlmModelCustom.Text = config.Model ?? "";
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = _plugin.PluginSettings;
            SnapshotCurrentLlmConfig();
            s.LlmProvider = GetSelectedLlmProvider();
            s.TtsProvider = GetSelectedTtsProvider();
            s.ElevenLabsApiKey = GetElevenLabsPasswordText();
            s.ElevenLabsVoiceId = cmbElevenLabsVoiceId.Text;
            s.GoogleApiKey = GetGooglePasswordText();
            s.GoogleVoiceName = cmbGoogleVoiceName.Text;
            s.LocalWindowsVoiceName = cmbLocalWindowsVoiceName.Text;
            s.PollyAccessKey = txtPollyAccessKey.Text;
            s.PollySecretKey = GetPollySecretPasswordText();
            s.PollyRegion = cmbPollyRegion.Text;
            s.PollyVoiceId = cmbPollyVoiceId.Text;
            s.FishAudioApiKey = GetFishAudioPasswordText();
            s.FishAudioModel = cmbFishAudioModel.Text;
            s.FishAudioVoiceId = cmbFishAudioVoiceId.Text;
            s.FishRegionalVoices = chkFishRegional.IsChecked ?? false;
            s.FishVoiceLanguage = (cmbFishLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto";
            s.ShowProviderIcons = chkProviderIcons.IsChecked ?? true;
            s.OpenAiTtsApiKey = GetOpenAiTtsPasswordText();
            s.OpenAiTtsModel = cmbOpenAiTtsModel.Text;
            s.OpenAiTtsVoice = cmbOpenAiTtsVoice.Text;
            s.CustomTtsApiUrl = txtCustomTtsApiUrl.Text;
            s.CustomTtsApiKey = GetCustomTtsPasswordText();
            s.CustomTtsModel = txtCustomTtsModel.Text;
            s.CustomTtsVoiceId = txtCustomTtsVoiceId.Text;
            s.UiLanguage = GetSelectedUiLanguage();
            s.EnableLlm = chkLlm.IsChecked ?? true;
            s.EnableStreaming = chkStreaming.IsChecked ?? true;
            s.EnableTts = chkTts.IsChecked ?? true;
            s.EnableStereoPan = chkStereoPan.IsChecked ?? false;
            s.Player2GameId = txtPlayer2GameId.Text.Trim();
            s.Player2VoiceId = cmbPlayer2Voice.Text;
            s.EnableNarrator = chkNarrator.IsChecked ?? false;
            s.NarratorVoiceId = cmbNarratorVoice.Text;
            s.EnableCommandMode = chkCommandMode.IsChecked ?? true;
            s.EnableVision = chkVision.IsChecked ?? true;
            s.VisionAutoMode = chkVisionAuto.IsChecked ?? false;
            s.EnableSelfManagement = chkSelfManagement.IsChecked ?? false;
            s.EnableImageGeneration = chkImageGen.IsChecked ?? false;
            s.EnablePcControl = chkPcControl.IsChecked ?? false;
            s.EnableCoding = chkCoding.IsChecked ?? false;
            s.CodingProjectFolder = txtCodingFolder.Text;
            s.CodingActivityName = (cmbCodingActivity.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            s.EnableCodingActivity = chkCodingActivity.IsChecked ?? true;
            s.ObserveVsCode = chkObserveVsCode.IsChecked == true;
            s.ImageGenProvider = _currentImageGenProvider;
            s.ImageGenApiUrl = txtImageGenApiUrl.Text;
            s.SetImageGenApiKey(GetImageGenPasswordText());
            s.ImageGenModel = GetImageGenModelText();
            s.ImageGenSize = cmbImageGenSize.Text;
            s.ImageGenStylePrompt = txtImageGenStyle.Text;
            s.EnableVoiceInputButton = chkVoiceInputButton.IsChecked ?? true;
            ReadSttSettings(s);
            s.EnableAutoMemoryCompression = chkAutoMemoryCompression.IsChecked ?? false;

            if (int.TryParse(txtCompressionThreshold.Text, out int threshold) && threshold > 0)
                s.MemoryCompressionThreshold = threshold;

            s.EnableInitiative = chkInitiative.IsChecked ?? false;

            if (int.TryParse(txtInitiativeInterval.Text, out int initInterval) && initInterval > 0)
                s.InitiativeIntervalMinutes = initInterval;

            s.TtsVolume = (int)sldTtsVolume.Value;

            s.SystemPrompt = txtSystemPrompt.Text;

            if (int.TryParse(txtMaxTokens.Text, out int maxTokens) && maxTokens > 0)
                s.MaxTokens = maxTokens;

            if (int.TryParse(txtMaxHistory.Text, out int maxHistory) && maxHistory > 0)
                s.MaxHistoryMessages = maxHistory;

            _plugin.Save();
            _plugin.TalkBoxInstance?.RefreshUiFromSettings();
            TakeSnapshot();
            CheckDirty();
            ShowStatus("Settings saved.", StatusKind.Info);
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            string msg = _currentUiLanguage switch
            {
                "zh" => "确定要将所有设置恢复为默认值吗？聊天记录也会被清空。此操作不可撤销。",
                "ru" => "Сбросить все настройки до значений по умолчанию? История чата тоже будет очищена. Это действие нельзя отменить.",
                _ => "Reset all settings to defaults? Chat history will also be cleared. This cannot be undone."
            };
            string title = _currentUiLanguage switch
            {
                "zh" => "重置设置",
                "ru" => "Сброс настроек",
                _ => "Reset Settings"
            };
            string yes = _currentUiLanguage switch
            {
                "zh" => "重置",
                "ru" => "Сбросить",
                _ => "Reset"
            };
            string no = _currentUiLanguage switch
            {
                "zh" => "取消",
                "ru" => "Отмена",
                _ => "Cancel"
            };

            var dialog = new SmartLolisConfirmDialog(this, title, msg, yes, no);
            dialog.ShowDialog();
            if (!dialog.Confirmed)
                return;

            _plugin.LlmService?.ClearHistory();
            _plugin.ResetSettings();
            LoadSettings();
            TakeSnapshot();
            CheckDirty();
            ShowStatus(_currentUiLanguage switch
            {
                "zh" => "设置已重置为默认值。",
                "ru" => "Настройки сброшены до значений по умолчанию.",
                _ => "Settings reset to defaults."
            }, StatusKind.Warning);
        }

        private void BtnOpenConsole_Click(object sender, RoutedEventArgs e)
        {
            _plugin.ShowLogWindow();
        }

        private void ArrangeBehaviorSettings()
        {
            var host = (StackPanel)panelNarrator.Parent;
            FrameworkElement Block(FrameworkElement element)
            {
                while (element.Parent is FrameworkElement parent && parent != host)
                    element = parent;
                return element;
            }
            // Mirror the toggle reading order, last toggle first; hidden panels keep their slot.
            var blocks = new[] { panelCodingSettings, panelJarvisSettings, panelNarrator,
                Block(txtImageGenTitle), Block(txtVisionTitle), Block(txtCommandModeTitle),
                panelInitiative, panelMemoryCompression };
            foreach (var block in blocks) host.Children.Remove(block);
            int index = host.Children.IndexOf(txtMaxTokensLabel);
            foreach (var block in blocks) host.Children.Insert(index++, block);
        }

        private void BtnCodingProject_Click(object sender, RoutedEventArgs e)
        {
            var picker = new Microsoft.Win32.OpenFolderDialog();
            if (System.IO.Directory.Exists(txtCodingFolder.Text)) picker.InitialDirectory = txtCodingFolder.Text;
            if (picker.ShowDialog(this) != true) return;
            txtCodingFolder.Text = picker.FolderName;
            try { SmartLolisVsCode.Open(picker.FolderName, GetSelectedUiLanguage()); }
            catch (Exception ex) { ShowStatus(ex.Message, StatusKind.Error); }
        }

        private void BtnChatHistory_Click(object sender, RoutedEventArgs e)
        {
            _plugin.ShowChatHistoryWindow(GetSelectedUiLanguage());
        }

        private void UpdateMemoryCompressionVisibility()
        {
            panelMemoryCompression.Visibility = (chkAutoMemoryCompression.IsChecked ?? false)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void UpdateInitiativeVisibility()
        {
            panelInitiative.Visibility = (chkInitiative.IsChecked ?? false)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void BtnCommandInfo_Click(object sender, RoutedEventArgs e)
        {
            _plugin.ShowCommandInfoWindow(GetSelectedUiLanguage());
        }

        private void ApplyFormToSettings()
        {
            var s = _plugin.PluginSettings;
            SnapshotCurrentLlmConfig();
            s.LlmProvider = GetSelectedLlmProvider();
            s.TtsProvider = GetSelectedTtsProvider();
            s.ElevenLabsApiKey = GetElevenLabsPasswordText();
            s.ElevenLabsVoiceId = cmbElevenLabsVoiceId.Text;
            s.GoogleApiKey = GetGooglePasswordText();
            s.GoogleVoiceName = cmbGoogleVoiceName.Text;
            s.LocalWindowsVoiceName = cmbLocalWindowsVoiceName.Text;
            s.PollyAccessKey = txtPollyAccessKey.Text;
            s.PollySecretKey = GetPollySecretPasswordText();
            s.PollyRegion = cmbPollyRegion.Text;
            s.PollyVoiceId = cmbPollyVoiceId.Text;
            s.FishAudioApiKey = GetFishAudioPasswordText();
            s.FishAudioModel = cmbFishAudioModel.Text;
            s.FishAudioVoiceId = cmbFishAudioVoiceId.Text;
            s.FishRegionalVoices = chkFishRegional.IsChecked ?? false;
            s.FishVoiceLanguage = (cmbFishLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto";
            s.ShowProviderIcons = chkProviderIcons.IsChecked ?? true;
            s.OpenAiTtsApiKey = GetOpenAiTtsPasswordText();
            s.OpenAiTtsModel = cmbOpenAiTtsModel.Text;
            s.OpenAiTtsVoice = cmbOpenAiTtsVoice.Text;
            s.CustomTtsApiUrl = txtCustomTtsApiUrl.Text;
            s.CustomTtsApiKey = GetCustomTtsPasswordText();
            s.CustomTtsModel = txtCustomTtsModel.Text;
            s.CustomTtsVoiceId = txtCustomTtsVoiceId.Text;
            s.UiLanguage = GetSelectedUiLanguage();
            s.EnableLlm = chkLlm.IsChecked ?? true;
            s.EnableStreaming = chkStreaming.IsChecked ?? true;
            s.EnableTts = chkTts.IsChecked ?? true;
            s.EnableStereoPan = chkStereoPan.IsChecked ?? false;
            s.Player2GameId = txtPlayer2GameId.Text.Trim();
            s.Player2VoiceId = cmbPlayer2Voice.Text;
            s.EnableNarrator = chkNarrator.IsChecked ?? false;
            s.NarratorVoiceId = cmbNarratorVoice.Text;
            s.EnableCommandMode = chkCommandMode.IsChecked ?? true;
            s.EnableVision = chkVision.IsChecked ?? true;
            s.VisionAutoMode = chkVisionAuto.IsChecked ?? false;
            s.EnableSelfManagement = chkSelfManagement.IsChecked ?? false;
            s.EnableImageGeneration = chkImageGen.IsChecked ?? false;
            s.EnablePcControl = chkPcControl.IsChecked ?? false;
            s.EnableCoding = chkCoding.IsChecked ?? false;
            s.CodingProjectFolder = txtCodingFolder.Text;
            s.CodingActivityName = (cmbCodingActivity.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            s.EnableCodingActivity = chkCodingActivity.IsChecked ?? true;
            s.ObserveVsCode = chkObserveVsCode.IsChecked == true;
            s.ImageGenProvider = _currentImageGenProvider;
            s.ImageGenApiUrl = txtImageGenApiUrl.Text;
            s.SetImageGenApiKey(GetImageGenPasswordText());
            s.ImageGenModel = GetImageGenModelText();
            s.ImageGenSize = cmbImageGenSize.Text;
            s.ImageGenStylePrompt = txtImageGenStyle.Text;
            s.EnableVoiceInputButton = chkVoiceInputButton.IsChecked ?? true;
            ReadSttSettings(s);
            s.EnableAutoMemoryCompression = chkAutoMemoryCompression.IsChecked ?? false;

            if (int.TryParse(txtCompressionThreshold.Text, out int threshold) && threshold > 0)
                s.MemoryCompressionThreshold = threshold;

            s.EnableInitiative = chkInitiative.IsChecked ?? false;

            if (int.TryParse(txtInitiativeInterval.Text, out int initInterval) && initInterval > 0)
                s.InitiativeIntervalMinutes = initInterval;

            s.TtsVolume = (int)sldTtsVolume.Value;

            s.SystemPrompt = txtSystemPrompt.Text;

            if (int.TryParse(txtMaxTokens.Text, out int maxTokens) && maxTokens > 0)
                s.MaxTokens = maxTokens;

            if (int.TryParse(txtMaxHistory.Text, out int maxHistory) && maxHistory > 0)
                s.MaxHistoryMessages = maxHistory;
        }

        private async void BtnTestLlm_Click(object sender, RoutedEventArgs e)
        {
            ApplyFormToSettings();
            _plugin.Save();

            try
            {
                if (!(_plugin.PluginSettings.EnableLlm))
                {
                    ShowStatus("LLM is disabled. Turn it on first.", StatusKind.Warning);
                    return;
                }

                SmartLolisLog.Info("Manual LLM test started from settings window.");
                string response = await _plugin.LlmService.SendMessageAsync("Say: Smart Lolis LLM test OK.");
                ShowStatus(
                    string.IsNullOrWhiteSpace(response) ? "LLM test returned an empty response." : response,
                    StatusKind.Success);
            }
            catch (System.Exception ex)
            {
                SmartLolisLog.Error("Manual LLM test failed.", ex);
                ShowStatus(ex.Message, StatusKind.Error);
            }
        }

        private async void BtnTestTts_Click(object sender, RoutedEventArgs e)
        {
            if (!btnTestTts.IsEnabled) return;
            ApplyFormToSettings();
            _plugin.Save();

            try
            {
                btnTestTts.IsEnabled = false;
                SmartLolisLog.Info("Manual TTS test started from settings window.");
                string sample = _currentUiLanguage switch
                {
                    "ru" => "Привет! Это проверка моего голоса.",
                    "zh" => "你好！这是我的语音测试。",
                    _ => "Hello! This is a test of my voice."
                };
                await _plugin.TtsService.TestPetVoiceAsync(sample);
                ShowStatus("TTS test request sent. Check the console log if you hear nothing.", StatusKind.Success);
            }
            catch (System.Exception ex)
            {
                SmartLolisLog.Error("Manual TTS test failed.", ex);
                ShowStatus(ex.Message, StatusKind.Error);
            }
            finally
            {
                btnTestTts.IsEnabled = true;
            }
        }

        private void CmbTtsProvider_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateTtsProviderUi();
        }

        private void BtnProv_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string provider)
            {
                SnapshotCurrentLlmConfig();
                _currentLlmProvider = provider;
                _plugin.PluginSettings.LlmProvider = provider;
                SelectLlmProvider(provider);
                CheckDirty();
            }
        }

        private void BtnGetApiKey_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url && !string.IsNullOrEmpty(url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Failed to open API key URL.", ex);
                }
            }
        }

        private void BtnModelsList_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url && !string.IsNullOrEmpty(url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Failed to open models list URL.", ex);
                }
            }
        }

        private static readonly HttpClient ModelsHttpClient = new() { Timeout = TimeSpan.FromSeconds(30) };
        private static readonly HttpClient ApiKeyModelsHttpClient = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };

        private async void BtnFetchModels_Click(object sender, RoutedEventArgs e)
        {
            if (_currentLlmProvider == "Amazon Bedrock" && Uri.TryCreate(txtLlmApiUrl.Text.Trim(), UriKind.Absolute, out var endpoint) &&
                endpoint.Host.StartsWith("bedrock-runtime.", StringComparison.OrdinalIgnoreCase))
            {
                BtnModelsList_Click(btnModelsList, e);
                return;
            }
            ApplyFormToSettings();
            var config = _plugin.PluginSettings.GetActiveLlmConfig();

            try
            {
                btnFetchModels.IsEnabled = false;
                if (_currentLlmProvider == "Player2")
                {
                    using var probe = new HttpRequestMessage(HttpMethod.Get, Player2Provider.LocalBase(txtLlmApiUrl.Text) + "/health");
                    Player2Provider.Authorize(probe, txtPlayer2GameId.Text);
                    using var health = await Player2Provider.Client.SendAsync(probe);
                    if (!health.IsSuccessStatusCode) throw new InvalidOperationException(Player2Provider.Error((int)health.StatusCode));
                    ShowStatus(_currentUiLanguage switch { "ru" => "Player2 доступен. Модель выбирается в приложении Player2, не здесь.", "zh" => "Player2 可用，请在 Player2 应用中选择模型。", _ => "Player2 is available. Choose the chat model in the Player2 app." }, StatusKind.Success);
                    return;
                }
                List<string> models = await FetchModelsFromProviderAsync(config.ApiUrl, config.ApiKey);

                string currentModel = GetLlmModelText();
                cmbLlmModel.Items.Clear();
                foreach (string model in models)
                    cmbLlmModel.Items.Add(new ComboBoxItem { Content = model });
                cmbLlmModel.Visibility = Visibility.Visible;
                txtLlmModelCustom.Visibility = Visibility.Collapsed;
                cmbLlmModel.Text = currentModel;
                SmartLolisBrandIcons.DecorateModels(cmbLlmModel);
                cmbLlmModel.IsDropDownOpen = true;
                CheckDirty();
                ShowStatus($"Loaded {models.Count} models from the endpoint.", StatusKind.Success);
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to load models from provider endpoint.", ex);
                ShowStatus(ex.Message, StatusKind.Error);
            }
            finally
            {
                btnFetchModels.IsEnabled = true;
            }
        }

        private static async Task<List<string>> FetchModelsFromProviderAsync(string apiUrl, string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiUrl))
                throw new InvalidOperationException("API URL is empty. Select or configure a provider first.");

            var endpoint = new UriBuilder(apiUrl.Trim());
            string path = endpoint.Path.TrimEnd('/');
            if (path.Length == 0 && OpenAiCompatibleProvider.IsAzure(endpoint.Uri)) path = "/openai/v1";
            if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                path = path[..^"/chat/completions".Length];
            endpoint.Path = path + "/models";

            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint.Uri);
            OpenAiCompatibleProvider.ApplyApiKey(request, apiKey, listingModels: true);

            using var response = await (request.Headers.Contains("api-key") || request.Headers.Contains("x-api-key") ? ApiKeyModelsHttpClient : ModelsHttpClient).SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                string errorBody = body.Length > 300 ? body.Substring(0, 300) + "…" : body;
                throw new InvalidOperationException($"Models endpoint returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
            }

            List<string> models = ParseModelIds(body);
            if (models.Count == 0)
                throw new InvalidOperationException("The models endpoint returned no models.");
            return models;
        }

        private static List<string> ParseModelIds(string json)
        {            var result = new List<string>();
            JToken token;
            try
            {
                token = JToken.Parse(json);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Models endpoint returned a non-JSON response.", ex);
            }

            JArray items = token as JArray
                ?? token["data"] as JArray
                ?? token["items"] as JArray
                ?? token["models"] as JArray
                ?? token["voices"] as JArray;
            if (items == null)
                return result;

            foreach (var item in items)
            {
                string id = item.Type == JTokenType.String
                    ? (string)item
                    : (string)(item["_id"] ?? item["voice_id"] ?? item["id"] ?? item["name"]);
                if (!string.IsNullOrWhiteSpace(id))
                    result.Add(id.Trim());
            }

            return result
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void UpdateVoiceNameOverlays()
        {
            void Update(ComboBox combo, Border overlay, TextBlock label, bool enabled)
            {
                string id = combo.Text?.Trim() ?? "";
                string display = null;
                foreach (var entry in combo.Items)
                    if (entry is ComboBoxItem item && string.Equals(item.Tag?.ToString(), id, StringComparison.Ordinal))
                    { display = item.Content as string; break; }
                bool named = enabled && !string.IsNullOrWhiteSpace(display) && display != id;
                label.Text = named ? display : "";
                overlay.Visibility = named && !combo.IsKeyboardFocusWithin ? Visibility.Visible : Visibility.Collapsed;
                combo.ToolTip = named ? display : id;
            }
            Update(cmbFishAudioVoiceId, panelFishVoiceName, txtFishVoiceName, true);
            Update(cmbNarratorVoice, panelNarratorVoiceName, txtNarratorVoiceName,
                string.Equals(_currentTtsProvider, "Fish Audio", StringComparison.OrdinalIgnoreCase) || string.Equals(_currentTtsProvider, "Player2", StringComparison.OrdinalIgnoreCase));
            Update(cmbPlayer2Voice, panelPlayer2VoiceName, txtPlayer2VoiceName, true);
        }

        private string GameVoiceLanguage()
        {
            string selected = (cmbFishLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            if (!string.IsNullOrWhiteSpace(selected) && selected != "auto") return selected;
            string culture = System.Globalization.CultureInfo.InstalledUICulture.Name;
            string language = culture.Replace('_', '-').Split('-')[0].ToLowerInvariant();
            return language.Length == 2 ? language : "en";
        }

        private void UpdateBrandIcons()
        {
            SmartLolisBrandIcons.Enabled = chkProviderIcons.IsChecked ?? true;
            foreach (var button in _llmProviderButtons.Concat(_ttsProviderButtons).Concat(_imageGenProviderButtons).Concat(panelSttProviders.Children.OfType<Button>())) SmartLolisBrandIcons.Decorate(button);
            foreach (var combo in new[] { cmbLlmModel, cmbImageGenModel, cmbOpenAiTtsModel }) SmartLolisBrandIcons.DecorateModels(combo);
            UpdateModelFieldIcons();
        }

        private async void UpdateModelFieldIcons()
        {
            string customLlmUrl = string.Equals(_currentLlmProvider, "Custom", StringComparison.OrdinalIgnoreCase)
                ? txtLlmApiUrl.Text
                : _plugin.PluginSettings.LlmProviderConfigs.TryGetValue("Custom", out var customConfig) ? customConfig.ApiUrl : "";
            SmartLolisBrandIcons.DecorateCustom(btnProvCustom, customLlmUrl);
            if (string.Equals(_currentLlmProvider, "Custom", StringComparison.OrdinalIgnoreCase))
                SmartLolisBrandIcons.DecorateCustom(btnImgProvLLM, customLlmUrl);
            else
                SmartLolisBrandIcons.Decorate(btnImgProvLLM, _currentLlmProvider);
            await SmartLolisBrandIcons.SetFieldIcon(imgLlmModelBrand, GetLlmModelText(), _currentLlmProvider, txtLlmApiUrl.Text);
            ReserveIconSpace(cmbLlmModel, txtLlmModelCustom, imgLlmModelBrand.Visibility == Visibility.Visible);
            await SmartLolisBrandIcons.SetFieldIcon(imgImageModelBrand,
                txtImageGenModelCustom.Visibility == Visibility.Visible ? txtImageGenModelCustom.Text : cmbImageGenModel.Text,
                _currentImageGenProvider == "LLM" ? _currentLlmProvider : _currentImageGenProvider,
                _currentImageGenProvider == "LLM" ? txtLlmApiUrl.Text : txtImageGenApiUrl.Text);
            ReserveIconSpace(cmbImageGenModel, txtImageGenModelCustom, imgImageModelBrand.Visibility == Visibility.Visible);
            SmartLolisBrandIcons.DecorateCustom(btnImgProvCustom, txtImageGenApiUrl.Text);
            SmartLolisBrandIcons.DecorateCustom(btnTtsCustom, txtCustomTtsApiUrl.Text);
        }

        private static void ReserveIconSpace(ComboBox combo, TextBox field, bool visible)
        {
            combo.ApplyTemplate();
            if (combo.Template.FindName("PART_EditableTextBox", combo) is TextBox editor)
            {
                editor.Margin = new Thickness(visible ? 30 : 10, 0, 6, 0);
                editor.Height = double.NaN;
                editor.Padding = new Thickness(0);
                editor.VerticalContentAlignment = VerticalAlignment.Center;
            }
            field.Padding = new Thickness(visible ? 30 : 10, 0, 8, 0);
            field.VerticalContentAlignment = VerticalAlignment.Center;
        }

        private async void BtnPlayer2Voices_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                btnPlayer2Voices.IsEnabled = false;
                using var request = new HttpRequestMessage(HttpMethod.Get, Player2Provider.LocalBase(_currentLlmProvider == "Player2" ? txtLlmApiUrl.Text : _plugin.PluginSettings.Player2ApiUrl) + "/tts/voices");
                Player2Provider.Authorize(request, txtPlayer2GameId.Text);
                using var response = await Player2Provider.Client.SendAsync(request);
                if (!response.IsSuccessStatusCode) throw new InvalidOperationException(Player2Provider.Error((int)response.StatusCode));
                var root = JObject.Parse(await response.Content.ReadAsStringAsync());
                string current = cmbPlayer2Voice.Text;
                cmbPlayer2Voice.Items.Clear();
                foreach (var voice in (root["voices"] as JArray ?? new JArray()).OfType<JObject>())
                {
                    string id = voice.Value<string>("id");
                    if (!string.IsNullOrWhiteSpace(id)) cmbPlayer2Voice.Items.Add(new ComboBoxItem { Content = (voice.Value<string>("name") ?? id) + " · " + id, Tag = id });
                }
                cmbPlayer2Voice.Text = current;
                cmbPlayer2Voice.IsDropDownOpen = true;
                RefreshNarratorVoiceChoices();
                UpdateVoiceNameOverlays();
            }
            catch (Exception ex) { ShowStatus(ex.Message, StatusKind.Error); }
            finally { btnPlayer2Voices.IsEnabled = true; }
        }

        private async void BtnFetchFishAudioVoices_Click(object sender, RoutedEventArgs e)
        {
            await LoadFishVoicesAsync(true);
        }

        private readonly Dictionary<string, FishVoiceChoice> _fishVoices = new(StringComparer.Ordinal);
        private int _fishPage = 1;
        private string _fishScope;
        private bool _fishMore;
        private bool _fishLoading;
        private async void BtnFishMore_Click(object sender, RoutedEventArgs e) => await LoadFishVoicesAsync(false);

        private async Task LoadFishVoicesAsync(bool reset)
        {
            if (_fishLoading) return;
            string apiKey = GetFishAudioPasswordText()?.Trim();
            string language = GameVoiceLanguage();
            string scope = (chkFishRegional.IsChecked == true ? language : "all") + "\n" + apiKey;
            bool regional = chkFishRegional.IsChecked == true;
            _fishLoading = true;
            try
            {
                btnFetchFishAudioVoices.IsEnabled = false;
                chkFishRegional.IsEnabled = false;
                cmbUiLanguage.IsEnabled = false;
                btnFishMore.IsEnabled = false;
                if (reset || _fishScope != scope) { _fishVoices.Clear(); _fishPage = 1; _fishMore = true; _fishScope = scope; }
                using var budget = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(25));
                for (int i = 0; i < 5 && _fishMore; i++)
                {
                    string url = "https://api.fish.audio/model?self=false&page_size=100&page_number=" + _fishPage + "&sort_by=task_count";
                    if (regional) url += "&language=" + Uri.EscapeDataString(language);
                    using var request = new HttpRequestMessage(HttpMethod.Get, url);
                    if (!string.IsNullOrWhiteSpace(apiKey)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                    using var response = await ModelsHttpClient.SendAsync(request, budget.Token);
                    string body = await response.Content.ReadAsStringAsync(budget.Token);
                    if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Fish Audio HTTP " + (int)response.StatusCode);
                    var root = JObject.Parse(body);
                    int rawCount = ((root["items"] ?? root["data"]) as JArray)?.Count ?? 0;
                    int before = _fishVoices.Count;
                    foreach (var voice in SmartLolisFishCatalog.Parse(body)) _fishVoices[voice.Id] = voice;
                    _fishMore = SmartLolisFishCatalog.HasMore(root, _fishPage, rawCount);
                    if (rawCount > 0 && before == _fishVoices.Count && before > 0) _fishMore = false;
                    _fishPage++;
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to load Fish Audio voices.", ex);
                ShowStatus(ex is OperationCanceledException ? "Fish Audio: loading time limit reached; loaded voices remain available." : ex.Message, StatusKind.Error);
            }
            finally
            {
                string currentVoice = cmbFishAudioVoiceId.Text;
                cmbFishAudioVoiceId.Items.Clear();
                foreach (var voice in _fishVoices.Values.OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase))
                    cmbFishAudioVoiceId.Items.Add(new ComboBoxItem { Content = voice.Display, Tag = voice.Id, ToolTip = voice.Display });
                cmbFishAudioVoiceId.Text = currentVoice;
                RefreshNarratorVoiceChoices();
                UpdateVoiceNameOverlays();
                txtFishCatalogStatus.Text = (_currentUiLanguage switch { "ru" => "Загружено голосов: ", "zh" => "已加载语音：", _ => "Voices loaded: " }) + _fishVoices.Count +
                    (_fishMore ? (_currentUiLanguage switch { "ru" => ". Каталог частичный — нажми «Ещё».", "zh" => "。可继续加载。", _ => ". Partial catalog; press More." }) : "");
                cmbFishAudioVoiceId.IsDropDownOpen = _fishVoices.Count > 0;
                btnFetchFishAudioVoices.IsEnabled = true;
                chkFishRegional.IsEnabled = true;
                cmbUiLanguage.IsEnabled = true;
                btnFishMore.IsEnabled = _fishMore;
                _fishLoading = false;
                CheckDirty();
            }
        }

        private static async Task<List<string>> FetchFishAudioVoiceIdsAsync(string apiKey)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.fish.audio/model?page_size=100");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await ModelsHttpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                string errorBody = body.Length > 300 ? body.Substring(0, 300) + "…" : body;
                throw new InvalidOperationException($"Fish Audio models endpoint returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
            }

            List<string> voices = ParseModelIds(body);
            if (voices.Count == 0)
                throw new InvalidOperationException("Fish Audio returned no voices.");
            return voices;
        }

        private async void BtnFetchElevenLabsVoices_Click(object sender, RoutedEventArgs e)
        {
            ApplyFormToSettings();
            string apiKey = _plugin.PluginSettings.ElevenLabsApiKey?.Trim();

            try
            {
                btnFetchElevenLabsVoices.IsEnabled = false;
                if (string.IsNullOrWhiteSpace(apiKey))
                    throw new InvalidOperationException("ElevenLabs API key is empty. Paste your key first.");

                List<string> voices = await FetchElevenLabsVoiceIdsAsync(apiKey);

                string currentVoice = cmbElevenLabsVoiceId.Text;
                cmbElevenLabsVoiceId.Items.Clear();
                foreach (string voice in voices)
                    cmbElevenLabsVoiceId.Items.Add(new ComboBoxItem { Content = voice });
                cmbElevenLabsVoiceId.Text = currentVoice;
                cmbElevenLabsVoiceId.IsDropDownOpen = true;
                CheckDirty();
                ShowStatus($"Loaded {voices.Count} ElevenLabs voices.", StatusKind.Success);
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to load ElevenLabs voices.", ex);
                ShowStatus(ex.Message, StatusKind.Error);
            }
            finally
            {
                btnFetchElevenLabsVoices.IsEnabled = true;
            }
        }

        private static async Task<List<string>> FetchElevenLabsVoiceIdsAsync(string apiKey)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.elevenlabs.io/v1/voices");
            request.Headers.Add("xi-api-key", apiKey);

            using var response = await ModelsHttpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                string errorBody = body.Length > 300 ? body.Substring(0, 300) + "…" : body;
                throw new InvalidOperationException($"ElevenLabs voices endpoint returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{errorBody}");
            }

            List<string> voices = ParseModelIds(body);
            if (voices.Count == 0)
                throw new InvalidOperationException("ElevenLabs returned no voices.");
            return voices;
        }

        private void CmbUiLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyLocalization(GetSelectedUiLanguage());
        }

        private void UpdateLlmProviderUi()
        {
            txtLlmApiUrl.ToolTip = _currentLlmProvider switch
            {
                "Azure OpenAI" => SttText("Введи HTTPS-адрес своего ресурса Azure OpenAI.", "Enter the HTTPS endpoint of your Azure OpenAI resource.", "请输入 Azure OpenAI 资源的 HTTPS 地址。"),
                "Amazon Bedrock" => SttText("Укажи регион AWS в адресе и используй API-ключ Bedrock.", "Set your AWS region in the URL and use a Bedrock API key.", "请在地址中设置 AWS 区域，并使用 Bedrock API 密钥。"),
                _ => null
            };
            txtLlmModelCustom.ToolTip = _currentLlmProvider == "Azure OpenAI"
                ? SttText("Введи имя развёртывания в Azure.", "Enter the Azure deployment name.", "请输入 Azure 部署名称。") : null;
            btnFetchModels.ToolTip = _currentLlmProvider == "Amazon Bedrock"
                ? SttText("Каталог моделей AWS для Bedrock Runtime", "AWS model catalog for Bedrock Runtime", "Bedrock Runtime 的 AWS 模型目录")
                : SttText("Загрузить модели с эндпоинта провайдера", "Load models from the provider endpoint", "从提供商端点加载模型列表");
            bool player2 = _currentLlmProvider == "Player2";
            panelPlayer2Config.Visibility = player2 ? Visibility.Visible : Visibility.Collapsed;
            txtLlmApiUrl.IsEnabled = true;
            cmbLlmModel.IsEnabled = !player2;
            txtLlmModelCustom.IsEnabled = !player2;
            txtLlmApiKey.IsEnabled = !player2;
            txtLlmApiKeyVisible.IsEnabled = !player2;
            btnToggleLlmApiUrlLock.IsEnabled = true;
            txtPlayer2KeyPlaceholder.Visibility = player2 ? Visibility.Visible : Visibility.Collapsed;
            txtPlayer2ModelPlaceholder.Visibility = player2 ? Visibility.Visible : Visibility.Collapsed;
            string provider = _currentLlmProvider;
            foreach (var btn in _llmProviderButtons)
            {
                bool isActive = string.Equals(btn.Tag?.ToString(), provider, StringComparison.OrdinalIgnoreCase);
                btn.Style = isActive ? (Style)FindResource("ProviderButtonActiveStyle") : (Style)FindResource("ProviderButtonStyle");
            }
        }

        private void UpdateTtsProviderUi()
        {
            string provider = _currentTtsProvider.Trim().ToLowerInvariant();

            panelElevenLabs.Visibility = provider == "elevenlabs" ? Visibility.Visible : Visibility.Collapsed;
            panelLocalWindows.Visibility = provider == "local windows" ? Visibility.Visible : Visibility.Collapsed;
            panelGoogle.Visibility = provider == "google" ? Visibility.Visible : Visibility.Collapsed;
            panelPolly.Visibility = provider == "polly" ? Visibility.Visible : Visibility.Collapsed;
            panelFishAudio.Visibility = provider == "fish audio" ? Visibility.Visible : Visibility.Collapsed;
            panelOpenAiTts.Visibility = provider == "openai" ? Visibility.Visible : Visibility.Collapsed;
            panelCustomTts.Visibility = provider == "custom" ? Visibility.Visible : Visibility.Collapsed;
            panelPlayer2Tts.Visibility = provider == "player2" ? Visibility.Visible : Visibility.Collapsed;

            foreach (var btn in _ttsProviderButtons)
            {
                bool isActive = string.Equals(btn.Tag?.ToString(), _currentTtsProvider, StringComparison.OrdinalIgnoreCase);
                btn.Style = isActive ? (Style)FindResource("ProviderButtonActiveStyle") : (Style)FindResource("ProviderButtonStyle");
            }

            switch (provider)
            {
                case "local windows":
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("local_windows");
                    break;
                case "google":
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("google");
                    break;
                case "polly":
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("polly");
                    break;
                case "fish audio":
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("fish_audio");
                    break;
                case "openai":
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("openai");
                    break;
                case "custom":
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("custom");
                    break;
                default:
                    txtTtsTestHint.Text = GetLocalizedTtsTestHint("elevenlabs");
                    break;
            }

            RefreshNarratorVoiceChoices();
            UpdateNarratorVoiceHint();
        }

        private void RefreshNarratorVoiceChoices()
        {
            System.Windows.Controls.TextSearch.SetTextPath(cmbNarratorVoice, "Tag");
            string current = cmbNarratorVoice.Text;
            cmbNarratorVoice.Items.Clear();

            ComboBox source = _currentTtsProvider?.Trim().ToLowerInvariant() switch
            {
                "google" => cmbGoogleVoiceName,
                "local windows" => cmbLocalWindowsVoiceName,
                "polly" => cmbPollyVoiceId,
                "fish audio" => cmbFishAudioVoiceId,
                "openai" => cmbOpenAiTtsVoice,
                "player2" => cmbPlayer2Voice,
                "custom" => null,
                _ => cmbElevenLabsVoiceId,
            };

            if (source != null)
            {
                foreach (var item in source.Items)
                {
                    string value = item is ComboBoxItem ci ? (ci.Tag?.ToString() ?? ci.Content?.ToString()) : item?.ToString();
                    if (!string.IsNullOrWhiteSpace(value))
                        cmbNarratorVoice.Items.Add(new ComboBoxItem { Content = item is ComboBoxItem original ? original.Content : value, Tag = value });
                }
            }

            cmbNarratorVoice.Text = current;
        }

        private void UpdateNarratorVoiceHint()
        {
            bool isRu = string.Equals(_currentUiLanguage, "ru", StringComparison.OrdinalIgnoreCase);
            bool isZh = string.Equals(_currentUiLanguage, "zh", StringComparison.OrdinalIgnoreCase);

            string provider = _currentTtsProvider?.Trim().ToLowerInvariant() ?? "elevenlabs";
            string hint = provider switch
            {
                "google" => isRu
                    ? "Имя голоса Google, например ru-RU-Wavenet-C или en-US-Neural2-F."
                    : isZh
                        ? "Google 语音名称，例如 ru-RU-Wavenet-C 或 en-US-Neural2-F。"
                        : "A Google voice name, e.g. ru-RU-Wavenet-C or en-US-Neural2-F.",
                "local windows" => isRu
                    ? "Название установленного голоса Windows из списка выше."
                    : isZh
                        ? "上方列表中的 Windows 已安装语音名称。"
                        : "An installed Windows voice name from the list above.",
                "polly" => isRu
                    ? "ID голоса Amazon Polly, например Penelope, Joanna."
                    : isZh
                        ? "Amazon Polly 语音 ID，例如 Penelope、Joanna。"
                        : "An Amazon Polly voice id, e.g. Penelope, Joanna.",
                "fish audio" => isRu
                    ? "ID голоса Fish Audio с fish.audio/discovery или из лупы в поле голоса питомца."
                    : isZh
                        ? "来自 fish.audio/discovery 或上方宠物语音的 Fish Audio 声音 ID。"
                        : "A Fish Audio voice ID from fish.audio/discovery or the pet voice magnifier list.",
                "openai" => isRu
                    ? "Имя голоса OpenAI: alloy, echo, fable, onyx, nova, shimmer."
                    : isZh
                        ? "OpenAI 声音名称：alloy、echo、fable、onyx、nova、shimmer。"
                        : "An OpenAI voice name: alloy, echo, fable, onyx, nova, shimmer.",
                "custom" => isRu
                    ? "Значение поля voice для твоего эндпоинта (формат OpenAI)."
                    : isZh
                        ? "你的端点 OpenAI 格式中 voice 字段的值。"
                        : "The voice field value your endpoint expects (OpenAI format).",
                _ => isRu
                    ? "ID голоса ElevenLabs из твоего аккаунта или Voice Lab."
                    : isZh
                        ? "来自你的账号或 Voice Lab 的 ElevenLabs 语音 ID。"
                        : "An ElevenLabs voice ID from your account or Voice Lab.",
            };

            string tail = isRu
                ? " Пусто = диктор не озвучивается."
                : isZh
                    ? " 留空则旁白不发音。"
                    : " Leave empty to skip voicing narration.";
            txtNarratorVoiceHint.Text = hint + tail;
        }

        private string GetLocalizedTtsTestHint(string provider)
        {
            bool isRu = string.Equals(_currentUiLanguage, "ru", StringComparison.OrdinalIgnoreCase);
            bool isZh = string.Equals(_currentUiLanguage, "zh", StringComparison.OrdinalIgnoreCase);

            return provider switch
            {
                "local_windows" => isRu
                    ? "Запускает локальный тест Windows TTS с выбранным системным голосом."
                    : isZh
                        ? "使用当前选中的系统语音执行本地 Windows TTS 测试。"
                        : "Runs a direct Windows local TTS test with the selected system voice.",
                "google" => isRu
                    ? "Запускает тест Google Cloud TTS с текущим API key и именем голоса."
                    : isZh
                        ? "使用当前 API key 和语音名称执行 Google Cloud TTS 测试。"
                        : "Runs a direct Google Cloud TTS test with the current API key and voice name.",
                "polly" => isRu
                    ? "Запускает тест Amazon Polly с текущим access key, регионом и voice id."
                    : isZh
                        ? "使用当前 access key、区域和 voice id 执行 Amazon Polly 测试。"
                        : "Runs a direct Amazon Polly test with the current access key, region, and voice id.",
                "fish_audio" => isRu
                    ? "Запускает тест Fish Audio с текущим API key, моделью и voice id."
                    : isZh
                        ? "使用当前 API key、模型和 voice id 执行 Fish Audio 测试。"
                        : "Runs a direct Fish Audio test with the current API key, model, and voice id.",
                "openai" => isRu
                    ? "Запускает тест OpenAI TTS с текущим API key, моделью и голосом."
                    : isZh
                        ? "使用当前 API key、模型和声音执行 OpenAI TTS 测试。"
                        : "Runs a direct OpenAI TTS test with the current API key, model, and voice.",
                "custom" => isRu
                    ? "Запускает тест вашего TTS-эндпоинта с текущими настройками."
                    : isZh
                        ? "使用当前设置直接测试你的 TTS 端点。"
                        : "Runs a direct test against your own TTS endpoint with the current settings.",
                _ => isRu
                    ? "Запускает тест ElevenLabs с текущим API key и voice id."
                    : isZh
                        ? "使用当前 API key 和 voice id 执行 ElevenLabs 测试。"
                        : "Runs a direct ElevenLabs voice test with the current API key and voice id."
            };
        }

        private string GetSelectedUiLanguage()
        {
            if (cmbUiLanguage.SelectedItem is ComboBoxItem item && item.Tag is string tag && !string.IsNullOrWhiteSpace(tag))
                return tag;

            return _currentUiLanguage;
        }

        private string GetSelectedTtsProvider()
        {
            return _currentTtsProvider;
        }

        private string GetSelectedLlmProvider()
        {
            return _currentLlmProvider;
        }

        private void SelectLlmProvider(string provider)
        {
            _currentLlmProvider = provider ?? "Groq";
            UpdateLlmProviderUi();
            LoadLlmProviderConfig(_currentLlmProvider);
        }

        private void SelectTtsProvider(string provider)
        {
            _currentTtsProvider = provider ?? "ElevenLabs";
            UpdateTtsProviderUi();
        }

        private void SelectImageGenProvider(string provider)
        {
            _currentImageGenProvider = provider ?? "LLM";
            UpdateImageGenProviderUi();
            LoadImageGenProviderConfig(_currentImageGenProvider);
        }

        private void UpdateImageGenProviderUi()
        {
            foreach (var btn in _imageGenProviderButtons)
            {
                if (btn.Tag is string tag)
                    btn.Style = tag == _currentImageGenProvider ? (Style)FindResource("ProviderButtonActiveStyle") : (Style)FindResource("ProviderButtonStyle");
            }
        }

        private void LoadImageGenProviderConfig(string provider)
        {
            bool isLlm = provider == "LLM";
            panelImageGenConfig.Visibility = isLlm ? Visibility.Collapsed : Visibility.Visible;
            panelImageGenModel.Visibility = isLlm ? Visibility.Collapsed : Visibility.Visible;

            if (isLlm)
            {
                txtImageGenApiUrl.Text = "";
                txtImageGenApiKey.Password = "";
                txtImageGenApiKeyVisible.Text = "";
            }
            else if (ImageGenProviderUrls.TryGetValue(provider, out var url))
            {
                txtImageGenApiUrl.Text = url;
            }

            bool imgUrlLocked = !isLlm && provider != "Custom";
            bool imgUrlEditable = isLlm || provider == "Custom" || _urlLockState.GetValueOrDefault("ImageGenApiUrl", false);
            txtImageGenApiUrl.IsReadOnly = !imgUrlEditable;
            txtImageGenApiUrl.Opacity = imgUrlEditable ? 1.0 : 0.6;
            icoImageGenApiUrlLock.Data = _urlLockState.GetValueOrDefault("ImageGenApiUrl", false) ? LockOpenGeo : LockClosedGeo;

            cmbImageGenModel.Items.Clear();
            string[] imgModels = null;
            bool hasImgModelPresets = !isLlm && ImageGenProviderModels.TryGetValue(provider, out imgModels) && imgModels.Length > 0;
            if (hasImgModelPresets)
            {
                foreach (var m in imgModels)
                    cmbImageGenModel.Items.Add(new ComboBoxItem { Content = m });
                cmbImageGenModel.SelectedIndex = 0;
            }
            cmbImageGenModel.Visibility = hasImgModelPresets ? Visibility.Visible : Visibility.Collapsed;
            txtImageGenModelCustom.Visibility = hasImgModelPresets ? Visibility.Collapsed : Visibility.Visible;
            SmartLolisBrandIcons.DecorateModels(cmbImageGenModel);

            bool needsApiKey = !isLlm && provider != "Pollinations";
            panelImageGenApiKey.Visibility = needsApiKey ? Visibility.Visible : Visibility.Collapsed;
            btnGetImageGenApiKey.Visibility = (needsApiKey && ImageGenProviderKeyUrls.TryGetValue(provider, out var keyUrl) && !string.IsNullOrEmpty(keyUrl)) ? Visibility.Visible : Visibility.Collapsed;
            btnImageGenModelsList.Visibility = (!isLlm && ImageGenProviderModelsUrls.TryGetValue(provider, out var modelsUrl) && !string.IsNullOrEmpty(modelsUrl)) ? Visibility.Visible : Visibility.Collapsed;

            LoadImageGenApiKey(provider);
        }

        private void LoadImageGenApiKey(string provider)
        {
            _plugin.PluginSettings.ImageGenProvider = provider;
            string key = _plugin.PluginSettings.GetImageGenApiKey();
            txtImageGenApiKey.Password = key ?? "";
            txtImageGenApiKeyVisible.Text = key ?? "";
        }

        private void BtnImgProv_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string provider)
            {
                SelectImageGenProvider(provider);
                CheckDirty();
            }
        }

        private void BtnGetImageGenApiKey_Click(object sender, RoutedEventArgs e)
        {
            if (ImageGenProviderKeyUrls.TryGetValue(_currentImageGenProvider, out var url) && !string.IsNullOrEmpty(url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Failed to open image gen API key URL.", ex);
                }
            }
        }

        private void BtnImageGenModelsList_Click(object sender, RoutedEventArgs e)
        {
            if (ImageGenProviderModelsUrls.TryGetValue(_currentImageGenProvider, out var url) && !string.IsNullOrEmpty(url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Failed to open image gen models list URL.", ex);
                }
            }
        }

        private void BtnTtsProv_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string provider)
            {
                _currentTtsProvider = provider;
                _plugin.PluginSettings.TtsProvider = provider;
                SelectTtsProvider(provider);
                CheckDirty();
            }
        }

        private void BtnGetTtsApiKey_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string provider)
            {
                if (TtsKeyUrls.TryGetValue(provider, out var url) && !string.IsNullOrEmpty(url))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        SmartLolisLog.Error("Failed to open TTS API key URL.", ex);
                    }
                }
            }
        }

        private void BtnGetVoiceId_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string provider)
            {
                if (TtsVoiceUrls.TryGetValue(provider, out var url) && !string.IsNullOrEmpty(url))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        SmartLolisLog.Error("Failed to open voice ID URL.", ex);
                    }
                }
            }
        }

        private void SelectUiLanguage(string language)
        {
            foreach (var item in cmbUiLanguage.Items)
            {
                if (item is ComboBoxItem comboItem &&
                    string.Equals(comboItem.Tag?.ToString(), language, StringComparison.OrdinalIgnoreCase))
                {
                    cmbUiLanguage.SelectedItem = comboItem;
                    ApplyLocalization(language);
                    return;
                }
            }

            ApplyLocalization("ru");
        }

        private string _currentSttProvider = "Windows";
        private readonly SmartLolisSpeechInput _sttTest = new();
        private bool _sttTestRunning;

        private void ReadSttSettings(SmartLolisSettings settings)
        {
            settings.SttProvider = _currentSttProvider;
            settings.OpenAiSttApiKey = pwdSttOpenAi.Password.Trim();
            settings.GroqSttApiKey = pwdSttGroq.Password.Trim();
            settings.VoskModelFolder = txtVoskFolder.Text.Trim();
        }

        private void BtnSttProvider_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: string provider }) return;
            _currentSttProvider = provider;
            txtSttTestResult.Visibility = Visibility.Collapsed;
            UpdateSttUi();
            CheckDirty();
        }

        private void UpdateSttUi()
        {
            if (panelSttVosk == null) return;
            string provider = _currentSttProvider;
            foreach (Button button in panelSttProviders.Children)
                button.Style = (Style)FindResource(Equals(button.Tag, provider) ? "ProviderButtonActiveStyle" : "ProviderButtonStyle");
            panelSttOpenAi.Visibility = provider == "OpenAI" ? Visibility.Visible : Visibility.Collapsed;
            panelSttGroq.Visibility = provider == "Groq" ? Visibility.Visible : Visibility.Collapsed;
            panelSttVosk.Visibility = provider == "Vosk" ? Visibility.Visible : Visibility.Collapsed;
            txtSttTitle.Text = _currentUiLanguage switch { "ru" => "ГОЛОСОВОЙ ВВОД", "zh" => "语音输入", _ => "VOICE INPUT" };
            txtSttTestHint.Text = SttText("Результат теста появится вверху окна и не отправится в чат.", "Test results appear at the top and are not sent to chat.", "测试结果显示在窗口顶部，不会发送到聊天。");
            UpdateSttTestButton();
            txtVoskFolderLabel.Text = _currentUiLanguage switch { "ru" => "Папка модели Vosk", "zh" => "Vosk 模型文件夹", _ => "Vosk model folder" };
            btnVoskFolder.Content = _currentUiLanguage switch { "ru" => "Выбрать папку...", "zh" => "选择文件夹...", _ => "Choose folder..." };
            btnVoskModels.Content = _currentUiLanguage switch { "ru" => "↗ Модели Vosk", "zh" => "↗ Vosk 模型", _ => "↗ Vosk models" };
            string model = provider == "OpenAI" ? "whisper-1" : "whisper-large-v3-turbo";
            txtSttHint.Text = (provider, _currentUiLanguage) switch
            {
                ("Player2", _) => SttText("Запусти Player2. Используются адрес и Game Client ID из настроек Player2, отдельный API-ключ не нужен. Нажми микрофон для записи и ещё раз для распознавания.", "Run Player2. Uses the configured Player2 address and Game Client ID; no separate API key is needed. Click the mic to record, then again to transcribe.", "请运行 Player2。使用已配置的 Player2 地址和 Game Client ID，无需单独的 API 密钥。点击麦克风录音，再点一次识别。"),
                ("Windows", "ru") => "Микрофон открывает голосовой ввод Windows (Win+H), как раньше.",
                ("Windows", "zh") => "麦克风按钮启动 Windows 语音输入 (Win+H)。",
                ("Windows", _) => "The microphone button opens Windows voice typing (Win+H).",
                ("Vosk", "ru") => "Выбери распакованную модель нужного языка. Нажми микрофон для записи, ещё раз для распознавания. Аудио обрабатывается локально.",
                ("Vosk", "zh") => "选择已解压的语言模型。点击麦克风录音，再点一次识别。音频在本地处理。",
                ("Vosk", _) => "Select an extracted model for your language. Click the mic to record, then click again to transcribe locally.",
                (_, "ru") => $"Нажми микрофон для записи и ещё раз для отправки аудио в {provider} ({model}). Используется отдельный ключ STT.",
                (_, "zh") => $"点击麦克风录音，再点一次将音频发送到 {provider} ({model})。使用独立的 STT 密钥。",
                _ => $"Click the mic to record, then again to send audio to {provider} ({model}). Uses a separate STT API key."
            };
        }

        private string SttText(string ru, string en, string zh) => _currentUiLanguage == "ru" ? ru : _currentUiLanguage == "zh" ? zh : en;

        private void UpdateSttTestButton()
        {
            btnTestStt.IsEnabled = !_sttTestRunning || _sttTest.IsRecording;
            btnTestStt.Content = !_sttTestRunning ? SttText("ТЕСТ SST", "TEST SST", "测试 SST")
                : _sttTest.IsRecording ? SttText("ЗАВЕРШИТЬ ЗАПИСЬ", "FINISH RECORDING", "完成录音")
                : SttText("РАСПОЗНАВАНИЕ…", "RECOGNIZING…", "正在识别…");
        }

        private async void BtnTestStt_Click(object sender, RoutedEventArgs e)
        {
            if (_sttTestRunning) { _sttTest.Stop(); return; }
            string provider = _currentSttProvider;
            txtSttTestResult.Clear();
            txtSttTestResult.Visibility = provider == "Windows" ? Visibility.Visible : Visibility.Collapsed;
            _sttTestRunning = true;
            panelSttProviders.IsEnabled = false;
            try
            {
                if (provider == "Windows")
                {
                    UpdateSttTestButton();
                    txtSttTestResult.Focus();
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Input);
                    if (txtSttTestResult.IsKeyboardFocused) SmartLolisTalkBox.SendWinH();
                    else ShowStatus(SttText("Не удалось активировать поле диктовки.", "Could not focus the dictation field.", "无法聚焦听写输入框。"), StatusKind.Error);
                    return;
                }
                var settings = new SmartLolisSettings();
                ReadSttSettings(settings);
                settings.Player2GameId = txtPlayer2GameId.Text.Trim();
                settings.Player2ApiUrl = _currentLlmProvider == "Player2" ? txtLlmApiUrl.Text.Trim() : _plugin.PluginSettings.Player2ApiUrl;
                var recording = _sttTest.RecordAsync(settings, UpdateSttTestButton);
                UpdateSttTestButton();
                string text = await recording;
                if (string.IsNullOrWhiteSpace(text)) ShowStatus(SttText("Речь не распознана.", "No speech recognized.", "未识别到语音。"), StatusKind.Warning);
                else ShowStatus(text, StatusKind.Success);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { ShowStatus(ex.Message, StatusKind.Error); }
            finally
            {
                _sttTestRunning = false;
                panelSttProviders.IsEnabled = true;
                UpdateSttTestButton();
            }
        }

        private void SttWindowsTest_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_currentSttProvider == "Windows" && sender is TextBox box && !string.IsNullOrWhiteSpace(box.Text))
                ShowStatus(box.Text, StatusKind.Success);
        }

        protected override void OnClosed(EventArgs e)
        {
            _sttTest.Cancel();
            base.OnClosed(e);
        }

        private void BtnVoskFolder_Click(object sender, RoutedEventArgs e)
        {
            var picker = new Microsoft.Win32.OpenFolderDialog();
            if (System.IO.Directory.Exists(txtVoskFolder.Text)) picker.InitialDirectory = txtVoskFolder.Text;
            if (picker.ShowDialog(this) == true) txtVoskFolder.Text = picker.FolderName;
        }

        private void BtnVoskModels_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("https://alphacephei.com/vosk/models") { UseShellExecute = true }); }
            catch (Exception ex) { ShowStatus(ex.Message, StatusKind.Error); }
        }

        private void ApplyLocalization(string language)
        {
            _currentUiLanguage = string.IsNullOrWhiteSpace(language) ? "ru" : language;
            Dictionary<string, string> text = _currentUiLanguage switch
            {
                "en" => BuildEnglishText(),
                "zh" => BuildChineseText(),
                _ => BuildRussianText()
            };

            Title = text["window_title"];
            txtHeaderTitle.Text = text["header_title"];
            txtHeaderSubtitle1.Text = text["header_subtitle_1"];
            txtHeaderSubtitle2.Text = text["header_subtitle_2"];
            txtUiLanguageLabel.Text = text["language_label"];
            txtTextSectionTitle.Text = text["text_section_title"];
            txtTextToggleLabel.Text = text["text_toggle_label"];
            txtLlmProviderLabel.Text = text["llm_provider_label"];
            txtLlmProviderHint.Text = text["llm_provider_hint"];
            txtLlmApiUrlLabel.Text = text["llm_api_url_label"];
            txtLlmApiKeyLabel.Text = text["llm_api_key_label"];
            txtLlmApiKeyHint.Text = text["llm_api_key_hint"];
            txtLlmModelLabel.Text = text["llm_model_label"];
            txtLlmModelHint.Text = text["llm_model_hint"];
            btnGetApiKey.Content = text["get_key_button"];
            btnModelsList.Content = text["models_list_button"];
            btnImageGenModelsList.Content = text["models_list_button"];
            btnFetchModels.ToolTip = text["fetch_models_hint"];
            btnFetchFishAudioVoices.ToolTip = text["fetch_models_hint"];
            txtFishGlobal.Text = _currentUiLanguage switch { "ru" => "Все языки", "zh" => "所有语言", _ => "Worldwide" };
            txtFishRegional.Text = _currentUiLanguage switch { "ru" => "По языку", "zh" => "按语言", _ => "By language" };
            itemFishLanguageAuto.Content = (_currentUiLanguage switch { "ru" => "Авто (Windows)", "zh" => "自动 (Windows)", _ => "Auto (Windows)" }) + " · " + System.Globalization.CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
            txtProviderIconsLabel.Text = _currentUiLanguage switch { "ru" => "Иконки", "zh" => "图标", _ => "Icons" };
            txtPlayer2Hint.Text = _currentUiLanguage switch { "ru" => "Player2: запусти приложение, войди и выбери модель там. Нужен собственный публичный Game Client ID из player2.game/profile/developer, не API-ключ. Потоковый вывод отключается для этого провайдера.", "zh" => "Player2：启动应用并登录，在应用中选择模型。输入你自己的公开 Game Client ID（非 API 密钥），本集成使用非流式回复。", _ => "Player2: run the app, sign in and choose the model there. Enter your own public Game Client ID from player2.game/profile/developer, not an API key. Replies are non-streaming." };
            txtPlayer2VoiceHint.Text = _currentUiLanguage switch { "ru" => "Используется Game Client ID из блока LLM выше. Пустой голос — автоматический выбор Player2.", "zh" => "使用上方 LLM 区域的 Game Client ID，语音留空时自动选择。", _ => "Uses the Game Client ID in the LLM section above. Empty voice = automatic Player2 selection." };
            btnPlayer2Voices.Content = _currentUiLanguage switch { "ru" => "Загрузить голоса", "zh" => "加载语音", _ => "Load voices" };
            txtPlayer2KeyPlaceholder.Text = _currentUiLanguage switch { "ru" => "Заполнять не нужно", "zh" => "无需填写", _ => "Not required" };
            txtPlayer2ModelPlaceholder.Text = _currentUiLanguage switch { "ru" => "Заполнять не нужно — выбор в Player2", "zh" => "无需填写，请在 Player2 中选择", _ => "Not required — selected in Player2" };
            btnFishMore.Content = _currentUiLanguage switch { "ru" => "Ещё", "zh" => "更多", _ => "More" };
            btnFetchElevenLabsVoices.ToolTip = text["fetch_models_hint"];
            btnGetElevenLabsKey.Content = text["get_key_button"];
            btnGetGoogleKey.Content = text["get_key_button"];
            btnGetPollyKey.Content = text["get_key_button"];
            btnGetFishAudioKey.Content = text["get_key_button"];
            btnGetOpenAiTtsKey.Content = text["get_key_button"];
            btnGetElevenLabsVoice.Content = text["get_voice_button"];
            btnGetFishAudioVoice.Content = text["get_voice_button"];
            btnTestLlm.Content = text["test_llm"];
            txtVoiceSectionTitle.Text = text["voice_section_title"];
            txtTtsToggleLabel.Text = text["tts_toggle_label"];
            txtTtsProviderLabel.Text = text["tts_provider_label"];
            txtTtsProviderHint.Text = text["tts_provider_hint"];
            txtTtsVolumeLabel.Text = text["tts_volume_label"];
            txtStereoPanLabel.Text = _currentUiLanguage switch { "ru" => "Стереопанорама голоса", "zh" => "语音立体声定位", _ => "Stereo voice positioning" };
            txtStereoPanHint.Text = _currentUiLanguage switch { "ru" => "Голос смещается в левый или правый динамик вслед за питомцем на его мониторе. В центре — баланс. Нужны стереодинамики или наушники. Local Windows остаётся по центру.", "zh" => "语音随宠物在所在显示器上的水平位置向左或右偏移，居中时保持平衡。需要立体声扬声器或耳机；Local Windows 语音保持居中。", _ => "Voice shifts left or right with the pet's position on its monitor; centered pet = balanced audio. Requires stereo speakers or headphones. Local Windows speech stays centered." };
            chkNarrator.Content = text["narrator_toggle"];
            chkNarrator.ToolTip = text["narrator_hint"];
            txtNarratorTitle.Text = text["narrator_panel_title"];
            txtNarratorVoiceLabel.Text = text["narrator_voice_label"];
            btnTestTts.Content = text["test_tts"];
            btnTtsElevenLabs.Content = "ElevenLabs";
            btnTtsLocalWindows.Content = _currentUiLanguage switch
            {
                "ru" => "Локальный Windows",
                "zh" => "本地 Windows",
                _ => "Local Windows"
            };
            btnTtsGoogle.Content = "Google";
            btnTtsPolly.Content = "Polly";
            btnTtsFishAudio.Content = "Fish Audio";
            btnTtsOpenAI.Content = "OpenAI";
            btnTtsCustom.Content = _currentUiLanguage switch
            {
                "ru" => "Свой",
                "zh" => "自定义",
                _ => "Custom"
            };
            txtFishAudioApiKeyLabel.Text = text["fish_audio_api_key_label"];
            txtFishAudioApiKeyHint.Text = text["fish_audio_api_key_hint"];
            txtFishAudioModelLabel.Text = text["fish_audio_model_label"];
            txtFishAudioModelHint.Text = text["fish_audio_model_hint"];
            txtFishAudioVoiceIdLabel.Text = text["fish_audio_voice_id_label"];
            txtFishAudioVoiceIdHint.Text = text["fish_audio_voice_id_hint"];
            txtOpenAiTtsApiKeyLabel.Text = text["openai_tts_api_key_label"];
            txtOpenAiTtsApiKeyHint.Text = text["openai_tts_api_key_hint"];
            txtOpenAiTtsModelLabel.Text = text["openai_tts_model_label"];
            txtOpenAiTtsModelHint.Text = text["openai_tts_model_hint"];
            txtOpenAiTtsVoiceLabel.Text = text["openai_tts_voice_label"];
            txtOpenAiTtsVoiceHint.Text = text["openai_tts_voice_hint"];
            txtCustomTtsApiUrlLabel.Text = text["custom_tts_api_url_label"];
            txtCustomTtsApiUrlHint.Text = text["custom_tts_api_url_hint"];
            txtCustomTtsApiKeyLabel.Text = text["custom_tts_api_key_label"];
            txtCustomTtsApiKeyHint.Text = text["custom_tts_api_key_hint"];
            txtCustomTtsModelLabel.Text = text["custom_tts_model_label"];
            txtCustomTtsModelHint.Text = text["custom_tts_model_hint"];
            txtCustomTtsVoiceIdLabel.Text = text["custom_tts_voice_id_label"];
            txtCustomTtsVoiceIdHint.Text = text["custom_tts_voice_id_hint"];
            btnProvCustom.Content = _currentUiLanguage switch
            {
                "ru" => "Свой",
                "zh" => "自定义",
                _ => "Custom"
            };
            btnImgProvLLM.Content = _currentUiLanguage switch
            {
                "ru" => "Текущий LLM",
                "zh" => "当前LLM",
                _ => "LLM"
            };
            btnImgProvCustom.Content = _currentUiLanguage switch
            {
                "ru" => "Свой",
                "zh" => "自定义",
                _ => "Custom"
            };
            txtElevenLabsApiKeyLabel.Text = text["elevenlabs_api_key_label"];
            txtElevenLabsApiKeyHint.Text = text["elevenlabs_api_key_hint"];
            txtElevenLabsVoiceIdLabel.Text = text["elevenlabs_voice_id_label"];
            txtElevenLabsVoiceIdHint.Text = text["elevenlabs_voice_id_hint"];
            txtGoogleApiKeyLabel.Text = text["google_api_key_label"];
            txtGoogleApiKeyHint.Text = text["google_api_key_hint"];
            txtGoogleVoiceNameLabel.Text = text["google_voice_name_label"];
            txtGoogleVoiceNameHint.Text = text["google_voice_name_hint"];
            txtLocalWindowsVoiceLabel.Text = text["local_windows_voice_label"];
            txtLocalWindowsVoiceHint.Text = text["local_windows_voice_hint"];
            txtPollyAccessKeyLabel.Text = text["polly_access_key_label"];
            txtPollyAccessKeyHint.Text = text["polly_access_key_hint"];
            txtPollySecretKeyLabel.Text = text["polly_secret_key_label"];
            txtPollyRegionLabel.Text = text["polly_region_label"];
            txtPollyRegionHint.Text = text["polly_region_hint"];
            txtPollyVoiceIdLabel.Text = text["polly_voice_id_label"];
            txtPollyVoiceIdHint.Text = text["polly_voice_id_hint"];
            txtBehaviorSectionTitle.Text = text["behavior_title"];
            chkStreaming.Content = text["streaming_toggle"];
            chkStreaming.ToolTip = text["streaming_toggle_tooltip"];
            chkCommandMode.Content = text["command_mode_toggle"];
            chkCommandMode.ToolTip = text["command_mode_toggle_tooltip"];
            chkVision.Content = text["vision_toggle"];
            chkVision.ToolTip = text["vision_toggle_tooltip"];
            chkSelfManagement.Content = text["self_management_toggle"];
            chkSelfManagement.ToolTip = text["self_management_toggle_tooltip"];
            chkImageGen.Content = text["image_gen_toggle"];
            chkImageGen.ToolTip = text["image_gen_toggle_tooltip"];
            chkPcControl.Content = text["jarvis_toggle"];
            chkPcControl.ToolTip = text["jarvis_toggle_tooltip"];
            txtJarvisTitle.Text = _currentUiLanguage switch { "ru" => "РЕЖИМ ДЖАРВИСА", "zh" => "贾维斯模式", _ => "JARVIS MODE" };
            txtJarvisHint.Text = _currentUiLanguage switch { "ru" => "Попроси открыть сайт или установленную программу: «открой ютуб», «запусти фотошоп». Программы ищутся в меню «Пуск»; неизвестная цель открывается в поиске браузера. Режим не выполняет произвольные команды и не меняет файлы.", "zh" => "请求打开网站或已安装程序，例如 YouTube 或 Photoshop。程序从开始菜单查找，未知目标会在浏览器中搜索。不执行任意命令或修改文件。", _ => "Ask to open a website or installed program, such as YouTube or Photoshop. Programs are found in the Start Menu; unknown targets open a browser search. This mode does not run arbitrary commands or modify files." };
            chkCoding.Content = _currentUiLanguage switch { "ru" => "Вайб кодинг", "zh" => "氛围编程", _ => "Vibe coding" };
            txtCodingTitle.Text = _currentUiLanguage switch { "ru" => "ВАЙБ КОДИНГ", "zh" => "氛围编程", _ => "VIBE CODING" };
            chkCoding.ToolTip = _currentUiLanguage switch { "ru" => "Запуск VS Code и выбранного проекта, в том числе по просьбе в чате.", "zh" => "启动 VS Code 和所选项目，也支持聊天请求。", _ => "Launch VS Code and your selected project, including on chat requests." };
            btnCodingProject.Content = _currentUiLanguage switch { "ru" => "Открыть проект...", "zh" => "打开项目...", _ => "Open project..." };
            txtCodingFolderLabel.Text = _currentUiLanguage switch { "ru" => "Выбранный проект", "zh" => "所选项目", _ => "Selected project" };
            cmbCodingActivity.ToolTip = _currentUiLanguage switch { "ru" => "Занятие питомца во время вайб-кодинга", "zh" => "编程时宠物的活动", _ => "Pet activity during vibe coding" };
            txtCodingActivityLabel.Text = _currentUiLanguage switch { "ru" => "Занятие при разработке", "zh" => "开发时的活动", _ => "Activity during development" };
            chkCodingActivity.ToolTip = _currentUiLanguage switch { "ru" => "Запускать выбранное занятие во время создания файлов", "zh" => "创建文件时开始所选活动", _ => "Start the selected activity while creating files" };
            txtObserveVsCodeLabel.Text = SttText("Замечать работу в VS Code", "Notice VS Code activity", "留意 VS Code 工作状态");
            txtObserveVsCodeHint.Text = SttText("Питомец иногда комментирует работу в активном VS Code, даже в других проектах. Модель получает только сигнал активности, без кода, скриншотов и переписки Kilo. Не чаще раза в 15 минут.", "The pet occasionally reacts to activity in foreground VS Code, including other projects. The model receives only an activity signal, not code, screenshots or Kilo chats. At most once every 15 minutes.", "宠物偶尔会评论前台 VS Code 中的活动，也适用于其他项目。只向模型发送活动信号，不发送代码、截图或 Kilo 聊天。最多每 15 分钟一次。");
            txtCodingHint.Text = _currentUiLanguage switch { "ru" => "Для режима нужны установленная программа VS Code и расширение Kilo Code в ней. Выбери проект и попроси питомца создать файл: после подтверждения он займётся копирайтингом, а код появится в VS Code. Используются текущие URL, ключ и модель чата Smart Lolis; модель должна поддерживать инструменты. Без перезаписи и выполнения команд. Лимит: 20 файлов / 1 МБ / 5 минут.", "zh" => "需要安装 VS Code 及其中的 Kilo Code 扩展。选择项目并请求宠物创建文件：确认后宠物开始文案工作，代码将在 VS Code 中显示。使用 Smart Lolis 当前聊天 URL、密钥和模型（需支持工具调用）。不覆盖文件或执行命令。限制：20 个文件 / 1 MB / 5 分钟。", _ => "Requires VS Code and the Kilo Code extension installed in it. Select a project and ask the pet to create a file: after confirmation, the pet does Copywriting and the code appears in VS Code. Uses the current Smart Lolis chat URL, key and model (tool calls required). No overwrites or command execution. Limit: 20 files / 1 MB / 5 minutes." };
            txtImageGenTitle.Text = text["image_gen_title"];
            txtImageGenHint.Text = text["image_gen_hint"];
            txtImageGenProviderLabel.Text = text["image_gen_provider_label"];
            txtImageGenApiUrlLabel.Text = text["image_gen_api_url_label"];
            txtImageGenApiKeyLabel.Text = text["image_gen_api_key_label"];
            txtImageGenModelLabel.Text = text["image_gen_model_label"];
            txtImageGenModelHint.Text = text["image_gen_model_hint"];
            txtImageGenSizeLabel.Text = text["image_gen_size_label"];
            txtImageGenStyleLabel.Text = text["image_gen_style_label"];
            txtImageGenStyleHint.Text = text["image_gen_style_hint"];
            chkVoiceInputButton.Content = text["voice_input_toggle"];
            UpdateSttUi();
            chkVoiceInputButton.ToolTip = text["voice_input_toggle_tooltip"];
            chkAutoMemoryCompression.Content = text["auto_memory_compression_toggle"];
            chkAutoMemoryCompression.ToolTip = text["auto_memory_compression_toggle_tooltip"];
            chkInitiative.Content = text["initiative_toggle"];
            chkInitiative.ToolTip = text["initiative_toggle_tooltip"];
            txtInitiativeIntervalLabel.Text = text["initiative_interval_label"];
            txtInitiativeIntervalHint.Text = text["initiative_interval_hint"];
            txtInitiativeIntervalInfo.Text = text["initiative_interval_info"];
            txtCompressionThresholdLabel.Text = text["compression_threshold_label"];
            txtCompressionThresholdHint.Text = text["compression_threshold_hint"];
            txtCompressionThresholdInfo.Text = text["compression_threshold_info"];
            txtCommandModeTitle.Text = text["command_mode_title"];
            btnCommandInfo.Content = text["info_button"];
            txtCommandModeHint.Text = text["command_mode_hint"];
            txtVisionTitle.Text = text["vision_title"];
            txtVisionHint.Text = text["vision_hint"];
            txtVisionTriggerTitle.Text = text["vision_trigger_title"];
            txtVisionTriggerWords.Text = text["vision_trigger_words"];
            txtVisionManualLabel.Text = text["vision_manual_label"];
            txtVisionAutoLabel.Text = text["vision_auto_label"];
            txtCommandExample1.Text = text["command_example_1"];
            txtCommandExample2.Text = text["command_example_2"];
            txtCommandExample3.Text = text["command_example_3"];
            txtCommandExample4.Text = text["command_example_4"];
            txtMaxTokensLabel.Text = text["max_tokens_label"];
            txtMaxHistoryLabel.Text = text["max_history_label"];
            txtSystemPromptLabel.Text = text["system_prompt_label"];
            txtSystemPromptHint.Text = text["system_prompt_hint"];
            btnOpenConsole.Content = text["open_console"];
            btnChatHistory.Content = text["chat_history"];
            btnReset.Content = text["reset"];
            btnSave.Content = text["save"];
            btnCancel.Content = text["cancel"];
            UpdateLlmProviderUi();
            UpdateTtsProviderUi();
            foreach (var button in _llmProviderButtons.Concat(_ttsProviderButtons).Concat(_imageGenProviderButtons).Concat(panelSttProviders.Children.OfType<Button>()))
                SmartLolisBrandIcons.Decorate(button);
            SmartLolisBrandIcons.DecorateModels(cmbOpenAiTtsModel);
            SmartLolisBrandIcons.DecorateModels(cmbImageGenModel);
        }

        private static Dictionary<string, string> BuildRussianText() => new()
        {
            ["window_title"] = "Smart Lolis Settings",
            ["header_title"] = "SMART LOLIS",
            ["header_subtitle_1"] = "Умный чат для VPet: диалог, голосовой ввод, команды и озвучка.",
            ["header_subtitle_2"] = "Настрой текст, голос и поведение AI-компаньона.",
                ["language_label"] = "ЯЗЫК",
            ["text_section_title"] = "TEXT",
            ["text_toggle_label"] = "LLM",
            ["llm_provider_label"] = "Провайдер текста",
            ["llm_provider_hint"] = "Выбери, какой сервис будет генерировать ответы.",
            ["llm_api_url_label"] = "API URL",
            ["llm_api_key_label"] = "API Key",
            ["llm_api_key_hint"] = "Ключ для выбранного провайдера.",
            ["llm_model_label"] = "Модель",
            ["llm_model_hint"] = "ID модели для выбранного провайдера. Нажми на лупу в поле, чтобы загрузить актуальный список моделей.",
            ["fetch_models_hint"] = "Загрузить актуальные модели с эндпоинта провайдера",
            ["get_key_button"] = "↗ Получить ключ",
            ["models_list_button"] = "Модели",
            ["get_voice_button"] = "↗ Получить голос",
            ["test_llm"] = "TEST LLM",
            ["voice_section_title"] = "VOICE",
            ["tts_toggle_label"] = "TTS",
            ["tts_provider_label"] = "Провайдер голоса",
            ["tts_provider_hint"] = "Выбери, какой сервис будет озвучивать ответы.",
            ["tts_volume_label"] = "Громкость",
            ["narrator_toggle"] = "Режим диктора",
            ["narrator_hint"] = "Речь питомца озвучивается основным голосом, а описания действий в *звёздочках* (например, *Замирает от удивления*) — отдельным голосом диктора. Когда режим выключен, ИИ не добавляет описания, а звёздочки не озвучиваются.",
            ["narrator_voice_label"] = "Голос диктора",
            ["narrator_panel_title"] = "ДИКТОР",
            ["test_tts"] = "TEST TTS",
            ["elevenlabs_api_key_label"] = "ElevenLabs API Key",
            ["elevenlabs_api_key_hint"] = "Нужен только для озвучки через ElevenLabs.",
            ["elevenlabs_voice_id_label"] = "ElevenLabs Voice ID",
            ["elevenlabs_voice_id_hint"] = "Вставь точный идентификатор голоса ElevenLabs, а не отображаемое имя.",
            ["google_api_key_label"] = "Google API Key",
            ["google_api_key_hint"] = "Включи Google Cloud Text-to-Speech и вставь свой API key.",
            ["google_voice_name_label"] = "Google Voice Name",
            ["google_voice_name_hint"] = "Пример: ru-RU-Standard-A или en-US-Standard-C.",
            ["local_windows_voice_label"] = "Голос Windows",
            ["local_windows_voice_hint"] = "Выбери один из установленных голосов Windows или впиши имя вручную. Оставь пустым для голоса по умолчанию.",
            ["polly_access_key_label"] = "Polly Access Key",
            ["polly_access_key_hint"] = "AWS access key для Amazon Polly.",
            ["polly_secret_key_label"] = "Polly Secret Key",
            ["polly_region_label"] = "Polly Region",
            ["polly_region_hint"] = "Пример: us-east-1",
            ["polly_voice_id_label"] = "Polly Voice ID",
            ["polly_voice_id_hint"] = "Пример: Tatyana, Maxim, Joanna.",
            ["fish_audio_api_key_label"] = "Fish Audio API Key",
            ["fish_audio_api_key_hint"] = "Создай API key на fish.audio/app/api-keys.",
            ["fish_audio_model_label"] = "Fish Audio Model",
            ["fish_audio_model_hint"] = "Необязательно. Пусто = модель по умолчанию на сервере.",
            ["fish_audio_voice_id_label"] = "Fish Audio Voice ID",
            ["fish_audio_voice_id_hint"] = "ID голоса с fish.audio/discovery. Пресеты: teto, Raiden Shogun, Hatsune Miku (женские голоса). Пусто = голос по умолчанию.",
            ["openai_tts_api_key_label"] = "OpenAI API Key",
            ["openai_tts_api_key_hint"] = "OpenAI API key с доступом к text-to-speech.",
            ["openai_tts_model_label"] = "OpenAI Model",
            ["openai_tts_model_hint"] = "Пример: tts-1, tts-1-hd, gpt-4o-mini-tts.",
            ["openai_tts_voice_label"] = "OpenAI Voice",
            ["openai_tts_voice_hint"] = "Пример: alloy, echo, fable, onyx, nova, shimmer.",
            ["custom_tts_api_url_label"] = "API URL",
            ["custom_tts_api_url_hint"] = "Полный URL твоего TTS-эндпоинта (формат запроса OpenAI /audio/speech).",
            ["custom_tts_api_key_label"] = "API Key",
            ["custom_tts_api_key_hint"] = "Отправляется как Bearer-токен. Оставь пустым для сервисов без авторизации.",
            ["custom_tts_model_label"] = "Модель",
            ["custom_tts_model_hint"] = "ID модели, который отправляется на твой эндпоинт. Пусто = поле не отправляется.",
            ["custom_tts_voice_id_label"] = "Voice ID",
            ["custom_tts_voice_id_hint"] = "Голос, который отправляется на твой эндпоинт. Пусто = поле не отправляется.",
            ["behavior_title"] = "ПОВЕДЕНИЕ",
            ["streaming_toggle"] = "Потоковый ответ",
            ["streaming_toggle_tooltip"] = "Отображать ответ LLM по мере генерации, а не целиком в конце.",
            ["command_mode_toggle"] = "Командный режим",
            ["command_mode_toggle_tooltip"] = "Распознавать команды в чате: работа, учёба, игра, еда, стоп.",
            ["vision_toggle"] = "Скриншоты",
            ["vision_toggle_tooltip"] = "Отправлять скриншоты экрана в LLM для анализа. Требуется модель с поддержкой vision.",
            ["self_management_toggle"] = "Самоуправление",
            ["self_management_toggle_tooltip"] = "Позволяет LLM самостоятельно запускать и останавливать занятия питомца в зависимости от контекста разговора.",
            ["image_gen_toggle"] = "Генерация картинок",
            ["image_gen_toggle_tooltip"] = "Позволяет LLM рисовать картинки по запросу. Использует API-ключ текущего LLM-провайдера.",
            ["jarvis_toggle"] = "Режим Джарвиса",
            ["jarvis_toggle_tooltip"] = "Управление компьютером: питомец открывает сайты и запускает установленные программы по просьбе — «открой ютуб», «запусти фотошоп», «open github».",
            ["image_gen_title"] = "ГЕНЕРАЦИЯ КАРТИНОК",
            ["image_gen_hint"] = "Выберите провайдера генерации. LLM — использует текущий LLM-провайдер. Требуется модель с поддержкой генерации.",
            ["image_gen_provider_label"] = "Провайдер",
            ["image_gen_api_url_label"] = "API URL",
            ["image_gen_api_key_label"] = "API Key",
            ["image_gen_model_label"] = "Модель",
            ["image_gen_model_hint"] = "Например: dall-e-3, FLUX.1-schnell.",
            ["image_gen_size_label"] = "Размер",
            ["image_gen_style_label"] = "Промпт стиля",
            ["image_gen_style_hint"] = "Необязательно. Добавляется к каждому запросу. Например: милый аниме-стиль, акварель, мягкие цвета.",
            ["vision_title"] = "СКРИНШОТЫ",
            ["vision_hint"] = "Требуется модель с поддержкой vision, способная обрабатывать изображения.",
            ["vision_trigger_title"] = "Слова-триггеры:",
            ["vision_manual_label"] = "Ручные скриншоты",
            ["vision_auto_label"] = "Автоматика по контексту/надобности",
            ["vision_trigger_words"] = "скриншот, сделай скриншот, опиши что видишь, что на экране / screenshot, describe what you see, what's on screen / 截图, 截屏",
            ["vision_confirm_message"] = "Скриншоты экрана отправляются выбранному LLM-провайдеру в настройках. Разработчик мода не несёт ответственности за обработку изображений сторонними сервисами. Принимая, вы берёте ответственность на себя.",
            ["voice_input_toggle"] = "Кнопка голосового ввода",
            ["voice_input_toggle_tooltip"] = "Показать кнопку микрофона. Способ распознавания выбирается в блоке STT.",
            ["auto_memory_compression_toggle"] = "Автосжатие памяти",
            ["auto_memory_compression_toggle_tooltip"] = "Автоматически сжимать старые сообщения в сводку при достижении порога.",
            ["initiative_toggle"] = "Инициатива",
            ["initiative_toggle_tooltip"] = "Питомец сам начинает разговор каждые N минут без участия пользователя.",
            ["initiative_interval_label"] = "Компаньён пишет первым — интервал",
            ["initiative_interval_hint"] = "мин между инициативными сообщениями",
            ["initiative_interval_info"] = "Компаньон будет писать первым каждые N минут (±30% случайная вариация). Минимум: 5 минут.",
            ["compression_threshold_label"] = "Порог сжатия",
            ["compression_threshold_hint"] = "сообщений перед автосжатием",
            ["compression_threshold_info"] = "Не должен превышать макс. историю сообщений. Старые сообщения сжимаются в сводку, которая остаётся в системном промпте.",
            ["command_mode_title"] = "КОМАНДНЫЙ РЕЖИМ",
            ["info_button"] = "Инфо",
            ["command_mode_hint"] = "Можно писать и свободнее: `займись учебой`, `может, поработаешь?`, `купи воды`, `отмена`. Префиксы тоже работают: /, !, cmd, command, команда, приказ.",
            ["command_example_1"] = "займись учебой / может, поучишься?",
            ["command_example_2"] = "купи воды / купи еду",
            ["command_example_3"] = "стоп / отмена / не надо",
            ["command_example_4"] = "займись учебой  ->  рисование",
            ["max_tokens_label"] = "Макс. токены",
            ["max_history_label"] = "Макс. история сообщений",
            ["system_prompt_label"] = "Системный промпт",
            ["system_prompt_hint"] = "Этот промпт задаёт тон, характер, ограничения и стиль роли Smart Lolis.",
            ["open_console"] = "Открыть консоль",
            ["reset"] = "Сбросить",
            ["chat_history"] = "История чата",
            ["save"] = "Сохранить",
            ["cancel"] = "Отмена"
        };

        private static Dictionary<string, string> BuildEnglishText() => new()
        {
            ["window_title"] = "Smart Lolis Settings",
            ["header_title"] = "SMART LOLIS",
            ["header_subtitle_1"] = "Smart chat for VPet: dialogue, voice input, commands, and voice playback.",
            ["header_subtitle_2"] = "Configure text, voice, and AI companion behavior.",
                ["language_label"] = "LANGUAGE",
            ["text_section_title"] = "TEXT",
            ["text_toggle_label"] = "LLM",
            ["llm_provider_label"] = "Text Provider",
            ["llm_provider_hint"] = "Choose which service will generate chat replies.",
            ["llm_api_url_label"] = "API URL",
            ["llm_api_key_label"] = "API Key",
            ["llm_api_key_hint"] = "API key for the selected provider.",
            ["llm_model_label"] = "Model",
            ["llm_model_hint"] = "Model ID for the selected provider. Click the magnifier in the field to load the live model list.",
            ["fetch_models_hint"] = "Load live models from the provider endpoint",
            ["get_key_button"] = "↗ Get Key",
            ["models_list_button"] = "Models",
            ["get_voice_button"] = "↗ Get Voice",
            ["test_llm"] = "TEST LLM",
            ["voice_section_title"] = "VOICE",
            ["tts_toggle_label"] = "TTS",
            ["tts_provider_label"] = "Voice Provider",
            ["tts_provider_hint"] = "Choose which service will generate voice playback.",
            ["tts_volume_label"] = "Volume",
            ["narrator_toggle"] = "Narrator mode",
            ["narrator_hint"] = "Pet speech is voiced by the main voice; short action descriptions in *asterisks* (e.g. *Freezes in surprise*) are voiced by a separate narrator voice. When off, the AI won't produce descriptions and asterisks are never spoken.",
            ["narrator_voice_label"] = "Narrator voice",
            ["narrator_panel_title"] = "NARRATOR",
            ["test_tts"] = "TEST TTS",
            ["elevenlabs_api_key_label"] = "ElevenLabs API Key",
            ["elevenlabs_api_key_hint"] = "Needed only for ElevenLabs playback.",
            ["elevenlabs_voice_id_label"] = "ElevenLabs Voice ID",
            ["elevenlabs_voice_id_hint"] = "Paste the exact voice identifier from ElevenLabs. Not the visible voice name.",
            ["google_api_key_label"] = "Google API Key",
            ["google_api_key_hint"] = "Enable Google Cloud Text-to-Speech and paste your API key.",
            ["google_voice_name_label"] = "Google Voice Name",
            ["google_voice_name_hint"] = "Example: ru-RU-Standard-A or en-US-Standard-C.",
            ["local_windows_voice_label"] = "Windows Voice",
            ["local_windows_voice_hint"] = "Choose one of the installed Windows voices, or type a voice name manually. Leave empty to use the default voice.",
            ["polly_access_key_label"] = "Polly Access Key",
            ["polly_access_key_hint"] = "AWS access key for Amazon Polly.",
            ["polly_secret_key_label"] = "Polly Secret Key",
            ["polly_region_label"] = "Polly Region",
            ["polly_region_hint"] = "Example: us-east-1",
            ["polly_voice_id_label"] = "Polly Voice ID",
            ["polly_voice_id_hint"] = "Example: Tatyana, Maxim, Joanna.",
            ["fish_audio_api_key_label"] = "Fish Audio API Key",
            ["fish_audio_api_key_hint"] = "Create an API key at fish.audio/app/api-keys.",
            ["fish_audio_model_label"] = "Fish Audio Model",
            ["fish_audio_model_hint"] = "Optional. Leave empty for the server default model.",
            ["fish_audio_voice_id_label"] = "Fish Audio Voice ID",
            ["fish_audio_voice_id_hint"] = "Voice/model ID from fish.audio/discovery. Presets: teto, Raiden Shogun, Hatsune Miku (female voices). Leave empty for the default voice.",
            ["openai_tts_api_key_label"] = "OpenAI API Key",
            ["openai_tts_api_key_hint"] = "OpenAI API key with text-to-speech access.",
            ["openai_tts_model_label"] = "OpenAI Model",
            ["openai_tts_model_hint"] = "Example: tts-1, tts-1-hd, gpt-4o-mini-tts.",
            ["openai_tts_voice_label"] = "OpenAI Voice",
            ["openai_tts_voice_hint"] = "Example: alloy, echo, fable, onyx, nova, shimmer.",
            ["custom_tts_api_url_label"] = "API URL",
            ["custom_tts_api_url_hint"] = "Full URL of your own TTS endpoint (OpenAI /audio/speech request format).",
            ["custom_tts_api_key_label"] = "API Key",
            ["custom_tts_api_key_hint"] = "Sent as a Bearer token. Leave empty for endpoints without authorization.",
            ["custom_tts_model_label"] = "Model",
            ["custom_tts_model_hint"] = "Model ID sent to your endpoint. Leave empty to omit the field.",
            ["custom_tts_voice_id_label"] = "Voice ID",
            ["custom_tts_voice_id_hint"] = "Voice parameter sent to your endpoint. Leave empty to omit the field.",
            ["behavior_title"] = "BEHAVIOR",
            ["streaming_toggle"] = "Enable streaming reply",
            ["streaming_toggle_tooltip"] = "Display the LLM response as it generates, rather than all at once at the end.",
            ["command_mode_toggle"] = "Enable command mode",
            ["command_mode_toggle_tooltip"] = "Recognize commands in chat: work, study, play, food, stop.",
            ["vision_toggle"] = "Screenshots",
            ["vision_toggle_tooltip"] = "Send screenshots of your screen to the LLM for analysis. Requires a vision-capable model.",
            ["self_management_toggle"] = "Self-management",
            ["self_management_toggle_tooltip"] = "Lets the LLM start and stop pet activities on its own based on conversation context.",
            ["image_gen_toggle"] = "Image generation",
            ["image_gen_toggle_tooltip"] = "Lets the LLM draw images on request. Uses the current LLM provider's API key.",
            ["jarvis_toggle"] = "Jarvis mode",
            ["jarvis_toggle_tooltip"] = "Computer control: the pet opens websites and launches installed programs when asked — 'open youtube', 'run photoshop', 'открой ютуб'.",
            ["image_gen_title"] = "IMAGE GENERATION",
            ["image_gen_hint"] = "Choose an image generation provider. LLM uses the current LLM provider. Requires a model that supports image generation.",
            ["image_gen_provider_label"] = "Provider",
            ["image_gen_api_url_label"] = "API URL",
            ["image_gen_api_key_label"] = "API Key",
            ["image_gen_model_label"] = "Model",
            ["image_gen_model_hint"] = "Example: dall-e-3, FLUX.1-schnell.",
            ["image_gen_size_label"] = "Image size",
            ["image_gen_style_label"] = "Style prompt",
            ["image_gen_style_hint"] = "Optional. Appended to every image prompt. Example: cute anime style, watercolor, soft colors.",
            ["vision_title"] = "SCREENSHOTS",
            ["vision_hint"] = "Requires a vision-capable model that can process images.",
            ["vision_trigger_title"] = "Trigger words:",
            ["vision_manual_label"] = "Manual screenshots",
            ["vision_auto_label"] = "Automatic by context/need",
            ["vision_trigger_words"] = "screenshot, describe what you see, what's on screen / скриншот, опиши что видишь, что на экране / 截图, 截屏",
            ["vision_confirm_message"] = "Screenshots are sent to the LLM provider selected in settings. The mod developer is not responsible for how third-party services process uploaded images. By accepting, you assume all responsibility.",
            ["voice_input_toggle"] = "Enable voice input button",
            ["voice_input_toggle_tooltip"] = "Show the microphone button. Choose the recognition provider in STT.",
            ["auto_memory_compression_toggle"] = "Auto memory compression",
            ["auto_memory_compression_toggle_tooltip"] = "Automatically compress old messages into a summary when the threshold is reached.",
            ["initiative_toggle"] = "Initiative",
            ["initiative_toggle_tooltip"] = "The pet starts a conversation on its own every N minutes without user input.",
            ["initiative_interval_label"] = "Companion writes first — interval",
            ["initiative_interval_hint"] = "min between proactive messages",
            ["initiative_interval_info"] = "Companion will write first every N minutes (±30% random variation). Minimum: 5 minutes.",
            ["compression_threshold_label"] = "Compression threshold",
            ["compression_threshold_hint"] = "messages before auto-compress",
            ["compression_threshold_info"] = "Must not exceed Max History Messages. Older messages get compressed into a summary that stays in the system prompt.",
            ["command_mode_title"] = "COMMAND MODE",
            ["info_button"] = "Info",
            ["command_mode_hint"] = "You can phrase commands naturally: `start studying`, `maybe go work`, `buy some water`, `cancel`. Prefixes still work: /, !, cmd, command.",
            ["command_example_1"] = "start studying / maybe go study",
            ["command_example_2"] = "buy some water / buy some food",
            ["command_example_3"] = "stop / cancel / never mind",
            ["command_example_4"] = "start studying  ->  drawing",
            ["max_tokens_label"] = "Max Tokens",
            ["max_history_label"] = "Max History Messages",
            ["system_prompt_label"] = "System Prompt",
            ["system_prompt_hint"] = "This prompt defines tone, personality, limits, and roleplay style for Smart Lolis.",
            ["open_console"] = "Open Console",
            ["reset"] = "Reset",
            ["chat_history"] = "Chat History",
            ["save"] = "Save",
            ["cancel"] = "Cancel"
        };

        private static Dictionary<string, string> BuildChineseText() => new()
        {
            ["window_title"] = "Smart Lolis 设置",
            ["header_title"] = "SMART LOLIS",
            ["header_subtitle_1"] = "适用于 VPet 的智能聊天：对话、语音输入、指令与语音播放。",
            ["header_subtitle_2"] = "配置文本、语音和 AI 伙伴的行为。",
                ["language_label"] = "语言",
            ["text_section_title"] = "TEXT",
            ["text_toggle_label"] = "LLM",
            ["llm_provider_label"] = "文本提供商",
            ["llm_provider_hint"] = "选择用于生成聊天回复的服务。",
            ["llm_api_url_label"] = "API URL",
            ["llm_api_key_label"] = "API Key",
            ["llm_api_key_hint"] = "所选提供商的 API 密钥。",
            ["llm_model_label"] = "模型",
            ["llm_model_hint"] = "所选提供商的模型 ID。点击输入框内的放大镜加载可用模型列表。",
            ["fetch_models_hint"] = "从提供商端点加载可用模型列表",
            ["get_key_button"] = "↗ 获取密钥",
            ["models_list_button"] = "模型列表",
            ["get_voice_button"] = "↗ 获取声音",
            ["test_llm"] = "测试 LLM",
            ["voice_section_title"] = "VOICE",
            ["tts_toggle_label"] = "TTS",
            ["tts_provider_label"] = "语音提供商",
            ["tts_provider_hint"] = "选择用于语音播放的服务。",
            ["tts_volume_label"] = "音量",
            ["narrator_toggle"] = "旁白模式",
            ["narrator_hint"] = "宠物的台词使用主语音，*星号*中的简短动作描写（如 *惊讶地愣住了*）使用单独的旁白语音。关闭后，AI 不会生成交互动作描述，星号内容也不会发音。",
            ["narrator_voice_label"] = "旁白语音",
            ["narrator_panel_title"] = "旁白",
            ["test_tts"] = "测试 TTS",
            ["elevenlabs_api_key_label"] = "ElevenLabs API Key",
            ["elevenlabs_api_key_hint"] = "仅在使用 ElevenLabs 语音播放时需要。",
            ["elevenlabs_voice_id_label"] = "ElevenLabs Voice ID",
            ["elevenlabs_voice_id_hint"] = "填写 ElevenLabs 的精确语音标识，不是显示名称。",
            ["google_api_key_label"] = "Google API Key",
            ["google_api_key_hint"] = "启用 Google Cloud Text-to-Speech 并填写你的 API key。",
            ["google_voice_name_label"] = "Google Voice Name",
            ["google_voice_name_hint"] = "例如：ru-RU-Standard-A 或 en-US-Standard-C。",
            ["local_windows_voice_label"] = "Windows 语音",
            ["local_windows_voice_hint"] = "可从已安装的 Windows 语音中选择，或手动输入名称。留空则使用默认语音。",
            ["polly_access_key_label"] = "Polly Access Key",
            ["polly_access_key_hint"] = "Amazon Polly 的 AWS access key。",
            ["polly_secret_key_label"] = "Polly Secret Key",
            ["polly_region_label"] = "Polly Region",
            ["polly_region_hint"] = "例如：us-east-1",
            ["polly_voice_id_label"] = "Polly Voice ID",
            ["polly_voice_id_hint"] = "例如：Tatyana、Maxim、Joanna。",
            ["fish_audio_api_key_label"] = "Fish Audio API Key",
            ["fish_audio_api_key_hint"] = "在 fish.audio/app/api-keys 创建 API key。",
            ["fish_audio_model_label"] = "Fish Audio Model",
            ["fish_audio_model_hint"] = "可选。留空使用服务器默认模型。",
            ["fish_audio_voice_id_label"] = "Fish Audio Voice ID",
            ["fish_audio_voice_id_hint"] = "来自 fish.audio/discovery 的声音模型 ID。预设：teto、Raiden Shogun、Hatsune Miku（女声）。留空使用默认声音。",
            ["openai_tts_api_key_label"] = "OpenAI API Key",
            ["openai_tts_api_key_hint"] = "具有 text-to-speech 权限的 OpenAI API key。",
            ["openai_tts_model_label"] = "OpenAI Model",
            ["openai_tts_model_hint"] = "例如：tts-1、tts-1-hd、gpt-4o-mini-tts。",
            ["openai_tts_voice_label"] = "OpenAI Voice",
            ["openai_tts_voice_hint"] = "例如：alloy、echo、fable、onyx、nova、shimmer。",
            ["custom_tts_api_url_label"] = "API URL",
            ["custom_tts_api_url_hint"] = "你自己的 TTS 端点完整 URL（OpenAI /audio/speech 请求格式）。",
            ["custom_tts_api_key_label"] = "API Key",
            ["custom_tts_api_key_hint"] = "以 Bearer 令牌发送。无需鉴权的服务可留空。",
            ["custom_tts_model_label"] = "模型",
            ["custom_tts_model_hint"] = "发送到端点的模型 ID。留空则不发送该字段。",
            ["custom_tts_voice_id_label"] = "Voice ID",
            ["custom_tts_voice_id_hint"] = "发送到端点的声音参数。留空则不发送该字段。",
            ["behavior_title"] = "行为",
            ["streaming_toggle"] = "启用流式回复",
            ["streaming_toggle_tooltip"] = "逐步显示 LLM 回复，而不是在结束时一次性显示。",
            ["command_mode_toggle"] = "启用命令模式",
            ["command_mode_toggle_tooltip"] = "在聊天中识别命令：工作、学习、玩耍、吃东西、停止。",
            ["vision_toggle"] = "截图",
            ["vision_toggle_tooltip"] = "将屏幕截图发送给 LLM 进行分析。需要支持 vision 的模型。",
            ["self_management_toggle"] = "自主管理",
            ["self_management_toggle_tooltip"] = "让 LLM 根据对话内容自主启动或停止宠物活动。",
            ["image_gen_toggle"] = "图片生成",
            ["image_gen_toggle_tooltip"] = "让 LLM 按要求画画。使用当前 LLM 提供商的 API 密钥。",
            ["jarvis_toggle"] = "贾维斯模式",
            ["jarvis_toggle_tooltip"] = "电脑控制：宠物可以按请求打开网站和启动已安装的程序——「打开 youtube」「启动 photoshop」「открой ютуб」。",
            ["image_gen_title"] = "图片生成",
            ["image_gen_hint"] = "选择图片生成提供商。LLM 使用当前 LLM 提供商。需要支持图片生成的模型。",
            ["image_gen_provider_label"] = "提供商",
            ["image_gen_api_url_label"] = "API URL",
            ["image_gen_api_key_label"] = "API Key",
            ["image_gen_model_label"] = "模型",
            ["image_gen_model_hint"] = "例如：dall-e-3、FLUX.1-schnell。",
            ["image_gen_size_label"] = "图片尺寸",
            ["image_gen_style_label"] = "风格提示",
            ["image_gen_style_hint"] = "可选。附加到每个图片请求。例如：可爱动漫风格、水彩、柔和色彩。",
            ["vision_title"] = "截图",
            ["vision_hint"] = "需要支持 vision 的模型才能处理图片。",
            ["vision_trigger_title"] = "触发词：",
            ["vision_manual_label"] = "手动截图",
            ["vision_auto_label"] = "按需自动查看",
            ["vision_trigger_words"] = "截图, 截屏 / screenshot, describe what you see / скриншот, опиши что видишь",
            ["vision_confirm_message"] = "截图将发送到设置中选定的 LLM 提供商。模组开发者不对第三方服务处理上传图片的方式负责。接受即表示您承担所有责任。",
            ["voice_input_toggle"] = "启用语音输入按钮",
            ["voice_input_toggle_tooltip"] = "显示麦克风按钮。在 STT 区域选择识别服务。",
            ["auto_memory_compression_toggle"] = "自动压缩记忆",
            ["auto_memory_compression_toggle_tooltip"] = "达到阈值时自动将旧消息压缩为摘要。",
            ["initiative_toggle"] = "主动发消息",
            ["initiative_toggle_tooltip"] = "宠物每 N 分钟自动开始对话，无需用户输入。",
            ["initiative_interval_label"] = "伙伴主动开口 — 间隔",
            ["initiative_interval_hint"] = "分钟之间的主动消息间隔",
            ["initiative_interval_info"] = "伙伴将每隔 N 分钟主动发消息（±30% 随机变化）。最低：5 分钟。",
            ["compression_threshold_label"] = "压缩阈值",
            ["compression_threshold_hint"] = "条消息后自动压缩",
            ["compression_threshold_info"] = "不得超过最大历史消息数。旧消息会被压缩为摘要，保留在系统提示中。",
            ["command_mode_title"] = "命令模式",
            ["info_button"] = "说明",
            ["command_mode_hint"] = "也可以用更自然的说法：`去学习`、`去工作一下吧`、`买点水`、`取消`。前缀也支持：/, !, cmd, command。",
            ["command_example_1"] = "去学习 / 要不要去学习一下",
            ["command_example_2"] = "买点水 / 买点吃的",
            ["command_example_3"] = "停止 / 取消 / 不用了",
            ["command_example_4"] = "去学习  ->  画画",
            ["max_tokens_label"] = "最大 Tokens",
            ["max_history_label"] = "最大历史消息数",
            ["system_prompt_label"] = "系统提示词",
            ["system_prompt_hint"] = "这个提示词定义 Smart Lolis 的语气、个性、限制与角色风格。",
            ["open_console"] = "打开控制台",
            ["reset"] = "重置",
            ["chat_history"] = "聊天记录",
            ["save"] = "保存",
            ["cancel"] = "取消"
        };

        private void LoadLocalWindowsVoices()
        {
            cmbLocalWindowsVoiceName.Items.Clear();

            try
            {
                Type voiceType = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (voiceType == null)
                    return;

                dynamic voice = Activator.CreateInstance(voiceType);
                dynamic voices = voice.GetVoices();
                int count = voices.Count;
                for (int i = 0; i < count; i++)
                {
                    dynamic candidate = voices.Item(i);
                    string description = candidate.GetDescription() as string ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(description))
                    {
                        cmbLocalWindowsVoiceName.Items.Add(description);
                    }
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to enumerate installed Windows voices.", ex);
            }
        }

        private static readonly Geometry EyeOpenGeo = Geometry.Parse(
            "M 2,12 C 2,12 5.5,5 12,5 18.5,5 22,12 22,12 22,12 18.5,19 12,19 5.5,19 2,12 2,12 Z M 12,9 A 3,3 0 1,1 12,15 A 3,3 0 1,1 12,9 Z");

        private static readonly Geometry EyeClosedGeo = Geometry.Parse(
            "M 3,3 L 21,21 M 10.6,6.2 A 10.6,10.6 0 0,1 12,6 C 18.5,6 22,13 22,13 A 17,17 0 0,1 18.7,17 M 6.7,6.7 A 17,17 0 0,0 2,13 C 2,13 5.5,20 12,20 A 10.6,10.6 0 0,0 16.2,19.1 M 9.9,9.9 A 3,3 0 0,0 14.1,14.1");

        private static readonly Geometry LockClosedGeo = Geometry.Parse(
            "M 8,11 L 8,7 A 4,4 0 0,1 16,7 L 16,11 M 6,11 L 18,11 A 1,1 0 0,1 19,12 L 19,18 A 1,1 0 0,1 18,19 L 6,19 A 1,1 0 0,1 5,18 L 5,12 A 1,1 0 0,1 6,11 Z M 12,14 A 1.5,1.5 0 0,0 12,17 A 1.5,1.5 0 0,0 12,14 Z");

        private static readonly Geometry LockOpenGeo = Geometry.Parse(
            "M 8,11 L 8,7 A 4,4 0 0,1 15.5,5.5 M 6,11 L 18,11 A 1,1 0 0,1 19,12 L 19,18 A 1,1 0 0,1 18,19 L 6,19 A 1,1 0 0,1 5,18 L 5,12 A 1,1 0 0,1 6,11 Z M 12,14 A 1.5,1.5 0 0,0 12,17 A 1.5,1.5 0 0,0 12,14 Z");

        private readonly Dictionary<string, bool> _urlLockState = new();

        private void BtnToggleUrlLock_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string tag) return;

            bool unlocked = !_urlLockState.GetValueOrDefault(tag, false);
            _urlLockState[tag] = unlocked;

            switch (tag)
            {
                case "Player2GameId":
                    txtPlayer2GameId.IsReadOnly = !unlocked;
                    icoPlayer2GameIdLock.Data = unlocked ? LockOpenGeo : LockClosedGeo;
                    break;
                case "LlmApiUrl":
                    txtLlmApiUrl.IsReadOnly = !unlocked;
                    txtLlmApiUrl.Opacity = unlocked ? 1.0 : 0.6;
                    icoLlmApiUrlLock.Data = unlocked ? LockOpenGeo : LockClosedGeo;
                    break;
                case "ImageGenApiUrl":
                    txtImageGenApiUrl.IsReadOnly = !unlocked;
                    txtImageGenApiUrl.Opacity = unlocked ? 1.0 : 0.6;
                    icoImageGenApiUrlLock.Data = unlocked ? LockOpenGeo : LockClosedGeo;
                    break;
            }
            CheckDirty();
        }

        private void BtnTogglePassword_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string tag) return;

            PasswordBox pwdBox;
            TextBox visibleBox;
            Path icon;

            switch (tag)
            {
                case "Llm":
                    pwdBox = txtLlmApiKey; visibleBox = txtLlmApiKeyVisible; icon = icoLlmApiKey; break;
                case "ElevenLabs":
                    pwdBox = txtElevenLabsApiKey; visibleBox = txtElevenLabsApiKeyVisible; icon = icoElevenLabsApiKey; break;
                case "Google":
                    pwdBox = txtGoogleApiKey; visibleBox = txtGoogleApiKeyVisible; icon = icoGoogleApiKey; break;
                case "PollySecret":
                    pwdBox = txtPollySecretKey; visibleBox = txtPollySecretKeyVisible; icon = icoPollySecretKey; break;
                case "FishAudio":
                    pwdBox = txtFishAudioApiKey; visibleBox = txtFishAudioApiKeyVisible; icon = icoFishAudioApiKey; break;
                case "OpenAiTts":
                    pwdBox = txtOpenAiTtsApiKey; visibleBox = txtOpenAiTtsApiKeyVisible; icon = icoOpenAiTtsApiKey; break;
                case "CustomTts":
                    pwdBox = txtCustomTtsApiKey; visibleBox = txtCustomTtsApiKeyVisible; icon = icoCustomTtsApiKey; break;
                case "ImageGen":
                    pwdBox = txtImageGenApiKey; visibleBox = txtImageGenApiKeyVisible; icon = icoImageGenApiKey; break;
                default:
                    return;
            }

            bool show = !_passwordVisible.GetValueOrDefault(tag, false);
            _passwordVisible[tag] = show;

            if (show)
            {
                visibleBox.Text = pwdBox.Password;
                visibleBox.Visibility = Visibility.Visible;
                pwdBox.Visibility = Visibility.Collapsed;
                icon.Data = EyeOpenGeo;
            }
            else
            {
                pwdBox.Password = visibleBox.Text;
                pwdBox.Visibility = Visibility.Visible;
                visibleBox.Visibility = Visibility.Collapsed;
                icon.Data = EyeClosedGeo;
            }
        }

        private void PwdBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                BtnSave_Click(sender, e);
            }
        }

        private void TakeSnapshot()
        {
            var s = _plugin.PluginSettings;
            SnapshotCurrentLlmConfig();
            _snapshot = JsonConvert.DeserializeObject<SmartLolisSettings>(
                JsonConvert.SerializeObject(s));
        }

        private void WireChangeTracking()
        {
            txtLlmApiUrl.TextChanged += AnyChange;
            txtLlmApiKey.PasswordChanged += AnyChange;
            txtLlmApiKeyVisible.TextChanged += AnyChange;
            cmbLlmModel.SelectionChanged += AnyChange;
            cmbLlmModel.AddHandler(System.Windows.Controls.TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            txtLlmModelCustom.TextChanged += AnyChange;
            txtElevenLabsApiKey.PasswordChanged += AnyChange;
            txtElevenLabsApiKeyVisible.TextChanged += AnyChange;
            cmbElevenLabsVoiceId.SelectionChanged += AnyChange;
            cmbElevenLabsVoiceId.KeyUp += AnyChange;
            txtGoogleApiKey.PasswordChanged += AnyChange;
            txtGoogleApiKeyVisible.TextChanged += AnyChange;
            cmbGoogleVoiceName.SelectionChanged += AnyChange;
            cmbGoogleVoiceName.KeyUp += AnyChange;
            cmbLocalWindowsVoiceName.SelectionChanged += AnyChange;
            cmbLocalWindowsVoiceName.KeyUp += AnyChange;
            txtPollyAccessKey.TextChanged += AnyChange;
            txtPollySecretKey.PasswordChanged += AnyChange;
            txtPollySecretKeyVisible.TextChanged += AnyChange;
            cmbPollyRegion.SelectionChanged += AnyChange;
            cmbPollyVoiceId.SelectionChanged += AnyChange;
            cmbPollyVoiceId.KeyUp += AnyChange;
            txtFishAudioApiKey.PasswordChanged += AnyChange;
            txtFishAudioApiKeyVisible.TextChanged += AnyChange;
            cmbFishAudioModel.SelectionChanged += AnyChange;
            cmbFishAudioModel.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            cmbFishAudioVoiceId.SelectionChanged += AnyChange;
            cmbFishAudioVoiceId.KeyUp += AnyChange;
            chkFishRegional.Checked += AnyChange;
            chkFishRegional.Unchecked += AnyChange;
            cmbFishLanguage.SelectionChanged += AnyChange;
            cmbFishLanguage.SelectionChanged += (_, _) => { btnFishMore.IsEnabled = false; txtFishCatalogStatus.Text = ""; };
            chkProviderIcons.Checked += AnyChange;
            chkProviderIcons.Unchecked += AnyChange;
            chkProviderIcons.Checked += (_, _) => UpdateBrandIcons();
            chkProviderIcons.Unchecked += (_, _) => UpdateBrandIcons();
            chkFishRegional.Checked += (_, _) => { btnFishMore.IsEnabled = false; txtFishCatalogStatus.Text = ""; };
            chkFishRegional.Unchecked += (_, _) => { btnFishMore.IsEnabled = false; txtFishCatalogStatus.Text = ""; };
            txtOpenAiTtsApiKey.PasswordChanged += AnyChange;
            txtOpenAiTtsApiKeyVisible.TextChanged += AnyChange;
            cmbOpenAiTtsModel.SelectionChanged += AnyChange;
            cmbOpenAiTtsModel.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            cmbOpenAiTtsVoice.SelectionChanged += AnyChange;
            cmbOpenAiTtsVoice.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            txtCustomTtsApiUrl.TextChanged += AnyChange;
            txtCustomTtsApiKey.PasswordChanged += AnyChange;
            txtCustomTtsApiKeyVisible.TextChanged += AnyChange;
            txtCustomTtsModel.TextChanged += AnyChange;
            txtCustomTtsVoiceId.TextChanged += AnyChange;
            cmbUiLanguage.SelectionChanged += AnyChange;
            txtMaxTokens.TextChanged += AnyChange;
            txtMaxHistory.TextChanged += AnyChange;
            txtSystemPrompt.TextChanged += AnyChange;
            chkLlm.Checked += AnyChange;
            chkLlm.Unchecked += AnyChange;
            chkTts.Checked += AnyChange;
            chkTts.Unchecked += AnyChange;
            chkStereoPan.Checked += AnyChange;
            chkStereoPan.Unchecked += AnyChange;
            chkNarrator.Checked += AnyChange;
            chkNarrator.Unchecked += AnyChange;
            chkPcControl.Checked += AnyChange;
            chkPcControl.Unchecked += AnyChange;
            chkCoding.Checked += AnyChange;
            chkCoding.Unchecked += AnyChange;
            txtCodingFolder.TextChanged += AnyChange;
            txtPlayer2GameId.TextChanged += AnyChange;
            cmbPlayer2Voice.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            cmbCodingActivity.SelectionChanged += AnyChange;
            chkCodingActivity.Checked += AnyChange;
            chkCodingActivity.Unchecked += AnyChange;
            chkObserveVsCode.Checked += AnyChange;
            chkObserveVsCode.Unchecked += AnyChange;
            cmbNarratorVoice.SelectionChanged += AnyChange;
            cmbNarratorVoice.KeyUp += AnyChange;
            chkStreaming.Checked += AnyChange;
            chkStreaming.Unchecked += AnyChange;
            chkCommandMode.Checked += AnyChange;
            chkCommandMode.Unchecked += AnyChange;
            chkVision.Checked += ChkVision_Checked;
            chkVision.Unchecked += AnyChange;
            chkVisionAuto.Checked += AnyChange;
            chkVisionAuto.Unchecked += AnyChange;
            chkSelfManagement.Checked += AnyChange;
            chkSelfManagement.Unchecked += AnyChange;
            chkImageGen.Checked += AnyChange;
            chkImageGen.Unchecked += AnyChange;
            txtImageGenApiUrl.TextChanged += AnyChange;
            txtImageGenApiKey.PasswordChanged += AnyChange;
            txtImageGenApiKeyVisible.TextChanged += AnyChange;
            cmbImageGenModel.SelectionChanged += AnyChange;
            cmbImageGenModel.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            txtImageGenModelCustom.TextChanged += AnyChange;
            cmbImageGenSize.SelectionChanged += AnyChange;
            cmbImageGenSize.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(AnyChange));
            txtImageGenStyle.TextChanged += AnyChange;
            chkVoiceInputButton.Checked += AnyChange;
            chkVoiceInputButton.Unchecked += AnyChange;
            pwdSttOpenAi.PasswordChanged += AnyChange;
            pwdSttGroq.PasswordChanged += AnyChange;
            txtVoskFolder.TextChanged += AnyChange;
            chkAutoMemoryCompression.Checked += AnyChange;
            chkAutoMemoryCompression.Unchecked += AnyChange;
            chkAutoMemoryCompression.Checked += (_, _) => UpdateMemoryCompressionVisibility();
            chkAutoMemoryCompression.Unchecked += (_, _) => UpdateMemoryCompressionVisibility();
            txtCompressionThreshold.TextChanged += AnyChange;
            chkInitiative.Checked += AnyChange;
            chkInitiative.Unchecked += AnyChange;
            chkInitiative.Checked += (_, _) => UpdateInitiativeVisibility();
            chkInitiative.Unchecked += (_, _) => UpdateInitiativeVisibility();
            txtInitiativeInterval.TextChanged += AnyChange;
            sldTtsVolume.ValueChanged += AnyChange;
            sldTtsVolume.ValueChanged += (_, _) => txtTtsVolumeValue.Text = ((int)sldTtsVolume.Value).ToString();
            btnSave.Style = (Style)FindResource("SecondaryButtonStyle");
        }

        private void AnyChange(object sender, EventArgs e)
        {
            CheckDirty();
        }

        private void ChkVision_Checked(object sender, RoutedEventArgs e)
        {
            var text = _currentUiLanguage switch
            {
                "en" => BuildEnglishText(),
                "zh" => BuildChineseText(),
                _ => BuildRussianText()
            };
            string title = _currentUiLanguage switch
            {
                "ru" => "Подтверждение",
                "zh" => "确认",
                _ => "Confirmation"
            };
            string msg = text["vision_confirm_message"];
            string yes = _currentUiLanguage switch
            {
                "ru" => "Принимаю",
                "zh" => "我接受",
                _ => "I Accept"
            };
            string no = _currentUiLanguage switch
            {
                "ru" => "Отмена",
                "zh" => "取消",
                _ => "Cancel"
            };
            var dialog = new SmartLolisConfirmDialog(this, title, msg, yes, no);
            dialog.ShowDialog();
            if (!dialog.Confirmed)
            {
                chkVision.IsChecked = false;
                return;
            }
            AnyChange(sender, e);
        }

        private string GetLlmPasswordText()
        {
            string tag = "Llm";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtLlmApiKeyVisible.Text;
            return txtLlmApiKey.Password;
        }

        private string GetElevenLabsPasswordText()
        {
            string tag = "ElevenLabs";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtElevenLabsApiKeyVisible.Text;
            return txtElevenLabsApiKey.Password;
        }

        private string GetGooglePasswordText()
        {
            string tag = "Google";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtGoogleApiKeyVisible.Text;
            return txtGoogleApiKey.Password;
        }

        private string GetPollySecretPasswordText()
        {
            string tag = "PollySecret";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtPollySecretKeyVisible.Text;
            return txtPollySecretKey.Password;
        }

        private string GetFishAudioPasswordText()
        {
            string tag = "FishAudio";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtFishAudioApiKeyVisible.Text;
            return txtFishAudioApiKey.Password;
        }

        private string GetOpenAiTtsPasswordText()
        {
            string tag = "OpenAiTts";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtOpenAiTtsApiKeyVisible.Text;
            return txtOpenAiTtsApiKey.Password;
        }

        private string GetCustomTtsPasswordText()
        {
            string tag = "CustomTts";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtCustomTtsApiKeyVisible.Text;
            return txtCustomTtsApiKey.Password;
        }

        private string GetImageGenPasswordText()
        {
            string tag = "ImageGen";
            if (_passwordVisible.GetValueOrDefault(tag, false))
                return txtImageGenApiKeyVisible.Text;
            return txtImageGenApiKey.Password;
        }

        private string GetLlmModelText()
        {
            return cmbLlmModel.Visibility == Visibility.Visible ? cmbLlmModel.Text : txtLlmModelCustom.Text;
        }

        private string GetImageGenModelText()
        {
            return cmbImageGenModel.Visibility == Visibility.Visible ? cmbImageGenModel.Text : txtImageGenModelCustom.Text;
        }

        private void CheckDirty()
        {
            var sn = _snapshot;
            if (sn == null) return;

            bool dirty = false;

            string snImageGenApiKey = "";
            if (_currentImageGenProvider == "LLM")
            {
                var snLlmConfig = sn.GetActiveLlmConfig();
                snImageGenApiKey = snLlmConfig?.ApiKey ?? "";
            }
            else if (sn.ImageGenApiKeys != null && sn.ImageGenApiKeys.TryGetValue(_currentImageGenProvider ?? "", out var snKey))
                snImageGenApiKey = snKey ?? "";

            dirty |= !string.Equals(_currentLlmProvider, sn.LlmProvider, StringComparison.OrdinalIgnoreCase);
            dirty |= !string.Equals(_currentTtsProvider, sn.TtsProvider, StringComparison.OrdinalIgnoreCase);
            dirty |= !string.Equals(GetUiLanguageFromSnapshot(), sn.UiLanguage, StringComparison.OrdinalIgnoreCase);
            dirty |= !string.Equals(txtMaxTokens.Text, (sn.MaxTokens > 0 ? sn.MaxTokens : 512).ToString());
            dirty |= !string.Equals(txtMaxHistory.Text, (sn.MaxHistoryMessages > 0 ? sn.MaxHistoryMessages : 20).ToString());
            dirty |= !string.Equals(txtSystemPrompt.Text ?? "", sn.SystemPrompt ?? "");
            dirty |= (chkLlm.IsChecked ?? true) != sn.EnableLlm;
            dirty |= (chkStreaming.IsChecked ?? true) != sn.EnableStreaming;
            dirty |= (chkTts.IsChecked ?? true) != sn.EnableTts;
            dirty |= (chkStereoPan.IsChecked ?? false) != sn.EnableStereoPan;
            dirty |= txtPlayer2GameId.Text.Trim() != (sn.Player2GameId ?? "");
            dirty |= cmbPlayer2Voice.Text != (sn.Player2VoiceId ?? "");
            if (_currentLlmProvider == "Player2") dirty |= txtLlmApiUrl.Text.Trim() != sn.Player2ApiUrl;
            dirty |= (chkNarrator.IsChecked ?? false) != sn.EnableNarrator;
            dirty |= (chkPcControl.IsChecked ?? false) != sn.EnablePcControl;
            dirty |= (chkCoding.IsChecked ?? false) != sn.EnableCoding;
            dirty |= !string.Equals(txtCodingFolder.Text, sn.CodingProjectFolder ?? "");
            dirty |= (chkCodingActivity.IsChecked ?? true) != sn.EnableCodingActivity;
            dirty |= (chkObserveVsCode.IsChecked == true) != sn.ObserveVsCode;
            string selectedCodingActivity = (cmbCodingActivity.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            dirty |= !string.Equals(selectedCodingActivity, string.IsNullOrEmpty(sn.CodingActivityName) ? _loadedCodingActivity : sn.CodingActivityName);
            dirty |= !string.Equals(cmbNarratorVoice.Text ?? "", sn.NarratorVoiceId ?? "");
            dirty |= (chkCommandMode.IsChecked ?? true) != sn.EnableCommandMode;
            dirty |= (chkVision.IsChecked ?? true) != sn.EnableVision;
            dirty |= (chkVisionAuto.IsChecked ?? false) != sn.VisionAutoMode;
            dirty |= (chkSelfManagement.IsChecked ?? false) != sn.EnableSelfManagement;
            dirty |= (chkImageGen.IsChecked ?? false) != sn.EnableImageGeneration;
            dirty |= !string.Equals(_currentImageGenProvider ?? "", sn.ImageGenProvider ?? "");
            if (_currentImageGenProvider != "LLM")
            {
                dirty |= !string.Equals(txtImageGenApiUrl.Text ?? "", sn.ImageGenApiUrl ?? "");
                dirty |= !string.Equals(GetImageGenPasswordText(), snImageGenApiKey ?? "");
            }
            dirty |= !string.Equals(GetImageGenModelText() ?? "", sn.ImageGenModel ?? "");
            dirty |= !string.Equals(cmbImageGenSize.Text ?? "", sn.ImageGenSize ?? "");
            dirty |= !string.Equals(txtImageGenStyle.Text ?? "", sn.ImageGenStylePrompt ?? "");
            dirty |= (chkVoiceInputButton.IsChecked ?? true) != sn.EnableVoiceInputButton;
            dirty |= _currentSttProvider != (sn.SttProvider ?? "Windows");
            dirty |= pwdSttOpenAi.Password.Trim() != (sn.OpenAiSttApiKey ?? "");
            dirty |= pwdSttGroq.Password.Trim() != (sn.GroqSttApiKey ?? "");
            dirty |= txtVoskFolder.Text.Trim() != (sn.VoskModelFolder ?? "");
            dirty |= (chkAutoMemoryCompression.IsChecked ?? false) != sn.EnableAutoMemoryCompression;
            dirty |= !string.Equals(txtCompressionThreshold.Text, (sn.MemoryCompressionThreshold > 0 ? sn.MemoryCompressionThreshold : 20).ToString());
            dirty |= (chkInitiative.IsChecked ?? false) != sn.EnableInitiative;
            dirty |= !string.Equals(txtInitiativeInterval.Text, (sn.InitiativeIntervalMinutes > 0 ? sn.InitiativeIntervalMinutes : 30).ToString());
            dirty |= (int)sldTtsVolume.Value != sn.TtsVolume;

            dirty |= !string.Equals(cmbElevenLabsVoiceId.Text ?? "", sn.ElevenLabsVoiceId ?? "");
            dirty |= !string.Equals(GetElevenLabsPasswordText(), sn.ElevenLabsApiKey ?? "");
            dirty |= !string.Equals(cmbGoogleVoiceName.Text ?? "", sn.GoogleVoiceName ?? "");
            dirty |= !string.Equals(GetGooglePasswordText(), sn.GoogleApiKey ?? "");
            dirty |= !string.Equals(cmbLocalWindowsVoiceName.Text ?? "", sn.LocalWindowsVoiceName ?? "");
            dirty |= !string.Equals(txtPollyAccessKey.Text ?? "", sn.PollyAccessKey ?? "");
            dirty |= !string.Equals(GetPollySecretPasswordText(), sn.PollySecretKey ?? "");
            dirty |= !string.Equals(cmbPollyRegion.Text ?? "", sn.PollyRegion ?? "");
            dirty |= !string.Equals(cmbPollyVoiceId.Text ?? "", sn.PollyVoiceId ?? "");
            dirty |= !string.Equals(GetFishAudioPasswordText(), sn.FishAudioApiKey ?? "");
            dirty |= !string.Equals(cmbFishAudioModel.Text ?? "", sn.FishAudioModel ?? "");
            dirty |= !string.Equals(cmbFishAudioVoiceId.Text ?? "", sn.FishAudioVoiceId ?? "");
            dirty |= (chkFishRegional.IsChecked ?? false) != sn.FishRegionalVoices;
            dirty |= !string.Equals((cmbFishLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto", sn.FishVoiceLanguage ?? "auto");
            dirty |= (chkProviderIcons.IsChecked ?? true) != sn.ShowProviderIcons;
            dirty |= !string.Equals(GetOpenAiTtsPasswordText(), sn.OpenAiTtsApiKey ?? "");
            dirty |= !string.Equals(cmbOpenAiTtsModel.Text ?? "", sn.OpenAiTtsModel ?? "");
            dirty |= !string.Equals(cmbOpenAiTtsVoice.Text ?? "", sn.OpenAiTtsVoice ?? "");
            dirty |= !string.Equals(txtCustomTtsApiUrl.Text ?? "", sn.CustomTtsApiUrl ?? "");
            dirty |= !string.Equals(GetCustomTtsPasswordText(), sn.CustomTtsApiKey ?? "");
            dirty |= !string.Equals(txtCustomTtsModel.Text ?? "", sn.CustomTtsModel ?? "");
            dirty |= !string.Equals(txtCustomTtsVoiceId.Text ?? "", sn.CustomTtsVoiceId ?? "");

            if (!dirty && sn.LlmProviderConfigs.TryGetValue(_currentLlmProvider, out var snConfig))
            {
                dirty |= !string.Equals(txtLlmApiUrl.Text ?? "", snConfig.ApiUrl ?? "");
                dirty |= !string.Equals(GetLlmPasswordText(), snConfig.ApiKey ?? "");
                dirty |= !string.Equals(GetLlmModelText() ?? "", snConfig.Model ?? "");
            }

            btnSave.Style = dirty
                ? (Style)FindResource("PrimaryButtonStyle")
                : (Style)FindResource("SecondaryButtonStyle");
        }

        private string GetUiLanguageFromSnapshot()
        {
            if (cmbUiLanguage.SelectedItem is ComboBoxItem item && item.Tag is string tag)
                return tag;
            return _currentUiLanguage;
        }

        private void ShowStatus(string message, StatusKind kind)
        {
            statusPanel.Visibility = Visibility.Visible;
            txtStatusMessage.Text = message;

            switch (kind)
            {
                case StatusKind.Success:
                    statusPanel.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EAF8EE"));
                    statusPanel.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9FD0AA"));
                    txtStatusIcon.Text = "!";
                    statusIconBadge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64B878"));
                    break;
                case StatusKind.Warning:
                    statusPanel.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF7E8"));
                    statusPanel.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E3C37D"));
                    txtStatusIcon.Text = "!";
                    statusIconBadge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D5A845"));
                    break;
                case StatusKind.Error:
                    statusPanel.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF0F2"));
                    statusPanel.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E19AA8"));
                    txtStatusIcon.Text = "!";
                    statusIconBadge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D96B80"));
                    break;
                default:
                    statusPanel.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F4FAFE"));
                    statusPanel.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C9D7E2"));
                    txtStatusIcon.Text = "!";
                    statusIconBadge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#59B7EA"));
                    break;
            }
        }

        private enum StatusKind
        {
            Info,
            Success,
            Warning,
            Error
        }
    }
}
