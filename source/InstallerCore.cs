using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;

namespace WolfSetup
{
    public sealed class FileRecord
    {
        public string Relative;
        public string BeforeHash;
        public string InstalledHash;
        public string Backup;
        public string ConfigHash;
    }
    public sealed class InstallState
    {
        public int Format = 1;
        public string Version = "1.2.2";
        public string GamePath;
        public string Status;
        public bool Buttons;
        public string SindenConfig;
        public string SindenBeforeHash;
        public string SindenInstalledHash;
        public Dictionary<string, string> SindenBefore;
        public List<FileRecord> Files = new List<FileRecord>();
    }
    public sealed class PlanItem
    {
        public string Relative;
        public byte[] Bytes;
    }
    public sealed class Engine
    {
        public const string StateDirectory = ".operationwolf-sinden-setup";
        public const string AimDll = "BepInEx\\plugins\\OperationWolf.AbsoluteAim.dll";
        public const string ButtonsDll = "BepInEx\\plugins\\OperationWolf.SindenButtons.dll";
        public const string GameAssembly = "OperationWolf_Data\\Managed\\Virtuallyz.VRShooter.dll";
        public const string GameHash = "89DF8F0967A90CB02145BC1607EFC3CCF5FFF2223542C93DF7CCADD0BA1F0A48";
        public const string SindenExeHash = "5FDBB184DFC8BD0172CE8AB9B40A702BAF2D4E591070A421ADC9163859727BDD";
        public const string Sinden208bExeHash = "E060668EA00832B691AA4BE27A2C69EA60EFBB8C95909A7F2BC91AA19FE49FDC";
        private readonly Dictionary<string, byte[]> package;
        public Action<string> Log = delegate { };
        // Test injection is never exposed in the installer UI or command line.
        internal Action<int> AfterWrite = null;
        public Engine(Dictionary<string, byte[]> files) { package = files; }
        public static string Hash(byte[] bytes)
        { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", ""); }
        public static string FileHash(string path) { return Hash(File.ReadAllBytes(path)); }
        public static string Root(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new IOException("Select the game folder.");
            string r = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
            if (!Directory.Exists(r)) throw new IOException("Folder not found: " + r);
            return r;
        }
        public static string Inside(string root, string relative)
        {
            if (String.IsNullOrEmpty(relative) || Path.IsPathRooted(relative)) throw new IOException("Invalid relative path.");
            string full = Path.GetFullPath(Path.Combine(root, relative));
            if (!full.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new IOException("The path is outside the installation folder.");
            // Refuse junctions/symlinks in existing parents: backup and removal must stay in the selected tree.
            for (string p = full; p != null && p.Length >= root.Length; p = Path.GetDirectoryName(p))
                if ((File.Exists(p) || Directory.Exists(p)) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked folders or files are not supported: " + p);
            return full;
        }
        public static void CheckStopped(bool sinden)
        {
            foreach (string name in sinden ? new[] { "OperationWolf", "OperationWolfXR", "Lightgun" } : new[] { "OperationWolf", "OperationWolfXR" })
                if (Process.GetProcessesByName(name).Length != 0)
                    throw new IOException("Close " + (name == "Lightgun" ? "Sinden Lightgun" : "Operation Wolf") + " and try again.");
        }
        public static void CheckGame(string root)
        {
            if (!File.Exists(Inside(root, "OperationWolf.exe"))) throw new IOException("Select the folder containing OperationWolf.exe (the non-VR game).");
            string assembly = Inside(root, GameAssembly);
            if (!File.Exists(assembly) || FileHash(assembly) != GameHash)
                throw new IOException("This game version has not been verified. This package supports Steam build 12197373. No files have been changed.");
        }
        public static Dictionary<string, byte[]> EmbeddedPackage()
        {
            var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("package.zip"))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                foreach (var e in zip.Entries)
                {
                    if (e.FullName.EndsWith("/")) continue;
                    using (var input = e.Open()) using (var output = new MemoryStream())
                    { input.CopyTo(output); result.Add(e.FullName.Replace('/', '\\'), output.ToArray()); }
                }
            return result;
        }
        private static byte[] Utf8(string value) { return new UTF8Encoding(false).GetBytes(value); }
        private static string IniHash(byte[] bytes)
        {
            string section = ""; var values = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in Text(bytes).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.ToLowerInvariant(); continue; }
                int eq = line.IndexOf('=');
                if (eq > 0) values[section + line.Substring(0, eq).Trim().ToLowerInvariant()] = line.Substring(eq + 1).Trim();
            }
            return Hash(Utf8(String.Join("\n", values.Select(p => p.Key + "=" + p.Value))));
        }
        private static string Text(byte[] bytes)
        { using (var r = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true)) return r.ReadToEnd(); }
        public static string Ini(string text, string section, string key, string value)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            int begin = lines.FindIndex(l => l.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (begin < 0) return text.TrimEnd() + "\r\n\r\n[" + section + "]\r\n" + key + " = " + value + "\r\n";
            int end = begin + 1;
            while (end < lines.Count && !lines[end].TrimStart().StartsWith("[")) end++;
            var expression = new Regex("^\\s*" + Regex.Escape(key) + "\\s*=", RegexOptions.IgnoreCase);
            var matches = Enumerable.Range(begin + 1, end - begin - 1).Where(i => expression.IsMatch(lines[i])).ToList();
            if (matches.Count > 1) throw new IOException("Duplicate configuration entry: " + section + "/" + key);
            if (matches.Count == 1) lines[matches[0]] = key + " = " + value;
            else lines.Insert(end, key + " = " + value);
            return String.Join("\r\n", lines);
        }
        public static Dictionary<string, string> SindenMapping()
        {
            var normal = new Dictionary<string, int> { {"Trigger",1}, {"PumpAction",3}, {"FrontLeft",24}, {"RearLeft",71},
                {"FrontRight",25}, {"RearRight",72}, {"Up",9}, {"Right",10}, {"Down",11}, {"Left",12} };
            var result = new Dictionary<string, string>();
            foreach (var pair in normal) foreach (string suffix in new[] { "", "Offscreen" })
            {
                result.Add("cbButton" + pair.Key + suffix, (pair.Key == "Trigger" && suffix == "Offscreen" ? 3 : pair.Value).ToString());
                result.Add("cb" + pair.Key + suffix + "Mod", "0");
            }
            return result;
        }
        public static XmlDocument LoadConfig(byte[] bytes)
        {
            var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            using (var r = XmlReader.Create(new MemoryStream(bytes), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) doc.Load(r);
            return doc;
        }
        private static XmlElement Entry(XmlDocument doc, string key)
        {
            var entries = doc.SelectNodes("/configuration/appSettings/add").Cast<XmlElement>().Where(e => e.GetAttribute("key") == key).ToArray();
            if (entries.Length != 1 || !entries[0].HasAttribute("value")) throw new IOException("The Sinden configuration is missing a unique entry: " + key);
            return entries[0];
        }
        private static byte[] XmlBytes(XmlDocument doc)
        {
            using (var output = new MemoryStream())
            { using (var writer = XmlWriter.Create(output, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false })) doc.Save(writer); return output.ToArray(); }
        }
        public static byte[] MapSinden(byte[] before, out Dictionary<string, string> old)
        {
            var doc = LoadConfig(before); old = new Dictionary<string, string>();
            foreach (var pair in SindenMapping()) { var e = Entry(doc, pair.Key); old.Add(pair.Key, e.GetAttribute("value")); e.SetAttribute("value", pair.Value); }
            return XmlBytes(doc);
        }
        public static byte[] RestoreSinden(byte[] current, Dictionary<string, string> old, out List<string> conflicts)
        {
            var doc = LoadConfig(current); conflicts = new List<string>();
            foreach (var pair in SindenMapping())
            {
                var e = Entry(doc, pair.Key);
                string now = e.GetAttribute("value");
                if (now == pair.Value) e.SetAttribute("value", old[pair.Key]);
                else if (now != old[pair.Key]) conflicts.Add(pair.Key);
            }
            return XmlBytes(doc);
        }
        private static void AtomicWrite(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".wolf-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        private static void SaveState(string stateDir, InstallState state)
        { AtomicWrite(Inside(stateDir, "state.json"), Utf8(new JavaScriptSerializer().Serialize(state))); }
        public static InstallState ReadState(string root)
        {
            string dir = Inside(root, StateDirectory);
            string path = Inside(dir, "state.json");
            if (!File.Exists(path)) return null;
            var state = new JavaScriptSerializer().Deserialize<InstallState>(File.ReadAllText(path));
            if (state == null || state.Format != 1 || !String.Equals(state.GamePath, root, StringComparison.OrdinalIgnoreCase) || state.Files == null)
                throw new IOException("The installation journal does not match the game folder.");
            foreach (var f in state.Files) { Inside(root, f.Relative); if (f.Backup != null) Inside(dir, f.Backup); }
            if (state.SindenConfig != null && (Path.GetFileName(state.SindenConfig) != "Lightgun.exe.Config" || state.SindenBefore == null || state.SindenBefore.Count != 40))
                throw new IOException("Invalid Sinden journal.");
            return state;
        }
        public void Install(string gamePath, bool buttons, string sindenExe, bool validate = true)
        {
            string root = Root(gamePath), stateDir = Inside(root, StateDirectory);
            CheckStopped(buttons); if (validate) CheckGame(root);
            if (ReadState(root) != null) throw new IOException("This package is already installed or has a pending restore. Use Restore / uninstall first, then install again with your preferred options.");
            if (Directory.Exists(stateDir) && Directory.EnumerateFileSystemEntries(stateDir).Any())
                throw new IOException("The backup folder already exists without a valid journal. Keep it safe and move it before installing again.");
            var state = new InstallState { GamePath = root, Buttons = buttons, Status = "Preparing" };
            byte[] sindenOriginal = null, sindenMapped = null;
            if (buttons)
            {
                if (String.IsNullOrWhiteSpace(sindenExe)) throw new IOException("Select Lightgun.exe to install the optional button mapping.");
                sindenExe = Path.GetFullPath(sindenExe);
                if (!File.Exists(sindenExe) || !Path.GetFileName(sindenExe).Equals("Lightgun.exe", StringComparison.OrdinalIgnoreCase)) throw new IOException("Select Sinden Lightgun.exe.");
                if (validate)
                {
                    string hash = FileHash(sindenExe);
                    if (hash != SindenExeHash && hash != Sinden208bExeHash)
                        throw new IOException("Unrecognized Lightgun.exe (SHA-256: " + hash + "). Automatic button mapping supports the verified Windows 2.08 and 2.08b builds. For other versions, install aim only and follow the included button guide.");
                }
                state.SindenConfig = Inside(Path.GetDirectoryName(sindenExe), "Lightgun.exe.Config");
                sindenOriginal = File.ReadAllBytes(state.SindenConfig);
                sindenMapped = MapSinden(sindenOriginal, out state.SindenBefore);
                state.SindenBeforeHash = Hash(sindenOriginal); state.SindenInstalledHash = Hash(sindenMapped);
            }
            var plan = new List<PlanItem>();
            foreach (var pair in package.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!pair.Key.StartsWith("payload\\", StringComparison.OrdinalIgnoreCase)) continue;
                string relative = pair.Key.Substring(8), dest = Inside(root, relative); byte[] bytes = pair.Value;
                if (File.Exists(dest))
                {
                    if (relative.Equals("BepInEx\\config\\BepInEx.cfg", StringComparison.OrdinalIgnoreCase))
                    {
                        string ini = Text(File.ReadAllBytes(dest));
                        ini = Ini(ini, "Chainloader", "HideManagerGameObject", "true");
                        ini = Ini(ini, "Preloader.Entrypoint", "Assembly", "UnityEngine.CoreModule.dll");
                        ini = Ini(ini, "Preloader.Entrypoint", "Type", "MonoBehaviour");
                        bytes = Utf8(Ini(ini, "Preloader.Entrypoint", "Method", ".cctor"));
                    }
                    else if (relative.Equals("BepInEx\\config\\local.operationwolf.absoluteaim.cfg", StringComparison.OrdinalIgnoreCase))
                    {
                        string ini = Text(File.ReadAllBytes(dest));
                        ini = Ini(ini, "General", "Enabled", "true"); ini = Ini(ini, "General", "RawInput", "true");
                        bytes = Utf8(Ini(ini, "General", "Diagnostics", "false"));
                    }
                    else if (FileHash(dest) != Hash(bytes)) throw new IOException("Another version or mod uses this file:\n" + relative + "\nNo files have been changed. Merge the installations manually or restore the older mod first.");
                    if (FileHash(dest) == Hash(bytes)) { Log("Reusing " + relative); continue; }
                }
                plan.Add(new PlanItem { Relative = relative, Bytes = bytes });
            }
            if (buttons)
            {
                string dest = Inside(root, ButtonsDll); byte[] bytes = package["optional\\OperationWolf.SindenButtons.dll"];
                if (File.Exists(dest)) throw new IOException("The button component already exists. Restore the older installation first.");
                plan.Add(new PlanItem { Relative = ButtonsDll, Bytes = bytes });
            }
            else if (File.Exists(Inside(root, ButtonsDll))) throw new IOException("An earlier button component is installed. Restore it first to install aim only.");
            // All compatibility, file-collision and XML checks finish before any live file changes.
            Directory.CreateDirectory(stateDir);
            try
            {
                int n = 0;
                foreach (var item in plan)
                {
                    string dest = Inside(root, item.Relative);
                    var record = new FileRecord { Relative = item.Relative, InstalledHash = Hash(item.Bytes) };
                    if (item.Relative.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)) record.ConfigHash = IniHash(item.Bytes);
                    if (File.Exists(dest))
                    {
                        record.BeforeHash = FileHash(dest); record.Backup = "backup\\" + (++n).ToString("D3") + ".bin";
                        AtomicWrite(Inside(stateDir, record.Backup), File.ReadAllBytes(dest));
                    }
                    state.Files.Add(record);
                }
                if (buttons) AtomicWrite(Inside(stateDir, "backup\\Sinden-original.config"), sindenOriginal);
                state.Status = "Installing"; SaveState(stateDir, state);
                n = 0;
                foreach (var item in plan)
                {
                    var record = state.Files[n]; string dest = Inside(root, item.Relative);
                    if (File.Exists(dest) ? FileHash(dest) != record.BeforeHash : record.BeforeHash != null)
                        throw new IOException("The file changed during installation: " + item.Relative);
                    AtomicWrite(dest, item.Bytes); Log("Installed " + item.Relative);
                    if (AfterWrite != null) AfterWrite(++n); else n++;
                }
                if (buttons)
                {
                    CheckStopped(true);
                    if (FileHash(state.SindenConfig) != state.SindenBeforeHash) throw new IOException("The Sinden configuration changed during installation.");
                    AtomicWrite(state.SindenConfig, sindenMapped); Log("Saved Sinden Player A button bindings. Restart Sinden to activate them.");
                }
                state.Status = "Installed"; SaveState(stateDir, state);
                Log(buttons ? "DONE: aim and optional button mapping installed." : "DONE: aim installed. Button bindings are unchanged.");
            }
            catch
            {
                if (File.Exists(Inside(stateDir, "state.json")))
                {
                    try { Restore(root, false); } catch (Exception ex) { Log("Restore needs to be completed: " + ex.Message); }
                }
                throw;
            }
        }
        public void Restore(string gamePath, bool checkProcesses = true)
        {
            string root = Root(gamePath), stateDir = Inside(root, StateDirectory);
            var state = ReadState(root); if (state == null) throw new IOException("No installation from this package was found in the game folder.");
            if (checkProcesses) CheckStopped(state.Buttons);
            var conflicts = new List<string>();
            bool otherMods = Directory.Exists(Inside(root, "BepInEx\\plugins")) && Directory.GetFiles(Inside(root, "BepInEx\\plugins"), "*.dll", SearchOption.AllDirectories)
                .Any(p => !p.Equals(Inside(root, AimDll), StringComparison.OrdinalIgnoreCase) && !p.Equals(Inside(root, ButtonsDll), StringComparison.OrdinalIgnoreCase));
            otherMods |= Directory.Exists(Inside(root, "BepInEx\\patchers")) && Directory.GetFiles(Inside(root, "BepInEx\\patchers"), "*.dll", SearchOption.AllDirectories).Length != 0;
            foreach (var record in state.Files.ToArray().Reverse())
            {
                string dest = Inside(root, record.Relative);
                bool own = record.Relative == AimDll || record.Relative == ButtonsDll || record.Relative.EndsWith("local.operationwolf.absoluteaim.cfg", StringComparison.OrdinalIgnoreCase);
                if (otherMods && !own && record.Backup == null) { Log("Keeping the shared loader for other mods: " + record.Relative); state.Files.Remove(record); SaveState(stateDir, state); continue; }
                if (otherMods && record.Relative.Equals("BepInEx\\config\\BepInEx.cfg", StringComparison.OrdinalIgnoreCase)) { Log("Keeping the loader configuration for other mods."); state.Files.Remove(record); SaveState(stateDir, state); continue; }
                string hash = File.Exists(dest) ? FileHash(dest) : null;
                if (hash == record.BeforeHash) { state.Files.Remove(record); SaveState(stateDir, state); continue; }
                if (hash != null && hash != record.InstalledHash && (record.ConfigHash == null || IniHash(File.ReadAllBytes(dest)) != record.ConfigHash))
                {
                    if (record.ConfigHash != null)
                    {
                        Log("Keeping configuration changed after installation: " + record.Relative);
                        state.Files.Remove(record); SaveState(stateDir, state); continue;
                    }
                    conflicts.Add(record.Relative); continue;
                }
                if (record.Backup != null)
                {
                    string backup = Inside(stateDir, record.Backup);
                    if (!File.Exists(backup) || FileHash(backup) != record.BeforeHash) { conflicts.Add("Damaged backup: " + record.Relative); continue; }
                    AtomicWrite(dest, File.ReadAllBytes(backup));
                }
                else if (File.Exists(dest)) File.Delete(dest);
                Log("Restored " + record.Relative); state.Files.Remove(record); SaveState(stateDir, state);
            }
            if (state.SindenConfig != null)
            {
                try
                {
                    string path = state.SindenConfig;
                    if (!File.Exists(path)) throw new IOException("Sinden configuration not found: " + path);
                    var bytes = File.ReadAllBytes(path); var hash = Hash(bytes);
                    if (hash != state.SindenBeforeHash)
                    {
                        byte[] restore;
                        if (hash == state.SindenInstalledHash)
                        {
                            restore = File.ReadAllBytes(Inside(stateDir, "backup\\Sinden-original.config"));
                            if (Hash(restore) != state.SindenBeforeHash) throw new IOException("The Sinden backup checksum does not match.");
                        }
                        else
                        {
                            List<string> changed; restore = RestoreSinden(bytes, state.SindenBefore, out changed);
                            if (changed.Count > 0) throw new IOException("Button bindings changed after installation; keeping them and the backup: " + String.Join(", ", changed));
                        }
                        AtomicWrite(path, restore);
                    }
                    Log("Restored previous Sinden button bindings; later calibration changes are preserved.");
                    state.SindenConfig = null; SaveState(stateDir, state);
                }
                catch (Exception ex) { conflicts.Add(ex.Message); }
            }
            state.Status = conflicts.Count == 0 ? "Restored" : "NeedsRestore"; SaveState(stateDir, state);
            if (conflicts.Count > 0) throw new IOException("These files changed or could not be restored. They and the backup have been kept:\n" + String.Join("\n", conflicts));
            // Keep the journal and backups for the user, under a unique archive name; never delete a tree.
            string archive = Inside(root, StateDirectory + "-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.Move(stateDir, archive);
            Log("Restore complete. Backup saved in " + Path.GetFileName(archive));
        }
    }
}
