using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The outside of the tower, as three places rather than one: you cross the Augria Dunes; you find the true path
    // through Sand Time (only in a sandstorm, and only by following the birds); and beyond the fold, the field of
    // flowers round the foot of the Pleiades Watchtower, where the bears sleep and Shaula watches from the balcony.
    //
    //   z 124..257  the flower field and the tower (reached only through Sand Time)
    //   z 111..123  Sand Time: folded space nothing can cross, except at the rift
    //   z   2..110  the Augria Dunes, where travellers arrive
    //
    // Everything east of the interior line is the tower's inside, as before.

    [DefOf]
    public static class RZ_DunesDefOf
    {
        public static TerrainDef RZ_SandTimeFold;
        public static ThingDef RZ_SandTimeRift;
        public static ThingDef RZ_SandTimeReturn;
        public static ThingDef RZ_BurningPile;
        static RZ_DunesDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DunesDefOf));
    }

    public static class DunesZones
    {
        public const int WallZ0 = 111, WallZ1 = 123, EastX = 133;
        public static bool InDunes(IntVec3 c) => c.x <= EastX && c.z < WallZ0;
        public static bool InField(IntVec3 c) => c.x <= EastX && c.z > WallZ1;
        public static IntVec3 ReturnSpot => new IntVec3(TowerLayout.DunesCenter.x, 0, WallZ1 + 3);

        /// <summary>Lay the fold across the map, close off the field's outer edges, and put the rift and its way back.</summary>
        public static void Build(Map map, AugriaMap a)
        {
            if (a != null) a.zones = true;
            TerrainDef fold = RZ_DunesDefOf.RZ_SandTimeFold ?? RZ_TowerInDefOf.RZ_TowerVoid;
            foreach (IntVec3 c in map.AllCells)
            {
                if (c.x > EastX) continue;
                bool wall = c.z >= WallZ0 && c.z <= WallZ1;
                // Nothing reaches the field from the map's edge: only through Sand Time.
                bool border = c.z > WallZ1 && (c.x <= 1 || c.x >= EastX - 1 || c.z >= map.Size.z - 2);
                if (!wall && !border) continue;
                foreach (Thing t in c.GetThingList(map).ToList())
                {
                    if (t is Pawn p) { IntVec3 to = CellFinder.RandomClosewalkCellNear(new IntVec3(c.x, 0, WallZ0 - 4), map, 6); p.Position = to; p.Notify_Teleported(); }
                    else t.Destroy();
                }
                map.terrainGrid.SetTerrain(c, fold);
            }
            Relocate(map);
            TowerBuilder.Spawn(RZ_DunesDefOf.RZ_SandTimeReturn, ReturnSpot, map);
        }

        /// <summary>Each Sand Time the gap opens somewhere else along the fold.</summary>
        public static void Relocate(Map map)
        {
            foreach (Thing old in map.listerThings.ThingsOfDef(RZ_DunesDefOf.RZ_SandTimeRift).ToList()) old.Destroy();
            for (int k = 0; k < 40; k++)
            {
                var at = new IntVec3(Rand.Range(8, EastX - 8), 0, WallZ0 - 1);
                if (!at.InBounds(map) || !at.Standable(map)) continue;
                TowerBuilder.Spawn(RZ_DunesDefOf.RZ_SandTimeRift, at, map);
                return;
            }
        }

        public static Thing Rift(Map map) => RZ_DunesDefOf.RZ_SandTimeRift == null ? null : map.listerThings.ThingsOfDef(RZ_DunesDefOf.RZ_SandTimeRift).FirstOrDefault();

        /// <summary>While the gap is open, birds fly to it out of the dunes: follow them.</summary>
        public static void Birds(Map map, AugriaMap a, int now)
        {
            if (!FxManager.On || Find.CurrentMap != map || now % 180 != 7) return;
            Thing rift = Rift(map);
            if (rift == null) return;
            CellRect view = Find.CameraDriver.CurrentViewRect;
            IntVec3 from = view.RandomCell;
            if (!InDunes(from)) from = new IntVec3(Rand.Range(10, EastX - 10), 0, Rand.Range(20, WallZ0 - 20));
            FxManager.Add(map, new FxBirds { from = from.ToVector3Shifted(), to = rift.DrawPos + new Vector3(0f, 0f, 4f), count = Rand.Range(4, 8), seed = Rand.Int, life = 6f });
        }

        /// <summary>Magic that cancels magic, cast in or near the fold, unravels the warped space round the tower, and
        /// everyone in the field falls through into the Sand Palace below, scattered.</summary>
        public static void Unravel(Map map, AugriaMap a, Pawn caster)
        {
            TowerInterior t = TowerInterior.Of(map);
            var fallen = new List<Pawn>();
            if (t != null && t.palace2)
            {
                List<IntVec3> rooms = new List<IntVec3>();
                for (int c = 0; c < PalaceGeo.Cols; c++)
                    for (int r = 0; r < PalaceGeo.Rows; r++)
                        rooms.Add(new IntVec3(PalaceGeo.NodeX(c), 0, PalaceGeo.NodeZ(r)));
                rooms.Shuffle();
                int group = 0;
                foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(x => (x.Faction == Faction.OfPlayer || x.HostFaction == Faction.OfPlayer) && (InField(x.Position) || x.Position.InHorDistOf(caster.Position, 12f))).ToList())
                {
                    // In twos and threes, as Subaru woke up with only Ram, Patrasche and "Anastasia".
                    IntVec3 room = rooms[(group++ / 2) % rooms.Count];
                    TowerInterior.Move(p, CellFinder.RandomClosewalkCellNear(room, map, 2));
                    p.health.AddHediff(HediffDefOf.Anesthetic);
                    fallen.Add(p);
                }
            }
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = caster.DrawPos, col = new Color(0.86f, 0.72f, 0.48f), radius = 30f, count = 5 });
            FxManager.Shake(2f);
            Find.LetterStack.ReceiveLetter("RZ_SandTimeBrokenLabel".Translate(), (fallen.Count > 0 ? "RZ_SandTimeUnravel" : "RZ_SandTimeBroken").Translate(caster.Named("PAWN")),
                fallen.Count > 0 ? LetterDefOf.ThreatBig : LetterDefOf.PositiveEvent, fallen.Count > 0 ? new LookTargets(fallen) : new LookTargets(caster));
        }
    }

    /// <summary>The gap in Sand Time: during a sandstorm (or while someone with Clairvoyance has read the birds, or once
    /// the fold has been unravelled), the warped space has a way through, somewhere along it.</summary>
    public class Building_SandTimeRift : Building_TowerFeature
    {
        private AugriaMap A => AugriaMap.Of(Map);
        public override int UseTicks(int mode) => 90;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            if (A?.Open == true) yield return Opt(p, "RZ_RiftCross".Translate());
            else yield return new FloatMenuOption("RZ_RiftClosed".Translate(), null);
        }

        public override void Use(Pawn p, int mode)
        {
            if (A?.Open != true) return;
            List<Pawn> moved = TowerInterior.MoveParty(p, CellFinder.RandomClosewalkCellNear(new IntVec3(Position.x, 0, DunesZones.WallZ1 + 3), Map, 3));
            foreach (Pawn m in moved) A.AllowThrough(m);
            if (!A.crossed)
            {
                A.crossed = true;
                Find.LetterStack.ReceiveLetter("RZ_FieldLabel".Translate(), "RZ_Field".Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, p);
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            // Only there to see while it's open.
            if (A?.Open == true) base.DrawAt(drawLoc, flip);
        }

        public override string GetInspectString() => (A?.Open == true ? "RZ_RiftOpen" : "RZ_RiftShut").Translate();
    }

    /// <summary>Back out through Sand Time to the dunes. Going out is always possible; it's coming in that isn't.</summary>
    public class Building_SandTimeReturn : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 90;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_RiftBack".Translate()); }

        public override void Use(Pawn p, int mode)
        {
            Thing rift = DunesZones.Rift(Map);
            int x = rift?.Position.x ?? Position.x;
            TowerInterior.MoveParty(p, CellFinder.RandomClosewalkCellNear(new IntVec3(x, 0, DunesZones.WallZ0 - 4), Map, 3));
        }
    }

    /// <summary>White birds flying low over the dunes, all the same way: toward the gap in Sand Time.</summary>
    public class FxBirds : FxEffect
    {
        public Vector3 from, to;
        public int count = 5;
        private static Material bird;
        private static Material Bird => bird ??= MaterialPool.MatFrom("ReZero/Effects/Fx/Bird", ShaderDatabase.Transparent);

        public override void Draw(FxDraw d, float age)
        {
            float u = age / life;
            Vector3 dir = FxMath.Flat(to - from);
            float rot = dir.AngleFlat();
            for (int k = 0; k < count; k++)
            {
                float lag = FxMath.Range(seed, k, 0f, 0.15f);
                float t = Mathf.Clamp01((u - lag) / (1f - lag));
                if (t <= 0f || t >= 1f) continue;
                Vector3 side = FxMath.Perp(dir.normalized) * FxMath.Range(seed, k + 10, -2.5f, 2.5f);
                Vector3 p = Vector3.Lerp(from, to, FxMath.InOut(t)) + side * Mathf.Sin(t * Mathf.PI) + Vector3.forward * Mathf.Sin(t * Mathf.PI) * 2f;
                // Wings beat: the span narrows and opens, the body length stays.
                float flap = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(age * 9f + k * 1.3f));
                float a = Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((1f - t) / 0.15f);
                d.Sprite2(FxMats.Shade, new Color(0f, 0f, 0f, 0.16f * a), p + new Vector3(0.6f, 0f, -1.8f), 0.9f * flap, 0.45f, rot, 0.0039f);
                d.Sprite2(Bird, new Color(1f, 1f, 1f, a), p, 1.1f * flap, 1.1f, rot, 0.0045f + k * 0.00001f);
            }
        }
    }
}
