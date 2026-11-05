using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Bokko fruit wakes a Gate up; Hexcel, the illegal drug made from it, makes a Gate overflow. Under Hexcel a caster's
    // mana surges (half again the pool, four times the refill, cheaper spells), and the body pays: vessels rupture and
    // bleed, organs tear.

    [DefOf]
    public static class RZ_HexcelDefOf
    {
        public static HediffDef RZ_HexcelRupture;
        static RZ_HexcelDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_HexcelDefOf));
    }

    /// <summary>Eating it puts a little mana straight into a caster's Gate.</summary>
    public class IngestionOutcomeDoer_Mana : IngestionOutcomeDoer
    {
        public float mana = 0.1f;

        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            Need_Mana n = ManaUtility.GateOf(pawn)?.Need;
            if (n != null) n.CurLevel = Mathf.Min(n.MaxLevel, n.CurLevel + mana * ingestedCount);
        }
    }

    /// <summary>Hexcel in the blood: every few hours something inside gives way.</summary>
    public class Hediff_Hexcel : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(1250, delta) || pawn.Dead || !Rand.Chance(0.3f)) return;
            BodyPartRecord part = pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside).RandomElementWithFallback();
            if (part == null) return;
            Hediff r = HediffMaker.MakeHediff(RZ_HexcelDefOf.RZ_HexcelRupture, pawn, part);
            r.Severity = Rand.Range(1.5f, 4f);
            pawn.health.AddHediff(r, part);
            // A Gate already worked to its limit tears a little more.
            Hediff_Gate g = ManaUtility.GateOf(pawn);
            if (g != null && !g.broken && g.Need != null && g.Need.CurLevelPercentage > 0.95f) g.damage = Mathf.Min(0.99f, g.damage + 0.02f);
        }
    }
}
