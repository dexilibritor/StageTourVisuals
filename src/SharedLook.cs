using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RebirthClient.Common.Visuals.Highway;
using UnityEngine;

namespace StageTourVisuals
{
    /// <summary>In-memory changes to shared materials and the color table. All undone when the last guitar highway closes.</summary>
    internal static class SharedLook
    {
        static readonly List<Action> Undo = new List<Action>();
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        const string ButtonsTex = "_SampleTexture2D_1895f5e8a8e84ca099d5b6959d2135fc_Texture_1_Texture2D";

        internal static void Apply()
        {
            Revert();
            if (Settings.Notes.Value) Plugin.Try("Color table", ColorTable);
            if (Settings.HideMissed.Value) Plugin.Try("Missed sustains", HideMissedSustains);
            // Drawn while the song loads, so nothing hitches once notes arrive.
            if (Settings.Deep.Value) Plugin.Try("Fret art", () => { for (int i = 0; i < 5; i++) { Rig.FretTexture(Settings.LaneColor(i), i - 2, 0); Rig.FretTexture(Settings.LaneColor(i), i - 2, 1); } });
            if (Settings.Deep.Value && Settings.Fire.Value != FlameLook.Off) Plugin.Try("Flame art", Rig.LoadFlames);
            if (Settings.HitFlame) Plugin.Try("Hit flame art", Rig.LoadBurst);
            var mats = Resources.FindObjectsOfTypeAll(Il2CppType.Of<Material>());
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i].TryCast<Material>(); if (m == null) continue;
                string n = m.name;
                if (n == "NotesMaterial" && Settings.Notes.Value) Plugin.Try("Note texture", () => Swap(m, "_MainTex", 1024, Settings.Solid.Value ? .2f : .6f, Settings.Solid.Value, Settings.Soft));
                else if (n == "Fret" && Settings.Frets.Value && m.HasProperty("_PressedTex"))
                    Plugin.Try("Fret textures", () => { Swap(m, "_MainTex", 512, .4f); Swap(m, "_PressedTex", 512, .4f); });
                else if (n == "Highway_buttons_Mat" && Settings.Frets.Value) Plugin.Try("Fret rims", () => Swap(m, ButtonsTex, 2048, .3f));
            }
        }

        internal static void Revert()
        {
            for (int i = Undo.Count - 1; i >= 0; i--) { try { Undo[i](); } catch (Exception e) { Plugin.L.LogWarning("Undo step skipped: " + e.Message); } }
            Undo.Clear();
        }

        static void ColorTable()
        {
            var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<HighwayColorConfig>());
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i].TryCast<HighwayColorConfig>(); if (c == null) continue;
                Color g = c.Green, r = c.Red, y = c.Yellow, b = c.Blue, o = c.Orange;
                Undo.Add(() => { if (c == null) return; c.Green = g; c.Red = r; c.Yellow = y; c.Blue = b; c.Orange = o; });
                c.Green = Settings.SoftColor(Settings.LaneColor(0)); c.Red = Settings.SoftColor(Settings.LaneColor(1)); c.Yellow = Settings.SoftColor(Settings.LaneColor(2));
                c.Blue = Settings.SoftColor(Settings.LaneColor(3)); c.Orange = Settings.SoftColor(Settings.LaneColor(4));
            }
            Plugin.L.LogInfo($"Color table updated ({all.Length}).");
        }

        /// <summary>Points the "dropped sustain" color at the table's transparent entry. The sustain shader multiplies its alpha by this color's alpha.</summary>
        static void HideMissedSustains()
        {
            var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<HighwayColorConfig>());
            int done = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i].TryCast<HighwayColorConfig>(); if (c == null) continue;
                if (c.Black.a > .001f) { Plugin.L.LogWarning("No transparent color in the table; missed sustains left as they are."); continue; }
                var old = c._droppedSustain;
                Undo.Add(() => { if (c != null) c._droppedSustain = old; });
                c._droppedSustain = HighwayColor.Black; done++;
            }
            Plugin.L.LogInfo($"Missed sustain trails hidden ({done}).");
        }

        static void Swap(Material m, string prop, int maxSize, float detail, bool fill = false, float soften = 0)
        {
            var src = m.GetTexture(prop);
            if (src == null) { Plugin.L.LogWarning($"{m.name}.{prop} is empty; skipped."); return; }
            if (src.name.StartsWith("STV_", StringComparison.Ordinal)) return;
            var made = Build(src, maxSize, detail, fill, soften);
            Undo.Add(() => { if (m != null && src != null) m.SetTexture(prop, src); });
            m.SetTexture(prop, made);
        }

        static Texture2D Build(Texture src, int maxSize, float detail, bool fill, float soften)
        {
            string key = src.name + (fill ? "|solid" : "") + "|" + soften;
            var tgt = new float[15];
            for (int i = 0; i < 5; i++) { var c = Settings.LaneColor(i); tgt[i * 3] = c.r; tgt[i * 3 + 1] = c.g; tgt[i * 3 + 2] = c.b; key += "|" + Settings.Lane[i].Value; }
            if (Cache.TryGetValue(key, out var hit) && hit != null) return hit;

            float k = Math.Min(1f, maxSize / (float)Math.Max(src.width, src.height));
            int w = Math.Max(1, (int)(src.width * k)), h = Math.Max(1, (int)(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }

            Color32[] cols = tex.GetPixels32();
            var px = new byte[cols.Length * 4];
            for (int i = 0; i < cols.Length; i++) { var c = cols[i]; px[i * 4] = c.r; px[i * 4 + 1] = c.g; px[i * 4 + 2] = c.b; px[i * 4 + 3] = c.a; }
            byte[] orig = fill ? (byte[])px.Clone() : null;
            var rep = Recolor.Apply(px, w, h, tgt, 1f, detail);
            if (fill) rep.Filled = Recolor.FillBands(px, orig, w, h, tgt, rep.PeakHue);
            Recolor.Soften(px, soften);
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(px[i * 4], px[i * 4 + 1], px[i * 4 + 2], px[i * 4 + 3]);
            tex.SetPixels32(new Il2CppStructArray<Color32>(cols));
            tex.Apply(true, false);
            tex.name = "STV_" + src.name;
            tex.wrapMode = src.wrapMode; tex.filterMode = FilterMode.Trilinear; tex.anisoLevel = 16;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = tex;
            Plugin.L.LogInfo($"{src.name} {w}x{h}: hues G{rep.PeakHue[0]:0} R{rep.PeakHue[1]:0} Y{rep.PeakHue[2]:0} B{rep.PeakHue[3]:0} O{rep.PeakHue[4]:0}; pixels {string.Join("/", rep.Pixels)}; changed {rep.Changed}, filled {rep.Filled}");
            return tex;
        }
    }
}
