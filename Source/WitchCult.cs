using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Witch Cult: a hidden, permanently hostile faction that raids out of nowhere. Cultists with knives and guns,
    // and in the bigger raids a Sin Archbishop who really carries a Witch Factor. Kill an archbishop and their factor
    // is left behind in a box. The cult is drawn to Witch Factors and to the Witch's scent.
    //
    // The faction and its pawn kinds are built at startup from vanilla's pirates, so every field the game expects
    // comes from the game itself (and stays correct across versions and mods that change pirates).

    [StaticConstructorOnStartup]
    public static class WitchCultDefs
    {
        public static FactionDef Faction;
        public static PawnKindDef Cultist, Zealot, Archbishop;

        private static T Clone<T>(T src, string defName, string label, string description) where T : Def
        {
            var c = (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(src, null);
            c.defName = defName;
            c.label = label;
            c.description = description;
            Traverse.Create(c).Field("cachedLabelCap").SetValue(default(TaggedString));
            c.generated = true;
            c.shortHash = 0;   // the copy carried the original's; Register gives it its own
            return c;
        }

        private static void Register<T>(T def) where T : Def, new()
        {
            if (DefDatabase<T>.GetNamedSilentFail(def.defName) != null) return;
            DefDatabase<T>.Add(def);
            try
            {
                var taken = new HashSet<ushort>(DefDatabase<T>.AllDefsListForReading.Where(d => d != def).Select(d => d.shortHash));
                AccessTools.Method(typeof(ShortHashGiver), "GiveShortHash").Invoke(null, new object[] { def, typeof(T), taken });
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Short hash for " + def.defName + ": " + e.Message); }
        }

        static WitchCultDefs()
        {
            try { Build(); }
            catch (System.Exception e) { Log.Error("[Re:Zero] Building the Witch Cult faction failed: " + e); }
        }

        private static void Build()
        {
            PawnKindDef pirate = PawnKindDefOf.Pirate, boss = PawnKindDefOf.PirateBoss;
            if (FactionDefOf.Pirate == null || pirate == null || boss == null) return;
            var robes = new Color(0.16f, 0.13f, 0.2f);

            Cultist = Clone(pirate, "RZ_Cultist", "witch cultist", "A member of the Witch Cult, robed in black, carrying a knife and a gospel.");
            Cultist.weaponTags = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_WitchCultDagger") != null ? new List<string> { "RZ_CultDagger" } : new List<string> { "MedievalMeleeBasic", "NeolithicMeleeBasic", "MedievalMeleeDecent" };
            Cultist.apparelColor = robes;
            Cultist.combatPower = Mathf.Max(45f, pirate.combatPower * 0.8f);

            Zealot = Clone(pirate, "RZ_CultZealot", "cult zealot", "A Witch Cult fanatic who has traded the knife for a gun.");
            Zealot.apparelColor = robes;

            Archbishop = Clone(boss, "RZ_SinArchbishop", "Sin Archbishop", "One of the Witch Cult's Sin Archbishops: a carrier of a Witch Factor, and of its Authority.");
            Archbishop.apparelColor = new Color(0.1f, 0.08f, 0.12f);
            Archbishop.combatPower = Mathf.Max(450f, boss.combatPower * 2f);

            // The cult's own black robe and pointed hood. They carry their own colours, so nothing tints them.
            ThingDef robe = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Apparel_CultRobe"), hood = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Apparel_CultHood");
            if (robe != null && hood != null && RZMod.Settings.cultApparel)
                foreach (PawnKindDef k in new[] { Cultist, Zealot })
                {
                    k.apparelRequired = new List<ThingDef>(k.apparelRequired ?? new List<ThingDef>()) { robe, hood };
                    k.apparelColor = Color.white;
                }

            foreach (PawnKindDef k in new[] { Cultist, Zealot, Archbishop }) Register(k);

            Faction = Clone(FactionDefOf.Pirate, "RZ_WitchCult", "the Witch Cult", "A secret cult that serves the Witch of Envy. It has no towns anyone can find; its people simply appear, and kill. Its Sin Archbishops carry real Witch Factors.");
            Faction.fixedName = "the Witch Cult";
            // Other mods hang their own behaviour on Pirate (extensions, special quests, gear). None of it belongs to the cult.
            Faction.modExtensions = null;
            Faction.hidden = true;
            Faction.permanentEnemy = true;
            Faction.requiredCountAtGameStart = 1;
            Faction.maxConfigurableAtWorldCreation = 0;
            Faction.startingCountAtWorldCreation = 1;
            Faction.displayInFactionSelection = false;
            Faction.canMakeRandomly = false;
            Faction.settlementGenerationWeight = 0f;
            Faction.canSiege = false;
            Faction.pawnSingular = "cultist";
            Faction.pawnsPlural = "cultists";
            Faction.leaderTitle = "Archbishop";
            Faction.basicMemberKind = Cultist;
            Faction.fixedLeaderKinds = new List<PawnKindDef> { Archbishop };
            Faction.colorSpectrum = new List<Color> { new Color(0.35f, 0.2f, 0.45f), new Color(0.2f, 0.12f, 0.28f) };
            Faction.caravanTraderKinds = new List<TraderKindDef>();
            Faction.visitorTraderKinds = new List<TraderKindDef>();
            Faction.baseTraderKinds = new List<TraderKindDef>();
            List<PawnGenOption> Options() => new List<PawnGenOption>
            {
                new PawnGenOption { kind = Cultist, selectionWeight = 10f },
                new PawnGenOption { kind = Zealot, selectionWeight = 6f },
                new PawnGenOption { kind = Archbishop, selectionWeight = 0.2f },
            };
            Faction.pawnGroupMakers = new List<PawnGroupMaker>
            {
                new PawnGroupMaker { kindDef = PawnGroupKindDefOf.Combat, commonality = 100f, options = Options() },
                new PawnGroupMaker { kindDef = PawnGroupKindDefOf.Settlement, commonality = 100f, options = Options() },
            };
            Register(Faction);
        }

        public static Faction Get() => Faction == null ? null : Find.FactionManager.FirstFactionOfDef(Faction);
    }

    /// <summary>Saves (and worlds) made before the cult existed get it added.</summary>
    public class WitchCultComponent : GameComponent
    {
        public WitchCultComponent(Game game) { }

        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(Ensure);
        public override void StartedNewGame() => LongEventHandler.ExecuteWhenFinished(Ensure);

        private static void Ensure()
        {
            if (WitchCultDefs.Faction == null || WitchCultDefs.Get() != null) return;
            try { FactionGenerator.CreateFactionAndAddToManager(WitchCultDefs.Faction); }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Could not add the Witch Cult to this world: " + e.Message); }
        }
    }

    /// <summary>A Witch Cult raid. The more Witch Factors and Witch's scent the colony holds, the likelier it is.</summary>
    public class IncidentWorker_WitchCultRaid : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.witchCult && parms.target is Map && WitchCultDefs.Get() != null && !CultWorld.Protected;

        public override float ChanceFactorNow(IIncidentTarget target)
        {
            float f = base.ChanceFactorNow(target);
            if (target is Map map)
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    f += 0.5f * WitchFactorUtility.FactorsOf(p).Count();
                    f += 2f * (p.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_Miasma)?.Severity ?? 0f);
                }
            return f * RZMod.Settings.cultFrequency;
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            parms.faction = WitchCultDefs.Get();
            if (parms.faction == null) return false;
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            parms.points = Mathf.Max(parms.points * RZMod.Settings.cultStrength * RZMod.Settings.difficulty, 150f);
            parms.forced = true;
            parms.canTimeoutOrFlee = false;   // fanatics: they don't break and run
            if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) return false;
            // Archbishops who actually arrive carry a real Witch Factor. Cultists carry Conversation Mirrors.
            List<Pawn> cult = ((Map)parms.target).mapPawns.SpawnedPawnsInFaction(parms.faction).ToList();
            // One Sin Archbishop leads a raid. Any others the points bought are only the bishop's lieutenants: no Factor.
            bool led = false;
            foreach (Pawn p in cult)
            {
                if (p.kindDef == WitchCultDefs.Archbishop)
                {
                    if (!led)
                    {
                        if (!WitchFactorUtility.FactorsOf(p).Any()) WitchCult.OnGenerated(p);
                        if (RZMod.Settings.mana) ManaUtility.MakeCaster(p, 2);
                        led = WitchFactorUtility.FactorsOf(p).Any();
                    }
                    else if (RZMod.Settings.mana && Rand.Chance(0.5f)) ManaUtility.MakeCaster(p, 1);
                }
                // The cult draws the gifted: more of its people can cast than most.
                else if (RZMod.Settings.mana && Rand.Chance((p.kindDef == WitchCultDefs.Zealot ? 0.2f : 0.12f) * Mathf.Clamp(RZMod.Settings.cultStrength, 0.25f, 2f))) ManaUtility.MakeCaster(p, 1);
                if (p.health?.hediffSet != null && RZ_CultDefOf.RZ_CultFervour != null && !p.health.hediffSet.HasHediff(RZ_CultDefOf.RZ_CultFervour))
                    p.health.AddHediff(RZ_CultDefOf.RZ_CultFervour);
            }
            Meteors.OnRaidSpawned(cult);
            RequestsWorld.MaybeAid((Map)parms.target);
            Pawn bishop = cult.FirstOrDefault(p => p.kindDef == WitchCultDefs.Archbishop);
            Gene_WitchFactor sin = bishop != null ? WitchFactorUtility.FactorsOf(bishop).FirstOrDefault() : null;
            if (sin?.Sin != null)
                Find.LetterStack.ReceiveLetter("RZ_ArchbishopLabel".Translate(sin.Sin.label), "RZ_Archbishop".Translate(bishop.Named("PAWN"), sin.Sin.label, sin.def.label),
                    LetterDefOf.ThreatBig, bishop);
            return true;
        }
    }

    [DefOf]
    public static class RZ_CultDefOf
    {
        public static HediffDef RZ_CultFervour;
        static RZ_CultDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CultDefOf));
    }

    public static class WitchCult
    {
        /// <summary>A Sin Archbishop is given a real Witch Factor, if one is free in the world.</summary>
        public static void OnGenerated(Pawn p)
        {
            if (WitchCultDefs.Archbishop == null || p.kindDef != WitchCultDefs.Archbishop || p.genes == null) return;
            foreach (SinDef sin in SinDef.AllInOrder.Where(s => s.defName != "RZ_WitchsFavor").InRandomOrder())
                if (WitchFactorUtility.TryGrant(p, sin, null, out _, notify: false, chosen: true)) return;
        }

        /// <summary>When an outsider's Witch Factor has nowhere to go, it's left behind in a box.</summary>
        public static void DropFactorBox(Pawn dead, Gene_WitchFactor gene)
        {
            if (dead.Faction == Faction.OfPlayerSilentFail || dead.MapHeld == null || gene?.Sin == null) return;
            ThingDef box = FactorBoxes.All.FirstOrDefault(d => FactorBoxes.SinOf(d) == gene.Sin);
            if (box == null) return;
            Map map = dead.MapHeld;
            IntVec3 at = dead.PositionHeld;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (dead.genes == null || !dead.genes.GenesListForReading.Contains(gene)) return;
                dead.genes.RemoveGene(gene);
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(box), at, map, ThingPlaceMode.Near);
                Messages.Message("RZ_FactorBoxDropped".Translate(dead.Named("PAWN"), gene.Sin.label), new TargetInfo(at, map), MessageTypeDefOf.PositiveEvent);
            });
        }
    }
}
