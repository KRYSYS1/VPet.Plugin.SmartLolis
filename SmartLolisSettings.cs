using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using VPet_Simulator.Windows.Interface;

namespace VPet.Plugin.SmartLolis
{
    public class LlmProviderConfig
    {
        public string ApiUrl { get; set; } = "";
        public string ApiKey { get; set; } = "";
        public string Model { get; set; } = "";
    }

    public class SmartLolisSettings
    {
        // --- Legacy flat properties (kept for backward compat deserialization) ---
        public string GroqApiKey { get; set; } = "";
        public string GroqModel { get; set; } = "llama-3.3-70b-versatile";
        public string OpenRouterApiKey { get; set; } = "";
        public string OpenRouterModel { get; set; } = "openrouter/free";

        // --- New per-provider config ---
        public string LlmProvider { get; set; } = "Groq";
        public Dictionary<string, LlmProviderConfig> LlmProviderConfigs { get; set; }

        public string TtsProvider { get; set; } = "ElevenLabs";
        public string ElevenLabsApiKey { get; set; } = "";
        public string ElevenLabsVoiceId { get; set; } = "";
        public string GoogleApiKey { get; set; } = "";
        public string GoogleVoiceName { get; set; } = "ru-RU-Standard-A";
        public string LocalWindowsVoiceName { get; set; } = "";
        public string PollyAccessKey { get; set; } = "";
        public string PollySecretKey { get; set; } = "";
        public string PollyRegion { get; set; } = "us-east-1";
        public string PollyVoiceId { get; set; } = "Tatyana";
        public string FishAudioApiKey { get; set; } = "";
        public string FishAudioModel { get; set; } = "";
        public string FishAudioVoiceId { get; set; } = "";
        public bool FishRegionalVoices { get; set; } = false;
        public string FishVoiceLanguage { get; set; } = "auto";
        public bool ShowProviderIcons { get; set; } = true;
        public string Player2GameId { get; set; } = "01a2025b-7e2b-776c-a035-46b117be83bf";
        public string Player2VoiceId { get; set; } = "";
        public string Player2ApiUrl { get; set; } = Player2Provider.BaseUrl;
        public string OpenAiTtsApiKey { get; set; } = "";
        public string OpenAiTtsModel { get; set; } = "tts-1";
        public string OpenAiTtsVoice { get; set; } = "alloy";
        public string CustomTtsFormat { get; set; } = "";
        public string CustomTtsApiUrl { get; set; } = "";
        public string CustomTtsApiKey { get; set; } = "";
        public string CustomTtsModel { get; set; } = "tts-1";
        public string CustomTtsVoiceId { get; set; } = "";
        public string UiLanguage { get; set; } = GetDefaultUiLanguage();
        public string SystemPrompt { get; set; } = "You are Smart Lolis, a cute and clever desktop companion. Reply briefly, warmly, and with personality.";
        public int MaxTokens { get; set; } = 512;
        public int MaxHistoryMessages { get; set; } = 20;
        public bool EnableLlm { get; set; } = true;
        public bool EnableStreaming { get; set; } = true;
        public bool EnableTts { get; set; } = true;
        public bool EnableStereoPan { get; set; } = false;
        public bool EnableNarrator { get; set; } = false;
        public string NarratorVoiceId { get; set; } = "";
        public bool EnableCommandMode { get; set; } = true;
        public bool EnableVoiceInputButton { get; set; } = true;
        public string SttProvider { get; set; } = "Windows";
        public string OpenAiSttApiKey { get; set; } = "";
        public string GroqSttApiKey { get; set; } = "";
        public string VoskModelFolder { get; set; } = "";
        public bool EnableAutoMemoryCompression { get; set; } = true;
        public int MemoryCompressionThreshold { get; set; } = 20;
        public bool EnableInitiative { get; set; } = false;
        public int InitiativeIntervalMinutes { get; set; } = 30;
        public bool EnableVision { get; set; } = false;
        public bool VisionAutoMode { get; set; } = false;
        public bool EnableSelfManagement { get; set; } = false;
        public bool EnableImageGeneration { get; set; } = false;
        public bool EnablePcControl { get; set; } = false;
        public bool EnableCoding { get; set; } = false;
        public string CodingProjectFolder { get; set; } = "";
        public string CodingActivityName { get; set; } = "";
        public bool ObserveVsCode { get; set; }
        public bool EnableCodingActivity { get; set; } = true;
        public string ImageGenProvider { get; set; } = "LLM";
        public string ImageGenApiUrl { get; set; } = "";
        public Dictionary<string, string> ImageGenApiKeys { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string ImageGenModel { get; set; } = "dall-e-3";
        public string ImageGenSize { get; set; } = "1024x1024";
        public string ImageGenStylePrompt { get; set; } = "cute cartoon style, soft colors, simple children's drawing";
        public int TtsVolume { get; set; } = 80;

        private static string GetSettingsPath(MainPlugin plugin)
        {
            return ExtensionValue.BaseDirectory + $"\\SmartLolisSettings{plugin.MW.PrefixSave}.json";
        }

        public void Save(MainPlugin plugin)
        {
            try
            {
                string json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(GetSettingsPath(plugin), json);
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to save SmartLolis settings.", ex);
            }
        }

        public static SmartLolisSettings Load(MainPlugin plugin)
        {
            try
            {
                string path = GetSettingsPath(plugin);
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var settings = JsonConvert.DeserializeObject<SmartLolisSettings>(json) ?? new SmartLolisSettings();
                    settings.MigrateLegacyConfigs();
                    settings.EnsureDefaults();
                    return settings;
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to load SmartLolis settings.", ex);
            }

            var fresh = new SmartLolisSettings();
            fresh.EnsureDefaults();
            return fresh;
        }

        public void MigrateLegacyConfigs()
        {
            if (LlmProviderConfigs == null)
                LlmProviderConfigs = new Dictionary<string, LlmProviderConfig>(StringComparer.OrdinalIgnoreCase);

            if (!LlmProviderConfigs.ContainsKey("Groq"))
            {
                LlmProviderConfigs["Groq"] = new LlmProviderConfig
                {
                    ApiUrl = "https://api.groq.com/openai/v1/chat/completions",
                    ApiKey = GroqApiKey ?? "",
                    Model = GroqModel ?? "llama-3.3-70b-versatile"
                };
            }

            if (!LlmProviderConfigs.ContainsKey("OpenRouter"))
            {
                LlmProviderConfigs["OpenRouter"] = new LlmProviderConfig
                {
                    ApiUrl = "https://openrouter.ai/api/v1/chat/completions",
                    ApiKey = OpenRouterApiKey ?? "",
                    Model = OpenRouterModel ?? "google/gemma-4-31b-it:free"
                };
            }

            if (LlmProviderConfigs.TryGetValue("OpenRouter", out var orConfig))
            {
                if (orConfig.Model == "meta-llama/llama-3.3-8b-instruct:free"
                    || orConfig.Model == "google/gemma-3-27b-it:free"
                    || orConfig.Model == "qwen/qwen2.5-vl-32b-instruct:free"
                    || orConfig.Model == "nvidia/nemotron-nano-12b-v2-vl:free"
                    || orConfig.Model == "google/gemma-4-31b-it:free"
                    || orConfig.Model == "microsoft/mai-ds-r1:free")
                {
                    orConfig.Model = "openrouter/free";
                }
            }
        }

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern ushort GetUserDefaultUILanguage();

        internal static string GetDefaultUiLanguage()
        {
            var culture = CultureInfo.InstalledUICulture;
            // WPF or the game may override the current thread's UI culture.
            if (OperatingSystem.IsWindows())
            {
                try { culture = CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()); }
                catch (CultureNotFoundException) { }
            }
            return culture.TwoLetterISOLanguageName switch { "ru" => "ru", "zh" => "zh", _ => "en" };
        }

        public void EnsureDefaults()
        {
            if (string.IsNullOrWhiteSpace(UiLanguage)) UiLanguage = GetDefaultUiLanguage();
            if (string.IsNullOrWhiteSpace(Player2GameId)) Player2GameId = "01a2025b-7e2b-776c-a035-46b117be83bf";
            if (LlmProviderConfigs == null)
                LlmProviderConfigs = new Dictionary<string, LlmProviderConfig>(StringComparer.OrdinalIgnoreCase);

            var defaults = new Dictionary<string, LlmProviderConfig>(StringComparer.OrdinalIgnoreCase)
            {
                ["Ollama"] = new() { ApiUrl = "http://localhost:11434/v1/chat/completions", Model = "llama3.1:8b" },
                ["LM Studio"] = new() { ApiUrl = "http://localhost:1234/v1/chat/completions", Model = "" },
                ["OpenAI"] = new() { ApiUrl = "https://api.openai.com/v1/chat/completions", Model = "gpt-4o-mini" },
                ["Groq"] = new() { ApiUrl = "https://api.groq.com/openai/v1/chat/completions", Model = "llama-3.3-70b-versatile" },
                ["NVIDIA"] = new() { ApiUrl = "https://integrate.api.nvidia.com/v1/chat/completions", Model = "meta/llama3-70b-instruct" },
                ["Google"] = new() { ApiUrl = "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions", Model = "gemini-1.5-flash" },
                ["GitHub"] = new() { ApiUrl = "https://models.inference.ai.azure.com/chat/completions", Model = "gpt-4o-mini" },
                ["Cohere"] = new() { ApiUrl = "https://api.cohere.ai/v1/chat/completions", Model = "command-r" },
                ["Cerebras"] = new() { ApiUrl = "https://api.cerebras.ai/v1/chat/completions", Model = "llama-3.3-70b" },
                ["Mistral"] = new() { ApiUrl = "https://api.mistral.ai/v1/chat/completions", Model = "pixtral-12b-2409" },
                ["OpenRouter"] = new() { ApiUrl = "https://openrouter.ai/api/v1/chat/completions", Model = "openrouter/free" },
                ["Amazon Bedrock"] = new() { ApiUrl = "https://bedrock-runtime.us-east-1.amazonaws.com/openai/v1/chat/completions", Model = "openai.gpt-oss-120b-1:0" },
                ["Azure OpenAI"] = new() { ApiUrl = "", Model = "" },
                ["Anthropic"] = new() { ApiUrl = "https://api.anthropic.com/v1/chat/completions", Model = "claude-sonnet-4-6" },
                ["xAI"] = new() { ApiUrl = "https://api.x.ai/v1/chat/completions", Model = "grok-4" },
                ["Together AI"] = new() { ApiUrl = "https://api.together.xyz/v1/chat/completions", Model = "openai/gpt-oss-120b" },
                ["DeepSeek"] = new() { ApiUrl = "https://api.deepseek.com/v1/chat/completions", Model = "deepseek-chat" },
                ["DashScope"] = new() { ApiUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions", Model = "qwen-plus" },
                ["Zhipu"] = new() { ApiUrl = "https://open.bigmodel.cn/api/paas/v4/chat/completions", Model = "glm-4-flash" },
                ["SiliconFlow"] = new() { ApiUrl = "https://api.siliconflow.cn/v1/chat/completions", Model = "Qwen/Qwen2.5-72B-Instruct" },
                ["Kimi"] = new() { ApiUrl = "https://api.moonshot.ai/v1/chat/completions", Model = "kimi-k3.1-pro" },
                ["Custom"] = new() { ApiUrl = "", Model = "" },
            };

            foreach (var kvp in defaults)
            {
                if (!LlmProviderConfigs.ContainsKey(kvp.Key))
                    LlmProviderConfigs[kvp.Key] = kvp.Value;
            }

            if (string.IsNullOrWhiteSpace(ImageGenProvider))
                ImageGenProvider = "LLM";
            if (string.IsNullOrWhiteSpace(ImageGenModel))
                ImageGenModel = "dall-e-3";
            if (string.IsNullOrWhiteSpace(ImageGenSize))
                ImageGenSize = "1024x1024";

            if (CustomTtsFormat == "Fish Audio" || CustomTtsFormat == "OpenAI")
            {
                if (CustomTtsFormat == "Fish Audio")
                {
                    if (string.IsNullOrEmpty(FishAudioApiKey)) FishAudioApiKey = CustomTtsApiKey ?? "";
                    if (string.IsNullOrEmpty(FishAudioModel)) FishAudioModel = CustomTtsModel ?? "";
                    if (string.IsNullOrEmpty(FishAudioVoiceId)) FishAudioVoiceId = CustomTtsVoiceId ?? "";
                }
                else
                {
                    if (OpenAiTtsApiKey == "" && !string.IsNullOrEmpty(CustomTtsApiKey)) OpenAiTtsApiKey = CustomTtsApiKey;
                    if (!string.IsNullOrEmpty(CustomTtsModel)) OpenAiTtsModel = CustomTtsModel;
                    if (!string.IsNullOrEmpty(CustomTtsVoiceId)) OpenAiTtsVoice = CustomTtsVoiceId;
                }
                if (CustomTtsApiUrl == "https://api.fish.audio/v1/tts" || CustomTtsApiUrl == "https://api.openai.com/v1/audio/speech")
                    CustomTtsApiUrl = "";
                CustomTtsFormat = "Migrated";
            }
        }

        public LlmProviderConfig GetActiveLlmConfig()
        {
            EnsureDefaults();
            if (IsPlayer2) return new LlmProviderConfig { ApiUrl = Player2ApiUrl, Model = "", ApiKey = "" };
            string provider = LlmProvider ?? "Groq";
            if (LlmProviderConfigs.TryGetValue(provider, out var config))
                return config;
            return LlmProviderConfigs["Groq"];
        }

        public bool IsPlayer2 => string.Equals(LlmProvider, "Player2", StringComparison.OrdinalIgnoreCase);

        public bool RequiresLlmApiKey()
        {
            return !IsPlayer2 && !string.Equals(LlmProvider, "Ollama", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(LlmProvider, "LM Studio", StringComparison.OrdinalIgnoreCase);
        }

        public string GetImageGenApiUrl()
        {
            EnsureDefaults();
            if (ImageGenProvider == "LLM")
            {
                var config = GetActiveLlmConfig();
                return config.ApiUrl;
            }
            return ImageGenApiUrl ?? "";
        }

        public string GetImageGenApiKey()
        {
            EnsureDefaults();
            if (ImageGenProvider == "LLM")
            {
                var config = GetActiveLlmConfig();
                return config.ApiKey ?? "";
            }
            if (ImageGenApiKeys != null && ImageGenApiKeys.TryGetValue(ImageGenProvider ?? "", out var key))
                return key ?? "";
            return "";
        }

        public void SetImageGenApiKey(string key)
        {
            EnsureDefaults();
            if (ImageGenProvider == "LLM")
            {
                var config = GetActiveLlmConfig();
                config.ApiKey = key;
                return;
            }
            if (ImageGenApiKeys == null)
                ImageGenApiKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ImageGenApiKeys[ImageGenProvider ?? ""] = key ?? "";
        }
    }
}
