using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Kugelschreiber: Beatrice's childhood home, Echidna's castle, floating in the sky. Its black sphere, in the room with
    // the ancient map, moves it wherever the person touching it means it to go. Cognitive disruption keeps people from
    // finding it unless they know it already or have exceptional perception. You can claim it and live aboard it, steer it
    // across the world, hide it, and dock it beside a settlement. Inside are Echidna's laboratory, with crystals that keep
    // the exact structure of a dead creature's Od (for study, not resurrection), and a library of Witch-era tomes.

    [DefOf]
    public static class RZ_KugelDefOf
    {
        public static WorldObjectDef RZ_Kugelschreiber;
        public static MapGeneratorDef RZ_KugelMap;
        public static TerrainDef RZ_SkyVoid, RZ_SkyPath, RZ_CastleFloor;
        public static ThingDef RZ_BlackSphere, RZ_AncientMap, RZ_OdCrystal, RZ_OdImprint, RZ_WitchEraTome;
        static RZ_KugelDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_KugelDefOf));
    }

    public class WorldObject_Kugelschreiber : MapParent
    {
        public bool hidden = true, visited;
        public int fromTile = -1, toTile = -1, departTick = -1, arriveTick = -1, vanishAt = -1;

        public bool Flying => arriveTick > 0;
        public bool Claimed => Faction == Faction.OfPlayer;

        public override MapGeneratorDef MapGeneratorDef => RZ_KugelDefOf.RZ_KugelMap;

        public override IEnumerable<IncidentTargetTagDef> IncidentTargetTags()
        {
            yield return Claimed ? IncidentTargetTagDefOf.Map_PlayerHome : IncidentTargetTagDefOf.Map_Misc;
        }

        public override Vector3 DrawPos
        {
            get
            {
                if (!Flying) return base.DrawPos;
                float t = Mathf.InverseLerp(departTick, arriveTick, Find.TickManager.TicksGame);
                return Vector3.Slerp(Find.WorldGrid.GetTileCenter(fromTile), Find.WorldGrid.GetTileCenter(toTile), t);
            }
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            int now = Find.TickManager.TicksGame;
            if (Flying && now >= arriveTick) Land();
            if (!Claimed && !HasMap && vanishAt > 0 && now >= vanishAt && !Find.WorldObjects.Caravans.Any(c => c.IsPlayerControlled && c.Tile == Tile))
            {
                Messages.Message("RZ_KugelDrifted".Translate(), MessageTypeDefOf.NeutralEvent, false);
                KugelWorld.I?.Drifted();
                Destroy();
            }
        }

        public void Steer(PlanetTile to, float hoursPerTile)
        {
            fromTile = Tile; toTile = to;
            departTick = Find.TickManager.TicksGame;
            float far = OdysseyWorld.Distance(Tile, to);
            int dist = Mathf.Max(1, float.IsInfinity(far) ? 10 : Mathf.RoundToInt(far));
            arriveTick = departTick + Mathf.RoundToInt(dist * hoursPerTile * GenDate.TicksPerHour);
            Messages.Message("RZ_KugelDeparts".Translate((arriveTick - departTick).ToStringTicksToPeriod()), this, MessageTypeDefOf.NeutralEvent, false);
        }

        private void Land()
        {
            Tile = toTile;
            arriveTick = -1; departTick = -1;
            // Docking: a settlement close by notices a castle settling over it.
            // Only settlements on the same layer: one in orbit is never "close by" (and measuring across layers throws).
            Settlement near = Find.WorldObjects.Settlements.Where(s => s.Faction != Faction.OfPlayer && OdysseyWorld.Distance(s.Tile, Tile) <= 2.5f)
                .OrderBy(s => OdysseyWorld.Distance(s.Tile, Tile)).FirstOrDefault();
            string extra = "";
            if (near != null && HasMap)
            {
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, Map);
                parms.faction = near.Faction;
                if (!near.Faction.HostileTo(Faction.OfPlayer))
                {
                    parms.forced = true;
                    Find.Storyteller.incidentQueue.Add(IncidentDefOf.TraderCaravanArrival, Find.TickManager.TicksGame + GenDate.TicksPerHour * 4, parms, GenDate.TicksPerDay);
                    extra = "RZ_KugelDockedFriendly".Translate(near.Label);
                }
                else if (!hidden && Rand.Chance(0.6f))
                {
                    IncidentParms rp = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, Map);
                    rp.faction = near.Faction; rp.forced = true;
                    Find.Storyteller.incidentQueue.Add(IncidentDefOf.RaidEnemy, Find.TickManager.TicksGame + GenDate.TicksPerHour * 12, rp, GenDate.TicksPerDay);
                    extra = "RZ_KugelDockedHostile".Translate(near.Label);
                }
            }
            Find.LetterStack.ReceiveLetter("RZ_KugelLandedLabel".Translate(), "RZ_KugelLanded".Translate(Find.WorldGrid[Tile].PrimaryBiome?.label ?? "?") + extra, LetterDefOf.NeutralEvent, this);
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(caravan)) yield return o;
            if (HasMap || Flying) yield break;
            yield return new FloatMenuOption("RZ_KugelClimb".Translate(), () => caravan.pather.StartPath(Tile, new CaravanArrivalAction_Kugel(this), true));
        }

        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            alsoRemoveWorldObject = false;
            if (Claimed) return false;
            return Map != null && !Map.mapPawns.AnyPawnBlockingMapRemoval;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            var bits = new List<string>();
            if (Flying) bits.Add("RZ_KugelInFlight".Translate((arriveTick - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
            bits.Add((hidden ? "RZ_KugelHidden" : "RZ_KugelVisible").Translate());
            if (!Claimed && vanishAt > 0) bits.Add("RZ_KugelDrifting".Translate((vanishAt - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
            string add = string.Join("\n", bits);
            return s.NullOrEmpty() ? add : s + "\n" + add;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref hidden, "hidden", true);
            Scribe_Values.Look(ref visited, "visited");
            Scribe_Values.Look(ref fromTile, "fromTile", -1);
            Scribe_Values.Look(ref toTile, "toTile", -1);
            Scribe_Values.Look(ref departTick, "departTick", -1);
            Scribe_Values.Look(ref arriveTick, "arriveTick", -1);
            Scribe_Values.Look(ref vanishAt, "vanishAt", -1);
        }
    }

    /// <summary>Leave by the cloud stair as a caravan, like any other place: just not while the castle is in the air.</summary>
    public class FormCaravanComp_Kugel : FormCaravanComp
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (parent is WorldObject_Kugelschreiber k && k.Flying) yield break;
            foreach (Gizmo g in base.GetGizmos()) yield return g;
        }
    }

    public class CaravanArrivalAction_Kugel : CaravanArrivalAction
    {
        private WorldObject_Kugelschreiber castle;
        public CaravanArrivalAction_Kugel() { }
        public CaravanArrivalAction_Kugel(WorldObject_Kugelschreiber c) { castle = c; }

        public override string Label => "RZ_KugelClimb".Translate();
        public override string ReportString => "RZ_KugelClimbing".Translate();

        public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile) => castle != null && !castle.Destroyed && castle.Tile == destinationTile && !castle.Flying;

        public override void Arrived(Caravan caravan)
        {
            WorldObject_Kugelschreiber k = castle;
            LongEventHandler.QueueLongEvent(() =>
            {
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(k.Tile, new IntVec3(KugelLayout.Size, 1, KugelLayout.Size), null);
                CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge, CaravanDropInventoryMode.DoNotDrop, true,
                    c => c.z < 3 && c.GetTerrain(map) == RZ_KugelDefOf.RZ_SkyPath);
                Find.LetterStack.ReceiveLetter("RZ_KugelArriveLabel".Translate(), "RZ_KugelArrive".Translate(), LetterDefOf.NeutralEvent, caravan.PawnsListForReading.FirstOrDefault());
            }, "GeneratingMap", false, null);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref castle, "castle");
        }
    }

    /// <summary>Where the castle drifts, and whether anyone has managed to see it.</summary>
    public class KugelWorld : WorldComponent
    {
        public int nextRoll = -1, earliest = -1;
        public bool everSeen;

        public KugelWorld(World world) : base(world) { }
        public static KugelWorld I => Find.World?.GetComponent<KugelWorld>();

        public void Drifted() => earliest = Find.TickManager.TicksGame + Rand.Range(15, 30) * GenDate.TicksPerDay;

        /// <summary>How well the colony could pick the castle out of the sky: familiarity, or exceptional senses.</summary>
        public static float Perception()
        {
            float p = 0.01f;
            foreach (Pawn c in PawnsFinder.AllMaps_FreeColonistsSpawned)
            {
                string n = c.Name?.ToStringShort;
                if (n == "Black Dog" || n == "White Sheep" || n == "Beatrice" || n == "Omega") p += 0.12f;
                if (SideStories.Has(c, RZ_SideDefOf.RZ_T_KeenHearing) || SideStories.Warded(c)) p += 0.05f;
                if (DivineProtections.HasTrait(c, DefDatabase<TraitDef>.GetNamedSilentFail("RZ_DP_FarSight"))) p += 0.06f;
                if (c.abilities?.GetAbility(RZ_DemiDefOf.RZ_EvilEye_Insight, true) != null) p += 0.06f;
                if (c.health.capacities.GetLevel(PawnCapacityDefOf.Sight) > 1.15f) p += 0.03f;
            }
            return Mathf.Min(p, 0.5f);
        }

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            int now = Find.TickManager.TicksGame;
            if (now % (GenDate.TicksPerHour * 6) != 4321 || !RZMod.Settings.kugelschreiber) return;
            if (earliest < 0) earliest = 45 * GenDate.TicksPerDay;
            if (now < earliest || Find.WorldObjects.AllWorldObjects.Any(o => o is WorldObject_Kugelschreiber)) return;
            if (Rand.Chance(Perception())) Appear(false);
        }

        public bool Appear(bool forced)
        {
            Map home = OdysseyWorld.SurfaceHome();   // never somewhere in orbit
            if (home == null) return false;
            if (!TileFinder.TryFindPassableTileWithTraversalDistance(home.Tile, 6, 35, out PlanetTile t, x => !Find.WorldObjects.AnyWorldObjectAt(x), false, TileFinderMode.Random, false, false))
                return false;
            var k = (WorldObject_Kugelschreiber)WorldObjectMaker.MakeWorldObject(RZ_KugelDefOf.RZ_Kugelschreiber);
            k.Tile = t;
            k.vanishAt = Find.TickManager.TicksGame + 20 * GenDate.TicksPerDay;
            Find.WorldObjects.Add(k);
            everSeen = true;
            Find.LetterStack.ReceiveLetter("RZ_KugelSeenLabel".Translate(), "RZ_KugelSeen".Translate(), LetterDefOf.PositiveEvent, new LookTargets(k));
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextRoll, "nextRoll", -1);
            Scribe_Values.Look(ref earliest, "earliest", -1);
            Scribe_Values.Look(ref everSeen, "everSeen");
        }
    }

    // ───────────────────────── The castle ─────────────────────────

    public static class KugelLayout
    {
        public const int Size = 110;
    }

    public class GenStep_Kugelschreiber : GenStep
    {
        public override int SeedPart => 7731902;

        public override void Generate(Map map, GenStepParams parms)
        {
            var k = map.Parent as WorldObject_Kugelschreiber;
            bool loot = k == null || !k.visited;
            if (k != null) k.visited = true;
            TerrainGrid tg = map.terrainGrid;
            IntVec3 c = map.Center;
            ThingDef stone = DefDatabase<ThingDef>.GetNamedSilentFail("BlocksMarble") ?? ThingDefOf.BlocksGranite;
            // The sky, and the rock the castle stands on.
            foreach (IntVec3 cell in map.AllCells)
            {
                float dx = (cell.x - c.x) / 40f, dz = (cell.z - c.z) / 34f;
                bool island = dx * dx + dz * dz <= 1f + Mathf.PerlinNoise(cell.x * 0.15f, cell.z * 0.15f) * 0.12f;
                tg.SetTerrain(cell, island ? TerrainDefOf.Gravel : RZ_KugelDefOf.RZ_SkyVoid);
            }
            // A path of cloud down to the edge: the only way on or off.
            for (int z = 0; z <= c.z - 25; z++)
                for (int x = c.x - 1; x <= c.x + 1; x++) tg.SetTerrain(new IntVec3(x, 0, z), RZ_KugelDefOf.RZ_SkyPath);

            // The castle: a great hall with four wings.
            var outer = CellRect.CenteredOn(c, 21, 15);
            foreach (IntVec3 cell in outer.Cells) tg.SetTerrain(cell, RZ_KugelDefOf.RZ_CastleFloor);
            void Wall(IntVec3 at)
            {
                if (!at.InBounds(map)) return;
                foreach (Thing t in at.GetThingList(map).ToList()) t.Destroy();
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, stone), at, map);
            }
            void Door(IntVec3 at)
            {
                foreach (Thing t in at.GetThingList(map).ToList()) t.Destroy();
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Door, stone), at, map);
            }
            foreach (IntVec3 cell in outer.EdgeCells) Wall(cell);
            int midX = c.x, midZ = c.z;
            // Inner walls: north wing (control room), west (library), east (laboratory), south (rooms).
            for (int x = outer.minX; x <= outer.maxX; x++) { Wall(new IntVec3(x, 0, midZ + 7)); Wall(new IntVec3(x, 0, midZ - 7)); }
            for (int z = midZ - 7; z <= midZ + 7; z++) { Wall(new IntVec3(midX - 10, 0, z)); Wall(new IntVec3(midX + 10, 0, z)); }
            for (int z = midZ - 7; z <= midZ + 7; z++) { Wall(new IntVec3(midX - 13, 0, z)); Wall(new IntVec3(midX + 13, 0, z)); }
            var hall = CellRect.FromLimits(midX - 9, midZ - 6, midX + 9, midZ + 6);
            var north = CellRect.FromLimits(outer.minX + 1, midZ + 8, outer.maxX - 1, outer.maxZ - 1);
            var south = CellRect.FromLimits(outer.minX + 1, outer.minZ + 1, outer.maxX - 1, midZ - 8);
            var west = CellRect.FromLimits(outer.minX + 1, midZ - 6, midX - 14, midZ + 6);
            var east = CellRect.FromLimits(midX + 14, midZ - 6, outer.maxX - 1, midZ + 6);
            Door(new IntVec3(midX, 0, outer.minZ));            // front gate
            Door(new IntVec3(midX, 0, midZ - 7));              // hall to south rooms
            Door(new IntVec3(midX, 0, midZ + 7));              // hall to control room
            Door(new IntVec3(midX - 10, 0, midZ)); Door(new IntVec3(midX - 13, 0, midZ));
            Door(new IntVec3(midX + 10, 0, midZ)); Door(new IntVec3(midX + 13, 0, midZ));
            // Clear the gap between the double walls into corridors.
            for (int z = midZ - 6; z <= midZ + 6; z++)
                foreach (int x in new[] { midX - 12, midX - 11, midX + 11, midX + 12 })
                    foreach (Thing t in new IntVec3(x, 0, z).GetThingList(map).ToList()) t.Destroy();
            foreach (IntVec3 cell in outer.Cells) map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);

            // The control room: the black sphere and the ancient map.
            IntVec3 sphere = new IntVec3(midX, 0, north.maxZ - 2);
            GenSpawn.Spawn(ThingMaker.MakeThing(RZ_KugelDefOf.RZ_BlackSphere), sphere, map);
            GenSpawn.Spawn(ThingMaker.MakeThing(RZ_KugelDefOf.RZ_AncientMap), new IntVec3(midX, 0, north.minZ + 2), map);
            // Bedrooms.
            ThingDef bed = ThingDefOf.Bed;
            for (int i = 0; i < 4; i++)
            {
                IntVec3 at = new IntVec3(south.minX + 2 + i * 5, 0, south.minZ + 1);
                if (at.InBounds(map) && south.Contains(at)) GenSpawn.Spawn(ThingMaker.MakeThing(bed, ThingDefOf.WoodLog), at, map, Rot4.North);
            }
            if (!loot) return;
            // The library: Witch-era tomes on the floor among the shelves' ruins.
            for (int i = 0; i < 6; i++) Place(map, RZ_KugelDefOf.RZ_WitchEraTome, 1, west.RandomCell);
            // The laboratory: crystals that keep a dead creature's Od, and a few of Echidna's own imprints.
            Place(map, RZ_KugelDefOf.RZ_OdCrystal, 3, east.RandomCell);
            string[] kinds = { "RZ_Wolgarm", "RZ_Guiltylowe", "Megasloth", "Thrumbo" };
            for (int i = 0; i < 2; i++)
            {
                Thing imp = ThingMaker.MakeThing(RZ_KugelDefOf.RZ_OdImprint);
                if (imp.TryGetComp<CompOdImprint>() is CompOdImprint ci)
                {
                    PawnKindDef pk = DefDatabase<PawnKindDef>.GetNamedSilentFail(kinds.RandomElement());
                    ci.label = pk?.label ?? "witchbeast"; ci.size = pk?.RaceProps?.baseBodySize ?? 1f; ci.beast = pk?.defName?.StartsWith("RZ_") == true;
                }
                GenPlace.TryPlaceThing(imp, east.RandomCell, map, ThingPlaceMode.Near);
            }
            // Followers who got here first.
            if (SideStories.On && Rand.Chance(0.5f))
            {
                Faction f = WitchCultDefs.Get() ?? Find.FactionManager.RandomEnemyFaction(false, false, true);
                if (f != null)
                {
                    var kids = new List<Pawn>();
                    foreach (string n in new[] { "Clarissa", "Reborn", "Bellaris" }.InRandomOrder().Take(2))
                    {
                        Pawn p = IncidentWorker_BelovedChildren.MakeChild(n, f);
                        if (p == null) continue;
                        GenSpawn.Spawn(p, hall.RandomCell, map);
                        kids.Add(p);
                    }
                    if (kids.Count > 0) LordMaker.MakeNewLord(f, new LordJob_DefendPoint(hall.CenterCell), map, kids);
                }
            }
        }

        private static void Place(Map map, ThingDef d, int count, IntVec3 at)
        {
            Thing t = ThingMaker.MakeThing(d); t.stackCount = count;
            GenPlace.TryPlaceThing(t, at, map, ThingPlaceMode.Near);
        }
    }

    /// <summary>The black sphere. Touch it meaning to go somewhere, and the castle goes.</summary>
    public class Building_BlackSphere : Building
    {
        private WorldObject_Kugelschreiber Castle => Map?.Parent as WorldObject_Kugelschreiber;

        private Pawn Operator() => Map?.mapPawns.FreeColonistsSpawned.Where(p => !p.Downed && p.Position.InHorDistOf(Position, 4.9f) && p.health.capacities.CapableOf(PawnCapacityDefOf.Consciousness))
            .OrderByDescending(Skill).FirstOrDefault();

        private static int Skill(Pawn p) => (p.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) + (ManaUtility.GateOf(p) != null ? 5 : 0) + (p.Name?.ToStringShort == "Beatrice" ? 10 : 0);

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            WorldObject_Kugelschreiber k = Castle;
            if (k == null) yield break;
            Pawn op = Operator();
            if (!k.Claimed)
            {
                var claim = new Command_Action
                {
                    defaultLabel = "RZ_SphereAttune".Translate(), defaultDesc = "RZ_SphereAttuneDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/ReZero/SphereAttune"),
                    action = () =>
                    {
                        k.SetFaction(Faction.OfPlayer);
                        k.vanishAt = -1;
                        Find.LetterStack.ReceiveLetter("RZ_KugelClaimedLabel".Translate(), "RZ_KugelClaimed".Translate(op.Named("PAWN")), LetterDefOf.PositiveEvent, this);
                    }
                };
                if (op == null || Skill(op) < 6) claim.Disable("RZ_SphereNeedsOperator".Translate());
                if (Map.mapPawns.AllPawnsSpawned.Any(p => p.HostileTo(Faction.OfPlayer) && !p.Downed)) claim.Disable("RZ_SphereEnemies".Translate());
                yield return claim;
                yield break;
            }
            float range = op == null ? 0f : 15f + Skill(op) * 1.5f;
            var steer = new Command_Action
            {
                defaultLabel = "RZ_SphereSteer".Translate(), defaultDesc = "RZ_SphereSteerDesc".Translate(Mathf.RoundToInt(range)),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/ReZero/SphereSteer"),
                action = () =>
                {
                    CameraJumper.TryJump(k);
                    PlanetTile origin = k.Tile;
                    Find.WorldTargeter.BeginTargeting(t =>
                    {
                        if (!Valid(t.Tile, origin, range)) return false;
                        k.Steer(t.Tile, Mathf.Lerp(1.2f, 0.5f, Mathf.InverseLerp(6, 26, Skill(op))));
                        return true;
                    }, true, null, true, null, t => Valid(t.Tile, origin, range) ? "RZ_SphereGoHere".Translate() : "RZ_SphereCantGo".Translate(), t => Valid(t.Tile, origin, range), origin, true);
                }
            };
            if (op == null) steer.Disable("RZ_SphereNeedsOperator".Translate());
            else if (k.Flying) steer.Disable("RZ_SphereFlying".Translate());
            yield return steer;
            yield return new Command_Toggle
            {
                defaultLabel = "RZ_SphereHide".Translate(), defaultDesc = "RZ_SphereHideDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/ReZero/SphereHide"),
                isActive = () => k.hidden, toggleAction = () => k.hidden = !k.hidden
            };
        }

        private static bool Valid(PlanetTile t, PlanetTile origin, float range)
        {
            if (!t.Valid || t == origin) return false;
            if (Find.WorldObjects.AnyWorldObjectAt(t)) return false;
            if (Find.WorldGrid[t].PrimaryBiome?.canBuildBase != true) return false;
            return OdysseyWorld.Distance(origin, t) <= range;
        }
    }

    /// <summary>Cognitive disruption: while the castle is hidden, most people who might come for it can't find it.</summary>
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    public static class Patch_KugelHidden
    {
        public static bool Prefix(IncidentWorker __instance, IncidentParms parms, ref bool __result)
        {
            if (parms == null || parms.forced || !(parms.target is Map m) || !(m.Parent is WorldObject_Kugelschreiber k) || !k.hidden) return true;
            IncidentCategoryDef cat = __instance.def?.category;
            if (cat != IncidentCategoryDefOf.ThreatBig && cat != IncidentCategoryDefOf.ThreatSmall && cat?.defName != "FactionArrival") return true;
            if (!Rand.Chance(0.6f)) return true;
            __result = false;
            return false;
        }
    }

    // ───────────────────────── Od-preserving crystals ─────────────────────────

    /// <summary>What a crystal kept of a creature's Od: its shape, its size, whether it had a Gate.</summary>
    public class CompOdImprint : ThingComp
    {
        public string label;
        public float size = 1f;
        public bool gate, beast;
        public int studied;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref label, "label");
            Scribe_Values.Look(ref size, "size", 1f);
            Scribe_Values.Look(ref gate, "gate");
            Scribe_Values.Look(ref beast, "beast");
            Scribe_Values.Look(ref studied, "studied");
        }

        public override string TransformLabel(string l) => label.NullOrEmpty() ? l : l + " (" + label + ")";

        public override string CompInspectStringExtra() =>
            "RZ_ImprintInspect".Translate(label ?? "?", size.ToString("0.#"), (gate ? "RZ_Yes" : "RZ_No").Translate(), 3 - studied);

        public override bool AllowStackWith(Thing other) => false;
    }

    /// <summary>Press a crystal to a fresh body: the Od's exact structure is kept. The body stays as it is: this brings nothing back.</summary>
    public class CompTargetEffect_OdImprint : CompTargetEffect
    {
        public override void DoEffectOn(Pawn user, Thing target)
        {
            Pawn dead = (target as Corpse)?.InnerPawn;
            if (dead == null || user.MapHeld == null) return;
            Thing imp = ThingMaker.MakeThing(RZ_KugelDefOf.RZ_OdImprint);
            if (imp.TryGetComp<CompOdImprint>() is CompOdImprint c)
            {
                c.label = dead.LabelShort;
                c.size = dead.BodySize;
                c.gate = ManaUtility.GateOf(dead) != null || WitchFactorUtility.FactorsOf(dead).Any();
                c.beast = Witchbeasts.IsBeast(dead);
            }
            GenPlace.TryPlaceThing(imp, user.PositionHeld, user.MapHeld, ThingPlaceMode.Near);
            Messages.Message("RZ_ImprintMade".Translate(dead.LabelShort), imp, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    /// <summary>Study an imprint: organs, bones and Gate laid out like a diagram. Three studies and there's nothing left to learn.</summary>
    public class CompUseEffect_StudyImprint : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            CompOdImprint c = parent.TryGetComp<CompOdImprint>();
            if (c == null) return;
            float pts = 350f + 250f * Mathf.Clamp(c.size, 0.2f, 6f) + (c.beast ? 300f : 0f) + (c.gate ? 400f : 0f);
            ResearchProjectDef proj = Find.ResearchManager.GetProject();
            if (proj != null) Find.ResearchManager.AddProgress(proj, pts, usedBy);
            usedBy.skills?.Learn(SkillDefOf.Medicine, 2500f, true);
            usedBy.skills?.Learn(SkillDefOf.Intellectual, 2500f, true);
            int taught = 0;
            if (c.gate)
                foreach (Pawn p in PawnsFinder.AllMaps_FreeColonists)
                    if (ManaUtility.GateOf(p) != null) { Progression.ManaXp(p, 120f); taught++; }
            Messages.Message("RZ_ImprintStudied".Translate(usedBy.Named("PAWN"), c.label ?? "?", proj?.LabelCap ?? "RZ_NoProject".Translate(), Mathf.RoundToInt(pts), taught), usedBy, MessageTypeDefOf.PositiveEvent, false);
            c.studied++;
            if (c.studied >= 3) parent.Destroy();
        }
    }

    /// <summary>A Witch-era tome from Echidna's library: written before the Witch Cult started burning such things.</summary>
    public class CompUseEffect_WitchTome : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            ResearchProjectDef proj = Find.ResearchManager.GetProject();
            if (proj != null) Find.ResearchManager.AddProgress(proj, 900f, usedBy);
            usedBy.skills?.Learn(SkillDefOf.Intellectual, 4000f, true);
            if (ManaUtility.GateOf(usedBy) != null) Progression.ManaXp(usedBy, 250f);
            Messages.Message("RZ_TomeRead".Translate(usedBy.Named("PAWN"), proj?.LabelCap ?? "RZ_NoProject".Translate()), usedBy, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
