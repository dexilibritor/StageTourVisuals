using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;

namespace StageTourVisuals
{
    public enum FretLook { Rim, Arcade, Glass }
    public enum HitLook { Pulse, Sparks, Flame }
    public enum Preset { Subtle, Standard, Intense }

    internal static class Settings
    {
        static ConfigFile _file;
        internal static ConfigEntry<bool> Enabled, Notes, Frets, Board, Edges, Hits, Spill, Glow, Deep, Solid, HideMissed, Steady, Through;
        internal static ConfigEntry<Preset> Level;
        internal static ConfigEntry<float> Softness, FireSpeed, HitFireSpeed, HitPunch;
        internal static ConfigEntry<HitLook> HitStyle;
        internal static ConfigEntry<FretLook> Style;
        internal static ConfigEntry<FlameLook> Fire;
        internal static readonly ConfigEntry<string>[] Lane = new ConfigEntry<string>[5];
        static readonly string[] Names = { "Green", "Red", "Yellow", "Blue", "Orange" };
        static readonly string[] Defaults = { "#12E05A", "#FF2E2E", "#FFD91A", "#1FA2FF", "#FF7A14" };

        internal static void Bind(ConfigFile f)
        {
            _file = f;
            Enabled = f.Bind("General", "Enabled", true, "Master switch. Changes are picked up when the next song starts.");
            Level = f.Bind("General", "Preset", Preset.Standard, "Overall effect strength.");
            Notes = f.Bind("Features", "NoteColors", true, "Richer, evened-out note and sustain colors.");
            Frets = f.Bind("Features", "FretColors", true, "Matching colors on the fret buttons.");
            Board = f.Bind("Features", "Fretboard", true, "Darker, cooler, glossier fretboard.");
            Edges = f.Bind("Features", "EdgeLights", true, "Slim edge lights that react to streak and Stage Power.");
            Hits = f.Bind("Features", "HitEffects", true, "Custom note-hit effect. false = the game's original effect.");
            HitStyle = f.Bind("Features", "HitStyle", HitLook.Flame, "Flame = a quick, low burst of fire (needs DeepFrets, otherwise Pulse is used). Pulse = clean expanding ring and soft glow, no sparks. Sparks = the game's sparks, made stronger.");
            HitFireSpeed = f.Bind("Features", "HitFlameSpeed", 3f, new ConfigDescription("Speed of the flame burst on note hits when HitStyle = Flame. 3 = default, about 0.4 seconds. 4 = about 0.3 seconds. Higher = quicker and shorter. Changes are picked up when the next song starts.", new AcceptableValueRange<float>(1f, 6f)));
            HitPunch = f.Bind("Features", "HitFlamePunch", 2f, new ConfigDescription("Impact of the flame on note hits when HitStyle = Flame: how strongly it flashes white-hot at the start. 0 = none, 1 = softer, 2 = default and strongest. Changes are picked up when the next song starts.", new AcceptableValueRange<float>(0f, 2f)));
            Softness = f.Bind("Features", "NoteSoftness", 1f, "How much notes and sustains are toned down. 0 = the brighter look from 0.9.0, 1 = slightly softer, 2 = softest.");
            Glow = f.Bind("Features", "FretGlow", true, "Lane-colored glow around each fret; brighter when held or hit.");
            Style = f.Bind("Features", "FretStyle", FretLook.Glass, "Rim = bright rim around a darker glass center. Arcade = solid glossy button. Glass = bright rim around see-through tinted glass. Needs DeepFrets.");
            Solid = f.Bind("Features", "SolidNotes", true, "Fills the dark patch on notes with solid lane color. Needs NoteColors.");
            Deep = f.Bind("Features", "DeepFrets", true, "Rendered molded frets with dark metal frames that follow the game's button motion.");
            Spill = f.Bind("Features", "LaneLight", true, "Soft lane-colored beam on the board when a fret is held or a note is hit.");
            HideMissed = f.Bind("Features", "HideMissedSustains", true, "Hide the gray tail of a sustain whose note was missed. If you hit the note but let go early, the rest fades out quickly.");
            Steady = f.Bind("Features", "SteadySustains", true, "Keep drawing a sustain to its real end when the game counts it as complete slightly early. Restart the game after changing this.");
            Fire = f.Bind("Features", "SustainFlame", FlameLook.Lively, "Small symmetric flame in the button while a sustain is held. Smooth = one tongue. Crown = three points. Lively = more movement. Needs DeepFrets.");
            FireSpeed = f.Bind("Features", "SustainFlameSpeed", 2.5f, new ConfigDescription("Sustain Hold Flame Animation Speed. 2.5 = default, 1 = the slower speed from 0.9.8, 0.5 = slowest, 3 = fastest. Only affects the flame shown while a sustain is held. Changes are picked up when the next song starts.", new AcceptableValueRange<float>(.5f, 3f)));
            Through = f.Bind("Features", "SustainThroughFret", true, "While a sustain is held, its beam runs on through the raised button. Needs DeepFrets.");
            for (int i = 0; i < 5; i++) Lane[i] = f.Bind("Colors", Names[i], Defaults[i], "Lane color as #RRGGBB.");
        }

        internal static void Reload() => _file.Reload();
        internal static float Power => Level.Value == Preset.Subtle ? .55f : Level.Value == Preset.Intense ? 1.5f : 1f;

        internal static Color LaneColor(int i)
        {
            if (!TryHex(Lane[i].Value, out var c)) { Plugin.L.LogWarning($"Bad color '{Lane[i].Value}' for {Names[i]}, using the default."); TryHex(Defaults[i], out c); }
            return c;
        }

        internal static float Soft => float.IsNaN(Softness.Value) ? 1 : Math.Max(0, Math.Min(2, Softness.Value));

        internal static float FlameSpeed => float.IsNaN(FireSpeed.Value) ? 2.5f : Math.Max(.5f, Math.Min(3, FireSpeed.Value));

        internal static float HitFlameSpeed => float.IsNaN(HitFireSpeed.Value) ? 3 : Math.Max(1, Math.Min(6, HitFireSpeed.Value));

        internal static float Punch => !HitFlame || float.IsNaN(HitPunch.Value) ? 0 : Math.Max(0, Math.Min(2, HitPunch.Value));

        /// <summary>Flames on note hits, in place of the ring.</summary>
        internal static bool HitFlame => Hits.Value && Deep.Value && HitStyle.Value == HitLook.Flame;

        /// <summary>Color used by sustains: the lane color, toned down.</summary>
        internal static Color SoftColor(Color c) { Recolor.SoftenColor(ref c.r, ref c.g, ref c.b, Soft); return c; }

        static bool TryHex(string s, out Color c)
        {
            c = new Color(1, 1, 1, 1); s = (s ?? "").Trim().TrimStart('#');
            if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
            c = new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f, 1); return true;
        }
    }
}
