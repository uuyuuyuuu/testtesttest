using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Witch of Envy's shadow, as Return by Death shows it: ink-black arms with a violet edge that rise out of the
    // bearer's own shadow (or a victim's), not out of the back the way Sloth's hands do.

    public static class EnvyFx
    {
        private static float Reach(Vector3 a, Vector3 b) => 0.2f + Mathf.Min(0.35f, FxMath.Flat(b - a).magnitude * 0.022f);

        private static Vector3 Feet(Pawn p, float angle, float dist) => p.DrawPos + Vector3.back * 0.3f + FxMath.Dir(angle) * dist;

        /// <summary>Tendrils from the bearer's shadow impale the target. Returns seconds until they hit.</summary>
        public static float Tendrils(Pawn caster, Pawn victim, int count = 3)
        {
            float reach = Reach(caster.DrawPos, victim.DrawPos);
            Map map = caster.Map;
            if (map == null || !FxManager.On) return reach;
            float toward = FxMath.Flat(victim.DrawPos - caster.DrawPos).AngleFlat();
            for (int i = 0; i < count; i++)
                FxManager.Add(map, new FxArm
                {
                    caster = caster, target = victim, point = victim.DrawPos, index = i, count = count, size = 0.85f, style = HandStyle.Envy,
                    origin = Feet(caster, toward + (i - (count - 1) / 2f) * 55f, 0.45f), tendril = true,
                    reach = reach, grip = 0.2f, hold = 0.35f, retract = 0.3f, delay = i * 0.04f,
                }.Ready());
            FxManager.Add(map, new FxInkBurst { at = victim.DrawPos, size = 1.1f, style = HandStyle.Envy, delay = reach });
            return reach;
        }

        /// <summary>A hand passes through the chest and closes on the heart.</summary>
        public static float Heart(Pawn caster, Pawn victim, Pawn shadowOf = null)
        {
            Pawn from = shadowOf ?? caster;
            float reach = Reach(from.DrawPos, victim.DrawPos);
            Map map = victim.Map;
            if (map == null || !FxManager.On) return reach;
            FxManager.Add(map, new FxArm
            {
                caster = from, target = victim, point = victim.DrawPos, size = 1f, style = HandStyle.Envy,
                origin = Feet(from, FxMath.Flat(victim.DrawPos - from.DrawPos).AngleFlat(), 0.4f),
                reach = reach, grip = 0.35f, hold = 0.5f, retract = 0.35f,
            }.Ready());
            FxManager.Add(map, new FxHeartbeat { pawn = victim, col = new Color(0.85f, 0.1f, 0.15f, 1f), dark = new Color(0.12f, 0.02f, 0.04f, 0.85f), delay = reach, life = 1.2f, squeeze = true });
            return reach;
        }

        /// <summary>A pool of shadow floods the ground, and hands rise out of it to take what's there.</summary>
        public static void Devour(Pawn caster, Vector3 at, float radius)
        {
            Map map = caster.Map;
            if (map == null || !FxManager.On) return;
            FxManager.Add(map, new FxShadowPool { at = at, radius = radius });
            int n = Mathf.Clamp(Mathf.RoundToInt(radius * 1.6f), 4, 9);
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n + FxMath.Range(i * 31 + 7, 1, -20f, 20f);
                Vector3 o = at + FxMath.Dir(a) * radius * FxMath.Range(i * 17 + 3, 2, 0.25f, 0.8f);
                FxManager.Add(map, new FxArm
                {
                    caster = caster, point = o + Vector3.forward * 0.9f + FxMath.Dir(a) * 0.3f, origin = o, size = 0.9f, style = HandStyle.Envy,
                    reach = 0.35f, grip = 0.25f, hold = 0.6f, retract = 0.5f, delay = 0.25f + i * 0.06f,
                }.Ready());
            }
        }

        /// <summary>Hands rise around the bearer and fold over them.</summary>
        public static void Veil(Pawn caster)
        {
            Map map = caster.Map;
            if (map == null || !FxManager.On) return;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                FxManager.Add(map, new FxArm
                {
                    caster = caster, target = caster, point = caster.DrawPos + FxMath.Dir(a + 70f) * 0.25f, origin = Feet(caster, a, 0.75f),
                    index = i, count = 4, size = 0.75f, style = HandStyle.Envy, gentle = true,
                    reach = 0.3f, grip = 0.4f, hold = 0.9f, retract = 0.5f, delay = i * 0.05f,
                }.Ready());
            }
        }

        /// <summary>A hand from the watched one's own shadow rests on their shoulder.</summary>
        public static void Watch(Pawn caster, Pawn target)
        {
            Map map = target.Map;
            if (map == null || !FxManager.On) return;
            FxManager.Add(map, new FxArm
            {
                caster = target, target = target, point = target.DrawPos + Vector3.forward * 0.35f + Vector3.right * 0.15f,
                origin = Feet(target, 200f, 0.6f), size = 0.75f, style = HandStyle.Envy, gentle = true,
                reach = 0.45f, grip = 0.6f, hold = 1f, retract = 0.6f,
            }.Ready());
        }

        /// <summary>A quick hand out of the bearer's shadow, catching a blow.</summary>
        public static void Catch(Pawn p, Vector3 toward)
        {
            Map map = p.Map;
            if (map == null || !FxManager.On) return;
            Vector3 dir = FxMath.Flat(toward - p.DrawPos);
            Vector3 at = p.DrawPos + (dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward) * 0.8f;
            FxManager.Add(map, new FxArm
            {
                caster = p, point = at, origin = Feet(p, dir.AngleFlat() + 180f, 0.3f), size = 0.7f, style = HandStyle.Envy,
                reach = 0.12f, grip = 0.12f, retract = 0.25f,
            }.Ready());
        }
    }

    /// <summary>A pool of shadow spreading over the ground, its edge crawling.</summary>
    public class FxShadowPool : FxEffect
    {
        public Vector3 at;
        public float radius = 3f;
        private static readonly List<Vector3> rim = new List<Vector3>(40);

        public FxShadowPool() { life = 2.6f; }

        public override void Draw(FxDraw d, float age)
        {
            float grow = FxMath.OutCubic(Mathf.Min(1f, age / 0.4f));
            float env = 1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f)));
            rim.Clear();
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * 360f;
                float r = radius * grow * (0.9f + 0.12f * FxMath.Noise(i * 0.6f + age * 1.5f, seed));
                rim.Add(at + FxMath.Dir(a) * r);
            }
            d.Fan(FxMats.Shade, new Color(0.01f, 0.005f, 0.02f, 0.85f * env), at, rim, d.Ground + 0.0008f, 0.12f);
            d.Band(FxMats.InkGlow, new Color(0.5f, 0.36f, 1f, 0.55f * env), at, radius * grow, 0.4f, age * 30f, 40, 3f, d.Ground + 0.0012f);
        }
    }

    /// <summary>A heart showing through the chest: lub-dub. Squeezed, it convulses.</summary>
    public class FxHeartbeat : FxEffect
    {
        public Pawn pawn;
        public Color col = new Color(0.85f, 0.1f, 0.15f, 1f), dark = new Color(0.1f, 0.02f, 0.04f, 0.85f);
        public bool squeeze;

        public override bool Done => pawn == null || !pawn.Spawned || pawn.Map != map;

        public override void Draw(FxDraw d, float age)
        {
            float env = Mathf.Clamp01(age / 0.1f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.7f) / (life * 0.3f))));
            FxHeart.Draw(d, pawn.DrawPos + Vector3.forward * 0.12f, age, 0.55f, col, dark, env, squeeze ? 3.2f : 1.2f);
        }
    }

    /// <summary>A heart shape in someone's chest, beating.</summary>
    public static class FxHeart
    {
        private static readonly List<Vector3> rim = new List<Vector3>(24);

        /// <summary>Two quick beats then a rest (lub-dub), at 'rate' beats per second.</summary>
        public static float Beat(float t, float rate)
        {
            float ph = Mathf.Repeat(t * rate, 1f);
            return Mathf.Exp(-Mathf.Pow((ph - 0.08f) / 0.05f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((ph - 0.26f) / 0.05f, 2f));
        }

        /// <summary>A shapeless, sickly lump, pulsing with someone else's heartbeat.</summary>
        public static void Blob(FxDraw d, Vector3 c, float t, float size, Color glow, Color body, float alpha, float rate)
        {
            float b = Beat(t, rate);
            float s = size * (0.8f + 0.3f * b);
            d.Sprite(FxMats.Glow, FxMath.A(glow, alpha * (0.25f + 0.5f * b)), c, s * 1.7f, 0f, 0.0028f);
            rim.Clear();
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * 360f;
                float r = s * 0.5f * (1f + 0.22f * FxMath.Noise(i * 0.55f + t * 1.3f, 11) + 0.12f * b * Mathf.Sin(i * 1.9f));
                rim.Add(c + FxMath.Dir(a) * r);
            }
            d.Fan(FxMats.GlowStrip, FxMath.A(glow, alpha * (0.35f + 0.5f * b)), c, rim, 0.0029f, 0.04f);
            d.Fan(FxMats.Shade, FxMath.A(body, alpha), c, rim, 0.003f, 0.35f);
        }

        public static void Draw(FxDraw d, Vector3 c, float t, float size, Color glow, Color body, float alpha, float rate)
        {
            float b = Beat(t, rate);
            float s = size * (0.85f + 0.22f * b);
            d.Sprite(FxMats.Glow, FxMath.A(glow, alpha * (0.35f + 0.45f * b)), c, s * 2.6f, 0f, 0.0028f);
            rim.Clear();
            for (int i = 0; i < 24; i++)
            {
                // The classic heart curve, wobbling a little like something alive.
                float a = i / 24f * Mathf.PI * 2f;
                float x = 16f * Mathf.Pow(Mathf.Sin(a), 3f);
                float y = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);
                float wob = 1f + 0.05f * FxMath.Noise(i * 0.8f + t * 3f, 3);
                rim.Add(c + new Vector3(x, 0f, y) * (s / 34f) * wob);
            }
            d.Fan(FxMats.GlowStrip, FxMath.A(glow, alpha * (0.5f + 0.4f * b)), c, rim, 0.0029f, 0.05f);
            d.Fan(FxMats.Shade, FxMath.A(body, alpha), c, rim, 0.003f, 0.3f);
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>
    /// Judgment: a pair of scales over the accused. It hangs level, weighs, wobbles, and settles: the condemned pan
    /// sinks red, the innocent one sinks pale gold.
    /// </summary>
    public class FxScale : FxEffect
    {
        public Pawn pawn;
        public bool guilty;
        public float size = 1f;
        private bool flashed;

        private static readonly Color Silver = new Color(0.85f, 0.9f, 1f, 1f), Under = new Color(0.06f, 0.07f, 0.12f, 0.75f);
        private static readonly Color Guilt = new Color(1f, 0.18f, 0.15f, 1f), Grace = new Color(1f, 0.9f, 0.55f, 1f);
        private static readonly List<Vector3> pts = new List<Vector3>(16);
        private static readonly List<float> w1 = new List<float>(16), w2 = new List<float>(16);

        public FxScale() { life = 2.3f; }

        public override bool Done => pawn == null || !pawn.Spawned || pawn.Map != map;

        private void Line(FxDraw d, Vector3 a, Vector3 b, float w, Color c, float alpha)
        {
            pts.Clear(); w1.Clear(); w2.Clear();
            pts.Add(a); pts.Add(b);
            w1.Add(w * 2.2f); w1.Add(w * 2.2f); w2.Add(w); w2.Add(w);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(Under, alpha), pts, w1, 0.2f, 1f, 0.004f);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(c, alpha), pts, w2, 0.2f, 1f, 0.005f);
        }

        private void Pan(FxDraw d, Vector3 hang, Color c, float alpha, float glow)
        {
            Vector3 up = Vector3.forward;
            Vector3 bowl = hang - up * 0.42f * size;
            Line(d, hang, bowl + Vector3.left * 0.2f * size, 0.025f * size, Silver, alpha);
            Line(d, hang, bowl + Vector3.right * 0.2f * size, 0.025f * size, Silver, alpha);
            pts.Clear(); w1.Clear();
            for (int i = 0; i <= 8; i++)
            {
                float u = i / 8f, x = (u - 0.5f) * 2f;
                pts.Add(bowl + new Vector3(x * 0.26f * size, 0f, -0.1f * size * (1f - x * x)));
                w1.Add(0.07f * size);
            }
            d.Ribbon(FxMats.GlowStrip, FxMath.A(c, alpha), pts, w1, 0.2f, 1f, 0.005f);
            if (glow > 0f) d.Sprite(FxMats.Glow, FxMath.A(c, alpha * glow), bowl, 0.9f * size, 0f, 0.006f);
        }

        public override void Draw(FxDraw d, float age)
        {
            float env = Mathf.Clamp01(age / 0.2f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - life * 0.75f) / (life * 0.25f))));
            Vector3 up = Vector3.forward;
            Vector3 c = pawn.DrawPos + up * 1.25f * size;
            Vector3 pivot = c + up * 0.45f * size;
            // Weigh, waver, settle.
            float t = Mathf.Max(0f, age - 0.35f);
            float target = guilty ? 24f : -24f;
            float tilt = age < 0.35f ? 3f * Mathf.Sin(age * 25f) : target * (1f - Mathf.Exp(-4f * t) * Mathf.Cos(11f * t));
            float settled = Mathf.Clamp01((age - 0.9f) / 0.3f);
            if (settled > 0f && !flashed)
            {
                flashed = true;
                Vector3 sunk = pivot + new Vector3(Mathf.Sign(target) * 0.7f * size, 0f, -0.3f * size - 0.42f * size);
                FxManager.Add(map, new FxBurst { at = sunk, col = guilty ? Guilt : Grace, radius = 0.7f * size, sparks = 8 });
                if (guilty) FxManager.Add(map, new FxBeam { from = (FxAnchor)(pawn.DrawPos + up * 4f), to = FxAnchor.Of(pawn), col = Guilt, width = 0.3f, life = 0.45f });
            }
            // Post and base.
            Line(d, pivot + up * 0.12f * size, c - up * 0.55f * size, 0.04f * size, Silver, env);
            Line(d, c - up * 0.55f * size + Vector3.left * 0.25f * size, c - up * 0.55f * size + Vector3.right * 0.25f * size, 0.05f * size, Silver, env);
            d.Sprite(FxMats.Glow, FxMath.A(Silver, env * 0.6f), pivot, 0.35f * size, 0f, 0.006f);
            // Beam, turned about the pivot: positive tilt drops the right-hand pan.
            float rad = tilt * Mathf.Deg2Rad;
            Vector3 arm = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad)) * 0.72f * size;
            Line(d, pivot - arm, pivot + arm, 0.045f * size, Silver, env);
            // The pans hang straight down from the ends.
            Color right = guilty ? Guilt : Silver, left = guilty ? Silver : Grace;
            Pan(d, pivot + arm, Color.Lerp(Silver, right, settled), env, guilty ? settled * 0.8f : 0f);
            Pan(d, pivot - arm, Color.Lerp(Silver, left, settled), env, guilty ? 0f : settled * 0.8f);
        }
    }
}
