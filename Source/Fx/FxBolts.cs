using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// A spell bolt. With effects on it draws nothing itself: SpellBoltFx draws the head and its trail together, so
    /// they always match. With effects off, its texture is drawn as normal.
    /// </summary>
    public class Projectile_Spell : Bullet
    {
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!FxManager.On) base.DrawAt(drawLoc, flip);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 at = ExactPosition, dir = FxMath.Flat(destination - origin);
            ThingDef d = def;
            base.Impact(hitThing, blockedByShield);
            try { SpellImpactFx.Play(d, map, at, dir); } catch { }
        }
    }

    public enum BoltStyle { Generic, Fire, Ice, Wind, Crystal }

    /// <summary>What each element's bolt looks like in flight.</summary>
    public static class SpellBoltFx
    {
        private static readonly Dictionary<ThingDef, BoltStyle> styles = new Dictionary<ThingDef, BoltStyle>();
        private static readonly List<Vector3> pts = new List<Vector3>(16), rim = new List<Vector3>(16), arc = new List<Vector3>(16);
        private static readonly List<float> w1 = new List<float>(16), w2 = new List<float>(16);

        public static BoltStyle StyleOf(ThingDef d)
        {
            if (styles.TryGetValue(d, out BoltStyle s)) return s;
            string n = d.defName;
            s = n.Contains("Goa") ? BoltStyle.Fire : n.Contains("Huma") ? BoltStyle.Ice : n.Contains("Fura") ? BoltStyle.Wind : n.Contains("Minya") || n.Contains("Thorn") ? BoltStyle.Crystal : BoltStyle.Generic;
            styles[d] = s;
            return s;
        }

        public static void Draw(FxDraw d, Projectile p, List<Vector3> h, float clock)
        {
            Vector3 head = h[0];
            Vector3 dir = FxMath.Flat(p.ExactRotation * Vector3.forward);
            if (dir.sqrMagnitude < 1e-4f) dir = h.Count > 1 ? FxMath.Flat(h[0] - h[1]) : Vector3.forward;
            dir.Normalize();
            Vector3 side = FxMath.Perp(dir);
            float size = Mathf.Max(0.6f, p.def.graphicData?.drawSize.x ?? 1f);
            int seed = p.thingIDNumber;
            switch (StyleOf(p.def))
            {
                case BoltStyle.Fire: Fire(d, head, dir, side, h, size, clock, seed); break;
                case BoltStyle.Ice: Ice(d, head, dir, side, h, size, clock, seed); break;
                case BoltStyle.Wind: Wind(d, head, dir, side, h, size, clock, seed); break;
                case BoltStyle.Crystal: Crystal(d, head, dir, side, h, size, clock, seed); break;
            }
        }

        private static void Trail(FxDraw d, List<Vector3> h, int count, float width, Color col, float alpha, float yOff)
        {
            pts.Clear(); w1.Clear();
            int n = Mathf.Min(count, h.Count);
            if (n < 2) return;
            for (int k = 0; k < n; k++) { float u = k / (float)(n - 1); pts.Add(h[k]); w1.Add(width * (1f - u)); }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(col, alpha), pts, w1, 1f, 0.1f, yOff);
        }

        // Goa: a ball of fire, its flames streaming back, embers falling off it.
        private static void Fire(FxDraw d, Vector3 head, Vector3 dir, Vector3 side, List<Vector3> h, float size, float clock, int seed)
        {
            Color outer = new Color(1f, 0.35f, 0.08f), mid = new Color(1f, 0.62f, 0.2f), core = new Color(1f, 0.93f, 0.7f);
            Trail(d, h, 8, 0.55f * size, outer, 0.55f, 0.001f);
            Trail(d, h, 5, 0.25f * size, mid, 0.7f, 0.0012f);
            for (int k = 0; k < 6; k++)
            {
                float ph = Mathf.Repeat(clock * 3.2f + FxMath.Hash(seed, k), 1f);
                Vector3 at = head - dir * (0.1f + ph * 0.75f * size) + side * FxMath.Noise(clock * 6f + k * 1.7f, seed) * 0.16f * size;
                d.Sprite(FxMats.PuffGlow, FxMath.A(Color.Lerp(mid, outer, ph), (1f - ph) * 0.8f), at, (0.45f - 0.25f * ph) * size, clock * 200f + k * 60f, 0.0013f);
            }
            float flick = 0.9f + 0.1f * Mathf.Sin(clock * 37f + seed);
            d.Sprite(FxMats.Glow, FxMath.A(outer, 0.85f), head, 1.0f * size * flick, 0f, 0.0014f);
            d.Sprite(FxMats.Glow, FxMath.A(core, 1f), head, 0.42f * size, 0f, 0.0016f);
            for (int k = 0; k < 4; k++)
            {
                float ph = Mathf.Repeat(clock * 2f + FxMath.Hash(seed + 3, k), 1f);
                Vector3 at = head - dir * ph * 1.1f * size + side * (FxMath.Hash(seed + 7, k) - 0.5f) * 0.5f * size - Vector3.forward * ph * 0.15f;
                d.Sprite(FxMats.Glow, FxMath.A(mid, 1f - ph), at, 0.08f, 0f, 0.0015f);
            }
        }

        // Huma: a hard, sharp shard of ice, a thin cold line behind it and frost glittering off.
        private static void Ice(FxDraw d, Vector3 head, Vector3 dir, Vector3 side, List<Vector3> h, float size, float clock, int seed)
        {
            Color ice = new Color(0.7f, 0.9f, 1f), deep = new Color(0.35f, 0.65f, 0.95f);
            Trail(d, h, 9, 0.12f * size, ice, 0.6f, 0.001f);
            float L = 0.55f * size, W = 0.13f * size;
            rim.Clear();
            rim.Add(head + dir * L); rim.Add(head + dir * L * 0.25f + side * W); rim.Add(head - dir * L * 0.55f + side * W * 0.45f);
            rim.Add(head - dir * L * 0.7f); rim.Add(head - dir * L * 0.55f - side * W * 0.45f); rim.Add(head + dir * L * 0.25f - side * W);
            d.Sprite(FxMats.Glow, FxMath.A(deep, 0.5f), head, 0.9f * size, 0f, 0.0011f);
            d.Fan(FxMats.ShadeHard, FxMath.A(new Color(0.12f, 0.3f, 0.5f), 0.95f), head, Grow(rim, head, 1.25f), 0.0012f, 0.12f);
            d.Fan(FxMats.ShadeHard, FxMath.A(ice, 1f), head, rim, 0.0013f, 0.12f);
            rim.Clear();
            rim.Add(head + dir * L * 0.9f); rim.Add(head + dir * L * 0.2f + side * W * 0.45f); rim.Add(head - dir * L * 0.4f);
            d.Fan(FxMats.ShadeHard, FxMath.A(Color.white, 0.9f), head + dir * L * 0.2f, rim, 0.0014f, 0.12f);
            for (int k = 0; k < 5; k++)
            {
                int i = Mathf.Min(h.Count - 1, 1 + k * 2);
                float tw = 0.5f + 0.5f * Mathf.Sin(clock * 20f + k * 2.3f);
                d.Sprite(FxMats.Glow, FxMath.A(Color.white, tw * 0.8f), h[i] + side * (FxMath.Hash(seed, k) - 0.5f) * 0.3f, 0.07f + 0.04f * tw, 45f, 0.0012f);
            }
        }

        // Fura: a thin crescent of cut air, edge first, needle-sharp at the tips, with two faint lines of wind behind.
        private static void Wind(FxDraw d, Vector3 head, Vector3 dir, Vector3 side, List<Vector3> h, float size, float clock, int seed)
        {
            Color wind = new Color(0.78f, 1f, 0.84f), edge = new Color(0.95f, 1f, 0.97f);
            float R = 0.55f * size, bow = 0.22f * size;
            arc.Clear(); w1.Clear(); w2.Clear();
            for (int k = 0; k <= 12; k++)
            {
                float u = k / 12f, x = (u - 0.5f) * 2f;
                arc.Add(head + side * x * R + dir * bow * (1f - x * x));
                float wd = 0.16f * size * Mathf.Pow(1f - x * x, 0.8f);   // tapering to points at both ends
                w1.Add(wd); w2.Add(wd * 0.4f);
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(wind, 0.55f), arc, Scale(w1, 2.2f), 0f, 1f, 0.0011f);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(wind, 0.95f), arc, w1, 0f, 1f, 0.0012f);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(edge, 1f), arc, w2, 0f, 1f, 0.0013f);
            // Speed lines from each tip, and one from the middle.
            for (int s = -1; s <= 1; s++)
            {
                pts.Clear(); w1.Clear();
                Vector3 off = side * s * R * 0.85f + dir * (s == 0 ? bow : bow * 0.1f);
                int n = Mathf.Min(7, h.Count);
                for (int k = 0; k < n; k++) { float u = k / Mathf.Max(1f, n - 1f); pts.Add(h[k] + off * (1f - u * 0.4f)); w1.Add(0.035f * size * (1f - u)); }
                if (n >= 2) d.Ribbon(FxMats.GlowStrip, FxMath.A(wind, s == 0 ? 0.25f : 0.5f), pts, w1, 1f, 0.1f, 0.001f);
            }
        }

        // Minya: a stake of crystallised purple mana, burning with pale violet flame.
        private static void Crystal(FxDraw d, Vector3 head, Vector3 dir, Vector3 side, List<Vector3> h, float size, float clock, int seed)
        {
            Color violet = new Color(0.62f, 0.38f, 1f), pale = new Color(0.88f, 0.78f, 1f), dark = new Color(0.25f, 0.1f, 0.45f);
            Trail(d, h, 7, 0.2f * size, violet, 0.45f, 0.001f);
            for (int k = 0; k < 5; k++)
            {
                float ph = Mathf.Repeat(clock * 2.6f + FxMath.Hash(seed, k), 1f);
                Vector3 at = head - dir * (0.2f + ph * 0.7f) * size + side * FxMath.Noise(clock * 5f + k, seed) * 0.15f * size;
                d.Sprite(FxMats.PuffGlow, FxMath.A(pale, (1f - ph) * 0.6f), at, (0.3f - 0.15f * ph) * size, clock * 150f + k * 70f, 0.0011f);
            }
            float L = 0.6f * size, W = 0.1f * size;
            rim.Clear();
            rim.Add(head + dir * L); rim.Add(head + dir * L * 0.4f + side * W); rim.Add(head - dir * L * 0.8f + side * W * 0.7f);
            rim.Add(head - dir * L); rim.Add(head - dir * L * 0.8f - side * W * 0.7f); rim.Add(head + dir * L * 0.4f - side * W);
            d.Sprite(FxMats.Glow, FxMath.A(violet, 0.6f), head, 1f * size, 0f, 0.0012f);
            d.Fan(FxMats.ShadeHard, FxMath.A(dark, 0.95f), head, Grow(rim, head, 1.25f), 0.0013f, 0.12f);
            d.Fan(FxMats.ShadeHard, FxMath.A(violet, 1f), head, rim, 0.0014f, 0.12f);
            rim.Clear();
            rim.Add(head + dir * L * 0.95f); rim.Add(head + dir * L * 0.35f + side * W * 0.5f); rim.Add(head - dir * L * 0.7f + side * W * 0.3f); rim.Add(head - dir * L * 0.6f);
            d.Fan(FxMats.ShadeHard, FxMath.A(pale, 1f), head, rim, 0.0015f, 0.12f);
        }

        private static readonly List<Vector3> grown = new List<Vector3>(16);
        private static List<Vector3> Grow(List<Vector3> src, Vector3 c, float f)
        {
            grown.Clear();
            foreach (Vector3 v in src) grown.Add(c + (v - c) * f);
            return grown;
        }

        private static readonly List<float> scaled = new List<float>(16);
        private static List<float> Scale(List<float> src, float f)
        {
            scaled.Clear();
            foreach (float v in src) scaled.Add(v * f);
            return scaled;
        }
    }
}
