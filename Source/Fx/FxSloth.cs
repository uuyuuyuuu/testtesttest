using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Unseen Hands, as the anime draws them: solid black silhouettes, a crisp violet outline, a ragged violet glow
    // crawling around the edge, faint violet contour lines inside, and violet flecks coming off them. They grow out of
    // the bearer's shoulders, arc up and come down on the target; the hand opens as it arrives, grips, holds, and draws
    // back. Crushing Weight brings down a palm the size of a house on one of these arms.

    public struct HandStyle
    {
        public Color core, rim, glow, smoke, spark;
        public float edge;   // how hard the crackling outline burns (0 = the crisp outline only)

        public static readonly HandStyle Unseen = new HandStyle
        {
            core = new Color(0.035f, 0.012f, 0.06f, 0.96f), rim = new Color(0.7f, 0.32f, 1f, 1f), glow = new Color(0.5f, 0.12f, 0.95f, 1f),
            smoke = new Color(0.06f, 0.02f, 0.1f, 0.55f), spark = new Color(0.82f, 0.5f, 1f, 0.9f), edge = 1f,
        };
        // Invisible Providence: the same hands, a touch brighter at the edge.
        public static readonly HandStyle Providence = new HandStyle
        {
            core = new Color(0.03f, 0.01f, 0.05f, 0.97f), rim = new Color(0.78f, 0.4f, 1f, 1f), glow = new Color(0.55f, 0.16f, 1f, 1f),
            smoke = new Color(0.06f, 0.02f, 0.1f, 0.55f), spark = new Color(0.86f, 0.58f, 1f, 0.9f), edge = 1.15f,
        };
        // The Witch of Envy's shadow: ink-black, edged in the violet of Return by Death.
        public static readonly HandStyle Envy = new HandStyle
        {
            core = new Color(0.012f, 0.008f, 0.02f, 0.97f), rim = new Color(0.58f, 0.34f, 1f, 0.95f), glow = new Color(0.42f, 0.15f, 0.9f, 1f),
            smoke = new Color(0.03f, 0.02f, 0.05f, 0.65f), spark = new Color(0.75f, 0.6f, 1f, 0.7f), edge = 0.9f,
        };
        public static readonly HandStyle Witch = new HandStyle
        {
            core = new Color(0.05f, 0.03f, 0.02f, 0.96f), rim = new Color(1f, 0.7f, 0.36f, 0.95f), glow = new Color(0.9f, 0.45f, 0.12f, 1f),
            smoke = new Color(0.1f, 0.07f, 0.05f, 0.55f), spark = new Color(1f, 0.8f, 0.45f, 0.7f), edge = 0.8f,
        };
        public static readonly HandStyle Gentle = new HandStyle
        {
            core = new Color(0.04f, 0.03f, 0.06f, 0.9f), rim = new Color(0.74f, 0.62f, 1f, 0.85f), glow = new Color(0.55f, 0.4f, 0.95f, 1f),
            smoke = new Color(0.08f, 0.06f, 0.1f, 0.4f), edge = 0.4f,
        };

        public static HandStyle For(Pawn p)
        {
            string d = SlothUtility.SlothGene(p)?.defName ?? "";
            if (d.Contains("Providence")) return Providence;
            if (d.Contains("Crushing")) return Witch;
            return Unseen;
        }
    }

    /// <summary>
    /// One arm of shadow along a curve, drawn in layers that sort by height: glow, crackle, outline, smoke, body,
    /// contour. Everything that draws an Unseen Hand (or one of Satella's) comes through here.
    /// </summary>
    public static class ShadowLimb
    {
        public const int N = 28;
        public static readonly List<Vector3> Pts = new List<Vector3>(N);
        public static readonly List<float> W = new List<float>(N);
        private static readonly List<Vector3> inner = new List<Vector3>(N);
        private static readonly List<float> wEdge = new List<float>(N), wCrack = new List<float>(N), wAura = new List<float>(N), wLine = new List<float>(N);

        public const float YAura = -0.006f, YCrack = -0.005f, YSmoke = -0.0047f, YEdge = -0.004f, YCore = 0f, YLine = 0.0009f, YSpark = 0.0025f;

        /// <summary>Draws the arm from a to e (out to ext of its length). Returns the wrist and the way the hand points.</summary>
        public static void Draw(FxDraw d, Vector3 a, Vector3 b, Vector3 c, Vector3 e, float ext, float size, HandStyle st, float alpha,
            int seed, float clock, float writhe, bool tendril, out Vector3 wrist, out Vector3 dir)
        {
            Pts.Clear(); W.Clear(); inner.Clear(); wEdge.Clear(); wCrack.Clear(); wAura.Clear(); wLine.Clear();
            float len = 0f;
            for (int i = 0; i < N; i++)
            {
                float s = ext * i / (N - 1);
                Vector3 p = FxMath.Bezier(a, b, c, e, s);
                Vector3 tan = FxMath.Flat(FxMath.Bezier(a, b, c, e, Mathf.Min(1f, s + 0.02f)) - FxMath.Bezier(a, b, c, e, Mathf.Max(0f, s - 0.02f)));
                Vector3 side = tan.sqrMagnitude > 1e-8f ? FxMath.Perp(tan.normalized) : Vector3.right;
                p += side * FxMath.Noise(s * 3.1f - clock * 1.9f, seed) * 0.17f * Mathf.Sin(Mathf.PI * s) * writhe * size;
                // Shoulder thick, an elbow, a lean forearm, a narrow wrist. A tendril just tapers to a point.
                float width = tendril
                    ? size * 0.16f * (1f - Mathf.Pow(s / Mathf.Max(0.01f, ext), 2.2f) * 0.95f)
                    : size * (0.2f * (1f - s) + 0.12f * s + 0.045f * Mathf.Exp(-Mathf.Pow((s - 0.5f) / 0.06f, 2f)) - 0.035f * Mathf.Exp(-Mathf.Pow((s - 0.93f) / 0.035f, 2f)));
                if (i > 0) len += (p - Pts[i - 1]).magnitude;
                Pts.Add(p); W.Add(width);
                wEdge.Add(width * 1.16f + 0.045f * size); wCrack.Add(width * 1.6f + 0.07f * size); wAura.Add(width * 2.8f + 0.12f * size);
                wLine.Add(Mathf.Max(0.012f, width * 0.1f));
                inner.Add(p + side * width * 0.27f * (1f - 0.5f * s));
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(st.glow, alpha * 0.3f), Pts, wAura, 0f, 1f, YAura);
            if (st.edge > 0f)
                d.Ribbon(FxMats.InkGlow, FxMath.A(st.rim, alpha * 0.55f * Mathf.Min(1f, st.edge)), Pts, wCrack, -clock * 2.2f + seed * 0.1f, -clock * 2.2f + seed * 0.1f + len * 0.8f, YCrack);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(st.rim, alpha * 0.95f), Pts, wEdge, 0f, 1f, YEdge);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(st.core, alpha), Pts, W, 0f, 1f, YCore);
            if (!d.Light && !tendril) d.Ribbon(FxMats.GlowStrip, FxMath.A(st.rim, alpha * 0.4f), inner, wLine, 0f, 1f, YLine);
            wrist = Pts[N - 1];
            dir = FxMath.Flat(Pts[N - 1] - Pts[N - 4]);
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : FxMath.Flat(e - a).normalized;
        }

        /// <summary>Violet flecks drifting off the last arm drawn, flickering.</summary>
        public static void Sparks(FxDraw d, HandStyle st, float clock, float alpha, int seed, int count = 12)
        {
            if (st.spark.a <= 0f || Pts.Count < 2 || d.Light) return;
            for (int k = 0; k < count; k++)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(FxMath.Hash(seed + 5, k) * Pts.Count), 0, Pts.Count - 1);
                float ph = Mathf.Repeat(FxMath.Hash(seed + 9, k) + clock * 0.7f, 1f);
                Vector3 p = Pts[i] + Vector3.right * FxMath.Noise(k * 1.7f + clock, seed) * W[i] * 1.5f + Vector3.forward * (ph * 0.4f + W[i] * 0.5f);
                float flick = 0.5f + 0.5f * Mathf.Sin(clock * 23f + k * 2.1f);
                d.Sprite(FxMats.Glow, FxMath.A(st.spark, alpha * flick * (1f - ph)), p, 0.07f + 0.05f * flick, 0f, YSpark);
            }
        }

        /// <summary>Dark smoke rising off the last arm drawn.</summary>
        public static void Smoke(FxDraw d, HandStyle st, float clock, float alpha, int seed, float size)
        {
            if (d.Light || Pts.Count < 2) return;
            for (int k = 0; k < 7; k++)
            {
                float ph = Mathf.Repeat(k * 0.618f + clock * 1.4f + FxMath.Hash(seed, k), 1f);
                int i = Mathf.Clamp(Mathf.FloorToInt(FxMath.Hash(seed + 31, k) * Pts.Count), 0, Pts.Count - 1);
                Vector3 p = Pts[i] + Vector3.forward * ph * 0.45f + Vector3.right * FxMath.Noise(ph * 2f + k, seed) * 0.25f;
                d.Sprite(FxMats.Puff, FxMath.A(st.smoke, (1f - ph) * 0.45f * alpha), p, (0.22f + ph * 0.5f) * size, k * 47f + clock * 30f, YSmoke);
            }
        }
    }

    public class FxArm : FxEffect
    {
        public Pawn caster;
        public Thing target;
        public Vector3 point;
        public int index, count = 1;
        public float size = 1f, handScale = 1f;
        public HandStyle style = HandStyle.Unseen;
        public float reach = 0.3f, grip = 0.25f, hold, retract = 0.38f;
        public bool gentle, palmDown;
        public bool fist;          // a closed fist from the start, driven straight in (a punch)
        public bool flat;          // fingers together, edge first, from high above (a chop)
        public Vector3 lift;       // while holding, the hand rises by this much (a grab before a slam)
        public Vector3? origin;    // grow out of the ground here (a shadow) instead of the bearer's shoulders
        public bool tendril;       // no hand: a point that impales

        public FxArm Ready() { life = reach + grip + hold + retract; return this; }

        public override bool Done => caster == null || !caster.Spawned || caster.Map != map;

        private Vector3 Target => target != null && target.Spawned && target.Map == map ? target.DrawPos : point;

        public override void Draw(FxDraw d, float age)
        {
            float t1 = reach, t2 = reach + grip + hold;
            // A chop: reach up over the target and hang there edge-down, then snap down in the last instant.
            float poise = reach * 0.72f;
            float ext = age < t1
                ? (fist ? FxMath.InOut(age / t1) : flat ? FxMath.OutCubic(age / poise) : FxMath.OutCubic(age / t1))
                : age < t2 ? 1f : 1f - FxMath.InCubic((age - t2) / retract);
            float raised = !flat ? 0f : age < poise ? 1f : age < t1 ? 1f - FxMath.InCubic((age - poise) / (t1 - poise)) : 0f;
            float curl;
            if (fist) curl = 1f;
            else if (flat || gentle || palmDown) curl = 0.12f * FxMath.Pulse(age, t1, t2);
            else curl = age < t1 ? 0f : Mathf.Clamp01((age - t1) / Mathf.Max(0.05f, grip * 0.45f));
            if (age > t2 && !fist) curl = Mathf.Lerp(curl, 0.4f, (age - t2) / retract);
            float squeeze = gentle || palmDown || flat || fist ? 0f : Mathf.Clamp01((age - t1) / 0.12f) * (0.7f + 0.3f * Mathf.Sin(age * 38f)) * (age < t2 ? 1f : 0.3f);
            float alpha = Mathf.Clamp01(age / 0.06f) * (age > t2 ? 1f - 0.85f * FxMath.InCubic((age - t2) / retract) : 1f);
            if (ext <= 0.01f) return;

            Vector3 from = origin ?? caster.DrawPos, tgt = Target;
            if (raised > 0f) tgt += Vector3.forward * 1.5f * raised;
            if (lift != Vector3.zero && age > t1)
            {
                // Up with them, then straight back down at the end of the hold.
                float u = Mathf.Clamp01((age - t1) / Mathf.Max(0.05f, t2 - t1));
                tgt += lift * (u < 0.72f ? FxMath.OutCubic(u / 0.72f) : 1f - FxMath.InCubic((u - 0.72f) / 0.28f));
            }
            Vector3 f = FxMath.Flat(tgt - from);
            float dist = f.magnitude;
            f = dist > 0.01f ? f / dist : Vector3.forward;
            Vector3 side = FxMath.Perp(f), up = Vector3.forward;
            float spread = count > 1 ? index - (count - 1) / 2f : 0f;
            // Out of a shoulder: alternate sides, so a lone hand isn't always on the same one.
            float sh = count > 1 ? Mathf.Sign(spread == 0f ? (seed & 1) - 0.5f : spread) : ((seed & 1) == 0 ? 1f : -1f);

            Vector3 shoulder = origin.HasValue ? from + side * spread * 0.18f : from + side * (sh * 0.2f + spread * 0.12f) + up * 0.2f;
            // Several hands close on different parts of the same body. A tendril goes through.
            Vector3 end = tgt + up * (palmDown ? 0.05f : 0.12f + 0.1f * spread) + side * spread * 0.22f + (tendril ? f * 0.35f : Vector3.zero);
            // A chop lands with the edge of the palm, not the wrist: the hand's middle comes down on them.
            if (flat) end -= f * size * handScale * 1.15f * 0.42f;
            float lift0 = palmDown ? 2.2f + handScale * 0.3f : flat ? 0.9f + dist * 0.08f : fist ? 0.25f + dist * 0.05f : Mathf.Min(1.7f, 0.5f + dist * 0.22f);
            Vector3 c1 = origin.HasValue ? shoulder + up * (0.55f + 0.35f * size)
                : shoulder + up * (fist ? 0.35f : 0.7f + 0.4f * size) + side * (sh * 0.45f + spread * 0.6f) + f * (fist ? 0.4f : -0.2f);
            Vector3 c2 = end + up * lift0 - f * Mathf.Min(fist ? 0.6f : 1.3f, dist * 0.3f) + side * spread * 0.35f;

            ShadowLimb.Draw(d, shoulder, c1, c2, end, ext, size, style, alpha, seed, age, (1f - 0.6f * curl) * (fist ? 0.4f : 1f), tendril, out Vector3 wrist, out Vector3 hd);

            float hs = size * handScale * (palmDown ? Mathf.Lerp(1.35f, 1f, FxMath.OutCubic(age / t1)) : fist ? 1.2f : 1.15f);
            if (palmDown) DrawShadow(d, tgt, hs, age, t1, alpha);
            if (ext > 0.12f && !tendril) FxHand.Draw(d, wrist, hd, hs, 1f - curl, index % 2 == 1, style, alpha, squeeze, flat);
            // The drop: a smear of the hand's path, from where it hung down to where it is.
            if (flat && age > poise && age < t1 + 0.12f)
            {
                float fall = 1.5f * (1f - raised);
                float a = age < t1 ? 0.45f : 0.45f * (1f - (age - t1) / 0.12f);
                Vector3 mid = wrist + hd * hs * 0.42f + up * fall * 0.5f;
                d.Quad(FxMats.Streak, FxMath.A(style.rim, a * alpha), mid, hs * 0.8f, Mathf.Max(0.05f, fall), 0f, ShadowLimb.YAura + 0.0002f);
            }

            ShadowLimb.Smoke(d, style, age, alpha, seed, size);
            ShadowLimb.Sparks(d, style, age, alpha, seed);
        }

        private static readonly List<Vector3> shadowRim = new List<Vector3>(16);

        private void DrawShadow(FxDraw d, Vector3 at, float hs, float age, float t1, float alpha)
        {
            float g = FxMath.OutCubic(age / t1);
            shadowRim.Clear();
            float rx = hs * 0.55f * g, rz = hs * 0.42f * g;
            for (int i = 0; i < 16; i++) { float a = i / 16f * Mathf.PI * 2f; shadowRim.Add(at + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz)); }
            d.Fan(FxMats.Shade, new Color(0f, 0f, 0f, 0.42f * alpha), at, shadowRim, d.Ground + 0.001f, 0.02f);
        }
    }

    /// <summary>A hand: palm, four jointed fingers and a thumb. open 1 = splayed, 0 = a fist. Flat: fingers together, straight.</summary>
    public static class FxHand
    {
        private static readonly float[] Across = { -0.15f, -0.05f, 0.05f, 0.145f };
        private static readonly float[] Length = { 0.32f, 0.39f, 0.37f, 0.28f };
        private static readonly float[] SpreadOpen = { -17f, -6f, 5f, 15f };
        private static readonly float[] SpreadShut = { -5f, -1.5f, 1.5f, 5f };
        private static readonly float[] SegFrac = { 0.42f, 0.32f, 0.26f };
        private static readonly float[] Bend = { 30f, 58f, 72f };
        private static readonly List<Vector3> rim = new List<Vector3>(20), rimEdge = new List<Vector3>(20), rimAura = new List<Vector3>(20), finger = new List<Vector3>(6), line = new List<Vector3>(6);
        private static readonly List<float> fw = new List<float>(6), fwEdge = new List<float>(6), fwAura = new List<float>(6), fwLine = new List<float>(6);
        private const float YCore = 0.0005f;

        public static void Draw(FxDraw d, Vector3 wrist, Vector3 f, float size, float open, bool mirror, HandStyle st, float alpha, float squeeze = 0f, bool flat = false)
        {
            Vector3 r = FxMath.Perp(f);
            if (mirror) r = -r;
            float curl = 1f - open;
            Vector3 pc = wrist + f * 0.2f * size;

            // Palm.
            rim.Clear(); rimEdge.Clear(); rimAura.Clear();
            float edgeGrow = 0.05f * size;
            for (int i = 0; i < 16; i++)
            {
                // A squarish palm, narrower at the heel.
                float a = i / 16f * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float cx = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.65f), cy = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.65f);
                float along = cx * 0.21f * size;
                float across = cy * 0.2f * size * (cx < 0f ? 0.72f : 1f) * (1f - 0.14f * squeeze) * (flat ? 0.8f : 1f);
                Vector3 off = f * along + r * across;
                rim.Add(pc + off);
                rimEdge.Add(pc + off + off.normalized * edgeGrow);
                rimAura.Add(pc + off * 1.6f);
            }
            d.Fan(FxMats.GlowStrip, FxMath.A(st.glow, alpha * 0.32f), pc, rimAura, ShadowLimb.YAura, 0.02f);
            d.Fan(FxMats.ShadeHard, FxMath.A(st.rim, alpha * 0.95f), pc, rimEdge, ShadowLimb.YEdge, 0.1f);
            d.Fan(FxMats.ShadeHard, FxMath.A(st.core, alpha), pc, rim, YCore, 0.1f);

            // Fingers.
            for (int k = 0; k < 4; k++)
            {
                float ac = Across[k] / 0.22f;
                float tight = flat ? 0.75f : 1f - 0.12f * squeeze;
                Vector3 bas = pc + f * (0.18f * Mathf.Sqrt(Mathf.Max(0f, 1f - ac * ac * 0.6f))) * size + r * Across[k] * size * tight;
                float ang = (flat ? SpreadShut[k] * 0.4f : Mathf.Lerp(SpreadShut[k], SpreadOpen[k], open)) * Mathf.Deg2Rad;
                Vector3 dir = (f * Mathf.Cos(ang) + r * Mathf.Sin(ang)).normalized;
                Segment(d, bas, dir, f, r, Length[k] * size * (0.82f + 0.18f * open), flat ? 0f : curl, size, st, alpha, false);
            }
            // Thumb, from the side of the palm near the wrist.
            {
                Vector3 bas = wrist + f * 0.1f * size - r * 0.15f * size * (flat ? 0.85f : 1f);
                float ang = -(flat ? 12f : Mathf.Lerp(22f, 50f, open)) * Mathf.Deg2Rad;
                Vector3 dir = (f * Mathf.Cos(ang) + r * Mathf.Sin(ang)).normalized;
                Segment(d, bas, dir, f, r, 0.28f * size, flat ? 0f : curl, size * 1.05f, st, alpha, true);
            }
        }

        private static void Segment(FxDraw d, Vector3 bas, Vector3 dir, Vector3 f, Vector3 r, float length, float curl, float size, HandStyle st, float alpha, bool thumb)
        {
            finger.Clear(); fw.Clear(); fwEdge.Clear(); fwAura.Clear(); line.Clear(); fwLine.Clear();
            finger.Add(bas);
            Vector3 p = bas;
            int segs = thumb ? 2 : 3;
            for (int j = 0; j < segs; j++)
            {
                float b = curl * (thumb ? 45f + 25f * j : Bend[j]) * Mathf.Deg2Rad;
                // A fist folds the fingers back over the palm (toward the wrist); the thumb folds across it.
                Vector3 sd = thumb ? (dir * Mathf.Cos(b) + r * Mathf.Sin(b)).normalized : (dir * Mathf.Cos(b) - f * Mathf.Sin(b)).normalized;
                float sl = length * (thumb ? (j == 0 ? 0.55f : 0.45f) : SegFrac[j]) * (1f - 0.42f * curl);
                p += sd * sl;
                finger.Add(p);
            }
            float w0 = (thumb ? 0.088f : 0.08f) * size;
            for (int j = 0; j < finger.Count; j++)
            {
                float t = j / (float)(finger.Count - 1);
                // Long, lean fingers that thin to a claw at the tip.
                float wj = w0 * (1f - 0.45f * t * t) * (j == finger.Count - 1 ? 0.55f : 1f);
                fw.Add(wj); fwEdge.Add(wj + 0.05f * size); fwAura.Add(wj * 2.6f + 0.06f * size);
                fwLine.Add(Mathf.Max(0.01f, wj * 0.14f));
                Vector3 seg = finger[Mathf.Min(j + 1, finger.Count - 1)] - finger[Mathf.Max(j - 1, 0)];
                line.Add(finger[j] + FxMath.Perp(FxMath.Flat(seg).normalized) * wj * 0.3f);
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(st.glow, alpha * 0.3f), finger, fwAura, 0.2f, 1f, ShadowLimb.YAura);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(st.rim, alpha * 0.95f), finger, fwEdge, 0.2f, 1f, ShadowLimb.YEdge);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(st.core, alpha), finger, fw, 0.2f, 1f, YCore);
            if (!d.Light) d.Ribbon(FxMats.GlowStrip, FxMath.A(st.rim, alpha * 0.35f), line, fwLine, 0.2f, 1f, ShadowLimb.YLine);
        }
    }

    /// <summary>Where a hand closes on someone: a splash of ink, a ring of the variant's light.</summary>
    public class FxInkBurst : FxEffect
    {
        public Vector3 at;
        public float size = 1f;
        public HandStyle style = HandStyle.Unseen;

        public FxInkBurst() { life = 0.55f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life, o = FxMath.OutCubic(t);
            d.Sprite(FxMats.Glow, FxMath.A(style.glow, (1f - t) * (1f - t) * 0.5f), at, size * 1.1f, 0f, 0.003f);
            d.Sprite(FxMats.RingShade, FxMath.A(style.smoke, (1f - t) * 0.7f), at, size * (0.4f + 1.5f * o), 0f, -0.001f);
            d.Sprite(FxMats.Ring, FxMath.A(style.rim, (1f - t) * 0.6f), at, size * (0.3f + 1.9f * o), 0f, 0.001f);
            for (int k = 0; k < 9; k++)
            {
                float ang = FxMath.Range(seed, k, 0f, 360f);
                float len = size * FxMath.Range(seed, k + 50, 0.35f, 0.9f) * FxMath.OutCubic(Mathf.Min(1f, t * 2.2f));
                Vector3 dir = FxMath.Dir(ang);
                d.Quad(FxMats.StreakShade, FxMath.A(style.core, 1f - t), at + dir * (len * 0.5f + 0.1f * size), 0.09f * size, len, ang, 0.002f);
            }
        }
    }

    /// <summary>The palm hitting the ground: a shockwave, radial cracks, a wall of dust.</summary>
    public class FxSlam : FxEffect
    {
        public Vector3 at;
        public float radius = 3f;
        public Color dust = new Color(0.36f, 0.32f, 0.27f, 0.7f);
        public HandStyle style = HandStyle.Witch;
        private bool shook;
        private static readonly List<Vector3> crack = new List<Vector3>(12);
        private static readonly List<float> cw = new List<float>(12);

        public FxSlam() { life = 1.4f; }

        public override void Draw(FxDraw d, float age)
        {
            if (!shook) { shook = true; FxManager.Shake(Mathf.Min(4f, 1f + radius * 0.5f)); }
            float t = age / life, o = FxMath.OutCubic(Mathf.Min(1f, age / 0.45f));
            d.Sprite(FxMats.Glow, FxMath.A(style.rim, (1f - t) * (1f - t) * 0.7f), at, radius * 1.4f, 0f, 0.002f);
            d.Sprite(FxMats.RingShade, FxMath.A(dust, (1f - t) * 0.8f), at, radius * 2f * (0.2f + 1.1f * o), 0f, -0.002f);
            d.Sprite(FxMats.Ring, FxMath.A(style.rim, (1f - t) * 0.6f), at, radius * 2f * (0.15f + 1.2f * o), 0f, 0.001f);
            // Cracks running out from the centre.
            for (int k = 0; k < 11; k++)
            {
                crack.Clear(); cw.Clear();
                float ang = FxMath.Range(seed, k, 0f, 360f);
                float reachK = radius * FxMath.Range(seed, k + 20, 0.55f, 1.05f) * FxMath.OutCubic(Mathf.Min(1f, age / 0.2f));
                Vector3 dir = FxMath.Dir(ang), side = FxMath.Perp(dir);
                for (int j = 0; j <= 7; j++)
                {
                    float s = j / 7f;
                    crack.Add(at + dir * reachK * s + side * FxMath.Noise(s * 4f + k, seed) * 0.35f * s);
                    cw.Add(Mathf.Lerp(0.16f, 0.02f, s));
                }
                d.Ribbon(FxMats.ShadeHard, new Color(0.05f, 0.04f, 0.04f, 0.85f * (1f - FxMath.InCubic(t))), crack, cw, 0.2f, 1f, -0.003f);
            }
            if (d.Light) return;
            for (int k = 0; k < 16; k++)
            {
                float ang = k * 22.5f + FxMath.Range(seed, k + 70, -8f, 8f);
                float r = radius * (0.3f + 0.9f * o) * FxMath.Range(seed, k + 90, 0.8f, 1.1f);
                d.Sprite(FxMats.Puff, FxMath.A(dust, (1f - t) * 0.55f), at + FxMath.Dir(ang) * r, radius * (0.45f + 0.5f * t), ang + age * 40f, 0.0005f);
            }
        }
    }

    /// <summary>A weight pressing in without a hand: rings closing on a point, the air going heavy (compression, a squeezed heart).</summary>
    public class FxPress : FxEffect
    {
        public Vector3 at;
        public float radius = 1f;
        public Color tint = new Color(0.1f, 0.08f, 0.12f, 0.6f);
        public Color light = new Color(0.75f, 0.6f, 0.9f, 0.5f);

        public FxPress() { life = 0.8f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life;
            for (int k = 0; k < 3; k++)
            {
                float ph = Mathf.Clamp01(t * 1.4f - k * 0.18f);
                if (ph <= 0f || ph >= 1f) continue;
                float r = radius * 2.4f * (1f - FxMath.OutCubic(ph));
                d.Sprite(FxMats.RingShade, FxMath.A(tint, (1f - ph) * 0.9f), at, r, 0f, -0.001f);
                d.Sprite(FxMats.Ring, FxMath.A(light, (1f - ph) * ph * 2f), at, r * 1.05f, 0f, 0.001f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(light, FxMath.Pulse(t, 0.5f, 1f) * 0.6f), at, radius * 1.2f, 0f, 0.002f);
        }
    }
}
