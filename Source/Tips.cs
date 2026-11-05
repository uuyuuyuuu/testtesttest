using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_ConceptDefOf
    {
        public static ConceptDef RZ_Concept_Grimoire, RZ_Concept_Satchel, RZ_Concept_Mana, RZ_Concept_WitchFactor, RZ_Concept_RBD, RZ_Concept_Miasma, RZ_Concept_Watchtower, RZ_Concept_Domain;
        static RZ_ConceptDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ConceptDefOf));
    }

    /// <summary>The Learning Helper's Re:Zero pages: each only once it's relevant to something in the colony.</summary>
    public class ReZeroLessons : GameComponent
    {
        public ReZeroLessons(Game game) { }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 2500 != 1311) return;
            try { Check(); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Lessons check failed: {e}", 0x52B40); }
        }

        private static void Teach(ConceptDef c)
        {
            if (c != null && !PlayerKnowledgeDatabase.IsComplete(c)) LessonAutoActivator.TeachOpportunity(c, OpportunityType.GoodToKnow);
        }

        private static void Check()
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            var col = map.mapPawns.FreeColonistsSpawned;
            if (col.Count == 0) return;
            bool gate = col.Any(p => ManaUtility.GateOf(p) != null);
            bool factor = col.Any(p => WitchFactorUtility.FactorsOf(p).Any());
            if (gate) Teach(RZ_ConceptDefOf.RZ_Concept_Mana);
            if (factor) Teach(RZ_ConceptDefOf.RZ_Concept_WitchFactor);
            if ((gate || factor) && RZMod.Settings.progression) Teach(RZ_ConceptDefOf.RZ_Concept_Grimoire);
            if (col.Any(p => (p.abilities?.abilities?.Count ?? 0) >= 8)) Teach(RZ_ConceptDefOf.RZ_Concept_Satchel);
            if (col.Any(RBDComponent.IsHolder)) Teach(RZ_ConceptDefOf.RZ_Concept_RBD);
            if (RZ_RBDDefOf.RZ_Miasma != null && col.Any(p => p.health.hediffSet.HasHediff(RZ_RBDDefOf.RZ_Miasma))) Teach(RZ_ConceptDefOf.RZ_Concept_Miasma);
            if (RZ_ArsenalDefOf.RZ_Domain != null && col.Any(p => p.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_Domain) == true)) Teach(RZ_ConceptDefOf.RZ_Concept_Domain);
            if (Find.WorldObjects.AllWorldObjects.Any(o => o is WorldObject_Watchtower)) Teach(RZ_ConceptDefOf.RZ_Concept_Watchtower);
        }
    }
}
