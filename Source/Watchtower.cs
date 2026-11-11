using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // The Pleiades Watchtower, in the Augria Sand Dunes.
    //  - On the world map it's a mirage: it shimmers into view somewhere in the deep desert, stays a week, and is gone,
    //    to turn up again somewhere else later. Conquer it and it stays for good.
    //  - The dunes: miasma that drives travellers mad, Hungry Horse Kings, a flower field at the tower's foot that is
    //    really a herd of Courtesan Bears, and Sand Time: space folds around the tower so it never comes any closer,
    //    except during the sandstorms. Magic-cancelling magic (Beatrice's) shatters it; Clairvoyance reads the rift.
    //    Shaula snipes at anyone who crosses, from the balcony, her "master" included: Master can't die, after all.
    //  - Inside (a pocket of space bigger than the tower): Celaeno, the sand-floored hall; Alcyone, Shaula's floor,
    //    with the Green Room; Taygeta, the star exam and then the library of Books of the Dead; Electra, Reid's exam;
    //    Maia, the summit, Volcanica's exam; Asterope, the basement, and the Sand Palace with its seven doors.
    // See TowerInterior.cs for everything inside.

    [DefOf]
    public static class RZ_TowerDefOf
    {
        public static WorldObjectDef RZ_PleiadesWatchtower;
        public static MapGeneratorDef RZ_AugriaDunes;
        public static ThingDef RZ_PleiadesTowerBase;
        public static ThingDef RZ_TowerGate;
        public static ThingDef RZ_TowerFoot;
        public static HediffDef RZ_FlowerMimicry;
        public static HediffDef RZ_SandBlinded;
        public static HediffDef RZ_MaiaExaminer;
        public static HediffDef RZ_CovenantSummon;
        static RZ_TowerDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_TowerDefOf));
    }

    // ───────────────────────── The world: a mirage ─────────────────────────

    public class WorldObject_Watchtower : MapParent
    {
        public int vanishAt = -1;
        public bool conquered, taygeta, electra;
        public string administrator;

        public override MapGeneratorDef MapGeneratorDef => RZ_TowerDefOf.RZ_AugriaDunes;

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (conquered || HasMap || vanishAt < 0 || Find.TickManager.TicksGame < vanishAt) return;
            if (Find.WorldObjects.Caravans.Any(c => c.IsPlayerControlled && c.Tile == Tile)) return;
            Messages.Message("RZ_TowerVanished".Translate(), MessageTypeDefOf.NeutralEvent, false);
            WatchtowerWorld.Of?.Vanished();
            Destroy();
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(caravan)) yield return o;
            if (HasMap) yield break;
            yield return new FloatMenuOption("RZ_ApproachTower".Translate(), () => caravan.pather.StartPath(Tile, new CaravanArrivalAction_Watchtower(this), true));
        }

        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            alsoRemoveWorldObject = false;
            return Map != null && !Map.mapPawns.AnyPawnBlockingMapRemoval;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string add = conquered ? "RZ_TowerConquered".Translate(administrator ?? "?").ToString()
                : vanishAt > 0 ? "RZ_TowerMirage".Translate((vanishAt - Find.TickManager.TicksGame).ToStringTicksToPeriod()).ToString() : null;
            return add == null ? s : (s.NullOrEmpty() ? add : s + "\n" + add);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref vanishAt, "vanishAt", -1);
            Scribe_Values.Look(ref conquered, "conquered");
            Scribe_Values.Look(ref taygeta, "taygeta");
            Scribe_Values.Look(ref electra, "electra");
            Scribe_Values.Look(ref administrator, "administrator");
        }
    }

    public class CaravanArrivalAction_Watchtower : CaravanArrivalAction
    {
        private WorldObject_Watchtower tower;

        public CaravanArrivalAction_Watchtower() { }
        public CaravanArrivalAction_Watchtower(WorldObject_Watchtower t) { tower = t; }

        public override string Label => "RZ_ApproachTower".Translate();
        public override string ReportString => "RZ_ApproachingTower".Translate();

        public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile) =>
            tower != null && !tower.Destroyed && tower.Tile == destinationTile;

        public override void Arrived(Caravan caravan)
        {
            WorldObject_Watchtower t = tower;
            LongEventHandler.QueueLongEvent(() =>
            {
                Map map = Watchtower.MapFor(t);
                Pawn first = caravan.PawnsListForReading.FirstOrDefault();
                CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge, CaravanDropInventoryMode.DoNotDrop, true, c => c.x < TowerLayout.InteriorX - 20);
                Find.LetterStack.ReceiveLetter("RZ_DunesArriveLabel".Translate(), "RZ_DunesArrive".Translate(), LetterDefOf.ThreatBig, first);
            }, "GeneratingMap", false, null);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref tower, "tower");
        }
    }

    /// <summary>Where and when the tower shows itself next.</summary>
    public class WatchtowerWorld : WorldComponent
    {
        public int nextAppear = -1;

        public WatchtowerWorld(World world) : base(world) { }
        public static WatchtowerWorld Of => Find.World?.GetComponent<WatchtowerWorld>();

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 1234 || !RZMod.Settings.watchtower) return;
            if (nextAppear < 0) nextAppear = Mathf.Max(now, 30 * GenDate.TicksPerDay) + Rand.Range(0, 10 * GenDate.TicksPerDay);
            if (now < nextAppear || Find.WorldObjects.AllWorldObjects.Any(o => o is WorldObject_Watchtower)) return;
            if (!TryAppear()) nextAppear = now + 10 * GenDate.TicksPerDay;
        }

        public void Vanished() => nextAppear = Find.TickManager.TicksGame + Rand.Range(10 * GenDate.TicksPerDay, 25 * GenDate.TicksPerDay);

        public bool TryAppear()
        {
            Map home = OdysseyWorld.SurfaceHome();   // never somewhere in orbit
            if (home == null) return false;
            PlanetTile root = home.Tile;
            PlanetTile found = PlanetTile.Invalid;
            foreach (string biome in new[] { "ExtremeDesert", "Desert", "AridShrubland" })
            {
                if (TileFinder.TryFindPassableTileWithTraversalDistance(root, 6, 70, out PlanetTile t,
                        x => Find.WorldGrid[x].PrimaryBiome?.defName == biome && !Find.WorldObjects.AnyWorldObjectAt(x), false, TileFinderMode.Random, false, false))
                { found = t; break; }
            }
            if (!found.Valid) return false;
            var tower = (WorldObject_Watchtower)WorldObjectMaker.MakeWorldObject(RZ_TowerDefOf.RZ_PleiadesWatchtower);
            tower.Tile = found;
            tower.vanishAt = Find.TickManager.TicksGame + 7 * GenDate.TicksPerDay;
            Find.WorldObjects.Add(tower);
            Find.LetterStack.ReceiveLetter("RZ_TowerAppearsLabel".Translate(), "RZ_TowerAppears".Translate(), LetterDefOf.PositiveEvent, new LookTargets(tower));
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextAppear, "nextAppear", -1);
        }
    }

    // ───────────────────────── The dunes ─────────────────────────

    public class GenStep_AugriaDunes : GenStep
    {
        public override int SeedPart => 61842733;

        public override void Generate(Map map, GenStepParams parms)
        {
            TerrainDef sand = DefDatabase<TerrainDef>.GetNamedSilentFail("Sand") ?? TerrainDefOf.Sand;
            TerrainDef soft = DefDatabase<TerrainDef>.GetNamedSilentFail("SoftSand") ?? sand;
            TerrainDef soil = DefDatabase<TerrainDef>.GetNamedSilentFail("Soil") ?? sand;
            IntVec3 c = TowerLayout.DunesCenter;
            if (map.Size.x < TowerLayout.MapSize || map.Size.z < TowerLayout.MapSize) c = map.Center;
            int seed = Rand.Range(0, 99999);
            foreach (IntVec3 cell in map.AllCells)
            {
                if (TowerLayout.Inside(cell)) continue;
                float d = cell.DistanceTo(c);
                float n = Mathf.PerlinNoise(cell.x * 0.045f + seed, cell.z * 0.045f + seed * 0.37f);
                map.terrainGrid.SetTerrain(cell, d > 21f && d < 41f && !Watchtower.UnderTower(c, cell) ? soil : n > 0.55f ? soft : sand);
            }
            // The tower.
            Thing tower = ThingMaker.MakeThing(RZ_TowerDefOf.RZ_PleiadesTowerBase);
            GenSpawn.Spawn(tower, c, map, Rot4.North);
            Thing gate = ThingMaker.MakeThing(RZ_TowerDefOf.RZ_TowerGate);
            GenSpawn.Spawn(gate, c + new IntVec3(0, 0, -12), map, Rot4.North);
            // The great arches come down either side of the rotunda.
            if (RZ_TowerDefOf.RZ_TowerFoot != null)
                foreach (int sx in new[] { -1, 1 })
                    for (int dx = 18; dx <= 21; dx++)
                        for (int dz = -11; dz <= -8; dz++)
                        {
                            IntVec3 at = c + new IntVec3(sx * dx, 0, dz);
                            if (at.InBounds(map)) GenSpawn.Spawn(ThingMaker.MakeThing(RZ_TowerDefOf.RZ_TowerFoot), at, map);
                        }
            // The flower field at its foot: real flowers, and the bears that pass for them.
            ThingDef[] flowers = { DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Rose"), DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Daylily"), DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Grass") };
            // A full ring round the tower, wide enough that the tower stands inside it rather than cutting through it.
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, 39.5f, false))
            {
                if (!cell.InBounds(map) || cell.DistanceTo(c) < 22.5f || Watchtower.UnderTower(c, cell) || !cell.Standable(map) || !Rand.Chance(0.55f)) continue;
                ThingDef f = flowers.Where(x => x != null).RandomElementWithFallback();
                if (f == null) break;
                var plant = (Plant)ThingMaker.MakeThing(f);
                plant.Growth = 1f;
                GenSpawn.Spawn(plant, cell, map);
            }
            PawnKindDef bearKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_CourtesanBear");
            if (bearKind != null)
                for (int i = 0; i < 9; i++)
                {
                    IntVec3 at = CellFinder.RandomClosewalkCellNear(c + IntVec3.FromVector3(FxMath.Dir(Rand.Range(95f, 265f)) * Rand.Range(25f, 37f)), map, 2);
                    Pawn b = PawnGenerator.GeneratePawn(bearKind, null);
                    GenSpawn.Spawn(b, at, map);
                    if (RZ_TowerDefOf.RZ_FlowerMimicry != null) b.health.AddHediff(RZ_TowerDefOf.RZ_FlowerMimicry);
                }
            // Sand Earthworms lurk under the open dunes.
            PawnKindDef worm = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_SandEarthworm");
            if (worm != null)
                for (int i = 0; i < Rand.RangeInclusive(1, 2); i++)
                {
                    IntVec3 at = CellFinder.RandomClosewalkCellNear(new IntVec3(Rand.Range(15, DunesZones.EastX - 15), 0, Rand.Range(20, DunesZones.WallZ0 - 20)), map, 6);
                    if (!at.InBounds(map) || TowerLayout.Inside(at)) continue;
                    GenSpawn.Spawn(PawnGenerator.GeneratePawn(worm, null), at, map);
                }
            PawnKindDef horse = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_HungryHorseKing");
            if (horse != null)
                for (int i = 0; i < Rand.RangeInclusive(1, 2); i++)
                {
                    // Out in the dunes, before Sand Time.
                    IntVec3 at = CellFinder.RandomClosewalkCellNear(new IntVec3(Rand.Range(15, DunesZones.EastX - 15), 0, Rand.Range(20, DunesZones.WallZ0 - 20)), map, 6);
                    if (!at.InBounds(map) || TowerLayout.Inside(at)) continue;
                    Pawn h = PawnGenerator.GeneratePawn(horse, null);
                    GenSpawn.Spawn(h, at, map);
                    h.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                }
            AugriaMap.Of(map)?.Init(c);
            if (c == TowerLayout.DunesCenter)
            {
                DunesZones.Build(map, AugriaMap.Of(map));
                TowerBuilder.Build(map);
                // (The Sand Palace is reached by falling: unravel Sand Time from the flower field, and the ground goes.)
                TowerBuilder.Fog(map);
            }
        }
    }

    /// <summary>The dunes around the tower: Sand Time, the miasma, the flower field, and Shaula on the balcony.</summary>
    public class AugriaMap : MapComponent
    {
        public bool active;
        public IntVec3 center;
        public bool barrierBroken;
        public bool zones, crossed;
        public int riftReadUntil = -1;
        public int nextStorm = -1, stormEnds = -1;
        public bool masterSeen;
        private int nextShot = -1, aimAt = -1;
        private Pawn aimTarget;
        private int lastPushMsg = -99999, shaulaCheck = -1;
        private bool shaulaAway;
        private HashSet<Pawn> through = new HashSet<Pawn>();
        public List<Pawn> punish = new List<Pawn>();

        public const float BarrierRadius = 42f;

        public AugriaMap(Map map) : base(map) { }
        public static AugriaMap Of(Map map) => map?.GetComponent<AugriaMap>();

        public bool Storm => Find.TickManager.TicksGame < stormEnds;
        public bool Open => barrierBroken || Storm || Find.TickManager.TicksGame < riftReadUntil;
        private bool Conquered => (map.Parent as WorldObject_Watchtower)?.conquered == true;

        public void AllowThrough(Pawn p) { if (p != null) through.Add(p); }

        public void Init(IntVec3 c)
        {
            active = true;
            center = c;
            nextStorm = Find.TickManager.TicksGame + Rand.Range(3000, 9000);
        }

        public override void MapComponentTick()
        {
            if (!active) return;
            int now = Find.TickManager.TicksGame;
            if (now % 30 != 7) return;
            // Sand Time: a sandstorm comes every few hours, and only then does the fold in space have a gap.
            if (!barrierBroken && !Conquered)
            {
                if (now >= nextStorm && now >= stormEnds)
                {
                    stormEnds = now + 2500;
                    nextStorm = now + Rand.Range(9000, 15000);
                    if (zones) DunesZones.Relocate(map);
                    Messages.Message("RZ_SandTimeStorm".Translate(), new TargetInfo(center, map), MessageTypeDefOf.NeutralEvent, false);
                }
                if (Storm) StormTick();
            }
            List<Pawn> mine = map.mapPawns.FreeColonistsSpawned.Where(p => !TowerLayout.Inside(p.Position)).ToList();
            if (!barrierBroken && !Conquered && !zones) Barrier(mine, now);
            if (zones && Open && !Conquered) DunesZones.Birds(map, this, now);
            if (now % 2500 == 7) Miasma(mine);
            Bears(mine);
            Shaula(mine, now);
        }

        private void StormTick()
        {
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
                if (p.RaceProps.IsFlesh && RZ_TowerDefOf.RZ_SandBlinded != null && !p.Position.Roofed(map) && !TowerLayout.Inside(p.Position))
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_TowerDefOf.RZ_SandBlinded) ?? p.health.AddHediff(RZ_TowerDefOf.RZ_SandBlinded);
                    HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
                    if (d != null) d.ticksToDisappear = 120;
                }
            if (!FxManager.On) return;
            CellRect view = Find.CameraDriver.CurrentViewRect;
            if (Find.CurrentMap != map) return;
            for (int k = 0; k < 4; k++)
            {
                IntVec3 cell = view.RandomCell;
                // The storm is outside. Inside the tower (another fold of space) there's no sand in the air.
                if (TowerLayout.Inside(cell) || (cell.InBounds(map) && cell.Roofed(map))) continue;
                FxManager.Add(map, new FxMist { at = cell.ToVector3Shifted(), radius = Rand.Range(3f, 6f), col = new Color(0.86f, 0.72f, 0.48f, 0.45f), puffs = 10, life = 3f });
            }
        }

        private void Barrier(List<Pawn> mine, int now)
        {
            foreach (Pawn p in mine)
            {
                if (p.Downed) continue;
                float d = p.Position.DistanceTo(center);
                if (d > BarrierRadius + 12f) { through.Remove(p); continue; }
                if (d >= BarrierRadius || through.Contains(p)) continue;
                if (Open) { through.Add(p); continue; }
                // Space folds: however far they walk, the tower comes no closer.
                Vector3 dir = (p.Position - center).ToVector3();
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                IntVec3 back = center + IntVec3.FromVector3(dir.normalized * (BarrierRadius + 4f));
                if (!back.InBounds(map) || !back.Standable(map)) back = CellFinder.RandomClosewalkCellNear(back.ClampInsideMap(map), map, 4);
                p.Position = back;
                p.Notify_Teleported(true, false);
                if (FxManager.On) FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 1.5f, col = new Color(0.86f, 0.72f, 0.48f, 0.5f) });
                if (now - lastPushMsg > 2500)
                {
                    lastPushMsg = now;
                    Messages.Message("RZ_SandTimeFold".Translate(), p, MessageTypeDefOf.RejectInput, false);
                }
            }
        }

        private void Miasma(List<Pawn> mine)
        {
            if (Conquered || !RZMod.Settings.miasma) return;
            HediffDef sick = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MiasmaSickness");
            foreach (Pawn p in mine)
            {
                if (sick == null || !p.RaceProps.IsFlesh) continue;
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(sick) ?? p.health.AddHediff(sick);
                h.Severity += 0.012f * RZMod.Settings.towerMiasma;
                // The miasma drives travellers mad.
                if (h.Severity > 0.5f && !p.InMentalState && Rand.Chance(0.02f))
                    p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, "RZ_DunesMadness".Translate(), true);
            }
        }

        private static void KeepAsleep(Pawn b)
        {
            if (b.needs?.food != null) b.needs.food.CurLevel = b.needs.food.MaxLevel;
            if (b.Downed || b.InMentalState || b.jobs == null || b.CurJobDef == JobDefOf.LayDown) return;
            Job j = JobMaker.MakeJob(JobDefOf.LayDown, b.Position);
            j.forceSleep = true;
            b.jobs.StartJob(j, JobCondition.InterruptForced, null, false, true);
        }

        private void Bears(List<Pawn> mine)
        {
            if (RZ_TowerDefOf.RZ_FlowerMimicry == null) return;
            bool sleepPass = Find.TickManager.TicksGame % 300 < 30;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Pawn b = all[i];
                if (b.RaceProps.Humanlike) continue;
                Hediff h = b.health.hediffSet.GetFirstHediffOfDef(RZ_TowerDefOf.RZ_FlowerMimicry);
                if (h == null) continue;
                bool near = false;
                for (int k = 0; k < mine.Count && !near; k++) near = mine[k].Position.InHorDistOf(b.Position, 6.9f);
                if (!near)
                {
                    // Asleep in the flowers, as they are until someone comes close: the flowers feed them, so they
                    // never go hunting (and never spend all that thought on finding prey there isn't).
                    if (sleepPass) KeepAsleep(b);
                    continue;
                }
                b.health.RemoveHediff(h);
                b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = b.DrawPos, col = new Color(0.95f, 0.5f, 0.6f), radius = 1.2f, sparks = 16 });
                Messages.Message("RZ_FlowersWereBears".Translate(), b, MessageTypeDefOf.ThreatSmall, false);
            }
        }

        /// <summary>Shaula, on the balcony, three red dots and then the Hell's Snipe. At anyone, her master too.</summary>
        private void Shaula(List<Pawn> mine, int now)
        {
            // Rule-breakers who walked out of a trial: one shot each, wherever they stand.
            for (int i = punish.Count - 1; i >= 0; i--)
            {
                Pawn b = punish[i];
                if (b == null || b.Dead || (b.Spawned && b.Map != map)) { punish.RemoveAt(i); continue; }
                if (!b.Spawned) continue;
                punish.RemoveAt(i);
                Watchtower.Aim(map, center, b, 1.5f);
                Watchtower.Snipe(map, center, b);
            }
            if (Conquered || !RZMod.Settings.towerShaula) return;
            if (now >= shaulaCheck) { shaulaCheck = now + 2500; shaulaAway = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(ShaulaUtility.IsShaula); }
            if (shaulaAway) return;   // she's with you already: nobody's on the balcony
            // She can't see through her own sandstorm.
            if (Storm) { aimTarget = null; return; }
            // Only what she can see from up there: walls and rock hide you completely, and cover makes her miss.
            var close = mine.Where(p => !p.Downed && p.Position.InHorDistOf(center, 58f) && !p.Position.Roofed(map) && Watchtower.SeesFromBalcony(map, center, p)).ToList();
            if (close.Count == 0) { aimTarget = null; return; }
            // Her Master doesn't stop her: Flügel can't die, and could beat anyone in the world, her included. She
            // recognises the scent once they're close, and is delighted, and keeps shooting anyway.
            Pawn master = close.FirstOrDefault(RBDComponent.IsHolder);
            if (master != null && !masterSeen && master.Position.InHorDistOf(center, 20f))
            {
                masterSeen = true;
                Find.LetterStack.ReceiveLetter("RZ_TowerMasterLabel".Translate(), "RZ_ShaulaMaster".Translate(master.Named("PAWN")), LetterDefOf.NeutralEvent, master);
            }
            if (nextShot < 0) nextShot = now + 600;
            if (aimTarget == null && now >= nextShot)
            {
                aimTarget = close.RandomElement();
                aimAt = now + 90;
                Watchtower.Aim(map, center, aimTarget, 1.5f);
            }
            if (aimTarget != null && now >= aimAt)
            {
                Watchtower.Snipe(map, center, aimTarget);
                aimTarget = null;
                int gap = Mathf.Max(5, RZMod.Settings.towerSnipeSeconds) * 60;
                nextShot = now + Rand.Range(gap * 3 / 4, gap * 5 / 4);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref active, "active");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref barrierBroken, "barrierBroken");
            Scribe_Values.Look(ref zones, "zones");
            Scribe_Values.Look(ref crossed, "crossed");
            Scribe_Values.Look(ref riftReadUntil, "riftReadUntil", -1);
            Scribe_Values.Look(ref nextStorm, "nextStorm", -1);
            Scribe_Values.Look(ref stormEnds, "stormEnds", -1);
            Scribe_Values.Look(ref masterSeen, "masterSeen");
            Scribe_Collections.Look(ref through, "through", LookMode.Reference);
            Scribe_Collections.Look(ref punish, "punish", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                through ??= new HashSet<Pawn>(); through.RemoveWhere(p => p == null);
                punish ??= new List<Pawn>(); punish.RemoveAll(p => p == null);
            }
        }
    }

    public static class Watchtower
    {
        public static readonly Color Sand = new Color(0.9f, 0.76f, 0.5f);

        public static WorldObject_Watchtower TowerOf(Map map) => map?.Parent as WorldObject_Watchtower;

        public static Map MapFor(WorldObject_Watchtower t) =>
            GetOrGenerateMapUtility.GetOrGenerateMap(t.Tile, new IntVec3(TowerLayout.MapSize, 1, TowerLayout.MapSize), null);

        /// <summary>The cells the tower's tall drawing stands over: keep them clear, so nothing pokes through it.</summary>
        public static bool BehindTower(IntVec3 c, IntVec3 cell) => Mathf.Abs(cell.x - c.x) <= 22 && cell.z >= c.z - 13 && cell.z <= c.z + 66;

        /// <summary>The tower's own footprint and the gate in front of it: no flowers or soil under the stone.</summary>
        public static bool UnderTower(IntVec3 c, IntVec3 cell) => Mathf.Abs(cell.x - c.x) <= 12 && cell.z >= c.z - 13 && cell.z <= c.z + 12;

        /// <summary>The edge of the tower nearest the target: where her line of sight comes down from.</summary>
        private static IntVec3 Perch(IntVec3 center, IntVec3 target)
        {
            Vector3 dir = (target - center).ToVector3();
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            return center + IntVec3.FromVector3(dir.normalized * 14f);
        }

        public static bool SeesFromBalcony(Map map, IntVec3 center, Pawn p)
        {
            IntVec3 from = Perch(center, p.Position);
            return from.InBounds(map) && GenSight.LineOfSight(from, p.Position, map, true);
        }

        public static Vector3 Balcony(IntVec3 center) => (center + new IntVec3(0, 0, 34)).ToVector3Shifted();

        /// <summary>The glint is up on the balcony, where she is; the three red dots settle on whoever she's aiming at.</summary>
        public static void Aim(Map map, IntVec3 center, Pawn target, float secs)
        {
            if (!FxManager.On || target == null) return;
            FxManager.Add(map, new FxCrosshair { at = Balcony(center), size = 1.6f, life = secs });
            FxManager.Add(map, new FxRedDots { at = FxAnchor.Of(target), life = secs });
        }

        /// <summary>Hell's Snipe from the balcony.</summary>
        public static void Snipe(Map map, IntVec3 from, Pawn target)
        {
            if (target == null || !target.Spawned || target.Map != map) return;
            IntVec3 perch = Perch(from, target.Position);
            // The beam is drawn from the balcony, high on the tower; cover is judged from the tower's edge.
            Vector3 balcony = Balcony(from);
            float block = perch.InBounds(map) ? CoverUtility.CalculateOverallBlockChance(target, perch, map) : 0f;
            bool hit = !Rand.Chance(block);
            Vector3 to = hit ? target.DrawPos : target.DrawPos + new Vector3(Rand.Range(-1.2f, 1.2f), 0f, Rand.Range(-1.2f, 1.2f));
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, target);
            if (FxManager.On) FxManager.Add(map, new FxBeam { from = balcony, to = to, col = new Color(0.85f, 0.92f, 1f), width = 0.12f, life = 0.35f, impact = false });
            if (!hit)
            {
                MoteMaker.ThrowText(target.DrawPos, map, "RZ_SnipeCover".Translate(), new Color(0.85f, 0.92f, 1f), 2f);
                return;
            }
            float angle = (target.DrawPos - perch.ToVector3Shifted()).AngleFlat();
            target.TakeDamage(new DamageInfo(RZ_ShaulaDefOf.RZ_HellNeedleDmg, 14f, 0.45f, angle, null));
        }

        /// <summary>Sand Time can be torn by magic that cancels magic (Beatrice and Subaru broke it so), or read by Clairvoyance.</summary>
        public static void Notify_AbilityUsed(Ability a)
        {
            Pawn p = a?.pawn;
            AugriaMap m = AugriaMap.Of(p?.Map);
            if (m == null || !m.active || m.barrierBroken) return;
            string n = a.def.defName;
            if (n == "RZ_EMM" || n == "RZ_EMT")
            {
                if (m.zones)
                {
                    // Cast in the flower field (or right up against the fold), it unravels the warped space round the tower.
                    if (!DunesZones.InField(p.Position) && p.Position.z < DunesZones.WallZ0 - 12) return;
                    m.barrierBroken = true;
                    DunesZones.Unravel(p.Map, m, p);
                    return;
                }
                if (!p.Position.InHorDistOf(m.center, AugriaMap.BarrierRadius + 15f)) return;
                m.barrierBroken = true;
                Find.LetterStack.ReceiveLetter("RZ_SandTimeBrokenLabel".Translate(), "RZ_SandTimeBroken".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
                if (FxManager.On) FxManager.Add(p.Map, new FxWaves { at = m.center.ToVector3Shifted(), col = Sand, radius = AugriaMap.BarrierRadius, count = 4 });
            }
            else if (n == "RZ_Clairvoyance_Art")
            {
                m.riftReadUntil = Find.TickManager.TicksGame + GenDate.TicksPerDay;
                Messages.Message("RZ_SandTimeRead".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent, false);
            }
        }

        // ───── Volcanica as the Maia examiner, or answering the administrator ─────

        private static Graphic flowerBear;
        /// <summary>A Courtesan Bear asleep in the flower field looks like nothing but a clump of flowers.</summary>
        public static bool Mimic(Pawn p, out Graphic g)
        {
            g = null;
            if (RZ_TowerDefOf.RZ_FlowerMimicry == null || p.RaceProps.Humanlike || !p.health.hediffSet.HasHediff(RZ_TowerDefOf.RZ_FlowerMimicry)) return false;
            g = flowerBear ??= GraphicDatabase.Get<Graphic_Single>("Things/ReZero/Tower/FlowerBear", ShaderDatabase.Cutout, new Vector2(2.2f, 2.2f), Color.white);
            return true;
        }

        public static bool Examiner(Pawn d) => RZ_TowerDefOf.RZ_MaiaExaminer != null && d?.health?.hediffSet?.HasHediff(RZ_TowerDefOf.RZ_MaiaExaminer) == true;
        public static bool Summoned(Pawn d) => RZ_TowerDefOf.RZ_CovenantSummon != null && d?.health?.hediffSet?.HasHediff(RZ_TowerDefOf.RZ_CovenantSummon) == true;

        /// <summary>As the examiner, it holds back its worst: no breath, no shockwave, no tearing space; half strength.</summary>
        public static bool ExaminerForbids(Pawn d, DragonArt a) => Examiner(d) && (a == DragonArt.Breath || a == DragonArt.Shockwave || a == DragonArt.RuptureSpace);
        public static float ArtPower(Pawn d) => Examiner(d) ? 0.5f : 1f;
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_Activate_SandTime
    {
        public static void Postfix(Ability __instance, bool __result)
        {
            if (!__result) return;
            try { Watchtower.Notify_AbilityUsed(__instance); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Sand Time check failed: {e}", 0x52AD1); }
        }
    }

    /// <summary>The administrator's covenant: Volcanica comes when called, and fights for them for a few hours.</summary>
    public class Hediff_CovenantSummon : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta) || ageTicks < 15000) return;
            pawn.health.RemoveHediff(this);
            pawn.SetFaction(null);
            Dragons.FlyAway(pawn);
        }
    }
}
