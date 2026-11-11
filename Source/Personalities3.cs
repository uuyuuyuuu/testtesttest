using System.Linq;
using RimWorld;
using Verse;

namespace ReZeroAuthorities
{
    // Personalities for the rest of the people the story keeps mentioning: Ezzo, Yae, Libre, Fourier, Wilhelm and Theresia,
    // Grimm, Olbart, Madelyn, Ricardo, Elsa, the Gluttony siblings, Petelgeuse, Sirius, the Witches of Sin, and the Remendis
    // twins. Mostly stats and thoughts; Fourier's intuition joins the royal line's, and Elsa glows after a kill.

    [DefOf]
    public static class RZ_Persona3DefOf
    {
        public static TraitDef RZ_P_LionsIntuition, RZ_P_BowelHunter, RZ_P_FacelessBride;
        public static ThoughtDef RZ_PT3_Warmth;
        static RZ_Persona3DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Persona3DefOf));
    }

    public static class Personalities3
    {
        public static bool Intuitive(Pawn p) => Personalities.Has(p, RZ_Persona3DefOf.RZ_P_LionsIntuition);

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!(dinfo?.Instigator is Pawn k) || k == victim || !victim.RaceProps.Humanlike) return;
            if (Personalities.Has(k, RZ_Persona3DefOf.RZ_P_BowelHunter)) k.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_Persona3DefOf.RZ_PT3_Warmth);
        }
    }

    /// <summary>Ezzo: someone here who'd learn, if they were taught.</summary>
    public class ThoughtWorker_Unlearned : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && (o.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 10) < 4);
    }

    /// <summary>The dead used as puppets, here.</summary>
    public class ThoughtWorker_UndeadNear : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && p.Map.mapPawns.AllPawnsSpawned.Any(Undead.Is);
    }

    /// <summary>Flowers in the colony's home area.</summary>
    public class ThoughtWorker_Flowers : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned) return false;
            int n = 0;
            foreach (Thing t in p.Map.listerThings.ThingsInGroup(ThingRequestGroup.Plant))
                if (t.def.plant?.purpose == PlantPurpose.Beauty && p.Map.areaManager.Home[t.Position] && ++n >= 4) return true;
            return false;
        }
    }

    /// <summary>Minerva: anyone hurt here, and it makes her furious.</summary>
    public class ThoughtWorker_WoundedAround : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && o.health.hediffSet.hediffs.Any(h => h is Hediff_Injury i && !i.IsPermanent() && !i.IsTended()));
    }

    /// <summary>The Remendis twins: a sibling here, or not.</summary>
    public class ThoughtWorker_SiblingHere : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p.relations == null) return false;
            bool any = p.relations.DirectRelations.Any(r => r.def == PawnRelationDefOf.Sibling && !r.otherPawn.Dead);
            if (!any) return false;
            bool here = p.Spawned && p.relations.DirectRelations.Any(r => r.def == PawnRelationDefOf.Sibling && r.otherPawn.Spawned && r.otherPawn.Map == p.Map);
            return ThoughtState.ActiveAtStage(here ? 0 : 1);
        }
    }

    /// <summary>Typhon: someone with a guilty conscience.</summary>
    public class ThoughtWorker_Sinner : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!other.RaceProps.Humanlike || other.story?.traits == null) return false;
            return other.story.traits.HasTrait(TraitDefOf.Psychopath) || other.story.traits.HasTrait(TraitDefOf.Bloodlust) || other.IsPrisoner || other.Faction != null && other.Faction.HostileTo(p.Faction);
        }
    }

    /// <summary>Carmilla: whoever sees her loves her.</summary>
    public class ThoughtWorker_Captivating : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) =>
            p.RaceProps.Humanlike && Personalities.Has(other, RZ_Persona3DefOf.RZ_P_FacelessBride) && !Personalities.Has(p, RZ_Persona3DefOf.RZ_P_FacelessBride);
    }
}
