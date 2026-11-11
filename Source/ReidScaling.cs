using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Reid Astrea fights at exactly the level of whoever drew the sword. However fast, however tough, however sure
    // of hand they've been made by anything else, a clean blow on him comes down to their own skill, his bruises hurt
    // as much as they can stand, and he's always a step quicker. Bringing someone absurd doesn't make the exam easy.

    /// <summary>Reid's own speed, kept one step ahead of his opponent's.</summary>
    public class Hediff_ReidSpecter : HediffWithComps
    {
        private HediffStage stage;
        private int builtAt = -9999;

        public override HediffStage CurStage
        {
            get
            {
                HediffStage b = base.CurStage;
                if (b == null) return null;
                int now = Find.TickManager?.TicksGame ?? 0;
                if (stage != null && now - builtAt < 250 && now >= builtAt) return stage;
                builtAt = now;
                TowerInterior t = TowerInterior.Of(pawn.MapHeld);
                Pawn foe = t != null && t.reid == pawn ? t.examinee : null;
                float extra = 0f;
                if (foe != null && foe.Spawned)
                {
                    float theirs = foe.GetStatValue(StatDefOf.MoveSpeed, true, 250);
                    extra = Mathf.Max(0f, theirs - 5.5f) * 1.15f;
                }
                stage = new HediffStage
                {
                    painFactor = b.painFactor,
                    totalBleedFactor = b.totalBleedFactor,
                    statOffsets = new System.Collections.Generic.List<StatModifier>(),
                    statFactors = b.statFactors,
                };
                if (b.statOffsets != null)
                    foreach (StatModifier m in b.statOffsets)
                        stage.statOffsets.Add(new StatModifier { stat = m.stat, value = m.stat == StatDefOf.MoveSpeed ? m.value + extra : m.value });
                return stage;
            }
        }
    }

    /// <summary>Whether a blow on Reid lands clean comes down to skill alone; modded dodge doesn't keep him off.</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetDodgeChance")]
    public static class Patch_ReidDodge
    {
        public static void Postfix(Verb_MeleeAttack __instance, LocalTargetInfo target, ref float __result)
        {
            if (!TowerInterior.ReidOut) return;
            Pawn c = __instance.CasterPawn, v = target.Pawn;
            if (c == null || v == null) return;
            if (TowerInterior.IsReidExam(v, c)) __result = 1f - TowerInterior.LandChance(c);
            else if (TowerInterior.IsReidExam(c, v)) __result = Mathf.Min(__result, 0.25f);
        }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetNonMissChance")]
    public static class Patch_ReidNonMiss
    {
        public static void Postfix(Verb_MeleeAttack __instance, LocalTargetInfo target, ref float __result)
        {
            if (!TowerInterior.ReidOut) return;
            Pawn c = __instance.CasterPawn, v = target.Pawn;
            if (c == null || v == null) return;
            if (TowerInterior.IsReidExam(v, c)) __result = 1f;            // the swing goes where it's aimed; whether it lands is his call
            else if (TowerInterior.IsReidExam(c, v)) __result = Mathf.Max(__result, 0.9f);
        }
    }
}
