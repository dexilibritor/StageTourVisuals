using System;

namespace StageTourVisuals
{
    public enum FlameLook { Off, Smooth, Crown, Lively }

    /// <summary>
    /// The flame that sits in the button while a sustain is held, drawn once into a sheet of looping frames.
    /// Its base fills the whole opening, so it covers the spot where the beam enters. No Unity types, so it can be tested on its own.
    /// </summary>
    public static class Flame
    {
        public const int W = 96, H = 128, Cols = 8, Rows = 4, Frames = Cols * Rows;
        public const float Fps = 26, HalfWidth = .42f, Height = .86f;        // size of the picture in fret units

        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float Clamp(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Smooth(float a, float b, float x) { x = Clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        /// <summary>Smooth noise that repeats every 'wrap' cells in y, so scrolling by whole wraps loops without a jump.</summary>
        static float Noise(float x, float y, int wrap, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y); float fx = x - xi, fy = y - yi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int y0 = ((yi % wrap) + wrap) % wrap, y1 = (y0 + 1) % wrap;
            float a = Hash(xi, y0, seed) + (Hash(xi + 1, y0, seed) - Hash(xi, y0, seed)) * fx, b = Hash(xi, y1, seed) + (Hash(xi + 1, y1, seed) - Hash(xi, y1, seed)) * fx;
            return a + (b - a) * fy;
        }

        /// <summary>Outline of one tongue: pointed at the top, rounding out towards the base.</summary>
        static float Tip(float x, float height, float slope) => height - slope * ((float)Math.Sqrt(x * x + .0006f) - .0245f) - 1.2f * x * x;

        /// <summary>Heat 0..1. x = distance from the middle line (so both halves are exact mirror images), y = height above the front of the opening, in fret units.</summary>
        public static float Heat(FlameLook look, float x, float y, float t)
        {
            float slow = Noise(5, -t * 3, 3, 11) - .5f, lick = Noise(x * 7f + 3, y * 5f - t * 6, 6, 23) - .5f, fine = Noise(x * 15f, y * 9f - t * 10, 10, 37) - .5f;
            float up = Clamp((y - .16f) / .5f), top;                          // nothing moves down in the opening, more and more towards the tips
            switch (look)
            {
                case FlameLook.Smooth: top = Tip(x, .70f + .05f * slow, 1.95f) + .05f * lick * up; break;
                case FlameLook.Crown:
                    float arm = Tip(Math.Abs(x - .185f - .05f * up), .50f - .07f * slow, 3.2f), mid = Tip(x, .74f + .06f * slow, 3.3f), gap = mid - arm;
                    top = .5f * (mid + arm + (float)Math.Sqrt(gap * gap + .0012f)) + .05f * lick * up; break;
                default:
                    float q = x * Math.Max(.4f, 1 + 1.3f * lick * up);
                    top = Math.Max(Tip(q, .70f + .10f * slow, 2.2f), Tip(Math.Abs(q - .19f), .47f + .26f * lick, 3.0f)) + (.20f * lick + .14f * fine) * up; break;
            }
            top = Math.Max(top, .31f - 1.1f * x * x);                         // always covers the opening and the back rim
            float s = x / .345f; if (s >= 1) return 0;
            float floor = .115f * (1 - (float)Math.Sqrt(Math.Max(0, 1 - s * s * s * s)));      // follows the curve of the front rim
            float body = Smooth(0, .11f + .12f * (1 - up), top - y), edge = Smooth(1, .80f, s), foot = Smooth(floor, floor + .05f, y);
            return body * edge * foot * (1 - .38f * Clamp((y - .2f) / .5f)) * (1 + (look == FlameLook.Lively ? .35f : .18f) * lick);
        }

        /// <summary>Row 0 is the bottom of the sheet. outer = whole flame, core = bright center.</summary>
        public static void Sheet(FlameLook look, out float[] outer, out float[] core)
        {
            int w = W * Cols, h = H * Rows; var a = new float[w * h]; var b = new float[w * h];
            System.Threading.Tasks.Parallel.For(0, Frames, f =>
            {
                int ox = f % Cols * W, oy = f / Cols * H; float t = f / (float)Frames;
                for (int y = 1; y < H - 1; y++) for (int x = 1; x < W / 2; x++)
                {
                    float dx = (1 - (x + .5f) * 2 / W) * HalfWidth, dy = (y + .5f) / H * Height, k = Clamp(Heat(look, dx, dy, t)); int i = (oy + y) * w + ox + x, m = (oy + y) * w + ox + W - 1 - x;
                    a[i] = a[m] = k * (.45f + .50f * k);
                    float cx = dx / (.20f * (1 - .55f * Clamp(dy / .6f))); b[i] = b[m] = k * k * (float)Math.Exp(-cx * cx) * (1 - .75f * Clamp(dy / .55f)) * .75f;
                }
            });
            outer = a; core = b;
        }
    }
}
