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
        // Pinned PNG assets avoid SVG dependencies in WPF. No API credentials or referrer.
        private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(6) };
        private static readonly Dictionary<string, Task<BitmapSource>> Cache = new();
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
                if (name == "localwindows") return "microsoft";
                if (name == "polly") return "aws";
                if (name == "togetherai") return "together";
                if (name == "stabilityai") return "stability";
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
                if (parts.Length > 2 || !(owner == brand || owner == "meta-llama" && brand == "meta" || owner == "mistralai" && brand == "mistral" || owner == "ollama" || owner == "alibaba" && brand == "qwen" || owner == "x-ai" && brand == "grok" || owner == "moonshotai" && brand == "kimi" || owner == "z-ai" && brand == "zhipu")) return null;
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
            string url = null;
            if (brand != null && brand != "generic") url = Sources[brand];
            else if (IsRelay(apiUrl))
            {
                image.Source = RelayIcon(); image.Visibility = Visibility.Visible; return;
            }
            else url = Favicon(apiUrl);
            if (url == null) return;
            var bitmap = await Cached(url);
            if (Enabled && ReferenceEquals(image.Tag, version) && bitmap != null)
            { image.Source = bitmap; image.Visibility = Visibility.Visible; }
        }

        private static string Favicon(string apiUrl)
        {
            if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.IsLoopback || !string.IsNullOrEmpty(uri.UserInfo)) return null;
            return new UriBuilder("https", uri.Host, uri.Port, "/favicon.ico").Uri.ToString();
        }

        private static bool IsRelay(string apiUrl) => Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == "https" && string.Equals(uri.Host, "codex-relay.codes", StringComparison.OrdinalIgnoreCase);

        // WPF drawing of Relay's verified favicon.svg; no general SVG parser or remote code.
        private static DrawingImage RelayIcon()
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(new LinearGradientBrush(Color.FromRgb(44, 49, 57), Color.FromRgb(22, 25, 29), 90), null,
                new RectangleGeometry(new Rect(0, 0, 32, 32), 8, 8)));
            var gold = new LinearGradientBrush(Color.FromRgb(245, 154, 42), Color.FromRgb(255, 207, 115), 315);
            var pen = new Pen(gold, 2.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            group.Children.Add(new GeometryDrawing(null, pen, Geometry.Parse("M9.6,25 L9.6,7.4 16.6,7.4 A4.9,4.9 0 0 1 16.6,17.2 L9.6,17.2 M25.4,23.6 L27.2,23.6 M12.4,17.2 L20.6,22.4")));
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(27, 30, 35)), new Pen(new SolidColorBrush(Color.FromRgb(248, 172, 61)), 1.9), new EllipseGeometry(new Point(12.4, 17.2), 2.3, 2.3)));
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(255, 217, 138)), null, new EllipseGeometry(new Point(22.6, 23.6), 2.4, 2.4)));
            var image = new DrawingImage(group); image.Freeze(); return image;
        }

        private static Task<BitmapSource> Cached(string url)
        {
            if (!Cache.TryGetValue(url, out var task)) Cache[url] = task = Download(url);
            return task;
        }

        internal static async void DecorateCustom(Button button, string apiUrl)
        {
            Decorate(button, "Custom");
            if (!Enabled || button.Content is not StackPanel panel || panel.Children[0] is not Image image) return;
            if (IsRelay(apiUrl))
            {
                image.Source = RelayIcon(); image.Visibility = Visibility.Visible; return;
            }
            string url = Favicon(apiUrl);
            if (url == null) return;
            var bitmap = await Cached(url);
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
                if (!Cache.TryGetValue(brand, out var task)) Cache[brand] = task = Download(Sources[brand]);
                var bitmap = await task;
                if (bitmap != null && Enabled) { image.Source = bitmap; image.Visibility = Visibility.Visible; }
            }
            catch { /* Missing or unsupported favicon leaves the text intact. */ }
        }

        private static async Task<BitmapSource> Download(string url)
        {
            try
            {
                using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 262144) return null;
                using var input = await response.Content.ReadAsStreamAsync();
                using var memory = new MemoryStream();
                byte[] buffer = new byte[8192]; int count;
                while ((count = await input.ReadAsync(buffer, 0, buffer.Length)) > 0)
                {
                    if (memory.Length + count > 262144) return null;
                    memory.Write(buffer, 0, count);
                }
                memory.Position = 0;
                var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 32; bitmap.StreamSource = memory; bitmap.EndInit(); bitmap.Freeze();
                return bitmap;
            }
            catch { return null; }
        }
    }
}
