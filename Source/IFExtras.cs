using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // From the remaining IF routes:
    //  - Sasageru: the "Mad Prince" Vague Adgard, a Spirit-Human with the Divine Protection of Usurpation, other people's
    //    protections, and the twin Cursed Sword Aion; he hates spirits more than anything.
    //  - Azamuku: Madelyn's dragon bone flute, which calls one of her flying dragons down to whoever blows it.
    //  - Otto's route: tartar sauce (see Defs).

    [DefOf]
    public static class RZ_IFExtraDefOf
    {
        public static HediffDef RZ_SpiritHumanBody;
        public static ThingDef RZ_CursedSwordAion;
        static RZ_IFExtraDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_IFExtraDefOf));
    }

    public static class IFExtras
    {
        /// <summary>The Cursed Sword Aion cuts spirits: every hit on a spirit contractor severs one contract, and hurts them more.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (RZ_IFExtraDefOf.RZ_CursedSwordAion == null || dinfo.Weapon != RZ_IFExtraDefOf.RZ_CursedSwordAion) return;
            Hediff_Gate g = ManaUtility.GateOf(victim);
            if (g == null || g.spirits.Count == 0) return;
            dinfo.SetAmount(dinfo.Amount * 1.5f);
            if (!Rand.Chance(0.35f)) return;
            ManaElement e = g.spirits.RandomElement();
            g.spirits.Remove(e);
            g.fullSpirits.Remove(e);
            g.RefreshSpells(false);
            QuasiSpiritRenderer.Dirty();
            if (victim.Spawned)
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_AionSevered".Translate(ManaUtility.Label(e)), new Color(0.75f, 0.85f, 1f), 3f);
        }
    }

    public class IncidentWorker_MadPrince : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => parms.target is Map;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Find.FactionManager.AllFactionsVisible.Where(x => x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction && !x.def.hidden).RandomElementWithFallback()
                        ?? Find.FactionManager.RandomEnemyFaction(false, false, true);
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile, false, null)) return false;
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Elite") ?? PawnKindDefOf.Pirate;
            Pawn v = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, fixedGender: Gender.Male,
                fixedBiologicalAge: 28f, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
            v.Name = new NameTriple("Vague", "Vague", "Adgard");
            SideStories.Trait(v, RZ_Persona2DefOf.RZ_P_SixSeconds);
            SkillRecord melee = v.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null) melee.Level = 20;
            if (RZ_IFExtraDefOf.RZ_CursedSwordAion != null && v.equipment != null)
            {
                v.equipment.DestroyAllEquipment();
                v.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(RZ_IFExtraDefOf.RZ_CursedSwordAion));
            }
            // Protections taken from other people, and his own.
            foreach (string dp in new[] { "RZ_DP_Usurpation", "RZ_DP_Adaptability", "RZ_DP_Isolation", "RZ_DP_Repetition", "RZ_DP_Indomitability" })
            {
                TraitDef t = DefDatabase<TraitDef>.GetNamedSilentFail(dp);
                if (t != null && v.story?.traits != null && !v.story.traits.HasTrait(t)) v.story.traits.GainTrait(new Trait(t));
            }
            if (RZMod.Settings.mana && ManaUtility.Eligible(v)) ManaUtility.MakeCaster(v, 3);
            var body = (Hediff_HunterLives)HediffMaker.MakeHediff(RZ_IFExtraDefOf.RZ_SpiritHumanBody, v);
            body.lives = Mathf.Clamp(Mathf.RoundToInt(parms.points / 800f), 2, 6);
            v.health.AddHediff(body);
            GenSpawn.Spawn(v, entry, map);
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, false, false, false, false, false), map, new[] { v });
            Find.LetterStack.ReceiveLetter("RZ_MadPrinceLabel".Translate(), "RZ_MadPrince".Translate(v.Named("PRINCE"), body.lives), LetterDefOf.ThreatBig, v);
            return true;
        }
    }

    /// <summary>Madelyn's dragon bone flute: blow it, and one of her flying dragons comes down to you, and stays yours.</summary>
    public class CompUseEffect_BoneFlute : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            PawnKindDef k = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_FlyingDragonBound") ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_FlyingDragon");
            if (k == null || usedBy.Map == null) return;
            Pawn d = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, Faction.OfPlayer));
            IntVec3 at = CellFinder.RandomClosewalkCellNear(usedBy.Position, usedBy.Map, 5);
            GenSpawn.Spawn(d, at, usedBy.Map);
            if (d.Faction != Faction.OfPlayer) d.SetFaction(Faction.OfPlayer);
            usedBy.relations?.AddDirectRelation(PawnRelationDefOf.Bond, d);
            if (d.training != null)
                foreach (TrainableDef t in DefDatabase<TrainableDef>.AllDefsListForReading)
                    if (d.training.CanAssignToTrain(t).Accepted) d.training.Train(t, usedBy, true);
            FleckMaker.ThrowDustPuffThick(d.DrawPos, d.Map, 2f, Color.white);
            Find.LetterStack.ReceiveLetter("RZ_BoneFluteLabel".Translate(), "RZ_BoneFlute".Translate(usedBy.Named("PAWN")), LetterDefOf.PositiveEvent, d);
        }
    }
}
