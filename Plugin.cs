using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using Rewired;
using UnityEngine;
using TMPro;
using System.Collections.Generic;

// IndependentAirbrake — Nuclear Option
// Vanilla deploys the airbrake only while throttle == 0 (pull past idle). This mod gives the
// airbrake its own control (keyboard key and/or any joystick button) so it works at any throttle.
[BepInPlugin("com.local.independentairbrake", "IndependentAirbrake", "1.0.1")]
public class AirbrakePlugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;

    internal static ConfigEntry<bool> cfgEnabled;
    internal static ConfigEntry<string> cfgMode;
    internal static ConfigEntry<bool> cfgIdleAirbrake;
    internal static ConfigEntry<KeyboardShortcut> cfgKey;
    internal static ConfigEntry<string> cfgJoyName;
    internal static ConfigEntry<int> cfgJoyButton;
    internal static ConfigEntry<KeyboardShortcut> cfgBindKey;

    // Current airbrake request from the player's dedicated control.
    internal static bool brakeRequested;
    // True while the local aircraft's airbrake is actually (partly) open.
    internal static bool localBrakeOpen;
    internal static ConfigEntry<bool> cfgHudText;

    void Awake()
    {
        Log = Logger;

        cfgEnabled = Config.Bind("General", "Enabled", true, "Enable the independent airbrake control");
        cfgMode = Config.Bind("General", "Mode", "Hold",
            new ConfigDescription("Hold = airbrake out while the control is held. Toggle = press to open, press again to close.",
                new AcceptableValueList<string>("Hold", "Toggle")));
        cfgIdleAirbrake = Config.Bind("General", "AirbrakeAtIdleThrottle", false,
            "Also deploy the airbrake when throttle is at 0 (vanilla behaviour). false = airbrake only from its own control.");

        cfgHudText = Config.Bind("General", "ShowHudText", true,
            "Show AIRBRAKE in the HUD throttle gauge (where the throttle % is) while the airbrake is deployed");

        cfgKey = Config.Bind("Controls", "AirbrakeKey", new KeyboardShortcut(KeyCode.None),
            "Keyboard key for the airbrake (optional)");
        cfgJoyName = Config.Bind("Controls", "JoystickName", "",
            "Joystick (partial name, case-insensitive) that has the airbrake button. Set automatically by the bind key.");
        cfgJoyButton = Config.Bind("Controls", "JoystickButton", -1,
            "0-based button index on that joystick. -1 = no joystick button. Set automatically by the bind key.");
        cfgBindKey = Config.Bind("Controls", "BindJoystickButtonKey", new KeyboardShortcut(KeyCode.F8),
            "Press this, then press the joystick button you want to use for the airbrake (Esc cancels).");

        var harmony = new Harmony("com.local.independentairbrake");
        harmony.PatchAll();

        var go = new GameObject("IndependentAirbrake_Runtime");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<AirbrakeRunner>();

        Logger.LogInfo("IndependentAirbrake loaded.");
    }

    internal static Aircraft GetLocalAircraft()
    {
        try { return GameManager.GetLocalAircraft(out var ac) ? ac : null; }
        catch (Exception e) { LogErrorOnce("Local aircraft lookup", e); return null; }
    }

    // Mark the game version so modded clients only match with each other in multiplayer
    // (same approach SplitThrottle uses).
    [HarmonyPatch(typeof(Application), "get_version")]
    static class VersionPatch
    {
        const string MARKER = "+IndependentAirbrake";
        static void Postfix(ref string __result)
        {
            if (__result != null && !__result.Contains(MARKER)) __result += MARKER;
        }
    }

    // Reports a patch's first error and stays quiet after that, so a game update that breaks
    // something shows up in the log without flooding it every frame.
    static readonly HashSet<string> loggedErrors = new HashSet<string>();
    internal static void LogErrorOnce(string where, Exception e)
    {
        if (loggedErrors.Add(where))
            Log?.LogError($"{where} failed (logged once, later errors here are hidden): {e}");
    }

    // Looks up a patch's private game fields before Harmony applies it. If a game update renamed or
    // retyped one, log it and return false, which makes Harmony skip just that patch.
    static bool BindFields(string where, Action bind)
    {
        try { bind(); return true; }
        catch (Exception e) { LogErrorOnce(where + " setup", e); return false; }
    }

    static bool BrakeWanted(ControlInputs inputs) =>
        brakeRequested || (cfgIdleAirbrake.Value && inputs.throttle == 0f);

    // The real throttle, held while a patched game method runs with a stand-in value.
    // The default value means "nothing swapped", so Restore is always safe to call, even twice.
    struct ThrottleSwap
    {
        ControlInputs inputs;
        float realThrottle;

        public bool Active => inputs != null;

        public void Begin(ControlInputs target, bool open)
        {
            inputs = target;
            realThrottle = target.throttle;
            // 0 => brake opens; any non-zero value => brake closes.
            target.throttle = open ? 0f : 1f;
        }

        public void Restore()
        {
            if (inputs == null) return;
            inputs.throttle = realThrottle;
            inputs = null;
        }
    }

    // Airbrake.Update opens the brake while controlInputs.throttle == 0 and closes it otherwise.
    // For the local player's aircraft, feed it the dedicated airbrake control instead, restoring
    // the real throttle right after so nothing else sees the change.
    [HarmonyPatch(typeof(Airbrake), "Update")]
    static class AirbrakeUpdatePatch
    {
        static AccessTools.FieldRef<Airbrake, ControlInputs> inputsOf;
        static AccessTools.FieldRef<Airbrake, Aircraft> aircraftOf;
        static AccessTools.FieldRef<Airbrake, float> openAmountOf;
        static bool loggedOpen;

        static bool Prepare() => BindFields("Airbrake patch", () =>
        {
            inputsOf = AccessTools.FieldRefAccess<Airbrake, ControlInputs>("controlInputs");
            aircraftOf = AccessTools.FieldRefAccess<Airbrake, Aircraft>("attachedAircraft");
            openAmountOf = AccessTools.FieldRefAccess<Airbrake, float>("openAmount");
        });

        static void Prefix(Airbrake __instance, out ThrottleSwap __state)
        {
            __state = default;
            try
            {
                if (!cfgEnabled.Value) return;
                var ac = aircraftOf(__instance);
                if (ac == null || ac != GetLocalAircraft()) return;
                var inputs = inputsOf(__instance);
                if (inputs == null) return;
                __state.Begin(inputs, BrakeWanted(inputs));
            }
            catch (Exception e) { __state.Restore(); LogErrorOnce("Airbrake patch", e); }
        }

        static void Postfix(Airbrake __instance, ref ThrottleSwap __state)
        {
            if (!__state.Active) return;
            __state.Restore();
            try
            {
                bool open = openAmountOf(__instance) > 0f;
                localBrakeOpen = open;
                if (open != loggedOpen)
                {
                    loggedOpen = open;
                    Log.LogInfo(open ? "Airbrake deploying" : "Airbrake retracted");
                }
            }
            catch (Exception e) { LogErrorOnce("Airbrake patch", e); }
        }

        // Runs even when Update or another mod's patch throws, which skips the Postfix. The original
        // error still reaches the game's log; this only makes sure the real throttle comes back.
        static void Finalizer(ref ThrottleSwap __state) => __state.Restore();
    }

    // Most aircraft brake by splitting their control surfaces (ControlSurface.maxSplit > 0) rather than
    // with a separate Airbrake part. UpdateJobFields copies controlInputs.throttle into the Burst job,
    // which splits the surfaces only while that copy == 0. Feed it the airbrake control the same way.
    [HarmonyPatch(typeof(ControlSurface), "UpdateJobFields")]
    static class ControlSurfaceSplitPatch
    {
        static AccessTools.FieldRef<ControlSurface, ControlInputs> inputsOf;
        static AccessTools.FieldRef<ControlSurface, float> maxSplitOf;
        static Aircraft cachedAc;
        static ControlInputs cachedInputs;
        static bool loggedOpen;

        static bool Prepare() => BindFields("Control surface patch", () =>
        {
            inputsOf = AccessTools.FieldRefAccess<ControlSurface, ControlInputs>("controlInputs");
            maxSplitOf = AccessTools.FieldRefAccess<ControlSurface, float>("maxSplit");
        });

        static void Prefix(ControlSurface __instance, out ThrottleSwap __state)
        {
            __state = default;
            try
            {
                if (!cfgEnabled.Value) return;
                if (maxSplitOf(__instance) <= 0f) return;
                var ac = GetLocalAircraft();
                if (ac == null) return;
                if (ac != cachedAc) { cachedAc = ac; cachedInputs = ac.GetInputs(); }
                var inputs = inputsOf(__instance);
                if (inputs == null || inputs != cachedInputs) return;

                bool open = BrakeWanted(inputs);
                __state.Begin(inputs, open);

                splitBrakeOpen = open;
                splitBrakeFrame = Time.frameCount;
                if (open != loggedOpen)
                {
                    loggedOpen = open;
                    Log.LogInfo(open ? "Airbrake deploying (split control surfaces)" : "Airbrake retracted (split control surfaces)");
                }
            }
            catch (Exception e) { __state.Restore(); LogErrorOnce("Control surface patch", e); }
        }

        static void Postfix(ref ThrottleSwap __state) => __state.Restore();

        // Same safety net as the Airbrake patch: runs even when the Postfix is skipped by an error.
        static void Finalizer(ref ThrottleSwap __state) => __state.Restore();
    }

    internal static bool splitBrakeOpen;
    internal static int splitBrakeFrame = -100;
    internal static bool BrakeShowing =>
        localBrakeOpen || (splitBrakeOpen && Time.frameCount - splitBrakeFrame < 30);

    const string BRAKE_TEXT = "AIRBRAKE";

    // Vanilla writes "AIRBRAKE" into the throttle gauge based on throttle == 0. Make it follow the
    // real airbrake instead: shown whenever it is open, and not shown at idle while it is closed.
    // The game has two HUDs with separate gauges, ThrottleGauge (flat) and PhysicalThrottleGauge (3D),
    // and both use this. Returns true when the brake text just ended and the gauge must redraw itself.
    static bool UpdateBrakeText<TGauge>(TGauge gauge, HashSet<TGauge> showing, Aircraft ac, TMP_Text reading, bool atIdle)
    {
        bool active = cfgEnabled.Value && cfgHudText.Value && ac != null && ac == GetLocalAircraft();
        if (active && BrakeShowing)
        {
            if (reading != null) reading.text = BRAKE_TEXT;
            showing.Add(gauge);
            return false;
        }
        if (showing.Remove(gauge)) return true;

        // Idle text comes from either the gauge's own zero-throttle check or, on some aircraft, a
        // throttle region named "AIRBRAKE", so match on the text itself.
        if (active && atIdle && reading != null && reading.text == BRAKE_TEXT) reading.text = "0%";
        return false;
    }

    [HarmonyPatch(typeof(ThrottleGauge), "Refresh")]
    [HarmonyPriority(Priority.Last)]
    static class ThrottleGaugeAirbrakeText
    {
        static AccessTools.FieldRef<ThrottleGauge, TextMeshProUGUI> readingOf;
        static AccessTools.FieldRef<ThrottleGauge, Aircraft> aircraftOf;
        static AccessTools.FieldRef<ThrottleGauge, float> throttlePrevOf;
        static readonly HashSet<ThrottleGauge> showing = new HashSet<ThrottleGauge>();

        static bool Prepare() => BindFields("Flat HUD patch", () =>
        {
            readingOf = AccessTools.FieldRefAccess<ThrottleGauge, TextMeshProUGUI>("throttleReading");
            aircraftOf = AccessTools.FieldRefAccess<ThrottleGauge, Aircraft>("aircraft");
            throttlePrevOf = AccessTools.FieldRefAccess<ThrottleGauge, float>("throttlePrev");
        });

        static void Postfix(ThrottleGauge __instance)
        {
            try
            {
                if (UpdateBrakeText(__instance, showing, aircraftOf(__instance), readingOf(__instance), true))
                    throttlePrevOf(__instance) = -1f; // redraw the normal text next frame
            }
            catch (Exception e) { LogErrorOnce("Flat HUD patch", e); }
        }
    }

    [HarmonyPatch(typeof(PhysicalThrottleGauge), "Refresh")]
    [HarmonyPriority(Priority.Last)]
    static class PhysicalThrottleGaugeAirbrakeText
    {
        static AccessTools.FieldRef<PhysicalThrottleGauge, TextMeshPro> readingOf;
        static AccessTools.FieldRef<PhysicalThrottleGauge, Aircraft> aircraftOf;
        static AccessTools.FieldRef<PhysicalThrottleGauge, float> textThrottlePrevOf;
        static AccessTools.FieldRef<PhysicalThrottleGauge, int> lastTextModeOf;
        static readonly HashSet<PhysicalThrottleGauge> showing = new HashSet<PhysicalThrottleGauge>();

        static bool Prepare() => BindFields("3D HUD patch", () =>
        {
            readingOf = AccessTools.FieldRefAccess<PhysicalThrottleGauge, TextMeshPro>("throttleReading");
            aircraftOf = AccessTools.FieldRefAccess<PhysicalThrottleGauge, Aircraft>("aircraft");
            textThrottlePrevOf = AccessTools.FieldRefAccess<PhysicalThrottleGauge, float>("textThrottlePrev");
            lastTextModeOf = AccessTools.FieldRefAccess<PhysicalThrottleGauge, int>("lastTextMode");
        });

        static void Postfix(PhysicalThrottleGauge __instance)
        {
            try
            {
                float shown = textThrottlePrevOf(__instance);
                bool atIdle = shown >= 0f && shown <= 0.001f;
                if (UpdateBrakeText(__instance, showing, aircraftOf(__instance), readingOf(__instance), atIdle))
                {
                    lastTextModeOf(__instance) = int.MinValue; // redraw the normal text on the next refresh
                    textThrottlePrevOf(__instance) = -1f;
                }
            }
            catch (Exception e) { LogErrorOnce("3D HUD patch", e); }
        }
    }
}

public class AirbrakeRunner : MonoBehaviour
{
    bool binding;
    float bindingStarted;
    string bindMessage;
    float bindMessageUntil;
    bool toggleState;
    bool prevPressed;
    Aircraft lastAircraft;

    void Update()
    {
        try
        {
            if (AirbrakePlugin.cfgBindKey.Value.IsDown() && !binding)
            {
                binding = true;
                bindingStarted = Time.unscaledTime;
            }
            if (binding) { PollBinding(); AirbrakePlugin.brakeRequested = false; return; }

            var ac = AirbrakePlugin.GetLocalAircraft();
            if (ac != lastAircraft) { lastAircraft = ac; toggleState = false; prevPressed = false; AirbrakePlugin.localBrakeOpen = false; AirbrakePlugin.splitBrakeOpen = false; }

            bool pressed = KeyHeld() || JoyHeld();
            if (pressed && !prevPressed) AirbrakePlugin.Log.LogInfo("Airbrake control pressed");
            if (AirbrakePlugin.cfgMode.Value == "Toggle")
            {
                if (pressed && !prevPressed) toggleState = !toggleState;
                AirbrakePlugin.brakeRequested = toggleState;
            }
            else
            {
                AirbrakePlugin.brakeRequested = pressed;
            }
            prevPressed = pressed;
        }
        catch (Exception e)
        {
            AirbrakePlugin.Log?.LogWarning($"Airbrake input error: {e.Message}");
        }
    }

    static bool KeyHeld()
    {
        var k = AirbrakePlugin.cfgKey.Value;
        return k.MainKey != KeyCode.None && k.IsPressed();
    }

    static bool JoyHeld()
    {
        int idx = AirbrakePlugin.cfgJoyButton.Value;
        string name = AirbrakePlugin.cfgJoyName.Value;
        if (idx < 0 || string.IsNullOrEmpty(name) || !ReInput.isReady) return false;
        foreach (var j in ReInput.controllers.Joysticks)
        {
            if (j == null || j.name == null) continue;
            if (j.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (idx < j.buttonCount && j.GetButton(idx)) return true;
        }
        return false;
    }

    void PollBinding()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || Time.unscaledTime - bindingStarted > 10f)
        {
            binding = false;
            Flash("Airbrake bind cancelled");
            return;
        }
        if (!ReInput.isReady) return;
        foreach (var j in ReInput.controllers.Joysticks)
        {
            if (j == null) continue;
            for (int b = 0; b < j.buttonCount; b++)
            {
                if (!j.GetButtonDown(b)) continue;
                AirbrakePlugin.cfgJoyName.Value = j.name;
                AirbrakePlugin.cfgJoyButton.Value = b;
                binding = false;
                Flash($"Airbrake bound to {j.name} button {b}");
                AirbrakePlugin.Log.LogInfo($"Airbrake bound to '{j.name}' button {b}");
                return;
            }
        }
    }

    void Flash(string msg)
    {
        bindMessage = msg;
        bindMessageUntil = Time.unscaledTime + 3f;
    }

    void OnGUI()
    {
        string msg = null;
        if (binding)
            msg = $"Press the joystick button for AIRBRAKE...  (Esc to cancel, {10f - (Time.unscaledTime - bindingStarted):0}s)";
        else if (bindMessage != null && Time.unscaledTime < bindMessageUntil)
            msg = bindMessage;
        if (msg == null) return;

        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        float w = 560, h = 40;
        GUI.Box(new Rect((Screen.width - w) / 2f, Screen.height * 0.2f, w, h), msg, style);
    }
}
