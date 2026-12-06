using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VPet.Plugin.SmartLolis
{
    public class OpenAiCompatibleProvider
    {
        public HttpRequestMessage BuildRequest(
            string apiUrl,
            IReadOnlyList<ConversationMessage> messages,
            string systemPrompt,
            string model,
            int maxTokens,
            bool streaming,
            string apiKey)
        {
            var apiMessages = new List<object>();
            if (!string.IsNullOrWhiteSpace(systemPrompt))
                apiMessages.Add(new { role = "system", content = systemPrompt });

            foreach (var m in messages)
            {
                if (m.HasImage)
                {
                    var contentParts = new List<object>
                    {
                        new { type = "text", text = m.Content ?? "" },
                        new { type = "image_url", image_url = new { url = $"data:image/png;base64,{m.ImageBase64}" } }
                    };
                    apiMessages.Add(new { role = m.Role, content = contentParts });
                }
                else
                {
                    apiMessages.Add(new { role = m.Role, content = m.Content });
                }
            }

            var body = new
            {
                model = string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model,
                max_tokens = maxTokens > 0 ? maxTokens : 512,
                messages = apiMessages.ToArray(),
                stream = streaming
            };

            var endpoint = new System.UriBuilder(apiUrl.Trim());
            if (IsAzure(endpoint.Uri) && endpoint.Path.TrimEnd('/').Length == 0)
                endpoint.Path = "/openai/v1";
            string path = endpoint.Path.TrimEnd('/');
            if (path.Length == 0)
                endpoint.Path = "/v1/chat/completions";
            else if (path.EndsWith("/v1", System.StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith("/openai", System.StringComparison.OrdinalIgnoreCase))
                endpoint.Path = path + "/chat/completions";
            var request = new HttpRequestMessage(HttpMethod.Post, endpoint.Uri);
            request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            ApplyApiKey(request, apiKey);
            return request;
        }

        internal static bool IsAzure(System.Uri uri) => uri.Scheme == "https" &&
            (uri.Host.EndsWith(".openai.azure.com", System.StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith(".services.ai.azure.com", System.StringComparison.OrdinalIgnoreCase));

        internal static void ApplyApiKey(HttpRequestMessage request, string apiKey, bool listingModels = false)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) return;
            var uri = request.RequestUri;
            if (IsAzure(uri)) request.Headers.Add("api-key", apiKey.Trim());
            else if (listingModels && uri.Scheme == "https" && uri.Host == "api.anthropic.com")
            {
                request.Headers.Add("x-api-key", apiKey.Trim());
                request.Headers.Add("anthropic-version", "2023-06-01");
            }
            else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        }

        public string ParseResponse(string body)
        {
            var result = JObject.Parse(body);
            if (result["error"] != null)
                throw new System.InvalidOperationException(ParseError(body));
            var first = (result["choices"] as JArray)?.FirstOrDefault() as JObject;
            return first?["message"]?["content"]?.ToString() ?? string.Empty;
        }

        public string ParseStreamEvent(string eventData)
        {
            if (string.IsNullOrWhiteSpace(eventData) || eventData.Trim() == "[DONE]")
                return null;
            var obj = JObject.Parse(eventData);
            if (obj["error"] != null)
                throw new System.InvalidOperationException(ParseError(eventData));
            var first = (obj["choices"] as JArray)?.FirstOrDefault() as JObject;
            return first?["delta"]?["content"]?.ToString();
        }

        public string ParseError(string body)
        {
            try
            {
                var error = JObject.Parse(body);
                return error["error"]?.ToString() ?? body;
            }
            catch
            {
                return body;
            }
        }
    }
}
