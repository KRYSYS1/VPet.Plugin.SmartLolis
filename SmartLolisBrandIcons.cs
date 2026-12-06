using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VPet.Plugin.SmartLolis
{
    internal static class SmartLolisBrandIcons
    {
        internal static bool Enabled { get; set; } = true;
        // Like the reference UI, fetch only known brand assets, never a model-derived URL.
        // Icon requests do not carry API credentials or referrers.
        private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(6) };
        private static readonly HttpClient FaviconClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        private static readonly Dictionary<string, Task<ImageSource>> Cache = new();
        private static string Asset(string brand) => "https://unpkg.com/@lobehub/icons-static-png@2.7.0/light/" + brand + ".png";
        // LobeHub icons, MIT, Copyright 2023 LobeHub. Trademarks belong to their owners.
        // https://github.com/lobehub/lobe-icons/blob/master/LICENSE
        static SmartLolisBrandIcons()
        {
            foreach (string brand in new[] { "openai", "openrouter", "google", "ollama", "elevenlabs", "groq", "nvidia", "github", "cohere", "cerebras", "mistral", "lmstudio", "deepseek", "meta", "qwen", "microsoft", "aws" })
                Sources[brand] = Asset(brand);
            Sources["anthropic"] = Asset("claude");
            Sources["fish"] = Asset("fishaudio");
            foreach (string brand in new[] { "grok", "minimax", "kimi", "zhipu" }) Sources[brand] = Asset(brand);
            foreach (string brand in new[] { "openrouter", "google", "nvidia", "cohere", "cerebras", "mistral", "deepseek", "meta", "qwen", "microsoft", "aws", "minimax", "kimi", "zhipu", "together", "huggingface", "stability", "cloudflare" })
                Sources[brand] = Asset(brand + "-color");
            Sources["anthropic"] = Asset("claude-color");
            Sources["replicate"] = Asset("replicate");
            Sources["pollinations"] = Asset("pollinations");
            Sources["edenai"] = "https://www.edenai.co/favicon.ico";
            Sources["player2"] = "https://player2.game/icons/apple-touch-icon.png";
            Sources["vosk"] = "https://alphacephei.com/favicon.ico";
            Sources["siliconflow"] = Asset("siliconcloud-color");
            Sources["bedrock"] = Asset("bedrock-color");
            Sources["azure"] = Asset("azure-color");
            Sources["xai"] = Asset("xai");
        }
        private static readonly Dictionary<string, string> Sources = new(StringComparer.OrdinalIgnoreCase)
        {
            ["openai"] = "https://openai.com/favicon.ico",
            ["openrouter"] = "https://openrouter.ai/favicon.ico",
            ["google"] = "https://www.gstatic.com/images/branding/productlogos/ai_studio/v1/web-32dp/logo_ai_studio_color_1x_web_32dp.png",
            ["ollama"] = "https://ollama.com/public/icon-16x16.png",
            ["elevenlabs"] = "https://elevenlabs.io/favicon.ico",
            ["fish"] = "https://fish.audio/favicon.ico",
            ["groq"] = "https://groq.com/favicon.ico",
            ["nvidia"] = "https://www.nvidia.com/favicon.ico",
            ["github"] = "https://github.com/favicon.ico",
            ["cohere"] = "https://cohere.com/favicon.ico",
            ["cerebras"] = "https://www.cerebras.ai/favicon.ico",
            ["mistral"] = "https://mistral.ai/favicon.ico",
            ["lmstudio"] = "https://lmstudio.ai/favicon.ico",
            ["anthropic"] = "https://www.anthropic.com/favicon.ico",
            ["deepseek"] = "https://www.deepseek.com/favicon.ico",
            ["meta"] = "https://www.meta.com/favicon.ico",
            ["qwen"] = "https://qwen.ai/favicon.ico",
            ["microsoft"] = "https://www.microsoft.com/favicon.ico",
            ["aws"] = "https://a0.awsstatic.com/libra-css/images/site/fav/favicon.ico"
        };

        internal static string Brand(string value, bool model)
        {
            string name = (value ?? "").ToLowerInvariant().Replace(" ", "");
            if (!model)
            {
                if (name == "fishaudio") return "fish";
                if (name == "localwindows" || name == "windows") return "microsoft";
                if (name == "polly") return "aws";
                if (name == "togetherai") return "together";
                if (name == "stabilityai") return "stability";
                if (name == "dashscope") return "qwen";
                if (name == "amazonbedrock") return "bedrock";
                if (name == "azureopenai") return "azure";
                if (name == "llm" || name == "custom") return "generic";
                return Sources.ContainsKey(name) ? name : null;
            }
            var parts = name.Split('/');
            string family = parts[parts.Length - 1];
            string brand = family.StartsWith("gpt") || System.Text.RegularExpressions.Regex.IsMatch(family, @"^o[1-9](?:$|[-.])") || family.StartsWith("dall-e") || family.StartsWith("tts-") ? "openai"
                : family.StartsWith("claude") ? "anthropic" : family.StartsWith("gemini") || family.StartsWith("gemma") ? "google"
                : family.StartsWith("llama") ? "meta" : family.StartsWith("qwen") || family.StartsWith("qwq") ? "qwen"
                : family.StartsWith("deepseek") ? "deepseek" : family.StartsWith("mistral") || family.StartsWith("mixtral") ? "mistral"
                : family.StartsWith("phi") ? "microsoft" : family.StartsWith("nemotron") ? "nvidia"
                : family.StartsWith("grok") ? "grok" : family.StartsWith("glm") ? "zhipu" : family.StartsWith("kimi") ? "kimi"
                : family.StartsWith("minimax") ? "minimax" : family.StartsWith("command") ? "cohere" : null;
            if (parts.Length > 1)
            {
                string owner = parts[0];
                if (parts.Length > 2 || !(owner == brand || owner == "meta-llama" && brand == "meta" || owner == "mistralai" && brand == "mistral" || owner == "ollama" || owner == "alibaba" && brand == "qwen" || owner == "x-ai" && brand == "grok" || owner == "moonshotai" && brand == "kimi" || (owner is "z-ai" or "thudm") && brand == "zhipu" || owner == "deepseek-ai" && brand == "deepseek")) return null;
            }
            return brand;
        }

        internal static void Decorate(Button button, string provider = null)
        {
            string text = button.Content as string;
            if (button.Content is StackPanel existing)
                foreach (var child in existing.Children) if (child is TextBlock label) text = label.Text;
            if (text == null) return;
            if (!Enabled) { button.Content = text; return; }
            string brand = Brand(provider ?? button.Tag?.ToString() ?? text, false);
            if (brand != null) button.Content = Label(text, brand);
        }

        internal static async Task SetFieldIcon(Image image, string model, string provider, string apiUrl)
        {
            object version = new object(); image.Tag = version;
            image.Source = null; image.Visibility = Visibility.Collapsed;
            if (string.Equals(provider, "Player2", StringComparison.OrdinalIgnoreCase)) return;
            if (!Enabled) return;
            string brand = Brand(model, true) ?? Brand(provider, false);
            var bitmap = brand != null && brand != "generic" ? await Cached(Sources[brand]) : await CustomIcon(apiUrl);
            if (Enabled && ReferenceEquals(image.Tag, version) && bitmap != null)
            { image.Source = bitmap; image.Visibility = Visibility.Visible; }
        }

        private static Task<ImageSource> CustomIcon(string apiUrl)
        {
            if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.IsLoopback || !string.IsNullOrEmpty(uri.UserInfo)) return Task.FromResult<ImageSource>(null);
            string origin = uri.GetLeftPart(UriPartial.Authority);
            string key = "favicon:" + origin;
            if (!Cache.TryGetValue(key, out var task)) Cache[key] = task = FindFavicon(origin);
            return task;
        }

        private static async Task<ImageSource> FindFavicon(string origin)
        {
            foreach (string extension in new[] { ".ico", ".svg", ".png" })
            {
                if (!Enabled) break;
                var icon = await Download(origin + "/favicon" + extension, FaviconClient);
                if (icon != null) return icon;
            }
            return null;
        }

        private static Task<ImageSource> Cached(string url)
        {
            if (!Cache.TryGetValue(url, out var task)) Cache[url] = task = Download(url);
            return task;
        }

        internal static async void DecorateCustom(Button button, string apiUrl)
        {
            Decorate(button, "Custom");
            if (!Enabled || button.Content is not StackPanel panel || panel.Children[0] is not Image image) return;
            var bitmap = await CustomIcon(apiUrl);
            if (Enabled && ReferenceEquals(button.Content, panel) && bitmap != null)
            { image.Source = bitmap; image.Visibility = Visibility.Visible; }
        }

        internal static void DecorateModels(ComboBox combo)
        {
            string text = combo.Text;
            combo.SetValue(System.Windows.Controls.TextSearch.TextPathProperty, "Tag");
            foreach (var entry in combo.Items)
            {
                if (entry is not ComboBoxItem item) continue;
                string id = item.Tag?.ToString() ?? item.Content as string;
                if (id == null) continue;
                item.Tag ??= id;
                if (!Enabled) { item.Content = id; continue; }
                string brand = Brand(id, true);
                if (brand != null) item.Content = Label(id, brand);
            }
            combo.Text = text;
        }

        private static StackPanel Label(string text, string brand)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            var image = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0), Visibility = Visibility.Collapsed };
            panel.Children.Add(image);
            panel.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            if (brand == "generic")
            {
                image.Source = new DrawingImage(new GeometryDrawing(Brushes.Transparent, new Pen(Brushes.SteelBlue, 1.5), Geometry.Parse("M2,2 L14,2 14,14 2,14 Z M5,6 L11,6 M5,10 L11,10")));
                image.Visibility = Visibility.Visible;
            }
            else SetImage(image, brand);
            return panel;
        }

        private static async void SetImage(Image image, string brand)
        {
            try
            {
                var bitmap = await Cached(Sources[brand]);
                if (bitmap != null && Enabled) { image.Source = bitmap; image.Visibility = Visibility.Visible; }
            }
            catch { /* Missing or unsupported favicon leaves the text intact. */ }
        }

        private static async Task<ImageSource> Download(string url, HttpClient client = null)
        {
            try
            {
                using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(6));
                using var response = await (client ?? Client).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 262144) return null;
                using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
                using var memory = new MemoryStream();
                byte[] buffer = new byte[8192]; int count;
                while ((count = await input.ReadAsync(buffer.AsMemory(), timeout.Token)) > 0)
                {
                    if (memory.Length + count > 262144) return null;
                    memory.Write(buffer, 0, count);
                }
                memory.Position = 0;
                if (url.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) || response.Content.Headers.ContentType?.MediaType == "image/svg+xml")
                    return SmartLolisSvgIcon.Read(memory);
                var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 32; bitmap.StreamSource = memory; bitmap.EndInit(); bitmap.Freeze();
                return bitmap;
            }
            catch { return null; }
        }
    }
}
