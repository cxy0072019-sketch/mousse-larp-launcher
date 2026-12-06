using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

[assembly: AssemblyVersion(LarpLauncher.LauncherBuild.Version + ".0")]
[assembly: AssemblyFileVersion(LarpLauncher.LauncherBuild.Revision)]
[assembly: AssemblyInformationalVersion(LarpLauncher.LauncherBuild.Revision)]

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace LarpLauncher
{
    internal static class LauncherBuild
    {
#if AMD_RADEON
        public const string Gpu = "AMD Radeon";
        public const uint VendorId = 0x1002;
        public const string CacheDirectory = "v1.1.7-radeon";
        public const string PortableCacheDirectory = "cache-v1.1.7-amd";
#else
        public const string Gpu = "NVIDIA";
        public const uint VendorId = 0x10de;
        public const string CacheDirectory = "v1.1.7-nvidia";
        public const string PortableCacheDirectory = "cache-v1.1.7-nvidia";
#endif
        public const string Version = "1.1.11";
        public const string FrontendRevision = "r2.19";
        public const string Revision = Version + ".0";
    }

    internal sealed class LaunchRequest
    {
        public string ConsoleProfile = "series-x";
        public bool PlayIntro;
        public bool StartNow;
        public bool ChooseFolder;
        public string GameDirectory;

        public static LaunchRequest Parse(string[] args)
        {
            var request = new LaunchRequest();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "--configure":
                        request.ChooseFolder = true;
                        break;
                    case "--series-x":
                    case "--series-s":
                        request.ConsoleProfile = args[i].Substring(2).ToLowerInvariant();
                        request.StartNow = true;
                        break;
                    case "-intro":
                    case "--intro":
                        request.PlayIntro = true;
                        break;
                    case "-gamedir":
                        if (++i == args.Length)
                            throw new ArgumentException(LauncherText.Get("Enter a game directory after -GameDir.", "请在 -GameDir 后填写游戏目录。"));
                        request.GameDirectory = args[i];
                        break;
                    default:
                        throw new ArgumentException(LauncherText.Get("Unknown launch option: ", "无法识别的启动参数：") + args[i]);
                }
            }
            return request;
        }
    }

    internal sealed class PortableRuntime
    {
        private const string GameExecutable = "game_scarlett_master.exe";
        private const string TextureDatabase = @"data\ttdb\graphics\ttdb_graphics.ttpf";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly string root;

        public readonly RuntimeInstallation Installation;
        public readonly PipelineWaitSettings PipelineWait;
        public PortableRuntime(RuntimeInstallation embedded)
        {
            Installation = embedded;
            root = Path.GetFullPath(embedded.StateRoot);
            PipelineWait = new PipelineWaitSettings(root);
        }

        public string LogPath { get { return Path.Combine(root, "logs", "play.log"); } }
        public string CrashLogPath { get { return Path.Combine(root, "logs", "play-last-crash.log"); } }
        private string ConfigPath { get { return Path.Combine(root, "game-dir.txt"); } }

        public string ReadDirectory()
        {
            if (!File.Exists(ConfigPath)) return null;
            using (var reader = new StreamReader(ConfigPath, Utf8, true))
                return reader.ReadLine();
        }

        public string NormalizeGameDirectory(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory))
                throw new ArgumentException(LauncherText.Get("Select the game folder first.", "请先选择游戏目录。"));
            string path = Path.GetFullPath(directory.Trim().Trim('"'));
            if (!File.Exists(Path.Combine(path, GameExecutable)))
                throw new FileNotFoundException(LauncherText.Get("The selected folder does not contain ", "所选目录没有 ") + GameExecutable + LauncherText.Get(". Select the folder that directly contains this file.", "。请选择直接包含该文件的一层。"));
            return path;
        }

        public string SaveDirectory(string directory)
        {
            string path = NormalizeGameDirectory(directory);
            Directory.CreateDirectory(root);
            File.WriteAllText(ConfigPath, path + Environment.NewLine, Utf8);
            return path;
        }

        private void ReadOptions(out string frameRate, out string streamBudget)
        {
            frameRate = "60";
            streamBudget = "default";
            string ini = Path.Combine(root, "options.ini");
            if (!File.Exists(ini)) return;

            int number = 0;
            foreach (string raw in File.ReadLines(ini, Utf8))
            {
                number++;
                string line = raw.Split(new[] { ';', '#' }, 2)[0].Trim();
                if (line.Length == 0) continue;
                string[] parts = line.Split(new[] { '=' }, 2);
                if (parts.Length != 2)
                    throw new FormatException(LauncherText.Get("options.ini line ", "options.ini 第 ") + number + LauncherText.Get(": use option = value.", " 行应写成「选项 = 值」。"));
                string value = parts[1].Trim().ToLowerInvariant();
                switch (parts[0].Trim().ToLowerInvariant())
                {
                    case "frame_rate":
                        if (value != "30" && value != "40" && value != "60")
                            throw new FormatException(LauncherText.Get("The frame rate in options.ini must be 30, 40 or 60.", "options.ini 的帧率上限只能填写 30、40 或 60。"));
                        frameRate = value;
                        break;
                    case "stream_budget":
                        if (value != "default" && !Regex.IsMatch(value, @"^[1-9][0-9]{0,6}$"))
                            throw new FormatException(LauncherText.Get("The streaming budget in options.ini must be default or a positive integer in MB.", "流送预算应填写 default 或以 MB 为单位的正整数。"));
                        streamBudget = value;
                        break;
                    default:
                        throw new FormatException(LauncherText.Get("options.ini line ", "options.ini 第 ") + number + LauncherText.Get(" contains an unknown option.", " 行包含未知选项。"));
                }
            }
        }

        public ProcessStartInfo CreateStartInfo(string directory, string profile, bool intro, bool execute, bool fullscreen, bool useMenyoo)
        {
            string gameDirectory = NormalizeGameDirectory(directory);
            var textures = new FileInfo(Path.Combine(gameDirectory, TextureDatabase));
            if (!textures.Exists || textures.Length == 0)
                throw new FileNotFoundException(LauncherText.Get("The texture database is missing or empty: ", "纹理数据库缺失或为空：") + TextureDatabase +
                    LauncherText.Get(". Restore the original file in the selected game folder.", "。请在游戏目录补齐原文件。"));
            string bin = Path.Combine(Installation.GetGameRuntimeRoot(useMenyoo), "bin");
            string exe = Path.Combine(bin, "larp.exe");
            foreach (string file in new[] { "larp.exe", "SDL3.dll", @"D3D12\D3D12Core.dll" })
            {
                if (!File.Exists(Path.Combine(bin, file)))
                    throw new FileNotFoundException(LauncherText.Get("Runtime file missing: ", "运行组件缺失：") + file + LauncherText.Get(". Extract the upstream LARP FULL package again.", "。请重新准备 LARP 运行组件。"));
            }

            string frameRate, streamBudget;
            ReadOptions(out frameRate, out streamBudget);
            // A validated Windows file path cannot contain a double quote and ends in .exe.
            var args = new StringBuilder("run \"").Append(Path.Combine(gameDirectory, GameExecutable))
                .Append("\" --console ").Append(profile);
            if (execute) args.Append(" --execute");
            if (streamBudget != "default") args.Append(" --stream-budget ").Append(streamBudget);
            if (!intro) args.Append(" -- -skipToIIS");

            var start = new ProcessStartInfo(exe, args.ToString());
            start.WorkingDirectory = bin;
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            start.StandardOutputEncoding = Utf8;
            start.StandardErrorEncoding = Utf8;

            var inherited = new List<string>();
            foreach (DictionaryEntry pair in start.EnvironmentVariables)
            {
                string name = (string)pair.Key;
#if !AMD_RADEON
                // Preserve explicit upstream overrides for the new NVIDIA runtime options.
                if (string.Equals(name, "LARP_KEEP_DRAWN_PIPELINES", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "LARP_STREAMLINE_DIR", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "LARP_KEEP_GAME_TAA", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "LARP_MOUSE_CAMERA", StringComparison.OrdinalIgnoreCase))
                    continue;
#endif
                if (name.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("MENYOO_DX12", StringComparison.OrdinalIgnoreCase)) inherited.Add(name);
            }
            foreach (string name in inherited) start.EnvironmentVariables.Remove(name);
            string cacheDirectory = Path.Combine(gameDirectory, "LARP Cache", LauncherBuild.CacheDirectory);
            string portableCache = Path.Combine(gameDirectory, "LARP缓存", LauncherBuild.PortableCacheDirectory);
            if (!Directory.Exists(Path.Combine(cacheDirectory, "pipelines")) &&
                Directory.Exists(Path.Combine(portableCache, "pipelines")))
                cacheDirectory = portableCache;
            start.EnvironmentVariables["LARP_GAME_DIR"] = gameDirectory;
            start.EnvironmentVariables["LARP_CACHE_DIR"] = cacheDirectory;
            start.EnvironmentVariables["LARP_DATA_DIR"] = Path.Combine(root, "data");
            start.EnvironmentVariables["LARP_CONTROLS_INI"] = Path.Combine(root, "controls.ini");
            start.EnvironmentVariables["TEMP"] = Path.Combine(cacheDirectory, "temp");
            start.EnvironmentVariables["TMP"] = start.EnvironmentVariables["TEMP"];
            start.EnvironmentVariables["LARP_INITIAL_FRAME_RATE"] = frameRate;
            start.EnvironmentVariables[PipelineWaitSettings.EnvironmentVariable] = PipelineWait.ReadBudget();
#if !AMD_RADEON
            PipelineWait.Apply(start);
#endif
            start.EnvironmentVariables["LARP_LANGUAGE"] = LauncherText.RuntimeLanguage;
            start.EnvironmentVariables["MENYOO_DX12"] = useMenyoo ? "1" : "0";
            if (useMenyoo) start.EnvironmentVariables["MENYOO_DX12_DIR"] = Path.Combine(bin, "menyooStuff");
            start.EnvironmentVariables["LARP_DISPLAY_MODE"] = fullscreen ? "borderless" : "windowed";
            start.EnvironmentVariables["LARP_SHADER_REPLACE"] = Path.Combine(bin, "shader-replace");
            start.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
            start.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
            return start;
        }

        public int Run(ProcessStartInfo start)
        {
            using (var session = new Mutex(false, RuntimeInstallation.LockName("LarpLauncher-", root)))
            {
                if (!RuntimeInstallation.TakeMutex(session, TimeSpan.Zero))
                    throw new IOException(LauncherText.Get("Another LARP launcher is using this profile. Close the game and try again.", "另一个 LARP 启动器正在使用同一份存档。请退出游戏后重试。"));
                try { return RunWithState(start); }
                finally { session.ReleaseMutex(); }
            }
        }

        private int RunWithState(ProcessStartInfo start)
        {
            string cacheDirectory = start.EnvironmentVariables["LARP_CACHE_DIR"];
            try { Directory.CreateDirectory(start.EnvironmentVariables["TEMP"]); }
            catch (UnauthorizedAccessException error)
            {
                throw new IOException(LauncherText.Get("Could not create a cache in the game folder. Check that it is writable.\n", "无法在游戏目录创建缓存，请检查写入权限。\n") + cacheDirectory, error);
            }
            Directory.CreateDirectory(start.EnvironmentVariables["LARP_DATA_DIR"]);
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));

            int exitCode;
            using (var writer = new StreamWriter(LogPath, false, Utf8))
            using (var process = new Process { StartInfo = start })
            {
                object logging = new object();
                writer.AutoFlush = true;
                writer.WriteLine(LauncherText.Get("Started ", "启动时间 ") + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                writer.WriteLine(LauncherText.Get("Mousse LARP Launcher ", "Mousse LARP 启动器 ") + LauncherBuild.Version + " (" + LauncherBuild.Gpu + ")");
                writer.WriteLine(LauncherText.Get("Runtime ", "运行组件 ") + start.FileName);
                writer.WriteLine(start.Arguments);
                writer.WriteLine(LauncherText.Get("Cache folder ", "缓存目录 ") + cacheDirectory);
                writer.WriteLine(LauncherText.Get("Display mode ", "窗口模式 ") + start.EnvironmentVariables["LARP_DISPLAY_MODE"]);
                writer.WriteLine(PipelineWaitSettings.EnvironmentVariable + "=" + start.EnvironmentVariables[PipelineWaitSettings.EnvironmentVariable]);
                DataReceivedEventHandler append = delegate(object sender, DataReceivedEventArgs args)
                {
                    if (args.Data == null) return;
                    lock (logging) writer.WriteLine(args.Data);
                };
                process.OutputDataReceived += append;
                process.ErrorDataReceived += append;
                try { process.Start(); }
                catch (Win32Exception error)
                {
                    writer.WriteLine(LauncherText.Get("Could not start LARP. Windows error ", "无法启动 LARP。Windows 错误 ") + error.NativeErrorCode + " " + error.Message);
                    throw;
                }
                int processId = process.Id;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();
                exitCode = process.ExitCode;
                writer.WriteLine(LauncherText.Get("Exit code ", "退出代码 ") + exitCode + " (" + FormatExitCode(exitCode) + ")");
                if (exitCode == unchecked((int)0xC0000005))
                    writer.WriteLine(DescribeAccessViolation(processId, start.FileName));
            }
            if (exitCode != 0)
            {
                try { File.Copy(LogPath, CrashLogPath, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return exitCode;
        }

        internal static string FormatExitCode(int code)
        {
            return "0x" + unchecked((uint)code).ToString("X8", CultureInfo.InvariantCulture);
        }

        private static string DescribeAccessViolation(int processId, string program)
        {
            const string query = "*[System[Provider[@Name='Application Error'] and EventID=1000 " +
                "and TimeCreated[timediff(@SystemTime) <= 30000]]]";
            string pidHex = "0x" + processId.ToString("x", CultureInfo.InvariantCulture);
            try
            {
                // Windows may post the Application Error entry just after the process exits.
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    if (attempt != 0) Thread.Sleep(500);
                    using (var events = new EventLogReader(new EventLogQuery("Application", PathType.LogName, query)))
                    {
                        EventRecord record;
                        while ((record = events.ReadEvent()) != null)
                        {
                            using (record)
                            {
                                var xml = new XmlDocument { XmlResolver = null };
                                xml.LoadXml(record.ToXml());
                                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                                foreach (XmlElement data in xml.GetElementsByTagName("Data"))
                                    fields[data.GetAttribute("Name")] = data.InnerText;

                                string pid, path, code, module, offset;
                                if (fields.TryGetValue("ProcessId", out pid) &&
                                    String.Equals(pid, pidHex, StringComparison.OrdinalIgnoreCase) &&
                                    fields.TryGetValue("AppPath", out path) &&
                                    String.Equals(path, program, StringComparison.OrdinalIgnoreCase) &&
                                    fields.TryGetValue("ExceptionCode", out code) &&
                                    String.Equals(code, "c0000005", StringComparison.OrdinalIgnoreCase) &&
                                    fields.TryGetValue("ModuleName", out module) &&
                                    fields.TryGetValue("FaultingOffset", out offset))
                                    return LauncherText.Get("Windows faulting module ", "Windows 故障模块 ") + module + LauncherText.Get(" at offset ", "，偏移 ") + offset;
                            }
                        }
                    }
                }
            }
            catch (EventLogException error) { return LauncherText.Get("Could not read the Windows crash event: ", "读取 Windows 崩溃记录失败：") + error.Message; }
            catch (UnauthorizedAccessException error) { return LauncherText.Get("Could not read the Windows crash event: ", "读取 Windows 崩溃记录失败：") + error.Message; }
            catch (System.Security.SecurityException error) { return LauncherText.Get("Could not read the Windows crash event: ", "读取 Windows 崩溃记录失败：") + error.Message; }
            return LauncherText.Get("The Windows Application log did not report a faulting module.", "Windows 应用程序日志暂未提供故障模块。");
        }
    }

#if !AMD_RADEON
    internal static class NvidiaShaderHeap
    {
        public enum Action { Read = 0, Restore = -1, Set1Gb = 1024, Set2Gb = 2048 }

        public static int RecommendedMiB(int dedicatedGiB)
        {
            if (dedicatedGiB <= 0) return 0;
            return dedicatedGiB <= 8 ? (int)Action.Set1Gb : (int)Action.Set2Gb;
        }

        internal sealed class Profile
        {
            public readonly int MiB;
            public readonly bool UsesDefault;
            public readonly bool IsLarpProfile;

            public Profile(int mib, bool usesDefault, string name)
            {
                MiB = mib;
                UsesDefault = usesDefault;
                IsLarpProfile = String.Equals(name, "Larp (shader heap)", StringComparison.OrdinalIgnoreCase);
            }

            public string DisplaySize
            {
                get { return MiB + " MiB" + (UsesDefault ? LauncherText.Get(" (default)", "（默认）") : ""); }
            }
        }

        public static Profile Read(string runtimeRoot)
        {
            var start = CreateStartInfo(runtimeRoot, "nv-profile --lang en");
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            using (var process = Process.Start(start))
            {
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(10000))
                {
                    try { process.Kill(); }
                    catch (InvalidOperationException) { }
                    throw new IOException(LauncherText.Get("Reading the NVIDIA driver profile timed out.", "读取 NVIDIA 驱动配置超时。"));
                }
                if (process.ExitCode != 0)
                    throw new IOException(LauncherText.Get("Could not read the NVIDIA driver profile. Check that the NVIDIA driver is installed.\n", "无法读取 NVIDIA 驱动配置。请检查 NVIDIA 驱动是否已安装。\n") +
                        error.GetAwaiter().GetResult().Trim());
                return ParseProfile(output.GetAwaiter().GetResult());
            }
        }

        internal static Profile ParseProfile(string output)
        {
            var match = Regex.Match(output, @"^larp\.exe: (?:profile ""(?<profile>[^\r\n]*)""|in no profile), shader heap (?<default>not set \(the driver's )?(?<mib>[0-9]+) MiB\b",
                RegexOptions.Multiline | RegexOptions.IgnoreCase);
            int mib;
            if (match.Success && Int32.TryParse(match.Groups["mib"].Value, out mib))
                return new Profile(mib, match.Groups["default"].Success, match.Groups["profile"].Value);
            throw new IOException(LauncherText.Get("The NVIDIA driver returned an unrecognized shader heap size.", "未识别出 NVIDIA 着色器堆大小。"));
        }

        public static void Change(string runtimeRoot, Action action)
        {
            using (var process = Process.Start(CreateChangeStartInfo(runtimeRoot, action)))
            {
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new IOException(LauncherText.Get("Could not update the NVIDIA driver profile. Exit code ", "无法更新 NVIDIA 驱动配置。退出代码 ") + process.ExitCode + ".");
            }
        }

        internal static ProcessStartInfo CreateChangeStartInfo(string runtimeRoot, Action action)
        {
            string arguments;
            switch (action)
            {
                case Action.Set1Gb:
                case Action.Set2Gb:
                    arguments = "--mb " + (int)action;
                    break;
                case Action.Restore:
                    arguments = "--remove";
                    break;
                default:
                    throw new ArgumentOutOfRangeException("action");
            }
            var start = CreateStartInfo(runtimeRoot, "nv-profile --lang en " + arguments);
            start.UseShellExecute = true;
            start.Verb = "runas";
            start.WindowStyle = ProcessWindowStyle.Hidden;
            return start;
        }

        private static ProcessStartInfo CreateStartInfo(string runtimeRoot, string arguments)
        {
            string bin = Path.Combine(runtimeRoot, "bin");
            return new ProcessStartInfo(Path.Combine(bin, "larp.exe"), arguments) { WorkingDirectory = bin };
        }
    }
#endif

    internal sealed partial class LauncherWindow : Form
    {
        private readonly PortableRuntime runtime;
        private readonly LaunchRequest request;
        private readonly int dedicatedGiB;
        private readonly TextBox path = new TextBox();
        private readonly Button browse = new Button { Text = LauncherText.Get("Browse...", "浏览…") };
        private readonly RadioButton seriesX = new RadioButton { Text = "Xbox Series X", AutoSize = true };
        private readonly RadioButton seriesS = new RadioButton { Text = "Xbox Series S", AutoSize = true };
        private readonly CheckBox intro = new CheckBox { Text = LauncherText.Get("Play intro", "播放开场动画"), AutoSize = true };
        private readonly CheckBox fullscreen = new CheckBox { Text = LauncherText.Get("Start fullscreen (Alt + Enter for windowed mode)", "全屏启动（Alt + Enter 窗口化）"), AutoSize = true };
        private readonly CheckBox menyoo = new CheckBox { Text = LauncherText.Get("Menyoo trainer (F7)", "Menyoo 修改器（F7）"), AutoSize = true };
        private readonly Button launch = new Button { Text = LauncherText.Get("Start game", "启动游戏"), AutoSize = true };
        private readonly Button log = new Button { Text = LauncherText.Get("Open log", "打开日志") };
        private readonly Button advanced = new Button { Text = LauncherText.Get("Advanced settings", "高级设置") };
        private readonly Label status = new Label();
        private bool running;
#if !AMD_RADEON
        private readonly Label shaderHeapStatus = new Label { Text = LauncherText.Get("NVIDIA shader heap", "NVIDIA 着色器堆") };
        private readonly Button setShaderHeap1 = new Button { Text = LauncherText.Get("Set 1 GB", "设为 1 GB") };
        private readonly Button setShaderHeap2 = new Button { Text = LauncherText.Get("Set 2 GB", "设为 2 GB") };
        private readonly Button restoreShaderHeap = new Button { Text = LauncherText.Get("Restore default", "还原默认") };
        private bool shaderHeapBusy;
#endif

        public LauncherWindow(PortableRuntime runtime, LaunchRequest request)
        {
            this.runtime = runtime;
            this.request = request;
            dedicatedGiB = GraphicsMemory.ReadDedicatedGiB(LauncherBuild.VendorId);
            BuildLayout();

            string profile = request.StartNow ? request.ConsoleProfile : GraphicsMemory.RecommendedSeries(dedicatedGiB);
            seriesS.Checked = profile == "series-s";
            seriesX.Checked = !seriesS.Checked;
            intro.Checked = request.PlayIntro;
            path.TextChanged += delegate { RefreshActions(); };
            browse.Click += delegate { ChooseDirectory(); };
            launch.Click += async delegate { await LaunchGame(); };
            log.Click += delegate { OpenLog(); };
            advanced.Click += delegate {
                try { runtime.PipelineWait.Edit(this); }
                catch (Exception error) { ShowError(LauncherText.Get("Could not access advanced settings", "无法读写高级设置"), error); }
            };
#if !AMD_RADEON
            ShowShaderHeap(null);
            setShaderHeap1.Click += async delegate { await UpdateShaderHeap(NvidiaShaderHeap.Action.Set1Gb); };
            setShaderHeap2.Click += async delegate { await UpdateShaderHeap(NvidiaShaderHeap.Action.Set2Gb); };
            restoreShaderHeap.Click += async delegate { await UpdateShaderHeap(NvidiaShaderHeap.Action.Restore); };
#endif
            AcceptButton = launch;
            Shown += async delegate { await Initialize(); };
        }

        private async Task Initialize()
        {
            try
            {
                string saved = request.GameDirectory == null
                    ? runtime.ReadDirectory()
                    : runtime.SaveDirectory(request.GameDirectory);
                if (!String.IsNullOrWhiteSpace(saved)) path.Text = runtime.NormalizeGameDirectory(saved);
            }
            catch (Exception error)
            {
                SetStatus(LauncherText.Get("Select the game folder again. ", "请重新选择游戏目录。") + error.Message, true);
            }
            if (status.Text.Length == 0)
                SetStatus(path.Text.Length == 0 ? LauncherText.Get("Select the game folder to get started.", "请选择游戏目录。") : LauncherText.Get("Ready to start.", "已就绪，可以启动游戏。"), false);
            RefreshActions();
#if !AMD_RADEON
            if (runtime.Installation.IsReady)
                await UpdateShaderHeap(NvidiaShaderHeap.Action.Read);
#endif
            if ((request.ChooseFolder && request.GameDirectory == null) || (request.StartNow && path.Text.Length == 0))
                ChooseDirectory();
            if (request.StartNow && path.Text.Length != 0)
                await LaunchGame();
        }

        private void ChooseDirectory()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = LauncherText.Get("Select the game folder containing game_scarlett_master.exe", "选择包含 game_scarlett_master.exe 的游戏目录");
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(path.Text)) dialog.SelectedPath = path.Text;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    path.Text = runtime.SaveDirectory(dialog.SelectedPath);
                    SetStatus(LauncherText.Get("Game folder saved.", "游戏目录已保存。"), false);
                }
                catch (Exception error) { ShowError(LauncherText.Get("Could not save the game folder", "无法保存游戏目录"), error); }
                RefreshActions();
            }
        }

        private void RefreshActions()
        {
            path.ReadOnly = running;
            browse.Enabled = seriesX.Enabled = seriesS.Enabled = intro.Enabled = fullscreen.Enabled = !running;
            menyoo.Enabled = !running && RuntimeInstallation.CanUseMenyoo;
            advanced.Enabled = !running;
            launch.Enabled = !running && !String.IsNullOrWhiteSpace(path.Text);
            log.Enabled = running || File.Exists(runtime.LogPath);
#if !AMD_RADEON
            launch.Enabled = launch.Enabled && !shaderHeapBusy;
            setShaderHeap1.Enabled = setShaderHeap2.Enabled = restoreShaderHeap.Enabled = !running && !shaderHeapBusy;
#endif
        }

#if !AMD_RADEON
        private async Task UpdateShaderHeap(NvidiaShaderHeap.Action action)
        {
            if (running || shaderHeapBusy) return;
            shaderHeapBusy = true;
            RefreshActions();
            try
            {
                await PrepareRuntime();
                string runtimeRoot = runtime.Installation.GetRuntimeRoot();
                shaderHeapStatus.Text = LauncherText.Get("Reading NVIDIA shader heap...", "正在读取 NVIDIA 着色器堆……");
                NvidiaShaderHeap.Profile profile = await Task.Run(() => NvidiaShaderHeap.Read(runtimeRoot));
                ShowShaderHeap(profile);
                if (action == NvidiaShaderHeap.Action.Read) return;
                bool restore = action == NvidiaShaderHeap.Action.Restore;
                int targetMiB = (int)action;
                string targetSize = (targetMiB / 1024) + " GB";
                if (restore && !profile.IsLarpProfile)
                {
                    SetStatus(profile.UsesDefault ? LauncherText.Get("The NVIDIA driver default is already active.", "已在使用 NVIDIA 驱动默认值。") :
                        LauncherText.Get("A different NVIDIA profile controls this setting. Restore it in that profile.", "此项由其他 NVIDIA 配置管理，请到对应配置还原。"), !profile.UsesDefault);
                    return;
                }
                if (!restore && profile.MiB == targetMiB)
                {
                    SetStatus(LauncherText.Get("The NVIDIA shader heap is already ", "NVIDIA 着色器堆已是 ") + targetSize + ".", false);
                    return;
                }
                SetStatus(LauncherText.Get("Confirm the Windows administrator prompt.", "请在 Windows 管理员提示中确认。"), false);
                await Task.Run(() => NvidiaShaderHeap.Change(runtimeRoot, action));
                profile = await Task.Run(() => NvidiaShaderHeap.Read(runtimeRoot));
                ShowShaderHeap(profile);
                if (restore)
                {
                    if (!profile.UsesDefault || profile.IsLarpProfile)
                        throw new IOException(LauncherText.Get("The driver reported ", "驱动读回值为 ") + profile.DisplaySize + LauncherText.Get(" after restore. The default is still inactive.", "，驱动尚未恢复默认值。"));
                    SetStatus(LauncherText.Get("NVIDIA driver default restored for the next game launch.", "已恢复 NVIDIA 驱动默认值，下次启动生效。"), false);
                }
                else
                {
                    if (profile.MiB != targetMiB)
                        throw new IOException(LauncherText.Get("The driver reported ", "驱动读回值为 ") + profile.DisplaySize + LauncherText.Get(" after the change. It has not applied ", "，尚未应用 ") + targetSize + ".");
                    SetStatus(profile.IsLarpProfile ? LauncherText.Get("Set to ", "已设为 ") + targetSize + LauncherText.Get(" for the next game launch.", "，下次启动生效。") :
                        LauncherText.Get("Set to ", "已设为 ") + targetSize + LauncherText.Get(". A different NVIDIA profile controls this setting.", "。此项由其他 NVIDIA 配置管理。"), false);
                }
            }
            catch (Exception error)
            {
                var win32Error = error as Win32Exception;
                if (win32Error != null && win32Error.NativeErrorCode == 1223)
                    SetStatus(LauncherText.Get("NVIDIA shader heap change canceled.", "已取消修改 NVIDIA 着色器堆。"), false);
                else
                {
                    if (shaderHeapStatus.Text.StartsWith(LauncherText.Get("Reading", "正在读取"), StringComparison.Ordinal))
                        shaderHeapStatus.Text = LauncherText.Get("Could not read the NVIDIA shader heap", "无法读取 NVIDIA 着色器堆");
                    if (action != NvidiaShaderHeap.Action.Read) ShowError(LauncherText.Get("Could not change the NVIDIA shader heap", "无法更改 NVIDIA 着色器堆"), error);
                }
            }
            finally
            {
                shaderHeapBusy = false;
                RefreshActions();
            }
        }

        private void ShowShaderHeap(NvidiaShaderHeap.Profile profile)
        {
            int recommended = NvidiaShaderHeap.RecommendedMiB(dedicatedGiB);
            shaderHeapStatus.Text = LauncherText.Get("NVIDIA shader heap", "NVIDIA 着色器堆") + (profile == null ? "" : LauncherText.Get(" | Current ", " · 当前 ") + profile.DisplaySize) +
                (recommended == 0 ? "" : LauncherText.Get(" | Suggested ", " · 建议 ") + recommended / 1024 + " GB");
        }
#endif

        private async Task LaunchGame()
        {
            try
            {
                string profile = seriesS.Checked ? "series-s" : "series-x";
                string directory = runtime.SaveDirectory(path.Text);
                path.Text = directory;
                bool playIntro = intro.Checked;
                bool startFullscreen = fullscreen.Checked;
                running = true;
                RefreshActions();
                string profileLabel = seriesS.Checked ? "Xbox Series S" : "Xbox Series X";
                await PrepareRuntime();
                bool useMenyoo = menyoo.Checked;
                if (useMenyoo)
                {
                    SetStatus(LauncherText.Get("Preparing Menyoo...", "正在准备 Menyoo……"), false);
                    await Task.Run(() => runtime.Installation.EnsureGameRuntime(true));
                }
                var start = runtime.CreateStartInfo(directory, profile, playIntro, true, startFullscreen, useMenyoo);
                SetStatus(LauncherText.Get("Running ", "正在运行 ") + profileLabel + LauncherText.Get(". The first run may compile pipelines.", "。首次启动可能需要编译渲染管线。"), false);
                int exitCode = await Task.Run(() => runtime.Run(start));
                string message = exitCode == unchecked((int)0xC0000005)
                    ? LauncherText.Get("The game hit a memory access violation (0xC0000005). Check the log for the faulting module.", "游戏发生内存访问异常（0xC0000005）。请打开日志查看故障模块。") :
                    LauncherText.Get("The game exited with code ", "游戏退出，代码 ") + exitCode + " (" + PortableRuntime.FormatExitCode(exitCode) + LauncherText.Get("). Check the log for details.", "）。请打开日志查看。");
                SetStatus(exitCode == 0 ? LauncherText.Get("The game has closed.", "游戏已退出。") : message, exitCode != 0);
            }
            catch (Exception error) { ShowError(LauncherText.Get("Could not start the game", "无法启动游戏"), error); }
            finally
            {
                running = false;
                RefreshActions();
            }
        }

        private async Task PrepareRuntime()
        {
            if (runtime.Installation.IsReady) return;
            SetStatus(RuntimeInstallation.IsEmbedded ? LauncherText.Get("Extracting integrated LARP components...", "正在解包内置 LARP 运行组件……") :
                LauncherText.Get("Downloading and verifying LARP components. This is needed once.", "正在下载并校验 LARP 组件。首次启动时需要联网。"), false);
            await Task.Run(() => runtime.Installation.EnsureReady());
        }

        private void SetStatus(string message, bool problem)
        {
            status.Text = message;
            status.ForeColor = problem ? Color.FromArgb(255, 139, 152) : Muted;
        }

        private void ShowError(string action, Exception error)
        {
            SetStatus(action + ".", true);
            MessageBox.Show(this, error.Message, action, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OpenLog()
        {
            if (!File.Exists(runtime.LogPath))
            {
                SetStatus(LauncherText.Get("The launch log is being created. Try again shortly.", "启动日志正在生成，请稍后再试。"), false);
                return;
            }
            try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + runtime.LogPath + "\"") { UseShellExecute = true }); }
            catch (Exception error) { ShowError(LauncherText.Get("Could not open the launch log", "无法打开启动日志"), error); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (running && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                SetStatus(LauncherText.Get("The game is still running. Close the game first, or minimize this window.", "游戏仍在运行。请先退出游戏，也可以最小化此窗口。"), false);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                var request = LaunchRequest.Parse(args);
                var embedded = new RuntimeInstallation(AppDomain.CurrentDomain.BaseDirectory);
                bool first;
                using (var instance = new Mutex(true, RuntimeInstallation.LockName("LarpSingleUi-", embedded.StateRoot), out first))
                {
                    if (!first)
                    {
                        MessageBox.Show(LauncherText.Get("A launcher is already open in this folder.", "这个目录的启动器已经打开。"), LauncherText.Get("Mousse LARP Launcher", "Mousse LARP 启动器"));
                        return;
                    }
                    Application.Run(new LauncherWindow(new PortableRuntime(embedded), request));
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, LauncherText.Get("Mousse LARP Launcher", "Mousse LARP 启动器"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
