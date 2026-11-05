using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>Fog of war inside the tower and the Sand Palace. Everything inside starts hidden; arriving somewhere
    /// shows the room you're standing in (as far as its walls and doors), and opening a door shows what's behind it
    /// (the game does that part). The void between the floors is never shown.</summary>
    public static class TowerFog
    {
        public static bool Interior(IntVec3 c) => TowerLayout.Inside(c);

        private static bool Blocks(IntVec3 c, Map map)
        {
            TerrainDef t = c.GetTerrain(map);
            if (t == RZ_TowerInDefOf.RZ_TowerVoid || t == RZ_DunesDefOf.RZ_SandTimeFold) return true;
            Building e = c.GetEdifice(map);
            return e != null && (e.def.Fillage == FillCategory.Full || e is Building_Door);
        }

        /// <summary>Show the room around <paramref name="from"/>, up to its walls and doors.</summary>
        public static void Reveal(Map map, IntVec3 from)
        {
            if (map?.fogGrid == null || !from.InBounds(map) || !Interior(from)) return;
            FogGrid fog = map.fogGrid;
            var seen = new HashSet<IntVec3> { from };
            var queue = new Queue<IntVec3>();
            queue.Enqueue(from);
            int budget = 9000;
            while (queue.Count > 0 && budget-- > 0)
            {
                IntVec3 c = queue.Dequeue();
                if (fog.IsFogged(c)) fog.Unfog(c);
                if (c != from && Blocks(c, map)) continue;
                for (int i = 0; i < 8; i++)
                {
                    IntVec3 n = c + GenAdj.AdjacentCells[i];
                    if (!n.InBounds(map) || !Interior(n)) continue;
                    // Diagonal steps only show what's there; they don't carry on past a wall corner (and mustn't mark
                    // the cell as done, or the way to it straight on is never taken).
                    if (i >= 4) { if (fog.IsFogged(n)) fog.Unfog(n); continue; }
                    if (!seen.Add(n)) continue;
                    queue.Enqueue(n);
                }
            }
        }

        /// <summary>Anyone of ours standing next to fog, inside: show the room they're in (or, in a doorway, the rooms
        /// either side of it).</summary>
        public static void Explore(Map map)
        {
            if (map?.fogGrid == null) return;
            FogGrid fog = map.fogGrid;
            IReadOnlyList<Pawn> mine = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < mine.Count; i++)
            {
                Pawn p = mine[i];
                IntVec3 c = p.Position;
                if (!Interior(c)) continue;
                bool near = fog.IsFogged(c);
                for (int k = 0; k < 8 && !near; k++)
                {
                    IntVec3 n = c + GenAdj.AdjacentCells[k];
                    near = n.InBounds(map) && fog.IsFogged(n) && !Blocks(n, map);
                }
                if (near) Reveal(map, c);
            }
        }

        /// <summary>Hide the whole inside, then show again wherever the colony already stands.</summary>
        public static void FogInterior(Map map)
        {
            if (map?.fogGrid == null) return;
            CellRect inside = CellRect.FromLimits(TowerLayout.InteriorX, 0, map.Size.x - 1, map.Size.z - 1);
            map.fogGrid.Refog(inside);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => p.Faction == Faction.OfPlayer && Interior(p.Position)).ToList())
                Reveal(map, p.Position);
        }

        // ───── Doors on Shaula's floor ─────

        /// <summary>Each opening in the hall's ring of wall (except the vine-curtained one to the north) becomes one
        /// real door, the cells either side walled up. Safe to run on an older hall: openings with a door already are left.</summary>
        public static void HallDoors(Map map, IntVec3 c, float[] doors, float hallR, float wallR)
        {
            ThingDef stuff = DefDatabase<ThingDef>.GetNamedSilentFail("BlocksSandstone") ?? ThingDefOf.WoodLog;
            foreach (float d in doors)
            {
                if (TowerHalls.AngDistPublic(d, 0f) < 20f) continue;
                List<IntVec3> gap = GenRadial.RadialCellsAround(c, wallR + 0.1f, true)
                    .Where(x => x.InBounds(map) && x.DistanceTo(c) > hallR && x.DistanceTo(c) <= wallR
                                && TowerHalls.AngDistPublic(TowerHalls.AnglePublic(c, x), d) * Mathf.Deg2Rad * x.DistanceTo(c) <= 1.6f)
                    .ToList();
                if (gap.Count == 0 || gap.Any(x => x.GetEdifice(map) is Building_Door)) continue;
                // The door has to meet the hall and the room beyond square on (pawns can't slip past a wall corner
                // diagonally). Where the opening runs on the slant, a floor tile beside the door joins it to the hall.
                bool Inner(IntVec3 x) => GenAdj.CardinalDirections.Any(o => (x + o).DistanceTo(c) <= hallR);
                bool Outer(IntVec3 x) => GenAdj.CardinalDirections.Any(o => (x + o).DistanceTo(c) > wallR);
                float Off(IntVec3 x) => TowerHalls.AngDistPublic(TowerHalls.AnglePublic(c, x), d);
                IntVec3 best = IntVec3.Invalid, helper = IntVec3.Invalid;
                List<IntVec3> both = gap.Where(x => Inner(x) && Outer(x)).ToList();
                if (both.Count > 0) best = both.OrderBy(Off).First();
                else
                {
                    var pair = gap.Where(Outer).SelectMany(x => gap.Where(g => g.AdjacentToCardinal(x) && Inner(g)).Select(g => (x, g)))
                        .OrderBy(p => Off(p.x)).FirstOrDefault();
                    if (pair.x.IsValid && pair.x != default) { best = pair.x; helper = pair.g; }
                }
                if (!best.IsValid) continue;   // leave this opening as it was
                foreach (IntVec3 x in gap)
                {
                    if (x == best || x == helper || x.GetEdifice(map) != null || x.GetThingList(map).Any(t => t is Pawn)) continue;
                    TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerWall, x, map);
                }
                if (best.GetEdifice(map) != null || best.GetThingList(map).Any(t => t is Pawn)) continue;
                Thing door = ThingMaker.MakeThing(ThingDefOf.Door, stuff);
                GenSpawn.Spawn(door, best, map, WipeMode.Vanish);
            }
        }
    }
}
