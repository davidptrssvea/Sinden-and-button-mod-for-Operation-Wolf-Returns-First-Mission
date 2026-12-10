using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Virtuallyz.VRShooter.IO;

[BepInPlugin("local.operationwolf.sindenbuttons", "Operation Wolf Sinden Buttons", "1.0.0")]
[BepInProcess("OperationWolf.exe")]
public sealed class ButtonProfile : BaseUnityPlugin
{
    private Harmony harmony;
    private void Awake()
    {
        gameObject.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(gameObject);
        harmony = new Harmony("local.operationwolf.sindenbuttons");
        try
        {
            var defaults = AccessTools.DeclaredMethod(typeof(ScreenView), "GetDefaultRemappableCommands");
            var update = AccessTools.DeclaredMethod(typeof(ScreenView), "UpdateRemappedCommands");
            if (defaults == null || update == null || AccessTools.Field(typeof(ScreenView), "currentlyMappedCommands") == null)
                throw new MissingMemberException("Unsupported ScreenView");
            harmony.Patch(defaults, postfix: new HarmonyMethod(typeof(ButtonProfile), "DefaultsPostfix"));
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(ButtonProfile), "UpdatePrefix"));
            Logger.LogInfo("BUTTONS READY: optional Sinden profile. LMB shoot, RMB reload, G grenade, H medkit, Space cover/skip, Esc pause, 1-4 weapons.");
        }
        catch (Exception ex) { harmony.UnpatchSelf(); Logger.LogError("Button profile unavailable: " + ex); }
    }
    private void OnDestroy() { if (harmony != null) harmony.UnpatchSelf(); }
    private static void DefaultsPostfix(ref List<RemappableCommand> __result) { __result = Map(__result); }
    private static void UpdatePrefix(ref List<RemappableCommand> savedCommands)
    { savedCommands = Map(savedCommands); }

    // Copy both the list and value-type commands. Never mutate the saved list passed by the game.
    public static List<RemappableCommand> Map(List<RemappableCommand> input)
    {
        if (input == null) return null;
        var result = new List<RemappableCommand>(input.Count);
        foreach (var original in input)
        {
            var c = original;
            if (c.ID >= 1 && c.ID <= 13)
            {
                c.IsMouseControl = false; c.MouseControl = MouseControlEnum.Simple; c.KeyboardKeyCode = KeyCode.None;
                switch (c.ID)
                {
                    case 1: c.IsMouseControl = true; c.MouseControl = MouseControlEnum.Left; break;
                    case 2: break; // No secondary mouse grenade: right mouse belongs to reload.
                    case 3: c.KeyboardKeyCode = KeyCode.G; break;
                    case 4: c.IsMouseControl = true; c.MouseControl = MouseControlEnum.Right; break;
                    case 5: c.IsMouseControl = true; c.MouseControl = MouseControlEnum.Middle; break;
                    case 6: c.KeyboardKeyCode = KeyCode.H; break;
                    case 7: c.KeyboardKeyCode = KeyCode.Escape; break;
                    case 8: case 13: c.KeyboardKeyCode = KeyCode.Space; break;
                    case 9: c.KeyboardKeyCode = KeyCode.Alpha1; break;
                    case 10: c.KeyboardKeyCode = KeyCode.Alpha2; break;
                    case 11: c.KeyboardKeyCode = KeyCode.Alpha3; break;
                    case 12: c.KeyboardKeyCode = KeyCode.Alpha4; break;
                }
            }
            result.Add(c);
        }
        return result;
    }
}
