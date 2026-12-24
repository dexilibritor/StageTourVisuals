using System;
using System.Collections.Generic;
using RebirthClient.Common.Visuals.Highway;
using UnityEngine;

namespace StageTourVisuals
{
    internal static class Controller
    {
        static readonly Dictionary<IntPtr, Rig> Rigs = new Dictionary<IntPtr, Rig>();

        static bool IsGuitar(Highway h) => h.gameObject.name.StartsWith("Highway2_Guitar", StringComparison.Ordinal);

        internal static void OnAwake(Highway h)
        {
            if (!IsGuitar(h)) return;
            if (Rigs.Count == 0) { Settings.Reload(); if (!Settings.Enabled.Value) return; SharedLook.Apply(); }
            else if (!Settings.Enabled.Value) return;
            Rigs[h.Pointer] = new Rig(h); TailHook.Watch(h);
        }

        internal static void OnLateUpdate(Highway h)
        {
            if (Rigs.Count == 0 || !Rigs.TryGetValue(h.Pointer, out var r) || r.Failed) return;
            try { r.Tick(); }
            catch (Exception e) { r.Failed = true; Plugin.L.LogError($"Live effects stopped for this song: {e}"); }
        }

        internal static void OnDestroy(Highway h)
        {
            if (!Rigs.Remove(h.Pointer, out var r)) return;
            TailHook.Forget(h); r.Dispose();
            if (Rigs.Count == 0) SharedLook.Revert();
        }
    }
}
