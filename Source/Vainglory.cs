using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Vainglory. Pandora rewrites what happened, as many times as she likes, as long as the conditions favor her:
    // wounds that were never dealt, people who were always buried, people who never existed, memories that were
    // always kind, and a death that simply didn't occur.

    public static class VaingloryUtility
    {
        public static readonly Color Pale = new Color(0.95f, 0.92f, 0.82f);

        public static GeneDef Gene(Pawn p) => GreedUtility.FactorGene(p, "RZ_Vainglory");

        public static void Shimmer(Vector3 at, Map map, int n = 4)
        {
            if (map == null) return;
            for (int i = 0; i < n; i++)
                FleckMaker.ThrowDustPuffThick(at + new Vector3(Rand.Range(-0.5f, 0.5f), 0f, Rand.Range(-0.5f, 0.5f)), map, Rand.Range(0.6f, 1.2f), Pale);
        }
    }

    // ───────────────────────── Generic: put a hediff on the target (or self) ─────────────────────────

    public class CompProperties_GiveHediff : CompProperties_AbilityEffect
    {
        public HediffDef hediff;
        public IntRange stunTicks = IntRange.Zero;
        public bool humanlikeOnly;
        public float strain = 0.1f;
        public CompProperties_GiveHediff() => compClass = typeof(CompAbilityEffect_GiveHediff);
    }

    public class CompAbilityEffect_GiveHediff : CompAbilityEffect
    {
        public new CompProperties_GiveHediff Props => (CompProperties_GiveHediff)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead || (Props.humanlikeOnly && !p.RaceProps.Humanlike)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = target.Pawn ?? parent.pawn;
            Hediff old = p.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
            if (old != null) p.health.RemoveHediff(old);
            p.health.AddHediff(Props.hediff);
            if (Props.stunTicks.max > 0) p.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, parent.pawn, true, true, false);
            if (p.Spawned) FleckMaker.ThrowDustPuffThick(p.DrawPos, p.Map, 1.5f, Props.hediff.defaultLabelColor);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, Compatibility.SourceOf(parent.pawn, parent.def)?.def);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Rewrite: It Never Happened ─────────────────────────

    public class CompProperties_RewriteUndo : CompProperties_AbilityEffect
    {
        public int windowTicks = 2500;
        public float strain = 0.15f;
        public CompProperties_RewriteUndo() => compClass = typeof(CompAbilityEffect_RewriteUndo);
    }

    /// <summary>Everything that went wrong for them in the last hour didn't happen: wounds, lost limbs, sickness, blood loss.</summary>
    public class CompAbilityEffect_RewriteUndo : CompAbilityEffect
    {
        public new CompProperties_RewriteUndo Props => (CompProperties_RewriteUndo)props;

        private List<Hediff> Recent(Pawn p) => p.health.hediffSet.hediffs
            .Where(h => h.def.isBad && h.Visible && !h.def.defName.StartsWith("RZ_")
                        && (h.ageTicks <= Props.windowTicks || h.def == HediffDefOf.BloodLoss))
            .ToList();

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead) return false;
            if (!Recent(p).Any(h => h.def != HediffDefOf.BloodLoss))
            {
                if (throwMessages) Messages.Message("RZ_NothingToRewrite".Translate(p.Named("PAWN")), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = target.Pawn;
            // Missing parts are removed outermost-last so a restored arm brings its hand back with it.
            foreach (Hediff h in Recent(p).OrderBy(h => h is Hediff_MissingPart ? 1 : 0))
                if (p.health.hediffSet.hediffs.Contains(h)) p.health.RemoveHediff(h);
            if (p.Spawned) VaingloryUtility.Shimmer(p.DrawPos, p.Map, 6);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, VaingloryUtility.Gene(parent.pawn));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null ? "RZ_RewriteCount".Translate(Recent(target.Pawn).Count).ToString() : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Rewrite: Never Was ─────────────────────────

    public class CompProperties_RewriteNeverWas : CompProperties_AbilityEffect
    {
        public float strain = 0.3f;
        public CompProperties_RewriteNeverWas() => compClass = typeof(CompAbilityEffect_RewriteNeverWas);
    }

    /// <summary>
    /// Someone helpless is removed from the world as though they had never existed: no body, no gear, no grief,
    /// and nobody remembers being related to them. Never works on the player's own people or on anyone a quest needs.
    /// </summary>
    public class CompAbilityEffect_RewriteNeverWas : CompAbilityEffect
    {
        public new CompProperties_RewriteNeverWas Props => (CompProperties_RewriteNeverWas)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead || p == parent.pawn) return false;
            string why = null;
            if (p.Faction == Faction.OfPlayerSilentFail || p.IsSlaveOfColony) why = "RZ_NeverWas_Own";
            else if (!p.Downed && !p.IsPrisonerOfColony) why = "RZ_NeverWas_Resists";
            else if (QuestUtility.IsReservedByQuestOrQuestBeingGenerated(p) || (p.Faction?.leader == p)) why = "RZ_NeverWas_Fated";
            if (why != null)
            {
                if (throwMessages) Messages.Message(why.Translate(p.Named("PAWN")), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = target.Pawn;
            string name = p.LabelShortCap;
            if (p.Spawned) VaingloryUtility.Shimmer(p.DrawPos, p.Map, 8);
            p.relations?.ClearAllRelations();
            if (p.Spawned) p.DeSpawn(DestroyMode.Vanish);
            Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Discard);
            Messages.Message("RZ_NeverWas".Translate(name), MessageTypeDefOf.NeutralEvent, false);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, VaingloryUtility.Gene(parent.pawn));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Rewrite: Memory ─────────────────────────

    public class CompProperties_RewriteMemory : CompProperties_AbilityEffect
    {
        public float strain = 0.1f;
        public float prisonerFactor = 0.5f;
        public CompProperties_RewriteMemory() => compClass = typeof(CompAbilityEffect_RewriteMemory);
    }

    /// <summary>Their bad memories were never made, and they have always thought fondly of the bearer. Captives give way.</summary>
    public class CompAbilityEffect_RewriteMemory : CompAbilityEffect
    {
        public new CompProperties_RewriteMemory Props => (CompProperties_RewriteMemory)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && target.Pawn.needs?.mood != null && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = target.Pawn;
            MemoryThoughtHandler mem = p.needs.mood.thoughts.memories;
            foreach (Thought_Memory m in mem.Memories.Where(m => m.MoodOffset() < 0f).ToList()) mem.RemoveMemory(m);
            mem.TryGainMemory(RZ_EnvyDefOf.RZ_RewrittenMemory, parent.pawn);
            if (p.IsPrisonerOfColony && p.guest != null)
            {
                p.guest.resistance *= Props.prisonerFactor;
                p.guest.will *= Props.prisonerFactor;
            }
            if (p.Spawned) VaingloryUtility.Shimmer(p.DrawPos, p.Map, 4);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, VaingloryUtility.Gene(parent.pawn));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }
}
