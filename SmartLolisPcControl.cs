using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace VPet.Plugin.SmartLolis
{
    public static class SmartLolisPcControl
    {
        private static readonly Dictionary<string, string> Apps = new(StringComparer.OrdinalIgnoreCase)
        {
            ["calculator"] = "calc.exe",
            ["калькулятор"] = "calc.exe",
            ["notepad"] = "notepad.exe",
            ["блокнот"] = "notepad.exe",
            ["paint"] = "mspaint.exe",
            ["пейнт"] = "mspaint.exe",
            ["taskmanager"] = "taskmgr.exe",
            ["task manager"] = "taskmgr.exe",
            ["диспетчер задач"] = "taskmgr.exe",
            ["explorer"] = "explorer.exe",
            ["проводник"] = "explorer.exe",
            ["settings"] = "ms-settings:",
            ["windowssettings"] = "ms-settings:",
            ["windows settings"] = "ms-settings:",
            ["настройки"] = "ms-settings:",
            ["настройки windows"] = "ms-settings:",
            ["параметры"] = "ms-settings:",
            ["параметры windows"] = "ms-settings:",
            ["controlpanel"] = "control.exe",
            ["control panel"] = "control.exe",
            ["панель управления"] = "control.exe",
            ["regedit"] = "regedit.exe",
            ["реестр"] = "regedit.exe",
            ["registry"] = "regedit.exe",
            ["soundsettings"] = "ms-settings:sound",
            ["звук"] = "ms-settings:sound",
            ["звукwindows"] = "ms-settings:sound",
            ["bluetooth"] = "ms-settings:bluetooth",
            ["блютуз"] = "ms-settings:bluetooth",
            ["bluetooth settings"] = "ms-settings:bluetooth",
            ["network"] = "ms-settings:network",
            ["сеть"] = "ms-settings:network",
            ["network settings"] = "ms-settings:network",
            ["notifications"] = "ms-settings:notifications",
            ["уведомления"] = "ms-settings:notifications",
        };

        private static readonly Dictionary<string, string> Sites = new(StringComparer.OrdinalIgnoreCase)
        {
            ["youtube"] = "https://www.youtube.com",
            ["ютуб"] = "https://www.youtube.com",
            ["ютиуб"] = "https://www.youtube.com",
            ["youtubemusic"] = "https://music.youtube.com",
            ["youtube music"] = "https://music.youtube.com",
            ["музыка youtube"] = "https://music.youtube.com",
            ["google"] = "https://www.google.com",
            ["гугл"] = "https://www.google.com",
            ["браузер"] = "https://www.google.com",
            ["browser"] = "https://www.google.com",
            ["gmail"] = "https://mail.google.com",
            ["почта"] = "https://mail.google.com",
            ["мейл"] = "https://mail.google.com",
            ["mail"] = "https://mail.google.com",
            ["maps"] = "https://maps.google.com",
            ["карты"] = "https://maps.google.com",
            ["google maps"] = "https://maps.google.com",
            ["translate"] = "https://translate.google.com",
            ["перевод"] = "https://translate.google.com",
            ["переводчик"] = "https://translate.google.com",
            ["google translate"] = "https://translate.google.com",
            ["drive"] = "https://drive.google.com",
            ["диск"] = "https://drive.google.com",
            ["docs"] = "https://docs.google.com",
            ["vk"] = "https://vk.com",
            ["вк"] = "https://vk.com",
            ["telegram"] = "https://web.telegram.org",
            ["телеграм"] = "https://web.telegram.org",
            ["twitch"] = "https://www.twitch.tv",
            ["твич"] = "https://www.twitch.tv",
            ["discord"] = "https://discord.com/app",
            ["дискорд"] = "https://discord.com/app",
            ["github"] = "https://github.com",
            ["гитхаб"] = "https://github.com",
            ["chatgpt"] = "https://chatgpt.com",
            ["чат gpt"] = "https://chatgpt.com",
            ["чатgpt"] = "https://chatgpt.com",
            ["gemini"] = "https://gemini.google.com",
            ["claude"] = "https://claude.ai",
            ["reddit"] = "https://www.reddit.com",
            ["реддит"] = "https://www.reddit.com",
            ["twitter"] = "https://x.com",
            ["x"] = "https://x.com",
            ["твиттер"] = "https://x.com",
            ["instagram"] = "https://www.instagram.com",
            ["инстаграм"] = "https://www.instagram.com",
            ["tiktok"] = "https://www.tiktok.com",
            ["тикток"] = "https://www.tiktok.com",
            ["steam"] = "https://store.steampowered.com",
            ["стим"] = "https://store.steampowered.com",
            ["epic"] = "https://store.epicgames.com",
            ["эпик"] = "https://store.epicgames.com",
            ["netflix"] = "https://www.netflix.com",
            ["нетфликс"] = "https://www.netflix.com",
            ["kinopoisk"] = "https://www.kinopoisk.ru",
            ["кинопоиск"] = "https://www.kinopoisk.ru",
            ["rutube"] = "https://rutube.ru",
            ["рутуб"] = "https://rutube.ru",
            ["wikipedia"] = "https://ru.wikipedia.org",
            ["вики"] = "https://ru.wikipedia.org",
            ["википедия"] = "https://ru.wikipedia.org",
            ["steamcommunity"] = "https://steamcommunity.com",
            ["форум steam"] = "https://steamcommunity.com",
        };

        private static readonly string[] VerbPrefixes = new[]
        {
            "открой ", "откройте ", "запусти ", "запустите ", "включи ", "включите ",
            "открой-ка ", "запусти-ка ", "open the ", "open ", "launch ", "visit ", "go to ", "start ",
        };

        private static readonly Dictionary<string, string> AppNameAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["фотошоп"] = "photoshop",
            ["фоташоп"] = "photoshop",
            ["фотка"] = "photoshop",
            ["иллюстратор"] = "illustrator",
            ["хром"] = "chrome",
            ["гуглхром"] = "chrome",
            ["googlechrome"] = "chrome",
            ["файрфокс"] = "firefox",
            ["лиса"] = "firefox",
            ["опере"] = "opera",
            ["яндексбраузер"] = "yandex browser",
            ["ворд"] = "word",
            ["эксель"] = "excel",
            ["эксел"] = "excel",
            ["пауэрпойнт"] = "powerpoint",
            ["аутлук"] = "outlook",
            ["вскод"] = "code",
            ["вс код"] = "code",
            ["vscode"] = "code",
            ["vs code"] = "code",
            ["спотифай"] = "spotify",
            ["дискорд"] = "discord",
            ["телега"] = "telegram",
            ["обс"] = "obs",
            ["обсстудия"] = "obs",
            ["обс студия"] = "obs",
            ["гид"] = "gimp",
            ["фигма"] = "figma",
            ["компас"] = "kompas",
            ["автокад"] = "autocad",
            ["юбисофт"] = "ubisoft",
            ["стим"] = "steam",
            ["эпик"] = "epic",
        };

        private static List<string> _shortcutPaths;

        private static List<string> GetInstalledAppShortcuts()
        {
            if (_shortcutPaths != null)
                return _shortcutPaths;

            var paths = new List<string>();
            string[] roots =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            };

            foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (!Directory.Exists(root))
                        continue;
                    paths.AddRange(Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories));
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error($"Jarvis mode failed to enumerate start menu at '{root}'.", ex);
                }
            }

            _shortcutPaths = paths
                .Where(p => !Path.GetFileNameWithoutExtension(p).StartsWith("uninstall", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return _shortcutPaths;
        }

        private static string Norm(string s) =>
            new string(s.ToLowerInvariant().Replace('ё', 'е').Where(char.IsLetterOrDigit).ToArray());

        public static string FindInstalledApp(string query)
        {
            string compact = Norm(query);
            if (compact.Length == 0)
                return null;
            if (AppNameAliases.TryGetValue(compact, out string alias))
                compact = Norm(alias);
            else if (AppNameAliases.TryGetValue(query.Trim().ToLowerInvariant(), out alias))
                compact = Norm(alias);

            string[] queryTokens = query
                .ToLowerInvariant()
                .Replace('ё', 'е')
                .Split(new[] { ' ', '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 2)
                .ToArray();

            string exact = null, startsWith = null, contains = null, tokenMatch = null;

            foreach (string path in GetInstalledAppShortcuts())
            {
                string name = Path.GetFileNameWithoutExtension(path);
                string norm = Norm(name);
                if (norm.Length == 0)
                    continue;

                if (norm == compact)
                    return name;
                if (exact == null && compact.Length >= 3 && norm.StartsWith(compact))
                    exact = name;
                if (startsWith == null && compact.Length >= 4 && norm.Contains(compact))
                    startsWith = name;
                if (tokenMatch == null && queryTokens.Length > 0 &&
                    queryTokens.All(t => norm.Contains(Norm(t))))
                    tokenMatch = name;
            }

            return exact ?? startsWith ?? tokenMatch;
        }

        public static bool TryOpen(string query)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query))
                    return false;

                string original = query.Trim();
                string q = original.ToLowerInvariant();

                bool stripped = true;
                while (stripped)
                {
                    stripped = false;
                    foreach (string verb in VerbPrefixes)
                    {
                        if (q.StartsWith(verb, StringComparison.Ordinal))
                        {
                            q = q.Substring(verb.Length);
                            stripped = true;
                        }
                    }
                }

                q = q.Trim().TrimEnd('.', ',', '!', '?', ';', ':');
                if (string.IsNullOrEmpty(q))
                    q = original.ToLowerInvariant();
                string compact = Regex.Replace(q, @"\s+", "");

                if (Apps.TryGetValue(q, out string app) || Apps.TryGetValue(compact, out app))
                    return Launch(app, original);

                string installed = FindInstalledApp(q);
                if (installed != null)
                {
                    string shortcut = GetInstalledAppShortcuts()
                        .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).Equals(installed, StringComparison.OrdinalIgnoreCase));
                    if (shortcut != null)
                        return Launch(shortcut, original);
                }

                if (IsPlainDomain(q))
                    return Launch("https://" + q, original);

                if (Sites.TryGetValue(q, out string url) || Sites.TryGetValue(compact, out url))
                    return Launch(url, original);

                return Launch("https://www.google.com/search?q=" + Uri.EscapeDataString(original), original);
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error($"Jarvis mode failed to open '{query}'.", ex);
                return false;
            }
        }

        private static bool IsPlainDomain(string q)
        {
            return q.IndexOf(' ') < 0 && Regex.IsMatch(q, @"^[a-z0-9]([a-z0-9\-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9\-]*[a-z0-9])?)+$");
        }

        private static bool Launch(string target, string label)
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            SmartLolisLog.Info($"Jarvis mode: opened '{label}' -> {target}");
            return true;
        }
    }
}
