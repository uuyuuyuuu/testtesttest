using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// A flying slash: a crescent of light, edge forward, sweeping out from the swing and leaving a hairline cut in the
    /// air behind it. For sword arts that cut at a distance (the Sword Saint's), as opposed to a beam that pours out.
    /// </summary>
    public class FxCrescentSlash : FxEffect
    {
        public Vector3 from, dir = Vector3.forward;
        public float range = 12f, span = 2.4f, bulge = 0.9f, thickness = 0.35f;
        public Color col = Color.white;
        public bool cutLine = true;

        private static readonly List<Vector3> pts = new List<Vector3>(24);
        private static readonly List<float> w1 = new List<float>(24), w2 = new List<float>(24), w3 = new List<float>(24);

        public FxCrescentSlash() { life = 0.5f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life;
            Vector3 f = FxMath.Flat(dir).normalized, side = FxMath.Perp(f);
            float travel = FxMath.OutCubic(Mathf.Min(1f, t / 0.75f));
            // It opens to full width as it leaves the blade, and thins as it fades.
            float open = FxMath.OutCubic(Mathf.Min(1f, t * 5f));
            float fade = 1f - FxMath.InCubic(Mathf.Clamp01((t - 0.55f) / 0.45f));
            Vector3 c = from + f * (0.8f + travel * range);
            float s = span * (0.35f + 0.65f * open);
            pts.Clear(); w1.Clear(); w2.Clear(); w3.Clear();
            const int n = 21;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1), x = u * 2f - 1f;
                // Tips swept back, the middle leading.
                pts.Add(c + side * (x * s) + f * (bulge * s * 0.5f * (1f - x * x)));
                float w = thickness * Mathf.Pow(1f - x * x, 0.8f);
                w1.Add(w * 3.2f); w2.Add(w * 1.3f); w3.Add(w * 0.45f);
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.35f * fade), pts, w1, 0.15f, 1f, 0.002f);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.85f * fade), pts, w2, 0.15f, 1f, 0.0025f);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.white, fade), pts, w3, 0.15f, 1f, 0.003f);
            // The cut it leaves: a hairline that lingers a moment longer than the crescent.
            if (cutLine)
            {
                float lineFade = 1f - Mathf.Clamp01((t - 0.3f) / 0.7f);
                Vector3 a = from + f * 0.8f, b = c;
                pts.Clear(); w1.Clear();
                pts.Add(a); w1.Add(0f);
                pts.Add(Vector3.Lerp(a, b, 0.5f)); w1.Add(thickness * 0.18f);
                pts.Add(b); w1.Add(thickness * 0.3f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(col, Color.white, 0.6f), 0.8f * lineFade), pts, w1, 0.15f, 1f, 0.0018f);
            }
            // Air torn along its edge: a few short streaks peeling off behind the tips.
            for (int k = 0; k < 6; k++)
            {
                float x = FxMath.Range(seed, k, -1f, 1f);
                Vector3 p = c + side * (x * s) - f * (0.4f + FxMath.Range(seed, k + 9, 0f, 1.2f) * t);
                d.Sprite(FxMats.Streak, FxMath.A(col, 0.5f * fade), p, 0.5f + 0.4f * Mathf.Abs(x), f.AngleFlat(), 0.0022f);
            }
        }
    }

    /// <summary>
    /// A body coming apart into rats: they burst out every which way, stream across the ground to the destination
    /// (each on its own wandering line), and pile back together there.
    /// </summary>
    public class FxRatSwarm : FxEffect
    {
        public Vector3 from, to;
        public int count = 26;
        private static Material rat;
        private static Material Rat => rat ??= MaterialPool.MatFrom("ReZero/Effects/Fx/Rat", ShaderDatabase.Transparent);

        public FxRatSwarm() { life = 1.3f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life;
            Vector3 span = FxMath.Flat(to - from);
            float dist = span.magnitude;
            Vector3 f = dist > 0.01f ? span / dist : Vector3.forward, side = FxMath.Perp(f);
            for (int i = 0; i < count; i++)
            {
                // Each rat leaves a little late, bursts sideways first, then runs for the target.
                float start = FxMath.Range(seed, i, 0f, 0.25f);
                float u = Mathf.Clamp01((t - start) / 0.7f);
                if (t < start || u >= 1f) continue;
                float burst = FxMath.Range(seed, i + 40, -1.4f, 1.4f);
                float wobble = Mathf.Sin(u * Mathf.PI * 3f + i) * 0.25f * (1f - u);
                float lane = burst * Mathf.Sin(u * Mathf.PI) + wobble;
                Vector3 p = from + f * (dist * FxMath.InOut(u)) + side * lane;
                // Facing: along its path.
                float du = 0.02f;
                float u2 = Mathf.Min(1f, u + du);
                float lane2 = burst * Mathf.Sin(u2 * Mathf.PI) + Mathf.Sin(u2 * Mathf.PI * 3f + i) * 0.25f * (1f - u2);
                Vector3 p2 = from + f * (dist * FxMath.InOut(u2)) + side * lane2;
                Vector3 v = FxMath.Flat(p2 - p);
                float rot = v.sqrMagnitude > 0.0001f ? v.AngleFlat() : f.AngleFlat();
                float size = FxMath.Range(seed, i + 80, 0.32f, 0.48f);
                // A scurrying bob.
                p += f * Mathf.Sin(age * 40f + i) * 0.02f;
                float a = Mathf.Min(1f, u * 6f) * Mathf.Min(1f, (1f - u) * 5f);
                d.Sprite(Rat, new Color(1f, 1f, 1f, a), p, size, rot, 0.0016f + i * 0.00001f);
            }
            // Dust where they break off and where they pile back up.
            float a0 = 1f - Mathf.Clamp01(t / 0.4f), a1 = FxMath.Pulse(t, 0.55f, 1f);
            d.Sprite(FxMats.Puff, new Color(0.25f, 0.21f, 0.18f, 0.45f * a0), from, 1.6f + t, age * 40f, 0.0012f);
            d.Sprite(FxMats.Puff, new Color(0.25f, 0.21f, 0.18f, 0.45f * a1), to, 1.4f, -age * 40f, 0.0012f);
        }
    }

    /// <summary>
    /// Earth diving: the ground cracks and swallows them, a mound of loose earth races along under the surface, and
    /// they burst up at the other end in a spray of dirt.
    /// </summary>
    public class FxBurrow : FxEffect
    {
        public Vector3 from, to;
        public float travelTime = 0.6f;

        public FxBurrow() { life = 1.3f; }

        public override void Draw(FxDraw d, float age)
        {
            Color dirt = new Color(0.42f, 0.33f, 0.24f), dark = new Color(0.22f, 0.17f, 0.13f);
            Vector3 f = FxMath.Flat(to - from);
            float dist = f.magnitude;
            if (dist > 0.01f) f /= dist; else f = Vector3.forward;
            // Going under: a dark hole and a ring of thrown dirt.
            float sink = 1f - Mathf.Clamp01(age / 0.5f);
            d.Sprite(FxMats.Puff, FxMath.A(dark, 0.7f * sink), from, 1.1f, 0f, 0.0011f);
            d.Sprite(FxMats.RingShade, FxMath.A(dirt, 0.7f * sink), from, 0.9f + (1f - sink) * 1.4f, age * 30f, 0.0012f);
            // The mound racing underground, leaving a ridge of churned earth that settles back.
            float u = Mathf.Clamp01((age - 0.1f) / travelTime);
            Vector3 head = from + f * dist * FxMath.InOut(u);
            for (int k = 0; k < 12; k++)
            {
                float back = k * 0.35f;
                float along = Mathf.Max(0f, dist * FxMath.InOut(u) - back);
                Vector3 p = from + f * along + FxMath.Perp(f) * (FxMath.Range(seed, k, -0.12f, 0.12f));
                float settle = 1f - Mathf.Clamp01((age - 0.1f - (along / Mathf.Max(0.1f, dist)) * travelTime) / 0.6f);
                d.Sprite(FxMats.Puff, FxMath.A(dirt, 0.55f * settle * (age < 0.1f + travelTime + 0.6f ? 1f : 0f)), p, 0.75f - k * 0.03f, k * 37f, 0.0013f);
            }
            if (u < 1f && age > 0.1f) d.Sprite(FxMats.Puff, FxMath.A(dirt, 0.9f), head, 1.05f, age * 90f, 0.0014f);
            // Coming up: a burst of dirt and stones.
            float up = age - 0.1f - travelTime;
            if (up > 0f)
            {
                float k01 = Mathf.Clamp01(up / 0.5f);
                d.Sprite(FxMats.RingShade, FxMath.A(dirt, 0.8f * (1f - k01)), to, 0.8f + k01 * 2.2f, 0f, 0.0012f);
                for (int i = 0; i < 10; i++)
                {
                    Vector3 o = FxMath.Dir(FxMath.Range(seed, i + 20, 0f, 360f)) * (k01 * FxMath.Range(seed, i + 30, 0.6f, 1.6f));
                    d.Sprite(FxMats.Puff, FxMath.A(i % 3 == 0 ? dark : dirt, 0.8f * (1f - k01)), to + o, 0.25f + 0.15f * (1f - k01), 0f, 0.0015f);
                }
            }
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>Keeping a pawn out of sight for the moment its body is somewhere else (a swarm of rats, under the ground).</summary>
    [StaticConstructorOnStartup]
    public static class MoveFx
    {
        private static readonly Graphic Empty = GraphicDatabase.Get<Graphic_Single>("ReZero/Effects/Fx/Empty", ShaderDatabase.Transparent, Vector2.one, Color.white);
        private static HediffDef hidden;
        private static HediffDef HiddenDef => hidden ??= DefDatabase<HediffDef>.GetNamedSilentFail("RZ_FxHidden");

        public static void Hide(Pawn p, int ticks)
        {
            if (p?.health == null || HiddenDef == null || !FxManager.On) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(HiddenDef) ?? p.health.AddHediff(HiddenDef);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.Max(d.ticksToDisappear, ticks);
        }

        public static bool Hidden(Pawn p, out Graphic g)
        {
            g = null;
            if (HiddenDef == null || p?.health?.hediffSet == null || !p.health.hediffSet.HasHediff(HiddenDef)) return false;
            g = Empty;
            return true;
        }
    }
}
