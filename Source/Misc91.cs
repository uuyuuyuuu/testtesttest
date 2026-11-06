using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// Optional: enemies who down a Return by Death holder finish the job instead of carrying them off. Being kidnapped
    /// leaves the loop stuck with no death to return through; this way the holder simply goes back.
    /// </summary>
    public static class RBDFinishOff
    {
        public static bool On => RZMod.Settings.rbdFinishOff;

        public static Pawn NearestFoe(Pawn p, float radius)
        {
            if (!p.Spawned) return null;
            Pawn best = null;
            float bd = radius * radius;
            foreach (Pawn o in p.Map.mapPawns.AllPawnsSpawned)
            {
                if (o == p || o.Dead || o.Downed || !o.HostileTo(p)) continue;
                float d = (o.Position - p.Position).LengthHorizontalSquared;
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        public static void OnDowned(Pawn p, DamageInfo? dinfo)
        {
            if (!On || p == null || p.Dead || !p.Spawned || p.Faction != Faction.OfPlayerSilentFail || !RBDComponent.IsHolder(p)) return;
            if (!RBDComponent.Enabled || RBDComponent.Instance?.Active != true) return;   // with nothing to return to, don't kill them
            Pawn foe = dinfo?.Instigator as Pawn;
            if (foe == null || !foe.HostileTo(p)) foe = NearestFoe(p, 30f);
            if (foe == null) return;   // downed by something with nobody hostile around: leave it alone
            if (!Rand.Chance(RZMod.Settings.rbdFinishOffChance)) return;
            Pawn victim = p, killer = foe;
            int delay = Rand.RangeInclusive(40, 120);
            WitchFactorComponent.Instance?.After(delay, () =>
            {
                if (victim.Dead || !victim.Downed || !victim.Spawned) return;
                Pawn k = killer != null && !killer.Dead && !killer.Downed && killer.Spawned && killer.Map == victim.Map ? killer : NearestFoe(victim, 40f);
                if (k == null) return;
                if (victim.Map == Find.CurrentMap) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_FinishedOff".Translate(k.LabelShort), new Color(0.85f, 0.2f, 0.2f), 3f);
                BodyPartRecord neck = victim.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Neck);
                victim.Kill(new DamageInfo(DamageDefOf.Cut, 9999f, 999f, -1f, k, neck));
            });
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
    public static class Patch_RBDFinishOff_Downed
    {
        public static void Postfix(Pawn_HealthTracker __instance, DamageInfo? dinfo, Pawn ___pawn)
        {
            try { RBDFinishOff.OnDowned(___pawn, dinfo); }
            catch (System.Exception e) { Log.ErrorOnce("[Re:Zero] Finish-off failed: " + e, 0x52C91); }
        }
    }

    /// <summary>With the option on, nobody carries a Return by Death holder away.</summary>
    [HarmonyPatch(typeof(KidnapAIUtility), nameof(KidnapAIUtility.TryFindGoodKidnapVictim))]
    public static class Patch_RBDNoKidnap
    {
        public static void Postfix(ref bool __result, ref Pawn victim)
        {
            if (__result && RBDFinishOff.On && victim != null && RBDComponent.IsHolder(victim))
            {
                victim = null;
                __result = false;
            }
        }
    }
}
