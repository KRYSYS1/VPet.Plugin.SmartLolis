using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace VPet.Plugin.SmartLolis
{
    internal static class SmartLolisVsCode
    {
        internal static string FindExecutable()
        {
            var candidates = new List<string>
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft VS Code", "Code.exe")
            };
            foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                string directory = entry.Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(directory)) continue;
                candidates.Add(Path.Combine(directory, "Code.exe"));
                // VS Code's PATH entry normally points at its bin directory (code.cmd).
                if (string.Equals(Path.GetFileName(directory.TrimEnd('\\', '/')), "bin", StringComparison.OrdinalIgnoreCase))
                    candidates.Add(Path.Combine(directory, "..", "Code.exe"));
            }
            return candidates.FirstOrDefault(File.Exists);
        }

        internal static ProcessStartInfo BuildStartInfo(string executable, string folder)
        {
            var start = new ProcessStartInfo(executable) { UseShellExecute = false };
            start.ArgumentList.Add("--new-window");
            if (folder != null)
            {
                start.ArgumentList.Add("--");
                start.ArgumentList.Add(Path.GetFullPath(folder));
            }
            return start;
        }

        internal static ProcessStartInfo BuildFilesStartInfo(string executable, string folder, IEnumerable<string> files)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var start = new ProcessStartInfo(executable) { UseShellExecute = false };
            start.ArgumentList.Add("--reuse-window");
            start.ArgumentList.Add("--");
            foreach (string relative in files)
            {
                string file = Path.GetFullPath(Path.Combine(root, relative));
                if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                    throw new InvalidOperationException("Generated file is missing or outside the selected project.");
                start.ArgumentList.Add(file);
            }
            start.Environment.Remove("ELECTRON_RUN_AS_NODE");
            return start;
        }

        internal static void ShowFiles(string folder, IEnumerable<string> files)
        {
            string executable = FindExecutable() ?? throw new InvalidOperationException("VS Code was not found.");
            using var process = Process.Start(BuildFilesStartInfo(executable, folder, files));
            if (process == null) throw new InvalidOperationException("Could not open generated files in VS Code.");
            SmartLolisLog.Info("Generated code opened in VS Code tabs.");
        }

        internal static void Open(string folder, string language)
        {
            string Local(string ru, string en, string zh) => language == "ru" ? ru : language == "zh" ? zh : en;
            if (folder != null && (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)))
                throw new InvalidOperationException(Local("Сначала выбери существующую папку проекта в настройках режима программиста.", "Select an existing project folder in Programmer mode settings first.", "请先在编程模式设置中选择现有项目文件夹。"));
            string executable = FindExecutable();
            if (executable == null)
                throw new InvalidOperationException(Local("VS Code не найден. Установи его в стандартную папку или добавь его папку bin в PATH и перезапусти VPet.", "VS Code was not found. Install it in the default location or add its bin directory to PATH and restart VPet.", "未找到 VS Code。请安装到默认位置或将 bin 文件夹添加到 PATH 后重启 VPet。"));
            // Do not inherit Electron's CLI-only mode from editor-integrated terminals.
            var start = BuildStartInfo(executable, folder);
            start.Environment.Remove("ELECTRON_RUN_AS_NODE");
            using var process = Process.Start(start);
            if (process == null) throw new InvalidOperationException(Local("Не удалось запустить VS Code.", "Could not start VS Code.", "无法启动 VS Code。"));
            SmartLolisLog.Info("VS Code launched" + (folder == null ? "." : " with the selected project."));
        }
    }
}
