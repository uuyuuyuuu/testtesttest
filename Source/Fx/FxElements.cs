using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Each element of magic has its own look, so a spell reads as fire, water, wind, earth, yin or yang before it
    // lands. The casting circle carries the element's mark, and every base spell is built from that element's pieces:
    //   Fire: a sun-wheel ringed with flame tongues; flames, pillars of fire, embers, scorch.
    //   Water: a hexagonal frost-star; ice crystals, frost creeping over the ground, ripples, droplets.
    //   Wind: three spiral arms; crescents, vortices, a funnel of air.
    //   Earth: two squares locked together; spikes of rock, cracks, dust.
    //   Yin: a dark disc with a violet crescent; fog that swallows light, gravity rings.
    //   Yang: a halo with rays; pillars of light, motes, haloes.

    public static class ElementLook
    {
        public static readonly Color Fire = new Color(1f, 0.5f, 0.15f), FireCore = new Color(1f, 0.9f, 0.6f), Ember = new Color(1f, 0.62f, 0.2f);
        public static readonly Color Water = new Color(0.55f, 0.85f, 1f), Frost = new Color(0.85f, 0.95f, 1f), Deep = new Color(0.2f, 0.4f, 0.75f);
        public static readonly Color Wind = new Color(0.7f, 1f, 0.82f), WindPale = new Color(0.9f, 1f, 0.95f);
        public static readonly Color Earth = new Color(0.78f, 0.6f, 0.36f), Rock = new Color(0.46f, 0.38f, 0.3f), RockLight = new Color(0.7f, 0.6f, 0.46f), Dust = new Color(0.55f, 0.46f, 0.34f, 0.6f);
        public static readonly Color Yin = new Color(0.62f, 0.4f, 0.95f), Void = new Color(0.05f, 0.02f, 0.09f, 0.85f);
        public static readonly Color Yang = new Color(1f, 0.9f, 0.55f), YangCore = new Color(1f, 0.98f, 0.85f);

        public static Color Of(ManaElement e) => e switch
        {
            ManaElement.Fire => Fire,
            ManaElement.Water => Water,
            ManaElement.Wind => Wind,
            ManaElement.Earth => Earth,
            ManaElement.Yin => Yin,
            _ => Yang,
        };

        private static readonly List<Vector3> line = new List<Vector3>(48);
        private static readonly List<float> lw = new List<float>(48);

        private static void Seg(FxDraw d, Material m, Color c, Vector3 a, Vector3 b, float w, float y)
        {
            line.Clear(); lw.Clear(); line.Add(a); line.Add(b); lw.Add(w); lw.Add(w);
            d.Ribbon(m, c, line, lw, 0.2f, 0.8f, y);
        }

        /// <summary>The element's casting circle. Shared by the cast effect and the circle that gathers while charging.</summary>
        public static void Sigil(FxDraw d, ManaElement e, Vector3 c, float r, float alpha, float t, float y)
        {
            if (alpha <= 0.01f || r <= 0.02f) return;
            Color col = Of(e);
            float w = Mathf.Max(0.03f, 0.04f * r);
            switch (e)
            {
                case ManaElement.Fire:
                {
                    // A sun-wheel: a bright core, a turning ring, and flame tongues licking outward.
                    d.Sprite(FxMats.Glow, FxMath.A(Fire, 0.4f * alpha), c, r * 2.7f, 0f, y - 0.0005f);
                    d.Sprite(FxMats.Ring, FxMath.A(Fire, 0.9f * alpha), c, r * 2f, 0f, y);
                    d.Sprite(FxMats.Ring, FxMath.A(Ember, 0.7f * alpha), c, r * 1.1f, 0f, y);
                    d.Band(FxMats.Runes, FxMath.A(FireCore, 0.75f * alpha), c, r * 0.78f, r * 0.2f, t * 120f, 40, Mathf.Max(1f, Mathf.Round(r * 1.5f)), y);
                    int n = 10;
                    for (int i = 0; i < n; i++)
                    {
                        line.Clear(); lw.Clear();
                        float a0 = t * 70f + i * 360f / n;
                        float flick = 0.75f + 0.25f * Mathf.Sin(t * 14f + i * 2.1f);
                        for (int k = 0; k < 5; k++)
                        {
                            float u = k / 4f;
                            line.Add(c + FxMath.Dir(a0 + u * 22f) * r * (1f + 0.42f * u * flick));
                            lw.Add(r * 0.16f * (1f - u));
                        }
                        d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(Fire, FireCore, 0.3f), 0.85f * alpha), line, lw, 0.15f, 1f, y + 0.0002f);
                    }
                    d.Sprite(FxMats.Glow, FxMath.A(FireCore, 0.8f * alpha * (0.8f + 0.2f * Mathf.Sin(t * 16f))), c, r * 0.8f, 0f, y + 0.0004f);
                    break;
                }
                case ManaElement.Water:
                {
                    // A frost-star: a hexagon frame and six branching spokes, turning slowly.
                    IceShapes.Disc(d, FxMats.Shade, FxMath.A(Deep, 0.55f * alpha), c, r * 1.02f, r * 1.02f, y - 0.0007f, 24);
                    d.Sprite(FxMats.Glow, FxMath.A(Deep, 0.35f * alpha), c, r * 2.5f, 0f, y - 0.0005f);
                    d.Sprite(FxMats.Ring, FxMath.A(Water, 0.85f * alpha), c, r * 2.05f, 0f, y);
                    float spin = t * 18f;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = spin + i * 60f;
                        Vector3 p0 = c + FxMath.Dir(a) * r * 0.9f, p1 = c + FxMath.Dir(a + 60f) * r * 0.9f;
                        Seg(d, FxMats.GlowStrip, FxMath.A(Water, 0.85f * alpha), p0, p1, w, y);
                        Vector3 tip = c + FxMath.Dir(a + 30f) * r * 0.95f;
                        Seg(d, FxMats.GlowStrip, FxMath.A(Frost, 0.9f * alpha), c, tip, w * 0.9f, y + 0.0002f);
                        Vector3 mid = c + FxMath.Dir(a + 30f) * r * 0.55f;
                        Seg(d, FxMats.GlowStrip, FxMath.A(Frost, 0.75f * alpha), mid, mid + FxMath.Dir(a + 30f + 40f) * r * 0.22f, w * 0.7f, y + 0.0002f);
                        Seg(d, FxMats.GlowStrip, FxMath.A(Frost, 0.75f * alpha), mid, mid + FxMath.Dir(a + 30f - 40f) * r * 0.22f, w * 0.7f, y + 0.0002f);
                    }
                    d.Sprite(FxMats.Glow, FxMath.A(Water, 0.6f * alpha), c, r * 0.6f, 0f, y + 0.0004f);
                    break;
                }
                case ManaElement.Wind:
                {
                    // Three spiral arms whirling round an open centre, and a thin broken ring.
                    d.Sprite(FxMats.Glow, FxMath.A(Wind, 0.22f * alpha), c, r * 2.4f, 0f, y - 0.0005f);
                    for (int s = 0; s < 3; s++)
                    {
                        line.Clear(); lw.Clear();
                        for (int k = 0; k < 14; k++)
                        {
                            float u = k / 13f;
                            line.Add(c + FxMath.Dir(t * 220f + s * 120f + u * 200f) * r * (0.18f + 0.85f * u));
                            lw.Add(w * 2.2f * Mathf.Sin(Mathf.PI * u));
                        }
                        d.Ribbon(FxMats.GlowStrip, FxMath.A(WindPale, 0.85f * alpha), line, lw, 0.15f, 1f, y + 0.0002f);
                    }
                    for (int k = 0; k < 8; k++)
                    {
                        float a0 = -t * 90f + k * 45f;
                        line.Clear(); lw.Clear();
                        for (int j = 0; j < 4; j++) { line.Add(c + FxMath.Dir(a0 + j * 8f) * r); lw.Add(w * 0.8f); }
                        d.Ribbon(FxMats.GlowStrip, FxMath.A(Wind, 0.7f * alpha), line, lw, 0.2f, 0.8f, y);
                    }
                    break;
                }
                case ManaElement.Earth:
                {
                    // Two squares locked at forty-five degrees, studded at the corners. Earth doesn't spin.
                    // Cut into the ground in stone, with only a thin amber seam of mana showing.
                    IceShapes.Disc(d, FxMats.Shade, FxMath.A(Rock, 0.45f * alpha), c, r * 1.05f, r * 1.05f, y - 0.0007f, 8);
                    for (int sq = 0; sq < 2; sq++)
                    {
                        float a = sq * 45f;
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 p0 = c + FxMath.Dir(a + i * 90f) * r, p1 = c + FxMath.Dir(a + (i + 1) * 90f) * r;
                            Seg(d, FxMats.ShadeHard, FxMath.A(sq == 0 ? new Color(0.3f, 0.24f, 0.18f) : Rock, 0.95f * alpha), p0, p1, w * 2.6f, y);
                            Seg(d, FxMats.GlowStrip, FxMath.A(Earth, 0.75f * alpha), p0, p1, w * 0.7f, y + 0.0001f);
                            IceShapes.Disc(d, FxMats.ShadeHard, FxMath.A(RockLight, 0.95f * alpha), p0, r * 0.1f, r * 0.1f, y + 0.0003f, 6);
                        }
                    }
                    for (int i = 0; i < 4; i++)
                        Seg(d, FxMats.ShadeHard, FxMath.A(new Color(0.3f, 0.24f, 0.18f), 0.85f * alpha), c + FxMath.Dir(i * 90f + 45f) * r * 0.45f, c + FxMath.Dir(i * 90f + 135f) * r * 0.45f, w * 1.6f, y + 0.0002f);
                    d.Sprite(FxMats.Glow, FxMath.A(Earth, 0.55f * alpha), c, r * 0.6f, 0f, y + 0.0004f);
                    break;
                }
                case ManaElement.Yin:
                {
                    // A disc of darkness with a violet rim, a crescent cut in it, and runes turning the wrong way.
                    IceShapes.Disc(d, FxMats.Shade, FxMath.A(Void, 0.75f * alpha), c, r, r, y - 0.0003f, 24);
                    d.Sprite(FxMats.Ring, FxMath.A(Yin, 0.95f * alpha), c, r * 2.05f, 0f, y);
                    d.Band(FxMats.Runes, FxMath.A(Yin, 0.8f * alpha), c, r * 0.72f, r * 0.18f, -t * 60f, 40, Mathf.Max(1f, Mathf.Round(r * 1.4f)), y);
                    Vector3 moon = c + FxMath.Dir(-t * 30f) * r * 0.05f;
                    IceShapes.Disc(d, FxMats.ShadeHard, FxMath.A(Yin, 0.85f * alpha), moon, r * 0.34f, r * 0.34f, y + 0.0003f, 20);
                    IceShapes.Disc(d, FxMats.ShadeHard, FxMath.A(new Color(0.06f, 0.02f, 0.1f), 0.95f * alpha), moon + FxMath.Dir(-t * 30f + 40f) * r * 0.13f, r * 0.3f, r * 0.3f, y + 0.0005f, 20);
                    break;
                }
                default:
                {
                    // A halo: a ring with rays pulsing out of it, and a white-gold heart.
                    d.Sprite(FxMats.Glow, FxMath.A(Yang, 0.45f * alpha), c, r * 2.8f, 0f, y - 0.0005f);
                    d.Sprite(FxMats.Ring, FxMath.A(YangCore, 0.95f * alpha), c, r * 1.7f, 0f, y);
                    d.Sprite(FxMats.Ring, FxMath.A(Yang, 0.6f * alpha), c, r * 2.15f, 0f, y);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = t * 20f + i * 30f;
                        float len = r * (0.5f + 0.25f * Mathf.Sin(t * 6f + i));
                        Vector3 p0 = c + FxMath.Dir(a) * r * 0.95f;
                        Seg(d, FxMats.GlowStrip, FxMath.A(Yang, 0.8f * alpha), p0, p0 + FxMath.Dir(a) * len, w * (i % 2 == 0 ? 1.4f : 0.8f), y + 0.0002f);
                    }
                    d.Sprite(FxMats.Glow, FxMath.A(YangCore, 0.9f * alpha), c, r * 0.9f, 0f, y + 0.0004f);
                    break;
                }
            }
        }
    }

    /// <summary>The element's circle, opening and fading.</summary>
    public class FxElementSigil : FxEffect
    {
        public ManaElement element;
        public FxAnchor at;
        public float radius = 1f;
        public bool overhead;
        public FxElementSigil() { life = 1.2f; }

        public override void Draw(FxDraw d, float age)
        {
            float s = FxMath.OutBack(Mathf.Min(1f, age / 0.25f));
            float fade = age > life - 0.35f ? 1f - FxMath.InCubic((age - (life - 0.35f)) / 0.35f) : 1f;
            ElementLook.Sigil(d, element, at.Pos(map), radius * s, fade, age, overhead ? 0.001f : d.Ground + 0.001f);
        }
    }

    /// <summary>Sparks rising and drifting: embers off a fire, motes of light, leaves, dust.</summary>
    public class FxMotes : FxEffect
    {
        public FxAnchor at;
        public float radius = 1f, rise = 1.6f, size = 0.17f;
        public int count = 14;
        public Color col = ElementLook.Ember;
        public bool fall;
        public FxMotes() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            int n = d.Light ? count / 2 : count;
            for (int k = 0; k < n; k++)
            {
                float start = FxMath.Range(seed, k, 0f, life * 0.45f);
                float u = (age - start) / (life - start);
                if (u <= 0f || u >= 1f) continue;
                Vector3 b = c + FxMath.Dir(FxMath.Range(seed, k + 50, 0f, 360f)) * radius * Mathf.Sqrt(FxMath.Hash(seed, k + 90));
                Vector3 p = b + Vector3.forward * (fall ? -1f : 1f) * rise * u + Vector3.right * FxMath.Noise(u * 3f + k, seed) * 0.3f;
                if (fall) p += Vector3.forward * rise;
                float a = Mathf.Sin(Mathf.PI * u) * (0.75f + 0.25f * Mathf.Sin(age * 20f + k));
                d.Sprite(FxMats.Glow, FxMath.A(col, a), p, size * FxMath.Range(seed, k + 7, 0.7f, 1.4f), 0f, 0.003f);
            }
        }
    }

    /// <summary>A pillar of fire: flame tongues roaring straight up, a scorched ring under it, the heat rolling off.</summary>
    public class FxFirePillar : FxEffect
    {
        public FxAnchor at;
        public float radius = 1f, height = 3f;
        private static readonly List<Vector3> pts = new List<Vector3>(10);
        private static readonly List<float> w1 = new List<float>(10), w2 = new List<float>(10);
        public FxFirePillar() { life = 1.8f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float grow = FxMath.OutCubic(Mathf.Min(1f, age / 0.25f));
            float env = 1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.55f) / (life * 0.45f)));
            IceShapes.Disc(d, FxMats.Shade, new Color(0.08f, 0.04f, 0.02f, 0.55f * env), c, radius * 1.3f, radius * 1.1f, d.Ground + 0.0008f, 18);
            d.Sprite(FxMats.Glow, FxMath.A(ElementLook.Fire, 0.55f * env), c + Vector3.forward * height * 0.35f * grow, radius * 2.6f + height * 0.5f, 0f, 0.0009f);
            int n = d.Light ? 6 : 11;
            for (int k = 0; k < n; k++)
            {
                pts.Clear(); w1.Clear(); w2.Clear();
                Vector3 b = c + FxMath.Dir(FxMath.Range(seed, k, 0f, 360f)) * radius * 0.7f * FxMath.Hash(seed, k + 3);
                float h = height * grow * FxMath.Range(seed, k + 9, 0.65f, 1.1f) * (0.85f + 0.15f * Mathf.Sin(age * 13f + k));
                for (int j = 0; j < 9; j++)
                {
                    float u = j / 8f;
                    pts.Add(b + Vector3.forward * h * u + Vector3.right * FxMath.Noise(u * 2.5f - age * 4f + k, seed) * 0.3f * radius * u);
                    float wd = radius * 0.55f * (1f - u * 0.85f) * env;
                    w1.Add(wd * 1.7f); w2.Add(wd * 0.7f);
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(ElementLook.Fire, 0.85f * env), pts, w1, 0.15f, 1f, 0.0012f + k * 0.00008f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(ElementLook.FireCore, 0.9f * env), pts, w2, 0.15f, 1f, 0.0016f + k * 0.00008f);
            }
        }
    }

    /// <summary>A ring of fire running outward from the centre, flames standing up all along its edge.</summary>
    public class FxFireRing : FxEffect
    {
        public FxAnchor at;
        public float radius = 5f;
        private static readonly List<Vector3> pts = new List<Vector3>(6);
        private static readonly List<float> ww = new List<float>(6);
        public FxFireRing() { life = 1.7f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float r = radius * FxMath.OutCubic(Mathf.Min(1f, age / (life * 0.6f)));
            float env = 1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.5f) / (life * 0.5f)));
            d.Band(FxMats.GlowStrip, FxMath.A(ElementLook.Fire, 0.7f * env), c, r, 0.6f + r * 0.08f, 0f, 64, 1f, d.Ground + 0.001f);
            IceShapes.Disc(d, FxMats.Shade, new Color(0.08f, 0.04f, 0.02f, 0.35f * env), c, r, r, d.Ground + 0.0007f, 32);
            int n = d.Light ? 14 : 28;
            for (int k = 0; k < n; k++)
            {
                Vector3 b = c + FxMath.Dir(k * 360f / n + FxMath.Range(seed, k, -5f, 5f)) * r;
                float h = (0.6f + 0.6f * FxMath.Hash(seed, k + 5)) * (0.8f + 0.2f * Mathf.Sin(age * 15f + k)) * env * (0.6f + radius * 0.08f);
                pts.Clear(); ww.Clear();
                for (int j = 0; j < 5; j++) { float u = j / 4f; pts.Add(b + Vector3.forward * h * u + Vector3.right * Mathf.Sin(age * 9f + k + u * 3f) * 0.1f * u); ww.Add(0.35f * (1f - u)); }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(ElementLook.Fire, ElementLook.FireCore, 0.35f), 0.85f * env), pts, ww, 0.15f, 1f, 0.0012f);
            }
        }
    }

    /// <summary>Spikes of rock shoved up out of the ground (one, a ring, or rings in waves), then crumbling back to dust.</summary>
    public class FxRockSpikes : FxEffect
    {
        public FxAnchor at;
        public float radius = 2f, height = 1.4f, wave;
        public int count = 8;
        private static readonly List<Vector3> rim = new List<Vector3>(5);
        private static readonly Color SpikeShadow = new Color(0.14f, 0.1f, 0.07f), SpikeDark = new Color(0.36f, 0.29f, 0.23f);
        public FxRockSpikes() { life = 2f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            int n = Mathf.Max(1, count);
            for (int k = 0; k < n; k++)
            {
                Vector3 b = n == 1 ? c : c + FxMath.Dir(k * 360f / n + FxMath.Range(seed, k, -12f, 12f)) * radius * FxMath.Range(seed, k + 30, 0.8f, 1.05f);
                float t0 = n == 1 ? 0f : wave * FxMath.Range(seed, k + 60, 0.7f, 1.2f);
                float u = age - t0;
                if (u <= 0f) continue;
                float up = FxMath.OutBack(Mathf.Min(1f, u / 0.18f));
                float sink = Mathf.Clamp01((u - (life - t0) * 0.6f) / ((life - t0) * 0.4f));
                float h = height * FxMath.Range(seed, k + 90, 0.75f, 1.2f) * up * (1f - sink * 0.6f);
                float w = h * 0.5f;
                float a = 1f - sink;
                Vector3 lean = Vector3.right * FxMath.Range(seed, k + 120, -0.25f, 0.25f) * h;
                Vector3 l = b - Vector3.right * w * 0.5f, r = b + Vector3.right * w * 0.5f, tip = b + Vector3.forward * h + lean;
                float ky = 0.0012f + k * 0.00008f;
                // The broken ground it came out of, then a dark outline, the shadowed face and the lit face.
                IceShapes.Disc(d, FxMats.Shade, FxMath.A(SpikeShadow, 0.55f * a), b, w * 0.9f, w * 0.35f, ky - 0.00004f, 10);
                rim.Clear(); rim.Add(l - Vector3.right * w * 0.08f - Vector3.forward * 0.03f); rim.Add(r + Vector3.right * w * 0.08f - Vector3.forward * 0.03f); rim.Add(tip + Vector3.forward * w * 0.1f);
                d.Fan(FxMats.ShadeHard, FxMath.A(SpikeShadow, 0.95f * a), (l + r + tip) / 3f, rim, ky - 0.00002f);
                rim.Clear(); rim.Add(l); rim.Add(r); rim.Add(tip);
                d.Fan(FxMats.ShadeHard, FxMath.A(SpikeDark, a), (l + r + tip) / 3f, rim, ky);
                rim.Clear(); rim.Add(b + Vector3.right * w * 0.05f); rim.Add(r); rim.Add(tip);
                d.Fan(FxMats.ShadeHard, FxMath.A(ElementLook.RockLight, a), (b + r + tip) / 3f, rim, ky + 0.00002f);
                // A burst of dust where it breaks the ground.
                float puff = Mathf.Clamp01(u / 0.5f);
                d.Sprite(FxMats.Puff, FxMath.A(ElementLook.Dust, 0.7f * (1f - puff)), b, w * 2f + puff * 1.2f, k * 40f, 0.0011f);
                if (sink > 0f) d.Sprite(FxMats.Puff, FxMath.A(ElementLook.Dust, 0.5f * Mathf.Sin(Mathf.PI * sink)), b + Vector3.forward * h * 0.3f, w * 2.5f, k * 70f, 0.0014f);
            }
        }
    }

    /// <summary>A funnel of air: rings of wind stacked up and whirling, streaks orbiting it, debris drawn up the middle.</summary>
    public class FxTornado : FxEffect
    {
        public FxAnchor at;
        public float radius = 2f, height = 5f;
        public FxTornado() { life = 2.2f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Clamp01(age / 0.3f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f))));
            d.Sprite(FxMats.Puff, FxMath.A(ElementLook.Dust, 0.5f * env), c, radius * 2.6f, age * 200f, d.Ground + 0.0009f);
            int rings = d.Light ? 6 : 10;
            for (int i = 0; i < rings; i++)
            {
                float u = i / (float)(rings - 1);
                Vector3 p = c + Vector3.forward * height * u + Vector3.right * Mathf.Sin(age * 3f + u * 4f) * 0.35f * u;
                float r = radius * (0.35f + 0.9f * u);
                d.Band(FxMats.GlowStrip, FxMath.A(ElementLook.WindPale, (0.25f + 0.35f * (1f - u)) * env), p, r, 0.12f + 0.12f * u, age * (400f + 200f * u), 32, 1f, 0.0015f + i * 0.0001f);
            }
            int n = d.Light ? 10 : 22;
            for (int k = 0; k < n; k++)
            {
                float u = Mathf.Repeat(age * 0.6f + FxMath.Hash(seed, k), 1f);
                float r = radius * (0.35f + 0.9f * u);
                Vector3 p = c + Vector3.forward * height * u + FxMath.Dir(age * 500f + k * 77f) * r;
                d.Sprite(k % 3 == 0 ? FxMats.Puff : FxMats.Streak, FxMath.A(k % 3 == 0 ? ElementLook.Dust : ElementLook.Wind, 0.7f * env), p, k % 3 == 0 ? 0.25f : 0.6f, age * 500f + k * 77f + 90f, 0.0025f);
            }
        }
    }

    /// <summary>A whirl of air tightening inward: spiral streaks closing on the centre.</summary>
    public class FxWindSwirl : FxEffect
    {
        public FxAnchor at;
        public float radius = 3f;
        public int arms = 5;
        private static readonly List<Vector3> pts = new List<Vector3>(16);
        private static readonly List<float> ww = new List<float>(16);
        public FxWindSwirl() { life = 1.1f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = age / life;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
            for (int s = 0; s < arms; s++)
            {
                pts.Clear(); ww.Clear();
                float shrink = 1f - 0.6f * t;
                for (int k = 0; k < 14; k++)
                {
                    float u = k / 13f;
                    pts.Add(c + FxMath.Dir(age * 360f + s * 360f / arms + u * 160f) * radius * shrink * (0.25f + 0.85f * u));
                    ww.Add(0.18f * Mathf.Sin(Mathf.PI * u) * (0.6f + radius * 0.1f));
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(ElementLook.WindPale, 0.8f * env), pts, ww, 0.15f, 1f, 0.002f + s * 0.0001f);
            }
        }
    }

    /// <summary>Frost spreading over the ground: branching white cracks, rime, small crystals where they end.</summary>
    public class FxFrostSpread : FxEffect
    {
        public FxAnchor at;
        public float radius = 3f;
        private static readonly List<Vector3> pts = new List<Vector3>(10);
        private static readonly List<float> ww = new List<float>(10);
        public FxFrostSpread() { life = 2.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float grow = FxMath.OutCubic(Mathf.Min(1f, age / 0.6f));
            float env = 1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.55f) / (life * 0.45f)));
            IceShapes.Disc(d, FxMats.Shade, FxMath.A(ElementLook.Frost, 0.22f * env), c, radius * grow, radius * grow, d.Ground + 0.0008f, 28);
            int n = d.Light ? 7 : 12;
            for (int k = 0; k < n; k++)
            {
                float a = k * 360f / n + FxMath.Range(seed, k, -14f, 14f);
                pts.Clear(); ww.Clear();
                Vector3 p = c;
                for (int j = 0; j < 7; j++)
                {
                    float u = j / 6f;
                    if (u > grow) break;
                    p = c + FxMath.Dir(a + FxMath.Noise(u * 3f + k, seed) * 25f) * radius * u;
                    pts.Add(p); ww.Add(0.07f * (1f - u * 0.7f));
                }
                if (pts.Count >= 2) d.Ribbon(FxMats.GlowStrip, FxMath.A(ElementLook.Frost, 0.85f * env), pts, ww, 0.2f, 0.8f, d.Ground + 0.0012f);
                if (grow > 0.95f) IceShapes.Crystal(d, p, FxMath.Dir(a), 0.45f * env, 0.2f, env, 0.0016f, seed + k);
            }
        }
    }

    /// <summary>Water wrapping round someone: two ribbons spiralling up, droplets thrown off.</summary>
    public class FxWaterSwirl : FxEffect
    {
        public FxAnchor at;
        public float radius = 0.8f, height = 1.4f;
        public Color col = ElementLook.Water;
        private static readonly List<Vector3> pts = new List<Vector3>(20);
        private static readonly List<float> ww = new List<float>(20);
        public FxWaterSwirl() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / life));
            for (int s = 0; s < 2; s++)
            {
                pts.Clear(); ww.Clear();
                for (int k = 0; k < 18; k++)
                {
                    float u = k / 17f;
                    float ang = age * 400f + s * 180f + u * 540f;
                    Vector3 o = FxMath.Dir(ang) * radius;
                    pts.Add(c + new Vector3(o.x, 0f, o.z * 0.45f) + Vector3.forward * (height * u - 0.3f));
                    ww.Add(0.2f * Mathf.Sin(Mathf.PI * u));
                }
                // A body of deep water under a bright crest, so it reads as water and not just light.
                d.Ribbon(FxMats.Shade, FxMath.A(ElementLook.Deep, 0.7f * env), pts, ww, 0.15f, 1f, 0.0029f);
                for (int k = 0; k < ww.Count; k++) ww[k] *= 0.5f;
                d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.9f * env), pts, ww, 0.15f, 1f, 0.003f);
            }
            for (int k = 0; k < 8; k++)
            {
                float u = Mathf.Repeat(age * 0.9f + FxMath.Hash(seed, k), 1f);
                Vector3 p = c + FxMath.Dir(k * 45f + age * 60f) * radius * (1f + u) + Vector3.forward * height * 0.6f * Mathf.Sin(Mathf.PI * u);
                d.Sprite(FxMats.Glow, FxMath.A(ElementLook.Frost, env * (1f - u)), p, 0.12f, 0f, 0.0032f);
            }
        }
    }

    /// <summary>Darkness: fog that drinks the light, folding in on itself, rimmed with violet; tendrils reaching out of it.</summary>
    public class FxVoidFog : FxEffect
    {
        public FxAnchor at;
        public float radius = 2f;
        public int tendrils;
        private static readonly List<Vector3> pts = new List<Vector3>(10);
        private static readonly List<float> ww = new List<float>(10);
        public FxVoidFog() { life = 2.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Clamp01(age / 0.35f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f))));
            int n = d.Light ? 8 : 16;
            for (int k = 0; k < n; k++)
            {
                float ang = FxMath.Range(seed, k, 0f, 360f) - age * 40f * (k % 2 == 0 ? 1f : -1f);
                float r = radius * FxMath.Range(seed, k + 20, 0.1f, 0.85f) * (1f - 0.15f * Mathf.Sin(age * 2f + k));
                d.Sprite(FxMats.Puff, FxMath.A(ElementLook.Void, 0.75f * env), c + FxMath.Dir(ang) * r, radius * FxMath.Range(seed, k + 40, 0.6f, 1f), ang, 0.002f + k * 0.00005f);
            }
            d.Sprite(FxMats.RingShade, FxMath.A(ElementLook.Void, 0.8f * env), c, radius * 2.1f, 0f, 0.0021f);
            d.Sprite(FxMats.Ring, FxMath.A(ElementLook.Yin, 0.6f * env), c, radius * 2.2f, 0f, 0.0029f);
            for (int k = 0; k < tendrils; k++)
            {
                pts.Clear(); ww.Clear();
                float a0 = k * 360f / Mathf.Max(1, tendrils) + FxMath.Range(seed, k + 70, -15f, 15f);
                float reach = radius * (0.9f + 0.5f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / life)));
                for (int j = 0; j < 8; j++)
                {
                    float u = j / 7f;
                    pts.Add(c + FxMath.Dir(a0 + FxMath.Noise(u * 2f + age * 1.5f + k, seed) * 30f) * reach * u);
                    ww.Add(0.22f * (1f - u) * env);
                }
                d.Ribbon(FxMats.Shade, FxMath.A(ElementLook.Void, 0.95f), pts, ww, 0.15f, 1f, 0.0026f + k * 0.00005f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(ElementLook.Yin, 0.35f * env), pts, ww, 0.15f, 1f, 0.0027f + k * 0.00005f);
            }
        }
    }

    /// <summary>Gravity made visible: rings pressing down and in on someone (heavier), or lifting up and away (lighter).</summary>
    public class FxGravity : FxEffect
    {
        public FxAnchor at;
        public float radius = 1.2f;
        public bool lighter;
        public FxGravity() { life = 1.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            for (int k = 0; k < 4; k++)
            {
                float u = Mathf.Repeat(age / 0.7f + k * 0.25f, 1f);
                float fade = Mathf.Sin(Mathf.PI * u) * (1f - Mathf.Clamp01((age - life * 0.7f) / (life * 0.3f)));
                float r = lighter ? radius * (0.4f + 0.8f * u) : radius * (1.2f - 0.9f * u);
                Vector3 p = c + Vector3.forward * (lighter ? 0.9f * u : 0.9f * (1f - u));
                d.Sprite(lighter ? FxMats.Ring : FxMats.RingShade, FxMath.A(lighter ? ElementLook.Yin : new Color(0.15f, 0.05f, 0.25f, 0.9f), (lighter ? 0.8f : 1f) * fade), p, r * 2f, 0f, 0.0025f);
                if (!lighter) d.Sprite(FxMats.Ring, FxMath.A(ElementLook.Yin, 0.35f * fade), p, r * 2.1f, 0f, 0.0026f);
            }
            if (!lighter) IceShapes.Disc(d, FxMats.Shade, FxMath.A(new Color(0.1f, 0.03f, 0.16f), 0.4f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / life))), c, radius * 0.9f, radius * 0.9f, d.Ground + 0.001f, 20);
            if (!lighter) d.Sprite(FxMats.Puff, FxMath.A(ElementLook.Dust, 0.4f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / life))), c, radius * 2.2f, age * 30f, d.Ground + 0.0009f);
        }
    }

    /// <summary>A shaft of light from straight above, flaring where it meets the ground.</summary>
    public class FxLightPillar : FxEffect
    {
        public FxAnchor at;
        public float radius = 0.8f, height = 7f;
        public Color col = ElementLook.Yang;
        public FxLightPillar() { life = 1.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = age / life;
            float env = Mathf.Clamp01(t / 0.15f) * (1f - FxMath.InCubic(Mathf.Clamp01((t - 0.5f) / 0.5f)));
            float w = radius * (1f + 0.2f * Mathf.Sin(age * 18f));
            d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.7f * env), c + Vector3.forward * height * 0.5f, w * 2.2f, height, 0f, 0.0028f, 0f, 1f);
            d.Quad(FxMats.GlowStrip, FxMath.A(ElementLook.YangCore, 0.9f * env), c + Vector3.forward * height * 0.5f, w * 0.9f, height, 0f, 0.0029f, 0f, 1f);
            d.Sprite(FxMats.Glow, FxMath.A(ElementLook.YangCore, env), c, radius * 4f, 0f, 0.003f);
            d.Sprite(FxMats.Ring, FxMath.A(col, env * (1f - t)), c, radius * (2f + 4f * t), 0f, d.Ground + 0.001f);
        }
    }

    /// <summary>Rays of light fanning out round a point, slowly turning.</summary>
    public class FxRays : FxEffect
    {
        public FxAnchor at;
        public float length = 3f;
        public int count = 12;
        public Color col = ElementLook.Yang;
        private static readonly List<Vector3> pts = new List<Vector3>(3);
        private static readonly List<float> ww = new List<float>(3);
        public FxRays() { life = 1.4f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / life));
            for (int k = 0; k < count; k++)
            {
                float a = age * 25f + k * 360f / count;
                float len = length * (0.7f + 0.3f * Mathf.Sin(age * 5f + k * 1.3f)) * env;
                pts.Clear(); ww.Clear();
                pts.Add(c); pts.Add(c + FxMath.Dir(a) * len * 0.5f); pts.Add(c + FxMath.Dir(a) * len);
                ww.Add(0.05f); ww.Add(0.3f * (k % 2 == 0 ? 1f : 0.6f)); ww.Add(0f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.75f * env), pts, ww, 0.2f, 0.8f, 0.0024f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(ElementLook.YangCore, env), c, length * 0.6f, 0f, 0.0025f);
        }
    }

    /// <summary>A ring of light settling over someone's head, sparkling.</summary>
    public class FxHalo : FxEffect
    {
        public Pawn pawn;
        public Color col = ElementLook.Yang;
        public FxHalo() { life = 1.8f; }
        public override bool Done => pawn == null || !pawn.Spawned;

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life;
            float env = Mathf.Clamp01(t / 0.2f) * (1f - FxMath.InCubic(Mathf.Clamp01((t - 0.6f) / 0.4f)));
            Vector3 head = pawn.DrawPos + Vector3.forward * (0.75f + 0.4f * (1f - FxMath.OutCubic(Mathf.Min(1f, t * 2f))));
            d.Band(FxMats.GlowStrip, FxMath.A(col, 0.9f * env), head, 0.32f, 0.08f, age * 90f, 28, 1f, 0.004f);
            d.Sprite(FxMats.Glow, FxMath.A(ElementLook.YangCore, 0.5f * env), head, 0.8f, 0f, 0.0039f);
            for (int k = 0; k < 6; k++)
            {
                float tw = Mathf.Max(0f, Mathf.Sin(age * 9f + k * 2f));
                d.Sprite(FxMats.Glow, FxMath.A(ElementLook.YangCore, tw * env), pawn.DrawPos + FxMath.Dir(k * 60f + age * 40f) * 0.55f + Vector3.forward * 0.2f, 0.14f, 0f, 0.004f);
            }
        }
    }

    /// <summary>A place hidden from the world's sight: a hollow ring whose edge shimmers and bends.</summary>
    public class FxBlindSpot : FxEffect
    {
        public FxAnchor at;
        public float radius = 4f;
        public FxBlindSpot() { life = 2.6f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float env = Mathf.Clamp01(age / 0.4f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f))));
            for (int k = 0; k < 3; k++)
                d.Band(FxMats.Runes, FxMath.A(ElementLook.Yin, (0.35f + 0.25f * Mathf.Sin(age * 5f + k)) * env), c, radius * (0.96f + 0.04f * k), 0.25f, age * (k % 2 == 0 ? 30f : -45f), 64, Mathf.Round(radius * 2f), d.Ground + 0.001f + k * 0.0001f);
            d.Band(FxMats.GlowStrip, FxMath.A(ElementLook.Yin, 0.5f * env), c, radius, 0.08f, 0f, 64, 1f, d.Ground + 0.0013f);
            for (int k = 0; k < 10; k++)
            {
                float a = k * 36f + age * 20f;
                d.Sprite(FxMats.Streak, FxMath.A(ElementLook.Yin, 0.4f * env * Mathf.Max(0f, Mathf.Sin(age * 4f + k))), c + FxMath.Dir(a) * radius, 0.9f, a + 90f, 0.002f);
            }
        }
    }

    /// <summary>Little orbs of mana carried from one person to another along a thread.</summary>
    public class FxOrbStream : FxEffect
    {
        public FxAnchor from, to;
        public Color col = ElementLook.Yang;
        public int count = 8;
        public FxOrbStream() { life = 1.1f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 a = from.Pos(map), b = to.Pos(map);
            Vector3 side = FxMath.Perp(FxMath.Flat(b - a).normalized);
            for (int k = 0; k < count; k++)
            {
                float u = (age - k * 0.06f) / 0.6f;
                if (u <= 0f || u >= 1f) continue;
                Vector3 p = Vector3.Lerp(a, b, FxMath.InOut(u)) + side * Mathf.Sin(u * Mathf.PI * 2f + k) * 0.25f * Mathf.Sin(Mathf.PI * u) + Vector3.forward * Mathf.Sin(Mathf.PI * u) * 0.5f;
                d.Sprite(FxMats.Glow, FxMath.A(col, 0.4f * Mathf.Sin(Mathf.PI * u)), p, 0.75f, 0f, 0.0034f);
                d.Sprite(FxMats.Glow, FxMath.A(ElementLook.YangCore, Mathf.Sin(Mathf.PI * u)), p, 0.32f, 0f, 0.0035f);
            }
        }
    }

    /// <summary>A crown of crystals forming round the caster before a volley.</summary>
    public class FxCrystalCrown : FxEffect
    {
        public FxAnchor at;
        public int count = 4;
        public float radius = 0.9f;
        public bool violet;
        public FxCrystalCrown() { life = 0.9f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float g = FxMath.OutBack(Mathf.Min(1f, age / 0.25f));
            float a = 1f - Mathf.Clamp01((age - life * 0.55f) / (life * 0.45f));
            for (int k = 0; k < count; k++)
            {
                Vector3 dir = FxMath.Dir(k * 360f / count + age * 60f);
                if (violet)
                {
                    Vector3 p = c + dir * radius;
                    d.Sprite(FxMats.Glow, FxMath.A(ElementLook.Yin, 0.6f * a), p + dir * 0.3f, 0.8f, 0f, 0.0033f);
                    IceShapes.Tri(d, FxMats.ShadeHard, FxMath.A(new Color(0.2f, 0.08f, 0.32f), 0.95f * a), p - FxMath.Perp(dir) * 0.15f * g, p + FxMath.Perp(dir) * 0.15f * g, p + dir * 0.75f * g, 0.0034f);
                    IceShapes.Tri(d, FxMats.ShadeHard, FxMath.A(ElementLook.Yin, 0.95f * a), p, p + FxMath.Perp(dir) * 0.15f * g, p + dir * 0.75f * g, 0.00345f);
                }
                else IceShapes.Crystal(d, c + dir * radius, dir, 0.8f * g, 0.32f, a, 0.0034f, seed + k);
            }
        }
    }
}
