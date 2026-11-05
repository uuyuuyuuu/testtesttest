using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Invisible Providence would rather catch than strike. One hand, but a gentle one: it can still a frenzied animal
    // the way Subaru once calmed Julius's land dragon, coax a wild one into trusting it, and carry the fallen (or
    // anything light) to the bearer's side, through walls.

    [DefOf]
    public static class RZ_ProvidenceDefOf
    {
        public static HediffDef RZ_Soothed;
        static RZ_ProvidenceDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ProvidenceDefOf));
    }

    public static class ProvidenceUtility
    {
        public static bool Soothed(Pawn a) => a?.health?.hediffSet?.HasHediff(RZ_ProvidenceDefOf.RZ_Soothed) == true;

        public static void Soothe(Pawn a)
        {
            Hediff old = a.health.hediffSet.GetFirstHediffOfDef(RZ_ProvidenceDefOf.RZ_Soothed);
            if (old != null) a.health.RemoveHediff(old);
            a.health.AddHediff(RZ_ProvidenceDefOf.RZ_Soothed);
        }

        public static float Wildness(Pawn a)
        {
            StatDef w = DefDatabase<StatDef>.GetNamedSilentFail("Wildness");
            return w != null ? a.GetStatValue(w) : 0.5f;
        }

        public static bool Reject(string why, bool throwMessages)
        {
            if (throwMessages) Messages.Message(why, MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }

    // ───────────────────────── Soothe Beast ─────────────────────────

    public class CompProperties_SootheBeast : CompProperties_AbilityEffect
    {
        public float maxBodySize = 2.2f;
        public int failStunTicks = 240;
        public float strain = 0.05f;
        public CompProperties_SootheBeast() => compClass = typeof(CompAbilityEffect_SootheBeast);
    }

    /// <summary>
    /// The hand rests on a frenzied animal until it stills: manhunters and berserk beasts up to about a bear's size
    /// come out of it. Anything bigger only hesitates. Witchbeasts are made of mana and malice; there's nothing to calm.
    /// </summary>
    public class CompAbilityEffect_SootheBeast : CompAbilityEffect
    {
        public new CompProperties_SootheBeast Props => (CompProperties_SootheBeast)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn a = target.Pawn;
            if (a == null || a.Dead || !a.RaceProps.Animal) return ProvidenceUtility.Reject("RZ_NeedsAnimal".Translate(), throwMessages);
            if (Witchbeasts.IsBeast(a)) return ProvidenceUtility.Reject("RZ_SootheWitchbeast".Translate(), throwMessages);
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn a = target.Pawn, c = parent.pawn;
            float t = SlothUtility.ShowHand(c, a, a.DrawPos, 0, 1, 0.9f, 1.3f, gentle: true);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t + 0.6f), () =>
            {
                if (a.Dead || !a.Spawned) return;
                if (a.BodySize > Props.maxBodySize)
                {
                    a.stances?.stunner?.StunFor(Props.failStunTicks, c, false, false, false);
                    Messages.Message("RZ_SootheTooBig".Translate(a.Named("ANIMAL")), a, MessageTypeDefOf.NeutralEvent, false);
                    return;
                }
                bool wasWild = a.InMentalState;
                if (a.InMentalState) a.MentalState.RecoverFromState();
                a.jobs?.StopAll();
                ProvidenceUtility.Soothe(a);
                MoteMaker.ThrowText(a.DrawPos, a.Map, "RZ_Soothed".Translate(), new Color(0.8f, 0.7f, 1f), 2.5f);
                if (wasWild) Messages.Message("RZ_SootheCalmed".Translate(c.Named("PAWN"), a.Named("ANIMAL")), a, MessageTypeDefOf.PositiveEvent, false);
            });
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null && target.Pawn.RaceProps.Animal && target.Pawn.BodySize > Props.maxBodySize ? "RZ_SootheTooBigShort".Translate() : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Gentle Taming ─────────────────────────

    public class CompProperties_GentleTaming : CompProperties_AbilityEffect
    {
        public float soothedBonus = 0.25f;
        public float strain = 0.06f;
        public CompProperties_GentleTaming() => compClass = typeof(CompAbilityEffect_GentleTaming);
    }

    /// <summary>
    /// An unseen hand that holds still long enough for a wild animal to lean into it. A taming attempt from range that
    /// never ends in a revenge attack; a soothed animal takes to it far more easily.
    /// </summary>
    public class CompAbilityEffect_GentleTaming : CompAbilityEffect
    {
        public new CompProperties_GentleTaming Props => (CompProperties_GentleTaming)props;

        public float Chance(Pawn a)
        {
            float skill = parent.pawn.GetStatValue(StatDefOf.TameAnimalChance);
            float c = skill * 1.5f * (1.1f - ProvidenceUtility.Wildness(a)) + (ProvidenceUtility.Soothed(a) ? Props.soothedBonus : 0f);
            return Mathf.Clamp(c, 0.05f, 0.92f);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn a = target.Pawn;
            if (a == null || a.Dead || !a.RaceProps.Animal) return ProvidenceUtility.Reject("RZ_NeedsAnimal".Translate(), throwMessages);
            if (a.Faction != null) return ProvidenceUtility.Reject("RZ_TameNotWild".Translate(), throwMessages);
            if (a.InMentalState) return ProvidenceUtility.Reject("RZ_TameFrenzied".Translate(), throwMessages);
            if (Witchbeasts.IsBeast(a) || !TameUtility.CanTame(a)) return ProvidenceUtility.Reject("RZ_TameCannot".Translate(), throwMessages);
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn a = target.Pawn, c = parent.pawn;
            float chance = Chance(a);
            float t = SlothUtility.ShowHand(c, a, a.DrawPos, 0, 1, 0.9f, 1.6f, gentle: true);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t + 0.8f), () =>
            {
                if (a.Dead || !a.Spawned || a.Faction != null || c.Dead) return;
                if (Rand.Chance(chance))
                {
                    InteractionWorker_RecruitAttempt.DoRecruit(c, a, true);
                }
                else
                {
                    ProvidenceUtility.Soothe(a);
                    MoteMaker.ThrowText(a.DrawPos, a.Map, "RZ_TameNotYet".Translate(), new Color(0.8f, 0.7f, 1f), 2.5f);
                }
            });
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null && target.Pawn.RaceProps.Animal ? "RZ_TameChance".Translate(Chance(target.Pawn).ToStringPercent()) : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Fetch ─────────────────────────

    public class CompProperties_ProvidenceFetch : CompProperties_AbilityEffect
    {
        public float maxMass = 60f;
        public float strain = 0.05f;
        public CompProperties_ProvidenceFetch() => compClass = typeof(CompAbilityEffect_ProvidenceFetch);
    }

    /// <summary>
    /// The hand picks up someone who's fallen (or a friend who needs to be elsewhere, or anything light enough) and
    /// carries it to the bearer's side, through walls. Standing enemies are too much for one gentle hand.
    /// </summary>
    public class CompAbilityEffect_ProvidenceFetch : CompAbilityEffect
    {
        public new CompProperties_ProvidenceFetch Props => (CompProperties_ProvidenceFetch)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Thing t = target.Thing;
            Pawn c = parent.pawn;
            if (t == null || t == c || !t.Spawned) return ProvidenceUtility.Reject("RZ_FetchWhat".Translate(), throwMessages);
            if (t is Pawn p)
            {
                if (p.Dead) return ProvidenceUtility.Reject("RZ_FetchWhat".Translate(), throwMessages);
                if (!p.Downed && p.HostileTo(c)) return ProvidenceUtility.Reject("RZ_FetchStanding".Translate(), throwMessages);
            }
            else if (t.def.category != ThingCategory.Item || t.GetStatValue(StatDefOf.Mass) * t.stackCount > Props.maxMass)
                return ProvidenceUtility.Reject("RZ_FetchTooHeavy".Translate(Props.maxMass.ToString("0")), throwMessages);
            if (!Spot(t).IsValid) return ProvidenceUtility.Reject("RZ_FetchNoRoom".Translate(), throwMessages);
            return base.Valid(target, throwMessages);
        }

        /// <summary>A free cell beside the bearer, on the side the thing is coming from.</summary>
        private IntVec3 Spot(Thing t)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return IntVec3.Invalid;
            return GenAdj.CellsAdjacent8Way(c)
                .Where(x => x.InBounds(map) && x.Standable(map) && (!(t is Pawn) || x.GetFirstPawn(map) == null))
                .OrderBy(x => x.DistanceToSquared(t.Position))
                .FirstOrFallback(IntVec3.Invalid);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Thing t = target.Thing;
            Pawn c = parent.pawn;
            Map map = c.Map;
            float reach = SlothUtility.ShowHand(c, t, t.DrawPos, 0, 1, 0.9f, 0.9f, gentle: true);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(reach + 0.15f), () =>
            {
                if (t.Destroyed || !t.Spawned || t.Map != map || c.Map != map) return;
                IntVec3 to = Spot(t);
                if (!to.IsValid) return;
                if (t is Pawn p)
                {
                    p.Position = to;
                    p.Notify_Teleported(true, false);   // slides over rather than popping
                }
                else
                {
                    t.DeSpawn();
                    GenPlace.TryPlaceThing(t, to, map, ThingPlaceMode.Near);
                }
                if (FxManager.On) FxManager.Add(map, new FxInkBurst { at = to.ToVector3Shifted(), size = 0.6f, style = HandStyle.Gentle });
            });
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }
}
