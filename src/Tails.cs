using System;
using System.Collections.Generic;

namespace StageTourVisuals
{
    /// <summary>
    /// Decides how one sustain tail is drawn. It only ever looks at (and briefly borrows) the game's drawing copy of a sustain;
    /// scoring keeps its own separate list and is never read or changed. No Unity types, so it can be tested on its own.
    ///
    /// Why it is needed. The game ends a sustain in two ways before its tail has run out:
    ///  - Let go within the last 1/16 note: scored as complete, but the rest of the tail is deleted at once.
    ///  - Let go earlier: drawn in the "dropped" color, which this mod makes transparent to hide missed notes.
    /// </summary>
    public static unsafe class Tails
    {
        // The game's RenderSustain struct. Checked against the running game before the hook is installed.
        public const int Start = 0x00, End = 0x08, Index = 0x14, Lane = 0x18, State = 0x1a;
        public const byte Idle = 0, Hit = 1, Missed = 2;
        public enum Draw { Normal, Finish, Fade }
        public const long FadeTime = 250_000;       // microseconds

        public static Draw Decide(byte* s, long now, HashSet<long> held)
        {
            long key = ((long)*(int*)(s + Index) << 8) | s[Lane]; byte state = s[State];
            if (state == Hit) { held.Add(key); return Draw.Normal; }
            if (state == Idle) { held.Remove(key); return Draw.Normal; }           // practice rewinds bring notes back
            if (state != Missed || !held.Contains(key)) return Draw.Normal;        // never hit: missed notes keep their own rule
            if (*(long*)(s + Start) >= *(long*)(s + End)) return now < *(long*)(s + End) ? Draw.Finish : Draw.Normal;
            // Let go early: the game has stored the moment of release as the new start. Fade out from there, then leave nothing behind.
            return now < *(long*)(s + End) && now - *(long*)(s + Start) < FadeTime ? Draw.Fade : Draw.Normal;
        }

        /// <summary>1 at the moment of release, 0 when the fade is over.</summary>
        public static float FadeLeft(byte* s, long now) { float t = Math.Max(0, now - *(long*)(s + Start)) / (float)FadeTime; return t >= 1 ? 0 : (1 - t) * (1 - t); }

        /// <summary>Calls the game's own drawing code once, with the drawing copy adjusted for that call and put back afterwards.</summary>
        public static void Render(byte* s, float* droppedColor, long now, Draw how, float r, float g, float b, float a, Action draw)
        {
            if (how == Draw.Finish)
            {
                long start = *(long*)(s + Start); byte state = s[State];
                *(long*)(s + Start) = now; s[State] = Hit;
                try { draw(); } finally { *(long*)(s + Start) = start; s[State] = state; }
            }
            else if (how == Draw.Fade)
            {
                // Drawn from the fret onwards, so no part of it slides past the fret.
                long start = *(long*)(s + Start); *(long*)(s + Start) = now;
                float r0 = droppedColor[0], g0 = droppedColor[1], b0 = droppedColor[2], a0 = droppedColor[3];
                droppedColor[0] = r; droppedColor[1] = g; droppedColor[2] = b; droppedColor[3] = a;
                try { draw(); } finally { *(long*)(s + Start) = start; droppedColor[0] = r0; droppedColor[1] = g0; droppedColor[2] = b0; droppedColor[3] = a0; }
            }
            else draw();
        }
    }
}
