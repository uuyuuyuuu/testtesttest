using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReZeroAuthorities
{
    // Odyssey: things that don't breathe shouldn't suffocate in a vacuum. Ice soldiers, golems, spirits (and spirits
    // in human form), the Great Spirits, the crystal colossus, shadows and the undead are made of mana, stone, ice or
    // nothing at all.

    public class StatPart_RZNoBreath : StatPart
    {
        private static readonly HashSet<string> Races = new HashSet<string>
        {
            "RZ_IceSoldierRace", "RZ_IceBustRace", "RZ_GolemRace", "RZ_SpiritAllyRace", "RZ_CrystalColossusRace",
            "RZ_MuspelRace", "RZ_OdglassRace", "RZ_MelakueraRace", "RZ_ShadowFigureRace", "RZ_PuckCatRace", "RZ_BeastOfTheEndRace",
        };

        public static bool Breathless(Pawn p) =>
            p != null && (Races.Contains(p.def.defName) || Undead.Is(p)
                || (RZ_LegacyDefOf.RZ_SpiritPrincess != null && p.health?.hediffSet?.HasHediff(RZ_LegacyDefOf.RZ_SpiritPrincess) == true));

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is Pawn p && Breathless(p)) val = 1f;
        }

        public override string ExplanationPart(StatRequest req) =>
            req.Thing is Pawn p && Breathless(p) ? "RZ_NoBreath".Translate().ToString() : null;
    }

    public static class OdysseyWorld
    {
        /// <summary>Both tiles on the same planet layer (surface with surface, orbit with orbit).</summary>
        public static bool SameLayer(PlanetTile a, PlanetTile b)
        {
            if (!a.Valid || !b.Valid) return false;
            try { return a.Layer == b.Layer; } catch { return false; }
        }

        /// <summary>Distance between two tiles, or infinity when they're on different layers (measuring across layers throws).</summary>
        public static float Distance(PlanetTile a, PlanetTile b) =>
            SameLayer(a, b) ? Find.WorldGrid.ApproxDistanceInTiles(a, b) : float.PositiveInfinity;

        /// <summary>A player home on the planet's surface (not a station or a ship in orbit), for finding places nearby.</summary>
        public static Map SurfaceHome()
        {
            Map any = null;
            foreach (Map m in Find.Maps)
            {
                if (!m.IsPlayerHome) continue;
                any ??= m;
                bool surface;
                try { surface = m.Tile.Layer == null || m.Tile.Layer.IsRootSurface; } catch { surface = true; }
                if (surface) return m;
            }
            return any != null && !ModsConfig.OdysseyActive ? any : null;
        }
    }

    [StaticConstructorOnStartup]
    public static class OdysseyCompat
    {
        static OdysseyCompat()
        {
            try
            {
                StatDef vac = DefDatabase<StatDef>.GetNamedSilentFail("VacuumResistance");
                if (vac == null) return;
                vac.parts ??= new List<StatPart>();
                vac.parts.Add(new StatPart_RZNoBreath { parentStat = vac });
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Odyssey vacuum: " + e.Message); }
        }
    }
}
