using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Minerva's fists. Every punch she throws is in her own colour: a flurry of them from every side, each landing with
    // a flash and a ring, glowing afterimages streaking in behind, and a last, bigger one straight on.

    public static class FistColor
    {
        /// <summary>The colour a pawn's fists come in: their favourite colour, else their hair, brightened so it reads.</summary>
        public static Color Of(Pawn p)
        {
            Color c = WrathLustColors.Ember;
            if (p?.story != null)
            {
                if (p.story.favoriteColor != null) c = p.story.favoriteColor.color;
                else c = p.story.HairColor;
            }
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp(s, 0.35f, 0.9f), Mathf.Max(v, 0.75f));
        }
    }

    /// <summary>A flurry of fists from all around (mostly from the puncher's side) hammering one target.</summary>
    public class FxFistBarrage : FxEffect
    {
        public FxAnchor at;
        public Vector3 from;
        public Color col = WrathLustColors.Ember;
        public int count = 24;
        public float duration = 1.1f, size = 0.55f, spread = 80f;
        public bool finisher = true;
        private int lastHit = -1;

        public FxFistBarrage() { life = 1.7f; }

        private const float Travel = 0.11f, Hold = 0.12f;

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            Vector3 toward = c - from; toward.y = 0f;
            float baseAng = toward.sqrMagnitude > 0.01f ? Vector3.SignedAngle(Vector3.forward, toward, Vector3.up) : seed % 360;
            int n = count + (finisher ? 1 : 0);
            for (int k = 0; k < n; k++)
            {
                bool big = finisher && k == n - 1;
                float t0 = big ? duration + 0.08f : duration * k / Mathf.Max(1, count);
                float a = age - t0;
                if (a < 0f || a > Travel + Hold) continue;
                // Where this one comes from: fanned around the puncher's side, a few from further round.
                float off = big ? 0f : (FxMath.Hash(seed + k * 31) - 0.5f) * 2f * spread * (k % 5 == 0 ? 1.8f : 1f);
                float ang = baseAng + off;
                Vector3 dir = FxMath.Dir(ang);
                Vector3 side = FxMath.Perp(dir) * ((FxMath.Hash(seed + k * 17) - 0.5f) * 0.5f);
                float s = big ? size * 2.1f : size * (0.8f + 0.4f * FxMath.Hash(seed + k * 7));
                float reach = big ? 2.4f : 1.5f;
                float p = Mathf.Clamp01(a / Travel);
                float dist = Mathf.Lerp(reach, 0.25f + s * 0.35f, FxMath.OutCubic(p));
                Vector3 pos = c - dir * dist + side;
                float fade = a > Travel ? 1f - (a - Travel) / Hold : 1f;
                float yo = 0.0046f + k * 0.00001f;
                // Afterimages streaking in behind it.
                if (!d.Light && p < 1f)
                    for (int g = 1; g <= 2; g++)
                        d.Sprite2(FxMats.FistGlow, FxMath.A(col, 0.35f / g), pos - dir * 0.35f * g * s, s * 1.1f, s * 1.25f, ang, yo - 0.0002f);
                d.Sprite2(FxMats.Fist, FxMath.A(col, fade), pos, s, s, ang, yo);
                if (a >= Travel)
                {
                    // The moment it lands.
                    float h = (a - Travel) / Hold;
                    Vector3 hit = c - dir * (0.15f + s * 0.2f) + side * 0.6f;
                    d.Sprite(FxMats.Flash, FxMath.A(Color.white, (1f - h) * (big ? 1f : 0.7f)), hit, s * 1.4f, ang, yo + 0.0001f);
                    d.Sprite(FxMats.Ring, FxMath.A(col, (1f - h) * 0.8f), hit, s * (0.6f + 2.2f * h), 0f, yo + 0.0001f);
                    if (k > lastHit)
                    {
                        lastHit = k;
                        if (big) { RZSfx.Play("Shockwave", map, c); FxManager.Add(map, new FxMendStrike { at = at, size = 0.9f, silent = true }); }
                        else if (k % 3 == 0) RZSfx.Play("Strike", map, c, 0f, 0.55f);
                    }
                }
            }
        }
    }

    /// <summary>A punch thrown at the air: one huge fist of light flying out along a line, rings bursting off it.</summary>
    public class FxFistWave : FxEffect
    {
        public Vector3 from, to;
        public Color col = WrathLustColors.Ember;
        public float width = 2.4f;

        public FxFistWave() { life = 0.9f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 dv = to - from; dv.y = 0f;
            float len = dv.magnitude;
            if (len < 0.1f) return;
            float ang = Vector3.SignedAngle(Vector3.forward, dv, Vector3.up);
            Vector3 dir = dv / len;
            float p = FxMath.OutCubic(Mathf.Clamp01(age / 0.45f));
            float fade = 1f - FxMath.InCubic(Mathf.Clamp01((age - 0.4f) / 0.5f));
            Vector3 head = from + dir * len * p;
            // The wake, a cone of light widening behind it.
            d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.45f * fade), from + dir * len * p * 0.5f, width * 0.8f * p + 0.3f, len * p, ang, 0.0044f);
            for (int g = 1; g <= 3; g++)
                d.Sprite2(FxMats.FistGlow, FxMath.A(col, 0.4f * fade / g), head - dir * g * 0.7f, width * 1.1f, width * 1.2f, ang, 0.0045f);
            d.Sprite2(FxMats.Fist, FxMath.A(col, fade), head, width, width, ang, 0.0047f);
            // Rings bursting off its path.
            for (int k = 0; k < 5; k++)
            {
                float tk = k * 0.08f;
                float w = Mathf.Clamp01((age - tk) / 0.5f);
                if (w <= 0f || w >= 1f) continue;
                Vector3 at = from + dir * len * Mathf.Min(p, (k + 1) / 6f);
                d.Sprite(FxMats.Shock, FxMath.A(col, 0.7f * (1f - w)), at, 0.8f + width * 1.4f * w, ang, 0.0043f);
            }
        }
    }
}
