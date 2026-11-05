using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    // Shaula's shot, as it looks in the anime: a white crosshair flash where she stands as she takes aim (with the
    // shoot sound), the needle of light (with the beam sound), and the needle left standing in the ground where it
    // hit, glowing for a moment before it fades away.

    [DefOf]
    public static class RZ_SfxDefOf
    {
        public static SoundDef RZ_Sfx_ShaulaShoot;
        public static SoundDef RZ_Sfx_ShaulaBeam;
        public static SoundDef RZ_Sfx_LionsHeart;
        public static SoundDef RZ_Sfx_GluttonyEat;
        static RZ_SfxDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SfxDefOf));
    }

    public static class Sfx
    {
        public static void Play(SoundDef s, Thing at)
        {
            if (s == null || !RZMod.Settings.abilitySounds || at?.MapHeld == null) return;
            s.PlayOneShot(new TargetInfo(at.PositionHeld, at.MapHeld));
        }

        public static void Play(SoundDef s, IntVec3 cell, Map map)
        {
            if (s == null || !RZMod.Settings.abilitySounds || map == null) return;
            s.PlayOneShot(new TargetInfo(cell, map));
        }

        public static bool IsShaulaShot(ThingDef proj) => proj != null && (proj == RZ_ShaulaDefOf.RZ_HellNeedle || proj.defName == "RZ_TinyNeedle");
    }

    /// <summary>The flash as she takes aim: a bright core, a ring, a long cross of light, a dashed line through it.</summary>
    public class FxCrosshair : FxEffect
    {
        public FxAnchor at;
        public float size = 1f;
        public Color col = new Color(0.82f, 0.9f, 1f);

        public FxCrosshair() { life = 0.7f; }

        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map) + new Vector3(0f, 0f, 0.35f);
            float t = Mathf.Clamp01(age / life);
            // It gathers, then flares at the moment she fires.
            float gather = FxMath.OutCubic(Mathf.Clamp01(t / 0.6f));
            float flare = t > 0.75f ? 1f - (t - 0.75f) / 0.25f : t / 0.75f;
            float flick = 0.85f + 0.15f * Mathf.Sin(age * 70f);
            float s = size * (0.6f + 0.4f * gather);
            Color white = Color.Lerp(col, Color.white, 0.6f);
            d.Sprite(FxMats.Glow, FxMath.A(col, 0.55f * flare), c, 2.2f * s, 0f, 0.004f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, flare * flick), c, 0.8f * s, 0f, 0.0045f);
            // The ring closes in as she locks on.
            d.Sprite(FxMats.Ring, FxMath.A(white, 0.8f * flare), c, Mathf.Lerp(2.6f, 1.1f, gather) * s, 0f, 0.004f);
            // The long slanted spike and the short cross.
            d.Quad(FxMats.GlowStrip, FxMath.A(white, flare * flick), c, 0.09f * s, 3.4f * s * gather, 25f, 0.0046f);
            d.Quad(FxMats.GlowStrip, FxMath.A(white, 0.85f * flare), c, 0.07f * s, 1.5f * s * gather, 115f, 0.0046f);
            // The horizontal line, with dashes beyond it.
            d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.75f * flare), c, 0.05f * s, 4.2f * s * gather, 90f, 0.0044f);
            for (int k = -1; k <= 1; k += 2)
                for (int j = 1; j <= 2; j++)
                    d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.6f * flare), c + new Vector3(k * (2.3f + j * 0.45f) * s * gather, 0f, 0f), 0.06f * s, 0.25f * s, 90f, 0.0044f);
        }
    }

    /// <summary>The needle that hit, left standing in the ground at a slant: white-hot, a faint trail above, then gone.</summary>
    public class FxNeedleStuck : FxEffect
    {
        public Vector3 at;
        public Vector3 dir = Vector3.forward;
        public float length = 1.1f;

        public FxNeedleStuck() { life = 1.6f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / life);
            float fade = t < 0.55f ? 1f : 1f - FxMath.InCubic((t - 0.55f) / 0.45f);
            // It leans back the way it came.
            Vector3 back = FxMath.Flat(-dir).normalized;
            if (back.sqrMagnitude < 0.01f) back = Vector3.forward;
            float rot = back.AngleFlat();
            float len = length * (t < 0.55f ? 1f : Mathf.Lerp(1f, 0.3f, (t - 0.55f) / 0.45f));
            Vector3 mid = at + back * (len * 0.5f);
            d.Quad(FxMats.GlowStrip, FxMath.A(new Color(0.6f, 0.75f, 1f), 0.45f * fade), mid, 0.16f, len * 1.1f, rot, 0.003f);
            d.Quad(FxMats.GlowStrip, FxMath.A(Color.white, fade), mid, 0.05f, len, rot, 0.0035f);
            // The faint trail it left in the air, drifting up.
            Vector3 tail = at + back * (len + 0.6f) + new Vector3(0f, 0f, age * 0.3f);
            d.Quad(FxMats.GlowStrip, FxMath.A(new Color(0.75f, 0.85f, 1f), 0.2f * fade), tail, 0.1f, 1f, rot, 0.0025f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, 0.6f * fade), at, 0.28f, 0f, 0.0035f);
            // As it goes, a few motes of light.
            if (t > 0.55f && !d.Light)
                for (int k = 0; k < 5; k++)
                {
                    float r = (t - 0.55f) * 2.2f;
                    Vector3 p = mid + FxMath.Dir(k * 72f + seed % 60) * r * 0.6f + new Vector3(0f, 0f, r * 0.5f);
                    d.Sprite(FxMats.Glow, FxMath.A(new Color(0.8f, 0.9f, 1f), 0.7f * fade), p, 0.12f, 0f, 0.0036f);
                }
        }
    }

    /// <summary>Hell's Snipe's needle: when it lands, it stays standing for a moment.</summary>
    public class Projectile_HellNeedle : Bullet
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 at = ExactPosition, dir = destination - origin;
            float len = def?.graphicData?.drawSize.y ?? 1.4f;
            base.Impact(hitThing, blockedByShield);
            try { if (map != null && FxManager.On) FxManager.Add(map, new FxNeedleStuck { at = at, dir = dir, length = len * 0.75f }); }
            catch { }
        }
    }

    /// <summary>Hell's Snipe: the beam sound goes once per burst, as the first needle leaves.</summary>
    public class Verb_HellsSnipe : Verb_Shoot
    {
        protected override bool TryCastShot()
        {
            bool first = burstShotsLeft >= verbProps.burstShotCount;
            Vector3 from = caster.DrawPos, to = currentTarget.CenterVector3;
            bool ok = base.TryCastShot();
            if (ok && first)
            {
                Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, caster);
                // The streak of light it leaves along the line between them.
                if (FxManager.On && caster.Map != null) FxManager.Add(caster.Map, new FxBeam { from = from, to = to, col = new Color(0.85f, 0.92f, 1f), width = 0.14f, life = 0.3f, impact = false });
            }
            return ok;
        }
    }

    /// <summary>As Shaula starts to aim: the crosshair flash and the shoot sound.</summary>
    [HarmonyPatch(typeof(Stance_Warmup), nameof(Stance_Warmup.InitEffects))]
    public static class Patch_Warmup_ShaulaAim
    {
        public static void Postfix(Stance_Warmup __instance, bool afterReload)
        {
            if (afterReload) return;
            Verb v = __instance.verb;
            if (!ShaulaAim.IsSnipe(v) || !(v.caster is Pawn p) || !p.Spawned) return;
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaShoot, p);
            if (!FxManager.On) return;
            float life = Mathf.Max(0.35f, __instance.ticksLeft / 60f);
            FxManager.Add(p.Map, new FxCrosshair { at = FxAnchor.Of(p), life = life });
            // The three red dots, settling on whoever she's aiming at.
            LocalTargetInfo t = __instance.focusTarg;
            if (t.IsValid) FxManager.Add(p.Map, new FxRedDots { at = t.HasThing ? FxAnchor.Of(t.Thing) : (FxAnchor)t.CenterVector3, life = life });
        }
    }

    /// <summary>Three red dots on the face of whoever's being aimed at, as in the anime.</summary>
    public class FxRedDots : FxEffect
    {
        public FxAnchor at;

        public FxRedDots() { life = 1f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / life);
            float a = Mathf.Clamp01(age / 0.15f) * (t > 0.92f ? (1f - t) / 0.08f : 1f);
            Vector3 c = at.Pos(map);
            if (at.thing is Pawn) c.z += 0.25f;
            ShaulaAim.Dots(d, c, a, age);
        }
    }

    public static class ShaulaAim
    {
        private static readonly Vector3[] offsets = { new Vector3(0.02f, 0f, 0.2f), new Vector3(-0.14f, 0f, -0.04f), new Vector3(0.15f, 0f, -0.1f) };

        public static bool IsSnipe(Verb v) => v is Verb_HellsSnipe
            || v is Verb_CastAbility ca && ca.ability?.def != null && (ca.ability.def == RZ_ShaulaDefOf.RZ_InfiniteHellsSnipe || ca.ability.def == RZ_ShaulaDefOf.RZ_HeadSnipe || ca.ability.def == RZ_ShaulaDefOf.RZ_HellsSnipeArt);

        public static void Dots(FxDraw d, Vector3 c, float alpha, float clock)
        {
            if (alpha <= 0f) return;
            for (int k = 0; k < 3; k++)
            {
                float flick = 0.85f + 0.15f * Mathf.Sin(clock * 9f + k * 2.1f);
                Vector3 p = c + offsets[k];
                d.Sprite(FxMats.Glow, new Color(1f, 0.1f, 0.1f, 0.75f * alpha * flick), p, 0.26f, 0f, 0.006f);
                d.Sprite(FxMats.Glow, new Color(1f, 0.55f, 0.5f, alpha), p, 0.08f, 0f, 0.0062f);
            }
        }

        /// <summary>While the player aims Hell's Snipe, the dots sit on whatever's under the cursor.</summary>
        public static void Cursor(Map map, FxDraw d, float clock)
        {
            Targeter t = Find.Targeter;
            if (t == null || !t.IsTargeting || !(t.targetingSource is Verb v) || !IsSnipe(v) || Find.CurrentMap != map) return;
            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(map)) return;
            Pawn under = cell.GetFirstPawn(map);
            Vector3 c = under != null ? under.DrawPos + new Vector3(0f, 0f, 0.25f) : UI.MouseMapPosition();
            Dots(d, c, 1f, clock);
        }
    }

    /// <summary>Her needle isn't a weapon she holds: don't draw it in her hand.</summary>
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.CarryWeaponOpenly))]
    public static class Patch_HideHellsSnipe
    {
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result && RZ_ShaulaDefOf.RZ_HellsSnipe != null && pawn?.equipment?.Primary?.def == RZ_ShaulaDefOf.RZ_HellsSnipe) __result = false;
        }
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming))]
    public static class Patch_HideHellsSnipeAiming
    {
        public static bool Prefix(Thing eq) => RZ_ShaulaDefOf.RZ_HellsSnipe == null || eq?.def != RZ_ShaulaDefOf.RZ_HellsSnipe;
    }
}
