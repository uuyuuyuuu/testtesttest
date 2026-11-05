using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// PawnsFinder builds a fresh list of every pawn in the world each time it's asked. Late in a game that's thousands
    /// of pawns, and several Authorities ask from gizmos and target checks every frame. This hands out one snapshot per tick.
    /// </summary>
    public static class PawnCache
    {
        private static readonly List<Pawn> world = new List<Pawn>(), local = new List<Pawn>();
        private static int worldTick = -1, localTick = -1;
        private static Game worldGame, localGame;

        /// <summary>Every living pawn: maps, world, caravans, transporters. Read-only snapshot for this tick.</summary>
        public static List<Pawn> WorldAlive
        {
            get
            {
                int t = Find.TickManager?.TicksGame ?? -1;
                if (t != worldTick || worldGame != Current.Game || t < 0)
                {
                    world.Clear();
                    world.AddRange(PawnsFinder.AllMapsWorldAndTemporary_Alive);
                    worldTick = t;
                    worldGame = Current.Game;
                }
                return world;
            }
        }

        /// <summary>Living pawns on maps, in caravans and in transporters (not the world at large). Snapshot for this tick.</summary>
        public static List<Pawn> MapsAndCaravans
        {
            get
            {
                int t = Find.TickManager?.TicksGame ?? -1;
                if (t != localTick || localGame != Current.Game || t < 0)
                {
                    local.Clear();
                    local.AddRange(PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive);
                    localTick = t;
                    localGame = Current.Game;
                }
                return local;
            }
        }

        /// <summary>Forget everything that belongs to one game when another is loaded.</summary>
        public static void Reset()
        {
            world.Clear(); local.Clear();
            worldTick = localTick = -1;
            worldGame = localGame = null;
            CompGreatRabbit.RabbitLetterSent.Clear();
            Witchbeasts.ResetCounts();
        }
    }
}
