using System;
using System.Collections.Generic;

namespace ReZeroAuthorities
{
    // The Sand Palace, under the tower: a warren of rooms and corridors. Explore far enough and a long corridor runs
    // east to a fork.
    //   Right (south): a long corridor to a plain iron wall that fades at a touch, then on past the seven doors that
    //   open to Witch Factors, to a hoard at the end.
    //   Left (north): a dead end with a crack of light in the wall. Go near it and the sand gives way, and you fall
    //   into the pit: a great round hollow with steep sand sides, a gallery of pillars above, bones, torches, dead
    //   bears and a Hungry Horse King. A stair at the bottom leads up into the tower.
    //
    // This file only plans the layout, on a plain grid (no game types), so the plan can be checked on its own.

    public enum PCell : byte { Void, Floor, Wall, Slope, Ledge }

    public struct PFeature
    {
        public string kind;
        public int x, z, index;
        public PFeature(string kind, int x, int z, int index = 0) { this.kind = kind; this.x = x; this.z = z; this.index = index; }
    }

    public class PalacePlan
    {
        public PCell[,] grid;
        public readonly List<PFeature> features = new List<PFeature>();
        public PCell At(int x, int z) => In(x, z) ? grid[x - PalaceGeo.X0, z - PalaceGeo.Z0] : PCell.Void;
        public bool In(int x, int z) => x >= PalaceGeo.X0 && x <= PalaceGeo.X1 && z >= PalaceGeo.Z0 && z <= PalaceGeo.Z1;
        public void Set(int x, int z, PCell c) { if (In(x, z)) grid[x - PalaceGeo.X0, z - PalaceGeo.Z0] = c; }
    }

    public static partial class PalaceGeo
    {
        // The palace fills the south of the tower's inside, below the first row of floors.
        public const int X0 = 135, Z0 = 1, X1 = 258, Z1 = 70;

        // The maze: a 5 × 6 lattice of rooms and junctions.
        public const int Cols = 5, Rows = 6, MazeX = 142, MazeZ = 8, StepX = 12, StepZ = 11;
        public static int NodeX(int col) => MazeX + col * StepX;
        public static int NodeZ(int row) => MazeZ + row * StepZ;
        public const int EntranceCol = 0, EntranceRow = 5, ExitCol = 4, ExitRow = 3;

        public const int ForkX = 216, ForkZ = 41;
        public const int CrackX = 216, CrackZ = 65;                  // in the wall at the end of the left path
        public const int FallZ0 = 58;                                // the sand gives way from here to the crack
        public const int IronX = 221;                                // the iron wall across the right path
        public static readonly int[,] Doors = { { 233, 20 }, { 245, 20 }, { 252, 14 }, { 246, 6 }, { 238, 6 }, { 230, 6 }, { 222, 6 } };

        public const int PitX = 241, PitZ = 50;
        public const float PitFloor = 10.5f, PitSlope = 13.5f, PitLedge = 16.5f;

        public static float PitDist(int x, int z) => (float)Math.Sqrt((x - PitX) * (x - PitX) + (z - PitZ) * (z - PitZ));

        public static PalacePlan Plan(int seed)
        {
            var rnd = new Random(seed);
            var p = new PalacePlan { grid = new PCell[X1 - X0 + 1, Z1 - Z0 + 1] };
            void Carve(int ax, int az, int bx, int bz)
            {
                for (int x = Math.Min(ax, bx); x <= Math.Max(ax, bx); x++)
                    for (int z = Math.Min(az, bz); z <= Math.Max(az, bz); z++)
                        p.Set(x, z, PCell.Floor);
            }

            // ── The maze ──
            var rx = new int[Cols, Rows];
            var rz = new int[Cols, Rows];
            var room = new bool[Cols, Rows];
            for (int c = 0; c < Cols; c++)
                for (int r = 0; r < Rows; r++)
                {
                    room[c, r] = rnd.NextDouble() < 0.62;
                    rx[c, r] = room[c, r] ? rnd.Next(2, 5) : 1;
                    rz[c, r] = room[c, r] ? rnd.Next(2, 5) : 1;
                }
            room[EntranceCol, EntranceRow] = true; rx[EntranceCol, EntranceRow] = 4; rz[EntranceCol, EntranceRow] = 3;
            room[ExitCol, ExitRow] = true; rx[ExitCol, ExitRow] = 3; rz[ExitCol, ExitRow] = 3;

            // A random spanning tree from the entrance, so every room can be reached, then a few loops so it's a
            // maze to explore and not just a tree.
            var seen = new bool[Cols, Rows];
            var edges = new List<(int, int, int, int)>();
            var stack = new Stack<(int, int)>();
            stack.Push((EntranceCol, EntranceRow));
            seen[EntranceCol, EntranceRow] = true;
            int[] dc = { 1, -1, 0, 0 }, dr = { 0, 0, 1, -1 };
            while (stack.Count > 0)
            {
                var (c, r) = stack.Peek();
                var next = new List<(int, int)>();
                for (int k = 0; k < 4; k++)
                {
                    int nc = c + dc[k], nr = r + dr[k];
                    if (nc >= 0 && nc < Cols && nr >= 0 && nr < Rows && !seen[nc, nr]) next.Add((nc, nr));
                }
                if (next.Count == 0) { stack.Pop(); continue; }
                var n = next[rnd.Next(next.Count)];
                seen[n.Item1, n.Item2] = true;
                edges.Add((c, r, n.Item1, n.Item2));
                stack.Push(n);
            }
            for (int k = 0; k < 6; k++)
            {
                int c = rnd.Next(Cols), r = rnd.Next(Rows);
                if (rnd.Next(2) == 0 && c + 1 < Cols) edges.Add((c, r, c + 1, r));
                else if (r + 1 < Rows) edges.Add((c, r, c, r + 1));
            }
            for (int c = 0; c < Cols; c++)
                for (int r = 0; r < Rows; r++)
                    Carve(NodeX(c) - rx[c, r], NodeZ(r) - rz[c, r], NodeX(c) + rx[c, r], NodeZ(r) + rz[c, r]);
            foreach (var (ac, ar, bc, br) in edges)
                if (ar == br) Carve(NodeX(ac), NodeZ(ar) - 1, NodeX(bc), NodeZ(br) + 1);
                else Carve(NodeX(ac) - 1, NodeZ(ar), NodeX(bc) + 1, NodeZ(br));

            // ── The long corridor east, and the fork ──
            Carve(NodeX(ExitCol), ForkZ - 1, ForkX + 1, ForkZ + 1);
            // Left: north to the dead end and its crack of light.
            Carve(ForkX - 1, ForkZ, ForkX + 1, CrackZ - 1);
            // Right: south, then east past the iron wall and the first two doors, south past the third, and west past
            // the last four into the hoard.
            Carve(ForkX - 1, 19, ForkX + 1, ForkZ);
            Carve(ForkX - 1, 19, 253, 21);
            Carve(251, 5, 253, 21);
            Carve(219, 5, 253, 7);
            Carve(208, 2, 218, 10);

            // Walls round every open cell.
            var walls = new List<(int, int)>();
            for (int x = X0; x <= X1; x++)
                for (int z = Z0; z <= Z1; z++)
                {
                    if (p.At(x, z) != PCell.Void) continue;
                    bool edge = false;
                    for (int ox = -1; ox <= 1 && !edge; ox++)
                        for (int oz = -1; oz <= 1 && !edge; oz++)
                            if (p.At(x + ox, z + oz) == PCell.Floor) edge = true;
                    if (edge) walls.Add((x, z));
                }
            foreach (var (x, z) in walls) p.Set(x, z, PCell.Wall);

            // The doors stand across the corridor, the cells either side walled up.
            for (int i = 0; i < Doors.GetLength(0); i++)
            {
                int x = Doors[i, 0], z = Doors[i, 1];
                bool vertical = x == 252;
                if (vertical) { p.Set(x - 1, z, PCell.Wall); p.Set(x + 1, z, PCell.Wall); }
                else { p.Set(x, z - 1, PCell.Wall); p.Set(x, z + 1, PCell.Wall); }
                p.features.Add(new PFeature("door", x, z, i + 1));
            }
            // (To most eyes the doors are only iron walls: see Building_PalaceDoor.)
            p.features.Add(new PFeature("crack", CrackX, CrackZ));

            // ── The pit ──
            for (int x = PitX - 18; x <= PitX + 18; x++)
                for (int z = PitZ - 18; z <= PitZ + 18; z++)
                {
                    float d = PitDist(x, z);
                    if (d <= PitFloor) p.Set(x, z, PCell.Floor);
                    else if (d <= PitSlope) p.Set(x, z, PCell.Slope);
                    else if (d <= PitLedge) p.Set(x, z, PCell.Ledge);
                    else if (d <= PitLedge + 1.2f) p.Set(x, z, PCell.Wall);
                }

            // ── Features ──
            int ex = NodeX(EntranceCol), ez = NodeZ(EntranceRow);
            p.features.Add(new PFeature("stairsUp", ex - 3, ez + 1));
            p.features.Add(new PFeature("torch", ex + 3, ez + 2));
            p.features.Add(new PFeature("torch", ex - 3, ez - 2));
            var rooms = new List<(int, int)>();
            for (int c = 0; c < Cols; c++)
                for (int r = 0; r < Rows; r++)
                    if (room[c, r] && !(c == EntranceCol && r == EntranceRow)) rooms.Add((c, r));
            // Shuffle the rooms, then give the first few a chest and some a torch.
            for (int i = rooms.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (rooms[i], rooms[j]) = (rooms[j], rooms[i]); }
            for (int i = 0; i < rooms.Count; i++)
            {
                var (c, r) = rooms[i];
                int x = NodeX(c), z = NodeZ(r);
                if (i < 5) p.features.Add(new PFeature("chest", x + rx[c, r] - 1, z + rz[c, r] - 1));
                if (i % 2 == 0) p.features.Add(new PFeature("torch", x - rx[c, r] + 1, z + rz[c, r] - 1));
                if (i % 3 == 0) p.features.Add(new PFeature("bones", x + rnd.Next(-rx[c, r] + 1, rx[c, r]), z + rnd.Next(-rz[c, r] + 1, rz[c, r])));
            }
            // The door that stands without support in the middle of the upper layer, where the miasma comes from.
            p.features.Add(new PFeature("miasmaDoor", NodeX(2), NodeZ(3)));
            // Hungry Horse Kings infest the place, the left path above all.
            p.features.Add(new PFeature("horse", ForkX, ForkZ + 6));
            p.features.Add(new PFeature("horse", ForkX, ForkZ + 11));
            p.features.Add(new PFeature("horse", NodeX(3), NodeZ(1)));
            // In the pit: the pile of burning bear corpses you can smell from the left path.
            p.features.Add(new PFeature("burnPile", PitX - 4, PitZ - 3));
            // The hoard behind the seventh door.
            p.features.Add(new PFeature("hoard", 212, 6));
            p.features.Add(new PFeature("torch", 209, 9));
            p.features.Add(new PFeature("torch", 217, 3));

            // The pit: the stair up, places to try the climb, pillars and torches on the gallery, bones, dead bears.
            p.features.Add(new PFeature("pitStairs", PitX, PitZ + 9));
            foreach (int a in new[] { 45, 135, 225, 315 })
            {
                double ra = a * Math.PI / 180.0;
                p.features.Add(new PFeature("climb", PitX + (int)Math.Round(Math.Sin(ra) * 9.6), PitZ + (int)Math.Round(Math.Cos(ra) * 9.6)));
            }
            for (int i = 0; i < 12; i++)
            {
                double ra = (i * 30 + 15) * Math.PI / 180.0;
                p.features.Add(new PFeature(i % 3 == 1 ? "ledgeTorch" : "pillar", PitX + (int)Math.Round(Math.Sin(ra) * 15), PitZ + (int)Math.Round(Math.Cos(ra) * 15)));
            }
            foreach (int a in new[] { 100, 200, 300 })
            {
                double ra = a * Math.PI / 180.0;
                p.features.Add(new PFeature("torch", PitX + (int)Math.Round(Math.Sin(ra) * 8.5), PitZ + (int)Math.Round(Math.Cos(ra) * 8.5)));
            }
            for (int i = 0; i < 22; i++)
            {
                double ra = rnd.NextDouble() * Math.PI * 2, rr = Math.Sqrt(rnd.NextDouble()) * 9;
                p.features.Add(new PFeature("bones", PitX + (int)Math.Round(Math.Sin(ra) * rr), PitZ + (int)Math.Round(Math.Cos(ra) * rr)));
            }
            for (int i = 0; i < 4; i++)
            {
                double ra = (i * 90 + rnd.Next(-30, 30)) * Math.PI / 180.0, rr = 4 + rnd.NextDouble() * 4;
                p.features.Add(new PFeature("deadBear", PitX + (int)Math.Round(Math.Sin(ra) * rr), PitZ + (int)Math.Round(Math.Cos(ra) * rr)));
            }
            return p;
        }
    }
}
