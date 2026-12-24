using System;
using System.IO;
using System.IO.Compression;

namespace StageTourVisuals
{
    /// <summary>
    /// Unpacks frets_rim.bin or frets_arcade.bin, our own renders of an original fret model (tools/fret.c), one per board position and state.
    /// Three planes each: neutral light, lane-colored light, coverage. Light is stored as sqrt(value / 1.6).
    /// </summary>
    internal static class FretArt
    {
        internal const int W = 1024, H = 512;
        static byte[][][] _all; static string _loaded;

        internal static float Light(byte b) { float q = b / 255f; return q * q * 1.6f; }

        internal static byte[][] Get(int slot, int state)
        {
            string want = Settings.Style.Value == FretLook.Arcade ? "frets_arcade.bin" : "frets_rim.bin";
            if (_all == null || _loaded != want) Load(want);
            return _all[(Math.Max(-2, Math.Min(2, slot)) + 2) * 2 + state];
        }

        // Distance outside the fret's rounded outline, in fret units.
        static float Edge(float x, float z)
        {
            float a = Math.Abs(x) - .16f, b = Math.Abs(z) - .11f, ax = Math.Max(a, 0), bz = Math.Max(b, 0);
            return (float)Math.Sqrt(ax * ax + bz * bz) + Math.Min(Math.Max(a, b), 0) - .24f;
        }

        static float Clamp(float x) => x < 0 ? 0 : x > 1 ? 1 : x;

        /// <summary>
        /// Turns the Rim artwork's solid center into see-through tinted glass. Values are already multiplied by coverage.
        /// Looking in at an angle, part of the opening shows the cap's inner wall and the rest shows the board.
        /// </summary>
        internal static void SeeThrough(int px, int py, int slot, int state, ref float neutral, ref float colored, ref float cover)
        {
            float rise = state == 1 ? .13f : 0, x = ((px + .5f) / W * 2 - 1) * .82f, z = ((py + .5f) / H * 2 - 1) * .82f;
            // The game camera, and where the line of sight crosses the top of the cap.
            float cx = -slot / .95f, cy = 5.075f / .95f, cz = -11.58f / .95f + .02f, k = (.018f + rise * .86f) / (cy - .034f);
            float top = Edge(x - k * (x - cx), z - k * (z - cz)) + .006f, floor = Edge(x, z) + .006f;
            float hole = Clamp((-.052f - top) / .0065f + .5f); if (hole <= 0) return;
            float wall = Clamp((floor + .060f) / .0065f + .5f) * hole, open = hole * (1 - wall), depth = Clamp((floor + .060f) / (.02f + 1.1f * rise));
            colored = colored * (1 - hole) + wall * (.10f + .30f * (1 - depth)) + open * .10f;
            neutral *= 1 - .55f * hole;
            cover *= 1 - .66f * open;
        }

        /// <summary>
        /// The part of a sustain beam that shows inside the raised button, in the same picture plane as the button itself, so rim and beam always line up.
        /// The beam is threaded through the ring: over the back rim, down through the opening, and under the front rim.
        /// shade = how much of the button to darken underneath, so the lines stay readable where they cross the bright rim.
        /// </summary>
        internal static void Beam(float u, float v, int slot, out float glow, out float core, out float shade)
        {
            float x = (u * 2 - 1) * .82f, z = (v * 2 - 1) * .82f, cx = -slot / .95f, cy = 5.075f / .95f, cz = -11.58f / .95f + .02f, k = (.018f + .13f * .86f) / (cy - .034f);
            float top = Edge(x - k * (x - cx), z - k * (z - cz)) + .006f, hole = Clamp((-.050f - top) / .012f + .5f), rim = Clamp((.004f - top) / .008f + .5f) * (1 - hole);
            float back = Clamp((z - k * (z - cz)) / .08f), over = Math.Max(hole, back * Clamp((.10f - top) / .04f)); rim *= 1 - back;      // covers the back rim with its bevel and blends into the real tail behind it
            // Same make-up as the game's tail: a hot line in the middle, a line on each side, soft light between and around them.
            // The game's tail floats a little above the board, so in the side lanes it appears very slightly further out (measured in the game).
            float ax = Math.Abs(x - slot * .003f), line = ax < .146f ? (float)Math.Exp((ax - .146f) / .015f) : Clamp(1 - (ax - .146f) / .014f), mid = Gauss(ax, .021f), inside = Clamp((.150f - ax) / .02f), around = Gauss(ax, .20f);
            float t = Clamp((z + .02f) / .50f), along = .30f + .70f * t * t * (3 - 2 * t);         // strongest where it enters, carries on through the middle, softer at the front
            glow = over * along * (.95f * line + .03f * inside + .07f * around + .55f * Gauss(ax, .030f)) + rim * (.18f + .34f * t) * around;
            core = over * along * (.95f * mid + .12f * line) + rim * (.10f + .30f * t) * Gauss(ax, .05f);
            shade = over * inside * (.40f + .45f * Math.Max(t, back));
        }

        static float Gauss(float x, float w) => (float)Math.Exp(-x * x / (w * w));

        static void Load(string name)
        {
            using var raw = typeof(FretArt).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException(name + " is missing");
            using var z = new DeflateStream(raw, CompressionMode.Decompress);
            var all = new byte[10][][]; int n = W * H;
            for (int k = 0; k < 10; k++)
            {
                all[k] = new byte[3][];
                for (int p = 0; p < 3; p++)
                {
                    var b = new byte[n]; int got = 0;
                    while (got < n) { int c = z.Read(b, got, n - got); if (c <= 0) throw new EndOfStreamException(name + " is incomplete"); got += c; }
                    for (int y = 0; y < H; y++) for (int x = 1, o = y * W; x < W; x++) b[o + x] = (byte)(b[o + x] + b[o + x - 1]);
                    all[k][p] = b;
                }
            }
            _all = all; _loaded = name;
        }
    }
}
