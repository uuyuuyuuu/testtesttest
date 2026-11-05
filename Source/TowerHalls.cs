using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The lower floors of the tower, as the anime shows them:
    //   the foot of the great stair (Shaft): a sand floor at the bottom of the stairwell, horn lamps, rubble, and the
    //     giant spiral stair climbing the wall with no rail;
    //   Celaeno, the entrance hall: the tower's great door, the only way in or out, niches of blue light, pillars;
    //   Alcyone, Shaula's floor: a round hall round the open stairwell, pillars, arched doorways to the rooms round it:
    //     the Green Room behind its curtain of vines, the stair room, the dining room and its well, Shaula's
    //     quarters, a storeroom.

    [DefOf]
    public static class RZ_TowerHallDefOf2
    {
        public static TerrainDef RZ_SkyEdge;
        public static TerrainDef RZ_DuneView;
        public static TerrainDef RZ_BalconyStone;
        public static ThingDef RZ_SkyStairs;
        public static ThingDef RZ_HiddenStairs;
        public static ThingDef RZ_FakeWall;
        public static ThingDef RZ_BalconyHole;
        public static ThingDef RZ_Balustrade;
        public static ThingDef RZ_Doves;
        public static ThingDef RZ_Crates;
        public static ThingDef RZ_WindowNiche;
        public static ThingDef RZ_GlowMoss;
        public static ThingDef RZ_MiasmaDoor;
        public static ThingDef RZ_DuneSinkhole;
        public static ThingDef RZ_SinkholeRope;
        public static ThoughtDef RZ_BalconyView;
        public static TerrainDef RZ_TealTile;
        public static ThingDef RZ_EmptyRoomDesk;
        public static ThingDef RZ_KeyholeNiche;
        public static TerrainDef RZ_MemoryFloor;
        public static ThingDef RZ_MemoryWall;
        public static ThingDef RZ_MemoryArch;
        public static ThingDef RZ_MemoryEngraving;
        public static ThingDef RZ_MemoryShards;
        public static ThingDef RZ_MemoryDecal;
        public static ThingDef RZ_MemoryLight;
        public static ThingDef RZ_CorridorLight;
        public static ThingDef RZ_CorridorWake;
        public static ThingDef RZ_CorridorGirl;
        static RZ_TowerHallDefOf2() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_TowerHallDefOf2));
    }

    [DefOf]
    public static class RZ_HallDefOf
    {
        public static ThingDef RZ_SpiralStair;
        public static ThingDef RZ_ShaftHole;
        public static ThingDef RZ_GreenTree;
        public static ThingDef RZ_GreenBush;
        public static ThingDef RZ_VineCurtain;
        public static ThingDef RZ_NicheLamp;
        public static ThingDef RZ_HornLamp;
        public static ThingDef RZ_StairDrop;
        public static ThingDef RZ_GreenWall;
        public static ThingDef RZ_StoneSlab;
        public static ThingDef RZ_GreenSpring;
        public static ThingDef RZ_GreenStairs;
        public static ThingDef RZ_GreenRoots;
        public static ThingDef RZ_GreenTreeSmall;
        public static ThingDef RZ_LightShafts;
        public static ThingDef RZ_GreenLight;
        public static TerrainDef RZ_GreenPlaza;
        static RZ_HallDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_HallDefOf));
    }

    public static class TowerHalls
    {
        // The great stair: a band along the wall from SpiralStart round to SpiralEnd (degrees, 0 = north, clockwise).
        public const float ShaftFloorR = 12.5f, ShaftDropR = 13.4f, ShaftRingR = 16f;
        public const float SpiralStart = 200f, SpiralTurn = 320f, SpiralGap = 18f;
        public static float SpiralEnd => SpiralStart + SpiralTurn;

        public static float Angle(IntVec3 c, IntVec3 cell)
        {
            float a = Mathf.Atan2(cell.x - c.x, cell.z - c.z) * Mathf.Rad2Deg;
            return a < 0f ? a + 360f : a;
        }

        private static float AngDist(float a, float b)
        {
            float d = Mathf.Abs(a - b) % 360f;
            return d > 180f ? 360f - d : d;
        }

        /// <summary>A cell at radius r and angle a (degrees) from c.</summary>
        /// <summary>The walls between the rooms round the hall, as solid lines from the hall's wall to the floor's:
        /// every step joined edge to edge, so there are no diagonal chinks in them.</summary>
        public static void SplitWalls(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Alcyone);
            int r = TowerLayout.Radius(TowerFloor.Alcyone);
            foreach (float a in Splits)
            {
                IntVec3 prev = IntVec3.Invalid;
                for (float d = HallWallR - 0.6f; d <= r + 1.2f; d += 0.2f)
                {
                    IntVec3 cell = c + IntVec3.FromVector3(FxMath.Dir(a) * d);
                    if (cell == prev) continue;
                    if (prev.IsValid && cell.x != prev.x && cell.z != prev.z) Wall(map, new IntVec3(cell.x, 0, prev.z));
                    Wall(map, cell);
                    prev = cell;
                }
            }
        }

        private static void Wall(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map) || cell.GetEdifice(map) != null) return;
            if (cell.GetThingList(map).Any(t => t is Pawn || t.def.category == ThingCategory.Building)) return;
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map);
        }

        public static float AngDistPublic(float a, float b) => AngDist(a, b);
        public static float AnglePublic(IntVec3 c, IntVec3 cell) => Angle(c, cell);
        public static void ShaulaHallDoors(Map map) => TowerFog.HallDoors(map, TowerLayout.Center(TowerFloor.Alcyone), Doors, HallR, HallWallR);

        public static IntVec3 At(IntVec3 c, float a, float r) => c + IntVec3.FromVector3(FxMath.Dir(a) * r);

        private static void Base(Map map, IntVec3 c, int r, TerrainDef floor)
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                map.terrainGrid.SetTerrain(cell, floor);
                map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                if (cell.DistanceTo(c) > r + 0.3f) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map);
            }
        }

        private static ThingDef Named(string n) => DefDatabase<ThingDef>.GetNamedSilentFail(n);

        // ───── Celaeno: the entrance hall ─────

        public static void EntranceHall(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Celaeno);
            int r = TowerLayout.Radius(TowerFloor.Celaeno);
            // The ground floor: covered in sand blown in from the desert outside.
            Base(map, c, r, RZ_TowerInDefOf.RZ_PalaceSand);
            // The great door, in the north wall.
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerExit, c + new IntVec3(0, 0, r - 2), map);
            for (int i = 1; i < 12; i++)
            {
                float a = i * 30f;
                if (AngDist(a, 0f) < 25f) continue;
                TowerBuilder.Spawn(RZ_HallDefOf.RZ_NicheLamp, At(c, a, r - 1.3f), map);
            }
            for (int i = 0; i < 6; i++) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerColumn, At(c, 30f + i * 60f, 9.5f), map);
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerRules, c + new IntVec3(-5, 0, r - 5), map);
            TowerBuilder.Stairs(map, c + new IntVec3(-8, 0, -9), true, TowerFloor.Alcyone);
            TowerBuilder.Stairs(map, c + new IntVec3(8, 0, -9), false, TowerFloor.Shaft);
        }

        // ───── The foot of the great stair ─────

        public static void Shaft(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Shaft);
            int r = TowerLayout.Radius(TowerFloor.Shaft);
            Base(map, c, r, RZ_TowerInDefOf.RZ_PalaceSand);
            ThingDef stone = RZ_HallDefOf.RZ_StairDrop ?? RZ_TowerDefOf.RZ_TowerFoot;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, ShaftRingR, true))
            {
                if (!cell.InBounds(map)) continue;
                float d = cell.DistanceTo(c);
                if (d <= ShaftFloorR) continue;
                float u = Mathf.Repeat(Angle(c, cell) - SpiralStart, 360f);
                if (d <= ShaftDropR)
                {
                    // The stair's open edge, a drop to the floor: only at its foot can you step on.
                    if (u > SpiralGap && stone != null) TowerBuilder.Spawn(stone, cell, map);
                }
                else if (u > SpiralTurn)
                {
                    // Between the top of the flight and its foot, the wall comes in.
                    TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map);
                }
            }
            TowerBuilder.Spawn(RZ_HallDefOf.RZ_SpiralStair, c, map);
            // At the top of the flight: up to the entrance hall.
            TowerBuilder.Stairs(map, At(c, SpiralEnd - 9f, 14.7f), true, TowerFloor.Celaeno);
            // A crack in the floor, and steps cut down into the dark under the dunes: the Sand Palace.
            TowerBuilder.Stairs(map, c + new IntVec3(-4, 0, -6), false, TowerFloor.SandPalace);
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerChest, c + new IntVec3(7, 0, -3), map);
            // Luminous moss on the stones round the foot of the stair.
            for (int i = 0; i < 9; i++)
            {
                IntVec3 m = At(c, i * 40f + 15f, Rand.Range(11.2f, 12.2f));
                if (m.InBounds(map) && m.GetEdifice(map) == null && RZ_TowerHallDefOf2.RZ_GlowMoss != null) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_GlowMoss, m, map);
            }
            for (int i = 0; i < 6; i++) TowerBuilder.Spawn(RZ_HallDefOf.RZ_HornLamp, At(c, 30f + i * 60f, 10.5f), map);
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerCache, c + new IntVec3(5, 0, 6), map);
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerCache, c + new IntVec3(-7, 0, 3), map);
            ThingDef chunk = Named("ChunkSandstone") ?? Named("ChunkGranite");
            ThingDef rubble = Named("Filth_RubbleRock");
            for (int i = 0; i < 7; i++)
            {
                IntVec3 at = At(c, Rand.Range(0f, 360f), Rand.Range(2f, 9f));
                if (!at.Standable(map)) continue;
                if (chunk != null && i < 4) GenSpawn.Spawn(ThingMaker.MakeThing(chunk), at, map);
                if (rubble != null) FilthMaker.TryMakeFilth(at, map, rubble, 2);
            }
        }

        // ───── The Green Room ─────

        public const float PlazaR = 6.5f;

        /// <summary>A forest under a roof: the great tree on its rocks with a spring running down them, a round paved
        /// clearing with stone slabs to lie on, roots over everything, ferns and young trees, a colonnade of arches
        /// for walls, and the stone stair back to Shaula's floor. Fireflies rise from the ground.</summary>
        public static void GreenRoom(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.GreenRoom);
            int r = TowerLayout.Radius(TowerFloor.GreenRoom);
            TowerInterior t = TowerInterior.Of(map);
            if (t != null) t.greenRoom = true;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                float d = cell.DistanceTo(c);
                map.terrainGrid.SetTerrain(cell, d <= PlazaR && RZ_HallDefOf.RZ_GreenPlaza != null ? RZ_HallDefOf.RZ_GreenPlaza : RZ_TowerInDefOf.RZ_GreenMoss);
                map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                if (d > r + 0.3f) TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenWall ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map);
            }
            IntVec3 tree = At(c, 0f, 11.5f), spring = At(c, -24f, 11.8f), stairs = At(c, 132f, 14f);
            TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenTree, tree, map);
            TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenSpring, spring, map);
            if (TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenStairs, stairs, map) is Building_TowerStairs s) s.to = TowerFloor.Alcyone;
            // The stone slabs round the clearing. They're beds: lie on one, on the moss, and wounds close.
            foreach (float a in new[] { 40f, 140f, 220f, 320f })
            {
                Thing slab = TowerBuilder.Spawn(RZ_HallDefOf.RZ_StoneSlab, At(c, a, 3.8f), map);
                if (slab != null && Faction.OfPlayerSilentFail != null) slab.SetFaction(Faction.OfPlayer);
            }
            for (int i = 0; i < 7; i++)
                TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenRoots, At(c, i * 51f + Rand.Range(-12f, 12f), Rand.Range(6f, 10.5f)), map);
            bool Clear(IntVec3 at) => at.InBounds(map) && at.Standable(map) && at.GetEdifice(map) == null
                && !at.InHorDistOf(tree, 4.2f) && !at.InHorDistOf(spring, 3.6f) && !at.InHorDistOf(stairs, 3f) && !at.InHorDistOf(c, PlazaR + 1f);
            for (int i = 0, made = 0; i < 60 && made < 7; i++)
            {
                IntVec3 at = At(c, Rand.Range(0f, 360f), Rand.Range(12.5f, 15.5f));
                if (Clear(at) && !GenAdj.CellsAdjacent8Way(new TargetInfo(at, map)).Any(x => x.GetEdifice(map)?.def == RZ_HallDefOf.RZ_GreenTreeSmall))
                { TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenTreeSmall, at, map); made++; }
            }
            // Thick growth all along the colonnade, then scattered clumps further in.
            for (float a = 0f; a < 360f; a += 7f)
            {
                IntVec3 at = At(c, a + Rand.Range(-2f, 2f), Rand.Range(r - 2.2f, r - 0.9f));
                if (Clear(at)) TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenBush, at, map);
            }
            for (int i = 0, made = 0; i < 120 && made < 16; i++)
            {
                IntVec3 at = At(c, Rand.Range(0f, 360f), Rand.Range(PlazaR + 1.5f, r - 3f));
                if (Clear(at)) { TowerBuilder.Spawn(RZ_HallDefOf.RZ_GreenBush, at, map); made++; }
            }
            TowerBuilder.Spawn(RZ_HallDefOf.RZ_LightShafts, c + new IntVec3(-3, 0, 4), map);
            foreach (float a in new[] { 0f, 90f, 180f, 270f })
                if (RZ_HallDefOf.RZ_GreenLight != null) GenSpawn.Spawn(RZ_HallDefOf.RZ_GreenLight, At(c, a + 45f, 8f), map);
        }

        // ───── Alcyone: Shaula's floor ─────

        private static readonly float[] Doors = { 0f, 90f, 150f, 210f, 270f, 318f };
        private static readonly float[] Splits = { 60f, 120f, 180f, 240f, 300f, 336f };
        public const float HallR = 11.3f, HallWallR = 12.4f;

        public static void ShaulasFloor(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Alcyone);
            int r = TowerLayout.Radius(TowerFloor.Alcyone);
            Base(map, c, r, RZ_TowerInDefOf.RZ_TowerFloor);
            var vines = new List<IntVec3>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                float d = cell.DistanceTo(c), a = Angle(c, cell);
                if (d > HallR && d <= HallWallR)
                {
                    float door = Doors.Min(x => AngDist(a, x) * Mathf.Deg2Rad * d);
                    if (door > 1.6f) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map);
                    else if (AngDist(a, 0f) < 20f) vines.Add(cell);
                }
                else if (d > HallWallR && (a > 336.5f || a < 59.5f))
                {
                    // Beyond the north door there's no room on this floor: the vines lead somewhere bigger.
                    foreach (Thing old in cell.GetThingList(map).Where(t => t.def.category == ThingCategory.Building).ToList()) old.Destroy();
                    map.terrainGrid.SetTerrain(cell, RZ_TowerInDefOf.RZ_TowerVoid);
                }
                else if (d > HallWallR && Splits.Any(x => AngDist(a, x) * Mathf.Deg2Rad * d <= 0.6f))
                    TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map);
            }
            SplitWalls(map);
            // The hall: the open stairwell in the middle, pillars round it, lamps.
            TowerBuilder.Spawn(RZ_HallDefOf.RZ_ShaftHole, c, map);
            for (int i = 0; i < 8; i++) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerColumn, At(c, 22.5f + i * 45f, 9f), map);
            foreach (float a in new[] { 45f, 120f, 180f, 240f, 315f }) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerLamp, At(c, a, 10.4f), map);
            // The Green Room's door, curtained with vines.
            foreach (IntVec3 v in vines)
                if (TowerBuilder.Spawn(RZ_HallDefOf.RZ_VineCurtain, v, map) is Building_TowerStairs s) s.to = TowerFloor.GreenRoom;
            // East: the stair room.
            TowerBuilder.Stairs(map, At(c, 82f, 15.3f), true, TowerFloor.Taygeta);
            TowerBuilder.Stairs(map, At(c, 100f, 15.3f), false, TowerFloor.Celaeno);
            // South-east: the dining room and the well.
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWell, At(c, 125f, 16.3f), map);
            ElectraHall.DiningRoom(map, c);
            // South-west: Shaula's quarters, four hundred years of keepsakes.
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerChest, At(c, 198f, 15.8f), map);
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerChest, At(c, 222f, 15.8f), map);
            // West: a storeroom.
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerChest, At(c, 270f, 16f), map);
            StoreRoom(map, c);
            EmptyRoom(map, c);
            // In the hallway, a place where the wall isn't really there: crawl through it to the balcony.
            IntVec3 fake = GenRadial.RadialCellsAround(At(c, 120f, 11.9f), 2.5f, true)
                .Where(x => x.InBounds(map) && x.GetEdifice(map)?.def == RZ_TowerInDefOf.RZ_TowerWall && x.DistanceTo(c) > HallR && x.DistanceTo(c) <= HallWallR)
                .OrderBy(x => Mathf.Abs(Angle(c, x) - 120f)).FirstOrDefault();
            if (fake.IsValid && RZ_TowerHallDefOf2.RZ_FakeWall != null && TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_FakeWall, fake, map) is Building_TowerStairs crawl) crawl.to = TowerFloor.Balcony;
            // And the stair to Electra, which no one notices is there until Taygeta is passed.
            if (RZ_TowerHallDefOf2.RZ_HiddenStairs != null) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_HiddenStairs, HiddenStairCell(map), map);
            // Real doors in the hall's openings.
            ShaulaHallDoors(map);
        }

        /// <summary>Where the stair to Electra is hidden on Shaula's floor (the rebuilt hall, or the old cross of rooms).</summary>
        public static IntVec3 HiddenStairCell(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Alcyone);
            bool rebuilt = RZ_HallDefOf.RZ_ShaftHole != null && map.listerThings.ThingsOfDef(RZ_HallDefOf.RZ_ShaftHole).Any();
            return rebuilt ? At(c, 315f, 7f) : c + new IntVec3(8, 0, -12);
        }

        /// <summary>The small empty room off the hallway (north-west): dark tiles, tall dark panelled walls, keyhole
        /// niches, and one desk, with a hollow under it just big enough to hide something in.</summary>
        private static void EmptyRoom(Map map, IntVec3 c)
        {
            int r = TowerLayout.Radius(TowerFloor.Alcyone);
            foreach (IntVec3 x in GenRadial.RadialCellsAround(c, r + 0.3f, true))
            {
                float a = Angle(c, x);
                if (x.InBounds(map) && a > 300f && a < 336f && x.DistanceTo(c) > HallWallR && x.GetEdifice(map) == null && RZ_TowerHallDefOf2.RZ_TealTile != null)
                    map.terrainGrid.SetTerrain(x, RZ_TowerHallDefOf2.RZ_TealTile);
            }
            bool Free(IntVec3 x) => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && Angle(c, x) > 302f && Angle(c, x) < 334f
                                    && x.DistanceTo(c) > HallWallR + 0.8f && x.DistanceTo(c) < r + 0.3f;
            bool Backed(IntVec3 x) => GenAdj.CardinalDirections.Any(o => { IntVec3 n = x + o; Building e = n.InBounds(map) ? n.GetEdifice(map) : null; return e != null && e.def == RZ_TowerInDefOf.RZ_TowerWall && n.DistanceTo(c) > HallWallR + 2.5f; });
            List<IntVec3> edge = GenRadial.RadialCellsAround(c, r + 0.3f, true).Where(x => x.DistanceTo(c) > r - 3.5f).ToList();
            // The desk, against the back wall.
            if (RZ_TowerHallDefOf2.RZ_EmptyRoomDesk != null)
            {
                IntVec3 at = edge.Where(x => Free(x) && Free(x + IntVec3.East) && Backed(x)).OrderBy(x => Mathf.Abs(Angle(c, x) - 318f)).FirstOrDefault();
                if (at != default) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_EmptyRoomDesk, at, map);
            }
            foreach (float a in new[] { 306f, 330f })
            {
                IntVec3 at = edge.Where(x => Free(x) && Backed(x)).OrderBy(x => Mathf.Abs(Angle(c, x) - a)).FirstOrDefault();
                if (at != default && RZ_TowerHallDefOf2.RZ_KeyholeNiche != null) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_KeyholeNiche, at, map);
            }
        }

        /// <summary>The storeroom: plain panelled walls, crates stacked up, barrels, a table with benches, a narrow
        /// pointed window.</summary>
        private static void StoreRoom(Map map, IntVec3 c)
        {
            int r = TowerLayout.Radius(TowerFloor.Alcyone);
            bool Free(IntVec3 x) => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && Angle(c, x) > 244f && Angle(c, x) < 296f
                                    && x.DistanceTo(c) > HallWallR + 0.8f && x.DistanceTo(c) < r + 0.3f;
            bool Backed(IntVec3 x) => GenAdj.CardinalDirections.Any(o => { IntVec3 n = x + o; Building e = n.InBounds(map) ? n.GetEdifice(map) : null; return e != null && e.def == RZ_TowerInDefOf.RZ_TowerWall && n.DistanceTo(c) > HallWallR + 2.5f; });
            List<IntVec3> edge = GenRadial.RadialCellsAround(c, r + 0.3f, true).Where(x => x.DistanceTo(c) > r - 3.5f).ToList();
            void Put(ThingDef def, float a)
            {
                if (def == null) return;
                IntVec3 best = edge.Where(x => Free(x) && Backed(x)).OrderBy(x => Mathf.Abs(Angle(c, x) - a)).FirstOrDefault();
                if (best != default) TowerBuilder.Spawn(def, best, map);
            }
            Put(RZ_TowerHallDefOf2.RZ_Crates, 252f); Put(RZ_TowerHallDefOf2.RZ_Crates, 257f); Put(RZ_TowerHallDefOf2.RZ_Crates, 262f);
            Put(RZ_ElectraDefOf.RZ_DiningBarrel, 284f); Put(RZ_ElectraDefOf.RZ_DiningBarrel, 288f);
            ThingDef table = DefDatabase<ThingDef>.GetNamedSilentFail("Table2x2c"), chair = DefDatabase<ThingDef>.GetNamedSilentFail("DiningChair");
            if (table == null) return;
            foreach (IntVec3 at in GenRadial.RadialCellsAround(At(c, 272f, 14.6f), 2.5f, true))
            {
                CellRect rect = GenAdj.OccupiedRect(at, Rot4.North, table.size);
                if (!rect.Cells.All(Free)) continue;
                Thing tb = GenSpawn.Spawn(ThingMaker.MakeThing(table, ThingDefOf.WoodLog), at, map, Rot4.North);
                if (Faction.OfPlayerSilentFail != null) tb.SetFaction(Faction.OfPlayer);
                if (chair != null)
                    foreach (var (seat, rot) in new[] { (rect.CenterCell + new IntVec3(-2, 0, 0), Rot4.East), (rect.CenterCell + new IntVec3(1, 0, 0) + IntVec3.East, Rot4.West) })
                        if (Free(seat)) { Thing ch = GenSpawn.Spawn(ThingMaker.MakeThing(chair, ThingDefOf.WoodLog), seat, map, rot); if (Faction.OfPlayerSilentFail != null) ch.SetFaction(Faction.OfPlayer); }
                break;
            }
        }

        // ───── The Corridor of Memories ─────

        public const int CorX0 = 184, CorX1 = 254, CorZ = 230, CorHalf = 4;
        public static bool InCorridor(IntVec3 c) => c.x >= CorX0 - 1 && c.x <= CorX1 + 1 && Mathf.Abs(c.z - CorZ) <= CorHalf + 1;

        /// <summary>Od Lagna's Corridor of Memories: an endless-seeming tunnel of interlocking arches, lilac and pale
        /// blue, a soft floor that holds the light, and at the far end a brightness, and a girl who was never born.</summary>
        public static void Corridor(Map map)
        {
            for (int x = CorX0 - 1; x <= CorX1 + 1; x++)
                for (int z = CorZ - CorHalf - 1; z <= CorZ + CorHalf + 1; z++)
                {
                    var cell = new IntVec3(x, 0, z);
                    if (!cell.InBounds(map)) continue;
                    map.terrainGrid.SetTerrain(cell, RZ_TowerHallDefOf2.RZ_MemoryFloor ?? RZ_TowerInDefOf.RZ_ExamWhite);
                    map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                    bool edge = x < CorX0 || x > CorX1 || Mathf.Abs(z - CorZ) > CorHalf;
                    if (edge) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_MemoryWall ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map);
                }
            // The way back: a door of light at the near end. Wake up.
            if (TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_CorridorWake, new IntVec3(CorX0, 0, CorZ), map) is Building_TowerStairs wake) wake.to = TowerFloor.Taygeta;
            // Arches over the corridor, all the way along.
            for (int x = CorX0 + 3; x <= CorX1 - 2; x += 4)
                if (RZ_TowerHallDefOf2.RZ_MemoryArch != null) GenSpawn.Spawn(RZ_TowerHallDefOf2.RZ_MemoryArch, new IntVec3(x, 0, CorZ), map);
            // Memories pressed into the walls, and scattered on the floor.
            for (int x = CorX0 + 6, i = 0; x <= CorX1 - 8; x += 7, i++)
            {
                IntVec3 at = new IntVec3(x, 0, i % 2 == 0 ? CorZ + CorHalf : CorZ - CorHalf);
                TowerBuilder.Spawn(i % 3 == 0 ? RZ_TowerHallDefOf2.RZ_MemoryShards : RZ_TowerHallDefOf2.RZ_MemoryEngraving, at, map);
            }
            for (int i = 0; i < 14; i++)
            {
                IntVec3 at = new IntVec3(Rand.Range(CorX0 + 3, CorX1 - 4), 0, CorZ + Rand.Range(-CorHalf + 1, CorHalf));
                if (at.GetEdifice(map) == null && RZ_TowerHallDefOf2.RZ_MemoryDecal != null) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_MemoryDecal, at, map);
            }
            for (int x = CorX0 + 6; x <= CorX1; x += 12)
                if (RZ_TowerHallDefOf2.RZ_MemoryLight != null) GenSpawn.Spawn(RZ_TowerHallDefOf2.RZ_MemoryLight, new IntVec3(x, 0, CorZ), map);
            // The light at the end, and her.
            if (RZ_TowerHallDefOf2.RZ_CorridorLight != null) GenSpawn.Spawn(RZ_TowerHallDefOf2.RZ_CorridorLight, new IntVec3(CorX1 - 1, 0, CorZ), map);
            TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_CorridorGirl, new IntVec3(CorX1 - 3, 0, CorZ), map);
        }

        // ───── The balcony ─────

        /// <summary>One of Alcyone's balconies, reached by crawling through the false wall in the hallway: a half-ring of
        /// stone jutting from the tower, a balustrade, the dunes far below, and the birds. This is where Shaula perched
        /// to shoot.</summary>
        public static void Balcony(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Balcony);
            int r = TowerLayout.Radius(TowerFloor.Balcony);
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                float d = cell.DistanceTo(c);
                bool tower = cell.z >= c.z + 3;
                if (d > r + 0.3f || tower)
                {
                    // Behind: the tower's wall, then nothing. In front: the drop to the dunes.
                    if (tower && cell.z <= c.z + 4 && d <= r + 1.5f) { map.terrainGrid.SetTerrain(cell, RZ_TowerInDefOf.RZ_TowerFloor); TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map); }
                    else if (tower) map.terrainGrid.SetTerrain(cell, RZ_TowerInDefOf.RZ_TowerVoid);
                    else map.terrainGrid.SetTerrain(cell, RZ_TowerHallDefOf2.RZ_DuneView ?? RZ_TowerInDefOf.RZ_TowerVoid);
                    continue;
                }
                map.terrainGrid.SetTerrain(cell, RZ_TowerHallDefOf2.RZ_BalconyStone ?? RZ_TowerInDefOf.RZ_TowerFloor);
                map.roofGrid.SetRoof(cell, null);
                if (d > r - 0.7f && !tower) TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_Balustrade ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map);
            }
            if (TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_BalconyHole, c + new IntVec3(0, 0, 2), map) is Building_TowerStairs back) back.to = TowerFloor.Alcyone;
            // The birds. (Somebody noticed later they were watching.)
            for (int i = 0, made = 0; i < 80 && made < 12; i++)
            {
                IntVec3 at = At(c, Rand.Range(95f, 265f), Rand.Range(1.5f, r - 1.2f));
                if (at.InBounds(map) && at.Standable(map) && at.GetEdifice(map) == null && RZ_TowerHallDefOf2.RZ_Doves != null) { TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_Doves, at, map); made++; }
            }
        }
    }

    /// <summary>The curtain of vines over the Green Room's door. It parts for anyone who comes close; go through it,
    /// and you're in the Green Room.</summary>
    public class Building_VineCurtain : Building_TowerStairs
    {
        private bool open;
        private static Graphic openGraphic;

        public Building_VineCurtain() { to = TowerFloor.GreenRoom; }

        public override string Label => def.label;
        public override int UseTicks(int mode) => 30;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            if (Tower?.greenRoom != true || to != TowerFloor.GreenRoom) yield break;
            // The room's spirit only lets in so many at once: four, at most.
            int inside = Map.mapPawns.AllPawnsSpawned.Count(x => TowerLayout.On(x.Position, TowerFloor.GreenRoom) && (x.RaceProps.Humanlike || x.Faction == Faction.OfPlayer));
            if (inside >= 4) { yield return new FloatMenuOption("RZ_GreenRoomFull".Translate(), null); yield break; }
            yield return Opt(p, "RZ_EnterGreenRoom".Translate());
        }

        protected override void Tick()
        {
            base.Tick();
            if (!this.IsHashIntervalTick(30)) return;
            bool near = false;
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
                if (p.Position.InHorDistOf(Position, 2.9f)) { near = true; break; }
            if (near == open) return;
            open = near;
            if (FxManager.On && Find.CurrentMap == Map)
                FxManager.Add(Map, new FxMotes { at = DrawPos, radius = 0.6f, rise = 0.6f, count = 5, col = new Color(0.45f, 0.8f, 0.35f), size = 0.12f, fall = true, life = 1f });
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!open) { base.DrawAt(drawLoc, flip); return; }
            openGraphic ??= GraphicDatabase.Get<Graphic_Single>(def.graphicData.texPath + "_Open", ShaderDatabase.Cutout, def.graphicData.drawSize, Color.white);
            openGraphic.Draw(drawLoc, Rot4.North, this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref open, "open");
        }
    }

    /// <summary>A place in Alcyone's hallway where the wall is false (warped space, or an illusion). Crawl through the
    /// gap at its foot and you come out on a balcony. Also used for the way back in.</summary>
    public class Building_CrawlThrough : Building_TowerStairs
    {
        public override string Label => def.label;
        public override int UseTicks(int mode) => 150;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            yield return Opt(p, (to == TowerFloor.Balcony ? "RZ_CrawlOut" : "RZ_CrawlIn").Translate());
        }
    }

    /// <summary>The door of light at the near end of the Corridor of Memories: wake up, back in the library.</summary>
    public class Building_CorridorWake : Building_TowerStairs
    {
        public override string Label => def.label;
        public override int UseTicks(int mode) => 60;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_CorridorWakeUp".Translate()); }
    }

    /// <summary>The girl at the end of the corridor, in the light. She has been here since before she could have been
    /// born, and she is very glad of company.</summary>
    public class Building_CorridorGirl : Building_TowerFeature
    {
        private List<int> spoken = new List<int>();

        public override int UseTicks(int mode) => 300;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            yield return Opt(p, "RZ_CorridorSpeak".Translate());
            if (RBDComponent.IsHolder(p)) yield return Opt(p, "RZ_CorridorConfess".Translate(), 1);
            yield return Opt(p, "RZ_CorridorFollow".Translate(), 2);
        }

        public override void Use(Pawn p, int mode)
        {
            if (mode == 2)
            {
                // Past the light at the end: the white world she was born in.
                WhiteRoom.Enter(p);
                return;
            }
            if (mode == 1)
            {
                // What happens in the Corridor of Memories doesn't get out, not even to the Witch.
                ThoughtDef th = DefDatabase<ThoughtDef>.GetNamedSilentFail("RZ_Unburdened");
                if (th != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(th);
                Find.LetterStack.ReceiveLetter("RZ_CorridorGirlLabel".Translate(), "RZ_CorridorConfessed".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, this);
                return;
            }
            bool first = !spoken.Contains(p.thingIDNumber);
            spoken.AddDistinct(p.thingIDNumber);
            Find.LetterStack.ReceiveLetter("RZ_CorridorGirlLabel".Translate(), (first ? "RZ_CorridorGirl" : "RZ_CorridorGirlAgain").Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, this);
            if (first)
            {
                InspirationDef ins = DefDatabase<InspirationDef>.AllDefsListForReading.Where(x => x.Worker.InspirationCanOccur(p)).RandomElementWithFallback();
                if (ins != null) p.mindState?.inspirationHandler?.TryStartInspiration(ins, "RZ_CorridorInspired".Translate());
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref spoken, "spoken", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) spoken ??= new List<int>();
        }
    }

    /// <summary>On the balcony: the view, and the birds.</summary>
    public static class BalconyEvents
    {
        public static void Tick(Map map, int now)
        {
            // Before Taygeta is passed, the hidden stair's spot shimmers now and then, if you're looking right at it.
            if (now % 420 == 17 && FxManager.On && Find.CurrentMap == map && RZ_TowerHallDefOf2.RZ_HiddenStairs != null)
                foreach (Thing h in map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_HiddenStairs))
                    FxManager.Add(map, new FxMist { at = h.DrawPos, radius = 0.9f, col = new Color(0.9f, 0.92f, 1f, 0.18f), puffs = 3, life = 2f });
            if (now % 250 != 17 || RZ_TowerHallDefOf2.RZ_BalconyView == null) return;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                if (TowerLayout.On(p.Position, TowerFloor.Balcony)) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_TowerHallDefOf2.RZ_BalconyView);
        }
    }

    /// <summary>The Green Room's great tree. Fireflies drift round it.</summary>
    public class Building_GreenTree : Building
    {
        protected override void Tick()
        {
            base.Tick();
            if (!this.IsHashIntervalTick(40) || !FxManager.On || Find.CurrentMap != Map) return;
            if (!Find.CameraDriver.CurrentViewRect.ExpandedBy(10).Contains(Position)) return;
            // Fireflies, rising out of the ground all over the room.
            IntVec3 room = TowerLayout.FloorAt(Position) == TowerFloor.GreenRoom ? TowerLayout.Center(TowerFloor.GreenRoom) : Position;
            FxManager.Add(Map, new FxFireflies { centre = room.ToVector3Shifted(), radius = TowerLayout.Radius(TowerFloor.GreenRoom) - 1.5f, count = 10, seed = Rand.Int });
        }
    }

    /// <summary>Fireflies: points of gold that rise slowly out of the ground, drift, twinkle and fade. Now and then a big
    /// bright one.</summary>
    public class FxFireflies : FxEffect
    {
        public Vector3 centre;
        public float radius = 10f;
        public int count = 10;
        private static readonly Color Gold = new Color(1f, 0.84f, 0.32f), Core = new Color(1f, 0.97f, 0.75f);
        public FxFireflies() { life = 7f; }

        public override void Draw(FxDraw d, float age)
        {
            for (int k = 0; k < count; k++)
            {
                float start = FxMath.Range(seed, k, 0f, 1.6f), span = FxMath.Range(seed, k + 40, 3.6f, 5.4f);
                float u = (age - start) / span;
                if (u <= 0f || u >= 1f) continue;
                float ang = FxMath.Range(seed, k + 80, 0f, 360f), rr = radius * Mathf.Sqrt(FxMath.Hash(seed, k + 120));
                Vector3 p = centre + FxMath.Dir(ang) * rr;
                p += Vector3.forward * FxMath.Range(seed, k + 160, 1.2f, 2.8f) * FxMath.OutCubic(u);
                p += Vector3.right * FxMath.Noise(u * 2.2f + k * 1.7f, seed) * 0.7f;
                float tw = 0.6f + 0.4f * Mathf.Sin(age * FxMath.Range(seed, k + 200, 4f, 9f) + k);
                float a = Mathf.Clamp01(u / 0.2f) * Mathf.Clamp01((1f - u) / 0.3f) * tw;
                bool big = FxMath.Hash(seed, k + 240) < 0.12f;
                float s = big ? FxMath.Range(seed, k + 280, 0.45f, 0.7f) : FxMath.Range(seed, k + 280, 0.12f, 0.22f);
                d.Sprite(FxMats.Glow, FxMath.A(Gold, a * (big ? 0.4f : 0.45f)), p, s * (big ? 2.2f : 3f), 0f, 0.0045f);
                d.Sprite(FxMats.Glow, FxMath.A(Core, a), p, s, 0f, 0.0046f);
            }
        }
    }
}
