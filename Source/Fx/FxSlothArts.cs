using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>The look of the rest of the Sloth moveset. Each returns the seconds until the blow lands.</summary>
    public static class SlothArtsFx
    {
        private static bool See(Map map) => map != null && FxManager.On && SlothUtility.HandsVisible(map);

        /// <summary>A fist driven straight in, fast. Barrage uses it too (index/count spread the shoulders, delay staggers).</summary>
        public static float Punch(Pawn caster, Thing target, Vector3 at, int index = 0, int count = 1, float delay = 0f, float size = 1f)
        {
            float reach = 0.13f + Mathf.Min(0.24f, FxMath.Flat(at - caster.DrawPos).magnitude * 0.016f);
            if (See(caster.Map))
                FxManager.Add(caster.Map, new FxArm
                {
                    caster = caster, target = target, point = at, index = index, count = count, size = size, style = HandStyle.For(caster),
                    fist = true, reach = reach, grip = 0.05f, hold = 0.06f, retract = 0.26f, delay = delay,
                }.Ready());
            return delay + reach;
        }

        /// <summary>A flat hand rises over the target, hangs there edge-down, and snaps down. Returns the seconds until it lands.</summary>
        public static float Chop(Pawn caster, Pawn v, bool dodged)
        {
            float reach = 0.42f + Mathf.Min(0.2f, FxMath.Flat(v.DrawPos - caster.DrawPos).magnitude * 0.015f);
            if (See(caster.Map))
            {
                HandStyle st = HandStyle.For(caster);
                FxManager.Add(caster.Map, new FxArm
                {
                    caster = caster, target = v, point = v.DrawPos, size = 1.05f, handScale = 1.1f, style = st,
                    flat = true, reach = reach, grip = 0.06f, hold = 0.12f, retract = 0.3f,
                }.Ready());
                if (!dodged) FxManager.Add(caster.Map, new FxCut { at = FxAnchor.Of(v), col = st.rim, delay = reach });
            }
            return reach;
        }

        /// <summary>A hand closes on someone, lifts, and brings them down. Returns the seconds until they hit the ground.</summary>
        public static float Grab(Pawn caster, Pawn v, bool dodged)
        {
            float reach = SlothUtility.ReachTime(caster, v.DrawPos);
            const float grip = 0.15f, hold = 0.55f;
            if (See(caster.Map))
                FxManager.Add(caster.Map, new FxArm
                {
                    caster = caster, target = v, point = v.DrawPos, size = 1.15f, style = HandStyle.For(caster),
                    reach = reach, grip = grip, hold = dodged ? 0f : hold, retract = 0.32f, lift = dodged ? Vector3.zero : Vector3.forward * 1.3f,
                }.Ready());
            return reach + grip + hold;
        }

        public static void SlamDown(Pawn caster, Vector3 at, float radius)
        {
            if (caster.Map == null || !FxManager.On) return;
            FxManager.Add(caster.Map, new FxSlam { at = at, radius = radius, style = HandStyle.For(caster) });
        }

        public static void Impact(Pawn v, Vector3 dir, float size)
        {
            if (v.Spawned) Impact(v.Map, v.DrawPos, dir, size);
        }

        public static void Impact(Map map, Vector3 at, Vector3 dir, float size)
        {
            if (map == null || !FxManager.On) return;
            FxManager.Add(map, new FxImpact { at = at, dir = dir.sqrMagnitude > 0.001f ? FxMath.Flat(dir).normalized : Vector3.forward, size = size });
        }

        public static void Sweep(Pawn caster, float from, float to, float radius, int hands, out float rise, out float sweep)
        {
            rise = 0.3f; sweep = 0.42f;
            if (!See(caster.Map)) return;
            FxManager.Add(caster.Map, new FxSweep { caster = caster, from = from, to = to, radius = radius, hands = hands, rise = rise, sweep = sweep, style = HandStyle.For(caster) }.Ready());
        }

        public static void CocoonCatch(Pawn p, Vector3 from)
        {
            if (!See(p.Map)) return;
            Vector3 dir = FxMath.Flat(from - p.DrawPos);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            FxManager.Add(p.Map, new FxInkBurst { at = p.DrawPos + dir * 0.55f, size = 0.6f, style = HandStyle.For(p) });
        }

        public static void MindWave(Pawn caster, float radius)
        {
            if (caster.Map == null || !FxManager.On) return;
            FxManager.Add(caster.Map, new FxMindWave { at = caster.DrawPos, radius = radius });
        }

        public static void Contaminated(Pawn v)
        {
            if (v.Map == null || !FxManager.On) return;
            FxManager.Add(v.Map, new FxContaminated { pawn = v });
        }

        /// <summary>The bearer's own hands carry them: pushing off, cradling them through the air, catching the ground.</summary>
        public static void Leap(Pawn p, Vector3 launch)
        {
            if (!See(p.MapHeld)) return;
            FxManager.Add(p.MapHeld, new FxCradle { pawn = p, launch = launch, style = HandStyle.For(p) });
        }

        // ── Hands left out, and the cocoon ──

        private static readonly Dictionary<int, float> manifestBorn = new Dictionary<int, float>(), cocoonBorn = new Dictionary<int, float>();

        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            int id = p.thingIDNumber;
            Hediff_HandsManifest m = p.health.hediffSet.GetFirstHediff<Hediff_HandsManifest>();
            if (m != null) Manifested(d, p, m, clock, Born(manifestBorn, id, clock));
            else if (manifestBorn.Count > 0) manifestBorn.Remove(id);
            Hediff_HandCocoon c = p.health.hediffSet.GetFirstHediff<Hediff_HandCocoon>();
            if (c != null) Cocoon(d, p, c, clock, Born(cocoonBorn, id, clock));
            else if (cocoonBorn.Count > 0) cocoonBorn.Remove(id);
        }

        private static float Born(Dictionary<int, float> born, int id, float clock)
        {
            if (!born.TryGetValue(id, out float b) || b > clock) { b = clock; born[id] = b; }
            return clock - b;
        }

        private static void Manifested(FxDraw d, Pawn p, Hediff_HandsManifest m, float clock, float since)
        {
            if (!SlothUtility.HandsVisible(p.Map)) return;
            HandStyle st = HandStyle.For(p);
            bool big = (SlothUtility.SlothGene(p)?.defName ?? "").Contains("Crushing");
            int n = Mathf.Max(1, Mathf.Min(m.hands, d.Light ? 4 : 9));
            float size = big ? 1.1f : n == 1 ? 0.85f : 0.62f;
            Vector3 P = p.DrawPos, up = Vector3.forward;
            for (int k = 0; k < n; k++)
            {
                float intro = FxMath.OutBack(Mathf.Clamp01((since - k * 0.05f) / 0.6f));
                if (intro <= 0.01f) continue;
                // Fanned round the back and sides, each swaying on its own.
                float th = -125f + 250f * (k + 0.5f) / n + 8f * Mathf.Sin(clock * 0.9f + k * 1.3f);
                float r = (big ? 1.7f : 1.05f + 0.35f * FxMath.Hash(Id(p), k)) * (1f + 0.06f * Mathf.Sin(clock * 1.1f + k));
                float sg = th < 0f ? -1f : 1f;
                Vector3 shoulder = P + FxMath.Dir(th) * 0.3f + up * 0.12f;
                Vector3 end = P + FxMath.Dir(th) * r + up * (0.35f + 0.15f * Mathf.Sin(clock * 0.8f + k * 2f));
                Vector3 c1 = shoulder + FxMath.Dir(th + 25f * sg) * 0.45f + up * 0.45f;
                Vector3 c2 = end - FxMath.Dir(th) * 0.35f + FxMath.Dir(th - 90f) * 0.3f * Mathf.Sin(clock * 0.7f + k) + up * 0.3f;
                int seed = Id(p) * 31 + k;
                ShadowLimb.Draw(d, shoulder, c1, c2, end, intro, size, st, 0.92f, seed, clock, 0.8f, false, out Vector3 wrist, out Vector3 hd);
                if (intro > 0.3f)
                    FxHand.Draw(d, wrist, hd, size * 1.1f, 0.72f + 0.28f * Mathf.Sin(clock * 1.4f + k * 1.7f), (k & 1) == 1, st, 0.92f);
                if (k % 2 == 0) ShadowLimb.Sparks(d, st, clock, 0.8f, seed, 5);
            }
        }

        private static void Cocoon(FxDraw d, Pawn p, Hediff_HandCocoon c, float clock, float since)
        {
            if (!SlothUtility.HandsVisible(p.Map)) return;
            HandStyle st = HandStyle.For(p);
            Vector3 P = p.DrawPos, up = Vector3.forward, right = Vector3.right;
            float intro = FxMath.OutCubic(Mathf.Clamp01(since / 0.45f));
            float breathe = 0.03f * Mathf.Sin(clock * 2f);
            const float A = 0.88f;
            // A faint shell where the hands meet the air.
            d.Sprite(FxMats.Glow, FxMath.A(st.glow, 0.16f * intro), P, 2f, 0f, ShadowLimb.YAura - 0.0005f);
            d.Sprite(FxMats.Ring, FxMath.A(st.rim, 0.28f * intro), P, 1.75f + breathe, 0f, ShadowLimb.YAura - 0.0004f);
            int n = Mathf.Max(1, c.hands);
            if (n == 1)
            {
                // One hand: a big palm cupped round them from the side, fingers curled over the front.
                Hand(d, p, st, P - right * 0.66f + up * (0.02f + breathe), P + up * 0.08f, P - right * 0.16f + up * 0.24f, 0.95f, 0.5f, false, intro * A, clock, 1);
                return;
            }
            // Two hands cupped round them, one each side, like hands round a candle.
            for (int s = -1; s <= 1; s += 2)
                Hand(d, p, st, P + right * s * (0.64f + breathe) - up * 0.1f, P + up * 0.1f, P + right * s * 0.18f + up * 0.24f, 0.8f, 0.5f, s > 0, intro * A, clock, 3 + s);
            // More hands: a second pair closing over the shoulders, short of the face.
            if (n >= 4)
                for (int s = -1; s <= 1; s += 2)
                    Hand(d, p, st, P + right * s * 0.55f + up * (0.66f + breathe), P + right * s * 0.1f + up * 0.05f, P + right * s * 0.14f + up * 0.3f, 0.55f, 0.6f, s > 0, intro * A, clock, 7 + s);
            ShadowLimb.Sparks(d, st, clock, 0.7f * intro, Id(p), 6);
        }

        /// <summary>One cupping hand: a short arm from the shoulder bowing out to a wrist, the hand turned toward a point.</summary>
        private static void Hand(FxDraw d, Pawn p, HandStyle st, Vector3 wrist, Vector3 toward, Vector3 shoulder, float size, float open, bool mirror, float alpha, float clock, int k)
        {
            Vector3 f = FxMath.Flat(toward - wrist).normalized;
            Vector3 outward = FxMath.Flat(wrist - p.DrawPos).normalized;
            Vector3 c1 = shoulder + outward * 0.45f + Vector3.forward * 0.15f, c2 = wrist - f * 0.35f + outward * 0.1f;
            ShadowLimb.Draw(d, shoulder, c1, c2, wrist, 1f, size * 0.62f, st, alpha, Id(p) * 13 + k, clock, 0.25f, false, out _, out _);
            FxHand.Draw(d, wrist, f, size, open, mirror, st, alpha);
        }

        private static int Id(Pawn p) => p.thingIDNumber;
    }

    /// <summary>Where the edge of a hand comes down: a bright cut across the body, a short shock, a fleck of blood.</summary>
    public class FxCut : FxEffect
    {
        public FxAnchor at;
        public Color col = new Color(0.78f, 0.5f, 1f, 1f);
        private bool hit;
        private static readonly Color Blood = new Color(0.45f, 0.03f, 0.05f, 0.85f);

        public FxCut() { life = 0.45f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            if (!hit) { hit = true; FxManager.Shake(0.45f); }
            float grow = FxMath.OutCubic(Mathf.Min(1f, age / 0.06f)), fade = 1f - FxMath.InCubic(age / life);
            float ang = -32f + FxMath.Range(seed, 1, -10f, 10f);
            d.Quad(FxMats.Streak, FxMath.A(col, 0.9f * fade), c, 0.16f, 1.25f * grow, ang, 0.003f);
            d.Quad(FxMats.Streak, FxMath.A(Color.white, fade), c, 0.05f, 1.1f * grow, ang, 0.0032f);
            if (age < 0.15f) d.Sprite(FxMats.Ring, FxMath.A(col, 1f - age / 0.15f), c, 0.4f + age * 6f, 0f, 0.002f);
            if (d.Light) return;
            for (int k = 0; k < 5; k++)
            {
                float a = ang + 90f + FxMath.Range(seed, k + 5, -40f, 40f) + (k % 2 == 0 ? 0f : 180f);
                d.Sprite(FxMats.Puff, FxMath.A(Blood, fade * 0.8f), c + FxMath.Dir(a) * (0.15f + 0.35f * FxMath.OutCubic(age / life)), 0.12f, 0f, 0.0025f);
            }
        }
    }

    /// <summary>A blow landing: a shock ring, streaks thrown forward, a burst of dust.</summary>
    public class FxImpact : FxEffect
    {
        public Vector3 at, dir = Vector3.forward;
        public float size = 1f;
        public Color col = new Color(0.78f, 0.5f, 1f, 1f);
        public Color dust = new Color(0.34f, 0.3f, 0.27f, 0.7f);
        private bool shook;

        public FxImpact() { life = 0.5f; }

        public override void Draw(FxDraw d, float age)
        {
            if (!shook) { shook = true; FxManager.Shake(0.5f * size); }
            float t = age / life, o = FxMath.OutCubic(Mathf.Min(1f, t * 1.6f));
            if (age < 0.12f) d.Sprite(FxMats.Glow, FxMath.A(Color.white, (1f - age / 0.12f) * 0.6f), at, 0.9f * size, 0f, 0.003f);
            d.Sprite(FxMats.RingShade, FxMath.A(dust, (1f - t) * 0.6f), at, size * (0.5f + 1.8f * o), 0f, -0.001f);
            d.Sprite(FxMats.Ring, FxMath.A(col, (1f - t) * 0.65f), at, size * (0.35f + 2.1f * o), 0f, 0.001f);
            float baseAng = dir.AngleFlat();
            for (int k = 0; k < 7; k++)
            {
                float ang = baseAng + FxMath.Range(seed, k, -55f, 55f);
                float len = size * FxMath.Range(seed, k + 30, 0.4f, 0.95f) * o;
                d.Quad(FxMats.Streak, FxMath.A(col, (1f - t) * 0.8f), at + FxMath.Dir(ang) * (len * 0.5f + 0.15f * size), 0.06f * size, len, ang, 0.002f);
            }
            if (d.Light) return;
            for (int k = 0; k < 6; k++)
            {
                float ang = baseAng + 180f + FxMath.Range(seed, k + 60, -70f, 70f);
                d.Sprite(FxMats.Puff, FxMath.A(dust, (1f - t) * 0.5f), at + FxMath.Dir(ang) * size * 0.5f * o, size * (0.35f + 0.4f * t), ang + age * 60f, 0.0005f);
            }
        }
    }

    /// <summary>
    /// Joined Hands: the hands come together into one, the giant hand rises and sweeps across an arc, then sinks back.
    /// </summary>
    public class FxSweep : FxEffect
    {
        public Pawn caster;
        public float from, to, radius = 7f, rise = 0.3f, sweep = 0.42f;
        public int hands = 7;
        public HandStyle style = HandStyle.Unseen;
        private const float Retract = 0.45f;
        private static readonly List<Vector3> trail = new List<Vector3>(24);
        private static readonly List<float> tw = new List<float>(24), tw2 = new List<float>(24);

        public FxSweep Ready() { life = rise + sweep + Retract; return this; }

        public override bool Done => caster == null || !caster.Spawned || caster.Map != map;

        private float AngleAt(float age) => Mathf.LerpAngle(from, to, FxMath.InOut((age - rise) / sweep));

        public override void Draw(FxDraw d, float age)
        {
            Vector3 P = caster.DrawPos, up = Vector3.forward;
            float ang = AngleAt(age);
            float ext = age < rise ? FxMath.OutCubic(age / rise) : age < rise + sweep ? 1f : 1f - FxMath.InCubic((age - rise - sweep) / Retract);
            float join = Mathf.Clamp01(age / rise);
            // The separate hands, reaching to one point and merging.
            Vector3 merge = P + FxMath.Dir(from) * radius * 0.4f + up * 0.6f;
            int n = Mathf.Clamp(hands, 2, 6);
            if (join < 1f)
                for (int k = 0; k < n; k++)
                {
                    float th = -80f + 160f * (k + 0.5f) / n + from;
                    Vector3 sh = P + FxMath.Dir(th) * 0.25f + up * 0.15f;
                    ShadowLimb.Draw(d, sh, sh + up * 0.6f + FxMath.Dir(th) * 0.4f, merge + up * 0.5f, merge, 1f, 0.45f, style, 1f - join, seed + k, age, 0.6f, true, out _, out _);
                }
            if (ext <= 0.01f) return;
            Vector3 shoulder = P + up * 0.25f;
            Vector3 end = P + FxMath.Dir(ang) * radius * 0.82f;
            Vector3 c1 = shoulder + up * 1.4f + FxMath.Dir(ang) * 0.6f, c2 = end + up * 1f - FxMath.Dir(ang) * radius * 0.25f;
            float a = Mathf.Clamp01(join * 1.4f);
            ShadowLimb.Draw(d, shoulder, c1, c2, end, ext, 1.6f, style, a, seed, age, 0.5f, false, out Vector3 wrist, out Vector3 hd);
            if (ext > 0.2f) FxHand.Draw(d, wrist, hd, 1.6f * 1.6f, 1f, Mathf.DeltaAngle(from, to) < 0f, style, a);
            ShadowLimb.Sparks(d, style, age, a, seed, 16);

            // The swept arc, trailing.
            if (age > rise)
            {
                trail.Clear(); tw.Clear(); tw2.Clear();
                float done = Mathf.Clamp01((age - rise) / sweep);
                float fade = age > rise + sweep ? 1f - (age - rise - sweep) / Retract : 1f;
                for (int i = 0; i <= 16; i++)
                {
                    float s = i / 16f;
                    float aa = Mathf.LerpAngle(from, to, FxMath.InOut(s * done));
                    trail.Add(P + FxMath.Dir(aa) * radius * 0.82f);
                    tw.Add(1.2f * s); tw2.Add(0.35f * s);
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(style.glow, 0.35f * fade), trail, tw, 0f, 1f, ShadowLimb.YAura - 0.001f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(style.rim, 0.5f * fade), trail, tw2, 0f, 1f, ShadowLimb.YAura - 0.0005f);
                if (!d.Light)
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 pp = trail[Mathf.Clamp(Mathf.FloorToInt(FxMath.Hash(seed + 3, k) * trail.Count), 0, trail.Count - 1)];
                        d.Sprite(FxMats.Puff, FxMath.A(new Color(0.34f, 0.3f, 0.27f, 0.6f), 0.5f * fade), pp, 0.9f, k * 40f + age * 50f, -0.0015f);
                    }
            }
        }
    }

    /// <summary>The bearer carried by their own hands: pushing off, cradled through the air, then catching the ground.</summary>
    public class FxCradle : FxEffect
    {
        public Pawn pawn;
        public Vector3 launch;
        public HandStyle style = HandStyle.Unseen;
        private float landed = -1f;
        private Vector3 last;

        public FxCradle() { life = 8f; }

        public override bool Done => pawn == null || pawn.Destroyed || (landed >= 0f && pawn.Map != map);

        private bool TryPos(out Vector3 pos)
        {
            if (pawn.ParentHolder is PawnFlyer f && f.Spawned && f.Map == map) { pos = f.DrawPos; return true; }
            if (pawn.Spawned && pawn.Map == map) { pos = pawn.DrawPos; return true; }
            pos = last;
            return false;
        }

        public override void Draw(FxDraw d, float age)
        {
            if (!TryPos(out Vector3 P)) return;
            last = P;
            bool flying = pawn.ParentHolder is PawnFlyer;
            if (!flying && landed < 0f && age > 0.05f)
            {
                landed = age;
                FxManager.Add(map, new FxImpact { at = P + Vector3.back * 0.25f, dir = Vector3.back, size = 0.7f, col = style.rim });
            }
            if (landed >= 0f && age > landed + 0.5f) { life = age; return; }
            Vector3 up = Vector3.forward, right = Vector3.right;
            float hold = landed >= 0f ? 1f - (age - landed) / 0.5f : Mathf.Clamp01(age / 0.12f);
            for (int s = -1; s <= 1; s += 2)
            {
                int sd = seed + s;
                // Cupped beneath them.
                Vector3 sh = P + right * s * 0.2f + up * 0.15f;
                Vector3 end = P - up * 0.42f + right * s * 0.16f;
                ShadowLimb.Draw(d, sh, sh + right * s * 0.55f + up * 0.1f, P + right * s * 0.55f - up * 0.55f, end, 1f, 0.6f, style, hold, sd, age, 0.4f, false, out Vector3 w, out Vector3 hd);
                FxHand.Draw(d, w, hd, 0.68f, 0.45f, s < 0, style, hold);
                // Pushing off from where they stood.
                if (age < 0.5f)
                {
                    float a = 1f - age / 0.5f;
                    Vector3 e2 = launch + right * s * 0.3f;
                    Vector3 s2 = P + right * s * 0.22f;
                    ShadowLimb.Draw(d, s2, s2 - up * 0.3f + (launch - P) * 0.3f, e2 + up * 0.4f, e2, 1f, 0.55f, style, a, sd + 7, age, 0.3f, false, out Vector3 w2, out Vector3 hd2);
                    FxHand.Draw(d, w2, hd2, 0.62f, 1f, s < 0, style, a);
                }
                // Reaching for the ground as they come down.
                if (landed >= 0f)
                {
                    float a = 1f - (age - landed) / 0.5f;
                    Vector3 s3 = P + right * s * 0.2f;
                    Vector3 e3 = P - up * 0.3f + right * s * 0.5f;
                    ShadowLimb.Draw(d, s3, s3 + right * s * 0.3f, e3 + up * 0.25f, e3, 1f, 0.55f, style, a, sd + 13, age, 0.3f, false, out Vector3 w3, out Vector3 hd3);
                    FxHand.Draw(d, w3, hd3, 0.62f, 1f, s < 0, style, a);
                }
            }
            ShadowLimb.Sparks(d, style, age, hold, seed, 8);
        }
    }

    /// <summary>Mental Contamination: a black wave rolling out over the ground, a violet rim on it.</summary>
    public class FxMindWave : FxEffect
    {
        public Vector3 at;
        public float radius = 8f;
        private bool shook;
        private static readonly Color Dark = new Color(0.03f, 0f, 0.05f, 0.85f), Rim = new Color(0.7f, 0.32f, 1f, 1f);

        public FxMindWave() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            if (!shook) { shook = true; FxManager.Shake(0.6f); }
            float t = Mathf.Clamp01(age / 1.15f), fade = 1f - FxMath.InCubic(Mathf.Clamp01((age - 0.7f) / 0.9f));
            float r = radius * FxMath.OutCubic(t);
            float g = d.Ground;
            d.Sprite(FxMats.RingShade, FxMath.A(Dark, fade), at, 2f * r, 0f, g + 0.001f);
            d.Sprite(FxMats.RingShade, FxMath.A(Dark, 0.7f * fade), at, 2f * r * 0.9f, 0f, g + 0.0011f);
            d.Sprite(FxMats.Ring, FxMath.A(Rim, 0.55f * fade), at, 2f * r * 1.03f, 0f, g + 0.0013f);
            if (age < 0.5f) d.Sprite(FxMats.Puff, FxMath.A(Dark, 1f - age / 0.5f), at, 1.4f + age * 3f, age * 90f, 0.001f);
            if (d.Light) return;
            for (int k = 0; k < 20; k++)
            {
                float ang = k * 18f + FxMath.Range(seed, k, -8f, 8f);
                float rr = r * FxMath.Range(seed, k + 40, 0.88f, 1.02f);
                d.Sprite(FxMats.Puff, FxMath.A(Dark, 0.55f * fade), at + FxMath.Dir(ang) * rr, 0.8f + r * 0.08f, ang + age * 70f, 0.0008f);
            }
        }
    }

    /// <summary>A mind flooded: black haze swirling round the head, violet flecks of the voices.</summary>
    public class FxContaminated : FxEffect
    {
        public Pawn pawn;
        private static readonly Color Dark = new Color(0.04f, 0.01f, 0.06f, 0.75f), Fleck = new Color(0.8f, 0.5f, 1f, 0.9f);

        public FxContaminated() { life = 2.4f; }

        public override bool Done => pawn == null || !pawn.Spawned || pawn.Map != map;

        public override void Draw(FxDraw d, float age)
        {
            float env = Mathf.Clamp01(age / 0.25f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - 1.7f) / 0.7f)));
            Vector3 head = pawn.DrawPos + Vector3.forward * 0.35f;
            for (int k = 0; k < 6; k++)
            {
                float a = age * 160f + k * 60f;
                d.Sprite(FxMats.Puff, FxMath.A(Dark, env * 0.7f), head + FxMath.Dir(a) * 0.22f, 0.42f, a, 0.001f);
            }
            if (d.Light) return;
            for (int k = 0; k < 5; k++)
            {
                float ph = Mathf.Repeat(age * 0.9f + k * 0.2f, 1f);
                float flick = 0.5f + 0.5f * Mathf.Sin(age * 25f + k * 2f);
                d.Sprite(FxMats.Glow, FxMath.A(Fleck, env * flick * (1f - ph)), head + FxMath.Dir(k * 72f + age * 40f) * (0.25f + ph * 0.3f), 0.09f, 0f, 0.002f);
            }
        }
    }
}
