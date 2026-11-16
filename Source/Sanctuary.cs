using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // The Sanctuary of Kremaldy, the Witch of Greed's graveyard: a poor village of half-bloods in a forest clearing,
    // kept by House Mathers. A barrier made from Ryuzu Meyer, who gave herself to its core, keeps every half-blood in
    // (they faint at its edge). The way out is the Trials of the Tomb, at night, in Echidna's tomb: face your past,
    // see the unimaginable present, face the impending disaster. Only half-bloods and those with a Witch Factor may
    // even go in; anyone else is struck by its backlash, worse the bigger their gate. Clear all three and the inner
    // room opens on Echidna's body; break the spells on it, and Shima gives herself to the crystal, and the barrier
    // comes down. And all that mana, pouring out over the forest, draws the Great Rabbit.

    [DefOf]
    public static class RZ_SanctuaryDefOf
    {
        public static WorldObjectDef RZ_Sanctuary;
        public static MapGeneratorDef RZ_SanctuaryMap;
        public static ThingDef RZ_TrialCircle;
        public static ThingDef RZ_EchidnaCoffin;
        public static ThingDef RZ_RyuzuCrystal;
        public static ThoughtDef RZ_TrialPassed;
        public static ThoughtDef RZ_TrialFailed;
        public static HediffDef RZ_TrialExhaustion;
        public static GameConditionDef RZ_SanctuarySnow;
        static RZ_SanctuaryDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SanctuaryDefOf));
    }

    public class WorldObject_Sanctuary : MapParent
    {
        public bool liberated;

        public override MapGeneratorDef MapGeneratorDef => RZ_SanctuaryDefOf.RZ_SanctuaryMap;

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(caravan)) yield return o;
            if (HasMap) yield break;
            yield return new FloatMenuOption("RZ_GoSanctuary".Translate(), () => caravan.pather.StartPath(Tile, new CaravanArrivalAction_Sanctuary(this), true));
        }

        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            alsoRemoveWorldObject = false;
            return Map != null && !Map.mapPawns.AnyPawnBlockingMapRemoval;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string add = (liberated ? "RZ_SanctuaryFree" : "RZ_SanctuaryBarrier").Translate().ToString();
            return s.NullOrEmpty() ? add : s + "\n" + add;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref liberated, "liberated");
        }
    }

    public class CaravanArrivalAction_Sanctuary : CaravanArrivalAction
    {
        private WorldObject_Sanctuary site;

        public CaravanArrivalAction_Sanctuary() { }
        public CaravanArrivalAction_Sanctuary(WorldObject_Sanctuary s) { site = s; }

        public override string Label => "RZ_GoSanctuary".Translate();
        public override string ReportString => "RZ_GoingSanctuary".Translate();

        public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile) =>
            site != null && !site.Destroyed && site.Tile == destinationTile;

        public override void Arrived(Caravan caravan)
        {
            WorldObject_Sanctuary s = site;
            LongEventHandler.QueueLongEvent(() =>
            {
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(s.Tile, new IntVec3(250, 1, 250), null);
                Pawn first = caravan.PawnsListForReading.FirstOrDefault();
                CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge, CaravanDropInventoryMode.DoNotDrop, true);
                SanctuaryMap sm = SanctuaryMap.Of(map);
                if (sm != null && !sm.arrivalLetter)
                {
                    sm.arrivalLetter = true;
                    Find.LetterStack.ReceiveLetter("RZ_SanctuaryArriveLabel".Translate(), "RZ_SanctuaryArrive".Translate(), LetterDefOf.NeutralEvent, first);
                }
            }, "GeneratingMap", false, null);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref site, "site");
        }
    }

    /// <summary>A letter from House Mathers, once: the Sanctuary is in the forest, and they're waiting there.</summary>
    public class SanctuaryWorld : WorldComponent
    {
        public bool appeared;
        public Dictionary<int, int> stage = new Dictionary<int, int>(), lastTrial = new Dictionary<int, int>(), presentLeft = new Dictionary<int, int>();
        public Dictionary<int, int> failures = new Dictionary<int, int>();
        public List<int> revoked = new List<int>();

        public SanctuaryWorld(World world) : base(world) { }
        public static SanctuaryWorld Of => Find.World?.GetComponent<SanctuaryWorld>();

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            int now = Find.TickManager.TicksGame;
            if (appeared || now % 2500 != 1877 || !RZMod.Settings.sanctuary || now < 20 * GenDate.TicksPerDay) return;
            TryAppear();
        }

        public bool TryAppear()
        {
            Map home = OdysseyWorld.SurfaceHome();   // never somewhere in orbit
            if (home == null) return false;
            string[] biomes = { "TemperateForest", "BorealForest", "TropicalRainforest", "TemperateSwamp", "TropicalSwamp", "ColdBog" };
            PlanetTile found = PlanetTile.Invalid;
            foreach (string biome in biomes)
                if (TileFinder.TryFindPassableTileWithTraversalDistance(home.Tile, 5, 45, out PlanetTile t,
                        x => Find.WorldGrid[x].PrimaryBiome?.defName == biome && !Find.WorldObjects.AnyWorldObjectAt(x), false, TileFinderMode.Random, false, false))
                { found = t; break; }
            if (!found.Valid && !TileFinder.TryFindPassableTileWithTraversalDistance(home.Tile, 5, 45, out found,
                    x => !Find.WorldObjects.AnyWorldObjectAt(x), false, TileFinderMode.Random, false, false)) return false;
            var s = (WorldObject_Sanctuary)WorldObjectMaker.MakeWorldObject(RZ_SanctuaryDefOf.RZ_Sanctuary);
            s.Tile = found;
            Find.WorldObjects.Add(s);
            appeared = true;
            Find.LetterStack.ReceiveLetter("RZ_SanctuaryLetterLabel".Translate(), "RZ_SanctuaryLetter".Translate(), LetterDefOf.PositiveEvent, new LookTargets(s));
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref appeared, "appeared");
            Scribe_Collections.Look(ref stage, "stage", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref lastTrial, "lastTrial", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref presentLeft, "presentLeft", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref revoked, "revoked", LookMode.Value);
            Scribe_Collections.Look(ref failures, "failures", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                stage ??= new Dictionary<int, int>(); lastTrial ??= new Dictionary<int, int>(); presentLeft ??= new Dictionary<int, int>();
                failures ??= new Dictionary<int, int>();
                revoked ??= new List<int>();
            }
        }
    }

    // ───────────────────────── The map ─────────────────────────

    public class SanctuaryMap : MapComponent
    {
        public bool active, barrierUp = true, trialsDone, arrivalLetter, garfielAngry, garfielFought, rabbitsCame;
        public IntVec3 center;
        public float radius;
        public int tombX0, tombZ0, tombX1, tombZ1;
        public List<IntVec3> seal = new List<IntVec3>();
        public Pawn garfiel, shima;
        public List<Pawn> residents = new List<Pawn>();
        // Who has passed what, and who Echidna has turned away, outlive the map: they're kept on the world.
        public Dictionary<int, int> stage => SanctuaryWorld.Of.stage;
        public Dictionary<int, int> lastTrial => SanctuaryWorld.Of.lastTrial;
        public Dictionary<int, int> presentLeft => SanctuaryWorld.Of.presentLeft;
        public List<int> revoked => SanctuaryWorld.Of.revoked;
        public int rabbitAt = -1;
        private HashSet<int> backlashWarned = new HashSet<int>();
        private readonly Dictionary<int, bool> sideIn = new Dictionary<int, bool>();

        public SanctuaryMap(Map map) : base(map) { }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if (garfielAngry && !garfielFought && garfiel != null && !garfiel.Dead) GarfielRage.angry = garfiel;
        }
        public static SanctuaryMap Of(Map map) => map?.GetComponent<SanctuaryMap>();

        public CellRect Tomb => CellRect.FromLimits(tombX0, tombZ0, tombX1, tombZ1);

        public static bool HalfBlood(Pawn p)
        {
            if (p?.genes == null || !p.RaceProps.Humanlike) return false;
            if (HalfElf.Is(p)) return true;
            if (p.genes.Xenotype?.defName?.StartsWith("RZ_X_") == true) return true;
            foreach (GeneDef g in new[] { RZ_DemiDefOf.RZ_Elf, RZ_DemiDefOf.RZ_Giant, RZ_DemiDefOf.RZ_Dwarf, RZ_DemiDefOf.RZ_Beastfolk, RZ_DemiDefOf.RZ_Beast_Tiger, RZ_DemiDefOf.RZ_Beast_Leopard, RZ_DemiDefOf.RZ_Beast_Wolf })
                if (g != null && p.genes.HasActiveGene(g)) return true;
            return false;
        }

        /// <summary>The tomb takes in only half-bloods and those carrying a Witch Factor, and Echidna can still say no.</summary>
        public bool Qualified(Pawn p) => (HalfBlood(p) || WitchFactorUtility.FactorsOf(p).Any()) && !revoked.Contains(p.thingIDNumber);

        public static bool Night(Map map) { int h = GenLocalDate.HourOfDay(map); return h >= 20 || h < 5; }

        public int Stage(Pawn p) => stage.TryGetValue(p.thingIDNumber, out int s) ? s : 0;

        public override void MapComponentTick()
        {
            if (!active) return;
            int now = Find.TickManager.TicksGame;
            if (now % 60 == 31 && barrierUp) Barrier();
            if (now % 250 == 77) { Backlash(); Garfiel(); }
            if (rabbitAt >= 0 && now >= rabbitAt) { rabbitAt = -1; GreatRabbit(); }
        }

        /// <summary>Any half-blood at the barrier's edge, either side of it, faints and is found inside.</summary>
        private void Barrier()
        {
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (!p.RaceProps.Humanlike) continue;
                float d = p.Position.DistanceTo(center);
                // Close to it, the air shimmers: a faint violet ripple where the barrier is, between them and the trees.
                if (FxManager.On && p.Faction == Faction.OfPlayer && Mathf.Abs(d - radius) < 7f && Rand.Chance(0.5f))
                {
                    Vector3 edge = center.ToVector3Shifted() + (p.DrawPos - center.ToVector3Shifted()).normalized * radius + new Vector3(Rand.Range(-2f, 2f), 0f, Rand.Range(-2f, 2f));
                    FxManager.Add(map, new FxWaves { at = edge, col = new Color(0.8f, 0.72f, 1f, 0.55f), radius = 1.2f, count = 1, life = 2f });
                }
                if (!HalfBlood(p)) continue;
                // Which side they were on last time: a pawn can run straight through a thin band between two checks.
                bool inNow = d < radius, crossed = sideIn.TryGetValue(p.thingIDNumber, out bool wasIn) && wasIn != inNow;
                sideIn[p.thingIDNumber] = inNow;
                if (!crossed && Mathf.Abs(d - radius) > 1.5f) continue;
                sideIn[p.thingIDNumber] = true;
                Vector3 dir = (center - p.Position).ToVector3().normalized;
                IntVec3 to = CellFinder.RandomClosewalkCellNear(center - IntVec3.FromVector3(dir * (radius - 6f)), map, 3);
                if (FxManager.On) FxManager.Add(map, new FxWaves { at = p.DrawPos, col = new Color(0.85f, 0.75f, 1f), radius = 2f, count = 2 });
                TowerInterior.Move(p, to);
                if (!p.Downed && !p.health.hediffSet.HasHediff(HediffDefOf.Anesthetic)) p.health.AddHediff(HediffDefOf.Anesthetic);
                if (p.Faction == Faction.OfPlayer) Messages.Message("RZ_BarrierFaint".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeEvent, false);
            }
        }

        /// <summary>Anyone without the right, inside the tomb: the backlash, worse the more mana their gate can hold.</summary>
        private void Backlash()
        {
            if (!barrierUp) return;
            CellRect r = Tomb;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(x => x.RaceProps.Humanlike && r.Contains(x.Position)).ToList())
            {
                if (Qualified(p)) continue;
                int apt = ManaUtility.GateOf(p)?.aptitude ?? 0;
                Echidna.Vomit(p);
                // The more mana a gate holds, the harder it's thrown back. No gate to speak of, and it's little more than nausea.
                if (apt > 0 || Rand.Chance(0.3f)) p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 0.5f + 1.5f * apt, 0f, -1f, null, p.health.hediffSet.GetNotMissingParts().Where(x => x.depth == BodyPartDepth.Outside && x.def != BodyPartDefOf.Head).RandomElementWithFallback()));
                if (backlashWarned.Add(p.thingIDNumber) && p.Faction == Faction.OfPlayer)
                    Messages.Message((revoked.Contains(p.thingIDNumber) ? "RZ_TombRevokedBacklash" : "RZ_TombBacklash").Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeEvent, false);
            }
        }

        /// <summary>Garfiel smells the Witch on someone and goes for them. Beat him, and he'll listen.</summary>
        private void Garfiel()
        {
            Pawn g = garfiel;
            if (g == null || g.Dead || !g.Spawned || garfielFought) return;
            if (garfielAngry && g.Downed)
            {
                garfielFought = true;
                GarfielRage.angry = null;
                g.mindState?.mentalStateHandler?.Reset();
                Find.LetterStack.ReceiveLetter("RZ_GarfielBeatenLabel".Translate(), "RZ_GarfielBeaten".Translate(g.Named("GARF")), LetterDefOf.PositiveEvent, g);
                return;
            }
            if (garfielAngry && !g.InMentalState) { GarfielRage.angry = null; garfielFought = true; return; }
            if (garfielAngry || g.Downed) return;
            Pawn smell = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => RBDComponent.IsHolder(p) && p.Position.InHorDistOf(g.Position, 12f));
            if (smell == null) return;
            garfielAngry = true;
            GarfielRage.angry = g;   // his rage is for the outsiders: the village doesn't turn on him, and he doesn't turn on it
            g.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_GarfielSmell".Translate(), true, true);
            Find.LetterStack.ReceiveLetter("RZ_GarfielLabel".Translate(), "RZ_Garfiel".Translate(g.Named("GARF"), smell.Named("PAWN")), LetterDefOf.ThreatSmall, g);
        }

        // ── The trials ──

        public void TrialPassed(Pawn p)
        {
            int s = Stage(p) + 1;
            stage[p.thingIDNumber] = s;
            if (RZ_SanctuaryDefOf.RZ_TrialPassed != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SanctuaryDefOf.RZ_TrialPassed);
            if (s < 3) { Messages.Message("RZ_TrialPassedMsg".Translate(p.Named("PAWN"), s), p, MessageTypeDefOf.PositiveEvent, false); return; }
            trialsDone = true;
            foreach (IntVec3 c in seal)
                foreach (Thing t in c.GetThingList(map).Where(t => t.def.category == ThingCategory.Building).ToList()) t.Destroy();
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = Tomb.CenterCell.ToVector3Shifted(), col = new Color(0.7f, 0.85f, 1f), radius = 8f, count = 3 });
            Find.LetterStack.ReceiveLetter("RZ_TrialsDoneLabel".Translate(), "RZ_TrialsDone".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        public void TrialFailed(Pawn p, int which)
        {
            var f = SanctuaryWorld.Of.failures;
            f.TryGetValue(p.thingIDNumber, out int n);
            f[p.thingIDNumber] = n + 1;
            if (RZ_SanctuaryDefOf.RZ_TrialFailed != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SanctuaryDefOf.RZ_TrialFailed);
            // The past, refused: it can break someone already close to breaking.
            if ((p.needs?.mood?.CurLevel ?? 1f) < (which == 0 ? 0.45f : 0.3f) && !p.InMentalState && Rand.Chance(0.6f))
                p.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Wander_Sad, "RZ_TrialBroke".Translate(), true);
            Messages.Message("RZ_TrialFailedMsg".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeEvent, false);
        }

        public void Revoke(Pawn p)
        {
            revoked.AddDistinct(p.thingIDNumber);
            Find.LetterStack.ReceiveLetter("RZ_TrialRevokedLabel".Translate(), "RZ_TrialRevokedLetter".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
        }

        /// <summary>The spells on Echidna's body broken; Shima gives herself to the crystal; the barrier is gone.</summary>
        public void BarrierDown(Pawn by)
        {
            if (!barrierUp) return;
            barrierUp = false;
            if (map.Parent is WorldObject_Sanctuary w) w.liberated = true;
            foreach (Thing c in map.listerThings.ThingsOfDef(RZ_SanctuaryDefOf.RZ_RyuzuCrystal).ToList())
            {
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(1f, 0.7f, 0.85f), radius = 3f, sparks = 30 });
                c.Destroy();
            }
            if (shima != null && shima.Spawned && !shima.Dead) shima.Destroy();
            var joined = new List<Pawn>();
            if (garfiel != null && !garfiel.Dead && garfiel.Spawned)
            {
                garfiel.mindState?.mentalStateHandler?.Reset();
                garfiel.GetLord()?.Notify_PawnLost(garfiel, PawnLostCondition.ChangedFaction);
                garfiel.SetFaction(Faction.OfPlayer);
                joined.Add(garfiel);
            }
            foreach (Pawn r in residents.Where(r => r != null && !r.Dead && r.Spawned && r != garfiel).InRandomOrder().Take(2).ToList())
            {
                r.GetLord()?.Notify_PawnLost(r, PawnLostCondition.ChangedFaction);
                r.SetFaction(Faction.OfPlayer);
                joined.Add(r);
            }
            rabbitAt = Find.TickManager.TicksGame + 3000;
            string names = joined.Count == 0 ? "-" : string.Join(", ", joined.Select(j => j.LabelShort));
            Find.LetterStack.ReceiveLetter("RZ_BarrierDownLabel".Translate(), "RZ_BarrierDown".Translate(by.Named("PAWN"), names.Named("NAMES")), LetterDefOf.PositiveEvent, by);
        }

        /// <summary>All that mana pouring out over the forest, and snow falling on it: the Great Rabbit comes to eat.</summary>
        private void GreatRabbit()
        {
            if (rabbitsCame) return;
            rabbitsCame = true;
            // The weather decider would put the forest's own weather straight back, so the snow is held by a condition:
            // a cold snap with the snow forced, for a day and a half.
            if (RZ_SanctuaryDefOf.RZ_SanctuarySnow != null && !map.gameConditionManager.ConditionIsActive(RZ_SanctuaryDefOf.RZ_SanctuarySnow))
                map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(RZ_SanctuaryDefOf.RZ_SanctuarySnow, GenDate.TicksPerDay * 3 / 2));
            WeatherDef snow = DefDatabase<WeatherDef>.GetNamedSilentFail("SnowHard") ?? DefDatabase<WeatherDef>.GetNamedSilentFail("SnowGentle");
            if (snow != null) map.weatherManager.TransitionTo(snow);
            PawnKindDef rabbit = RZ_BeastDefOf.RZ_GreatRabbit;
            if (rabbit == null) return;
            int n = Mathf.Clamp(RZMod.Settings.rabbitCap / 5, 8, 30);
            IntVec3 edge = CellFinder.RandomEdgeCell(map);
            for (int i = 0; i < n; i++)
            {
                IntVec3 at = CellFinder.RandomClosewalkCellNear(edge, map, 8);
                Pawn b = PawnGenerator.GeneratePawn(rabbit, null);
                GenSpawn.Spawn(b, at, map);
                b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            }
            Find.LetterStack.ReceiveLetter("RZ_SanctuaryRabbitLabel".Translate(), "RZ_SanctuaryRabbit".Translate(), LetterDefOf.ThreatBig, new TargetInfo(edge, map));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref active, "active");
            Scribe_Values.Look(ref barrierUp, "barrierUp", true);
            Scribe_Values.Look(ref trialsDone, "trialsDone");
            Scribe_Values.Look(ref arrivalLetter, "arrivalLetter");
            Scribe_Values.Look(ref garfielAngry, "garfielAngry");
            Scribe_Values.Look(ref garfielFought, "garfielFought");
            Scribe_Values.Look(ref rabbitsCame, "rabbitsCame");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref tombX0, "tombX0"); Scribe_Values.Look(ref tombZ0, "tombZ0");
            Scribe_Values.Look(ref tombX1, "tombX1"); Scribe_Values.Look(ref tombZ1, "tombZ1");
            Scribe_Values.Look(ref rabbitAt, "rabbitAt", -1);
            Scribe_Collections.Look(ref seal, "seal", LookMode.Value);
            Scribe_References.Look(ref garfiel, "garfiel");
            Scribe_References.Look(ref shima, "shima");
            Scribe_Collections.Look(ref residents, "residents", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                seal ??= new List<IntVec3>(); residents ??= new List<Pawn>(); residents.RemoveAll(r => r == null);
            }
        }
    }

    // ───────────────────────── The trials ─────────────────────────

    public class Building_TrialCircle : Building_TowerFeature
    {
        private SanctuaryMap S => SanctuaryMap.Of(Map);
        public override int UseTicks(int mode) => 400;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            SanctuaryMap s = S;
            if (s == null) yield break;
            if (!s.barrierUp || s.trialsDone) { yield return new FloatMenuOption("RZ_TrialsOver".Translate(), null); yield break; }
            if (s.revoked.Contains(p.thingIDNumber)) { yield return new FloatMenuOption("RZ_TrialRevoked".Translate(), null); yield break; }
            if (!s.Qualified(p)) { yield return new FloatMenuOption("RZ_TrialUnqualified".Translate(), null); yield break; }
            if (!SanctuaryMap.Night(Map)) { yield return new FloatMenuOption("RZ_TrialNight".Translate(), null); yield break; }
            if (s.lastTrial.TryGetValue(p.thingIDNumber, out int last) && Find.TickManager.TicksGame - last < GenDate.TicksPerHour * 14)
            { yield return new FloatMenuOption("RZ_TrialRest".Translate(), null); yield break; }
            yield return Opt(p, ("RZ_TrialTake" + s.Stage(p)).Translate());
        }

        public override void Use(Pawn p, int mode)
        {
            SanctuaryMap s = S;
            if (s == null || !s.Qualified(p) || !SanctuaryMap.Night(Map)) return;
            s.lastTrial[p.thingIDNumber] = Find.TickManager.TicksGame;
            if (FxManager.On) FxManager.Add(Map, new FxLightPillar { at = DrawPos, radius = 2.4f, height = 6f, life = 3f });
            if (p.Faction != Faction.OfPlayer) return;
            SanctuaryTrials.Open(p, s);
            SanctuaryTrials.Collapse(p);
        }
    }

    public static class SanctuaryTrials
    {
        private static readonly Color PastPaper = new Color(0.93f, 0.86f, 0.72f), PastInk = new Color(0.27f, 0.18f, 0.1f), PastFaint = new Color(0.55f, 0.43f, 0.3f);
        private static readonly Color NowPaper = new Color(0.9f, 0.95f, 0.9f), NowInk = new Color(0.12f, 0.2f, 0.14f), NowFaint = new Color(0.42f, 0.52f, 0.44f);
        private static readonly Color FuturePaper = new Color(0.78f, 0.78f, 0.8f), FutureInk = new Color(0.09f, 0.09f, 0.11f), FutureFaint = new Color(0.35f, 0.35f, 0.4f);

        public static void Open(Pawn p, SanctuaryMap s)
        {
            switch (s.Stage(p))
            {
                case 0: Find.WindowStack.Add(new Window_WhiteWorld(Past(p, s), PastPaper, PastInk, PastFaint)); break;
                case 1: Find.WindowStack.Add(new Window_WhiteWorld(Present(p, s), NowPaper, NowInk, NowFaint)); break;
                default: Find.WindowStack.Add(new Window_WhiteWorld(Future(p, s), FuturePaper, FutureInk, FutureFaint)); break;
            }
        }

        /// <summary>
        /// Whether they can actually bear it, tonight. Clicking the brave answer isn't enough: it depends on how they're
        /// holding up (mood), what kind of person they are (nerves, outlook), how hard this trial is, and how many times
        /// they've already broken down in there, because every failure teaches them something about it, as it did Subaru.
        /// </summary>
        public static float Resolve(Pawn p, int stage)
        {
            float c = 0.42f - 0.1f * stage;
            c += 0.35f * (p.needs?.mood?.CurLevel ?? 0.5f);
            TraitDef nerves = DefDatabase<TraitDef>.GetNamedSilentFail("Nerves"), outlook = DefDatabase<TraitDef>.GetNamedSilentFail("NaturalMood");
            if (nerves != null && p.story?.traits?.HasTrait(nerves) == true) c += 0.1f * p.story.traits.DegreeOfTrait(nerves);
            if (outlook != null && p.story?.traits?.HasTrait(outlook) == true) c += 0.05f * p.story.traits.DegreeOfTrait(outlook);
            if (stage == 0 && p.relations?.FamilyByBlood.Any(r => r.Dead) == true) c -= 0.1f;
            if (p.health?.hediffSet?.HasHediff(RZ_SanctuaryDefOf.RZ_TrialExhaustion) == true) c -= 0.15f;
            SanctuaryWorld.Of.failures.TryGetValue(p.thingIDNumber, out int fails);
            c += Mathf.Min(0.3f, 0.08f * fails);
            return Mathf.Clamp(c, 0.05f, 0.85f);
        }

        private static string WithChance(string label, float chance) => label + " " + "RZ_TrialResolve".Translate(chance.ToStringPercent());

        /// <summary>Whatever happened in there, they come out of it on the tomb floor, wrung out.</summary>
        public static void Collapse(Pawn p)
        {
            if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Min(p.needs.rest.CurLevel, 0.15f);
            if (RZ_SanctuaryDefOf.RZ_TrialExhaustion != null)
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_SanctuaryDefOf.RZ_TrialExhaustion) ?? p.health.AddHediff(RZ_SanctuaryDefOf.RZ_TrialExhaustion);
                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            }
        }

        private static Window_WhiteWorld.Node End(string speaker, string text, System.Action act, string label)
        {
            var n = new Window_WhiteWorld.Node { speaker = speaker, text = text };
            n.choices.Add(new Window_WhiteWorld.Choice { label = label, act = act });
            return n;
        }

        // "First off, face your past."
        private static Window_WhiteWorld.Node Past(Pawn p, SanctuaryMap s)
        {
            string childhood = p.story?.Childhood != null ? p.story.Childhood.TitleCapFor(p.gender).ToString() : "RZ_TrialChildhoodNone".Translate().ToString();
            Pawn lost = p.relations?.FamilyByBlood.FirstOrDefault(r => r.Dead);
            string text = "RZ_TrialPast".Translate(p.Named("PAWN"), childhood.Named("CHILDHOOD"));
            if (lost != null) text += "\n\n" + "RZ_TrialPastLost".Translate(p.Named("PAWN"), lost.LabelShort.Named("LOST"));
            if (RBDComponent.IsHolder(p)) text += "\n\n" + "RZ_TrialPastHolder".Translate(p.Named("PAWN"));
            var n = new Window_WhiteWorld.Node { speaker = "RZ_TrialVoice".Translate(), text = text };
            float ch = Resolve(p, 0);
            bool bore = Rand.Chance(ch);
            n.choices.Add(new Window_WhiteWorld.Choice { label = WithChance("RZ_TrialPastAccept".Translate(), ch), next = bore
                ? End(null, "RZ_TrialPastPassed".Translate(p.Named("PAWN")), () => s.TrialPassed(p), "RZ_TrialWake".Translate())
                : End(null, "RZ_TrialFaltered".Translate(p.Named("PAWN")), () => s.TrialFailed(p, 0), "RZ_TrialWake".Translate()) });
            n.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_TrialPastRefuse".Translate(), next = End(null, "RZ_TrialPastFailed".Translate(p.Named("PAWN")), () => s.TrialFailed(p, 0), "RZ_TrialWake".Translate()) });
            return n;
        }

        // "See the unimaginable present." A holder sees the present that went on after each of their deaths, one per trial.
        private static Window_WhiteWorld.Node Present(Pawn p, SanctuaryMap s)
        {
            bool holder = RBDComponent.IsHolder(p);
            int id = p.thingIDNumber;
            if (holder && !s.presentLeft.ContainsKey(id)) s.presentLeft[id] = Mathf.Clamp(RBDComponent.Instance?.loops ?? 1, 1, 3);
            string text;
            Pawn lost = p.relations?.RelatedPawns.FirstOrDefault(r => r.Dead && (p.relations.OpinionOf(r) > 20 || r.relations?.FamilyByBlood.Contains(p) == true));
            if (holder) text = "RZ_TrialPresentHolder".Translate(p.Named("PAWN"), (Mathf.Clamp(RBDComponent.Instance?.loops ?? 1, 1, 3) - s.presentLeft[id] + 1).Named("N"));
            else if (lost != null) text = "RZ_TrialPresentLost".Translate(p.Named("PAWN"), lost.LabelShort.Named("LOST"));
            else text = "RZ_TrialPresent".Translate(p.Named("PAWN"));
            var n = new Window_WhiteWorld.Node { speaker = "RZ_TrialVoice".Translate(), text = text };
            n.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_TrialPresentStay".Translate(), next = End(null, "RZ_TrialPresentFailed".Translate(p.Named("PAWN")), () => s.TrialFailed(p, 1), "RZ_TrialWake".Translate()) });
            System.Action pass = () =>
            {
                if (holder && s.presentLeft.TryGetValue(id, out int left) && left > 1)
                {
                    s.presentLeft[id] = left - 1;
                    Messages.Message("RZ_TrialPresentMore".Translate(p.Named("PAWN"), left - 1), p, MessageTypeDefOf.NeutralEvent, false);
                    return;
                }
                s.TrialPassed(p);
            };
            Window_WhiteWorld.Node after;
            // The Witch of Greed's tea party, and her offer, for one who dies and comes back.
            if (holder && (!s.presentLeft.TryGetValue(id, out int l) || l <= 1) && RZ_IFDefOf.RZ_GreedContract != null && !p.health.hediffSet.HasHediff(RZ_IFDefOf.RZ_GreedContract))
                after = Tea(p, s, pass);
            else if (holder && s.presentLeft.TryGetValue(id, out int more) && more > 1)
                after = End(null, "RZ_TrialPresentOneWorld".Translate(p.Named("PAWN")), pass, "RZ_TrialWake".Translate());
            else after = End(null, "RZ_TrialPresentPassed".Translate(p.Named("PAWN")), pass, "RZ_TrialWake".Translate());
            float ch = Resolve(p, 1);
            if (!Rand.Chance(ch)) after = End(null, "RZ_TrialFaltered".Translate(p.Named("PAWN")), () => s.TrialFailed(p, 1), "RZ_TrialWake".Translate());
            n.choices.Add(new Window_WhiteWorld.Choice { label = WithChance("RZ_TrialPresentLeave".Translate(), ch), next = after });
            return n;
        }

        private static Window_WhiteWorld.Node Tea(Pawn p, SanctuaryMap s, System.Action pass)
        {
            System.Action tea = () => { if (RZ_EchidnaDefOf.RZ_TeaParty != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EchidnaDefOf.RZ_TeaParty); };
            var n = new Window_WhiteWorld.Node { speaker = "Echidna", text = "RZ_TrialTea".Translate(p.Named("PAWN")) };
            n.choices.Add(new Window_WhiteWorld.Choice
            {
                label = "RZ_TrialTeaAccept".Translate(),
                next = End("Echidna", "RZ_TrialTeaAccepted".Translate(p.Named("PAWN")), () => { tea(); IFRoutes.Contract(p); pass(); }, "RZ_TrialWake".Translate()),
            });
            n.choices.Add(new Window_WhiteWorld.Choice
            {
                label = "RZ_TrialTeaRefuse".Translate(),
                next = End("Echidna", "RZ_TrialTeaRefused".Translate(p.Named("PAWN")), () => { tea(); s.Revoke(p); }, "RZ_TrialWake".Translate()),
            });
            return n;
        }

        // "Face the impending disaster." Echidna shows only the bad ones, until Minerva puts a stop to it.
        private static Window_WhiteWorld.Node Future(Pawn p, SanctuaryMap s)
        {
            string text = "RZ_TrialFuture".Translate(p.Named("PAWN"));
            if (Rand.Chance(0.5f)) text += "\n\n" + "RZ_TrialMinerva".Translate(p.Named("PAWN"));
            var n = new Window_WhiteWorld.Node { speaker = "RZ_TrialVoice".Translate(), text = text };
            float ch = Resolve(p, 2);
            bool bore = Rand.Chance(ch);
            n.choices.Add(new Window_WhiteWorld.Choice { label = WithChance("RZ_TrialFutureOn".Translate(), ch), next = bore
                ? End(null, "RZ_TrialFuturePassed".Translate(p.Named("PAWN")), () => s.TrialPassed(p), "RZ_TrialWake".Translate())
                : End(null, "RZ_TrialFaltered".Translate(p.Named("PAWN")), () => s.TrialFailed(p, 2), "RZ_TrialWake".Translate()) });
            n.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_TrialFutureBack".Translate(), next = End(null, "RZ_TrialFutureFailed".Translate(p.Named("PAWN")), () => s.TrialFailed(p, 2), "RZ_TrialWake".Translate()) });
            return n;
        }
    }

    /// <summary>Echidna's body, in the room at the back of the tomb, and the spells that hold the barrier up.</summary>
    public class Building_EchidnaCoffin : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 600;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            SanctuaryMap s = SanctuaryMap.Of(Map);
            if (s == null || !s.barrierUp) yield break;
            if (!s.trialsDone) { yield return new FloatMenuOption("RZ_CoffinSealed".Translate(), null); yield break; }
            yield return Opt(p, "RZ_CoffinSever".Translate());
        }

        public override void Use(Pawn p, int mode)
        {
            SanctuaryMap s = SanctuaryMap.Of(Map);
            if (s == null || !s.trialsDone) return;
            if (FxManager.On) FxManager.Add(Map, new FxWaves { at = DrawPos, col = new Color(0.8f, 0.85f, 1f), radius = 10f, count = 4 });
            s.BarrierDown(p);
        }
    }

    /// <summary>The crystal in the white laboratory, and Ryuzu Meyer asleep inside it: the barrier's other heart.</summary>
    public class Building_RyuzuCrystal : Building_TowerFeature
    {
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return new FloatMenuOption("RZ_CrystalLook".Translate(), null); }
    }

    // ───────────────────────── Building the place ─────────────────────────

    public class GenStep_Sanctuary : GenStep
    {
        public override int SeedPart => 73514219;

        private static ThingDef D(string n) => DefDatabase<ThingDef>.GetNamedSilentFail(n);
        private static TerrainDef T(string n) => DefDatabase<TerrainDef>.GetNamedSilentFail(n);

        public override void Generate(Map map, GenStepParams parms)
        {
            SanctuaryMap s = SanctuaryMap.Of(map);
            IntVec3 c = map.Center;
            float R = Mathf.Min(map.Size.x, map.Size.z) / 2f - 16f;
            bool free = map.Parent is WorldObject_Sanctuary w && w.liberated;
            if (s != null) { s.active = true; s.center = c; s.radius = R; s.barrierUp = !free; s.trialsDone = free; s.rabbitsCame = free; s.arrivalLetter = free; }
            TerrainDef soil = T("Soil") ?? TerrainDefOf.Soil, rich = T("SoilRich") ?? soil, path = T("PackedDirt") ?? T("Gravel") ?? soil;
            int seed = Rand.Range(0, 99999);
            foreach (IntVec3 cell in map.AllCells)
            {
                float n = Mathf.PerlinNoise(cell.x * 0.06f + seed, cell.z * 0.06f + seed * 0.3f);
                map.terrainGrid.SetTerrain(cell, n > 0.68f ? rich : soil);
            }
            IntVec3 tomb = c + new IntVec3(0, 0, 54), lab = c + new IntVec3(58, 0, 6);
            // Paths: from the south gate up through the village to the tomb, and off east to the laboratory.
            for (int z = -44; z <= 50; z++) Paint(map, c + new IntVec3(0, 0, z), path, 1);
            for (int x = 0; x <= 52; x++) Paint(map, c + new IntVec3(x, 0, 6), path, 0);
            Forest(map, c, tomb, lab);
            Fence(map, c, 41f);
            Cathedral(map, c + new IntVec3(0, 0, -14));
            foreach (float a in new[] { 40f, 90f, 140f, 220f, 270f, 320f }) Hut(map, c + IntVec3.FromVector3(FxMath.Dir(a) * 26f), Rand.Chance(0.5f));
            Field(map, c + new IntVec3(12, 0, 10), "Plant_Potato");
            Field(map, c + new IntVec3(-16, 0, 12), "Plant_Corn");
            Tomb(map, tomb, s, free);
            Lab(map, lab, free);
            People(map, c, lab, s, free);
        }

        private static void Paint(Map map, IntVec3 at, TerrainDef t, int half)
        {
            for (int dx = -half; dx <= half; dx++)
            {
                IntVec3 x = at + new IntVec3(dx, 0, 0);
                if (x.InBounds(map)) map.terrainGrid.SetTerrain(x, t);
            }
        }

        private static void Forest(Map map, IntVec3 c, IntVec3 tomb, IntVec3 lab)
        {
            ThingDef[] trees = { D("Plant_TreeOak"), D("Plant_TreePoplar"), D("Plant_TreePine"), D("Plant_TreeBirch") };
            ThingDef grass = D("Plant_Grass"), tall = D("Plant_TallGrass"), bush = D("Plant_Brambles") ?? D("Plant_Bush");
            List<ThingDef> tr = trees.Where(t => t != null).ToList();
            TerrainDef path = T("PackedDirt");
            foreach (IntVec3 cell in map.AllCells)
            {
                if (path != null && cell.GetTerrain(map) == path) continue;
                float d = cell.DistanceTo(c);
                bool clearing = d < 44f || cell.InHorDistOf(tomb, 13f) || cell.InHorDistOf(lab, 11f);
                ThingDef pick = null;
                if (!clearing && tr.Count > 0 && Rand.Chance(0.22f)) pick = tr.RandomElement();
                else if (!clearing && bush != null && Rand.Chance(0.05f)) pick = bush;
                else if (grass != null && Rand.Chance(clearing ? 0.25f : 0.45f)) pick = Rand.Chance(0.2f) && tall != null ? tall : grass;
                if (pick == null) continue;
                var plant = (Plant)ThingMaker.MakeThing(pick);
                plant.Growth = Rand.Range(0.4f, 1f);
                GenSpawn.Spawn(plant, cell, map);
            }
        }

        private static void Clear(Map map, CellRect r)
        {
            foreach (IntVec3 x in r.Cells)
                if (x.InBounds(map))
                    foreach (Thing t in x.GetThingList(map).Where(t => t is Plant || t.def.category == ThingCategory.Building).ToList()) t.Destroy();
        }

        private static void Wall(Map map, IntVec3 x, ThingDef stuff)
        {
            ThingDef wall = ThingDefOf.Wall;
            if (!x.InBounds(map) || wall == null) return;
            GenSpawn.Spawn(ThingMaker.MakeThing(wall, stuff), x, map, WipeMode.Vanish);
        }

        private static void Door(Map map, IntVec3 x, ThingDef stuff)
        {
            if (!x.InBounds(map)) return;
            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Door, stuff), x, map, WipeMode.Vanish);
        }

        private static Thing Put(Map map, ThingDef def, IntVec3 at, ThingDef stuff = null, Rot4? rot = null)
        {
            if (def == null || !at.InBounds(map)) return null;
            return GenSpawn.Spawn(ThingMaker.MakeThing(def, def.MadeFromStuff ? (stuff ?? GenStuff.DefaultStuffFor(def)) : null), at, map, rot ?? Rot4.North, WipeMode.Vanish);
        }

        private static void Fence(Map map, IntVec3 c, float r)
        {
            ThingDef fence = D("Fence");
            ThingDef stone = D("BlocksGranite") ?? ThingDefOf.WoodLog;
            foreach (IntVec3 x in GenRadial.RadialCellsAround(c, r + 0.5f, true))
            {
                if (x.DistanceTo(c) < r - 0.5f || !x.InBounds(map)) continue;
                float a = TowerHalls.AnglePublic(c, x);
                if (TowerHalls.AngDistPublic(a, 180f) < 3.5f || TowerHalls.AngDistPublic(a, 0f) < 2.8f || TowerHalls.AngDistPublic(a, 90f - Mathf.Atan2(6f, r) * Mathf.Rad2Deg) < 2.8f) continue;
                if (fence != null) Put(map, fence, x, ThingDefOf.WoodLog);
            }
            // The old stone gate at the entrance: two pillars either side of the way in.
            ThingDef column = D("Column");
            foreach (int sx in new[] { -3, 3 }) Put(map, column, c + new IntVec3(sx, 0, -(int)r), stone);
        }

        /// <summary>A villager's cottage: plain wooden walls, a plank floor, a full roof, a bed against the back wall,
        /// a table and a torch. Poor, but whole.</summary>
        private static void Hut(Map map, IntVec3 at, bool wide)
        {
            int hw = wide ? 3 : 2, hh = 3;
            var rect = CellRect.FromLimits(at.x - hw, at.z - hh, at.x + hw, at.z + hh);
            if (!rect.ExpandedBy(1).FullyContainedWithin(new CellRect(0, 0, map.Size.x, map.Size.z))) return;
            Clear(map, rect.ExpandedBy(1));
            ThingDef wood = ThingDefOf.WoodLog;
            TerrainDef floor = T("WoodPlankFloor") ?? T("PackedDirt");
            foreach (IntVec3 x in rect.Cells)
            {
                map.roofGrid.SetRoof(x, RoofDefOf.RoofConstructed);
                if (floor != null) map.terrainGrid.SetTerrain(x, floor);
                bool edge = x.x == rect.minX || x.x == rect.maxX || x.z == rect.minZ || x.z == rect.maxZ;
                if (!edge) continue;
                if (x.z == rect.minZ && x.x == at.x) { Door(map, x, wood); continue; }
                Wall(map, x, wood);
            }
            // The step outside the door, so nothing grows across the way in.
            IntVec3 step = new IntVec3(at.x, 0, rect.minZ - 1);
            if (step.InBounds(map)) map.terrainGrid.SetTerrain(step, T("PackedDirt") ?? TerrainDefOf.Soil);
            Put(map, ThingDefOf.Bed, new IntVec3(rect.minX + 1, 0, rect.maxZ - 1), wood, Rot4.South);
            if (wide) Put(map, D("EndTable"), new IntVec3(rect.minX + 2, 0, rect.maxZ - 1), wood);
            Put(map, D("Table1x2c"), new IntVec3(rect.maxX - 1, 0, at.z), wood, Rot4.North);
            if (wide) Put(map, D("DiningChair"), new IntVec3(rect.maxX - 2, 0, at.z), wood, Rot4.East);
            Put(map, D("TorchLamp"), new IntVec3(rect.minX + 1, 0, rect.minZ + 1));
        }

        /// <summary>The big building where the Arlam villagers were kept: stone, benches in rows, an altar at the end.</summary>
        private static void Cathedral(Map map, IntVec3 at)
        {
            var rect = CellRect.FromLimits(at.x - 5, at.z - 6, at.x + 5, at.z + 6);
            Clear(map, rect);
            ThingDef stone = D("BlocksGranite") ?? ThingDefOf.WoodLog;
            TerrainDef floor = T("TileGranite") ?? T("FlagstoneGranite");
            foreach (IntVec3 x in rect.Cells)
            {
                map.roofGrid.SetRoof(x, RoofDefOf.RoofConstructed);
                if (floor != null) map.terrainGrid.SetTerrain(x, floor);
                bool edge = x.x == rect.minX || x.x == rect.maxX || x.z == rect.minZ || x.z == rect.maxZ;
                if (!edge) continue;
                if (x.z == rect.minZ && x.x == at.x) { Door(map, x, ThingDefOf.WoodLog); continue; }
                Wall(map, x, stone);
            }
            ThingDef chair = D("DiningChair");
            for (int z = at.z - 4; z <= at.z + 2; z += 2)
                foreach (int x in new[] { at.x - 3, at.x - 2, at.x + 2, at.x + 3 })
                    Put(map, chair, new IntVec3(x, 0, z), ThingDefOf.WoodLog, Rot4.North);
            Put(map, D("Table1x2c"), at + new IntVec3(0, 0, 4), stone);
            Put(map, D("TorchLamp"), at + new IntVec3(-4, 0, 5));
            Put(map, D("TorchLamp"), at + new IntVec3(4, 0, 5));
        }

        private static void Field(Map map, IntVec3 at, string crop)
        {
            ThingDef plant = D(crop) ?? D("Plant_Potato");
            if (plant == null) return;
            var rect = CellRect.CenteredOn(at, 3, 2);
            Clear(map, rect);
            foreach (IntVec3 x in rect.Cells)
            {
                if (!x.InBounds(map)) continue;
                map.terrainGrid.SetTerrain(x, T("SoilRich") ?? TerrainDefOf.Soil);
                var p = (Plant)ThingMaker.MakeThing(plant);
                p.Growth = Rand.Range(0.2f, 0.8f);
                GenSpawn.Spawn(p, x, map);
            }
        }

        /// <summary>The Witches' Graveyard: a stone tomb, its great room with the circle where the trials are taken, and
        /// behind a sealed wall, the room where Echidna lies.</summary>
        private static void Tomb(Map map, IntVec3 at, SanctuaryMap s, bool free)
        {
            var rect = CellRect.FromLimits(at.x - 7, at.z - 6, at.x + 7, at.z + 6);
            Clear(map, rect.ExpandedBy(1));
            ThingDef stone = D("BlocksSlate") ?? D("BlocksGranite") ?? ThingDefOf.WoodLog;
            TerrainDef floor = T("FlagstoneSlate") ?? T("TileGranite");
            int wallZ = at.z + 2;
            foreach (IntVec3 x in rect.Cells)
            {
                map.roofGrid.SetRoof(x, RoofDefOf.RoofConstructed);
                if (floor != null) map.terrainGrid.SetTerrain(x, floor);
                bool edge = x.x == rect.minX || x.x == rect.maxX || x.z == rect.minZ || x.z == rect.maxZ;
                if (edge)
                {
                    if (x.z == rect.minZ && Mathf.Abs(x.x - at.x) <= 1) continue;   // the open way in
                    Wall(map, x, stone);
                }
                else if (x.z == wallZ && !(free && Mathf.Abs(x.x - at.x) <= 1))
                {
                    Wall(map, x, stone);
                    if (Mathf.Abs(x.x - at.x) <= 1) s?.seal.Add(x);
                }
            }
            if (s != null) { s.tombX0 = rect.minX; s.tombZ0 = rect.minZ; s.tombX1 = rect.maxX; s.tombZ1 = rect.maxZ; }
            Put(map, RZ_SanctuaryDefOf.RZ_TrialCircle, at + new IntVec3(0, 0, -2));
            Put(map, RZ_SanctuaryDefOf.RZ_EchidnaCoffin, at + new IntVec3(0, 0, 4));
            Put(map, D("TorchLamp"), at + new IntVec3(-3, 0, -8));
            Put(map, D("TorchLamp"), at + new IntVec3(3, 0, -8));
        }

        /// <summary>Echidna's laboratory, deep in the trees: white walls that never weather, and the crystal.</summary>
        private static void Lab(Map map, IntVec3 at, bool free)
        {
            var rect = CellRect.FromLimits(at.x - 5, at.z - 4, at.x + 5, at.z + 4);
            Clear(map, rect.ExpandedBy(1));
            ThingDef marble = D("BlocksMarble") ?? D("BlocksGranite") ?? ThingDefOf.WoodLog;
            TerrainDef floor = T("TileMarble") ?? T("FlagstoneMarble");
            foreach (IntVec3 x in rect.Cells)
            {
                map.roofGrid.SetRoof(x, RoofDefOf.RoofConstructed);
                if (floor != null) map.terrainGrid.SetTerrain(x, floor);
                bool edge = x.x == rect.minX || x.x == rect.maxX || x.z == rect.minZ || x.z == rect.maxZ;
                if (!edge) continue;
                if (x.x == rect.minX && x.z == at.z) { Door(map, x, marble); continue; }
                Wall(map, x, marble);
            }
            if (!free) Put(map, RZ_SanctuaryDefOf.RZ_RyuzuCrystal, at);
        }

        private static Faction Locals => Faction.OfAncients;

        private static Pawn Make(string first, string last, Gender g, float age, XenotypeDef xeno)
        {
            var req = new PawnGenerationRequest(PawnKindDefOf.Villager, Locals, fixedGender: g, fixedBiologicalAge: age, fixedChronologicalAge: age,
                canGeneratePawnRelations: false, forceGenerateNewPawn: true, forcedXenotype: ModsConfig.BiotechActive ? (xeno ?? XenotypeDefOf.Baseliner) : null);
            Pawn p = PawnGenerator.GeneratePawn(req);
            if (first != null) p.Name = new NameTriple(first, first, last ?? "");
            return p;
        }

        /// <summary>The half-bloods who live here, Garfiel at their gate, and the Ryuzus who keep the place.</summary>
        private static void People(Map map, IntVec3 c, IntVec3 lab, SanctuaryMap s, bool free)
        {
            var locals = new List<Pawn>();
            string[] folk = { "RZ_X_CatFolk", "RZ_X_DogFolk", "RZ_X_WolfFolk", "RZ_X_PigFolk", "RZ_X_LeopardHalfbeast", "RZ_X_Elf" };
            for (int i = 0; i < 5; i++)
            {
                XenotypeDef x = DefDatabase<XenotypeDef>.GetNamedSilentFail(folk.RandomElement());
                Pawn p = Make(null, null, Rand.Bool ? Gender.Male : Gender.Female, Rand.Range(16f, 60f), x);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(c, map, 18), map);
                locals.Add(p);
                s?.residents.Add(p);
            }
            if (free)
            {
                if (Locals != null) LordMaker.MakeNewLord(Locals, new LordJob_DefendPoint(c, 28f, 30f, false, false), map, locals);
                return;
            }
            Pawn garf = Make("Garfiel", "Tinzel", Gender.Male, 14f, DefDatabase<XenotypeDef>.GetNamedSilentFail("RZ_X_TigerHalfbeast"));
            if (garf.story != null) garf.story.HairColor = new Color(0.95f, 0.85f, 0.45f);
            if (garf.skills != null) garf.skills.GetSkill(SkillDefOf.Melee).Level = 15;
            GenSpawn.Spawn(garf, CellFinder.RandomClosewalkCellNear(c + new IntVec3(0, 0, -36), map, 3), map);
            locals.Add(garf);
            if (s != null) { s.garfiel = garf; s.residents.Add(garf); }
            foreach (string n in new[] { "Alma", "Delma", "Shima" })
            {
                Pawn r = Make("Ryuzu", n, Gender.Female, 14f, null);
                r.Name = new NameTriple("Ryuzu", n, "Meyer");
                if (r.story != null) r.story.HairColor = new Color(0.95f, 0.65f, 0.72f);
                if (RZ_EchidnaDefOf.RZ_RyuzuCopy != null) r.health.AddHediff(RZ_EchidnaDefOf.RZ_RyuzuCopy);
                GenSpawn.Spawn(r, CellFinder.RandomClosewalkCellNear(n == "Shima" ? lab + IntVec3.West * 8 : c, map, 6), map);
                locals.Add(r);
                if (n == "Shima" && s != null) s.shima = r;
            }
            if (Locals != null && locals.Count > 0)
                LordMaker.MakeNewLord(Locals, new LordJob_DefendPoint(c, 28f, 30f, false, false), map, locals);
        }
    }

    /// <summary>
    /// Garfiel, berserk on smelling the Witch: hostile to the colony's people and nobody else. Without this, a berserk
    /// pawn is hostile to everyone, so the whole village turned on him the moment he lost his temper.
    /// </summary>
    public static class GarfielRage
    {
        public static Pawn angry;
        public static bool Ours(Thing t) => t is Pawn p ? p.Faction == Faction.OfPlayer || p.HostFaction == Faction.OfPlayer : t?.Faction == Faction.OfPlayer;
    }

    [HarmonyLib.HarmonyPatch(typeof(Verse.AI.MentalState_Berserk), nameof(Verse.AI.MentalState_Berserk.ForceHostileTo), new[] { typeof(Thing) })]
    public static class Patch_GarfielRageThing
    {
        public static void Postfix(Verse.AI.MentalState_Berserk __instance, Thing t, ref bool __result)
        {
            if (GarfielRage.angry != null && __instance.pawn == GarfielRage.angry) __result = GarfielRage.Ours(t);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Verse.AI.MentalState_Berserk), nameof(Verse.AI.MentalState_Berserk.ForceHostileTo), new[] { typeof(Faction) })]
    public static class Patch_GarfielRageFaction
    {
        public static void Postfix(Verse.AI.MentalState_Berserk __instance, Faction f, ref bool __result)
        {
            if (GarfielRage.angry != null && __instance.pawn == GarfielRage.angry) __result = f == Faction.OfPlayer;
        }
    }

    /// <summary>The snow that falls on the Sanctuary once the barrier is gone: forced, and cold enough to stay.</summary>
    public class GameCondition_SanctuarySnow : GameCondition
    {
        private static WeatherDef snow;
        public override WeatherDef ForcedWeather() => snow ??= DefDatabase<WeatherDef>.GetNamedSilentFail("SnowHard") ?? DefDatabase<WeatherDef>.GetNamedSilentFail("SnowGentle");
        public override float TemperatureOffset() => -Mathf.Lerp(0f, 22f, Mathf.Clamp01(TicksPassed / 2500f));
    }
}
