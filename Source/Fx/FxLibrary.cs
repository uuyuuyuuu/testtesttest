using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The shapes every other move is built from: magic circles, bursts, beams, slashes, auras, waves, mist, Gluttony's
    // maw, chains and black flames. Each is small and parametric; FxCatalog decides which ones a move gets.

    /// <summary>Somewhere an effect can be: a fixed point, or a thing it follows while it's on the map.</summary>
    public struct FxAnchor
    {
        public Thing thing;
        public Vector3 point;
        public static implicit operator FxAnchor(Vector3 v) => new FxAnchor { point = v };
        public static FxAnchor Of(Thing t) => new FxAnchor { thing = t, point = t?.DrawPos ?? Vector3.zero };
        public Vector3 Pos(Map map) { if (thing != null && thing.Spawned && thing.Map == map) point = thing.DrawPos; return point; }
    }

    /// <summary>A magic circle: rings, a turning band of runes, a star, a bright heart. On the ground, under everyone.</summary>
    public class FxSigil : FxEffect
    {
        public FxAnchor at;
        public float radius = 1f, spin = 40f;
        public Color col = Color.white;
        public int points = 7;
        public bool overhead;

        private static readonly List<Vector3> line = new List<Vector3>(4);
        private static readonly List<float> lw = new List<float>(4);

        public FxSigil() { life = 1.3f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float s = FxMath.OutBack(Mathf.Min(1f, age / 0.25f));
            float fade = age > life - 0.35f ? 1f - FxMath.InCubic((age - (life - 0.35f)) / 0.35f) : 1f;
            float y = overhead ? 0.001f : d.Ground + 0.001f;
            float r = radius * s;
            d.Sprite(FxMats.Glow, FxMath.A(col, 0.35f * fade), c, radius * 2.6f, 0f, y - 0.0005f);
            d.Sprite(FxMats.Ring, FxMath.A(col, 0.95f * fade), c, r * 2.05f, 0f, y);
            d.Band(FxMats.Runes, FxMath.A(col, 0.85f * fade), c, r * 0.8f, r * 0.24f, age * spin, 48, Mathf.Max(1f, Mathf.Round(radius * 1.5f)), y);
            d.Sprite(FxMats.Ring, FxMath.A(col, 0.7f * fade), c, r * 1.25f, 0f, y);
            // A star: every other point joined.
            for (int i = 0; i < points; i++)
            {
                line.Clear(); lw.Clear();
                float a0 = -age * spin * 0.6f + i * 360f / points, a1 = a0 + 2f * 360f / points;
                line.Add(c + FxMath.Dir(a0) * r * 0.6f); line.Add(c + FxMath.Dir(a1) * r * 0.6f);
                lw.Add(0.045f * radius); lw.Add(0.045f * radius);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.8f * fade), line, lw, 0.2f, 1f, y);
            }
            d.Sprite(FxMats.Glow, FxMath.A(Color.Lerp(col, Color.white, 0.6f), 0.7f * fade * (0.7f + 0.3f * Mathf.Sin(age * 12f))), c, radius * 0.7f, 0f, y + 0.0005f);
        }
    }

    /// <summary>A hit: a flash, a shock ring, sparks thrown out, a little smoke.</summary>
    public class FxBurst : FxEffect
    {
        public FxAnchor at;
        public float radius = 1f;
        public Color col = Color.white;
        public Color smoke = new Color(0.2f, 0.18f, 0.18f, 0.5f);
        public int sparks = 10;

        public FxBurst() { life = 0.6f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = age / life, o = FxMath.OutCubic(t);
            d.Sprite(FxMats.Glow, FxMath.A(Color.Lerp(col, Color.white, 0.5f), (1f - t) * (1f - t)), c, radius * 1.6f, 0f, 0.003f);
            d.Sprite(FxMats.Glow, FxMath.A(col, (1f - t) * 0.6f), c, radius * 3f, 0f, d.Ground);
            d.Sprite(FxMats.Ring, FxMath.A(col, (1f - t) * 0.85f), c, radius * (0.4f + 2.4f * o), 0f, 0.002f);
            for (int k = 0; k < sparks; k++)
            {
                float ang = FxMath.Range(seed, k, 0f, 360f);
                float dist = radius * FxMath.Range(seed, k + 40, 0.6f, 1.6f) * o;
                float len = radius * 0.6f * (1f - t) + 0.05f;
                Vector3 dir = FxMath.Dir(ang);
                d.Quad(FxMats.Streak, FxMath.A(Color.Lerp(col, Color.white, 0.4f), 1f - t), c + dir * dist, 0.07f * radius + 0.03f, len, ang, 0.003f);
            }
            if (d.Light) return;
            for (int k = 0; k < 6; k++)
            {
                float ang = FxMath.Range(seed, k + 90, 0f, 360f);
                d.Sprite(FxMats.Puff, FxMath.A(smoke, (1f - t) * 0.6f), c + FxMath.Dir(ang) * radius * 0.7f * o + Vector3.forward * age * 0.6f,
                    radius * (0.6f + 0.6f * t), ang + age * 50f, 0.001f);
            }
        }
    }

    /// <summary>A beam or a stream of power from one place to another, with a flickering, wavering edge.</summary>
    public class FxBeam : FxEffect
    {
        public FxAnchor from, to;
        public float width = 0.35f, jagged;
        public Color col = Color.white;
        public bool impact = true, chain;
        private bool hit;

        private static readonly List<Vector3> pts = new List<Vector3>(40);
        private static readonly List<float> w1 = new List<float>(40), w2 = new List<float>(40), w3 = new List<float>(40);

        public FxBeam() { life = 0.5f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 a = from.Pos(map), b = to.Pos(map);
            Vector3 dir = FxMath.Flat(b - a);
            float len = dir.magnitude;
            if (len < 0.05f) return;
            Vector3 side = FxMath.Perp(dir / len);
            float env = Mathf.Clamp01(age / 0.06f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.55f) / (life * 0.45f))));
            // It shoots out from the source.
            float reach = FxMath.OutCubic(Mathf.Min(1f, age / 0.08f));
            int n = Mathf.Clamp(Mathf.RoundToInt(len * 2f), 6, 36);
            pts.Clear(); w1.Clear(); w2.Clear(); w3.Clear();
            for (int i = 0; i < n; i++)
            {
                float s = reach * i / (n - 1);
                float wob = Mathf.Sin(Mathf.PI * s) * (FxMath.Noise(s * len * 0.9f - age * 9f, seed) * 0.12f * width + jagged * FxMath.Noise(s * len * 2.7f + Mathf.Floor(age * 24f) * 3.1f, seed + 7) * 0.5f);
                pts.Add(a + dir * s + side * wob);
                float taper = Mathf.Lerp(0.7f, 1f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, s * 1.2f)));
                float ww = width * taper * env * (0.85f + 0.15f * Mathf.Sin(age * 40f + s * 9f));
                w1.Add(ww * 3f); w2.Add(ww); w3.Add(ww * 0.4f);
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.55f * env), pts, w1, 0.15f, 1f, 0.001f);
            if (chain) d.Ribbon(FxMats.Runes, FxMath.A(col, 0.95f * env), pts, w2, -age * 3f, len * 0.9f - age * 3f, 0.002f);
            else
            {
                if (!d.Light) d.Ribbon(FxMats.InkGlow, FxMath.A(col, 0.8f * env), pts, w2, -age * 4f, len * 0.35f - age * 4f, 0.002f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(col, Color.white, 0.75f), env), pts, w3, 0.15f, 1f, 0.003f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(col, env * 0.8f), a, width * 3f, 0f, 0.003f);
            if (reach >= 1f)
            {
                d.Sprite(FxMats.Glow, FxMath.A(Color.Lerp(col, Color.white, 0.4f), env), b, width * 4f, 0f, 0.003f);
                if (impact && !hit) { hit = true; FxManager.Add(map, new FxBurst { at = to, col = col, radius = 0.4f + width }); }
            }
        }
    }

    /// <summary>A crescent cut, swept in an instant. Flying slashes keep going.</summary>
    public class FxSlash : FxEffect
    {
        public FxAnchor at;
        public Vector3 dir = Vector3.forward;
        public float radius = 1.2f, arc = 150f, travel;
        public Color col = Color.white;

        private static readonly List<Vector3> pts = new List<Vector3>(24);
        private static readonly List<float> w1 = new List<float>(24), w2 = new List<float>(24);

        public FxSlash() { life = 0.4f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life;
            Vector3 f = FxMath.Flat(dir).normalized;
            Vector3 c = at.Pos(map) + f * travel * t;
            float head = FxMath.OutCubic(Mathf.Min(1f, t * 2.5f));
            float fade = 1f - FxMath.InCubic(t);
            float baseAng = f.AngleFlat();
            pts.Clear(); w1.Clear(); w2.Clear();
            const int n = 20;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float a = baseAng - arc / 2f + arc * u * head;
                pts.Add(c + FxMath.Dir(a) * radius);
                float w = 0.22f * radius * Mathf.Sin(Mathf.PI * u) * (0.4f + 0.6f * u);
                w1.Add(w * 2.6f); w2.Add(w);
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.6f * fade), pts, w1, 0.15f, 1f, 0.002f);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(col, Color.white, 0.8f), fade), pts, w2, 0.15f, 1f, 0.003f);
        }
    }

    /// <summary>Power gathering on someone: a ring at their feet, motes rising, a glow on the body. Follows them.</summary>
    public class FxAura : FxEffect
    {
        public Pawn pawn;
        public Color col = Color.white;
        public float size = 1f;
        public int motes = 10;

        public FxAura() { life = 1.6f; }

        public override bool Done => pawn == null || !pawn.Spawned || pawn.Map != map;

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = pawn.DrawPos;
            float env = Mathf.Clamp01(age / 0.2f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f))));
            float pulse = 0.8f + 0.2f * Mathf.Sin(age * 9f);
            d.Sprite(FxMats.Glow, FxMath.A(col, 0.45f * env * pulse), c, size * 2.2f, 0f, 0.0015f);
            d.Sprite(FxMats.Ring, FxMath.A(col, 0.8f * env), c + Vector3.back * 0.25f, size * (1.4f + 0.2f * Mathf.Sin(age * 6f)), 0f, d.Ground + 0.001f);
            int n = d.Light ? motes / 2 : motes;
            for (int k = 0; k < n; k++)
            {
                float ph = Mathf.Repeat(FxMath.Hash(seed, k) + age * 0.9f, 1f);
                float ang = FxMath.Range(seed, k + 30, 0f, 360f);
                Vector3 p = c + FxMath.Dir(ang) * size * 0.45f * FxMath.Hash(seed, k + 60) + Vector3.forward * (ph * 1.1f * size - 0.3f)
                            + Vector3.right * FxMath.Noise(ph * 3f + k, seed) * 0.15f;
                d.Sprite(FxMats.Glow, FxMath.A(col, env * (1f - ph) * 0.9f), p, 0.18f * size, 0f, 0.002f);
            }
        }
    }

    /// <summary>Rings rolling out from someone, one after another.</summary>
    public class FxWaves : FxEffect
    {
        public FxAnchor at;
        public float radius = 6f;
        public int count = 3;
        public Color col = Color.white;
        public bool shade;

        public FxWaves() { life = 1.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            for (int k = 0; k < count; k++)
            {
                float ph = (age - k * 0.18f) / (life - (count - 1) * 0.18f);
                if (ph <= 0f || ph >= 1f) continue;
                float r = radius * 2f * FxMath.OutCubic(ph);
                d.Sprite(shade ? FxMats.RingShade : FxMats.Ring, FxMath.A(col, (1f - ph) * 0.9f), c, r, 0f, d.Ground + 0.001f + k * 0.0002f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(col, 0.5f * (1f - age / life)), c, 1.5f, 0f, 0.002f);
        }
    }

    /// <summary>A cloud that rolls in over an area, hangs, and thins out.</summary>
    public class FxMist : FxEffect
    {
        public FxAnchor at;
        public float radius = 2.5f;
        public Color col = new Color(0.1f, 0.06f, 0.14f, 0.7f);
        public bool glow;
        public int puffs = 14;

        public FxMist() { life = 2.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Clamp01(age / 0.35f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.55f) / (life * 0.45f))));
            int n = d.Light ? puffs / 2 : puffs;
            for (int k = 0; k < n; k++)
            {
                float ang = FxMath.Range(seed, k, 0f, 360f) + age * FxMath.Range(seed, k + 9, -20f, 20f);
                float dist = radius * Mathf.Sqrt(FxMath.Hash(seed, k + 33)) * (0.6f + 0.4f * FxMath.OutCubic(age / 0.6f));
                Vector3 p = c + FxMath.Dir(ang) * dist + Vector3.forward * age * 0.15f;
                d.Sprite(glow ? FxMats.PuffGlow : FxMats.Puff, FxMath.A(col, env * 0.7f), p, radius * FxMath.Range(seed, k + 70, 0.7f, 1.2f), ang * 3f + age * 25f, 0.001f + k * 0.00005f);
            }
        }
    }

    /// <summary>Gluttony's mouth: two rows of teeth closing on someone, then the bite.</summary>
    public class FxMaw : FxEffect
    {
        public FxAnchor at;
        public float size = 1.6f;
        public Color col = new Color(0.62f, 0.08f, 0.12f, 0.95f);
        public Color dark = new Color(0.06f, 0.02f, 0.03f, 0.92f);
        private bool bit;

        private static readonly List<Vector3> rim = new List<Vector3>(24), tooth = new List<Vector3>(3);

        public FxMaw() { life = 0.8f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float close = FxMath.InCubic(Mathf.Min(1f, age / 0.42f));
            float env = 1f - FxMath.InCubic(Mathf.Clamp01((age - 0.5f) / 0.3f));
            float gap = Mathf.Lerp(0.75f, 0.02f, close) * size;
            if (close >= 1f && !bit)
            {
                bit = true;
                FxManager.Shake(0.8f);
                FxManager.Add(map, new FxBurst { at = at, col = col, radius = size * 0.6f, smoke = new Color(0.3f, 0.05f, 0.06f, 0.6f) });
            }
            for (int jaw = 0; jaw < 2; jaw++)
            {
                float sgn = jaw == 0 ? 1f : -1f;
                Vector3 jc = c + Vector3.forward * sgn * gap * 0.5f;
                // The jaw: a dark crescent.
                rim.Clear();
                for (int i = 0; i <= 12; i++)
                {
                    float u = i / 12f, x = (u - 0.5f) * 2f;
                    rim.Add(jc + new Vector3(x * size, 0f, sgn * (0.35f * size * (1f - x * x) + 0.05f)));
                }
                for (int i = 12; i >= 0; i--)
                {
                    float u = i / 12f, x = (u - 0.5f) * 2f;
                    rim.Add(jc + new Vector3(x * size * 0.95f, 0f, sgn * 0.02f));
                }
                Vector3 mid = jc + Vector3.forward * sgn * 0.16f * size;
                d.Fan(FxMats.GlowStrip, FxMath.A(col, 0.6f * env), mid, rim, 0.002f, 0.02f);
                d.Fan(FxMats.Shade, FxMath.A(dark, env), mid, rim, 0.003f, 0.25f);
                // Teeth along the inner edge.
                for (int k = 0; k < 7; k++)
                {
                    float x = (k / 6f - 0.5f) * 1.7f * size;
                    float h = (0.2f + 0.08f * Mathf.Abs(Mathf.Sin(k * 1.7f))) * size;
                    tooth.Clear();
                    tooth.Add(jc + new Vector3(x - 0.09f * size, 0f, 0f));
                    tooth.Add(jc + new Vector3(x + 0.09f * size, 0f, 0f));
                    tooth.Add(jc + new Vector3(x, 0f, -sgn * h));
                    d.Fan(FxMats.ShadeHard, FxMath.A(new Color(0.95f, 0.9f, 0.82f, 1f), env), jc + new Vector3(x, 0f, -sgn * h * 0.35f), tooth, 0.004f, 0.5f);
                }
            }
        }
    }

    /// <summary>Black flames licking up from a spot: dark tongues edged in a sickly light.</summary>
    public class FxFlames : FxEffect
    {
        public FxAnchor at;
        public float radius = 1f;
        public Color edge = new Color(0.6f, 0.25f, 0.9f, 0.8f);
        public Color core = new Color(0.04f, 0.02f, 0.05f, 0.9f);

        private static readonly List<Vector3> pts = new List<Vector3>(10);
        private static readonly List<float> w1 = new List<float>(10), w2 = new List<float>(10);

        public FxFlames() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Clamp01(age / 0.15f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f))));
            int n = d.Light ? 5 : 9;
            for (int k = 0; k < n; k++)
            {
                pts.Clear(); w1.Clear(); w2.Clear();
                Vector3 b = c + FxMath.Dir(FxMath.Range(seed, k, 0f, 360f)) * radius * 0.6f * FxMath.Hash(seed, k + 5);
                float h = radius * FxMath.Range(seed, k + 10, 0.8f, 1.6f) * (0.7f + 0.3f * Mathf.Sin(age * 11f + k));
                for (int j = 0; j < 8; j++)
                {
                    float u = j / 7f;
                    pts.Add(b + Vector3.forward * h * u + Vector3.right * FxMath.Noise(u * 2f - age * 3f + k, seed) * 0.25f * radius * u);
                    float w = radius * 0.35f * (1f - u) * (1f - u * 0.2f) * env;
                    w1.Add(w * 1.8f); w2.Add(w);
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(edge, env * 0.8f), pts, w1, 0.15f, 1f, 0.001f + k * 0.0001f);
                d.Ribbon(FxMats.Shade, FxMath.A(core, env), pts, w2, 0.15f, 1f, 0.0015f + k * 0.0001f);
            }
        }
    }
}
