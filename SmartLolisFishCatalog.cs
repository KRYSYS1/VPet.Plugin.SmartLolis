using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace VPet.Plugin.SmartLolis
{
    internal sealed class FishVoiceChoice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Display => Name + "  ·  " + Id;
    }

    internal static class SmartLolisFishCatalog
    {
        internal static List<FishVoiceChoice> Parse(string json)
        {
            var root = JObject.Parse(json);
            return ((root["items"] ?? root["data"]) as JArray ?? new JArray()).OfType<JObject>()
                .Where(v => !(v.Value<bool?>("dmca_taken_down") ?? false) && string.IsNullOrEmpty(v.Value<string>("takedown_category")))
                .Where(v => v["type"] == null || v.Value<string>("type") == "tts")
                .Where(v => v["state"] == null || v.Value<string>("state") == "trained")
                .Select(v => new FishVoiceChoice { Id = (string)(v["_id"] ?? v["id"]), Name = (string)(v["title"] ?? v["name"]) })
                .Where(v => !string.IsNullOrWhiteSpace(v.Id))
                .Select(v => { if (string.IsNullOrWhiteSpace(v.Name)) v.Name = v.Id; return v; }).ToList();
        }

        internal static bool HasMore(JObject root, int page, int count)
        {
            if (count == 0 || root.Value<bool?>("has_more") == false) return false;
            foreach (string key in new[] { "total", "accessible_upper_bound" })
                if (root.Value<int?>(key) is int bound && page * 100 >= bound) return false;
            if (root.Value<int?>("max_page") is int max && page >= max) return false;
            if (root.Value<int?>("max_offset") is int offset && page * 100 > offset) return false;
            return root.Value<bool?>("has_more") == true || count >= 100;
        }
    }
}
