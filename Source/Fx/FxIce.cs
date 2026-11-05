using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Emilia's ice: hard-edged crystal, pale and see-through with a bright facet and a cold white rim, never a soft
    // blob. Everything here is built from one crystal shape: pillars, stabs, the cage bars, wing feathers, flower petals.

    public static class IceShapes
    {
        private static readonly List<Vector3> rim = new List<Vector3>(8), facet = new List<Vector3>(8), line = new List<Vector3>(8);
        private static readonly List<float> lw = new List<float>(8);
        public static readonly Color Body = new Color(0.6f, 0.8f, 0.97f), Light = new Color(0.92f, 0.98f, 1f), Edge = new Color(0.85f, 0.95f, 1f);

        /// <summary>One crystal: a pointed, slightly lopsided hexagonal prism seen side on, growing from its base along up.</summary>
        public static void Crystal(FxDraw d, Vector3 at, Vector3 up, float h, float w, float alpha, float y, int seed)
        {
            if (h <= 0.02f || alpha <= 0.01f) return;
            up = FxMath.Flat(up).normalized;
            Vector3 side = FxMath.Perp(up) * (w * 0.5f);
            float sl = FxMath.Range(seed, 1, 0.66f, 0.8f), sr = FxMath.Range(seed, 2, 0.7f, 0.86f);
            Vector3 b0 = at - side, b1 = at + side, s1 = at + side * 0.92f + up * h * sr, s0 = at - side * 0.95f + up * h * sl, tip = at + up * h + side * FxMath.Range(seed, 3, -0.25f, 0.25f);
            rim.Clear(); rim.Add(b0); rim.Add(b1); rim.Add(s1); rim.Add(tip); rim.Add(s0);
            d.Fan(FxMats.ShadeHard, FxMath.A(Body, 0.72f * alpha), (b0 + b1 + tip) / 3f, rim, y);
            // The lit face: the right half, from a ridge up the middle.
            Vector3 ridge0 = at + side * 0.15f, ridge1 = tip;
            facet.Clear(); facet.Add(ridge0); facet.Add(b1); facet.Add(s1); facet.Add(ridge1);
            d.Fan(FxMats.ShadeHard, FxMath.A(Light, 0.45f * alpha), (ridge0 + s1 + ridge1) / 3f, facet, y + 0.00005f);
            line.Clear(); lw.Clear();
            line.Add(b0); line.Add(s0); line.Add(tip); line.Add(s1); line.Add(b1);
            float ew = Mathf.Clamp(w * 0.07f, 0.015f, 0.06f);
            for (int i = 0; i < line.Count; i++) lw.Add(ew);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Edge, 0.8f * alpha), line, lw, 0.2f, 0.8f, y + 0.0001f);
            line.Clear(); lw.Clear();
            line.Add(ridge0); line.Add(ridge1); lw.Add(ew * 0.6f); lw.Add(ew * 0.6f);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Light, 0.55f * alpha), line, lw, 0.2f, 0.8f, y + 0.0001f);
        }

        /// <summary>A filled ellipse.</summary>
        public static void Disc(FxDraw d, Material m, Color c, Vector3 at, float rx, float rz, float y, int n = 12)
        {
            rim.Clear();
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; rim.Add(at + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz)); }
            d.Fan(m, c, at, rim, y);
        }

        public static void Tri(FxDraw d, Material m, Color c, Vector3 a, Vector3 b, Vector3 e, float y)
        {
            rim.Clear(); rim.Add(a); rim.Add(b); rim.Add(e);
            d.Fan(m, c, (a + b + e) / 3f, rim, y);
        }

        /// <summary>Glittering ice dust.</summary>
        public static void Glitter(FxDraw d, Vector3 c, float radius, int n, float clock, float alpha, int seed, float y = 0.0035f)
        {
            for (int k = 0; k < n; k++)
            {
                float tw = Mathf.Sin(clock * FxMath.Range(seed, k, 3f, 7f) + k * 1.7f);
                if (tw < 0.2f) continue;
                Vector3 o = FxMath.Dir(FxMath.Range(seed, k + 50, 0f, 360f)) * radius * Mathf.Sqrt(FxMath.Hash(seed, k + 90));
                d.Sprite(FxMats.Glow, FxMath.A(Light, alpha * tw), c + o, 0.09f + 0.06f * tw, 0f, y);
            }
        }
    }

    /// <summary>Ul Huma: a pillar bursting out of the ground. Al Huma: one enormous pillar dropped out of the sky.</summary>
    public class FxIcePillar : FxEffect
    {
        public Vector3 at;
        public bool fall;
        public float height = 2f, width = 0.6f;

        public FxIcePillar() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            if (fall) { Fall(d, age); return; }
            float grow = FxMath.OutBack(age / 0.12f);
            float fade = 1f - Mathf.Clamp01((age - (life - 0.5f)) / 0.5f);
            d.Sprite(FxMats.Glow, FxMath.A(IceShapes.Body, 0.5f * fade), at, width * 3.5f, 0f, d.Ground + 0.001f);
            d.Sprite(FxMats.Ring, FxMath.A(IceShapes.Light, 0.8f * (1f - Mathf.Clamp01(age / 0.4f))), at, width * (1.5f + 4f * Mathf.Clamp01(age / 0.4f)), 0f, d.Ground + 0.0015f);
            Vector3 b = at - Vector3.forward * width * 0.3f;
            float sink = FxMath.InCubic(Mathf.Clamp01((age - (life - 0.5f)) / 0.5f)) * height * 0.4f;
            IceShapes.Crystal(d, b + FxMath.Dir(-28f) * width * 0.5f, FxMath.Dir(-24f), height * 0.55f * grow - sink, width * 0.6f, fade, 0.0021f, seed + 1);
            IceShapes.Crystal(d, b - FxMath.Perp(Vector3.forward) * width * 0.45f, FxMath.Dir(22f), height * 0.45f * grow - sink, width * 0.5f, fade, 0.0021f, seed + 2);
            IceShapes.Crystal(d, b, Vector3.forward, height * grow - sink, width, fade, 0.0022f, seed);
            if (age < 0.3f) IceShapes.Glitter(d, at + Vector3.forward * height * 0.5f, width * 1.5f, 10, age * 10f, 1f - age / 0.3f, seed);
        }

        private void Fall(FxDraw d, float age)
        {
            const float drop = 0.8f;
            float t = Mathf.Clamp01(age / drop);
            float fade = 1f - Mathf.Clamp01((age - (life - 0.7f)) / 0.7f);
            // Its shadow darkens on the ground as it comes down.
            d.Sprite(FxMats.Puff, new Color(0.05f, 0.1f, 0.2f, 0.45f * t * fade), at, width * (1.2f + 1.2f * t), 0f, d.Ground + 0.001f);
            Vector3 b = at - Vector3.forward * width * 0.35f + Vector3.forward * 16f * (1f - FxMath.InCubic(t));
            float crack = age > drop ? Mathf.Clamp01((age - drop) / 0.2f) : 0f;
            if (crack > 0f)
            {
                d.Sprite(FxMats.Ring, FxMath.A(IceShapes.Light, (1f - crack) * 0.9f + 0.1f * fade), at, width * (1.5f + 4f * crack), 0f, d.Ground + 0.0015f);
                for (int k = 0; k < 7; k++)
                {
                    float a = FxMath.Range(seed, k, 0f, 360f);
                    IceShapes.Crystal(d, at + FxMath.Dir(a) * width * 0.6f, FxMath.Dir(a), width * FxMath.Range(seed, k + 9, 0.5f, 1f) * FxMath.OutBack(crack), width * 0.28f, fade, 0.0021f, seed + k);
                }
            }
            IceShapes.Crystal(d, b, Vector3.forward, height, width, fade, 0.0023f, seed);
            if (age < drop) d.Sprite(FxMats.Glow, FxMath.A(IceShapes.Light, 0.4f), b + Vector3.forward * height * 0.5f, width * 2.5f, 0f, 0.0022f);
        }
    }

    /// <summary>Icicle Line: a weapon of ice forms out of the particles and stabs in.</summary>
    public class FxIceStab : FxEffect
    {
        public Vector3 at, dir = Vector3.forward;
        public FxIceStab() { life = 0.45f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / 0.12f);
            float fade = 1f - Mathf.Clamp01((age - 0.2f) / 0.25f);
            Vector3 from = at + dir * Mathf.Lerp(1.3f, 0.35f, FxMath.OutCubic(t));
            IceShapes.Crystal(d, from, -dir, 0.9f, 0.14f, fade, 0.0033f, seed);
            if (age > 0.1f) d.Sprite(FxMats.Glow, FxMath.A(IceShapes.Light, fade * 0.8f), at + dir * 0.3f, 0.45f, 0f, 0.0034f);
        }
    }

    /// <summary>Icicle Line's barrier: a ring of drifting ice particles that nobody inside gets past.</summary>
    public class FxIcicleLine : FxEffect
    {
        public Vector3 at;
        public float radius = 2.5f;

        public override void Draw(FxDraw d, float age)
        {
            float fade = Mathf.Clamp01(age / 0.4f) * (1f - Mathf.Clamp01((age - (life - 0.6f)) / 0.6f));
            d.Sprite(FxMats.Glow, FxMath.A(IceShapes.Body, 0.18f * fade), at, radius * 2.2f, 0f, d.Ground + 0.001f);
            d.Band(FxMats.GlowStrip, FxMath.A(IceShapes.Light, 0.35f * fade), at, radius, 0.12f, age * 20f, 64, 1f, 0.002f);
            int n = d.Light ? 24 : 56;
            for (int k = 0; k < n; k++)
            {
                float a = FxMath.Range(seed, k, 0f, 360f) + age * FxMath.Range(seed, k + 3, 15f, 40f) * (k % 2 == 0 ? 1f : -1f);
                float r = radius + FxMath.Noise(age * 0.8f + k, seed) * 0.25f;
                float tw = 0.5f + 0.5f * Mathf.Sin(age * FxMath.Range(seed, k + 7, 3f, 8f) + k);
                d.Sprite(FxMats.Glow, FxMath.A(IceShapes.Light, fade * (0.3f + 0.7f * tw)), at + FxMath.Dir(a) * r + Vector3.forward * 0.3f * FxMath.Hash(seed, k + 11), 0.08f + 0.07f * tw, 0f, 0.003f);
            }
            // Blades hang in the ring, points turned inward.
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f + age * 10f;
                Vector3 dir = FxMath.Dir(a);
                IceShapes.Crystal(d, at + dir * (radius + 0.25f), -dir, 0.55f, 0.1f, 0.6f * fade, 0.0031f, seed + k);
            }
        }
    }

    /// <summary>Ice Age: the sky goes white over an area and snow comes down thick and fast.</summary>
    public class FxSnowfall : FxEffect
    {
        public Vector3 at;
        public float radius = 8f;

        public override void Draw(FxDraw d, float age)
        {
            float fade = Mathf.Clamp01(age / 2f) * (1f - Mathf.Clamp01((age - (life - 3f)) / 3f));
            d.Sprite(FxMats.Glow, FxMath.A(new Color(0.85f, 0.92f, 1f), 0.22f * fade), at, radius * 2.3f, 0f, d.Ground + 0.0008f);
            d.Sprite(FxMats.Puff, FxMath.A(new Color(0.95f, 0.97f, 1f), 0.16f * fade), at, radius * 2.1f, age * 3f, 0.004f);
            int n = d.Light ? 40 : 110;
            for (int k = 0; k < n; k++)
            {
                float ph = Mathf.Repeat(age * FxMath.Range(seed, k, 0.25f, 0.45f) + FxMath.Hash(seed, k + 1), 1f);
                Vector3 o = FxMath.Dir(FxMath.Range(seed, k + 2, 0f, 360f)) * radius * Mathf.Sqrt(FxMath.Hash(seed, k + 3));
                Vector3 p = at + o + new Vector3(FxMath.Noise(age * 0.7f + k, seed) * 0.5f, 0f, (1f - ph) * 2.2f - 0.6f);
                float a = fade * Mathf.Sin(ph * Mathf.PI);
                d.Sprite(FxMats.Glow, FxMath.A(Color.white, 0.85f * a), p, FxMath.Range(seed, k + 4, 0.08f, 0.16f), 0f, 0.0045f);
            }
        }
    }

    /// <summary>Absolute Zero: a white flash, frost bursting out in spikes, then the still, pale hollow of the vacuum.</summary>
    public class FxAbsoluteZero : FxEffect
    {
        public Vector3 at;
        public float radius = 9f;

        public override void Draw(FxDraw d, float age)
        {
            float o = FxMath.OutCubic(Mathf.Clamp01(age / 0.6f));
            float fade = 1f - Mathf.Clamp01((age - (life - 1.2f)) / 1.2f);
            float flash = 1f - Mathf.Clamp01(age / 0.5f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, flash), at, radius * 2.6f * o, 0f, 0.005f);
            d.Sprite(FxMats.Ring, FxMath.A(IceShapes.Light, flash + 0.25f * fade), at, radius * 2f * o, 0f, 0.004f);
            d.Sprite(FxMats.Glow, FxMath.A(new Color(0.8f, 0.9f, 1f), 0.3f * fade), at, radius * 2.2f, 0f, d.Ground + 0.0008f);
            // The vacuum: dead still, faintly lit, its edge a thin bright line.
            d.Band(FxMats.GlowStrip, FxMath.A(IceShapes.Light, 0.4f * fade * o), at, radius, 0.08f, 0f, 72, 1f, 0.0035f);
            d.Sprite(FxMats.Puff, FxMath.A(new Color(0.9f, 0.95f, 1f), 0.12f * fade), at, radius * 2f * o, age * 1.5f, 0.004f);
            int n = d.Light ? 16 : 30;
            for (int k = 0; k < n; k++)
            {
                float a = k * 360f / n + FxMath.Range(seed, k, -6f, 6f);
                float reach = radius * FxMath.Range(seed, k + 20, 0.35f, 0.8f) * o;
                Vector3 dir = FxMath.Dir(a);
                IceShapes.Crystal(d, at + dir * reach * 0.25f, dir, reach * 0.75f, 0.12f + 0.25f * FxMath.Hash(seed, k + 40), fade, 0.0021f, seed + k);
            }
            IceShapes.Glitter(d, at, radius, d.Light ? 20 : 50, age, 0.8f * fade, seed);
        }
    }

    /// <summary>Cocytus: bars of ice shoot up around the enemy, the ground comes with them, and the cage rises into the air.</summary>
    public class FxIceCage : FxEffect
    {
        public Vector3 at;
        public float radius = 3.5f;
        private static readonly List<Vector3> slab = new List<Vector3>(24);

        public override void Draw(FxDraw d, float age)
        {
            float rise = FxMath.OutBack(age / 0.5f);
            float lift = Mathf.Clamp01((age - 0.7f) / 4f) * 2.6f;
            float drop = Mathf.Clamp01((age - 6.4f) / 0.27f);
            lift *= 1f - FxMath.InCubic(drop);
            float fade = 1f - Mathf.Clamp01((age - 6.6f) / 0.6f);
            Vector3 up = Vector3.forward * lift;
            d.Sprite(FxMats.Puff, new Color(0.05f, 0.08f, 0.15f, 0.5f * fade * Mathf.Clamp01(lift)), at, radius * 2.2f, 0f, d.Ground + 0.001f);
            // The torn-up floor.
            slab.Clear();
            for (int i = 0; i < 16; i++) slab.Add(at + up + FxMath.Dir(i * 22.5f) * radius * (0.95f + 0.1f * FxMath.Hash(seed, i)) - Vector3.forward * 0.2f);
            d.Fan(FxMats.ShadeHard, FxMath.A(new Color(0.45f, 0.4f, 0.35f), 0.75f * fade * Mathf.Clamp01(lift * 2f)), at + up, slab, 0.0019f);
            int n = 14;
            for (int k = 0; k < n; k++)
            {
                float a = k * 360f / n;
                Vector3 p = at + up + FxMath.Dir(a) * radius;
                // The back bars are drawn under the pawns inside, the front ones over them.
                float y = Mathf.Sin(a * Mathf.Deg2Rad) > 0f ? 0.002f : 0.0005f;
                IceShapes.Crystal(d, p, Vector3.forward, 2.2f * rise, 0.32f, fade, y, seed + k);
            }
            d.Band(FxMats.GlowStrip, FxMath.A(IceShapes.Light, 0.5f * fade), at + up + Vector3.forward * 2.1f * rise, radius, 0.1f, 0f, 48, 1f, 0.0022f);
            IceShapes.Glitter(d, at + up, radius, 16, age, fade, seed);
        }
    }

    /// <summary>Ice wings on someone gliding: feathers of ice, spread and catching the wind.</summary>
    public class FxIceWings : FxEffect
    {
        public Thing flyer;
        public override bool Done => flyer == null || flyer.Destroyed || !flyer.Spawned;

        public FxIceWings() { life = 6f; }

        public override void Draw(FxDraw d, float age)
        {
            if (Done) return;
            float open = FxMath.OutBack(age / 0.3f);
            IceFx.Wings(d, flyer.DrawPos, open, age, seed);
        }
    }

    public static class IceFx
    {
        public static void Wings(FxDraw d, Vector3 at, float open, float clock, int seed)
        {
            Vector3 root = at + Vector3.forward * 0.25f;
            float flap = Mathf.Sin(clock * 5f) * 6f;
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 5; k++)
                {
                    float a = s * (25f + k * 14f + flap) * open;
                    float len = (1.25f - k * 0.13f) * open;
                    IceShapes.Crystal(d, root + Vector3.right * s * 0.12f, FxMath.Dir(a), len, 0.2f - k * 0.02f, 0.85f, 0.0005f + k * 0.00002f, seed + k + (s > 0 ? 10 : 0));
                }
        }

        /// <summary>What ice leaves on a person: the Huma veil, frost, a body frozen solid, flowers in the wounds, Puck.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            HediffSet set = p.health.hediffSet;
            if (RZ_IceDefOf.RZ_HumaVeil == null) return;
            Vector3 c = p.DrawPos;
            Hediff veil = set.GetFirstHediffOfDef(RZ_IceDefOf.RZ_HumaVeil);
            if (veil != null)
            {
                float s = 0.4f + 0.6f * veil.Severity;
                float wob = 1f + 0.03f * Mathf.Sin(clock * 3f + p.thingIDNumber);
                d.Sprite(FxMats.Glow, new Color(0.35f, 0.7f, 1f, 0.22f * s), c, 2.2f * wob, 0f, 0.0028f);
                d.Sprite(FxMats.Ring, new Color(0.65f, 0.9f, 1f, 0.6f * s), c, 1.9f * wob, clock * 15f, 0.0029f);
                d.Band(FxMats.GlowStrip, new Color(0.85f, 0.97f, 1f, 0.3f * s), c + Vector3.forward * 0.15f, 0.55f * wob, 0.05f, clock * 40f, 32, 1f, 0.003f);
                for (int k = 0; k < 3; k++)
                    d.Sprite(FxMats.Glow, new Color(0.8f, 0.95f, 1f, 0.7f * s), c + FxMath.Dir(clock * 70f + k * 120f) * 0.85f, 0.14f, 0f, 0.003f);
            }
            Hediff freezing = set.GetFirstHediffOfDef(RZ_IceDefOf.RZ_Freezing);
            if (freezing != null && !d.Light) IceShapes.Glitter(d, c, 0.6f, Mathf.RoundToInt(4 + 10 * freezing.Severity), clock, 0.4f + 0.5f * freezing.Severity, p.thingIDNumber);
            if (set.HasHediff(RZ_IceDefOf.RZ_FrozenSolid))
            {
                int id = p.thingIDNumber;
                float sz = Mathf.Clamp(p.BodySize, 0.6f, 2.5f);
                IceShapes.Crystal(d, c - Vector3.forward * 0.5f * sz, Vector3.forward, 1.3f * sz, 0.95f * sz, 0.75f, 0.0024f, id);
                IceShapes.Crystal(d, c - Vector3.forward * 0.45f * sz + Vector3.right * 0.4f * sz, FxMath.Dir(28f), 0.8f * sz, 0.45f * sz, 0.7f, 0.0025f, id + 1);
                IceShapes.Crystal(d, c - Vector3.forward * 0.45f * sz - Vector3.right * 0.38f * sz, FxMath.Dir(-32f), 0.7f * sz, 0.4f * sz, 0.7f, 0.0025f, id + 2);
            }
            int fi = 0;
            for (int i = 0; i < set.hediffs.Count; i++)
            {
                if (set.hediffs[i].def != RZ_IceDefOf.RZ_IceFlower) continue;
                Hediff f = set.hediffs[i];
                int h = f.Part?.Index ?? fi;
                Vector3 at = c + new Vector3(FxMath.Range(h, 1, -0.3f, 0.3f), 0f, FxMath.Range(h, 2, -0.25f, 0.35f));
                float size = 0.1f + 0.22f * f.Severity;
                for (int k = 0; k < 6; k++)
                    IceShapes.Crystal(d, at, FxMath.Dir(k * 60f + h * 13f), size, size * 0.45f, 0.9f, 0.0031f, h + k);
                d.Sprite(FxMats.Glow, new Color(1f, 0.35f, 0.4f, 0.35f + 0.5f * f.Severity), at, size * 0.9f, 0f, 0.0032f);
                fi++;
            }
            Hediff puck = set.GetFirstHediffOfDef(RZ_IceDefOf.RZ_Puck);
            if (puck != null && puck.CurStageIndex == 2 && p.Spawned && PuckArts.Out(p) == null) PuckSprite(d, p, clock);
        }

        private static readonly List<Vector3> tail = new List<Vector3>(8);
        private static readonly List<float> tw = new List<float>(8);

        private static Material[] puckMats;

        /// <summary>Puck, palm-sized, floating at the shoulder and looking the way his contractor looks.</summary>
        public static void PuckSprite(FxDraw d, Pawn p, float clock)
        {
            puckMats ??= new[] { "north", "east", "south", "west" }.Select(s => MaterialPool.MatFrom("Things/ReZero/Puck/Puck_" + s, ShaderDatabase.Transparent)).ToArray();
            Vector3 c = PuckArts.Shoulder(p, clock);
            d.Sprite(FxMats.Glow, new Color(0.7f, 0.95f, 0.8f, 0.2f), c, 0.8f, 0f, 0.0036f);
            d.Sprite(puckMats[p.Rotation.AsInt], new Color(1f, 1f, 1f, 1f), c + Vector3.forward * 0.12f, 0.62f, 0f, 0.0038f);
        }

        /// <summary>Puck: a small grey cat floating at the shoulder, tail curling.</summary>
        public static void Puck(FxDraw d, Vector3 pawn, float clock, int seed)
        {
            Vector3 c = pawn + new Vector3(0.38f, 0f, 0.55f + 0.05f * Mathf.Sin(clock * 2.2f));
            Color fur = new Color(0.68f, 0.69f, 0.74f, 0.97f), dark = new Color(0.3f, 0.31f, 0.36f, 0.97f), pink = new Color(1f, 0.65f, 0.72f, 0.97f);
            d.Sprite(FxMats.Glow, new Color(0.7f, 0.95f, 0.75f, 0.22f), c, 0.75f, 0f, 0.0036f);
            // Tail, then body, head, ears.
            tail.Clear(); tw.Clear();
            for (int i = 0; i < 7; i++)
            {
                float s = i / 6f;
                tail.Add(c + new Vector3(-0.1f - 0.14f * s, 0f, -0.08f + 0.18f * s * s + 0.03f * Mathf.Sin(clock * 3f + s * 3f)));
                tw.Add(Mathf.Lerp(0.07f, 0.035f, s));
            }
            d.Ribbon(FxMats.ShadeHard, fur, tail, tw, 0.3f, 0.7f, 0.0037f);
            IceShapes.Disc(d, FxMats.ShadeHard, fur, c - Vector3.forward * 0.06f, 0.11f, 0.09f, 0.00372f);
            Vector3 head = c + Vector3.forward * 0.07f;
            IceShapes.Tri(d, FxMats.ShadeHard, fur, head + new Vector3(-0.11f, 0f, 0.03f), head + new Vector3(-0.03f, 0f, 0.07f), head + new Vector3(-0.1f, 0f, 0.16f), 0.00374f);
            IceShapes.Tri(d, FxMats.ShadeHard, fur, head + new Vector3(0.11f, 0f, 0.03f), head + new Vector3(0.03f, 0f, 0.07f), head + new Vector3(0.1f, 0f, 0.16f), 0.00374f);
            IceShapes.Tri(d, FxMats.ShadeHard, pink, head + new Vector3(-0.095f, 0f, 0.05f), head + new Vector3(-0.05f, 0f, 0.07f), head + new Vector3(-0.09f, 0f, 0.12f), 0.00375f);
            IceShapes.Tri(d, FxMats.ShadeHard, pink, head + new Vector3(0.095f, 0f, 0.05f), head + new Vector3(0.05f, 0f, 0.07f), head + new Vector3(0.09f, 0f, 0.12f), 0.00375f);
            IceShapes.Disc(d, FxMats.ShadeHard, fur, head, 0.12f, 0.1f, 0.00376f);
            bool blink = Mathf.Repeat(clock + seed * 0.37f, 4f) < 0.12f;
            IceShapes.Disc(d, FxMats.ShadeHard, dark, head + new Vector3(-0.045f, 0f, 0.01f), 0.022f, blink ? 0.004f : 0.026f, 0.00378f, 8);
            IceShapes.Disc(d, FxMats.ShadeHard, dark, head + new Vector3(0.045f, 0f, 0.01f), 0.022f, blink ? 0.004f : 0.026f, 0.00378f, 8);
            IceShapes.Disc(d, FxMats.ShadeHard, pink, head + new Vector3(0f, 0f, -0.03f), 0.016f, 0.012f, 0.00378f, 6);
        }
    }
}
