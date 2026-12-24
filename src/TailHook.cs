using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BepInEx.Unity.IL2CPP.Hook;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime;
using RebirthClient.Common.Visuals.Highway;

namespace StageTourVisuals
{
    /// <summary>Connects <see cref="Tails"/> to the one game function that draws a sustain. Guitar highways only.</summary>
    internal static unsafe class TailHook
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void RenderSustainFn(IntPtr self, IntPtr config, long now, IntPtr sustain, IntPtr method);

        const string Assembly = "RebirthClient.Common.dll", Space = "RebirthClient.Common.Visuals.Highway";
        const int HighwayOffset = 0x10, DroppedColor = 0x20;
        static RenderSustainFn _original, _mine; static INativeDetour _detour; static bool _off;
        static readonly Dictionary<IntPtr, HashSet<long>> Held = new Dictionary<IntPtr, HashSet<long>>();

        internal static void Install()
        {
            var method = typeof(NoteRenderer).GetMethod("RenderSustain") ?? throw new MissingMethodException("NoteRenderer.RenderSustain");
            IntPtr sustain = IL2CPP.GetIl2CppClass(Assembly, Space, "RenderSustain"), note = IL2CPP.GetIl2CppClass(Assembly, Space, "NoteRenderer");
            IntPtr config = IL2CPP.GetIl2CppNestedType(note, "RenderConfig");
            // Struct fields may be reported with the 16-byte object header in front, so they are compared relative to the first one.
            int s0 = Offset(sustain, "StartTime"), c0 = Offset(config, "LanePositions");
            Check("EndTime", Offset(sustain, "EndTime") - s0, Tails.End); Check("SustainIndex", Offset(sustain, "SustainIndex") - s0, Tails.Index);
            Check("Lane", Offset(sustain, "Lane") - s0, Tails.Lane); Check("HitState", Offset(sustain, "HitState") - s0, Tails.State);
            Check("DroppedSustainColor", Offset(config, "DroppedSustainColor") - c0, DroppedColor); Check("_highway", Offset(note, "_highway"), HighwayOffset);
            var info = (IntPtr)Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method).GetValue(null);
            _mine = Draw; _detour = INativeDetour.CreateAndApply(*(IntPtr*)info, _mine, out _original);
            Plugin.L.LogInfo("Sustain tails: steady drawing on.");
        }

        static int Offset(IntPtr type, string field)
        {
            IntPtr f = type == IntPtr.Zero ? IntPtr.Zero : IL2CPP.GetIl2CppField(type, field);
            return f == IntPtr.Zero ? throw new NotSupportedException($"{field} not found in this game version") : (int)IL2CPP.il2cpp_field_get_offset(f);
        }

        static void Check(string what, int got, int expected)
        {
            if (got != expected) throw new NotSupportedException($"this game version stores {what} differently ({got}, expected {expected})");
        }

        internal static void Watch(Highway h) { if (_detour != null) Held[h.Pointer] = new HashSet<long>(); }
        internal static void Forget(Highway h) => Held.Remove(h.Pointer);

        static void Draw(IntPtr self, IntPtr config, long now, IntPtr sustain, IntPtr method)
        {
            var how = Tails.Draw.Normal; byte* s = (byte*)sustain; UnityEngine.Color c = default;
            if (!_off && Held.Count > 0) try
            {
                if (Held.TryGetValue(*(IntPtr*)(self + HighwayOffset), out var held))
                {
                    how = Tails.Decide(s, now, held);
                    if (how == Tails.Draw.Fade)
                    {
                        if (!Settings.HideMissed.Value) how = Tails.Draw.Normal;     // the game's gray tail is wanted
                        else { int lane = s[Tails.Lane]; c = lane >= 1 && lane <= 5 ? Settings.SoftColor(Settings.LaneColor(lane - 1)) : new UnityEngine.Color(.6f, .6f, .6f, 1); }
                    }
                }
            }
            catch (Exception e) { how = Tails.Draw.Normal; _off = true; Plugin.L.LogError("Steady sustain tails turned off: " + e.Message); }
            if (how == Tails.Draw.Normal) { _original(self, config, now, sustain, method); return; }
            Tails.Render(s, (float*)((byte*)config + DroppedColor), now, how, c.r * .8f, c.g * .8f, c.b * .8f, .8f * Tails.FadeLeft(s, now), () => _original(self, config, now, sustain, method));
        }
    }
}
