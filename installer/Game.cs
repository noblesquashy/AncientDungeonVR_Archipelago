using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ADVRSetup
{
    /// <summary>The game folder: where it is, what's installed in it, and the install steps.</summary>
    public static class Game
    {
        public const string SteamAppId = "1125240";
        public const string Exe = "Ancient_Dungeon.exe";
        public const string ProcessName = "Ancient_Dungeon";
        public const string PluginFile = "ADVRArchipelago.dll";

        // The MelonLoader release the plugin is built and tested against. Pinned (version and file hash),
        // downloaded from MelonLoader's own GitHub release, never bundled.
        public static readonly Version MelonLoaderTested = new Version(0, 7, 5);
        public const string MelonLoaderUrl = "https://github.com/LavaGang/MelonLoader/releases/download/v0.7.5/MelonLoader.x64.zip";
        public const string MelonLoaderSha256 = "d9907a43f57b8301e5564273e06c143b2acff10df1dfa3722f07ef7ad628e9fc";

        // MelonLoader starts because the game loads winhttp.dll from its folder. Vanilla mode renames it to
        // winhttp.dll.off (nothing deleted); Archipelago mode renames it back.
        const string LoaderOn = "winhttp.dll", LoaderOff = "winhttp.dll.off";

        // ---------- finding the game ----------

        /// <summary>The game folder from Steam's library list, or null.</summary>
        public static string Find()
        {
            foreach (var lib in SteamLibraries())
            {
                try
                {
                    var apps = Path.Combine(lib, "steamapps");
                    var manifest = Path.Combine(apps, $"appmanifest_{SteamAppId}.acf");
                    string dir = null;
                    if (File.Exists(manifest))
                    {
                        var m = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s+\"([^\"]+)\"");
                        if (m.Success) dir = Path.Combine(apps, "common", m.Groups[1].Value);
                    }
                    dir ??= Path.Combine(apps, "common", "Ancient Dungeon VR");
                    if (IsGameFolder(dir)) return dir;
                }
                catch { }
            }
            return null;
        }

        static IEnumerable<string> SteamLibraries()
        {
            var roots = new List<string>();
            void Add(string p) { if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) roots.Add(Path.GetFullPath(p.Replace('/', '\\'))); }
            try { Add(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string); } catch { }
            try { Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string); } catch { }
            Add(@"C:\Program Files (x86)\Steam");
            var all = new List<string>(roots);
            foreach (var root in roots)
            {
                try
                {
                    var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                    if (!File.Exists(vdf)) continue;
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        all.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch { }
            }
            return all.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsGameFolder(string dir) => !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, Exe));

        public static bool IsRunning() => Process.GetProcessesByName(ProcessName).Length > 0;

        // ---------- what's installed ----------

        public sealed class State
        {
            public Version MelonLoader;      // null: not installed
            public bool LoaderOn, LoaderOff; // winhttp.dll / winhttp.dll.off present
            public Version Plugin;           // null: not installed
            public bool OtherMods;           // other mods in Mods\ (they share vanilla/AP mode with ours)
            public string DotNet;            // highest .NET runtime found, or null
        }

        public static State Read(string dir)
        {
            var s = new State();
            var ml = Path.Combine(dir, "MelonLoader", "net6", "MelonLoader.dll");
            if (!File.Exists(ml)) ml = Path.Combine(dir, "MelonLoader", "MelonLoader.dll"); // MelonLoader 0.5 and older
            s.MelonLoader = FileVersion(ml);
            s.LoaderOn = File.Exists(Path.Combine(dir, LoaderOn));
            s.LoaderOff = File.Exists(Path.Combine(dir, LoaderOff));
            s.Plugin = FileVersion(Path.Combine(dir, "Mods", PluginFile));
            try
            {
                var mods = Path.Combine(dir, "Mods");
                s.OtherMods = Directory.Exists(mods) && Directory.GetFiles(mods, "*.dll")
                    .Any(f => !Path.GetFileName(f).Equals(PluginFile, StringComparison.OrdinalIgnoreCase));
            }
            catch { }
            s.DotNet = DotNetRuntime();
            return s;
        }

        static Version FileVersion(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var v = FileVersionInfo.GetVersionInfo(path);
                return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart);
            }
            catch { return null; }
        }

        static string DotNetRuntime()
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "shared", "Microsoft.NETCore.App");
                if (!Directory.Exists(dir)) return null;
                return Directory.GetDirectories(dir).Select(Path.GetFileName)
                    .Select(n => Version.TryParse(n.Split('-')[0], out var v) ? v : null)
                    .Where(v => v != null && v.Major >= 6).OrderByDescending(v => v).FirstOrDefault()?.ToString();
            }
            catch { return null; }
        }

        public static Version BundledPlugin => typeof(Game).Assembly.GetName().Version is Version v ? new Version(v.Major, v.Minor, v.Build) : null;

        // ---------- install steps ----------

        /// <summary>Downloads MelonLoader (pinned version, hash checked) and unpacks it into the game folder. Keeps
        /// the mode: in vanilla mode the new loader file is left switched off.</summary>
        public static async Task InstallMelonLoader(string dir, Action<int> progress, Action<string> log)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "ADVRSetup_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var zip = Path.Combine(tmp, "MelonLoader.x64.zip");
                log($"Downloading MelonLoader {MelonLoaderTested} from GitHub...");
                using (var web = new WebClient())
                {
                    web.DownloadProgressChanged += (_, e) => progress(e.ProgressPercentage);
                    await web.DownloadFileTaskAsync(new Uri(MelonLoaderUrl), zip);
                }
                using (var sha = SHA256.Create())
                using (var f = File.OpenRead(zip))
                {
                    var hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                    if (hash != MelonLoaderSha256) throw new Exception("the downloaded MelonLoader file isn't the expected one (hash mismatch); nothing was installed.");
                }
                bool vanilla = !File.Exists(Path.Combine(dir, LoaderOn)) && File.Exists(Path.Combine(dir, LoaderOff));
                log("Unpacking MelonLoader into the game folder...");
                using (var archive = ZipFile.OpenRead(zip))
                    foreach (var entry in archive.Entries)
                    {
                        var target = Path.GetFullPath(Path.Combine(dir, entry.FullName));
                        if (!target.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(target); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        entry.ExtractToFile(target, overwrite: true);
                    }
                Directory.CreateDirectory(Path.Combine(dir, "Mods"));
                if (vanilla)
                {
                    File.Copy(Path.Combine(dir, LoaderOn), Path.Combine(dir, LoaderOff), overwrite: true);
                    File.Delete(Path.Combine(dir, LoaderOn));
                    log("The game stays in vanilla mode (switch to Archipelago mode to play with the mod).");
                }
                else if (File.Exists(Path.Combine(dir, LoaderOff)))
                {
                    // An older switched-off loader next to the new one: keep it out of the way, renamed.
                    File.Copy(Path.Combine(dir, LoaderOff), Path.Combine(dir, LoaderOff + ".old"), overwrite: true);
                    File.Delete(Path.Combine(dir, LoaderOff));
                }
                log($"MelonLoader {MelonLoaderTested} installed.");
            }
            finally
            {
                try { Directory.Delete(tmp, recursive: true); } catch { }
            }
        }

        /// <summary>Writes the plugin bundled in this app into Mods\.</summary>
        public static void InstallPlugin(string dir, Action<string> log)
        {
            var mods = Path.Combine(dir, "Mods");
            Directory.CreateDirectory(mods);
            using (var src = Assembly.GetExecutingAssembly().GetManifestResourceStream(PluginFile))
            using (var dst = File.Create(Path.Combine(mods, PluginFile)))
                src.CopyTo(dst);
            log($"Archipelago plugin {BundledPlugin} installed into Mods.");
        }

        public static void RemovePlugin(string dir, Action<string> log)
        {
            var file = Path.Combine(dir, "Mods", PluginFile);
            if (File.Exists(file)) File.Delete(file);
            log("Archipelago plugin removed. Your saves, backups and settings were kept.");
        }

        /// <summary>true: Archipelago mode (MelonLoader on); false: vanilla (MelonLoader off).</summary>
        public static void SetMode(string dir, bool archipelago, Action<string> log)
        {
            string on = Path.Combine(dir, LoaderOn), off = Path.Combine(dir, LoaderOff);
            if (archipelago && File.Exists(off))
            {
                if (File.Exists(on)) File.Delete(on);
                File.Move(off, on);
            }
            else if (!archipelago && File.Exists(on))
            {
                if (File.Exists(off)) File.Delete(off);
                File.Move(on, off);
            }
            log(archipelago ? "Archipelago mode: MelonLoader and its mods load when the game starts."
                            : "Vanilla mode: the game starts untouched (MelonLoader and all its mods are off).");
        }
    }
}
