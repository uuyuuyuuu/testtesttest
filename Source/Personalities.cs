using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Personality traits drawn from the people of the story. Most of what they do is in their stats and thoughts (the
    // XML); this is the part that needs watching: who's around, who just died, who's fighting, and the odd word aloud.

    [DefOf]
    public static class RZ_PersonaDefOf
    {
        public static TraitDef RZ_P_Haven, RZ_P_Sovereign, RZ_P_SunProud, RZ_P_CarriesItAlone, RZ_P_PromiseKeeper, RZ_P_Knight,
            RZ_P_Curious, RZ_P_ClownsMask, RZ_P_Strategist, RZ_P_LeadingActor, RZ_P_SwordMad, RZ_P_UnluckyStar, RZ_P_Shield,
            RZ_P_MyRights, RZ_P_MustBeAdored, RZ_P_BeastRaised, RZ_P_Devoted, RZ_P_Upright, RZ_P_HealersContempt, RZ_P_Bitter,
            RZ_P_NumbToDeath, RZ_P_SlumSurvivor, RZ_P_OwnPace, RZ_P_Atoning, RZ_P_Admirer, RZ_P_Gallant, RZ_P_MerchantsGreed,
            RZ_P_ThatPerson, RZ_P_PawnsAndPets, RZ_P_HotBlooded, RZ_P_CarefulCoward, RZ_P_SmallButBrave, RZ_P_Observer,
            RZ_P_StrongBecauseStrong, RZ_P_NeedsAPillar;
        public static ThoughtDef RZ_TookALife, RZ_CouldntSaveThem;
        public static HediffDef RZ_ProtectiveFury;
        static RZ_PersonaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_PersonaDefOf));
    }

    public static class Personalities
    {
        public static bool Has(Pawn p, TraitDef t) => t != null && p?.story?.traits?.HasTrait(t) == true;

        public static bool DemiHuman(Pawn p) => p != null && (SanctuaryMap.HalfBlood(p) || p.genes?.Xenotype?.defName?.StartsWith("RZ_X_") == true || Oni.Is(p));

        /// <summary>The person they'd go anywhere for: a lover first, otherwise whoever they think best of (at least a friend).</summary>
        public static Pawn Dearest(Pawn p, int minOpinion = 20)
        {
            Pawn love = Stargazers.LoverOf(p);
            if (love != null) return love;
            if (p.relations == null) return null;
            Pawn best = null; int top = minOpinion - 1;
            foreach (Pawn o in PawnsFinder.AllMaps_FreeColonists)
            {
                if (o == p) continue;
                int op = p.relations.OpinionOf(o);
                if (op > top) { top = op; best = o; }
            }
            return best;
        }

        public static int FriendsOf(Pawn p, int threshold = 20)
        {
            if (p.relations == null || !p.Spawned) return 0;
            int n = 0;
            foreach (Pawn o in p.Map.mapPawns.FreeColonists) if (o != p && p.relations.OpinionOf(o) >= threshold) n++;
            return n;
        }

        public static bool InAFight(Pawn p) => p.Spawned && !p.Downed && (p.Drafted || p.mindState?.enemyTarget != null) && Meteors.HostilesNear(p, 20f);

        private static readonly string[] Idioms =
        {
            "RZ_Idiom_0", "RZ_Idiom_1", "RZ_Idiom_2", "RZ_Idiom_3", "RZ_Idiom_4", "RZ_Idiom_5", "RZ_Idiom_6", "RZ_Idiom_7",
        };

        /// <summary>Every ten seconds, for each colonist.</summary>
        public static void Sync(Pawn p)
        {
            if (!RZMod.Settings.characterTraits || p.story?.traits == null || !p.Spawned || p.Dead) return;
            Map map = p.Map;
            // Hurt one of theirs, and the one who protects them stops holding back.
            if ((Has(p, RZ_PersonaDefOf.RZ_P_Shield) || Has(p, RZ_PersonaDefOf.RZ_P_UnluckyStar)) && !p.Downed && RZ_PersonaDefOf.RZ_ProtectiveFury != null)
            {
                bool hurt = map.mapPawns.FreeColonistsSpawned.Any(o => o != p && o.Downed && !o.Dead && o.Position.InHorDistOf(p.Position, 18f)
                    && (!Has(p, RZ_PersonaDefOf.RZ_P_Shield) || o.gender == Gender.Female || o.DevelopmentalStage.Juvenile() || p.relations?.OpinionOf(o) >= 20 || Has(p, RZ_PersonaDefOf.RZ_P_UnluckyStar)));
                if (hurt && Meteors.HostilesNear(p, 30f))
                {
                    Hediff f = p.health.hediffSet.GetFirstHediffOfDef(RZ_PersonaDefOf.RZ_ProtectiveFury);
                    if (f == null) { p.health.AddHediff(RZ_PersonaDefOf.RZ_ProtectiveFury); MoteMaker.ThrowText(p.DrawPos, map, "RZ_FuryMote".Translate(), new Color(1f, 0.55f, 0.3f), 2f); }
                    else if (f.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears d) d.ticksToDisappear = 2500;
                }
            }
            // Born under an unlucky star: little mishaps, all the time.
            if (Has(p, RZ_PersonaDefOf.RZ_P_UnluckyStar) && !p.Downed && Rand.Chance(0.0035f))
            {
                p.stances?.stunner?.StunFor(90, null, false, false);
                MoteMaker.ThrowText(p.DrawPos, map, ("RZ_Mishap_" + Rand.RangeInclusive(0, 3)).Translate(), new Color(0.75f, 0.75f, 0.6f), 2.4f);
            }
            if (Has(p, RZ_PersonaDefOf.RZ_P_Shield) && Rand.Chance(0.012f))
                MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.6f), map, Idioms.RandomElement().Translate(), new Color(1f, 0.85f, 0.45f), 3f);
            if (Has(p, RZ_PersonaDefOf.RZ_P_Observer) && Rand.Chance(0.012f))
                MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.6f), map, ("RZ_Required_" + Rand.RangeInclusive(0, 4)).Translate(), new Color(0.75f, 0.8f, 0.85f), 2.6f);
        }

        /// <summary>Someone died: whoever hates taking lives feels it, whoever carries everyone feels they failed, Al says what he says.</summary>
        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!RZMod.Settings.characterTraits || victim == null || !victim.RaceProps.Humanlike) return;
            Pawn killer = dinfo?.Instigator as Pawn;
            if (killer?.story?.traits != null && killer != victim)
            {
                if ((Has(killer, RZ_PersonaDefOf.RZ_P_Haven) || Has(killer, RZ_PersonaDefOf.RZ_P_Knight) || Has(killer, RZ_PersonaDefOf.RZ_P_PromiseKeeper)) && RZ_PersonaDefOf.RZ_TookALife != null)
                    killer.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_PersonaDefOf.RZ_TookALife);
                if (Has(killer, RZ_PersonaDefOf.RZ_P_NumbToDeath) && killer.Spawned)
                    MoteMaker.ThrowText(killer.DrawPos + new Vector3(0f, 0f, 0.6f), killer.Map, "RZ_StarsWereBad".Translate(), new Color(0.8f, 0.75f, 0.7f), 3f);
            }
            if (victim.Faction != Faction.OfPlayerSilentFail || victim.MapHeld == null || RZ_PersonaDefOf.RZ_CouldntSaveThem == null) return;
            foreach (Pawn c in victim.MapHeld.mapPawns.FreeColonistsSpawned)
                if (c != victim && (Has(c, RZ_PersonaDefOf.RZ_P_CarriesItAlone) || Has(c, RZ_PersonaDefOf.RZ_P_Shield) || Has(c, RZ_PersonaDefOf.RZ_P_HealersContempt)))
                    c.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_PersonaDefOf.RZ_CouldntSaveThem);
        }

        /// <summary>The traits can be turned off: they simply stop turning up on new people.</summary>
        public static void ApplyCommonality()
        {
            var f = HarmonyLib.AccessTools.Field(typeof(TraitDef), "commonality");
            if (f == null) return;
            foreach (TraitDef t in DefDatabase<TraitDef>.AllDefs.Where(t => t.defName.StartsWith("RZ_P_")))
            {
                if (!origCommonality.ContainsKey(t)) origCommonality[t] = (float)f.GetValue(t);
                f.SetValue(t, RZMod.Settings.characterTraits ? origCommonality[t] : 0f);
            }
        }
        private static readonly Dictionary<TraitDef, float> origCommonality = new Dictionary<TraitDef, float>();
    }

    [StaticConstructorOnStartup]
    public static class PersonalitiesInit
    {
        static PersonalitiesInit() { try { Personalities.ApplyCommonality(); } catch (System.Exception e) { Log.Warning("[Re:Zero] traits: " + e.Message); } }
    }

    // ───────── Thoughts ─────────

    /// <summary>A haven for the ones nobody else will shelter: children and demi-humans here, and it's worth it.</summary>
    public class ThoughtWorker_Haven : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned) return false;
            foreach (Pawn o in p.Map.mapPawns.FreeColonistsSpawned)
                if (o != p && (o.DevelopmentalStage.Juvenile() || Personalities.DemiHuman(o))) return true;
            return false;
        }
    }

    /// <summary>Bored. Boredom is the real enemy.</summary>
    public class ThoughtWorker_Bored : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => p.needs?.joy != null && p.needs.joy.CurLevel < 0.3f;
    }

    /// <summary>In the thick of a fight (on stage, a worthy foe, chaos to sharpen the sword on).</summary>
    public class ThoughtWorker_InAFight : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => Personalities.InAFight(p);
    }

    /// <summary>The leading actor with nobody watching.</summary>
    public class ThoughtWorker_NoAudience : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && !Personalities.InAFight(p) && !p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && o.Position.InHorDistOf(p.Position, 14f));
    }

    /// <summary>Chaos, here: enemies on the map. Wonderful for the sword.</summary>
    public class ThoughtWorker_Chaos : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => p.Spawned && GenHostility.AnyHostileActiveThreatToPlayer(p.Map);
    }

    /// <summary>How many of the people here actually love them. It's never enough.</summary>
    public class ThoughtWorker_Adored : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned || p.relations == null) return false;
            int all = 0, love = 0;
            foreach (Pawn o in p.Map.mapPawns.FreeColonistsSpawned)
            {
                if (o == p || o.relations == null) continue;
                all++;
                if (o.relations.OpinionOf(p) >= 20) love++;
            }
            if (all == 0) return ThoughtState.ActiveAtStage(1);
            return ThoughtState.ActiveAtStage(love * 2 >= all ? 0 : 1);
        }
    }

    /// <summary>Their master, their hero, their pillar, their person: near, or not.</summary>
    public class ThoughtWorker_Dearest : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            Pawn d = Personalities.Dearest(p, def.defName == "RZ_ThatPersonThought" ? 40 : 20);
            if (d == null) return def.stages.Count > 2 ? ThoughtState.ActiveAtStage(2) : false;
            bool near = p.MapHeld != null && d.MapHeld == p.MapHeld;
            return ThoughtState.ActiveAtStage(near ? 0 : 1);
        }
    }

    /// <summary>Bonds: plenty of friends, or hardly any.</summary>
    public class ThoughtWorker_Bonds : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned) return false;
            int n = Personalities.FriendsOf(p);
            if (n >= 3) return ThoughtState.ActiveAtStage(0);
            if (n == 0) return ThoughtState.ActiveAtStage(1);
            return false;
        }
    }

    // Social: what they think of particular people.

    public class ThoughtWorker_StargazerDisgust : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) => other.RaceProps.Humanlike && Stargazers.Is(other);
    }

    public class ThoughtWorker_WitchCultHatred : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!other.RaceProps.Humanlike) return false;
            Faction cult = WitchCultDefs.Get();
            return (cult != null && other.Faction == cult) || WitchFactorUtility.FactorsOf(other).Any(f => f.Ext?.returnByDeath != true);
        }
    }

    public class ThoughtWorker_DemiFondness : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) => other.RaceProps.Humanlike && Personalities.DemiHuman(other);
    }

    /// <summary>Everyone likes the Admirer: he never stops saying nice things about them.</summary>
    public class ThoughtWorker_Admired : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) =>
            RZMod.Settings.characterTraits && other.RaceProps.Humanlike && p != other && Personalities.Has(other, RZ_PersonaDefOf.RZ_P_Admirer) && !Personalities.Has(p, RZ_PersonaDefOf.RZ_P_Admirer);
    }

    /// <summary>Anyone better at what they do is violating their rights by existing.</summary>
    public class ThoughtWorker_Outshone : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!other.RaceProps.Humanlike || p.skills == null || other.skills == null) return false;
            SkillRecord mine = p.skills.skills.OrderByDescending(s => s.Level).FirstOrDefault();
            return mine != null && other.skills.GetSkill(mine.def).Level > mine.Level;
        }
    }
}
