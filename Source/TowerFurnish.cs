using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_FurnishDefOf
    {
        public static ThingDef RZ_LibraryWallShelf;
        static RZ_FurnishDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_FurnishDefOf));
    }

    /// <summary>The lived-in parts of Shaula's floor and the library: lamps in the side rooms, beds in Shaula's
    /// quarters, windows set into the walls, the crawl-through gap on a straight run of the hall's wall, the balcony's
    /// way back in, and low bookcases along the library's walls. Safe on an older tower: it only adds what's missing.</summary>
    public static class TowerFurnish
    {
        private static IntVec3 C => TowerLayout.Center(TowerFloor.Alcyone);
        private static int R => TowerLayout.Radius(TowerFloor.Alcyone);
        private static readonly (float a0, float a1)[] Rooms = { (62f, 118f), (182f, 238f), (242f, 298f), (302f, 334f) };

        public static bool Rebuilt(Map map) => RZ_HallDefOf.RZ_ShaftHole != null && map.listerThings.ThingsOfDef(RZ_HallDefOf.RZ_ShaftHole).Any();

        public static void All(Map map)
        {
            if (!Rebuilt(map)) return;
            Try("split walls", () => TowerHalls.SplitWalls(map));
            Try("lights", () => Lights(map));
            Try("beds", () => Beds(map));
            Try("windows", () => Windows(map));
            Try("fake wall", () => FakeWall(map));
            Try("balcony", () => Balcony(map));
            if (RZ_TaygetaDefOf.RZ_LibraryDesk != null && map.listerThings.ThingsOfDef(RZ_TaygetaDefOf.RZ_LibraryDesk).Any()) Try("library", () => Library(map));
        }

        private static void Try(string what, Action a)
        {
            try { a(); } catch (Exception e) { Log.Warning("[Re:Zero] Furnishing the tower (" + what + "): " + e.Message); }
        }

        private static float Ang(IntVec3 x) => TowerHalls.AnglePublic(C, x);
        private static bool InSector(float a, float a0, float a1) => a >= a0 && a <= a1;

        private static bool FreeRoom(Map map, IntVec3 x, float a0, float a1)
        {
            if (!x.InBounds(map) || !x.Standable(map) || x.GetEdifice(map) != null) return false;
            if (x.GetThingList(map).Any(t => t.def.category == ThingCategory.Building || t is Pawn)) return false;
            float d = x.DistanceTo(C);
            return d > TowerHalls.HallWallR + 0.8f && d < R - 0.4f && InSector(Ang(x), a0, a1);
        }

        private static IntVec3 Near(IntVec3 at, Func<IntVec3, bool> ok, float rad = 3.5f) =>
            GenRadial.RadialCellsAround(at, rad, true).Where(ok).OrderBy(x => x.DistanceToSquared(at)).FirstOrDefault();

        // ── Lamps ──

        public static void Lights(Map map)
        {
            foreach (var (a0, a1) in Rooms)
            {
                IntVec3 want = TowerHalls.At(C, (a0 + a1) / 2f, (TowerHalls.HallWallR + R) / 2f + 0.5f);
                if (map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_TowerLamp).Any(l => l.Position.InHorDistOf(want, 5f))) continue;
                IntVec3 at = Near(want, x => FreeRoom(map, x, a0, a1));
                if (at.IsValid && at != default) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerLamp, at, map);
            }
        }

        // ── Beds in Shaula's quarters ──

        public static void Beds(Map map)
        {
            ThingDef bed = ThingDefOf.Bed;
            if (bed == null) return;
            const float a0 = 182f, a1 = 238f;
            int have = map.listerThings.ThingsOfDef(bed).Count(b => InSector(Ang(b.Position), a0, a1) && b.Position.DistanceTo(C) > TowerHalls.HallWallR && b.Position.DistanceTo(C) < R + 1);
            foreach (float a in new[] { 194f, 210f, 226f })
            {
                if (have >= 3) return;
                IntVec3 want = TowerHalls.At(C, a, R - 2.2f);
                bool placed = false;
                foreach (IntVec3 at in GenRadial.RadialCellsAround(want, 3f, true).OrderBy(x => x.DistanceToSquared(want)))
                {
                    foreach (Rot4 rot in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
                    {
                        CellRect rect = GenAdj.OccupiedRect(at, rot, bed.size);
                        // Keep the cell at the foot clear too, so nobody's boxed in.
                        if (!rect.Cells.All(x => FreeRoom(map, x, a0, a1))) continue;
                        Thing b = ThingMaker.MakeThing(bed, ThingDefOf.WoodLog);
                        GenSpawn.Spawn(b, at, map, rot);
                        if (Faction.OfPlayerSilentFail != null) b.SetFaction(Faction.OfPlayer);
                        placed = true;
                        have++;
                        break;
                    }
                    if (placed) break;
                }
            }
        }

        // ── Windows set into the wall ──

        private static bool WallFacingSouth(Map map, IntVec3 x, Func<IntVec3, bool> roomFloor)
        {
            if (!x.InBounds(map) || x.GetEdifice(map)?.def != RZ_TowerInDefOf.RZ_TowerWall) return false;
            IntVec3 s = x + IntVec3.South, e = x + IntVec3.East, w = x + IntVec3.West;
            return roomFloor(s) && e.InBounds(map) && w.InBounds(map) && e.GetEdifice(map) != null && w.GetEdifice(map) != null
                   && !(e.GetEdifice(map) is Building_Door) && !(w.GetEdifice(map) is Building_Door);
        }

        public static void Windows(Map map)
        {
            ThingDef win = RZ_TowerHallDefOf2.RZ_WindowNiche;
            if (win == null) return;
            // The old windows stood on the floor like furniture.
            foreach (Thing old in map.listerThings.ThingsOfDef(win).ToList())
                if (!Walled(map, old.Position)) old.Destroy();
            foreach (var (a0, a1) in Rooms)
            {
                if (map.listerThings.ThingsOfDef(win).Any(t => InSector(Ang(t.Position), a0 - 4f, a1 + 4f) && t.Position.DistanceTo(C) > TowerHalls.HallR)) continue;
                float mid = (a0 + a1) / 2f;
                IntVec3 best = GenRadial.RadialCellsAround(C, R + 1.6f, true)
                    .Where(x => x.DistanceTo(C) > TowerHalls.HallR && InSector(Ang(x), a0 - 6f, a1 + 6f)
                                && WallFacingSouth(map, x, s => s.InBounds(map) && s.Standable(map) && s.GetEdifice(map) == null && InSector(Ang(s), a0, a1) && s.DistanceTo(C) > TowerHalls.HallWallR))
                    .OrderBy(x => TowerHalls.AngDistPublic(Ang(x), mid)).FirstOrDefault();
                if (best.IsValid && best != default) TowerBuilder.Spawn(win, best, map);
            }
        }

        private static bool Walled(Map map, IntVec3 x) =>
            (x + IntVec3.East).GetEdifice(map) != null && (x + IntVec3.West).GetEdifice(map) != null;

        // ── The crawl-through gap: a straight stretch of the hall's wall, its face toward the hall ──

        public static void FakeWall(Map map)
        {
            ThingDef fake = RZ_TowerHallDefOf2.RZ_FakeWall;
            if (fake == null) return;
            bool HallFloor(IntVec3 s) => s.InBounds(map) && s.DistanceTo(C) <= TowerHalls.HallR && s.Standable(map);
            bool Good(IntVec3 x)
            {
                float d = x.DistanceTo(C), a = Ang(x);
                if (d <= TowerHalls.HallR || d > TowerHalls.HallWallR) return false;
                if (TowerHalls.AngDistPublic(a, 0f) < 24f) return false;
                if (GenRadial.RadialDistinctThingsAround(x, map, 2.5f, true).Any(t => t is Building_Door)) return false;
                IntVec3 s = x + IntVec3.South, e = x + IntVec3.East, w = x + IntVec3.West;
                Building be = e.InBounds(map) ? e.GetEdifice(map) : null, bw = w.InBounds(map) ? w.GetEdifice(map) : null;
                return HallFloor(s) && be != null && bw != null && be.def == RZ_TowerInDefOf.RZ_TowerWall && bw.def == RZ_TowerInDefOf.RZ_TowerWall;
            }
            List<Thing> fakes = map.listerThings.ThingsOfDef(fake).Where(t => TowerLayout.On(t.Position, TowerFloor.Alcyone)).ToList();
            if (fakes.Count > 0 && fakes.All(t => Good(t.Position))) return;
            foreach (Thing f in fakes) { IntVec3 at = f.Position; f.Destroy(); TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, at, map); }
            IntVec3 best = GenRadial.RadialCellsAround(C, TowerHalls.HallWallR + 0.2f, true)
                .Where(x => x.InBounds(map) && x.GetEdifice(map)?.def == RZ_TowerInDefOf.RZ_TowerWall && Good(x))
                .OrderBy(x => Mathf.Min(TowerHalls.AngDistPublic(Ang(x), 40f), TowerHalls.AngDistPublic(Ang(x), 320f))).FirstOrDefault();
            if (!best.IsValid || best == default) return;
            if (TowerBuilder.Spawn(fake, best, map) is Building_TowerStairs crawl) crawl.to = TowerFloor.Balcony;
        }

        // ── The balcony's way back in: in the tower wall behind the balcony, square in the middle of it ──

        public static void Balcony(Map map)
        {
            ThingDef hole = RZ_TowerHallDefOf2.RZ_BalconyHole;
            if (hole == null) return;
            IntVec3 c = TowerLayout.Center(TowerFloor.Balcony);
            IntVec3 at = c + new IntVec3(0, 0, 3);
            if (!at.InBounds(map)) return;
            List<Thing> holes = map.listerThings.ThingsOfDef(hole).ToList();
            if (holes.Count == 1 && holes[0].Position == at) return;
            foreach (Thing h in holes) h.Destroy();
            if (TowerBuilder.Spawn(hole, at, map) is Building_TowerStairs back) back.to = TowerFloor.Alcyone;
        }

        // ── The library: lamps, and low bookcases along its walls ──

        public static void Library(Map map)
        {
            IntVec3 lc = TowerLayout.Center(TowerFloor.Taygeta);
            int lr = TowerLayout.Radius(TowerFloor.Taygeta);
            bool Free(IntVec3 x) => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && x.DistanceTo(lc) < lr + 0.3f
                                    && !x.GetThingList(map).Any(t => t.def.category == ThingCategory.Building || t is Pawn);
            foreach (float a in new[] { 45f, 135f, 225f, 315f })
            {
                IntVec3 want = TowerHalls.At(lc, a, 9.5f);
                if (map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_TowerLamp).Any(l => l.Position.InHorDistOf(want, 3f))) continue;
                IntVec3 at = Near(want, Free, 2.5f);
                if (at.IsValid && at != default) TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerLamp, at, map);
            }
            ThingDef shelf = RZ_FurnishDefOf.RZ_LibraryWallShelf, wall = RZ_TaygetaDefOf.RZ_LibraryWall;
            if (shelf == null || wall == null) return;
            List<Thing> keepClear = map.listerThings.AllThings.Where(t => (t is Building_TowerStairs || t.def == RZ_TaygetaDefOf.RZ_LibraryDesk) && t.Position.InHorDistOf(lc, lr + 1)).ToList();
            foreach (IntVec3 x in GenRadial.RadialCellsAround(lc, lr + 0.3f, true))
            {
                if (!Free(x) || x.DistanceTo(lc) < lr - 2.5f) continue;
                if (!GenAdj.CardinalDirections.Any(o => { IntVec3 n = x + o; return n.InBounds(map) && n.GetEdifice(map)?.def == wall; })) continue;
                if (keepClear.Any(t => t.Position.InHorDistOf(x, 2.5f))) continue;
                TowerBuilder.Spawn(shelf, x, map);
            }
        }
    }
}
