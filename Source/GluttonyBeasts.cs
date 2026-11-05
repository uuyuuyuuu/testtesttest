using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Daphne, the Witch of Gluttony, made the witchbeasts, and her sin still holds sway over them. Lye kept the White
    // Whale as a pet; Roy made the Black Serpent obey. A Gluttony bearer is hard for witchbeasts to attack, can take
    // command of them, and gets something extra out of eating one.

    [DefOf]
    public static class RZ_GlutBeastDefOf
    {
        public static HediffDef RZ_GluttonyCommanded;
        public static HediffDef RZ_WitchbeastDevoured;
        static RZ_GlutBeastDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_GlutBeastDefOf));
    }

    public static class GluttonyBeasts
    {
        public static bool IsGlutton(Pawn p) => WitchFactorUtility.FactorsOf(p).Any(f => f.Sin?.defName == "RZ_Gluttony");

        public static bool IsGreat(Pawn b) =>
            b.kindDef == RZ_BeastDefOf.RZ_WhiteWhale || b.kindDef == RZ_BeastDefOf.RZ_WhiteWhaleClone || b.kindDef == RZ_BeastDefOf.RZ_BlackSerpent || b.kindDef == RZ_BeastDefOf.RZ_GreatRabbit;

        /// <summary>A witchbeast attacking a Gluttony bearer often can't go through with it. Returns true when the hit is cancelled.</summary>
        public static bool Falter(Pawn victim, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn beast) || !Witchbeasts.IsBeast(beast) || beast.Faction == victim.Faction || !(IsGlutton(victim) || Pandora.Is(victim))) return false;
            if (!Rand.Chance(IsGreat(beast) ? 0.15f : 0.4f)) return false;
            if (victim.Spawned) MoteMaker.ThrowText(beast.DrawPos, beast.Map, "RZ_BeastFalters".Translate(), new Color(0.75f, 0.3f, 0.35f), 1.8f);
            return true;
        }

        /// <summary>Eating a witchbeast (Bizarre Feast): the bigger it was, the more of its strength it leaves behind.</summary>
        public static void Devoured(Pawn eater, Pawn beast)
        {
            Hediff h = eater.health.hediffSet.GetFirstHediffOfDef(RZ_GlutBeastDefOf.RZ_WitchbeastDevoured);
            if (h != null) eater.health.RemoveHediff(h);
            h = eater.health.AddHediff(RZ_GlutBeastDefOf.RZ_WitchbeastDevoured);
            h.Severity = Mathf.Clamp(beast.BodySize / 8f, 0.1f, 1f);
            Need_Mana mana = ManaUtility.GateOf(eater)?.Need;
            if (mana != null) mana.CurLevel += beast.BodySize * 0.1f;   // witchbeasts are made of mana
            // A Guiltylowe's way of hunting lingers for a while.
            if (beast.kindDef == RZ_LesserBeastDefOf.RZ_Guiltylowe) eater.health.AddHediff(RZ_DPDefOf.RZ_DP_Concealed);
        }
    }

    public class CompProperties_CommandBeast : CompProperties_AbilityEffect
    {
        public int maxLesser = 3;
        public float strain = 0.2f;
        public CompProperties_CommandBeast() => compClass = typeof(CompAbilityEffect_CommandBeast);
    }

    /// <summary>
    /// Take command of a witchbeast. Lesser ones obey outright (up to three). The White Whale and the Black Serpent obey
    /// only once they've been worn down below half health, and only one at a time. The Great Rabbit is too hungry to listen.
    /// </summary>
    public class CompAbilityEffect_CommandBeast : CompAbilityEffect
    {
        public new CompProperties_CommandBeast Props => (CompProperties_CommandBeast)props;

        private System.Collections.Generic.List<Pawn> Commanded => PawnCache.MapsAndCaravans
            .Where(p => p.health?.hediffSet?.GetFirstHediff<Hediff_DemonControlled>() is Hediff_DemonControlled h && h.master == parent.pawn && h.def == RZ_GlutBeastDefOf.RZ_GluttonyCommanded).ToList();

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn b = target.Pawn;
            string why = null;
            var cmd = Commanded;
            if (b == null || b.Dead || !Witchbeasts.IsBeast(b) || ShaulaUtility.IsShaula(b)) why = "RZ_Command_NotBeast";
            else if (b.Faction == parent.pawn.Faction) why = "RZ_Demon_Already";
            else if (b.kindDef == RZ_BeastDefOf.RZ_GreatRabbit || b.kindDef == RZ_BeastDefOf.RZ_WhiteWhaleClone) why = "RZ_Command_Rabbit";
            else if (GluttonyBeasts.IsGreat(b) && Witchbeasts.Health(b) > 0.5f) why = "RZ_Command_GreatStrong";
            else if (GluttonyBeasts.IsGreat(b) && cmd.Any(GluttonyBeasts.IsGreat)) why = "RZ_Command_OneGreat";
            else if (!GluttonyBeasts.IsGreat(b) && cmd.Count(p => !GluttonyBeasts.IsGreat(p)) >= Props.maxLesser) why = "RZ_Demon_Full";
            if (why != null)
            {
                if (throwMessages) Messages.Message(why.Translate(Props.maxLesser), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn b = target.Pawn;
            b.MentalState?.RecoverFromState();
            b.SetFaction(parent.pawn.Faction);
            var h = (Hediff_DemonControlled)HediffMaker.MakeHediff(RZ_GlutBeastDefOf.RZ_GluttonyCommanded, b);
            h.master = parent.pawn;
            b.health.AddHediff(h);
            if (b.Spawned) FleckMaker.ThrowDustPuffThick(b.DrawPos, b.Map, 2f, new Color(0.5f, 0.1f, 0.12f));
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GluttonyUtility.GluttonyGene(parent.pawn)?.def);
            Messages.Message("RZ_BeastCommanded".Translate(parent.pawn.Named("PAWN"), b.LabelShortCap), b, MessageTypeDefOf.PositiveEvent);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }
}
