using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    /// <summary>Something in the tower a pawn walks up to and uses (the job is the same for all of them). Lets other
    /// building classes (the Dubs Bad Hygiene well, for one) join in without deriving from Building_TowerFeature.</summary>
    public interface ITowerUsable
    {
        int UseTicks(int mode);
        void Use(Pawn p, int mode);
    }

    public static class TowerUse
    {
        public static FloatMenuOption Option(Pawn p, Thing t, string label, int mode = 0)
        {
            if (!p.CanReach(t, PathEndMode.Touch, Danger.Deadly)) return new FloatMenuOption(label + " (" + "NoPath".Translate() + ")", null);
            return new FloatMenuOption(label, () =>
            {
                Job j = JobMaker.MakeJob(RZ_TowerInDefOf.RZ_TowerUse, t);
                j.count = mode;
                p.jobs.TryTakeOrderedJob(j, JobTag.Misc);
            });
        }
    }

    /// <summary>The tower's walls: one texture per set of joined sides (north 1, east 2, south 4, west 8), so runs of
    /// wall join up, corners turn, and only the open sides show an edge. Textures: path_0 … path_15.</summary>
    public class Graphic_TowerWall : Graphic
    {
        private readonly Material[] mats = new Material[16];

        public override Material MatSingle => mats[0];

        public override void Init(GraphicRequest req)
        {
            data = req.graphicData;
            path = req.path;
            color = req.color;
            colorTwo = req.colorTwo;
            drawSize = req.drawSize;
            for (int i = 0; i < 16; i++) mats[i] = MaterialPool.MatFrom(path + "_" + i, req.shader, color);
        }

        public override Graphic GetColoredVersion(Shader newShader, Color newColor, Color newColorTwo) =>
            GraphicDatabase.Get<Graphic_TowerWall>(path, newShader, drawSize, newColor, newColorTwo, data);

        public override Material MatAt(Rot4 rot, Thing thing = null) => thing != null && thing.Spawned ? mats[Mask(thing)] : mats[0];

        public override Material MatSingleFor(Thing thing) => MatAt(Rot4.North, thing);

        private static bool Joins(Thing t, IntVec3 c)
        {
            Map m = t.Map;
            if (m == null || !c.InBounds(m)) return false;
            Building e = c.GetEdifice(m);
            return e != null && (e.def == t.def || (Group(e.def) is string g && g == Group(t.def)));
        }

        /// <summary>Different walls that still join up: the Sand Palace's iron doors sit flush in its brick.</summary>
        private static string Group(ThingDef d) =>
            d.defName == "RZ_PalaceWall" || d.defName == "RZ_PalaceDoor" || d.defName == "RZ_PalaceIronWall" ? "palace"
            : d.defName == "RZ_TowerWall" || d.defName == "RZ_FakeWall" || d.defName == "RZ_WindowNiche" || d.defName == "RZ_BalconyHole" ? "tower" : null;

        public static int Mask(Thing t)
        {
            IntVec3 c = t.Position;
            int m = 0;
            if (Joins(t, c + IntVec3.North)) m |= 1;
            if (Joins(t, c + IntVec3.East)) m |= 2;
            if (Joins(t, c + IntVec3.South)) m |= 4;
            if (Joins(t, c + IntVec3.West)) m |= 8;
            return m;
        }

        public override void Print(SectionLayer layer, Thing thing, float extraRotation)
        {
            Printer_Plane.PrintPlane(layer, thing.TrueCenter(), Vector2.one, MatAt(Rot4.North, thing));
        }
    }

    /// <summary>A stretch of the tower's own wall (joined to the walls either side exactly as they join each other),
    /// with something on its face: the crawl-through gap, a narrow window. The texture path is the overlay's.</summary>
    public class Graphic_TowerWallOverlay : Graphic
    {
        private readonly Material[] mats = new Material[16];
        private Material overlay;
        public const string WallPath = "Things/ReZero/Tower/Wall/Wall";

        public override Material MatSingle => mats[0];

        public override void Init(GraphicRequest req)
        {
            data = req.graphicData;
            path = req.path;
            color = req.color;
            colorTwo = req.colorTwo;
            drawSize = req.drawSize;
            for (int i = 0; i < 16; i++) mats[i] = MaterialPool.MatFrom(WallPath + "_" + i, req.shader, Color.white);
            overlay = MaterialPool.MatFrom(path, ShaderDatabase.Transparent, color);
        }

        public override Graphic GetColoredVersion(Shader newShader, Color newColor, Color newColorTwo) =>
            GraphicDatabase.Get<Graphic_TowerWallOverlay>(path, newShader, drawSize, newColor, newColorTwo, data);

        public override Material MatAt(Rot4 rot, Thing thing = null) => thing != null && thing.Spawned ? mats[Graphic_TowerWall.Mask(thing)] : mats[0];
        public override Material MatSingleFor(Thing thing) => MatAt(Rot4.North, thing);

        public override void Print(SectionLayer layer, Thing thing, float extraRotation)
        {
            Vector3 at = thing.TrueCenter();
            Printer_Plane.PrintPlane(layer, at, Vector2.one, MatAt(Rot4.North, thing));
            Printer_Plane.PrintPlane(layer, at + new Vector3(0f, 0.004f, 0f), Vector2.one, overlay);
        }
    }

    /// <summary>There is one Puck, and one pendant for him to live in. If more than one turns up (an old save, a
    /// trader, a mod), the extras are only green glass: they crumble to a plain magic crystal.</summary>
    public class PuckPendantWarden : GameComponent
    {
        public PuckPendantWarden(Game game) { }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 2500 != 1234) return;
            try { Enforce(); } catch (System.Exception e) { Log.ErrorOnce("[Re:Zero] Pendant check failed: " + e, 0x5a17c1); }
        }

        /// <summary>Every green crystal pendant in the world that the game knows about: on maps, in pawns' pockets,
        /// with caravans.</summary>
        public static List<Thing> All()
        {
            var found = new List<Thing>();
            ThingDef def = RZ_IceDefOf.RZ_PuckCrystal;
            if (def == null || Current.Game == null) return found;
            foreach (Map m in Find.Maps)
            {
                found.AddRange(m.listerThings.ThingsOfDef(def));
                foreach (Pawn p in m.mapPawns.AllPawnsSpawned) Pockets(p, def, found);
            }
            foreach (Caravan c in Find.WorldObjects.Caravans)
                foreach (Pawn p in c.PawnsListForReading) Pockets(p, def, found);
            return found.Distinct().ToList();
        }

        private static void Pockets(Pawn p, ThingDef def, List<Thing> into)
        {
            ThingOwner inv = p?.inventory?.innerContainer;
            if (inv != null) for (int i = 0; i < inv.Count; i++) if (inv[i].def == def) into.Add(inv[i]);
            if (p?.carryTracker?.CarriedThing?.def == def) into.Add(p.carryTracker.CarriedThing);
        }

        public static bool Exists() => All().Count > 0;

        private static void Enforce()
        {
            List<Thing> all = All();
            if (all.Count <= 1) return;
            // Keep the one Puck is actually bound to, if he's bound to any.
            Thing keep = all.FirstOrDefault(t => t.ParentHolder is Pawn_InventoryTracker inv && Puck.Of(inv.pawn) != null) ?? all[0];
            ThingDef dull = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_MagicCrystal");
            foreach (Thing t in all)
            {
                if (t == keep || t.Destroyed) continue;
                Thing crystal = dull != null ? ThingMaker.MakeThing(dull) : null;
                if (t.Spawned)
                {
                    IntVec3 at = t.Position; Map map = t.Map;
                    t.Destroy();
                    if (crystal != null) GenPlace.TryPlaceThing(crystal, at, map, ThingPlaceMode.Near);
                }
                else
                {
                    ThingOwner owner = t.holdingOwner;
                    owner?.Remove(t);
                    t.Destroy();
                    if (crystal != null && owner != null && !owner.TryAdd(crystal)) crystal.Destroy();
                }
                Messages.Message("RZ_PendantFake".Translate(), MessageTypeDefOf.NeutralEvent, false);
            }
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>The tower's ceilings are held up by the tower, not by its furniture: nothing inside ever caves in when
    /// walls are moved about (passing Taygeta rebuilds the hall into the library, which used to bring the roof down).</summary>
    public static class TowerRoofs
    {
        public static bool Holds(Map map, IntVec3 c) => map != null && c.InBounds(map) && TowerLayout.Inside(c) && TowerInterior.Of(map)?.active == true;
    }

    [HarmonyLib.HarmonyPatch(typeof(RoofCollapseCellsFinder), nameof(RoofCollapseCellsFinder.ProcessRoofHolderDespawned))]
    public static class Patch_TowerRoof_Despawn
    {
        public static bool Prefix(IntVec3 position, Map map) => !TowerRoofs.Holds(map, position);
    }

    [HarmonyLib.HarmonyPatch(typeof(RoofCollapseCellsFinder), nameof(RoofCollapseCellsFinder.CheckCollapseFlyingRoofs), new System.Type[] { typeof(List<IntVec3>), typeof(Map), typeof(bool), typeof(bool) })]
    public static class Patch_TowerRoof_FlyingList
    {
        public static bool Prefix(List<IntVec3> nearCells, Map map) => nearCells == null || nearCells.Count == 0 || !TowerRoofs.Holds(map, nearCells[0]);
    }

    [HarmonyLib.HarmonyPatch(typeof(RoofCollapseCellsFinder), nameof(RoofCollapseCellsFinder.CheckCollapseFlyingRoofs), new System.Type[] { typeof(CellRect), typeof(Map), typeof(bool), typeof(bool) })]
    public static class Patch_TowerRoof_FlyingRect
    {
        public static bool Prefix(CellRect nearRect, Map map) => !TowerRoofs.Holds(map, nearRect.CenterCell);
    }
}
