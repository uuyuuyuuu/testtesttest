using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Pooka, a Great Spirit of fire: a small squirrel with a blue scarf and a yellow flower, who grows to five metres when
    // it fights. Fire doesn't hurt it; it eats fire, magic fire included, and spits it back. It is contracted to Black Dog,
    // who doesn't remember it, and travels with Tiga Rauleon, the Executor who doesn't remember Melty.

    [DefOf]
    public static class RZ_PookaDefOf
    {
        public static PawnKindDef RZ_Pooka;
        public static HediffDef RZ_PookaBody, RZ_PookaGreatForm, RZ_PookaContract;
        public static ThingDef RZ_Shamshir;
        static RZ_PookaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_PookaDefOf));
    }

    public static class Pooka
    {
        public static readonly Color Fire = new Color(1f, 0.55f, 0.15f);
        public static Hediff_PookaBody Body(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_PookaBody>();

        public static bool IsFire(DamageInfo d) =>
            d.Def == DamageDefOf.Flame || d.Def == DamageDefOf.Burn || d.Def.GetModExtension<MagicDamage>()?.element == ManaElement.Fire;

        /// <summary>Fire reaching Pooka is food.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (dinfo.Def == null) return;
            Hediff_PookaBody b = Body(victim);
            if (b != null && IsFire(dinfo))
            {
                absorbed = true;
                b.Eat(dinfo.Amount * 0.5f);
                return;
            }
            // Its contractor shares a little of that.
            if (RZ_PookaDefOf.RZ_PookaContract != null && IsFire(dinfo) && victim.health.hediffSet.HasHediff(RZ_PookaDefOf.RZ_PookaContract)) dinfo.SetAmount(dinfo.Amount * 0.4f);
        }

        public static Pawn Make(Faction f, Pawn contractor)
        {
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_PookaDefOf.RZ_Pooka, f, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            p.Name = new NameSingle("Pooka");
            var b = (Hediff_PookaBody)HediffMaker.MakeHediff(RZ_PookaDefOf.RZ_PookaBody, p);
            b.contractor = contractor;
            p.health.AddHediff(b);
            return p;
        }

        public static void Bind(Pawn pooka, Pawn to)
        {
            if (pooka == null || to == null) return;
            if (Body(pooka) is Hediff_PookaBody b) b.contractor = to;
            if (pooka.Faction != to.Faction) pooka.SetFaction(to.Faction);
            if (to.Faction == Faction.OfPlayer)
            {
                to.relations?.AddDirectRelation(PawnRelationDefOf.Bond, pooka);
                if (pooka.training != null)
                    foreach (TrainableDef t in DefDatabase<TrainableDef>.AllDefsListForReading)
                        if (pooka.training.CanAssignToTrain(t).Accepted) pooka.training.Train(t, to, true);
                if (pooka.playerSettings != null) pooka.playerSettings.Master = to;
            }
            if (!to.health.hediffSet.HasHediff(RZ_PookaDefOf.RZ_PookaContract)) to.health.AddHediff(RZ_PookaDefOf.RZ_PookaContract);
        }
    }

    public class Hediff_PookaBody : HediffWithComps
    {
        public Pawn contractor;
        public float fed;
        private int lastFight = -99999;

        public override string LabelInBrackets => contractor?.LabelShort;

        public void Eat(float amount)
        {
            fed = Mathf.Min(fed + amount, 60f);
            HealthUtility.HealNonPermanentInjuriesAndRestoreLegs(pawn);
            if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_PookaEats".Translate(), Pooka.Fire, 1.6f);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Dead || !pawn.IsHashIntervalTick(60, delta)) return;
            Map map = pawn.Map;
            int now = Find.TickManager.TicksGame;
            bool fight = !pawn.Downed && Meteors.HostilesNear(pawn, 18f);
            if (fight) lastFight = now;
            Hediff form = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_PookaDefOf.RZ_PookaGreatForm);
            if (fight && form == null && !pawn.Downed)
            {
                pawn.health.AddHediff(RZ_PookaDefOf.RZ_PookaGreatForm);
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = pawn.DrawPos, col = Pooka.Fire, radius = 2.5f, sparks = 30, smoke = new Color(0.5f, 0.3f, 0.2f, 0.5f) });
                FxManager.Shake(1.5f);
            }
            else if (form != null && now - lastFight > 900) pawn.health.RemoveHediff(form);
            // It eats the fire around it.
            int ate = 0;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(pawn.Position, map, 6.9f, true).OfType<Fire>().Take(4).ToList())
            {
                t.Destroy();
                ate++;
            }
            if (ate > 0) Eat(ate * 3f);
            // And spits it back.
            if (fight && fed >= 10f && pawn.IsHashIntervalTick(180, delta))
            {
                Pawn t = map.mapPawns.AllPawnsSpawned.Where(o => !o.Dead && !o.Downed && o.HostileTo(pawn) && o.Position.InHorDistOf(pawn.Position, 14f) && GenSight.LineOfSight(pawn.Position, o.Position, map))
                    .OrderBy(o => o.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
                if (t != null)
                {
                    fed -= 10f;
                    t.TakeDamage(new DamageInfo(DamageDefOf.Flame, 24f, 0.3f, -1f, pawn));
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = FxAnchor.Of(pawn), to = FxAnchor.Of(t), col = Pooka.Fire, width = 0.25f, life = 0.5f, impact = true });
                }
            }
            if (contractor != null && contractor.Faction == pawn.Faction && !contractor.Dead && RZ_PookaDefOf.RZ_PookaContract != null && !contractor.health.hediffSet.HasHediff(RZ_PookaDefOf.RZ_PookaContract))
                contractor.health.AddHediff(RZ_PookaDefOf.RZ_PookaContract);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref contractor, "contractor");
            Scribe_Values.Look(ref fed, "fed");
            Scribe_Values.Look(ref lastFight, "lastFight", -99999);
        }
    }

    /// <summary>Tiga Rauleon and Pooka. If Melty is with you, he stops at the edge of the colony, unable to say why.
    /// If not, he's an Executor, and he's come for whatever Mama sent him for.</summary>
    public class IncidentWorker_TigaAndPooka : IncidentWorker
    {
        public static Pawn Melty(Map map) => map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.Name is NameTriple n && n.First == "Melty" || p.Name?.ToStringShort == "White Sheep");
        public static Pawn BlackDog(Map map) => map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.Name?.ToStringShort == "Black Dog");

        protected override bool CanFireNowSub(IncidentParms parms) => SideStories.On && parms.target is Map
            && !PawnsFinder.AllMapsWorldAndTemporary_Alive.Any(p => p.kindDef == RZ_PookaDefOf.RZ_Pooka);

        public static Pawn MakeTiga(Faction f)
        {
            PawnKindDef elite = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Elite") ?? PawnKindDefOf.Pirate;
            Pawn t = SideStories.Generate(f == Faction.OfPlayer ? PawnKindDefOf.Colonist : elite, f, Gender.Male, 22f);
            t.Name = new NameTriple("Tiga", "Tiga", "Rauleon");
            SideStories.Hair(t, new Color(0.45f, 0.95f, 0.4f));
            SideStories.Skill(t, SkillDefOf.Melee, 0, 15);
            SideStories.Equip(t, RZ_PookaDefOf.RZ_Shamshir);
            SideStories.Trait(t, RZ_SideDefOf.RZ_DP_Insensitivity);
            SideStories.Trait(t, DefDatabase<TraitDef>.GetNamedSilentFail("RZ_P_Searching"));
            return t;
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Pawn melty = Melty(map);
            if (melty != null)
            {
                if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 e, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return false;
                var node = new DiaNode("RZ_TigaFriendlyText".Translate(melty.Named("MELTY")));
                node.options.Add(new DiaOption("RZ_TigaAccept".Translate())
                {
                    action = () =>
                    {
                        Pawn tiga = MakeTiga(Faction.OfPlayer);
                        GenSpawn.Spawn(tiga, e, map);
                        Pawn pooka = Pooka.Make(Faction.OfPlayer, null);
                        GenSpawn.Spawn(pooka, CellFinder.RandomClosewalkCellNear(e, map, 2), map);
                        Pawn dog = BlackDog(map);
                        Pooka.Bind(pooka, dog ?? tiga);
                        Find.LetterStack.ReceiveLetter("RZ_TigaJoinsLabel".Translate(), (dog != null ? "RZ_TigaJoinsDog" : "RZ_TigaJoins").Translate(melty.Named("MELTY"), dog?.LabelShort ?? ""),
                            LetterDefOf.PositiveEvent, new LookTargets(tiga, pooka));
                    },
                    resolveTree = true
                });
                node.options.Add(new DiaOption("RZ_TigaRefuse".Translate()) { resolveTree = true });
                Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_TigaTitle".Translate()));
                return true;
            }
            Faction f = WitchCultDefs.Get();
            if (f == null || !f.HostileTo(Faction.OfPlayer)) f = Find.FactionManager.RandomEnemyFaction(false, false, true);
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile, false, null)) return false;
            Pawn t = MakeTiga(f);
            t.health.AddHediff(RZ_SideDefOf.RZ_BelovedChild);
            GenSpawn.Spawn(t, entry, map);
            Pawn p = Pooka.Make(f, t);
            GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 2), map);
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, false, false, false, false, false), map, new[] { t, p });
            Find.LetterStack.ReceiveLetter("RZ_TigaHostileLabel".Translate(), "RZ_TigaHostile".Translate(), LetterDefOf.ThreatBig, new LookTargets(t, p));
            return true;
        }
    }
}
