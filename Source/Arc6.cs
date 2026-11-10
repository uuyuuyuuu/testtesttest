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
