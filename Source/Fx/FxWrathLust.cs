using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Effects for Minerva's Mending Fist and Carmilla's Faceless Bride.
    //  Wrath: ember orange and gold. A strike lands as a flash with a double shockwave and cracks of light; the mana it
    //  uses streams in from far away, pulled out of the world; the quake cracks the ground in every direction.
    //  Lust: rose and pale gold. A soft veil of light rolling outward, the thin line of a captivated gaze, a heartbeat
    //  ring that slows and goes flat.

    public static class WrathLustColors
    {
        public static readonly Color Ember = new Color(1f, 0.6f, 0.25f), Gold = new Color(1f, 0.85f, 0.45f), Mend = new Color(0.75f, 1f, 0.65f),
            Rose = new Color(1f, 0.5f, 0.72f), Blush = new Color(1f, 0.82f, 0.88f);
    }

    /// <summary>A Mending Fist blow landing: flash, double shockwave, cracks of light, a green-gold bloom of healing.</summary>
    public class FxMendStrike : FxEffect
    {
        public FxAnchor at;
        public float size = 1f;
        private bool streamed;

        public FxMendStrike() { life = 1.1f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = Mathf.Clamp01(age / life);
            float s = size;
            // The impact flash.
            float flash = Mathf.Clamp01(1f - age / 0.18f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, flash), c, 1.6f * s, 0f, 0.005f);
            d.Sprite(FxMats.Glow, FxMath.A(WrathLustColors.Ember, 0.8f * (1f - t)), c, 2.2f * s, 0f, 0.004f);
            // Two shockwaves, the second a beat behind.
            for (int k = 0; k < 2; k++)
            {
                float w = Mathf.Clamp01((age - k * 0.1f) / 0.6f);
                if (w <= 0f) continue;
                d.Sprite(FxMats.Ring, FxMath.A(k == 0 ? WrathLustColors.Gold : WrathLustColors.Ember, (1f - w) * 0.9f), c, (0.6f + 3.2f * FxMath.OutCubic(w)) * s, 0f, 0.0045f);
            }
            // Cracks of light, like cause and effect splitting open.
            if (!d.Light)
                for (int k = 0; k < 7; k++)
                {
                    float ang = k * 51.4f + seed % 40;
                    float len = (0.5f + 0.9f * FxMath.OutCubic(Mathf.Clamp01(age / 0.25f))) * s * (0.7f + 0.3f * Mathf.Sin(k * 2.3f));
                    Vector3 dir = FxMath.Dir(ang);
                    d.Quad(FxMats.GlowStrip, FxMath.A(WrathLustColors.Gold, 0.9f * (1f - t)), c + dir * len * 0.5f, 0.07f * s, len, ang, 0.0046f);
                }
            // The healing bloom: motes rising.
            for (int k = 0; k < 8; k++)
            {
                float ph = Mathf.Repeat(t * 1.4f + k / 8f, 1f);
                Vector3 p = c + FxMath.Dir(k * 45f + seed % 30) * 0.35f * s + new Vector3(0f, 0f, ph * 0.9f * s);
                d.Sprite(FxMats.Glow, FxMath.A(WrathLustColors.Mend, 0.8f * (1f - ph) * (1f - t * 0.5f)), p, 0.16f * s, 0f, 0.0048f);
            }
            // And the world pays: mana pulled in from far away.
            if (!streamed && size >= 0.8f) { streamed = true; FxManager.Add(map, new FxManaInflow { at = at, count = 14 }); }
        }
    }

    /// <summary>Mana torn out of the world: streaks converging from far away onto one point.</summary>
    public class FxManaInflow : FxEffect
    {
        public FxAnchor at;
        public int count = 12;
        public float reach = 14f;

        public FxManaInflow() { life = 0.9f; }

        public override void Draw(FxDraw d, float age)
        {
            if (d.Light) return;
            Vector3 c = at.Pos(map);
            float t = Mathf.Clamp01(age / life);
            for (int k = 0; k < count; k++)
            {
                float ang = (k * 137.5f + seed) % 360f;
                float r0 = reach * (0.7f + 0.3f * Mathf.Sin(k * 1.7f));
                float ph = Mathf.Clamp01(t * 1.3f - k * 0.02f);
                float r = r0 * (1f - FxMath.InCubic(ph));
                Vector3 dir = FxMath.Dir(ang);
                Vector3 p = c + dir * r;
                float a = Mathf.Sin(Mathf.PI * ph);
                d.Quad(FxMats.GlowStrip, FxMath.A(WrathLustColors.Gold, 0.55f * a), p + dir * 0.6f, 0.09f, 1.2f, ang, 0.004f);
                d.Sprite(FxMats.Glow, FxMath.A(Color.white, 0.7f * a), p, 0.14f, 0f, 0.0042f);
            }
        }
    }

    /// <summary>The Mending Quake: cracks of light running out across the ground in every direction.</summary>
    public class FxQuakeCracks : FxEffect
    {
        public FxAnchor at;
        public float radius = 6.9f;
        private static readonly List<Vector3> pts = new List<Vector3>(12);
        private static readonly List<float> ws = new List<float>(12);

        public FxQuakeCracks() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = Mathf.Clamp01(age / life);
            float reachT = FxMath.OutCubic(Mathf.Clamp01(age / 0.4f));
            float fade = 1f - FxMath.InCubic(Mathf.Clamp01((t - 0.4f) / 0.6f));
            for (int k = 0; k < 10; k++)
            {
                pts.Clear(); ws.Clear();
                float ang = k * 36f + (seed % 17);
                Vector3 p = c;
                int n = 9;
                for (int i = 0; i < n; i++)
                {
                    float s = radius * reachT * i / (n - 1);
                    float wob = FxMath.Noise(i * 1.3f + k * 7f, seed) * 0.6f;
                    pts.Add(c + FxMath.Dir(ang + wob * 25f) * s);
                    ws.Add(0.12f * (1f - i / (float)n) + 0.03f);
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(WrathLustColors.Ember, 0.85f * fade), pts, ws, 0f, 1f, d.Ground + 0.002f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(WrathLustColors.Gold, 0.6f * fade), c, 3f, 0f, d.Ground + 0.0022f);
        }
    }

    /// <summary>The hole left where someone fell into one of Minerva's pitfalls.</summary>
    public class FxPit : FxEffect
    {
        public Vector3 at;

        public FxPit() { life = 4f; }

        public override void Draw(FxDraw d, float age)
        {
            float a = Mathf.Clamp01(1f - age / life);
            d.Sprite(FxMats.ShadeHard, new Color(0.08f, 0.06f, 0.05f, 0.75f * a), at, 1f, 0f, d.Ground + 0.0015f);
        }
    }

    /// <summary>A heartbeat ring around someone: slowing beats; with <c>flatline</c>, the last one stretches out flat and stops.</summary>
    public class FxBrideBeat : FxEffect
    {
        public FxAnchor at;
        public Color col = Color.white;
        public int beats = 3;
        public bool flatline;

        public FxBrideBeat() { life = 2.2f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map) + new Vector3(0f, 0f, 0.2f);
            float t = Mathf.Clamp01(age / life);
            // Each beat further apart than the last.
            float time = 0f;
            for (int k = 0; k < beats; k++)
            {
                float gap = 0.35f + k * 0.2f;
                float local = age - time;
                time += gap;
                if (local < 0f || local > 0.6f) continue;
                float w = local / 0.6f;
                d.Sprite(FxMats.Ring, FxMath.A(col, (1f - w) * 0.85f), c, 0.6f + 1.6f * w, 0f, 0.005f);
                d.Sprite(FxMats.Glow, FxMath.A(col, (1f - w) * 0.6f), c, 0.7f, 0f, 0.0048f);
            }
            if (flatline && age > time)
            {
                float f = Mathf.Clamp01((age - time) / 0.4f);
                float a = 1f - Mathf.Clamp01((t - 0.85f) / 0.15f);
                d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.9f * a), c, 0.05f, 1.8f * f, 90f, 0.0052f);
            }
        }
    }

    /// <summary>Threads of light between people who suddenly understand each other.</summary>
    public class FxThreads : FxEffect
    {
        public List<Pawn> pawns = new List<Pawn>();
        public Color col = WrathLustColors.Blush;

        public FxThreads() { life = 2f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / life);
            float a = Mathf.Sin(Mathf.PI * t);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i], q = pawns[(i + 1) % pawns.Count];
                if (p == null || q == null || p == q || !p.Spawned || !q.Spawned || p.Map != map || q.Map != map) continue;
                Vector3 x = p.DrawPos, y = q.DrawPos, v = FxMath.Flat(y - x);
                float len = v.magnitude;
                if (len < 0.2f) continue;
                d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.55f * a), (x + y) * 0.5f, 0.06f, len, v.AngleFlat(), 0.004f);
                float m = Mathf.Repeat(age * 0.6f + i * 0.17f, 1f);
                d.Sprite(FxMats.Glow, FxMath.A(Color.white, 0.8f * a), Vector3.Lerp(x, y, m), 0.15f, 0f, 0.0042f);
            }
        }
    }

    /// <summary>The Faceless Bride's veil of light, rolling outward from her: rose motes spiralling out, soft rings.</summary>
    public class FxBrideVeil : FxEffect
    {
        public FxAnchor at;
        public float radius = 6f;

        public FxBrideVeil() { life = 2.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = Mathf.Clamp01(age / life);
            for (int k = 0; k < 3; k++)
            {
                float w = Mathf.Clamp01((age - k * 0.3f) / 1.6f);
                if (w <= 0f || w >= 1f) continue;
                d.Sprite(FxMats.Ring, FxMath.A(WrathLustColors.Rose, 0.5f * (1f - w)), c, 1f + radius * 2f * FxMath.OutCubic(w), 0f, 0.003f);
            }
            if (d.Light) return;
            for (int k = 0; k < 24; k++)
            {
                float ph = Mathf.Clamp01(t * 1.2f - (k % 6) * 0.04f);
                float r = radius * FxMath.OutCubic(ph);
                Vector3 p = c + FxMath.Dir(k * 15f + ph * 90f) * r;
                d.Sprite(FxMats.Glow, FxMath.A(k % 3 == 0 ? WrathLustColors.Blush : WrathLustColors.Rose, 0.7f * (1f - ph)), p, 0.2f, 0f, 0.0035f);
            }
        }
    }

    public static class WrathLustFx
    {
        /// <summary>
        /// Standing effects: a captivated person's gaze locked on the Bride (a thin rose line, a slow pulse); the veil's
        /// shimmer around her; a tough heart's steady warm beat; Minerva's sprint kicking up dust.
        /// </summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            HediffSet set = p.health.hediffSet;
            Hediff_Captivated cap = set.GetFirstHediff<Hediff_Captivated>();
            if (cap?.captivator != null && cap.captivator.Spawned && cap.captivator.Map == p.Map && cap.Severity > 0.08f)
            {
                Vector3 a = p.DrawPos + new Vector3(0f, 0f, 0.25f), b = cap.captivator.DrawPos, v = FxMath.Flat(b - a);
                float len = v.magnitude;
                if (len > 0.5f && len < 32f && !d.Light)
                    d.Quad(FxMats.GlowStrip, FxMath.A(WrathLustColors.Rose, 0.12f + 0.25f * cap.Severity), (a + b) * 0.5f, 0.035f, len, v.AngleFlat(), 0.0035f);
                // The heart slows as it sinks deeper.
                float rate = Mathf.Lerp(1.3f, 0.35f, cap.Severity);
                float ph = Mathf.Repeat(clock * rate + p.thingIDNumber * 0.13f, 1f);
                d.Sprite(FxMats.Ring, FxMath.A(WrathLustColors.Rose, 0.55f * (1f - ph)), a, 0.4f + 0.8f * ph, 0f, 0.0045f);
            }
            if (RZ_WrathLustDefOf.RZ_FacelessVeil != null && set.HasHediff(RZ_WrathLustDefOf.RZ_FacelessVeil))
            {
                float s = 0.5f + 0.5f * Mathf.Sin(clock * 2.2f);
                d.Sprite(FxMats.Glow, FxMath.A(WrathLustColors.Blush, 0.25f + 0.15f * s), p.DrawPos, 1.6f, 0f, 0.0028f);
                d.Sprite(FxMats.Ring, FxMath.A(WrathLustColors.Rose, 0.3f), p.DrawPos, 1.3f + 0.15f * s, clock * 12f, 0.003f);
            }
            if (RZ_WrathLustDefOf.RZ_ToughHeart != null && set.HasHediff(RZ_WrathLustDefOf.RZ_ToughHeart) && !d.Light)
            {
                float ph = Mathf.Repeat(clock * 1.1f + p.thingIDNumber * 0.07f, 1f);
                d.Sprite(FxMats.Glow, FxMath.A(new Color(0.95f, 0.85f, 0.7f), 0.35f * (1f - ph)), p.DrawPos + new Vector3(0f, 0f, 0.15f), 0.35f + 0.2f * ph, 0f, 0.004f);
            }
            if (RZ_WrathLustDefOf.RZ_WrathSprint != null && set.HasHediff(RZ_WrathLustDefOf.RZ_WrathSprint) && p.pather?.MovingNow == true && !d.Light)
            {
                Vector3 back = -p.Rotation.FacingCell.ToVector3();
                for (int k = 1; k <= 3; k++)
                    d.Sprite(FxMats.Puff, new Color(0.7f, 0.55f, 0.4f, 0.4f - k * 0.1f), p.DrawPos + back * (0.4f * k), 0.6f + k * 0.2f, clock * 40f + k * 50f, -0.01f);
            }
        }
    }
}
