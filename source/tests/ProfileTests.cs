using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
using Virtuallyz.VRShooter.IO;
public static class ProfileTests
{
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e)
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            foreach (string dir in args) { string p = Path.Combine(dir, name); if (File.Exists(p)) return Assembly.LoadFrom(p); }
            return null;
        };
        Run();
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run()
    {
        var source = new List<RemappableCommand>();
        for (int id = 1; id <= 17; id++) source.Add(new RemappableCommand { ID = id, GroupID = 7, localizationKey = "keep", IsMappedToGamepad = true, KeyboardKeyCode = KeyCode.Z });
        var mapped = ButtonProfile.Map(source);
        if (System.Object.ReferenceEquals(source, mapped)) throw new Exception("Input list mutated");
        var keys = new[] { KeyCode.None, KeyCode.None, KeyCode.G, KeyCode.None, KeyCode.None, KeyCode.H, KeyCode.Escape, KeyCode.Space, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Space };
        for (int i = 0; i < 17; i++)
        {
            if (source[i].KeyboardKeyCode != KeyCode.Z) throw new Exception("Saved input mutated");
            if (mapped[i].GroupID != 7 || !mapped[i].IsMappedToGamepad || mapped[i].localizationKey != "keep") throw new Exception("Metadata/gamepad changed");
            if (mapped[i].KeyboardKeyCode != (i < 13 ? keys[i] : KeyCode.Z)) throw new Exception("Wrong key ID " + (i + 1));
        }
        if (mapped[0].MouseControl != MouseControlEnum.Left || !mapped[0].IsMouseControl || mapped[3].MouseControl != MouseControlEnum.Right || !mapped[3].IsMouseControl || mapped[4].MouseControl != MouseControlEnum.Middle) throw new Exception("Wrong mouse mapping");
        if (mapped[1].IsMouseControl || mapped[1].KeyboardKeyCode != KeyCode.None) throw new Exception("Grenade/reload conflict");
        if (ButtonProfile.Map(null) != null) throw new Exception("Null behavior changed");
        Console.WriteLine("PASS real game command types: all 13 actions, 4 menu actions preserved, saved list untouched, gamepad metadata preserved.");
        var defaults = AccessTools.DeclaredMethod(typeof(ScreenView), "GetDefaultRemappableCommands");
        var update = AccessTools.DeclaredMethod(typeof(ScreenView), "UpdateRemappedCommands");
        var field = AccessTools.Field(typeof(ScreenView), "currentlyMappedCommands");
        var harmony = new Harmony("wolfsetup.tests");
        try
        {
            harmony.Patch(defaults, postfix: new HarmonyMethod(typeof(ButtonProfile), "DefaultsPostfix"));
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(ButtonProfile), "UpdatePrefix"));
            var view = (ScreenView)FormatterServices.GetUninitializedObject(typeof(ScreenView));
            var initial = (List<RemappableCommand>)defaults.Invoke(view, null);
            if (initial.Find(c => c.ID == 3).KeyboardKeyCode != KeyCode.G) throw new Exception("Default hook not applied");
            update.Invoke(view, new object[] { source });
            var applied = (List<RemappableCommand>)field.GetValue(view);
            if (applied.Find(c => c.ID == 9).KeyboardKeyCode != KeyCode.Alpha1 || applied.Find(c => c.ID == 13).KeyboardKeyCode != KeyCode.Space) throw new Exception("Saved mapping hook not applied");
            if (source[8].KeyboardKeyCode != KeyCode.Z) throw new Exception("Game save argument changed");
            Console.WriteLine("PASS Harmony hooks against actual ScreenView methods: default and saved controls overridden, saved argument unchanged.");
        }
        finally { harmony.UnpatchSelf(); }
    }
}
