using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VPet.Plugin.SmartLolis
{
    public class SmartLolisImageGenService
    {
        private readonly HttpClient _httpClient;
        private readonly SmartLolisSettings _settings;

        public SmartLolisImageGenService(SmartLolisSettings settings)
        {
            _settings = settings;
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
            };
            _httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(180) };
        }

        public async Task<string> GenerateImageAsync(string prompt)
        {
            string provider = _settings.ImageGenProvider ?? "LLM";
            string model = _settings.ImageGenModel ?? "dall-e-3";
            string fullPrompt = string.IsNullOrWhiteSpace(_settings.ImageGenStylePrompt)
                ? prompt
                : $"{prompt}. Style: {_settings.ImageGenStylePrompt}";

            SmartLolisLog.Info($"Image generation started. Provider: {provider}, Model: {model}, Size: {_settings.ImageGenSize}, Prompt: {fullPrompt}");

            return provider switch
            {
                "Pollinations" => await GeneratePollinationsAsync(fullPrompt, model),
                "HuggingFace" => await GenerateHuggingFaceAsync(fullPrompt, model),
                "Stability AI" => await GenerateStabilityAsync(fullPrompt, model),
                "Eden AI" => await GenerateEdenAiAsync(fullPrompt, model),
                "Replicate" => await GenerateReplicateAsync(fullPrompt, model),
                "Cloudflare" => await GenerateCloudflareAsync(fullPrompt, model),
                _ => await GenerateOpenAiCompatibleAsync(fullPrompt, model),
            };
        }

        private async Task<string> GenerateOpenAiCompatibleAsync(string prompt, string model)
        {
            string apiKey = _settings.GetImageGenApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("Set an API key for the image generation provider in Smart Lolis Settings.");

            string imageUrl = DeriveImageEndpoint(_settings.GetImageGenApiUrl());

            var requestBody = new
            {
                model = model,
                prompt = prompt,
                size = _settings.ImageGenSize,
                n = 1,
                response_format = "b64_json"
            };

            string json = JsonConvert.SerializeObject(requestBody);

            using var request = new HttpRequestMessage(HttpMethod.Post, imageUrl);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await _httpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                SmartLolisLog.Error($"Image generation returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception(ParseError(body));
            }

            string base64 = ParseImageResponse(body);
            SmartLolisLog.Info($"Image generation completed. Base64 length: {base64.Length}");
            return base64;
        }

        private async Task<string> GeneratePollinationsAsync(string prompt, string model)
        {
            string baseUrl = _settings.GetImageGenApiUrl();
            if (string.IsNullOrWhiteSpace(baseUrl))
                baseUrl = "https://image.pollinations.ai/prompt/";

            string encodedPrompt = HttpUtility.UrlEncode(prompt);
            string size = _settings.ImageGenSize ?? "1024x1024";
            string url = $"{baseUrl.TrimEnd('/')}/{encodedPrompt}?width={size.Split('x')[0]}&height={size.Split('x')[1]}&model={model}&nologo=true";

            SmartLolisLog.Info($"Pollinations request: {url}");

            using var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync();
                SmartLolisLog.Error($"Pollinations returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception($"Pollinations error: {(int)response.StatusCode} {response.ReasonPhrase}");
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync();
            string base64 = Convert.ToBase64String(bytes);
            SmartLolisLog.Info($"Pollinations image downloaded. Base64 length: {base64.Length}");
            return base64;
        }

        private async Task<string> GenerateHuggingFaceAsync(string prompt, string model)
        {
            string apiKey = _settings.GetImageGenApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("Set a Hugging Face access token in Smart Lolis Settings.");

            string baseUrl = _settings.GetImageGenApiUrl();
            if (string.IsNullOrWhiteSpace(baseUrl))
                baseUrl = "https://api-inference.huggingface.co/models/";

            string url = baseUrl.TrimEnd('/') + "/" + model;

            var requestBody = new { inputs = prompt };
            string json = JsonConvert.SerializeObject(requestBody);

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync();
                SmartLolisLog.Error($"HuggingFace returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception(ParseError(body));
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync();
            string base64 = Convert.ToBase64String(bytes);
            SmartLolisLog.Info($"HuggingFace image downloaded. Base64 length: {base64.Length}");
            return base64;
        }

        private async Task<string> GenerateStabilityAsync(string prompt, string model)
        {
            string apiKey = _settings.GetImageGenApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("Set a Stability AI API key in Smart Lolis Settings.");

            string url = _settings.GetImageGenApiUrl();
            if (string.IsNullOrWhiteSpace(url))
                url = "https://api.stability.ai/v2beta/stable-image/generate/core";

            using var form = new MultipartFormDataContent();
            void AddField(string name, string value)
            {
                var content = new StringContent(value);
                content.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = $"\"{name}\"" };
                content.Headers.ContentType = null;
                form.Add(content);
            }
            AddField("prompt", prompt);
            AddField("model", model);
            AddField("output_format", "png");

            string size = _settings.ImageGenSize ?? "1024x1024";
            var parts = size.Split('x');
            if (parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h))
            {
                AddField("width", w.ToString());
                AddField("height", h.ToString());
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = form;
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                SmartLolisLog.Error($"Stability AI returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception(ParseError(body));
            }

            var json = JObject.Parse(body);
            string b64 = json["image"]?.ToString();
            if (!string.IsNullOrWhiteSpace(b64))
            {
                SmartLolisLog.Info($"Stability AI image completed. Base64 length: {b64.Length}");
                return b64;
            }

            throw new Exception("Stability AI response has no image data.");
        }

        private async Task<string> GenerateEdenAiAsync(string prompt, string model)
        {
            string apiKey = _settings.GetImageGenApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("Set an Eden AI API key in Smart Lolis Settings.");

            string url = _settings.GetImageGenApiUrl();
            if (string.IsNullOrWhiteSpace(url))
                url = "https://api.edenai.run/v1/image/generation";

            string size = _settings.ImageGenSize ?? "1024x1024";

            var requestBody = new
            {
                providers = model,
                text = prompt,
                resolution = size,
                fallback_providers = ""
            };

            string json = JsonConvert.SerializeObject(requestBody);

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await _httpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                SmartLolisLog.Error($"Eden AI returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception(ParseError(body));
            }

            var jsonResp = JObject.Parse(body);
            string b64 = jsonResp["items"]?[0]?["image"]?["image_base64"]?.ToString();
            if (!string.IsNullOrWhiteSpace(b64))
            {
                SmartLolisLog.Info($"Eden AI image completed. Base64 length: {b64.Length}");
                return b64;
            }

            string imgUrl = jsonResp["items"]?[0]?["image"]?["image_resource_url"]?.ToString();
            if (!string.IsNullOrWhiteSpace(imgUrl))
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                byte[] bytes = await client.GetByteArrayAsync(imgUrl);
                string result = Convert.ToBase64String(bytes);
                SmartLolisLog.Info($"Eden AI image downloaded. Base64 length: {result.Length}");
                return result;
            }

            throw new Exception("Eden AI response has no image data.");
        }

        private async Task<string> GenerateReplicateAsync(string prompt, string model)
        {
            string apiKey = _settings.GetImageGenApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("Set a Replicate API token in Smart Lolis Settings.");

            string size = _settings.ImageGenSize ?? "1024x1024";
            var parts = size.Split('x');
            int width = parts.Length > 0 && int.TryParse(parts[0], out int w) ? w : 1024;
            int height = parts.Length > 1 && int.TryParse(parts[1], out int h) ? h : 1024;

            string createUrl = $"https://api.replicate.com/v1/models/{model}/predictions";

            var requestBody = new
            {
                input = new
                {
                    prompt = prompt,
                    width = width,
                    height = height
                }
            };

            string json = JsonConvert.SerializeObject(requestBody);

            using var request = new HttpRequestMessage(HttpMethod.Post, createUrl);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Add("Prefer", "wait");

            using var response = await _httpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                SmartLolisLog.Error($"Replicate returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception(ParseError(body));
            }

            var jsonResp = JObject.Parse(body);
            string status = jsonResp["status"]?.ToString();

            if (status == "succeeded")
            {
                return await ExtractReplicateOutput(jsonResp);
            }

            if (status == "failed" || status == "canceled")
                throw new Exception($"Replicate prediction {status}.");

            string getUrl = jsonResp["urls"]?["get"]?.ToString();
            if (string.IsNullOrWhiteSpace(getUrl))
                throw new Exception("Replicate response has no polling URL.");

            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(2000);
                using var pollReq = new HttpRequestMessage(HttpMethod.Get, getUrl);
                pollReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                using var pollResp = await _httpClient.SendAsync(pollReq);
                string pollBody = await pollResp.Content.ReadAsStringAsync();
                var pollJson = JObject.Parse(pollBody);
                string pollStatus = pollJson["status"]?.ToString();

                if (pollStatus == "succeeded")
                    return await ExtractReplicateOutput(pollJson);

                if (pollStatus == "failed" || pollStatus == "canceled")
                    throw new Exception($"Replicate prediction {pollStatus}.");
            }

            throw new Exception("Replicate prediction timed out.");
        }

        private async Task<string> ExtractReplicateOutput(JObject json)
        {
            var output = json["output"];
            if (output == null)
                throw new Exception("Replicate response has no output.");

            if (output.Type == JTokenType.Array && output.HasValues)
            {
                string imgUrl = output[0]?.ToString();
                if (!string.IsNullOrWhiteSpace(imgUrl))
                {
                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                    byte[] bytes = await client.GetByteArrayAsync(imgUrl);
                    return Convert.ToBase64String(bytes);
                }
            }

            string singleUrl = output.ToString();
            if (!string.IsNullOrWhiteSpace(singleUrl))
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                byte[] bytes = await client.GetByteArrayAsync(singleUrl);
                return Convert.ToBase64String(bytes);
            }

            throw new Exception("Replicate output has no image URL.");
        }

        private async Task<string> GenerateCloudflareAsync(string prompt, string model)
        {
            string apiKey = _settings.GetImageGenApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("Set a Cloudflare API token in Smart Lolis Settings.");

            string baseUrl = _settings.GetImageGenApiUrl();
            if (string.IsNullOrWhiteSpace(baseUrl))
                baseUrl = "https://api.cloudflare.com/client/v4/accounts/YOUR_ACCOUNT_ID/ai/run/";

            string url = baseUrl.TrimEnd('/') + "/" + model;

            var requestBody = new { prompt = prompt };
            string json = JsonConvert.SerializeObject(requestBody);

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await _httpClient.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                SmartLolisLog.Error($"Cloudflare returned {(int)response.StatusCode} {response.ReasonPhrase}.{Environment.NewLine}{body}");
                throw new Exception(ParseError(body));
            }

            var jsonResp = JObject.Parse(body);

            if (!jsonResp["success"]?.Value<bool>() ?? false)
                throw new Exception("Cloudflare request was not successful: " + body);

            string b64 = jsonResp["result"]?["image"]?.ToString();
            if (!string.IsNullOrWhiteSpace(b64))
            {
                SmartLolisLog.Info($"Cloudflare image completed. Base64 length: {b64.Length}");
                return b64;
            }

            string imgUrl = jsonResp["result"]?["image_url"]?.ToString();
            if (!string.IsNullOrWhiteSpace(imgUrl))
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                byte[] bytes = await client.GetByteArrayAsync(imgUrl);
                string result = Convert.ToBase64String(bytes);
                SmartLolisLog.Info($"Cloudflare image downloaded. Base64 length: {result.Length}");
                return result;
            }

            throw new Exception("Cloudflare response has no image data.");
        }

        private static string DeriveImageEndpoint(string chatUrl)
        {
            if (string.IsNullOrWhiteSpace(chatUrl))
                return "https://api.openai.com/v1/images/generations";

            int idx = chatUrl.IndexOf("/chat/completions", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
                return chatUrl.Substring(0, idx) + "/images/generations";

            return chatUrl.TrimEnd('/') + "/images/generations";
        }

        private static string ParseImageResponse(string body)
        {
            var json = JObject.Parse(body);
            var data = json["data"];
            if (data == null || data.Type != JTokenType.Array || !data.HasValues)
                throw new Exception("Image generation response missing 'data' array.");

            var first = data[0];
            string b64 = first["b64_json"]?.ToString();
            if (!string.IsNullOrWhiteSpace(b64))
                return b64;

            string url = first["url"]?.ToString();
            if (!string.IsNullOrWhiteSpace(url))
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                byte[] bytes = client.GetByteArrayAsync(url).Result;
                return Convert.ToBase64String(bytes);
            }

            throw new Exception("Image generation response has no b64_json or url.");
        }

        private static string ParseError(string body)
        {
            try
            {
                var json = JObject.Parse(body);
                return json["error"]?["message"]?.ToString() ?? body;
            }
            catch
            {
                return body;
            }
        }
    }
}
