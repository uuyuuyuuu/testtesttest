using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Arc 6, the Augria Sand Dunes. Two of the witchbeasts Meili turned on the tower's enemies that the mod didn't have:
    //  - the Sand Earthworm, colossal, lurking under the sand and bursting up beneath its prey;
    //  - Feathered Moles, small horned witchbeasts with feathers that dive like thrown spears.

    public class CompProperties_SandEarthworm : CompProperties
    {
        public CompProperties_SandEarthworm() => compClass = typeof(CompSandEarthworm);
    }

    /// <summary>Under the sand it's hard to hurt and impossible to see; it surfaces under whoever it's chosen, bites, and sinks again.</summary>
    public class CompSandEarthworm : ThingComp
    {
        public bool submerged = true;
        private int nextBurst, surfaceUntil;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref submerged, "submerged", true);
            Scribe_Values.Look(ref nextBurst, "nextBurst");
            Scribe_Values.Look(ref surfaceUntil, "surfaceUntil");
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!(parent is Pawn p) || !p.Spawned || p.Dead || !p.IsHashIntervalTick(30)) return;
            int now = Find.TickManager.TicksGame;
            if (p.Downed) { submerged = false; return; }
            if (!submerged && now >= surfaceUntil)
            {
                submerged = true;
                Dust(p);
            }
            if (submerged) MoveFx.Hide(p, 45);
            if (now < nextBurst) return;
            Pawn t = p.Map.mapPawns.AllPawnsSpawned.Where(o => !o.Dead && !o.Downed && o != p && !Witchbeasts.IsBeast(o) && o.Position.InHorDistOf(p.Position, 26f)
                    && (p.InMentalState || o.HostileTo(p)))
                .OrderBy(o => o.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if (t == null) return;
            IntVec3 at = GenAdj.CellsAdjacent8Way(t).Where(c => c.InBounds(p.Map) && c.Standable(p.Map)).RandomElementWithFallback(IntVec3.Invalid);
            if (!at.IsValid) return;
            nextBurst = now + 600;
            surfaceUntil = now + 360;
            submerged = false;
            p.Position = at;
            p.Notify_Teleported(true, false);
            Dust(p);
            FxManager.Shake(1.5f);
            t.TakeDamage(new DamageInfo(DamageDefOf.Bite, 28f, 0.5f, -1f, p));
            if (!t.Dead) t.stances?.stunner?.StunFor(120, p, false, false, false);
            p.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
        }

        private static void Dust(Pawn p)
        {
            FleckMaker.ThrowDustPuffThick(p.DrawPos, p.Map, 3f, new Color(0.85f, 0.75f, 0.5f));
            if (FxManager.On && p.Map == Find.CurrentMap)
                FxManager.Add(p.Map, new FxBurst { at = p.DrawPos, col = new Color(0.8f, 0.7f, 0.45f), radius = 1.6f, sparks = 14, smoke = new Color(0.8f, 0.7f, 0.45f, 0.6f) });
        }

        public static bool Submerged(Pawn p) => p?.TryGetComp<CompSandEarthworm>()?.submerged == true;
    }

    public class CompProperties_FeatheredMole : CompProperties
    {
        public CompProperties_FeatheredMole() => compClass = typeof(CompFeatheredMole);
    }

    /// <summary>A Feathered Mole folds its feathers and drops horn-first onto its target, then has to pick itself up.</summary>
    public class CompFeatheredMole : ThingComp
    {
        private int nextDive;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextDive, "nextDive");
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!(parent is Pawn p) || !p.Spawned || p.Dead || p.Downed || !p.IsHashIntervalTick(60)) return;
            int now = Find.TickManager.TicksGame;
            if (now < nextDive) return;
            Pawn t = p.mindState?.enemyTarget as Pawn;
            if (t == null || t.Dead || !t.Spawned || t.Map != p.Map)
                t = p.Map.mapPawns.AllPawnsSpawned.Where(o => !o.Dead && !o.Downed && o != p && !Witchbeasts.IsBeast(o) && (p.InMentalState || o.HostileTo(p)) && o.Position.InHorDistOf(p.Position, 14f))
                    .OrderBy(o => o.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if (t == null || !t.Position.InHorDistOf(p.Position, 14f) || t.Position.InHorDistOf(p.Position, 1.5f) || !GenSight.LineOfSight(p.Position, t.Position, p.Map)) return;
            IntVec3 at = GenAdj.CellsAdjacent8Way(t).Where(c => c.InBounds(p.Map) && c.Standable(p.Map)).RandomElementWithFallback(IntVec3.Invalid);
            if (!at.IsValid) return;
            nextDive = now + 420;
            Vector3 from = p.DrawPos;
            p.Position = at;
            p.Notify_Teleported(true, false);
            if (FxManager.On && p.Map == Find.CurrentMap)
                FxManager.Add(p.Map, new FxBeam { from = (FxAnchor)from, to = (FxAnchor)t.DrawPos, col = new Color(0.9f, 0.85f, 0.7f), width = 0.12f, life = 0.35f, impact = true });
            t.TakeDamage(new DamageInfo(DamageDefOf.Stab, 13f, 0.45f, -1f, p));
            p.stances?.stunner?.StunFor(90, p, false, false, false);
        }
    }

    public static class Arc6
    {
        /// <summary>Under the sand, very little gets through to an earthworm.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (CompSandEarthworm.Submerged(victim)) dinfo.SetAmount(dinfo.Amount * 0.25f);
        }
    }
}

namespace ReZeroAuthorities
{
    // Arc 5, the Watergate City of Priestella: the Songstress, whose song broke through Wrath's Authority.

    public class CompProperties_Song : CompProperties_AbilityEffect
    {
        public CompProperties_Song() => compClass = typeof(CompAbilityEffect_Song);
    }

    /// <summary>
    /// "The Sword Demon's Love Song", or any song like it. Everyone friendly within earshot is pulled out of whatever had
    /// hold of their heart: Wrath's shared sorrow and soul-links fall away, a breaking mind steadies, and they feel better
    /// for it.
    /// </summary>
    public class CompAbilityEffect_Song : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            int freed = 0;
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(c.Position, map, 18.9f, true).OfType<Pawn>().ToList())
            {
                if (o.Dead || !o.RaceProps.Humanlike || o.HostileTo(c)) continue;
                foreach (HediffDef d in new[] { RZ_WrathDefOf.RZ_Sorrow, RZ_WrathDefOf.RZ_SoulLink })
                {
                    Hediff h = d == null ? null : o.health.hediffSet.GetFirstHediffOfDef(d);
                    if (h != null) { o.health.RemoveHediff(h); freed++; }
                }
                if (o.InMentalState && o.MentalStateDef != MentalStateDefOf.SocialFighting && Rand.Chance(0.6f)) { o.MentalState.RecoverFromState(); freed++; }
                if (o != c && RZ_SongDefOf.RZ_HeardTheSongstress != null) o.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SongDefOf.RZ_HeardTheSongstress, c);
                if (o.needs?.joy != null) o.needs.joy.CurLevel = Mathf.Min(1f, o.needs.joy.CurLevel + 0.25f);
            }
            if (FxManager.On && map == Find.CurrentMap) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(1f, 0.85f, 0.95f), radius = 18.9f, count = 4 });
            if (freed > 0) Messages.Message("RZ_SongFreed".Translate(c.Named("PAWN"), freed), c, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    [DefOf]
    public static class RZ_SongDefOf
    {
        public static TraitDef RZ_T_Songstress;
        public static AbilityDef RZ_SongstressSong;
        public static ThoughtDef RZ_HeardTheSongstress;
        static RZ_SongDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SongDefOf));
    }
}
