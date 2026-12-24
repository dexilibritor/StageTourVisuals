using System;
using System.Collections.Generic;

namespace StageTourVisuals
{
    /// <summary>Pure pixel maths (RGBA32 bytes, sRGB). No Unity types, so it can be tested on its own.</summary>
    public static class Recolor
    {
        // Lane order everywhere: Green, Red, Yellow, Blue, Orange. Hue windows in degrees (start, end).
        static readonly float[] WinLo = { 95, 325, 40, 175, 14 };
        static readonly float[] WinHi = { 170, 374, 75, 235, 40 };
        // Colors in the game's own table, used when a texture has no clear peak for a lane.
        static readonly float[] NominalHue = { 141, 7, 59, 195, 33 };

        public sealed class Report
        {
            public float[] PeakHue = new float[5];
            public int[] Pixels = new int[5];
            public int Changed, Filled;
        }

        static int LaneOf(float h)
        {
            for (int i = 0; i < 5; i++)
            {
                if (h >= WinLo[i] && h < WinHi[i]) return i;
                if (h + 360 >= WinLo[i] && h + 360 < WinHi[i]) return i;
            }
            return -1;
        }

        public static void ToHsv(float r, float g, float b, out float h, out float s, out float v)
        {
            float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            v = mx; s = mx <= 0 ? 0 : d / mx;
            if (d <= 1e-6f) { h = 0; return; }
            if (mx == r) h = 60 * ((g - b) / d);
            else if (mx == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }

        public static void ToRgb(float h, float s, float v, out float r, out float g, out float b)
        {
            h = ((h % 360) + 360) % 360 / 60;
            int i = (int)h; float f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            switch (i)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
        }

        static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Smooth(float a, float b, float x) { x = Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        /// <summary>Takes a little brightness and saturation off. Bright areas move most, darks and hue do not move.</summary>
        public static void SoftenColor(ref float r, ref float g, ref float b, float amount)
        {
            ToHsv(r, g, b, out var h, out var s, out var v);
            v *= 1 - .09f * amount * Smooth(.30f, .90f, v); s *= 1 - .03f * amount;
            ToRgb(h, s, v, out r, out g, out b);
        }

        public static void Soften(byte[] px, float amount)
        {
            if (amount <= 0) return;
            for (int i = 0; i + 3 < px.Length; i += 4)
            {
                float r = px[i] / 255f, g = px[i + 1] / 255f, b = px[i + 2] / 255f; SoftenColor(ref r, ref g, ref b, amount);
                px[i] = (byte)(Clamp01(r) * 255 + .5f); px[i + 1] = (byte)(Clamp01(g) * 255 + .5f); px[i + 2] = (byte)(Clamp01(b) * 255 + .5f);
            }
        }

        /// <summary>The solid note band's color at full light.</summary>
        public static void BandColor(float tr, float tg, float tb, out float r, out float g, out float b)
        {
            float top = Math.Max(.001f, Math.Max(tr, Math.Max(tg, tb))), gain = Math.Max(top, .97f);
            r = (float)Math.Pow(tr / top, 1.18) * gain; g = (float)Math.Pow(tg / top, 1.18) * gain; b = (float)Math.Pow(tb / top, 1.18) * gain;
        }

        /// <summary>Moves each lane's hue to its target and adds local contrast. targets = 5 x RGB (0..1).</summary>
        public static Report Apply(byte[] px, int w, int h, float[] targets, float strength, float detail)
        {
            var rep = new Report();
            var hist = new float[5, 40]; var satSum = new double[5];
            for (int i = 0; i + 3 < px.Length; i += 4)
            {
                ToHsv(px[i] / 255f, px[i + 1] / 255f, px[i + 2] / 255f, out var hh, out var s, out var v);
                if (s < .45f || v < .25f) continue;
                int l = LaneOf(hh); if (l < 0) continue;
                float rel = hh < WinLo[l] ? hh + 360 - WinLo[l] : hh - WinLo[l];
                int bin = Math.Min(39, (int)(rel / (WinHi[l] - WinLo[l]) * 40));
                hist[l, bin] += s * v; satSum[l] += s; rep.Pixels[l]++;
            }
            var th = new float[5]; var ts = new float[5]; var tv = new float[5];
            for (int l = 0; l < 5; l++)
            {
                int best = 0; for (int b = 1; b < 40; b++) if (hist[l, b] > hist[l, best]) best = b;
                rep.PeakHue[l] = rep.Pixels[l] < 64 ? NominalHue[l] : (WinLo[l] + (best + .5f) / 40 * (WinHi[l] - WinLo[l])) % 360;
                ToHsv(targets[l * 3], targets[l * 3 + 1], targets[l * 3 + 2], out th[l], out ts[l], out tv[l]);
            }
            float[] blur = detail > 0 ? BlurLuma(px, w, h, Math.Max(1, w / 256)) : null;
            for (int i = 0, p = 0; i + 3 < px.Length; i += 4, p++)
            {
                float r = px[i] / 255f, g = px[i + 1] / 255f, b = px[i + 2] / 255f;
                ToHsv(r, g, b, out var hh, out var s, out var v);
                int l = LaneOf(hh);
                if (l >= 0 && s > .12f && v > .02f)
                {
                    float k = strength * Smooth(.12f, .4f, s);
                    float dh = ((th[l] - rep.PeakHue[l] + 540) % 360) - 180;
                    // Keep whatever hue variation the artist painted around the peak, but tighten it.
                    float off = ((hh - rep.PeakHue[l] + 540) % 360) - 180;
                    float nh = hh + (dh - off * .35f) * k;
                    float sref = rep.Pixels[l] < 64 ? .9f : (float)(satSum[l] / rep.Pixels[l]);
                    float ns = Clamp01(s + (Math.Min(1, s / sref) * ts[l] - s) * k);
                    float nv = Clamp01(v * (1 + .10f * k * Smooth(.25f, .7f, v)));
                    ToRgb(nh, ns, nv, out r, out g, out b);
                    rep.Changed++;
                }
                if (blur != null)
                {
                    float y = .299f * r + .587f * g + .114f * b;
                    float gain = 1 + detail * Math.Max(-.5f, Math.Min(.5f, y - blur[p])) * 1.6f;
                    r *= gain; g *= gain; b *= gain;
                }
                px[i] = (byte)(Clamp01(r) * 255 + .5f); px[i + 1] = (byte)(Clamp01(g) * 255 + .5f); px[i + 2] = (byte)(Clamp01(b) * 255 + .5f);
            }
            return rep;
        }

        /// <summary>
        /// Replaces the dark patch inside colored note bands with solid, gently shaded lane color.
        /// Only areas next to bright lane color count, so dark red "missed" notes, black caps and silver stay as painted.
        /// </summary>
        public static int FillBands(byte[] px, byte[] orig, int w, int h, float[] targets, float[] peaks)
        {
            int n = w * h, r1 = Math.Max(2, w / 85), reach = w / 6;
            var S = new float[n]; var V = new float[n]; var own = new sbyte[n]; var lane = new sbyte[n]; var a = new float[n]; var seed = new float[n]; var hs = new float[n]; var wt = new float[n];
            for (int i = 0; i < n; i++)
            {
                ToHsv(orig[i * 4] / 255f, orig[i * 4 + 1] / 255f, orig[i * 4 + 2] / 255f, out var hh, out S[i], out V[i]);
                float warm = hh > 180 ? hh - 360 : hh; if (warm > -40 && warm < 45 && S[i] > .3f && V[i] > .05f) { wt[i] = S[i] * V[i]; hs[i] = warm * wt[i]; }
                own[i] = (sbyte)(V[i] > .015f && S[i] > .25f ? LaneOf(hh) : -1); lane[i] = -1;
                if (own[i] >= 0 && S[i] > .5f && V[i] > .5f) seed[i] = 1;
            }
            var soft = Box(Box(V, w, h, r1), w, h, r1); var dense = Box(seed, w, h, 2);
            // Missed notes are painted a dull red between the red and orange lanes' hues. Averaged hue tells them apart where single pixels cannot; nothing starts in or spreads into them.
            float red = peaks[1] > 180 ? peaks[1] - 360 : peaks[1], orange = peaks[4]; var ha = Box(hs, w, h, r1, true); var wa = Box(wt, w, h, r1);
            var missed = new bool[n]; var dull = new float[n];
            if (orange - red > 20) for (int i = 0; i < n; i++) { float hue = wa[i] > .05f ? ha[i] / wa[i] : -99; if (hue > red + 7 && hue < orange - 7) dull[i] = 1; }
            var area = Box(dull, w, h, r1 * 2); for (int i = 0; i < n; i++) missed[i] = dull[i] > 0 && area[i] > .25f;      // small spots are just noise in a normal note
            // Spread from bright lane color through the dark tinted patch. Neutral caps, rings and silver stop it.
            var q = new int[n]; var dist = new int[n]; int head = 0, tail = 0;
            for (int i = 0; i < n; i++) if (seed[i] > 0 && dense[i] > .2f && !missed[i]) { lane[i] = own[i]; q[tail++] = i; }
            while (head < tail)
            {
                int i = q[head++], x = i % w, y = i / w; if (dist[i] >= reach) continue;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int m = ny * w + nx; if (lane[m] >= 0 || missed[m] || S[m] < .45f || V[m] < .015f || (own[m] != lane[i] && V[m] > .16f)) continue;
                    lane[m] = lane[i]; dist[m] = dist[i] + 1; q[tail++] = m;
                }
            }
            // Close the black pinholes that compression leaves inside the patch.
            for (int pass = 0; pass < Math.Max(4, w / 85); pass++)
            {
                var add = new List<int>(); var who = new List<sbyte>();
                for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x; if (lane[i] >= 0 || missed[i] || V[i] > .45f) continue;
                    int c = 0; sbyte l = -1;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { sbyte t = lane[i + dy * w + dx]; if (t >= 0) { c++; l = t; } }
                    if (c >= (V[i] > .12f ? 7 : 5)) { add.Add(i); who.Add(l); }
                }
                if (add.Count == 0) break;
                for (int k = 0; k < add.Count; k++) lane[add[k]] = who[k];
            }
            for (int i = 0; i < n; i++) if (lane[i] >= 0) a[i] = V[i] > .5f ? Smooth(.40f, .60f, S[i]) : 1;
            a = Box(a, w, h, 1);     // soften the seam by one pixel
            int filled = 0; var band = new float[15];
            for (int l = 0; l < 5; l++) BandColor(targets[l * 3], targets[l * 3 + 1], targets[l * 3 + 2], out band[l * 3], out band[l * 3 + 1], out band[l * 3 + 2]);
            for (int i = 0; i < n; i++)
            {
                int l = lane[i]; if (l < 0 || a[i] < .01f) continue;
                float shade = .60f + .40f * (float)Math.Pow(Clamp01(soft[i] / .75f), .8), k = a[i];
                Mix(ref px[i * 4], band[l * 3] * shade, k); Mix(ref px[i * 4 + 1], band[l * 3 + 1] * shade, k); Mix(ref px[i * 4 + 2], band[l * 3 + 2] * shade, k);
                filled++;
            }
            return filled;
        }

        static void Mix(ref byte c, float to, float k) => c = (byte)(Clamp01(c / 255f * (1 - k) + to * k) * 255 + .5f);

        static float[] Box(float[] src, int w, int h, int rad, bool signed = false)
        {
            var t = new float[w * h]; var a = new float[w * h]; float n = rad * 2 + 1;
            for (int y = 0; y < h; y++)
            {
                double sum = 0; int o = y * w;
                for (int x = -rad; x <= rad; x++) sum += src[o + Math.Max(0, Math.Min(w - 1, x))];
                for (int x = 0; x < w; x++) { t[o + x] = (float)(sum / n); sum += src[o + Math.Min(w - 1, x + rad + 1)] - src[o + Math.Max(0, x - rad)]; }
            }
            for (int x = 0; x < w; x++)
            {
                double sum = 0;
                for (int y = -rad; y <= rad; y++) sum += t[Math.Max(0, Math.Min(h - 1, y)) * w + x];
                for (int y = 0; y < h; y++) { a[y * w + x] = signed ? (float)(sum / n) : Math.Max(0, (float)(sum / n) - 1e-6f); sum += t[Math.Min(h - 1, y + rad + 1) * w + x] - t[Math.Max(0, y - rad) * w + x]; }
            }
            return a;
        }

        static float[] BlurLuma(byte[] px, int w, int h, int rad)
        {
            var a = new float[w * h]; var t = new float[w * h];
            for (int i = 0; i < a.Length; i++) a[i] = (.299f * px[i * 4] + .587f * px[i * 4 + 1] + .114f * px[i * 4 + 2]) / 255f;
            int n = rad * 2 + 1;
            for (int y = 0; y < h; y++)
            {
                float sum = 0; int o = y * w;
                for (int x = -rad; x <= rad; x++) sum += a[o + Math.Max(0, Math.Min(w - 1, x))];
                for (int x = 0; x < w; x++) { t[o + x] = sum / n; sum += a[o + Math.Min(w - 1, x + rad + 1)] - a[o + Math.Max(0, x - rad)]; }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0;
                for (int y = -rad; y <= rad; y++) sum += t[Math.Max(0, Math.Min(h - 1, y)) * w + x];
                for (int y = 0; y < h; y++) { a[y * w + x] = sum / n; sum += t[Math.Min(h - 1, y + rad + 1) * w + x] - t[Math.Max(0, y - rad) * w + x]; }
            }
            return a;
        }
    }
}
