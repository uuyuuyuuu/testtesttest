using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Arc 4: the Bowel Hunter comes to the mansion. Elsa Granhiert, hired to get in the way of a Royal Selection candidate,
    // with Meili Portroute and her witchbeasts. Elsa was given a stock of lives: wounds that would kill anyone close up
    // and she gets back up, until the stock runs out.

    [DefOf]
    public static class RZ_Arc4DefOf
    {
        public static HediffDef RZ_HunterLives;
        static RZ_Arc4DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Arc4DefOf));
    }

    public class Hediff_HunterLives : HediffWithComps
    {
        public int lives = 4;
        public bool pending;
        public override string LabelInBrackets => "RZ_LivesLeft".Translate(lives);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lives, "lives", 4);
        }
    }

    public static class Arc4
    {
        /// <summary>A death Elsa still has a life to spend on: refused, and a tick later she's whole enough to keep going.</summary>
        public static bool TryRegenerate(Pawn p)
        {
            if (RZ_Arc4DefOf.RZ_HunterLives == null) return false;
            var h = p.health.hediffSet.GetFirstHediff<Hediff_HunterLives>();
            if (h == null) return false;
            if (h.pending) return true;
            if (h.lives <= 0) return false;
            h.lives--;
            h.pending = true;
            Pawn e = p;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                h.pending = false;
                if (e.Dead || e.Destroyed) return;
                SoulMarriage.Revive(e);
                if (e.health.ShouldBeDead()) { e.Kill(null); return; }
                e.stances?.CancelBusyStanceSoft();
                if (e.Spawned)
                {
                    MoteMaker.ThrowText(e.DrawPos, e.Map, "RZ_HunterRises".Translate(h.lives), new Color(0.75f, 0.15f, 0.2f), 3f);
                    if (FxManager.On) FxManager.Add(e.Map, new FxBurst { at = e.DrawPos, col = new Color(0.55f, 0.05f, 0.1f), radius = 1f, sparks = 10 });
                }
            });
            return true;
        }
    }

    /// <summary>The Bowel Hunter, and the Witchbeast Tamer with her pets.</summary>
    public class IncidentWorker_BowelHunter : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            parms.target is Map && Find.FactionManager.RandomEnemyFaction(false, false, true) is Faction f && f.def.humanlikeFaction;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Find.FactionManager.AllFactionsVisible.Where(x => x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction && !x.def.hidden && x != WitchCultDefs.Get()).RandomElementWithFallback()
                        ?? Find.FactionManager.RandomEnemyFaction(false, false, true);
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile, false, null)) return false;
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Slasher") ?? PawnKindDefOf.Pirate;
            Pawn elsa = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, fixedGender: Gender.Female,
                fixedBiologicalAge: 24f, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
            elsa.Name = new NameTriple("Elsa", "Elsa", "Granhiert");
            if (elsa.story != null) elsa.story.HairColor = new Color(0.08f, 0.07f, 0.09f);
            SkillRecord melee = elsa.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null) melee.Level = Mathf.Max(melee.Level, 17);
            ThingDef blade = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Kukri");
            if (blade != null && elsa.equipment != null)
            {
                elsa.equipment.DestroyAllEquipment();
                elsa.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(blade, GenStuff.DefaultStuffFor(blade)));
            }
            ThingDef cloak = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_WardedCloak");
            if (cloak != null && elsa.apparel != null) elsa.apparel.Wear((Apparel)ThingMaker.MakeThing(cloak, GenStuff.DefaultStuffFor(cloak)), false);
            TraitDef nose = DefDatabase<TraitDef>.GetNamedSilentFail("RZ_KeenNose");
            if (nose != null && elsa.story?.traits != null && !elsa.story.traits.HasTrait(nose)) elsa.story.traits.GainTrait(new Trait(nose));
            var lives = (Hediff_HunterLives)HediffMaker.MakeHediff(RZ_Arc4DefOf.RZ_HunterLives, elsa);
            lives.lives = Mathf.Clamp(Mathf.RoundToInt(parms.points / 600f), 2, 5);
            elsa.health.AddHediff(lives);
            GenSpawn.Spawn(elsa, entry, map);
            var raiders = new List<Pawn> { elsa };

            // Meili Portroute and her pets.
            var beasts = new List<Pawn>();
            string[] pets = { "RZ_Guiltylowe", "RZ_Wolgarm", "RZ_Wolgarm", "RZ_BlackWingedMouse", "RZ_BlackWingedMouse", "RZ_BlackWingedMouse" };
            int count = Mathf.Clamp(Mathf.RoundToInt(parms.points / 350f), 2, pets.Length);
            foreach (string n in pets.Take(count))
            {
                PawnKindDef k = DefDatabase<PawnKindDef>.GetNamedSilentFail(n);
                if (k == null) continue;
                Pawn b = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, null));
                GenSpawn.Spawn(b, CellFinder.RandomClosewalkCellNear(entry, map, 6), map);
                b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                beasts.Add(b);
            }
            if (ModsConfig.BiotechActive)
            {
                try
                {
                    Pawn meili = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, fixedGender: Gender.Female,
                        fixedBiologicalAge: 12f, forceGenerateNewPawn: true, allowDowned: true, forcedXenotype: XenotypeDefOf.Baseliner));
                    meili.Name = new NameTriple("Meili", "Meili", "Portroute");
                    if (meili.story != null) meili.story.HairColor = new Color(0.2f, 0.25f, 0.55f);
                    TraitDef dp = DefDatabase<TraitDef>.GetNamedSilentFail("RZ_DP_DemonManipulation");
                    if (dp != null && meili.story?.traits != null && !meili.story.traits.HasTrait(dp)) meili.story.traits.GainTrait(new Trait(dp));
                    GenSpawn.Spawn(meili, CellFinder.RandomClosewalkCellNear(entry, map, 4), map);
                    raiders.Add(meili);
                }
                catch { }
            }
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, true, false, false, false, false), map, raiders);
            Find.LetterStack.ReceiveLetter("RZ_BowelHunterLabel".Translate(), "RZ_BowelHunter".Translate(elsa.Named("ELSA"), lives.lives, beasts.Count),
                LetterDefOf.ThreatBig, new LookTargets(raiders.Concat(beasts)));
            return true;
        }
    }
}
