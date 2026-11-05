using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Pandora's rewrites: an ivory page turning over the spot, lines of narration rising off it, soft rings.
    // Capella's transmutation: flesh heaving outward in crimson bulges, and a dark shudder.

    /// <summary>A rewrite: a bright line sweeps across like a page turning, narration rises, and it settles.</summary>
    public class FxRewrite : FxEffect
    {
        public FxAnchor at;
        public float size = 1f;

        public FxRewrite() { life = 1.3f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = Mathf.Clamp01(age / life);
            float s = size;
            Color ivory = VaingloryUtility.Pale;
            // The page turning: a band of light sweeping left to right across them.
            float sweep = Mathf.Clamp01(age / 0.45f);
            if (sweep < 1f)
            {
                Vector3 p = c + new Vector3(Mathf.Lerp(-1.1f, 1.1f, FxMath.OutCubic(sweep)) * s, 0f, 0f);
                d.Quad(FxMats.GlowStrip, FxMath.A(Color.white, 0.9f * Mathf.Sin(Mathf.PI * sweep)), p, 0.12f * s, 2.2f * s, 0f, 0.005f);
                d.Quad(FxMats.GlowStrip, FxMath.A(ivory, 0.4f * Mathf.Sin(Mathf.PI * sweep)), p, 0.5f * s, 2.4f * s, 0f, 0.0048f);
            }
            // Lines of narration drifting up off the spot.
            if (!d.Light)
                for (int k = 0; k < 4; k++)
                {
                    float ph = Mathf.Clamp01(t * 1.3f - k * 0.12f);
                    if (ph <= 0f) continue;
                    Vector3 p = c + new Vector3(((k * 37 + seed) % 7 - 3) * 0.12f * s, 0f, ph * 1.4f * s);
                    d.Quad(FxMats.Runes, FxMath.A(ivory, 0.75f * Mathf.Sin(Mathf.PI * ph)), p, 0.16f * s, 0.9f * s, 90f, 0.0052f, 0f, 2f);
                }
            // Settling rings.
            for (int k = 0; k < 2; k++)
            {
                float w = Mathf.Clamp01((age - 0.2f - k * 0.15f) / 0.8f);
                if (w <= 0f || w >= 1f) continue;
                d.Sprite(FxMats.Ring, FxMath.A(ivory, 0.6f * (1f - w)), c, (0.5f + 2.2f * FxMath.OutCubic(w)) * s, 0f, 0.0046f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(ivory, 0.5f * (1f - t)), c, 1.4f * s, 0f, 0.0044f);
        }
    }

    /// <summary>Transmutation: flesh bulging out in crimson heaves around them, then pulling back in.</summary>
    public class FxFleshRipple : FxEffect
    {
        public FxAnchor at;
        public float size = 1f;

        public FxFleshRipple() { life = 1.2f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float t = Mathf.Clamp01(age / life);
            float s = size;
            float swell = Mathf.Sin(Mathf.PI * t);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * 45f + (seed % 30) + Mathf.Sin(age * 6f + k) * 8f;
                float r = (0.35f + 0.35f * swell + 0.1f * Mathf.Sin(age * 11f + k * 1.9f)) * s;
                Vector3 p = c + FxMath.Dir(ang) * r;
                d.Sprite(FxMats.Puff, new Color(0.55f, 0.06f, 0.1f, 0.55f * swell), p, (0.45f + 0.3f * swell) * s, age * 30f + k * 40f, 0.004f);
            }
            d.Sprite(FxMats.Glow, new Color(0.85f, 0.15f, 0.2f, 0.45f * swell), c, 1.3f * s, 0f, 0.0045f);
            d.Sprite(FxMats.Ring, new Color(0.35f, 0.02f, 0.06f, 0.6f * (1f - t)), c, (0.6f + 1.8f * t) * s, 0f, 0.0042f);
        }
    }
}
