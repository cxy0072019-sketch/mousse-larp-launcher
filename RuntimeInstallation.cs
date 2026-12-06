using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace LarpLauncher
{
    internal static class WindowsFilePath
    {
        // Use the extended form only for disk I/O, after resolving and checking archive paths.
        public static string ForIO(string path)
        {
            string full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\?\", StringComparison.Ordinal)) return full;
            return full.StartsWith(@"\\", StringComparison.Ordinal)
                ? @"\\?\UNC\" + full.Substring(2) : @"\\?\" + full;
        }
    }
    internal sealed class RuntimeInstallation
    {
        private const string RuntimeResource = "Mousse.LarpRuntime.zip";
        private const string RuntimeHashResource = "Mousse.LarpRuntime.sha256";
        private const string CoreResource = "Mousse.LarpCore.exe";
        private const string MenyooResource = "Mousse.MenyooOriginal.zip";
        private const string MenyooChineseResource = "Mousse.MenyooChinese.zip";
        private const string MenyooPrefix = "Menyoo-DX12-v3.1.0-Windows-x64/";
        private const string MenyooUrl = "https://github.com/joeplenty/menyoo-dx12/releases/download/v3.1.0/Menyoo-DX12-v3.1.0-Windows-x64.zip";
        private const string MenyooHash = "ae8a2e3a82c00bc94de36c5264d0883ae6db7c0336e4e30b5aace203967d0467";
        private const string SdlUrl = "https://github.com/libsdl-org/SDL/releases/download/release-3.4.20/SDL3-3.4.20-win32-x64.zip";
        private const string SdlHash = "368bed8b24e44ad9ea372990814f2343fcfb9e468abb7f8f4a3bc146c7304752";
#if AMD_RADEON
        private const string Tag = "v1.1.8-amd";
        private const string ArchiveName = "larp-v1.1.8-windows-amd-FULL.zip";
        private const string ArchiveHash = "3b400bfd89cad0429574000f61e60307c3d0a04f92e4f56a51d05fbbfc94b571";
#else
        private const string Tag = "v1.1.11";
        private const string ArchiveName = "larp-v1.1.11-windows-nvidia-FULL.zip";
        private const string ArchiveHash = "f17d5e59c9c5f46b2fe37daa29f7a0d4497e6aba1f246c0dc6334a668c217cfb";
#endif
        public readonly string StateRoot;
        private readonly string runtimeRoot;

        public RuntimeInstallation(string launcherFolder)
        {
            string portable = Path.Combine(Path.GetFullPath(launcherFolder), "LARP\u6570\u636E");
            StateRoot = Path.Combine(portable, "profile");
            runtimeRoot = Path.Combine(portable, "runtime", "mousse-" + Tag + "-v102" + (IsEmbedded ? "-embedded" : "-download"));
        }

        public static bool IsEmbedded
        {
            get { return Assembly.GetExecutingAssembly().GetManifestResourceInfo(RuntimeResource) != null; }
        }

        public static bool CanUseMenyoo
        {
            get
            {
#if CHINESE
                return Assembly.GetExecutingAssembly().GetManifestResourceInfo(MenyooChineseResource) != null;
#else
                return true;
#endif
            }
        }

        public bool IsReady
        {
            get { return File.Exists(Path.Combine(runtimeRoot, ".ready")) && IsComplete(runtimeRoot); }
        }

        public void EnsureReady()
        {
            using (var install = new Mutex(false, LockName("MousseLarpRuntime-", runtimeRoot)))
            {
                if (!TakeMutex(install, TimeSpan.FromMinutes(10)))
                    throw new IOException(LauncherText.Get("Another launcher is still preparing the LARP runtime.", "另一个启动器仍在准备 LARP 运行组件。"));
                try { if (!IsReady) Prepare(); }
                finally { install.ReleaseMutex(); }
            }
        }

        private static bool IsComplete(string root)
        {
            return new[] { @"bin\larp.exe", @"bin\SDL3.dll", @"bin\D3D12\D3D12Core.dll" }
                .All(file => File.Exists(Path.Combine(root, file))) &&
                Directory.Exists(Path.Combine(root, "bin", "shader-replace"));
        }

        public string GetRuntimeRoot()
        {
            return runtimeRoot;
        }

        public string GetGameRuntimeRoot(bool useMenyoo)
        {
            return useMenyoo ? runtimeRoot + "-mod-" + LauncherText.RuntimeLanguage : runtimeRoot;
        }

        public void EnsureGameRuntime(bool useMenyoo)
        {
            EnsureReady();
            if (!useMenyoo) return;
            string target = GetGameRuntimeRoot(true);
            using (var gate = new Mutex(false, LockName("MousseMenyoo-", target)))
            {
                if (!TakeMutex(gate, TimeSpan.FromMinutes(5))) throw new IOException(
                    LauncherText.Get("Another launcher is preparing Menyoo.", "另一个启动器正在准备 Menyoo。"));
                try
                {
                    if (File.Exists(Path.Combine(target, ".menyoo-ready")) &&
                        File.Exists(Path.Combine(target, @"bin\dxgi.dll")) && IsComplete(target)) return;
                    PrepareMenyoo(target);
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        private void PrepareMenyoo(string target)
        {
            string stage = Path.Combine(Path.GetDirectoryName(target), ".mod-") + Guid.NewGuid().ToString("N").Substring(0, 8);
            string download = stage + ".zip";
            Directory.CreateDirectory(stage);
            try
            {
                string sourceRoot = WindowsFilePath.ForIO(runtimeRoot);
                foreach (string source in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
                {
                    string dest = WindowsFilePath.ForIO(Path.Combine(stage, source.Substring(sourceRoot.Length + 1)));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    File.Copy(source, dest);
                }

                using (Stream embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream(MenyooResource))
                {
                    if (embedded == null) Download(download, MenyooHash, MenyooUrl);
                    using (Stream input = embedded ?? File.OpenRead(download))
                    {
                        if (embedded != null) VerifyHash(input, MenyooHash);
                        using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
                        {
                            string bin = Path.Combine(stage, "bin");
                            foreach (var entry in zip.Entries)
                            {
                                string fullName = entry.FullName.Replace('\\', '/');
                                if (fullName.EndsWith("/", StringComparison.Ordinal) ||
                                    !fullName.StartsWith(MenyooPrefix, StringComparison.Ordinal)) continue;
                                string name = fullName.Substring(MenyooPrefix.Length);
                                if (name != "dxgi.dll" && !name.StartsWith("menyooStuff/", StringComparison.Ordinal)) continue;
                                string path = Path.GetFullPath(Path.Combine(bin, name));
                                if (!path.StartsWith(bin + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                                    throw new InvalidDataException("Invalid Menyoo archive entry.");
                                WriteEntry(entry, path);
                            }
                        }
                    }
                }

                string stuff = Path.Combine(stage, "bin", "menyooStuff");
#if CHINESE
                using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(MenyooChineseResource))
                {
                    if (input == null) throw new InvalidDataException("启动器缺少 Menyoo 简中语言组件。");
                    using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
                    {
                        using (var source = zip.GetEntry("dxgi.dll").Open())
                        using (var output = File.Create(Path.Combine(stage, "bin", "dxgi.dll"))) source.CopyTo(output);
                        WriteEntry(zip.GetEntry("zh-CN.json"), Path.Combine(stuff, "languages", "zh-CN.json"));
                    }
                }
#endif
                File.AppendAllText(Path.Combine(stuff, "menyooConfig.ini"),
                    "\n\n[ui]\nlanguage = " + LauncherText.RuntimeLanguage + "\n", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(stage, ".menyoo-ready"), LauncherText.RuntimeLanguage);
                if (Directory.Exists(target))
                    Directory.Move(target, target + ".previous-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.Move(stage, target);
            }
            finally
            {
                if (File.Exists(download)) File.Delete(download);
                if (Directory.Exists(stage)) Directory.Delete(WindowsFilePath.ForIO(stage), true);
            }
        }

        private void Prepare()
        {
            string stage = Path.Combine(Path.GetDirectoryName(runtimeRoot), ".stage-") + Guid.NewGuid().ToString("N");
            string download = stage + ".zip";
            Directory.CreateDirectory(stage);
            try
            {
                using (Stream embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream(RuntimeResource))
                {
                    if (embedded != null)
                    {
                        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(RuntimeHashResource)))
                            VerifyHash(embedded, reader.ReadToEnd().Trim());
                        using (var zip = new ZipArchive(embedded, ZipArchiveMode.Read)) Extract(zip, stage, "");
                    }
                    else
                    {
                        PrepareUpstream(stage, download);
                        using (var core = Assembly.GetExecutingAssembly().GetManifestResourceStream(CoreResource))
                            if (core != null)
                                using (var output = File.Create(Path.Combine(stage, "bin", "larp.exe"))) core.CopyTo(output);
                    }
                }
                if (!IsComplete(stage)) throw new InvalidDataException(LauncherText.Get("The LARP runtime archive is incomplete.", "LARP 运行组件包不完整。"));
                File.WriteAllText(Path.Combine(stage, ".ready"), Tag);
                if (Directory.Exists(runtimeRoot))
                    Directory.Move(runtimeRoot, runtimeRoot + ".previous-" + Guid.NewGuid().ToString("N"));
                Directory.Move(stage, runtimeRoot);
            }
            finally
            {
                if (File.Exists(download)) File.Delete(download);
                if (Directory.Exists(stage)) Directory.Delete(WindowsFilePath.ForIO(stage), true);
            }
        }

        private static void PrepareUpstream(string stage, string download)
        {
            string releasePath = "/gamingwithhomie/larp/releases/download/" + Tag + "/" + ArchiveName;
            Download(download, ArchiveHash, "https://github.com" + releasePath, "https://codeberg.org" + releasePath);
            using (var input = File.OpenRead(download))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) Extract(zip, stage, "Larp/");
            if (File.Exists(Path.Combine(stage, "bin", "SDL3.dll"))) return;
            Download(download, SdlHash, SdlUrl);
            using (var input = File.OpenRead(download))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
            {
                var sdl = zip.Entries.Single(entry => entry.Name.Equals("SDL3.dll", StringComparison.OrdinalIgnoreCase));
                WriteEntry(sdl, Path.Combine(stage, "bin", "SDL3.dll"));
            }
        }

        private static void Download(string path, string hash, params string[] urls)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Exception last = null;
            foreach (string url in urls)
            {
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create(url);
                    request.UserAgent = "Mousse-LARP-Launcher";
                    request.Timeout = 30000;
                    request.ReadWriteTimeout = 30000;
                    using (var response = request.GetResponse())
                    using (var input = response.GetResponseStream())
                    using (var output = File.Create(path)) input.CopyTo(output);
                    using (var stream = File.OpenRead(path)) VerifyHash(stream, hash);
                    return;
                }
                catch (WebException error) { last = error; }
                catch (InvalidDataException error) { last = error; }
            }
            throw new IOException(LauncherText.Get("Could not download and verify the LARP runtime. Check your connection and try again.", "无法下载并校验 LARP 运行组件。请检查网络后重试。"), last);
        }

        private static void VerifyHash(Stream stream, string expected)
        {
            using (var sha = SHA256.Create())
            {
                string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!String.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(LauncherText.Get("Runtime download did not match its published SHA-256.", "运行组件 SHA-256 与发布记录不符。"));
            }
            stream.Position = 0;
        }

        private static void Extract(ZipArchive archive, string stage, string prefix)
        {
            foreach (var entry in archive.Entries)
            {
                if (entry.Name.Length == 0 || !entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string relative = entry.FullName.Substring(prefix.Length);
                if (prefix.Length != 0 && !relative.StartsWith("bin/", StringComparison.Ordinal)) continue;
                if (prefix.Length != 0 && relative.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.GetFullPath(Path.Combine(stage, relative.Replace('/', Path.DirectorySeparatorChar)));
                if (!target.StartsWith(stage + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(LauncherText.Get("Invalid runtime archive entry.", "运行组件包包含无效文件路径。"));
                WriteEntry(entry, target);
            }
        }

        private static void WriteEntry(ZipArchiveEntry entry, string target)
        {
            target = WindowsFilePath.ForIO(target);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            using (var input = entry.Open())
            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
        }

        // Keep existing portable launchers and the save-transfer tool on the same profile lock.
        internal static string LockName(string prefix, string path)
        {
            string canonical = Path.GetFullPath(path);
            if (!canonical.EndsWith(Path.DirectorySeparatorChar.ToString()))
                canonical += Path.DirectorySeparatorChar;
            using (var sha = SHA256.Create())
                return @"Local\" + prefix + Convert.ToBase64String(sha.ComputeHash(
                    Encoding.UTF8.GetBytes(canonical.ToUpperInvariant()))).Replace('/', '_');
        }

        internal static bool TakeMutex(Mutex mutex, TimeSpan wait)
        {
            try { return mutex.WaitOne(wait); }
            catch (AbandonedMutexException) { return true; }
        }
    }
}
