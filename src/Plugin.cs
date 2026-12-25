using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using RebirthClient.Common.Visuals.Highway;

namespace StageTourVisuals
{
    [BepInPlugin("local.stagetour.visuals", "Stage Tour Visuals", "0.9.10")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource L;
        public override void Load()
        {
            L = Log;
            Settings.Bind(Config);
            new Harmony("local.stagetour.visuals").PatchAll(typeof(Patches));
            if (Settings.Steady.Value) Try("Steady sustains", TailHook.Install);
            L.LogInfo("Ready. Five-fret guitar only; visuals only.");
        }

        /// <summary>Runs one feature. A failure is logged and never reaches the game.</summary>
        internal static bool Try(string what, Action a)
        {
            try { a(); return true; }
            catch (Exception e) { L.LogError($"{what} turned off: {e.GetType().Name}: {e.Message}\n{e.StackTrace}"); return false; }
        }
    }

    // Unity lifecycle methods only. TailHook adds one drawing function. No timing, input, scoring or note-engine method is patched.
    internal static class Patches
    {
        [HarmonyPatch(typeof(Highway), nameof(Highway.Awake)), HarmonyPrefix]
        static void Awake(Highway __instance) => Plugin.Try("Setup", () => Controller.OnAwake(__instance));

        [HarmonyPatch(typeof(Highway), nameof(Highway.LateUpdate)), HarmonyPostfix]
        static void LateUpdate(Highway __instance) => Controller.OnLateUpdate(__instance);

        [HarmonyPatch(typeof(Highway), nameof(Highway.OnDestroy)), HarmonyPrefix]
        static void OnDestroy(Highway __instance) => Plugin.Try("Cleanup", () => Controller.OnDestroy(__instance));
    }
}
