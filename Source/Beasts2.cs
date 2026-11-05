using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Courtesan Bears: witchbeasts of the Augria Sand Dunes' flower gardens. The flowers covering them are parasites
    // drinking the bear dry (where there are none, it has withered); a hook-clawed swipe can leave seeds in a wound.
    // Where one dies, the flowers it carried take root.
    // Also: Capella's black dragon, drawn as a dragon rather than a hulking person.

    [DefOf]
    public static class RZ_Beasts2DefOf
    {
        public static ThingDef RZ_CourtesanBear;
        public static HediffDef RZ_ParasiticBlossom;
        static RZ_Beasts2DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Beasts2DefOf));
    }

    public static class CourtesanBears
    {
        public static bool Is(Pawn p) => RZ_Beasts2DefOf.RZ_CourtesanBear != null && p?.def == RZ_Beasts2DefOf.RZ_CourtesanBear;

        /// <summary>A swipe from those hooked claws can leave flower seeds in the wound.</summary>
        public static void OnHit(Pawn victim, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn b) || !Is(b) || victim.Dead || !victim.RaceProps.IsFlesh || dinfo.Def == null || dinfo.Def.isRanged || Witchbeasts.IsBeast(victim)) return;
            if (!Rand.Chance(0.35f)) return;
            Pawn v = victim;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (v.Dead) return;
                Hediff h = v.health.hediffSet.GetFirstHediffOfDef(RZ_Beasts2DefOf.RZ_ParasiticBlossom);
                if (h == null) v.health.AddHediff(RZ_Beasts2DefOf.RZ_ParasiticBlossom);
                else h.Severity = Mathf.Min(1f, h.Severity + 0.15f);
            });
        }

        /// <summary>Where a courtesan bear dies, its flowers take root.</summary>
        public static void OnDeath(Pawn dead)
        {
            if (!Is(dead) || dead.MapHeld == null) return;
            Map map = dead.MapHeld;
            ThingDef rose = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Rose") ?? DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Daylily");
            if (rose == null) return;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(dead.PositionHeld, 1.9f, true).InRandomOrder().Take(Rand.RangeInclusive(2, 4)))
            {
                if (!c.InBounds(map) || c.GetPlant(map) != null || c.GetEdifice(map) != null || map.fertilityGrid.FertilityAt(c) <= 0f && !c.GetTerrain(map).defName.Contains("Sand")) continue;
                Plant p = (Plant)ThingMaker.MakeThing(rose);
                p.Growth = 1f;
                GenSpawn.Spawn(p, c, map);
            }
        }
    }

    public static class DemiBeasts
    {
        private static PawnKindDef[] kinds;
        public static PawnKindDef Random() => (kinds ??= new[] { "RZ_DemiBeast", "RZ_DemiBeastB", "RZ_DemiBeastC", "RZ_DemiBeastD" }
            .Select(n => DefDatabase<PawnKindDef>.GetNamedSilentFail(n)).Where(k => k != null).ToArray()).RandomElementWithFallback();
    }

    /// <summary>
    /// Bodies drawn as something else entirely: Capella's black dragon, and Daphne riding inside the Centipede Coffin.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class DragonFormRender
    {
        private static Graphic dragon, coffin;
        public static Graphic Dragon => dragon ??= GraphicDatabase.Get<Graphic_Multi>("Things/ReZero/Lust/BlackDragon", ShaderDatabase.Cutout, new Vector2(6f, 6f), Color.white);
        public static Graphic Coffin => coffin ??= GraphicDatabase.Get<Graphic_Multi>("Things/ReZero/Witchbeast/CentipedeCoffin", ShaderDatabase.Cutout, new Vector2(2.4f, 2.4f), Color.white);

        public static bool InForm(Pawn p) => Form(p, out _, out _);

        public static bool Form(Pawn p, out Graphic g, out float lift)
        {
            g = null; lift = 0f;
            HediffSet set = p?.health?.hediffSet;
            if (set == null) return false;
            // Most pawns on screen carry no hediffs at all: only a hovering dragon can still need a body swap then.
            if (set.hediffs.Count == 0) return Dragons.Form(p, out g, out lift);
            if (RZ_LustDefOf.RZ_DragonForm != null && set.HasHediff(RZ_LustDefOf.RZ_DragonForm)) { g = Dragon; lift = 0.6f; return true; }
            if (Coffins.In(p)) { g = Coffin; lift = 0.35f; return true; }
            if (Beastform.Form(p, out g, out lift)) return true;
            if (Dragons.Form(p, out g, out lift)) return true;
            if (Watchtower.Mimic(p, out g)) return true;
            if (MoveFx.Hidden(p, out g)) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.DynamicDrawPhaseAt))]
    public static class Patch_DragonForm_Draw
    {
        public static bool Prefix(PawnRenderer __instance, DrawPhase phase, Vector3 drawLoc, Rot4? rotOverride, Pawn ___pawn)
        {
            if (!DragonFormRender.Form(___pawn, out Graphic g, out float lift)) return true;
            if (phase == DrawPhase.Draw)
            {
                Rot4 rot = rotOverride ?? ___pawn.Rotation;
                g.Draw(drawLoc + new Vector3(0f, 0f, lift), rot, ___pawn);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnRenderer), "ParallelPreRenderPawnAt")]
    public static class Patch_DragonForm_PreRender
    {
        public static bool Prefix(Pawn ___pawn) => !DragonFormRender.InForm(___pawn);
    }
}

namespace ReZeroAuthorities
{
    /// <summary>Pawns drawn in another shape (a dragon, a coffin, hidden by a move) skip the game's pre-render pass, so
    /// the silhouette the game draws when zoomed out has nothing to draw from: leave them out of it.</summary>
    [HarmonyLib.HarmonyPatch(typeof(Verse.SilhouetteUtility), nameof(Verse.SilhouetteUtility.ShouldDrawSilhouette))]
    public static class Patch_NoSilhouetteInForm
    {
        public static void Postfix(Verse.Thing thing, ref bool __result)
        {
            if (__result && thing is Verse.Pawn p && DragonFormRender.InForm(p)) __result = false;
        }
    }
}
