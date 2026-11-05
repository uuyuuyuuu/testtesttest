using System.Collections.Generic;
using DubsBadHygiene;
using Verse;

namespace ReZeroAuthorities.DBH
{
    /// <summary>The tower well, as Dubs Bad Hygiene sees it: a water source that never runs dry and is always clean,
    /// for washing and drinking. Drinking from it on purpose still clears miasma, as without the mod.</summary>
    public class Building_TowerWellDBH : Building_washbucket, ITowerUsable
    {
        private void Fill()
        {
            WaterUsesRemaining = 30;
            Contamination = ContaminationLevel.Treated;
            ballcock = false;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            Fill();
        }

        public override void TickRare()
        {
            base.TickRare();
            Fill();
        }

        public override AcceptanceReport Working(float WaterUsed = 0f)
        {
            Fill();
            return true;
        }

        public int UseTicks(int mode) => 180;

        public void Use(Pawn p, int mode) => Building_TowerWell.Drink(p, Map);

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(selPawn)) yield return o;
            if (selPawn?.Map == Map && !selPawn.Downed) yield return TowerUse.Option(selPawn, this, "RZ_DrinkWell".Translate());
        }
    }
}
