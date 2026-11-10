using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // More personalities: the side characters, Omega's party, the Beloved Children, the Empire's dead and living,
    // Valga, Serena, Satella and Filore. The XML carries most of it; this is what needs watching.

    [DefOf]
    public static class RZ_Persona2DefOf
    {
        public static TraitDef RZ_P_Fierce, RZ_P_TwoHearts, RZ_P_DiligentCopy, RZ_P_WanderingWitch, RZ_P_Accepting, RZ_P_Protector, RZ_P_Vengeful,
            RZ_P_PoisonPrincess, RZ_P_RealmFirst, RZ_P_Reserved, RZ_P_LionKnight, RZ_P_SweetMask, RZ_P_ArrogantCoward, RZ_P_Melancholic,
            RZ_P_SoulGazer, RZ_P_BigSister, RZ_P_SneeringClown, RZ_P_SixSeconds, RZ_P_LostSister, RZ_P_Timid, RZ_P_LoveEverywhere,
            RZ_P_Searching, RZ_P_TwoFaced, RZ_P_Cursed, RZ_P_Patriot, RZ_P_MamasChild, RZ_P_HatesNoise, RZ_P_RespectYourElders,
            RZ_P_Apologetic, RZ_P_KingOfThorns, RZ_P_GuidedByStars, RZ_P_Attendant, RZ_P_HateBreedsHate, RZ_P_DestructionWish, RZ_P_Saintess;
        public static HediffDef RZ_SixSecondsRage, RZ_WolfSide, RZ_ThornsWrath;
        public static ThoughtDef RZ_UsedMyEye, RZ_Avenged;
        static RZ_Persona2DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Persona2DefOf));
    }

    public static class Personalities2
    {
        private static bool Has(Pawn p, TraitDef t) => Personalities.Has(p, t);
        private static void Say(Pawn p, string key, int n, Color c)
        {
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.6f), p.Map, (key + Rand.RangeInclusive(0, n - 1)).Translate(), c, 2.6f);
        }

        /// <summary>Every four seconds, for every humanlike.</summary>
        public static void Track(Pawn p)
        {
            if (!RZMod.Settings.characterTraits || p.story?.traits == null || !p.Spawned || p.Dead || p.Downed) return;
            // Goz in a fight: the whole line hears him and fights better for it.
            if (Has(p, RZ_Persona2DefOf.RZ_P_LionKnight) && Personalities.InAFight(p))
                foreach (Pawn o in p.Map.mapPawns.AllPawnsSpawned)
                    if (o != p && o.Faction == p.Faction && o.RaceProps.Humanlike && !o.Downed && o.Position.InHorDistOf(p.Position, 14.9f))
                        SideStories.Refresh(o, RZ_SideDefOf.RZ_UnderCommand, 400);
            // Vague: anger lasts six seconds, so every fight is decided in six seconds.
            if (Has(p, RZ_Persona2DefOf.RZ_P_SixSeconds) && Personalities.InAFight(p) && RZ_Persona2DefOf.RZ_SixSecondsRage != null)
            {
                if (!p.health.hediffSet.HasHediff(RZ_Persona2DefOf.RZ_SixSecondsRage) && Find.TickManager.TicksGame - SixSecondsCooldown.Get(p) > 2500)
                {
                    SixSecondsCooldown.Set(p);
                    p.health.AddHediff(RZ_Persona2DefOf.RZ_SixSecondsRage);
                    MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_SixSeconds".Translate(), new Color(1f, 0.4f, 0.3f), 2.4f);
                }
            }
            // Palmyra, Melinda: someone they protect is down.
            bool protector = Has(p, RZ_Persona2DefOf.RZ_P_Protector), gentle = Has(p, RZ_Persona2DefOf.RZ_P_Cursed);
            if ((protector || gentle) && RZ_PersonaDefOf.RZ_ProtectiveFury != null && Meteors.HostilesNear(p, 30f))
            {
                bool hurt = p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && o.Downed && !o.Dead && o.Position.InHorDistOf(p.Position, 18f)
                    && (protector && (o.DevelopmentalStage.Juvenile() || p.relations?.OpinionOf(o) >= 30)
                        || gentle && o.health.hediffSet.hediffs.Any(h => h.def.defName.StartsWith("Pregnant"))));
                if (hurt) SideStories.Refresh(p, RZ_PersonaDefOf.RZ_ProtectiveFury, 2500);
            }
        }

        /// <summary>Every ten seconds, for every humanlike.</summary>
        public static void Sync(Pawn p)
        {
            if (!RZMod.Settings.characterTraits || p.story?.traits == null || !p.Spawned || p.Dead) return;
            // Salum and Wolf take turns: one day each.
            if (Has(p, RZ_Persona2DefOf.RZ_P_TwoFaced) && RZ_Persona2DefOf.RZ_WolfSide != null)
            {
                bool wolfDay = (GenLocalDate.DayOfYear(p.Map) + p.thingIDNumber) % 2 == 0;
                Hediff w = p.health.hediffSet.GetFirstHediffOfDef(RZ_Persona2DefOf.RZ_WolfSide);
                if (wolfDay && w == null) { p.health.AddHediff(RZ_Persona2DefOf.RZ_WolfSide); MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_WolfOut".Translate(), new Color(0.8f, 0.6f, 0.3f), 2.6f); }
                else if (!wolfDay && w != null) p.health.RemoveHediff(w);
            }
            if (p.Downed) return;
            if (Has(p, RZ_Persona2DefOf.RZ_P_TwoHearts) && Rand.Chance(0.01f)) Say(p, "RZ_ILoveYou_", 3, new Color(0.65f, 0.5f, 0.85f));
            if (Has(p, RZ_Persona2DefOf.RZ_P_Apologetic) && Rand.Chance(0.015f)) Say(p, "RZ_Sorry_", 3, new Color(0.75f, 0.8f, 0.9f));
            if (Has(p, RZ_Persona2DefOf.RZ_P_SneeringClown) && Rand.Chance(0.012f)) Say(p, "RZ_Mask_", 4, new Color(0.85f, 0.85f, 0.6f));
            if (Has(p, RZ_Persona2DefOf.RZ_P_RespectYourElders) && Rand.Chance(0.008f)) Say(p, "RZ_Hypothetically_", 3, new Color(0.8f, 0.7f, 0.55f));
            // Omega: still the clumsiest Witch who ever lived.
            if (Has(p, RZ_Persona2DefOf.RZ_P_WanderingWitch) && Rand.Chance(0.002f))
            {
                IntVec3 c = CellFinder.RandomClosewalkCellNear(p.Position, p.Map, 2);
                if (c.InBounds(p.Map) && !c.Roofed(p.Map) && FireUtility.TryStartFireIn(c, p.Map, 0.2f, p)) Messages.Message("RZ_OmegaOops".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!RZMod.Settings.characterTraits || victim == null || !victim.RaceProps.Humanlike) return;
            Pawn killer = dinfo?.Instigator as Pawn;
            if (killer != null && killer.story?.traits != null && victim.HostileTo(killer) && Has(killer, RZ_Persona2DefOf.RZ_P_Vengeful) && RZ_Persona2DefOf.RZ_Avenged != null)
                killer.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_Persona2DefOf.RZ_Avenged);
            // Kill someone Eugard loves, and the King of Thorns stops holding back.
            if (victim.Faction == Faction.OfPlayerSilentFail && victim.MapHeld != null && RZ_Persona2DefOf.RZ_ThornsWrath != null)
                foreach (Pawn c in victim.MapHeld.mapPawns.FreeColonistsSpawned)
                    if (c != victim && Has(c, RZ_Persona2DefOf.RZ_P_KingOfThorns)) SideStories.Refresh(c, RZ_Persona2DefOf.RZ_ThornsWrath, 60000);
        }

        /// <summary>Melty hates using her eye on anyone.</summary>
        public static void UsedEye(Pawn caster)
        {
            if (RZMod.Settings.characterTraits && Has(caster, RZ_Persona2DefOf.RZ_P_Timid) && RZ_Persona2DefOf.RZ_UsedMyEye != null)
                caster.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_Persona2DefOf.RZ_UsedMyEye);
        }
    }

    /// <summary>When each Vague-like pawn last let their six seconds go.</summary>
    public static class SixSecondsCooldown
    {
        private static readonly System.Collections.Generic.Dictionary<int, int> last = new System.Collections.Generic.Dictionary<int, int>();
        public static int Get(Pawn p) => last.TryGetValue(p.thingIDNumber, out int t) ? t : -99999;
        public static void Set(Pawn p) => last[p.thingIDNumber] = Find.TickManager.TicksGame;
    }

    // ───────── Thoughts ─────────

    public class ThoughtWorker_Always : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => true;
    }

    /// <summary>Serena's Flying Dragon Squadron: dragons of the colony's own, here.</summary>
    public class ThoughtWorker_OwnDragons : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && p.Map.mapPawns.SpawnedColonyAnimals.Any(a => a.kindDef.defName.StartsWith("RZ_FlyingDragon"));
    }

    /// <summary>Young people about: pure, full of potential, someone to look after.</summary>
    public class ThoughtWorker_Youth : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && (o.DevelopmentalStage.Juvenile() || o.ageTracker.AgeBiologicalYears < 20));
    }

    /// <summary>Reborn: too noisy, or blissfully quiet.</summary>
    public class ThoughtWorker_Noise : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned) return false;
            int near = 0;
            foreach (Pawn o in p.Map.mapPawns.AllPawnsSpawned)
                if (o != p && o.RaceProps.Humanlike && o.Position.InHorDistOf(p.Position, 8f)) near++;
            if (near >= 4) return ThoughtState.ActiveAtStage(0);
            if (near == 0) return ThoughtState.ActiveAtStage(1);
            return false;
        }
    }

    /// <summary>Bellaris: there's love here, and nothing is more beautiful.</summary>
    public class ThoughtWorker_LoveHere : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            p.Spawned && p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && LovePartnerRelationUtility.ExistingLovePartner(o) is Pawn l && l != p && l.MapHeld == p.MapHeld);
    }

    /// <summary>Tiga: something irreplaceable he can't remember. Near Melty, it almost comes back.</summary>
    public class ThoughtWorker_Searching : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned) return ThoughtState.ActiveAtStage(1);
            bool near = p.Map.mapPawns.FreeColonistsSpawned.Any(o => o.Name is NameTriple n && n.First == "Melty" || o.Name?.ToStringShort == "White Sheep");
            return ThoughtState.ActiveAtStage(near ? 0 : 1);
        }
    }

    /// <summary>Palladio looks down on everyone.</summary>
    public class ThoughtWorker_LooksDown : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) => other.RaceProps.Humanlike && other != p;
    }

    /// <summary>Everyone finds Colette easy to like.</summary>
    public class ThoughtWorker_Kindly : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) =>
            RZMod.Settings.characterTraits && other.RaceProps.Humanlike && p != other && Personalities.Has(other, RZ_Persona2DefOf.RZ_P_Accepting);
    }

    /// <summary>Vague can't stand spirits, or the people who contract with them.</summary>
    public class ThoughtWorker_SpiritHater : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other) =>
            other.RaceProps.Humanlike && ManaUtility.GateOf(other) is Hediff_Gate g && g.spirits.Count > 0;
    }
}
