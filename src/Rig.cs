using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RebirthClient.Common.Visuals.Highway;
using RebirthClient.Common.Visuals.Particles;
using UnityEngine;

namespace StageTourVisuals
{
    /// <summary>Everything attached to one guitar highway. It is all destroyed with that highway.</summary>
    internal sealed class Rig
    {
        /// <summary>One flat light on the board. Hidden completely whenever its level is zero.</summary>
        sealed class Light2D
        {
            public Material Mat; public MeshRenderer R; public Transform T; bool _on = true; float _last = -1;
            public void Set(Color lane, float level)
            {
                bool on = level > .003f;
                if (on != _on) { _on = on; R.enabled = on; }
                if (on && Math.Abs(level - _last) > .002f) Mat.SetColor("_BaseColor", Lit(lane, level));
                _last = level;
            }
        }

        sealed class LaneFx
        {
            public Fret F; public Color Color; public bool Ready; public float Hit01, Press01, Age = 9, Even = 1;
            public Light2D Halo, Fill, Flash, Beam, Ring, Bloom, Up, Rest, BeamIn, BeamCore, BeamShade, Fire, FireCore; public Transform Cap; public float Rise, Hold01, Clock, Punch; public int Shape; public Light2D Burst, BurstCore; public Mesh BurstMesh, BurstCoreMesh; public Mesh FireMesh, FireCoreMesh;
            public readonly List<ParticleSystem> Hit = new List<ParticleSystem>(); public readonly List<float> Last = new List<float>();
            public readonly List<ParticleSystem> Hold = new List<ParticleSystem>();
        }

        readonly Highway _h; readonly float _p;
        readonly List<LaneFx> _lanes = new List<LaneFx>();
        readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>();
        Light2D _edgeL, _edgeR; Texture2D _haloTex, _fillTex, _beamTex, _ringTex, _bloomTex, _floorTex; bool _ready; float _nextHud, _streak, _kick; Color _edgeCol = new Color(.16f, .48f, 1f, 1); float _edgeLvl;
        internal bool Failed;

        internal Rig(Highway h) { _h = h; _p = Settings.Power; }

        internal void Tick()
        {
            if (!_ready)
            {
                if (!_h._initialized) return;
                _ready = true;
                if (Settings.Board.Value) Plugin.Try("Fretboard", Board);
                if (Settings.Edges.Value) Plugin.Try("Edge lights", Edges);
                Plugin.Try("Frets", Frets);
                Plugin.L.LogInfo($"Highway ready: {_lanes.Count} frets, preset {Settings.Level.Value}.");
            }
            float dt = Time.unscaledDeltaTime;
            foreach (var l in _lanes) TickLane(l, dt);
            if (_edgeL != null) TickEdge(dt);
        }

        void TickLane(LaneFx l, float dt)
        {
            if (!l.F.gameObject.activeInHierarchy) return;      // the unused left/right-handed set
            if (!l.Ready) { l.Ready = true; SetupLane(l); return; }
            bool hit = false, hold = false;
            for (int i = 0; i < l.Hit.Count; i++)
            {
                var ps = l.Hit[i]; float t = ps.isPlaying ? ps.time : float.MaxValue;
                if (t < l.Last[i]) hit = true;   // the game (re)started this effect
                l.Last[i] = t;
            }
            for (int i = 0; i < l.Hold.Count && !hold; i++) hold = l.Hold[i].isPlaying;
            if (hit && l.Burst != null) l.Shape = (l.Shape + 1 + (int)(Time.unscaledTime * 1000) % 3) & 3;      // never the same burst twice in a row
            if (hit) l.Punch = Settings.Punch * (.5f + .5f * Math.Min(1, l.Age / .25f));       // calmer on fast repeats, so incoming notes stay readable
            l.Age = hit ? 0 : l.Age + dt; float flash = l.Punch > 0 ? l.Punch * Flame.Flash(l.Age) : 0;
            if (hit) { l.Hit01 = 1; _kick = Math.Min(1, _kick + .35f); }
            else l.Hit01 = Math.Max(hold ? .45f : 0, l.Hit01 * (float)Math.Exp(-dt / .085f));
            if (l.Hit01 < .004f) l.Hit01 = 0;
            float want = l.F._pressed ? 1 : 0;
            l.Press01 += (want - l.Press01) * (1 - (float)Math.Exp(-dt / (want > 0 ? .012f : .06f)));

            float h = l.Hit01, p = l.Press01;
            l.Halo?.Set(l.Color, l.Even * ((l.Up != null ? .35f + .65f * p : .50f + .50f * p) * Math.Min(1.15f, .6f + .4f * _p) + .60f * h * _p));
            l.Fill?.Set(l.Color, ((Settings.Deep.Value ? .30f * p : .03f + .27f * p) + .55f * h * _p) * (1 - .65f * l.Hold01));      // dimmer glass while a sustain beam runs through it
            l.Flash?.Set(new Color(1, 1, 1, 1), .35f * h * h * _p + .40f * flash);
            l.Beam?.Set(l.Color, .08f * p + .34f * h * _p + .30f * flash);
            if (l.Up != null)
            {
                float y = Math.Max(0, Math.Min(1.4f, (l.Cap.localPosition.y - RestY) / RiseHeight)); l.Rise = y;
                bool show = y > .02f; if (l.Up.R.enabled != show) l.Up.R.enabled = show;
                if (show) l.Up.Mat.SetColor("_BaseColor", new Color(1, 1, 1, Smooth(Math.Min(1, y / .55f))));
                // See-through frets: the resting one must be gone by the time the raised one is up, or it would show inside it.
                if (l.Rest != null) { float left = 1 - Smooth(Math.Max(0, Math.Min(1, (y - .15f) / .40f))); if (l.Rest.R.enabled != left > .01f) l.Rest.R.enabled = left > .01f; l.Rest.Mat.SetColor("_BaseColor", new Color(1, 1, 1, left)); }
                var lifted = new Vector3(0, Math.Min(1, y) * CapRise, 0);
                if (l.Fill != null) l.Fill.T.localPosition = lifted;
                if (l.Flash != null) l.Flash.T.localPosition = lifted;
            }
            if (l.BeamIn != null || l.Fire != null || l.Burst != null)
            {
                // Follows the game's own hold effect, so it is there exactly as long as the sustain is.
                l.Hold01 += ((hold ? 1 : 0) - l.Hold01) * (1 - (float)Math.Exp(-dt / (hold ? .02f : .04f))); if (l.Hold01 < .01f) l.Hold01 = 0;
                float level = l.Hold01 * Smooth(Math.Min(1, l.Rise));
                Color c = l.Color; if (l.F._powerActive) { var pc = l.F._powerColor; if (pc.r + pc.g + pc.b > .2f) c = pc; }      // tails change color during Stage Power
                if (l.BeamIn != null)
                {
                    float beam = level * (Settings.Style.Value == FretLook.Glass ? 1f : .75f);
                    l.BeamShade.Set(new Color(c.r * .10f, c.g * .10f, c.b * .10f, 1), beam); l.BeamIn.Set(c, beam); l.BeamCore.Set(Color.Lerp(c, new Color(1, 1, 1, 1), .75f), beam);
                }
                if (l.Fire != null) TickFire(l, c, level, dt);
                if (l.Burst != null) TickBurst(l, c);
            }
            if (l.Ring != null)
            {
                // Runs from the middle of the button out to its rim and stops there, so nothing ever leaves the fret that was hit.
                float t = Math.Min(1, l.Age / .24f), e = 1 - (1 - t) * (1 - t), size = .22f + .67f * e;
                if (t < 1) { l.Ring.T.localScale = new Vector3(size, 1, size); l.Ring.T.localPosition = l.Flash != null ? l.Flash.T.localPosition : new Vector3(0, 0, 0); }
                l.Ring.Set(Color.Lerp(l.Color, new Color(1, 1, 1, 1), .35f), t < 1 ? .95f * _p * (1 - t * t * t) * Math.Min(1, .35f + t * 4) : 0);
            }
            // Held sustains breathe gently instead of throwing sparks.
            float breathe = hold ? .10f + .03f * (float)Math.Sin(Time.unscaledTime * 9f) : 0;
            l.Bloom?.Set(l.Color, Math.Max(breathe, l.Age < .5f ? .42f * (float)Math.Exp(-l.Age / .075f) : 0) * _p + .35f * flash);
        }

        readonly Il2CppStructArray<Vector2> _uv = new Il2CppStructArray<Vector2>(8);
        readonly Il2CppStructArray<Color32> _mix = new Il2CppStructArray<Color32>(8);
        static Texture2D _fireTex, _fireCoreTex; static FlameLook _drawn;

        void TickFire(LaneFx l, Color c, float level, float dt)
        {
            l.Fire.Set(c, level); l.FireCore.Set(Color.Lerp(c, new Color(1, 1, 1, 1), .55f), level);
            if (level <= .003f) return;
            var at = new Vector3(0, Math.Min(1, l.Rise) * CapRise, 0); var size = new Vector3(1, .55f + .45f * l.Hold01, 1);     // rides on the button and grows out of it
            l.Fire.T.localPosition = l.FireCore.T.localPosition = at; l.Fire.T.localScale = l.FireCore.T.localScale = size;
            // Two neighbouring frames are blended, so the motion stays smooth at any frame rate.
            l.Clock = (l.Clock + dt * Flame.Fps * Settings.FlameSpeed) % Flame.Frames; int f = (int)l.Clock; byte mix = (byte)((l.Clock - f) * 255);
            FireFrame(0, f, (byte)(255 - mix)); FireFrame(4, (f + 1) % Flame.Frames, mix);
            l.FireMesh.uv = _uv; l.FireMesh.colors32 = _mix; l.FireCoreMesh.uv = _uv; l.FireCoreMesh.colors32 = _mix;
        }

        void TickBurst(LaneFx l, Color c)
        {
            float t = l.Age / Flame.HitTime(Settings.HitFlameSpeed); if (t >= 1) { l.Burst.Set(c, 0); l.BurstCore.Set(c, 0); return; }
            float hot = l.Punch * Flame.Flash(l.Age), white = Math.Min(1, hot), level = 1 - .4f * l.Hold01; var w = new Color(1, 1, 1, 1);
            l.Burst.Set(Color.Lerp(c, w, .30f * white), level * (1.3f + .4f * hot)); l.BurstCore.Set(Color.Lerp(c, w, .55f + .40f * white), level * (1.2f + .9f * hot));
            l.Burst.T.localPosition = l.BurstCore.T.localPosition = new Vector3(0, Math.Min(1, l.Rise) * CapRise, 0);
            float at = t * (Flame.BFrames - 1); int f = Math.Min((int)at, Flame.BFrames - 2), first = (l.Shape >> 1) * Flame.BFrames, flip = l.Shape & 1; byte mix = (byte)(Math.Min(1, at - f) * 255);
            FireFrame(0, first + f, (byte)(255 - mix), Flame.BCols, Flame.BRows, flip); FireFrame(4, first + f + 1, mix, Flame.BCols, Flame.BRows, flip);
            l.BurstMesh.uv = _uv; l.BurstMesh.colors32 = _mix; l.BurstCoreMesh.uv = _uv; l.BurstCoreMesh.colors32 = _mix;
        }

        void FireFrame(int at, int f, byte a, int cols = Flame.Cols, int rows = Flame.Rows, int flip = 0)
        {
            float x = f % cols, y = f / cols; var c = new Color32(255, 255, 255, a);
            for (int k = 0; k < 4; k++) { _uv[at + k] = new Vector2((x + ((k & 1) ^ flip)) / cols, (y + (k >> 1)) / rows); _mix[at + k] = c; }
        }

        static Texture2D _burstTex, _burstCoreTex;
        internal static void LoadBurst()
        {
            if (_burstTex != null && _burstCoreTex != null) return;
            Flame.BurstSheet(out var a, out var b); _burstTex = FlameTexture(a, Flame.BW * Flame.BCols, Flame.BH * Flame.BRows); _burstCoreTex = FlameTexture(b, Flame.BW * Flame.BCols, Flame.BH * Flame.BRows);
        }

        static Texture2D FlameTexture(float[] s, int w, int h)
        {
            var c = new Color[s.Length]; for (int i = 0; i < c.Length; i++) c[i] = new Color(1, 1, 1, s[i]);
            var t = Upload(w, h, c, 1); t.name = "STV_Flame"; t.hideFlags = HideFlags.HideAndDontSave; return t;
        }

        internal static void LoadFlames()
        {
            var look = Settings.Fire.Value; if (_fireTex != null && _fireCoreTex != null && _drawn == look) return;
            if (_fireTex != null) UnityEngine.Object.Destroy(_fireTex); if (_fireCoreTex != null) UnityEngine.Object.Destroy(_fireCoreTex);
            Flame.Sheet(look, out var a, out var b); _drawn = look;
            _fireTex = FlameTexture(a, Flame.W * Flame.Cols, Flame.H * Flame.Rows); _fireCoreTex = FlameTexture(b, Flame.W * Flame.Cols, Flame.H * Flame.Rows);
        }

        Light2D FireCard(LaneFx l, string name, Texture2D tex, int queue, int slot, out Mesh mesh, float halfWidth = Flame.HalfWidth, float height = Flame.Height)
        {
            // Stands at the front of the opening. The small sideways shift undoes perspective, so it stays centered on the button in the side lanes.
            float z = -.27f, half = halfWidth * .93f, mid = -slot * .021f;
            var card = Card(name, l.F.transform, mid - half, mid + half, z, z, CapTop, tex, height); card.Mat.renderQueue = queue;
            mesh = card.R.GetComponent(Il2CppType.Of<MeshFilter>()).TryCast<MeshFilter>().sharedMesh;
            var p = new Vector3[8]; for (int i = 0; i < 8; i++) p[i] = new Vector3(mid + ((i & 1) == 0 ? -half : half), CapTop + ((i & 2) == 0 ? 0 : height), z);
            FireFrame(0, 0, 255); FireFrame(4, 0, 0);
            mesh.vertices = new Il2CppStructArray<Vector3>(p); mesh.uv = _uv; mesh.colors32 = _mix;
            mesh.triangles = new Il2CppStructArray<int>(new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 }); mesh.RecalculateBounds();
            return card;
        }

        // The game hands frets the toned-down sustain color; the frets themselves keep the full lane color.
        static Color FullColor(Color c)
        {
            if (!Settings.Notes.Value) return c;
            for (int i = 0; i < 5; i++)
            {
                var full = Settings.LaneColor(i); var s = Settings.SoftColor(full);
                if (Math.Abs(s.r - c.r) + Math.Abs(s.g - c.g) + Math.Abs(s.b - c.b) < .02f) return full;
            }
            return c;
        }

        void TickEdge(float dt)
        {
            float now = Time.unscaledTime;
            if (now >= _nextHud)
            {
                _nextHud = now + .25f;
                var hud = _h.Hud; int max = hud.MaxBaseMultiplier;
                _streak = max > 1 ? Mathf.Clamp01((hud.BaseMultiplier - 1f) / (max - 1f)) : 0;
            }
            _kick *= (float)Math.Exp(-dt / .12f);
            bool power = _h.PowerActive;
            float pulse = 1 + (.05f + .10f * _streak) * (float)Math.Sin(now * (power ? 7.5f : 3.2f));
            float lvl = (power ? 1f : .5f + .4f * _streak) * pulse + .15f * _kick;
            Color c = power ? new Color(1f, .55f, .12f, 1) : Color.Lerp(new Color(.16f, .48f, 1f, 1), new Color(.35f, .79f, 1f, 1), _streak);
            float k = 1 - (float)Math.Exp(-dt / .08f);
            _edgeCol = Color.Lerp(_edgeCol, c, k); _edgeLvl += (lvl * Math.Min(1.2f, _p) - _edgeLvl) * k;
            _edgeL.Mat.SetColor("_BaseColor", Lit(_edgeCol, _edgeLvl)); _edgeR.Mat.SetColor("_BaseColor", Lit(_edgeCol, _edgeLvl));
        }

        /// <summary>Strength goes in alpha (plus RGB above 1). The shader mixes venue fog into RGB, so anything not masked by alpha shows as a box.</summary>
        static Color Lit(Color c, float k)
        {
            k = Math.Max(0, k);
            float over = k > 1 ? (float)Math.Pow(k, 1 / 2.2) : 1;
            return new Color(c.r * over, c.g * over, c.b * over, Math.Min(1, k));
        }

        void Board()
        {
            var track = _h.transform.Find("Physical/Highway");
            var r = track == null ? null : track.GetComponent(Il2CppType.Of<MeshRenderer>())?.TryCast<MeshRenderer>();
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_HighwayWoodTint")) { Plugin.L.LogWarning("Fretboard material not recognised; left alone."); return; }
            var m = Own(new Material(r.sharedMaterial));
            float k = Math.Min(1.2f, _p);
            m.SetColor("_HighwayWoodTint", Color.Lerp(m.GetColor("_HighwayWoodTint"), new Color(.50f, .55f, .70f, 1), .75f * k));
            m.SetColor("_HighwayMetalTint", Color.Lerp(m.GetColor("_HighwayMetalTint"), new Color(.46f, .56f, .74f, 1), .75f * k));
            m.SetFloat("_Spec_brightness", m.GetFloat("_Spec_brightness") * (1 + 1.0f * k));
            r.sharedMaterial = m;
        }

        void Edges()
        {
            var tex = EdgeTexture();
            _edgeL = Card("STV_EdgeL", _h.transform, -2.54f, -2.20f, -2f, 30f, .012f, tex);
            _edgeR = Card("STV_EdgeR", _h.transform, 2.54f, 2.20f, -2f, 30f, .012f, tex);
            _edgeL.Mat.SetColor("_BaseColor", new Color(0, 0, 0, 0)); _edgeR.Mat.SetColor("_BaseColor", new Color(0, 0, 0, 0));
        }

        void Frets()
        {
            var frets = new List<Fret>(); Collect(_h.FretArray.transform, frets);
            foreach (var f in frets) _lanes.Add(new LaneFx { F = f });
            Seal();
        }

        /// <summary>
        /// The game's fret openings have a few single-pixel gaps where the stage shows through; see-through buttons expose them.
        /// This strip changes no color. It only marks the strike area as solid, so what is already drawn there covers the stage.
        /// </summary>
        void Seal()
        {
            var m = Card("STV_Seal", _h.transform, -2.45f, 2.45f, -.75f, .75f, .031f, Texture2D.whiteTexture).Mat;
            m.SetColor("_BaseColor", new Color(1, 1, 1, 1));
            m.SetFloat("_SrcBlend", 0); m.SetFloat("_DstBlend", 1);
            m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10);
            m.renderQueue = 3050;
        }

        void SetupLane(LaneFx l)
        {
            var f = l.F; l.Color = FullColor(f._mainColor); bool pulse = Settings.HitStyle.Value != HitLook.Sparks;
            if (Settings.Deep.Value)
            {
                // Eyes read green and yellow as brighter, and blue sinks into the dark board: even the idle glow out.
                float r = Linear(l.Color.r), gr = Linear(l.Color.g), b = Linear(l.Color.b), lum = .2126f * r + .7152f * gr + .0722f * b + .01f;
                l.Even = Math.Max(.6f, Math.Min(1.7f, (float)Math.Sqrt(.30f / lum) * (1 + .5f * b / (r + gr + b + .01f))));
            }
            foreach (var g in new[] { "VFX_NoteHit", "VFX_SP_NoteHit", "VFX_NoteHit (Kaboom)", "VFX_SP_NoteHit (Kaboom)" })
            {
                var t = f.transform.Find(g); if (t == null) continue;
                var ring = Layer(t, "LightRing"); if (ring != null) { l.Hit.Add(ring); l.Last.Add(float.MaxValue); }
                if (Settings.Hits.Value) Plugin.Try("Hit effects", () => { if (pulse) Quiet(t); else Boost(t); });
            }
            foreach (var g in new[] { "VFX_SustainHit", "VFX_SP_SustainHit", "VFX_SustainHit (Kaboom)", "VFX_SP_SustainHit (Kaboom)" })
            {
                var t = f.transform.Find(g); if (t != null && pulse && Settings.Hits.Value) Plugin.Try("Sustain effects", () => Quiet(t));
                var ring = t == null ? null : Layer(t, "LightRing"); if (ring != null) l.Hold.Add(ring);
            }
            if (Settings.Deep.Value) Plugin.Try("Deep frets", () =>
            {
                int slot = SlotOf(f);
                var rest = Card("STV_Fret", f.transform, -.82f, .82f, -.84f, .80f, .0325f, FretTexture(l.Color, slot, 0));
                Solid(rest, 2989); rest.Mat.SetColor("_BaseColor", new Color(1, 1, 1, 1));
                // The popped-up cap draws after sustain tails (3010), so a held tail runs in behind it.
                var up = Card("STV_FretUp", f.transform, -.82f, .82f, -.84f, .80f, .0330f, FretTexture(l.Color, slot, Raised));
                Solid(up, 3012); up.R.enabled = false;
                // Ours now follows the game's button motion, so the game's own cap is hidden for this song.
                var inner = f.transform.Find("Inner"); var mr = inner == null ? null : inner.GetComponent(Il2CppType.Of<MeshRenderer>())?.TryCast<MeshRenderer>();
                if (mr != null) { mr.enabled = false; l.Cap = inner; l.Up = up; }
                if (mr != null && Settings.Through.Value)
                {
                    // Tail 3010, raised button 3012, then this: the beam crosses over the back rim, runs down through the opening and ends under the front rim.
                    BeamTextures(slot, out var glow, out var core, out var shade);
                    l.BeamShade = Card("STV_BeamShade", f.transform, -.82f, .82f, -.84f, .80f, .0331f, shade); Solid(l.BeamShade, 3014);
                    l.BeamIn = Card("STV_BeamIn", f.transform, -.82f, .82f, -.84f, .80f, .0332f, glow); l.BeamCore = Card("STV_BeamCore", f.transform, -.82f, .82f, -.84f, .80f, .0333f, core);
                    l.BeamIn.Mat.renderQueue = l.BeamCore.Mat.renderQueue = 3015;
                }
                if (mr != null && Settings.HitFlame) Plugin.Try("Hit flame", () =>
                {
                    LoadBurst(); l.Shape = slot & 3;
                    var burst = FireCard(l, "STV_Burst", _burstTex, 3018, slot, out l.BurstMesh, Flame.BWide, Flame.BTall); l.BurstCore = FireCard(l, "STV_BurstCore", _burstCoreTex, 3019, slot, out l.BurstCoreMesh, Flame.BWide, Flame.BTall); l.Burst = burst;
                });
                if (mr != null && Settings.Fire.Value != FlameLook.Off)
                {
                    LoadFlames();
                    var fire = FireCard(l, "STV_Flame", _fireTex, 3016, slot, out l.FireMesh); l.FireCore = FireCard(l, "STV_FlameCore", _fireCoreTex, 3017, slot, out l.FireCoreMesh);
                    l.Fire = fire; l.Clock = (slot + 2) * 6.4f;       // chords should not flicker in step
                }
                if (Settings.Style.Value == FretLook.Glass)
                {
                    if (mr != null) l.Rest = rest;
                    // The board has holes under the frets, plugged by the game's own frame. Keep that, and lay board surface over it to look at through the glass.
                    var floor = Card("STV_Floor", f.transform, -.82f, .82f, -.84f, .80f, .0322f, _floorTex ??= FloorTexture());
                    Solid(floor, 2988); floor.Mat.SetColor("_BaseColor", new Color(1, 1, 1, 1));
                }
            });
            if (Settings.Glow.Value) Plugin.Try("Fret glow", () =>
            {
                // Just above the fret rim, so the rim itself takes on the lane color.
                l.Halo = Card("STV_Halo", f.transform, -.82f, .82f, -.84f, .80f, .034f, _haloTex ??= HaloTexture());
                l.Fill = Card("STV_Fill", f.transform, -.82f, .82f, -.84f, .80f, l.Up != null ? CapTop : .033f, _fillTex ??= FillTexture());
                bool art = l.Up != null; float capY = art ? CapTop : .033f;
                l.Flash = Card("STV_FlashFill", f.transform, -.82f, .82f, -.84f, .80f, capY, _fillTex);
                if (art) { l.Halo.Mat.renderQueue = l.Fill.Mat.renderQueue = l.Flash.Mat.renderQueue = 3013; }
            });
            if (Settings.Hits.Value && pulse) Plugin.Try("Hit pulse", () =>
            {
                if (!Settings.HitFlame || l.Burst == null) l.Ring = Card("STV_Pulse", f.transform, -.82f, .82f, -.82f, .82f, l.Up != null ? CapTop + .002f : .036f, _ringTex ??= RingTexture());
                l.Bloom = Card("STV_Bloom", f.transform, -.80f, .80f, 0, 0, .02f, _bloomTex ??= BloomTexture(), .95f);
                l.Bloom.Mat.renderQueue = 3013; if (l.Ring != null) l.Ring.Mat.renderQueue = 3013;
            });
            if (Settings.Spill.Value) Plugin.Try("Lane light", () =>
                // Flat on the board, so notes always draw over it.
                l.Beam = Card("STV_Beam", f.transform, -.60f, .60f, .30f, 3.30f, .014f, _beamTex ??= BeamTexture()));
            Plugin.L.LogInfo($"Fret ready: {f.name}, color {l.Color.r:0.00}/{l.Color.g:0.00}/{l.Color.b:0.00}, hit layers {l.Hit.Count}, hold layers {l.Hold.Count}");
        }

        static void Collect(Transform t, List<Fret> into)
        {
            var f = t.GetComponent(Il2CppType.Of<Fret>())?.TryCast<Fret>();
            if (f != null) { into.Add(f); return; }
            for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), into);
        }

        static ParticleSystem Layer(Transform group, string name)
        {
            var t = group.Find("Note Hit/Iteration_02/" + name);
            return t == null ? null : t.GetComponent(Il2CppType.Of<ParticleSystem>())?.TryCast<ParticleSystem>();
        }

        static void Solid(Light2D c, int queue) { c.Mat.SetFloat("_DstBlend", 10); c.Mat.renderQueue = queue; }

        /// <summary>Stops the game's sparks, debris, rays, smoke and glow for this effect; ours take their place.</summary>
        static void Quiet(Transform group)
        {
            var root = group.Find("Note Hit/Iteration_02"); if (root == null) return;
            Mute(root);
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i); string n = c.name;
                if (n != "LightRing") { Mute(c); continue; }
                // The game's ring and cover glow are eaten away by a noise pattern as they fade, which leaves black flecks around the button.
                // Hits and sustains are read from the ring, so it keeps running, too small to see.
                var ps = c.GetComponent(Il2CppType.Of<ParticleSystem>())?.TryCast<ParticleSystem>(); if (ps != null) Resize(ps, .02f, 1);
            }
        }

        static void Mute(Transform t)
        {
            var ps = t.GetComponent(Il2CppType.Of<ParticleSystem>())?.TryCast<ParticleSystem>(); if (ps == null) return;
            var e = ps.emission; e.enabled = false;
        }

        void Boost(Transform group)
        {
            float k = _p;
            // Tall layers (UpwardsGlow, LightBeams) are left alone: they rise into the path of incoming notes.
            Tune(group, "Sparks", 1 + 1.1f * k, 1 + .8f * k, 1 + 1.2f * k);
            Tune(group, "SparksRim", 1 + .9f * k, 1 + 1.0f * k, 1 + 1.0f * k);
            Tune(group, "Sparks_CentralLong", 1 + .4f * k, 1 + .3f * k, 1);
            Tune(group, "BrokenPIeces_Scatter", 1 + .3f * k, 1 + .6f * k, 1 + .4f * k);
            Tune(group, "BrokenPIeces_Large", 1 + .2f * k, 1 + .4f * k, 1);
            Tune(group, "SmallGlow", 1 + .12f * k, 1 + .5f * k, 1);

            var pg = group.GetComponent(Il2CppType.Of<ParticleGroup>())?.TryCast<ParticleGroup>();
            if (pg == null || pg._allParticles == null || pg._colorableParticles == null) { Plugin.L.LogWarning($"{group.name}: particle list not ready; extra ring and flash skipped."); return; }
            var all = new List<ParticleSystem>(); foreach (var x in pg._allParticles) all.Add(x);
            var tint = new List<ColorableParticle>(); foreach (var x in pg._colorableParticles) tint.Add(x);

            var ring = Copy(group, "LightRing", "STV_Ring", 1 + .55f * k, 1.7f);
            if (ring != null)
            {
                all.Add(ring);
                var cp = ring.GetComponent(Il2CppType.Of<ColorableParticle>())?.TryCast<ColorableParticle>(); if (cp != null) tint.Add(cp);
            }
            var flash = Copy(group, "SmallGlow", "STV_Flash", .85f, .45f);
            if (flash != null)
            {
                var cp = flash.GetComponent(Il2CppType.Of<ColorableParticle>()); if (cp != null) UnityEngine.Object.Destroy(cp);
                var m = flash.main; m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, Math.Min(1, .75f * k)));
                all.Add(flash);
            }
            pg._allParticles = new Il2CppReferenceArray<ParticleSystem>(all.ToArray());
            pg._colorableParticles = new Il2CppReferenceArray<ColorableParticle>(tint.ToArray());
        }

        static ParticleSystem Copy(Transform group, string from, string name, float size, float life)
        {
            var src = Layer(group, from); if (src == null) return null;
            var go = UnityEngine.Object.Instantiate(src.gameObject.Cast<UnityEngine.Object>(), src.transform.parent).TryCast<GameObject>();
            go.name = name;
            var ps = go.GetComponent(Il2CppType.Of<ParticleSystem>()).TryCast<ParticleSystem>();
            Resize(ps, size, life);
            return ps;
        }

        static void Tune(Transform group, string layer, float size, float life, float count)
        {
            var ps = Layer(group, layer); if (ps == null) return;
            Resize(ps, size, life);
            if (count > 1) { var e = ps.emission; if (e.burstCount > 0) { var b = e.GetBurst(0); b.count = new ParticleSystem.MinMaxCurve((float)Math.Round(b.count.constantMax * count)); e.SetBurst(0, b); } }
        }

        static void Resize(ParticleSystem ps, float size, float life)
        {
            // Scale the layer's transform: the per-axis start-size calls were stripped from this game build.
            var m = ps.main; var t = ps.transform;
            if (m.scalingMode == ParticleSystemScalingMode.Shape) m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            t.localScale = t.localScale * size;
            m.startLifetimeMultiplier *= life;
        }

        static Material _lightSource;
        Material Additive(Texture2D tex)
        {
            if (_lightSource == null)
            {
                // "Unlit/URP Instanced" ignores _BaseColor in this build (0.1.0 used it: always-on white). This shader honors it.
                var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<Material>());
                for (int i = 0; i < all.Length; i++)
                {
                    var m = all[i].TryCast<Material>();
                    if (m != null && m.name == "ParticlesUnlit" && m.shader.name == "Universal Render Pipeline/Particles/Unlit") { _lightSource = m; break; }
                }
                if (_lightSource == null) throw new InvalidOperationException("the game's light material was not found");
            }
            var n = Own(new Material(_lightSource)); n.name = "STV_Light";
            n.SetTexture("_BaseMap", tex); n.SetColor("_BaseColor", new Color(0, 0, 0, 0));
            // Source is multiplied by alpha, so zero alpha adds exactly nothing. Leave the highway's alpha (used to layer it over the venue) unchanged.
            n.SetFloat("_SrcBlend", 5); n.SetFloat("_DstBlend", 1); n.SetFloat("_SrcBlendAlpha", 0); n.SetFloat("_DstBlendAlpha", 1);
            n.SetFloat("_ZWrite", 0); n.SetFloat("_Cull", 0); n.renderQueue = 2990;
            return n;
        }

        T Own<T>(T o) where T : UnityEngine.Object { _own.Add(o); return o; }

        Light2D Card(string name, Transform parent, float x0, float x1, float z0, float z1, float y, Texture2D tex, float height = 0)
        {
            var mat = Additive(tex);
            var mesh = Own(new Mesh()); mesh.name = name;
            mesh.vertices = new Il2CppStructArray<Vector3>(new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x0, y + height, z1), new Vector3(x1, y + height, z1) });
            mesh.uv = new Il2CppStructArray<Vector2>(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            mesh.triangles = new Il2CppStructArray<int>(new[] { 0, 2, 1, 1, 2, 3 });
            var white = new Color32(255, 255, 255, 255); mesh.colors32 = new Il2CppStructArray<Color32>(new[] { white, white, white, white });
            mesh.RecalculateBounds();
            var go = Own(new GameObject(name)); go.layer = _h.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.AddComponent(Il2CppType.Of<MeshFilter>()).TryCast<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent(Il2CppType.Of<MeshRenderer>()).TryCast<MeshRenderer>();
            r.sharedMaterial = mat; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return new Light2D { Mat = mat, R = r, T = go.transform };
        }

        static float Smooth(float x) => x * x * (3 - 2 * x);

        // Thin line at x = 2.46 with a faint falloff; fades out with distance. u: 0 = x 2.54, 1 = x 2.20.
        Texture2D EdgeTexture() => Paint(128, 256, (u, v) =>
        {
            float d = Math.Abs(u * .34f - .08f);
            float line = (float)Math.Exp(-Math.Pow(d / .016f, 2)) + .13f * (float)Math.Exp(-d / .07f) * Math.Min(1, (1 - u) * 5);
            return line * (float)Math.Pow(1 - v, 1.6) * Mathf.Clamp01(v * 32 / 1.2f);
        });

        // Signed distance to the fret's rounded outline, in lane units.
        static float FretEdge(float x, float z)
        {
            float a = Math.Abs(x) - .16f, b = Math.Abs(z) - .11f, ax = Math.Max(a, 0), bz = Math.Max(b, 0);
            return (float)Math.Sqrt(ax * ax + bz * bz) + Math.Min(Math.Max(a, b), 0) - .24f;
        }

        // Frets sit 1.05 units apart: light fades to nothing at the halfway line, so it never colors the next fret's frame.
        static float InLane(float x, float from) => 1 - Smooth(Clamp((Math.Abs(x) - from) / (.522f - from)));

        Texture2D HaloTexture() => Paint(256, 256, (u, v) =>
        {
            float x = (u - .5f) * 1.64f, z = (v - .5f) * 1.64f, d = FretEdge(x, z);
            float fade = Smooth(Mathf.Clamp01((.82f - Math.Max(Math.Abs(x), Math.Abs(z))) / .2f)) * InLane(x, .34f);
            if (Settings.Deep.Value)
            {
                // Controlled light: a short falloff outside the metal frame and a small pool on the board in front.
                float pool = .13f * Line(z, -.50f, .13f) * Line(x, 0, .24f);
                return (.17f * (float)Math.Exp(-Math.Max(d - .10f, 0) / .07f) + pool) * Clamp((d - .116f) / .012f) * fade;
            }
            return ((float)Math.Exp(-Math.Pow(d / .042f, 2)) + .20f * (float)Math.Exp(-Math.Abs(d) / .10f)) * fade;
        });

        Texture2D FillTexture() => Paint(128, 128, (u, v) => (float)Math.Pow(Mathf.Clamp01(-FretEdge((u - .5f) * 1.64f, (v - .5f) * 1.64f) / .30f), .7));

        // -2 (left) .. 2 (right), from where the fret actually sits, so left-handed play is lit correctly too.
        static int SlotOf(Fret f) => Math.Max(-2, Math.Min(2, (int)Math.Round(f.transform.localPosition.x)));

        // Where the glass sits in each style's artwork at rest, and how far it moves up.
        static float CapTop => Settings.Style.Value == FretLook.Arcade ? .118f : .052f;
        static float CapRise => Settings.Style.Value == FretLook.Arcade ? RiseHeight : .112f;

        static readonly Dictionary<int, Texture2D[]> BeamCache = new Dictionary<int, Texture2D[]>();
        void BeamTextures(int slot, out Texture2D glow, out Texture2D core, out Texture2D shade)
        {
            if (!BeamCache.TryGetValue(slot, out var t) || t[0] == null || t[1] == null || t[2] == null)
            {
                const int w = 512, h = 256; var a = new Color[w * h]; var b = new Color[w * h]; var d = new Color[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    FretArt.Beam((x + .5f) / w, (y + .5f) / h, slot, out float g, out float c, out float k); int i = y * w + x;
                    a[i] = new Color(1, 1, 1, Math.Min(1, g)); b[i] = new Color(1, 1, 1, Math.Min(1, c)); d[i] = new Color(1, 1, 1, Math.Min(1, k));
                }
                t = new[] { Upload(w, h, a, 2), Upload(w, h, b, 2), Upload(w, h, d, 2) };
                foreach (var x in t) { x.name = "STV_SustainBeam"; x.hideFlags = HideFlags.HideAndDontSave; }
                BeamCache[slot] = t;
            }
            glow = t[0]; core = t[1]; shade = t[2];
        }

        const int Raised = 1;
        const float RestY = -.097f, RiseHeight = .13f;        // the game's own button animation, in fret units
        static readonly Dictionary<string, Texture2D> ArtCache = new Dictionary<string, Texture2D>();

        /// <summary>Ray-traced fret for one board position, tinted with the lane color. state 0 = at rest, 1 = popped up.</summary>
        internal static Texture2D FretTexture(Color lane, int slot, int state)
        {
            string key = $"{lane.r:0.000}/{lane.g:0.000}/{lane.b:0.000}/{slot}/{state}/{Settings.Style.Value}";
            if (ArtCache.TryGetValue(key, out var hit) && hit != null) return hit;
            float r = Linear(lane.r), g = Linear(lane.g), b = Linear(lane.b), top = Math.Max(.0001f, Math.Max(r, Math.Max(g, b))), lift = Math.Max(top, .96f);
            float cr = (float)Math.Pow(r / top, 1.5) * lift, cg = (float)Math.Pow(g / top, 1.5) * lift, cb = (float)Math.Pow(b / top, 1.5) * lift;
            var art = FretArt.Get(slot, state); int w = FretArt.W, h = FretArt.H;
            var px = new Color[w * h]; bool glass = Settings.Style.Value == FretLook.Glass;
            System.Threading.Tasks.Parallel.For(1, h - 1, y =>
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x; float a = art[2][i] / 255f; if (a < .004f) continue;
                    float n = FretArt.Light(art[0][i]), m = FretArt.Light(art[1][i]); if (glass) FretArt.SeeThrough(x, y, slot, state, ref n, ref m, ref a);
                    n /= a; m /= a;    // neutral light, lane-colored light
                    px[i] = new Color(n * .97f + m * cr, n * .99f + m * cg, n * 1.03f + m * cb, a);
                }
            });
            var t = Upload(w, h, px, 16);
            t.name = "STV_Fret"; t.hideFlags = HideFlags.HideAndDontSave;
            ArtCache[key] = t;
            return t;
        }

        static float Linear(float c) => (float)Math.Pow(Math.Max(0, c), 2.2);
        static float Clamp(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Line(float d, float at, float width) { float q = (d - at) / width; return (float)Math.Exp(-q * q); }

        // Dark board with faint wood grain running away from the player, cut to end underneath the metal frame.
        Texture2D FloorTexture()
        {
            var r = new System.Random(5); var g = new float[66]; for (int i = 0; i < g.Length; i++) g[i] = .72f + .56f * (float)r.NextDouble();
            return PaintColor(256, 256, (u, v) =>
            {
                float p = u * 64, f = p - (int)p, k = g[(int)p] + (g[(int)p + 1] - g[(int)p]) * Smooth(f);
                return new Color(.0024f * k, .0024f * k, .0054f * k, 1 - Smooth(Clamp((FretEdge((u - .5f) * 1.64f, (v - .5f) * 1.64f) - .085f) / .02f)));
            });
        }

        // Clean outline in the fret's own shape.
        Texture2D RingTexture() => Paint(256, 256, (u, v) =>
        {
            float x = (u - .5f) * 1.64f, z = (v - .5f) * 1.64f, d = FretEdge(x, z);
            return (float)Math.Exp(-Math.Pow(d / .045f, 2)) + .10f * (float)Math.Exp(-Math.Abs(d) / .05f) * Smooth(Mathf.Clamp01((.82f - Math.Max(Math.Abs(x), Math.Abs(z))) / .2f));
        });

        // Low upright glow: widest at the fret, gone well before the next notes.
        Texture2D BloomTexture() => Paint(128, 128, (u, v) =>
        {
            float x = (u - .5f) * 2, w = .52f * (1 - .45f * v);
            return (float)Math.Exp(-x * x / (w * w)) * (float)Math.Pow(1 - v, 2.2) * InLane(x * .80f, .22f) * Smooth(Mathf.Clamp01(v * 8));
        });

        // Soft tapered beam running away from the player.
        Texture2D BeamTexture() => Paint(128, 256, (u, v) =>
        {
            float w = .36f * (1 - .35f * v), x = (u - .5f) * 1.2f / w;
            return (float)Math.Exp(-x * x * 1.6f) * Mathf.Clamp01((.5f - Math.Abs(u - .5f)) * 8) * Smooth(Mathf.Clamp01(v * 3 / .45f)) * (float)Math.Pow(1 - v, 2.6);
        });

        Texture2D Paint(int w, int h, Func<float, float, float> f) => PaintColor(w, h, (u, v) => new Color(1, 1, 1, Mathf.Clamp01(f(u, v))));

        Texture2D PaintColor(int w, int h, Func<float, float, Color> f)
        {
            // Shape in alpha.
            var c = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                var q = f((x + .5f) / w, (y + .5f) / h);
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) q.a = 0;
                c[y * w + x] = q;
            }
            return Own(Upload(w, h, c, 8));
        }

        // Half precision keeps faint tails smooth instead of banded.
        static Texture2D Upload(int w, int h, Color[] c, int aniso)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBAHalf, true, true);
            t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = aniso;
            t.SetPixels(new Il2CppStructArray<Color>(c)); t.Apply(true, false);
            return t;
        }

        internal void Dispose()
        {
            _lanes.Clear(); _edgeL = _edgeR = null;
            foreach (var o in _own) { try { if (o != null) UnityEngine.Object.Destroy(o); } catch { } }
            _own.Clear();
        }
    }
}
