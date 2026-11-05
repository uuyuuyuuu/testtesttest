using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Melancholy. Only Hector was ever compatible with it; everyone since (Clind, Petra) has had to pay Od Lagna
    // to use Compression: something with the possibility to influence the world. Paid compensation becomes charges,
    // and each use of the Authority spends them. With nothing paid, it can still be forced, at the usual price of
    // an incompatible factor. Unlike other factors, Melancholy never rewrites its bearer's mind, and never becomes theirs.

    /// <summary>On an AbilityDef: how many Od Lagna charges one use spends (default 1).</summary>
    public class OdLagnaCost : DefModExtension
    {
        public int cost = 1;
    }

    public static class MelancholyUtility
    {
        public static readonly Color Slate = new Color(0.42f, 0.5f, 0.64f);

        public static GeneDef Gene(Pawn p) => GreedUtility.FactorGene(p, "RZ_Melancholy");

        public static int CostOf(AbilityDef def) => def?.GetModExtension<OdLagnaCost>()?.cost ?? 1;

        public static Command OfferCommand(Gene_WitchFactor g) => new Command_Action
        {
            defaultLabel = "RZ_OdLagna".Translate(g.odCharges),
            defaultDesc = "RZ_OdLagnaDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("ReZero/Abilities/OdLagna"),
            action = () => Find.WindowStack.Add(new FloatMenu(Offerings(g).ToList())),
        };

        private static IEnumerable<FloatMenuOption> Offerings(Gene_WitchFactor g)
        {
            Pawn p = g.pawn;
            if (p.story?.traits != null)
                foreach (Trait t in p.story.traits.allTraits.Where(t => t.sourceGene == null).ToList())
                    yield return Offer(g, "RZ_Offer_Trait".Translate(t.LabelCap), 8, () => p.story.traits.RemoveTrait(t));
            if (p.skills != null)
                foreach (SkillRecord s in p.skills.skills.Where(s => s.passion != Passion.None).ToList())
                    yield return Offer(g, "RZ_Offer_Passion".Translate(s.def.label), s.passion == Passion.Major ? 6 : 3, () => s.passion = Passion.None);
            if (p.relations != null)
                foreach (DirectPawnRelation r in p.relations.DirectRelations.Where(r => r.def == PawnRelationDefOf.Lover || r.def == PawnRelationDefOf.Fiance || r.def == PawnRelationDefOf.Spouse).ToList())
                    yield return Offer(g, "RZ_Offer_Future".Translate(r.otherPawn.LabelShort), 10, () => p.relations.RemoveDirectRelation(r));
            if (p.skills != null)
            {
                SkillRecord best = p.skills.skills.Where(s => !s.TotallyDisabled && s.Level >= 6).OrderByDescending(s => s.Level).FirstOrDefault();
                if (best != null)
                    yield return Offer(g, "RZ_Offer_Mastery".Translate(best.def.label), 4, () => { best.Level = Mathf.Max(0, best.Level - 5); best.xpSinceLastLevel = 0f; });
            }
            Hediff_Gate gate = ManaUtility.GateOf(p);
            if (gate != null && !gate.broken)
                yield return Offer(g, "RZ_Offer_Gate".Translate(), 12, () => gate.Break());
            HediffDef sterile = DefDatabase<HediffDef>.GetNamedSilentFail("Sterilized");
            if (sterile != null && p.ageTracker.CurLifeStage.reproductive && !p.health.hediffSet.HasHediff(sterile))
                yield return Offer(g, "RZ_Offer_Children".Translate(), 6, () => p.health.AddHediff(sterile));
        }

        private static FloatMenuOption Offer(Gene_WitchFactor g, string what, int charges, System.Action take) =>
            new FloatMenuOption("RZ_OfferOption".Translate(what, charges), () =>
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_OfferConfirm".Translate(g.pawn.Named("PAWN"), what, charges), () =>
                {
                    take();
                    g.odCharges += charges;
                    if (g.pawn.Spawned) FleckMaker.ThrowDustPuffThick(g.pawn.DrawPos, g.pawn.Map, 2f, Slate);
                    Messages.Message("RZ_Offered".Translate(g.pawn.Named("PAWN"), what, g.odCharges), g.pawn, MessageTypeDefOf.NeutralEvent, false);
                }, destructive: true)));
    }

    // ───────────────────────── Compress: Crush ─────────────────────────

    public class CompProperties_CompressCrush : CompProperties_AbilityEffect
    {
        public float nearDamage = 30f;
        public float farDamage = 8f;
        public int hits = 2;
        public int stunTicks = 60;
        public float strain = 0.08f;
        public CompProperties_CompressCrush() => compClass = typeof(CompAbilityEffect_CompressCrush);
    }

    /// <summary>Space around the target folds in on itself. Like Hector's field, it's far worse up close.</summary>
    public class CompAbilityEffect_CompressCrush : CompAbilityEffect
    {
        public new CompProperties_CompressCrush Props => (CompProperties_CompressCrush)props;

        private float DamageAt(LocalTargetInfo t)
        {
            float range = Mathf.Max(1f, parent.verb.verbProps.range);
            float d = parent.pawn.Position.DistanceTo(t.Cell);
            return Mathf.Lerp(Props.nearDamage, Props.farDamage, Mathf.Clamp01((d - 1f) / range));
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn;
            float total = DamageAt(target);
            if (v.Spawned) SlothUtility.ShowCrush(v.Map, v.Position, 1.1f);
            v.stances?.stunner?.StunFor(Props.stunTicks, parent.pawn, true, true, false);
            for (int i = 0; i < Props.hits && !v.Dead; i++)
                v.TakeDamage(new DamageInfo(RZ_EnvyDefOf.RZ_Compression, total / Props.hits, 1f, -1f, parent.pawn));
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, MelancholyUtility.Gene(parent.pawn));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.IsValid ? "RZ_CompressDamage".Translate(DamageAt(target).ToString("0")).ToString() : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Compress: Distance ─────────────────────────

    public class CompProperties_CompressDistance : CompProperties_AbilityEffect
    {
        public float strain = 0.05f;
        public CompProperties_CompressDistance() => compClass = typeof(CompAbilityEffect_CompressDistance);
    }

    /// <summary>The space between here and there is folded away; the bearer is simply there.</summary>
    public class CompAbilityEffect_CompressDistance : CompAbilityEffect
    {
        public new CompProperties_CompressDistance Props => (CompProperties_CompressDistance)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Map map = parent.pawn.Map;
            if (map == null || !target.Cell.IsValid || !target.Cell.InBounds(map) || !target.Cell.Standable(map) || target.Cell.Fogged(map))
            {
                if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Map map = p.Map;
            SlothUtility.ShowCrush(map, p.Position, 0.8f);
            p.Position = target.Cell;
            p.Notify_Teleported(true, true);
            SlothUtility.ShowCrush(map, p.Position, 0.8f);
            WitchFactorUtility.AddStrain(p, Props.strain, MelancholyUtility.Gene(p));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Hector's field ─────────────────────────

    /// <summary>A crushing field centered on the bearer: anything hostile nearby is pressed flat, hardest right beside them.</summary>
    public class Hediff_MelancholyField : HediffWithComps
    {
        private const float Radius = 4.9f;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(30, delta)) return;
            Map map = pawn.Map;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(pawn.Position, map, Radius, true).OfType<Pawn>().ToList())
            {
                if (p == pawn || p.Dead || !p.HostileTo(pawn)) continue;
                float closeness = 1f - Mathf.Clamp01(p.Position.DistanceTo(pawn.Position) / Radius);
                p.TakeDamage(new DamageInfo(RZ_EnvyDefOf.RZ_Compression, 2f + 7f * closeness, 1f, -1f, pawn));
            }
            if (pawn.IsHashIntervalTick(120, delta)) SlothUtility.ShowCrush(map, pawn.Position, Radius * 0.6f);
        }
    }
}
