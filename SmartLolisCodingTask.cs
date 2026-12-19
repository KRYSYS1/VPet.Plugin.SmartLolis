using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VPet.Plugin.SmartLolis
{
    internal static class SmartLolisCodingTask
    {
        internal static string FindCli()
        {
            string extensions = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vscode", "extensions");
            if (!Directory.Exists(extensions)) return null;
            return Directory.GetDirectories(extensions, "kilocode.kilo-code-*")
                .OrderByDescending(Directory.GetLastWriteTimeUtc)
                .Select(d => Path.Combine(d, "bin", "kilo.exe")).FirstOrDefault(File.Exists);
        }

        internal static void CheckFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder) || !Directory.Exists(folder))
                throw new InvalidOperationException("Select an existing project folder first.");
            for (var d = new DirectoryInfo(folder); d != null; d = d.Parent)
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Project folders containing junctions or symbolic links are not supported.");
        }

        internal static object BuildModelConfig(LlmProviderConfig model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.Model)) throw new InvalidOperationException("Select a model in Smart Lolis first.");
            var endpoint = new UriBuilder(model.ApiUrl.Trim());
            if (endpoint.Scheme != "http" && endpoint.Scheme != "https") throw new InvalidOperationException("Model URL must be HTTP(S).");
            string path = endpoint.Path.TrimEnd('/');
            if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - "/chat/completions".Length);
            endpoint.Path = path.Length == 0 ? "/v1" : path;
            return new
            {
                npm = "@ai-sdk/openai-compatible",
                name = "Smart Lolis chat model",
                options = new { baseURL = endpoint.Uri.ToString().TrimEnd('/'), apiKey = string.IsNullOrWhiteSpace(model.ApiKey) ? "" : model.ApiKey },
                models = new Dictionary<string, object> { [model.Model.Trim()] = new { name = model.Model.Trim(), tool_call = true } }
            };
        }

        internal static async Task<List<string>> RunAsync(string folder, string task, LlmProviderConfig model, CancellationToken token, Action<string> status = null)
        {
            CheckFolder(folder);
            object modelConfig = BuildModelConfig(model);
            string modelName = model.Model.Trim();
            string cli = FindCli() ?? throw new InvalidOperationException("Kilo Code CLI was not found. Install the Kilo Code VS Code extension first.");
            string stage = Path.Combine(Path.GetTempPath(), "SmartLolisCoding", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string output = Path.Combine(stage, "result");
            Directory.CreateDirectory(output);
            try
            {
                var start = new ProcessStartInfo(cli) { WorkingDirectory = stage, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                foreach (string arg in new[] { "run", "--pure", "--agent", "code", "--model", "smartlolis/" + modelName, "--format", "json", "--dir", stage, "--title", "Smart Lolis coding", "--", "Create NEW source/text files in the ./result directory only. Do not modify any existing files. No shell commands, tools that execute code, network calls, deletions, links, or git operations. The real project is not accessible. Use the file editing tools to create your result. Do not create a .git or .kilo directory. Task from user:\n" + task })
                    start.ArgumentList.Add(arg);
                // This applies only to the isolated child process, never the user's Kilo configuration.
                start.Environment["KILO_DISABLE_PROJECT_CONFIG"] = "true";
                start.Environment["KILO_CONFIG_CONTENT"] = JsonConvert.SerializeObject(new
                {
                    provider = new Dictionary<string, object> { ["smartlolis"] = modelConfig },
                    enabled_providers = new[] { "smartlolis" },
                    model = "smartlolis/" + modelName,
                    permission = new Dictionary<string, object> { ["*"] = "deny", ["edit"] = "allow", ["read"] = "allow", ["glob"] = "allow", ["grep"] = "allow", ["list"] = "allow", ["external_directory"] = "deny", ["bash"] = "deny", ["task"] = "deny", ["question"] = "deny", ["list_mcp_resources"] = "deny", ["list_mcp_resource_templates"] = "deny", ["read_mcp_resource"] = "deny" },
                    plugin = Array.Empty<string>(), mcp = new Dictionary<string, object>(), snapshot = false, share = "disabled"
                });
                using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Kilo CLI.");
                bool errorEvent = false;
                var diagnostics = new Queue<string>();
                var stdout = Task.Run(async () =>
                {
                    string line;
                    while ((line = await process.StandardOutput.ReadLineAsync()) != null)
                    {
                        try
                        {
                            var evt = JObject.Parse(line);
                            string type = (string)evt["type"] ?? "event";
                            if (type == "step_start") status?.Invoke("thinking");
                            else if (type == "tool_use" && evt["part"] is JObject part &&
                                part["state"] is JObject state && state.Value<string>("status") == "completed")
                            {
                                string tool = part.Value<string>("tool");
                                if (tool is "write" or "edit" or "apply_patch") status?.Invoke("file-prepared");
                                else if (tool is "read" or "glob" or "grep" or "list") status?.Invoke("staging-read");
                            }
                            if ((string)evt["type"] == "error")
                            {
                                errorEvent = true;
                                SmartLolisLog.Info("Kilo error category: " + ((string)evt["error"]?["name"] ?? "unknown"));
                            }
                            if (diagnostics.Count >= 20) diagnostics.Dequeue();
                            diagnostics.Enqueue(type);
                        }
                        catch (JsonException) { }
                    }
                });
                var stderr = Task.Run(async () => { while (await process.StandardError.ReadLineAsync() != null) { } });
                try { await process.WaitForExitAsync(token); }
                catch { if (!process.HasExited) process.Kill(true); await Task.WhenAll(stdout, stderr); SmartLolisLog.Info("Kilo events before cancellation: " + string.Join(", ", diagnostics)); throw; }
                await Task.WhenAll(stdout, stderr);
                if (process.ExitCode != 0 || errorEvent) throw new InvalidOperationException("Kilo task failed using the Smart Lolis chat model. The model must support tool calls. No files were imported.");
                token.ThrowIfCancellationRequested();
                status?.Invoke("importing");
                return ImportNewFiles(output, folder);
            }
            finally
            {
                // Keep failed staging output for diagnosis, without touching the selected project.
                SmartLolisLog.Info("Coding staging directory: " + stage);
            }
        }

        internal static List<string> ImportNewFiles(string output, string project)
        {
            CheckFolder(project);
            if ((File.GetAttributes(output) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Linked output directory is not allowed.");
            var pending = new List<(string Source, string Target, string Relative)>();
            long total = 0;
            void Walk(string directory)
            {
                foreach (string path in Directory.EnumerateFileSystemEntries(directory))
                {
                    var attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Links in coding output are not allowed.");
                    string relative = Path.GetRelativePath(output, path);
                    if (relative.Split(Path.DirectorySeparatorChar).Any(p => p.StartsWith(".") || p.Equals("node_modules", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Hidden files or dependency directories cannot be imported.");
                    string target = Path.GetFullPath(Path.Combine(project, relative));
                    if (!target.StartsWith(Path.GetFullPath(project).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Path outside project.");
                    for (var d = new DirectoryInfo(Path.GetDirectoryName(target)); d != null; d = d.Parent)
                        if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Project contains a link.");
                    if ((attributes & FileAttributes.Directory) != 0) { Walk(path); continue; }
                    if (File.Exists(target) || Directory.Exists(target)) throw new InvalidOperationException("Existing file will not be overwritten: " + relative);
                    total += new FileInfo(path).Length;
                    if (total > 1024 * 1024 || pending.Count >= 20) throw new InvalidOperationException("Output limit: 20 files / 1 MB.");
                    string text = File.ReadAllText(path, new UTF8Encoding(false, true));
                    if (text.Contains('\0')) throw new InvalidOperationException("Only text files can be imported.");
                    pending.Add((path, target, relative));
                }
            }
            Walk(output);
            if (pending.Count == 0) throw new InvalidOperationException("Kilo did not produce new files. No changes were made to the project.");
            foreach (var file in pending)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Target));
                File.Copy(file.Source, file.Target, false);
            }
            return pending.Select(p => p.Relative).ToList();
        }
    }
}
