using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using Virtuallyz.VRShooter.IO;

[BepInPlugin(Id, "Operation Wolf Sinden Aim", "1.1.0")]
[BepInProcess("OperationWolf.exe")]
public sealed class AbsoluteAim : BaseUnityPlugin
{
    public const string Id = "local.operationwolf.absoluteaim";
    private static AbsoluteAim instance;
    private static ConfigEntry<bool> enabledSetting;
    private static ConfigEntry<bool> diagnostics;
    private static ConfigEntry<bool> rawEnabled;
    private static RawMouseReader rawMouse;
    private static float nextHookCheck;
    private static uint rawAge;
    private static long rawSamples;
    private static string inputSource = "cursor";
    private static bool rawHookFailed;
    private static Harmony harmony;
    private static CursorLockMode requestedLock;
    private static bool lastEnabled;
    private static readonly uint processId = (uint)Process.GetCurrentProcess().Id;
    private static readonly HashSet<int> seenControllers = new HashSet<int>();
    private static float nextDiagnostic;
    private static bool failed;

    private static bool Active { get { return !failed && enabledSetting != null && enabledSetting.Value; } }

    private void Awake()
    {
        instance = this;
        // Keep the mod host out of scene cleanup and across level changes.
        gameObject.hideFlags = HideFlags.HideAndDontSave;
        UnityEngine.Object.DontDestroyOnLoad(gameObject);
        enabledSetting = Config.Bind("General", "Enabled", true, "Absolute screen aiming for player 1. F8 toggles this while playing.");
        diagnostics = Config.Bind("General", "Diagnostics", false, "Log aim coordinates once per second for troubleshooting.");
        rawEnabled = Config.Bind("General", "RawInput", true, "Read absolute WM_INPUT from the Sinden device. Menus keep normal mouse input.");
        string filter = Config.Bind("General", "DeviceFilter", "VID_16C0&PID_0F38", "Substring of the raw mouse HID path. Default is the connected Sinden gun.").Value;
        if (String.IsNullOrEmpty(filter)) filter = "VID_16C0&PID_0F38";
        rawMouse = new RawMouseReader(processId, filter, delegate(string message) { Logger.LogInfo(message); });
        requestedLock = Cursor.lockState;
        lastEnabled = Active;
        harmony = new Harmony(Id);
        try
        {
            // Validate every method before applying anything; fail back to the original game on incompatibility.
            var targets = new List<MethodInfo>();
            foreach (Type t in new[] { typeof(ScreenDuckHunt_InOutSystem), typeof(ScreenMouseLook_InOutSystem) })
            {
                foreach (string name in new[] { "ResetCursorNormalState", "UnlockCursor", "get_IsCursorUnlocked" })
                {
                    MethodInfo method = AccessTools.DeclaredMethod(t, name);
                    if (method == null) throw new MissingMethodException(t.FullName, name);
                    targets.Add(method);
                }
            }
            MethodInfo aim = AccessTools.DeclaredMethod(typeof(CursorMouseMove), "Mouse2DUpdate");
            if (aim == null) throw new MissingMethodException("CursorMouseMove.Mouse2DUpdate");
            foreach (string field in new[] { "PCCamera", "Cursor2DPos", "LastDistanceFromScreen", "viewportController" })
                if (AccessTools.Field(typeof(CursorMouseMove), field) == null) throw new MissingFieldException(field);
            foreach (MethodInfo method in targets)
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(AbsoluteAim), "CursorTranspiler"));
            harmony.Patch(aim, prefix: new HarmonyMethod(typeof(AbsoluteAim), "AimPrefix"),
                transpiler: new HarmonyMethod(typeof(AbsoluteAim), "CursorTranspiler"));
            Logger.LogInfo("READY: Sinden Aim 1.1.0; 7 hooks installed. Direct absolute aiming, no DemulShooter. F8 toggles.");
        }
        catch (Exception ex)
        {
            failed = true;
            harmony.UnpatchSelf();
            Logger.LogError("Mod not installed: this game build is incompatible. Original controls retained. " + ex);
        }
    }

    private void Start()
    {
        Logger.LogInfo("Unity Start: absolute-aim host is active.");
    }

    private void Update()
    {
        if (failed) return;
        if (rawEnabled.Value && !rawHookFailed && Time.unscaledTime >= nextHookCheck)
        {
            nextHookCheck = Time.unscaledTime + 1f;
            try { rawMouse.EnsureHook(GetForegroundWindow()); }
            catch (Exception ex) { rawHookFailed = true; Logger.LogWarning("Raw-input observation unavailable; keeping cursor fallback. " + ex.Message); }
        }
        if (Input.GetKeyDown(KeyCode.F8))
        {
            enabledSetting.Value = !enabledSetting.Value;
            Config.Save();
        }
        if (lastEnabled != Active)
        {
            lastEnabled = Active;
            ApplyCursor();
            Logger.LogInfo("Absolute aim " + (Active ? "ON" : "OFF"));
        }
    }

    private void LateUpdate()
    {
        if (Active && Application.isFocused && requestedLock == CursorLockMode.Locked)
        {
            // Confine without centering: do not click another window when aiming at an edge.
            if (Cursor.lockState != CursorLockMode.Confined) Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = false;
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!Active) return;
        if (focused) ApplyCursor();
        else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (diagnostics.Value) Logger.LogInfo("Game focus: " + focused);
    }

    private void OnDestroy()
    {
        Logger.LogInfo("Absolute-aim host destroyed; restoring original methods.");
        if (rawMouse != null) rawMouse.Dispose();
        if (harmony != null) harmony.UnpatchSelf();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public static void SetRequestedLock(CursorLockMode mode)
    {
        requestedLock = mode;
        ApplyCursor();
        if (diagnostics.Value) instance.Logger.LogInfo("Cursor mode: " + mode);
    }

    public static CursorLockMode GetRequestedLock()
    {
        return Active ? requestedLock : Cursor.lockState;
    }

    private static void ApplyCursor()
    {
        Cursor.lockState = Active ? (requestedLock == CursorLockMode.Locked && Application.isFocused ? CursorLockMode.Confined : CursorLockMode.None) : requestedLock;
        Cursor.visible = !Active || requestedLock != CursorLockMode.Locked;
    }

    private static IEnumerable<CodeInstruction> CursorTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo setter = AccessTools.PropertySetter(typeof(Cursor), "lockState");
        MethodInfo getter = AccessTools.PropertyGetter(typeof(Cursor), "lockState");
        int replacements = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(setter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(AbsoluteAim), "SetRequestedLock");
                replacements++;
            }
            else if (instruction.Calls(getter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(AbsoluteAim), "GetRequestedLock");
                replacements++;
            }
            yield return instruction;
        }
        if (replacements != 1) throw new InvalidOperationException("Unexpected cursor code: " + replacements + " calls.");
    }

    private static bool AimPrefix(CursorMouseMove __instance, Camera ___PCCamera,
        ref Vector3 ___Cursor2DPos, float ___LastDistanceFromScreen, Animator ___viewportController)
    {
        if (seenControllers.Add(__instance.GetInstanceID()))
            instance.Logger.LogInfo("Aim controller: " + __instance.name);
        if (!Active || requestedLock != CursorLockMode.Locked || __instance.name != "MainController") return true;
        if (!___PCCamera || !__instance.Target || !Application.isFocused) return false;

        Vector3 screenPoint;
        if (!TryReadPosition(out screenPoint)) return false;
        ___Cursor2DPos = new Vector3(screenPoint.x - Screen.width * 0.5f, screenPoint.y - Screen.height * 0.5f, 1f);
        // The game uses a near-plane target for its reticle and a distant target for weapon aim.
        // Update both from the same absolute point, with no speed, acceleration or frame-time factor.
        screenPoint.z = 1f;
        __instance.Target.transform.position = ___PCCamera.ScreenToWorldPoint(screenPoint);
        __instance.transform.localRotation = Quaternion.identity;
        if (___viewportController)
        {
            Vector3 viewport = ___PCCamera.ScreenToViewportPoint(screenPoint);
            ___viewportController.SetFloat("Viewport_X", viewport.x);
            ___viewportController.SetFloat("Viewport_Y", viewport.y);
            ___viewportController.SetBool("isRight", __instance.isRight);
            ___viewportController.SetBool("isLongWeapon", __instance.isLongWeapon);
        }
        screenPoint.z = ___LastDistanceFromScreen;
        __instance.GetForceTarget().transform.position = ___PCCamera.ScreenToWorldPoint(screenPoint);
        if (diagnostics.Value && Time.unscaledTime >= nextDiagnostic)
        {
            nextDiagnostic = Time.unscaledTime + 1f;
            Vector3 actual = ___PCCamera.WorldToScreenPoint(__instance.GetForceTarget().transform.position);
            instance.Logger.LogInfo(String.Format("AIM input=({0:F1},{1:F1}) projected=({2:F1},{3:F1}) screen={4}x{5} lock={6} source={7} ageMs={8} samples={9}",
                screenPoint.x, screenPoint.y, actual.x, actual.y, Screen.width, Screen.height, Cursor.lockState, inputSource, rawAge, rawSamples));
        }
        return false;
    }

    private static bool TryReadPosition(out Vector3 position)
    {
        position = Vector3.zero;
        IntPtr window = GetForegroundWindow();
        uint owner;
        GetWindowThreadProcessId(window, out owner);
        if (owner != processId) return false;
        NativePoint point;
        NativeRect rect;
        point = new NativePoint();
        bool hasRaw = rawEnabled.Value && rawMouse.TryGetDesktopPosition(out point.X, out point.Y, out rawAge, out rawSamples);
        inputSource = hasRaw ? "Sinden-WM_INPUT" : "cursor-fallback";
        if (!hasRaw && !GetCursorPos(out point)) return false;
        if (!ScreenToClient(window, ref point) || !GetClientRect(window, out rect)) return false;
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return false;
        position = new Vector3(Mathf.Clamp01((float)point.X / width) * Screen.width,
            (1f - Mathf.Clamp01((float)point.Y / height)) * Screen.height, 1f);
        return true;
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ScreenToClient(IntPtr window, ref NativePoint point);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetClientRect(IntPtr window, out NativeRect rect);
}
