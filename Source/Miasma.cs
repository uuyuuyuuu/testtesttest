using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Miasma: mana gone bad. Magical miasma stones leak it; Satella's shadow is made of it. Breathe enough and the mind
    // goes (nightmares, then madness, then despair and self-harm); plants wither near the stones; an animal that soaks in
    // it, or swallows a stone, may die, or may become a witchbeast. Witch Factor bearers and cultists are hardened to it,
    // and someone the Witch keeps sending back (a Sage candidate, like Subaru) feels nothing.

    [DefOf]
    public static class RZ_MiasmaDefOf
    {
        public static HediffDef RZ_MiasmaSickness;
        public static ThingDef RZ_MiasmaStone;
        static RZ_MiasmaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_MiasmaDefOf));
    }

    public static class MiasmaUtility
    {
        /// <summary>How much of a dose reaches this pawn (0 = immune).</summary>
        public static float Susceptibility(Pawn p)
        {
            if (p?.health?.hediffSet == null || p.Dead || !p.RaceProps.IsFlesh) return 0f;
            if (RBDComponent.IsHolder(p)) return 0f;
            if (Witchbeasts.IsBeast(p)) return 0f;
            if (SideStories.Has(p, RZ_SideDefOf.RZ_T_MiasmaResistant)) return 0.1f;
            if (WitchFactorUtility.FactorsOf(p).Any() || (RZ_CultDefOf.RZ_CultFervour != null && p.health.hediffSet.HasHediff(RZ_CultDefOf.RZ_CultFervour)))
                return 0.25f;
            return 1f;
        }

        public static void Expose(Pawn p, float dose)
        {
            if (!RZMod.Settings.miasma || dose <= 0f) return;
            float s = Susceptibility(p);
            if (s <= 0f) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_MiasmaDefOf.RZ_MiasmaSickness);
            if (h == null) { h = HediffMaker.MakeHediff(RZ_MiasmaDefOf.RZ_MiasmaSickness, p); h.Severity = 0.001f; p.health.AddHediff(h); }
            h.Severity += dose * s * RZMod.Settings.miasmaStrength;
        }

        /// <summary>
        /// The theory that an animal which takes in enough miasma becomes a witchbeast. Sometimes it's right; the rest
        /// of the time the animal simply dies.
        /// </summary>
        public static void Corrupt(Pawn animal, Pawn by)
        {
            if (animal == null || animal.Dead || !animal.Spawned || Witchbeasts.IsBeast(animal)) return;
            Map map = animal.Map;
            IntVec3 at = animal.Position;
            if (!RZMod.Settings.miasmaWitchbeasts || !Rand.Chance(0.55f))
            {
                animal.Kill(null);
                Messages.Message("RZ_MiasmaKilled".Translate(animal.LabelShort), new TargetInfo(at, map), MessageTypeDefOf.NeutralEvent);
                return;
            }
            float size = animal.BodySize;
            string kind = size < 0.4f ? "RZ_BlackWingedMouse" : size < 1.6f ? "RZ_Wolgarm" : size < 3.6f ? "RZ_Guiltylowe" : "RZ_Orthrus";
            PawnKindDef k = DefDatabase<PawnKindDef>.GetNamedSilentFail(kind);
            if (k == null) { animal.Kill(null); return; }
            string was = animal.LabelShort;
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = animal.DrawPos, col = new Color(0.3f, 0.05f, 0.4f), radius = 1.2f, smoke = new Color(0.05f, 0.02f, 0.08f, 0.8f) });
            animal.Destroy(DestroyMode.Vanish);
            Pawn beast = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, null));
            GenSpawn.Spawn(beast, at, map);
            beast.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            Find.LetterStack.ReceiveLetter("RZ_MiasmaBeastLabel".Translate(), "RZ_MiasmaBeastText".Translate(was, beast.LabelShort), LetterDefOf.ThreatSmall, beast);
        }
    }

    /// <summary>Miasma in the body. It drains away once the source is gone.</summary>
    public class Hediff_MiasmaSickness : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead || !pawn.Spawned) return;
            if (pawn.RaceProps.Humanlike)
            {
                // Despair: they turn on themselves.
                if (Severity >= 0.8f && Rand.Chance(0.12f))
                {
                    BodyPartRecord part = pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside).RandomElementWithFallback();
                    pawn.TakeDamage(new DamageInfo(DamageDefOf.Scratch, Rand.Range(2f, 5f), 0f, -1f, pawn, part));
                    if (PawnUtility.ShouldSendNotificationAbout(pawn))
                        Messages.Message("RZ_MiasmaSelfHarm".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent, false);
                }
            }
            else if (pawn.RaceProps.Animal)
            {
                if (Severity >= 0.6f && !pawn.InMentalState && Rand.Chance(0.2f))
                    pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, "RZ_MiasmaReason".Translate(), true);
                if (Severity >= 0.95f && Rand.Chance(1f / 24f)) MiasmaUtility.Corrupt(pawn, null);
            }
        }
    }

    public class CompProperties_MiasmaEmitter : CompProperties
    {
        public float radius = 3.9f;
        public float dose = 0.006f;   // per 250 ticks, at the source
        public CompProperties_MiasmaEmitter() => compClass = typeof(CompMiasmaEmitter);
    }

    /// <summary>A magical miasma stone, leaking. Anyone near breathes it; plants near it wither; carrying one is worse.</summary>
    public class CompMiasmaEmitter : ThingComp
    {
        public CompProperties_MiasmaEmitter Props => (CompProperties_MiasmaEmitter)props;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!RZMod.Settings.miasma) return;
            float strength = Mathf.Sqrt(parent.stackCount);
            if (parent.ParentHolder is Pawn_InventoryTracker inv && inv.pawn != null && !inv.pawn.Dead)
            {
                MiasmaUtility.Expose(inv.pawn, Props.dose * 0.8f * strength);
                return;
            }
            if (!parent.Spawned) return;
            Map map = parent.Map;
            float r = Props.radius * Mathf.Min(2f, 0.8f + 0.2f * strength);
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(parent.Position, map, r, true))
            {
                if (t is Pawn p) MiasmaUtility.Expose(p, Props.dose * strength * (1f - 0.6f * p.Position.DistanceTo(parent.Position) / r));
            }
            // A plant near it withers a little.
            IntVec3 c = parent.Position + GenRadial.RadialPattern[Rand.Range(1, GenRadial.NumCellsInRadius(r))];
            if (c.InBounds(map) && c.GetPlant(map) is Plant plant && !plant.Destroyed)
                plant.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, 12f));
            if (FxManager.On && Rand.Chance(0.5f) && map == Find.CurrentMap)
                FleckMaker.ThrowDustPuffThick(parent.DrawPos, map, 0.9f, new Color(0.08f, 0.04f, 0.1f, 0.6f));
        }
    }

    public class CompTargetable_MiasmaFeed : CompTargetable_SinglePawn
    {
        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
        {
            Pawn a = target.Pawn;
            if (a == null || !a.RaceProps.Animal || Witchbeasts.IsBeast(a)) return false;
            // Someone has to hold it still: it must be down, tame, or soothed.
            if (!(a.Downed || a.Faction == Faction.OfPlayerSilentFail || ProvidenceUtility.Soothed(a)))
            {
                if (showMessages) Messages.Message("RZ_MiasmaFeedHold".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.ValidateTarget(target, showMessages);
        }
    }

    /// <summary>Force a miasma stone down an animal's throat, and find out whether the theory is true.</summary>
    public class CompTargetEffect_MiasmaFeed : CompTargetEffect
    {
        public override void DoEffectOn(Pawn user, Thing target)
        {
            if (target is Pawn a) MiasmaUtility.Corrupt(a, user);
        }
    }
}
