using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using WolfSetup;
public static class InstallerTests
{
    static int passes;
    static string suite;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Test(string name, Action<string> action)
    { string path = Path.Combine(suite, name); Directory.CreateDirectory(path); action(path); Console.WriteLine("PASS " + name); passes++; }
    static Engine Engine() { return new Engine(WolfSetup.Engine.EmbeddedPackage()); }
    static void Fails(Action action) { bool fail = false; try { action(); } catch { fail = true; } Check(fail, "Expected rejection"); }
    static string Gun(string root, bool valid)
    {
        string dir = Path.Combine(root, "gun"); Directory.CreateDirectory(dir);
        string exe = Path.Combine(dir, "Lightgun.exe"); File.WriteAllText(exe, "test fixture");
        string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><configuration><appSettings>";
        foreach (var p in WolfSetup.Engine.SindenMapping()) xml += "<add key=\"" + p.Key + "\" value=\"99\"/>";
        xml += "<add key=\"Calibration\" value=\"42\"/><add key=\"PlayerB\" value=\"77\"/></appSettings></configuration>";
        if (!valid) xml = xml.Replace("cbButtonTrigger\"", "missing\"");
        File.WriteAllText(exe + ".Config", xml, new UTF8Encoding(false)); return exe;
    }
    static string Value(string path, string key)
    { var d = WolfSetup.Engine.LoadConfig(File.ReadAllBytes(path)); return ((XmlElement)d.SelectSingleNode("/configuration/appSettings/add[@key='" + key + "']")).GetAttribute("value"); }
    static void Change(string path, string key, string value)
    { var d = WolfSetup.Engine.LoadConfig(File.ReadAllBytes(path)); ((XmlElement)d.SelectSingleNode("/configuration/appSettings/add[@key='" + key + "']")).SetAttribute("value", value); d.Save(path); }
    public static void Main(string[] args)
    {
        suite = Path.GetFullPath(args[0]); Directory.CreateDirectory(suite);
        Test("aim-only", p => {
            var e = Engine(); e.Install(p, false, null, false);
            Check(File.Exists(Path.Combine(p, WolfSetup.Engine.AimDll)), "Aim missing");
            Check(!File.Exists(Path.Combine(p, WolfSetup.Engine.ButtonsDll)), "Buttons installed without opt-in");
            Check(!WolfSetup.Engine.ReadState(p).Buttons, "Wrong journal option"); e.Restore(p);
            Check(!File.Exists(Path.Combine(p, "winhttp.dll")), "Loader left behind");
            Check(!File.Exists(Path.Combine(p, WolfSetup.Engine.AimDll)), "Aim left behind");
        });
        Test("optional-and-exact-restore", p => {
            string gun = Gun(p, true), config = gun + ".Config", before = WolfSetup.Engine.FileHash(config);
            File.WriteAllText(Path.Combine(p, "save.dat"), "PROGRESS"); var e = Engine(); e.Install(p, true, gun, false);
            Check(File.Exists(Path.Combine(p, WolfSetup.Engine.ButtonsDll)), "Buttons missing");
            foreach (var m in WolfSetup.Engine.SindenMapping()) Check(Value(config, m.Key) == m.Value, "Wrong " + m.Key);
            Check(Value(config, "Calibration") == "42" && Value(config, "PlayerB") == "77", "Unrelated value changed");
            e.Restore(p); Check(WolfSetup.Engine.FileHash(config) == before, "Exact config not restored");
            Check(File.ReadAllText(Path.Combine(p, "save.dat")) == "PROGRESS", "Save changed");
        });
        Test("existing-loader-reused", p => {
            var e = Engine(); e.Install(p, false, null, false);
            string dir = Path.Combine(p, WolfSetup.Engine.StateDirectory);
            Directory.Move(dir, Path.Combine(p, "old-install-test-journal"));
            string loader = WolfSetup.Engine.FileHash(Path.Combine(p, "winhttp.dll"));
            e.Install(p, false, null, false); e.Restore(p);
            Check(WolfSetup.Engine.FileHash(Path.Combine(p, "winhttp.dll")) == loader, "Preexisting loader removed");
            Check(File.Exists(Path.Combine(p, WolfSetup.Engine.AimDll)), "Preexisting mod removed");
        });
        Test("collision-is-atomic", p => {
            File.WriteAllText(Path.Combine(p, "winhttp.dll"), "OTHER MOD");
            Fails(() => Engine().Install(p, false, null, false));
            Check(File.ReadAllText(Path.Combine(p, "winhttp.dll")) == "OTHER MOD", "Foreign loader replaced");
            Check(!Directory.Exists(Path.Combine(p, "BepInEx")), "Partial install before collision");
        });
        Test("invalid-sinden-is-atomic", p => {
            string gun = Gun(p, false); Fails(() => Engine().Install(p, true, gun, false));
            Check(!File.Exists(Path.Combine(p, "winhttp.dll")), "Partial game install with bad Sinden");
        });
        Test("write-failure-rolls-back", p => {
            string gun = Gun(p, true), before = WolfSetup.Engine.FileHash(gun + ".Config"); var e = Engine();
            e.AfterWrite = n => { if (n == 5) throw new IOException("Simulated interruption"); };
            Fails(() => e.Install(p, true, gun, false));
            Check(!File.Exists(Path.Combine(p, "winhttp.dll")) && !File.Exists(Path.Combine(p, WolfSetup.Engine.AimDll)), "Partial files remain");
            Check(WolfSetup.Engine.FileHash(gun + ".Config") == before, "Sinden changed after failure");
            Check(WolfSetup.Engine.ReadState(p) == null, "Unfinished rollback journal");
        });
        Test("later-calibration-preserved", p => {
            string gun = Gun(p, true), config = gun + ".Config"; var e = Engine(); e.Install(p, true, gun, false);
            Change(config, "Calibration", "12345"); e.Restore(p);
            Check(Value(config, "Calibration") == "12345", "Later calibration lost");
            Check(Value(config, "cbButtonFrontLeft") == "99", "Old buttons not restored");
        });
        Test("later-button-conflict-kept", p => {
            string gun = Gun(p, true), config = gun + ".Config"; var e = Engine(); e.Install(p, true, gun, false);
            Change(config, "cbButtonFrontLeft", "88"); Fails(() => e.Restore(p));
            Check(Value(config, "cbButtonFrontLeft") == "88", "User button overwritten");
            Check(WolfSetup.Engine.ReadState(p).Status == "NeedsRestore", "Missing recovery journal");
            Change(config, "cbButtonFrontLeft", "24"); e.Restore(p);
            Check(Value(config, "cbButtonFrontLeft") == "99", "Retry failed");
        });
        Test("changed-dll-preserved", p => {
            var e = Engine(); e.Install(p, false, null, false); string aim = Path.Combine(p, WolfSetup.Engine.AimDll);
            byte[] original = File.ReadAllBytes(aim); File.WriteAllText(aim, "NEWER MOD"); Fails(() => e.Restore(p));
            Check(File.ReadAllText(aim) == "NEWER MOD", "Changed DLL deleted");
            File.WriteAllBytes(aim, original); e.Restore(p);
        });
        Test("other-mod-keeps-loader", p => {
            var e = Engine(); e.Install(p, false, null, false); string other = Path.Combine(p, "BepInEx", "plugins", "other.dll");
            File.WriteAllText(other, "OTHER MOD"); e.Restore(p);
            Check(File.Exists(Path.Combine(p, "winhttp.dll")) && File.Exists(other), "Shared loader or other mod lost");
            Check(!File.Exists(Path.Combine(p, WolfSetup.Engine.AimDll)), "Our mod not removed");
        });
        Test("changed-config-preserved", p => {
            var e = Engine(); e.Install(p, false, null, false);
            string config = Path.Combine(p, "BepInEx", "config", "local.operationwolf.absoluteaim.cfg");
            File.AppendAllText(config, "\n[Custom]\nKeepMe = yes\n"); e.Restore(p);
            Check(File.ReadAllText(config).Contains("KeepMe = yes"), "Custom config lost");
        });
        Test("path-escape-rejected", p => { Fails(() => WolfSetup.Engine.Inside(p, "..\\outside")); Fails(() => WolfSetup.Engine.Inside(p, @"C:\outside")); });
        Test("unsupported-build-rejected", p => { File.WriteAllText(Path.Combine(p, "OperationWolf.exe"), "test"); Fails(() => Engine().Install(p, false, null)); Check(!Directory.Exists(Path.Combine(p, "BepInEx")), "Unsupported game modified"); });
        Test("existing-journal-rejected", p => { var e = Engine(); e.Install(p, false, null, false); Fails(() => e.Install(p, false, null, false)); e.Restore(p); });
        Console.WriteLine("ALL " + passes + " TESTS PASSED");
    }
}
