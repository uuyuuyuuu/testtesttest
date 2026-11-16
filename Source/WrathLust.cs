using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Minerva and Carmilla, reworked.
    //  - Minerva (Wrath: Mending Fist) can't hurt a fly: any blow she lands (fist, knife, arrow, bullet) heals instead,
    //    with mana pulled out of the world (which piles up as world debt and, sooner or later, a disaster somewhere).
    //    She heals wounds only: lost limbs, scars, the Death God's wounds and Typhon's judgment, but never disease,
    //    curses, age or a Lust transformation. Her punches shake the ground, and nobody can keep up with her running.
    //    The only way she can kill is something that isn't an attack, like a pitfall she dug.
    //  - Carmilla (Lust: Faceless Bride): one look and people forget to breathe. A focused gaze, a veil of whoever
    //    each attacker loves most, guards with hearts tough enough to resist her, and a last beat that stops every
    //    captivated heart at once. Captivation spreads through Sirius's soul links (the worst match there is).

    [DefOf]
    public static class RZ_WrathLustDefOf
    {
        public static HediffDef RZ_WrathSprint;
        public static HediffDef RZ_FacelessVeil;
        public static HediffDef RZ_ToughHeart;
        static RZ_WrathLustDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_WrathLustDefOf));
    }

    public static class Minerva
    {
        public static bool Is(Pawn p) => WrathUtility.WrathGene(p)?.defName == "RZ_WF_Wrath_MendingFist";

        /// <summary>
        /// Damage hook: a blow from the Mending Fist heals whoever it lands on. True when the hit is swallowed.
        /// </summary>
        public static bool CantHurtAFly(Pawn victim, DamageInfo dinfo)
        {
            if (!RZMod.Settings.wrathCantHurt || !(dinfo.Instigator is Pawn by) || !Is(by) || victim.Dead || dinfo.Def == null) return false;
            // Only a blow she struck herself: a fall, a trap, a fire she happened to start are not attacks by her.
            if (dinfo.Def.isExplosive || dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn) return false;
            WrathUtility.Mend(victim, Mathf.Max(6f, dinfo.Amount * 1.5f), 0);
            WrathComponent.Instance?.AddDebt(by, 0.05f);
            if (victim.Spawned)
            {
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Mended".Translate(), new Color(1f, 0.7f, 0.35f), 1.6f);
                if (FxManager.On) FxManager.Add(victim.Map, new FxMendStrike { at = FxAnchor.Of(victim), size = 0.6f });
            }
            return true;
        }
    }

    public static class Carmilla
    {
        public static bool Is(Pawn p) => LustUtility.LustGene(p)?.defName == "RZ_WF_Lust_FacelessBride";

        public static bool ToughHeart(Pawn p) => RZ_WrathLustDefOf.RZ_ToughHeart != null && p?.health?.hediffSet?.HasHediff(RZ_WrathLustDefOf.RZ_ToughHeart) == true;

        /// <summary>Behind her veil, people see whoever they love most, and can't bring themselves to strike.</summary>
        public static bool Veiled(Pawn victim, DamageInfo dinfo)
        {
            if (RZ_WrathLustDefOf.RZ_FacelessVeil == null || !victim.health.hediffSet.HasHediff(RZ_WrathLustDefOf.RZ_FacelessVeil)) return false;
            if (!(dinfo.Instigator is Pawn a) || a == victim || !a.RaceProps.Humanlike || ToughHeart(a) || MagicArts.PiercingAuthority) return false;
            if (!Rand.Chance(0.5f)) return false;
            if (victim.Spawned) MoteMaker.ThrowText(a.DrawPos, a.Map, "RZ_CouldntStrike".Translate(), new Color(1f, 0.65f, 0.8f), 1.8f);
            return true;
        }
    }

    // ───────────────────────── Minerva's arts ─────────────────────────

    public enum WrathArt { MercyBarrage, MendingThrow, Sprint, Pitfall }

    public class CompProperties_WrathArt : CompProperties_AbilityEffect
    {
        public WrathArt art;
        public float strain = 0.08f;
        public float debt = 1f;
        public float radius = 14.9f;
        public ThingDef projectile;
        public CompProperties_WrathArt() => compClass = typeof(CompAbilityEffect_WrathArt);
    }

    public class CompAbilityEffect_WrathArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_WrathArt Props => (CompProperties_WrathArt)props;
        public bool AISkip => Props.art == WrathArt.Pitfall;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn;
            if (Props.art == WrathArt.MendingThrow && (target.Pawn == null || target.Pawn.Dead)) return false;
            if (Props.art == WrathArt.Pitfall && (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map) || target.Cell.GetEdifice(c.Map) != null)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == WrathArt.MercyBarrage) GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);
        }

        public override string ExtraTooltipPart() => WrathUtility.DebtText() + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case WrathArt.MercyBarrage:
                {
                    // From one wounded ally to the next, faster than anyone can follow, a punch for each.
                    List<Pawn> hurt = GenRadial.RadialDistinctThingsAround(c.Position, map, Props.radius, true).OfType<Pawn>()
                        .Where(p => p != c && !p.Dead && !p.HostileTo(c) && p.health.hediffSet.hediffs.Any(h => h is Hediff_Injury || h is Hediff_MissingPart))
                        .OrderBy(p => p.Position.DistanceToSquared(c.Position)).Take(6).ToList();
                    Vector3 from = c.DrawPos;
                    float delay = 0f;
                    foreach (Pawn p in hurt)
                    {
                        WrathUtility.Mend(p, 60f, 1);
                        WrathComponent.Instance?.AddDebt(c, Props.debt);
                        if (FxManager.On)
                        {
                            FxManager.Add(map, new FxBeam { from = from, to = p.DrawPos, col = new Color(1f, 0.72f, 0.35f), width = 0.3f, life = 0.35f, delay = delay, impact = false });
                            FxManager.Add(map, new FxMendStrike { at = FxAnchor.Of(p), size = 0.8f, delay = delay + 0.05f });
                            FxManager.Add(map, new FxFistBarrage { at = FxAnchor.Of(p), from = from, col = FistColor.Of(c), count = 4, duration = 0.2f, spread = 35f, finisher = false, silent = true, delay = delay });
                        }
                        from = p.DrawPos;
                        delay += 0.12f;
                    }
                    if (hurt.Count > 0)
                    {
                        IntVec3 end = CellFinder.StandableCellNear(hurt.Last().Position, map, 1.9f, x => x != hurt.Last().Position);
                        if (end.IsValid) { c.Position = end; c.Notify_Teleported(false, false); }
                    }
                    break;
                }
                case WrathArt.MendingThrow:
                    Shinobi.Launch(c, Props.projectile, target, 1, 0f);
                    break;
                case WrathArt.Sprint:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_WrathLustDefOf.RZ_WrathSprint) ?? c.health.AddHediff(RZ_WrathLustDefOf.RZ_WrathSprint);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.85f, 0.6f, 0.35f), radius = 2.5f, count = 2, shade = true });
                    break;
                }
                case WrathArt.Pitfall: Pitfalls.Of(map)?.Dig(c, target.Cell); break;
            }
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, WrathUtility.WrathGene(c));
        }
    }

    /// <summary>A thrown stone that mends whoever it hits instead of hurting them.</summary>
    public class Projectile_MendingStone : Projectile_Spell
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Pawn by = Launcher as Pawn;
            Pawn hit = hitThing as Pawn ?? (intendedTarget.Thing as Pawn);
            Vector3 at = ExactPosition;
            Destroy();
            if (map == null) return;
            if (hit != null && !hit.Dead && hit.Position.InHorDistOf(at.ToIntVec3(), 2.5f))
            {
                WrathUtility.Mend(hit, 80f, 2);
                if (by != null) WrathComponent.Instance?.AddDebt(by, 1f);
                MoteMaker.ThrowText(hit.DrawPos, map, "RZ_Mended".Translate(), new Color(1f, 0.7f, 0.35f), 2f);
                if (FxManager.On) FxManager.Add(map, new FxMendStrike { at = FxAnchor.Of(hit), size = 1f });
            }
            else if (FxManager.On) FxManager.Add(map, new FxBurst { at = at, col = new Color(1f, 0.72f, 0.4f), radius = 0.5f, sparks = 6 });
        }
    }

    /// <summary>Pitfalls: the one way Minerva can kill, because falling into a hole isn't an attack by her.</summary>
    public class Pitfalls : MapComponent
    {
        private class Pit : IExposable
        {
            public IntVec3 cell;
            public Faction faction;
            public Pawn digger;
            public void ExposeData()
            {
                Scribe_Values.Look(ref cell, "cell");
                Scribe_References.Look(ref faction, "faction");
                Scribe_References.Look(ref digger, "digger");
            }
        }

        private List<Pit> pits = new List<Pit>();
        public Pitfalls(Map map) : base(map) { }
        public static Pitfalls Of(Map map) => map?.GetComponent<Pitfalls>();

        public void Dig(Pawn c, IntVec3 cell)
        {
            List<Pit> mine = pits.Where(p => p.digger == c).ToList();
            if (mine.Count >= 5) pits.Remove(mine[0]);
            pits.Add(new Pit { cell = cell, faction = c.Faction, digger = c });
            FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(), map, 1.6f, new Color(0.55f, 0.45f, 0.35f));
        }

        public override void MapComponentTick()
        {
            if (pits.Count == 0 || Find.TickManager.TicksGame % 20 != 0) return;
            for (int i = pits.Count - 1; i >= 0; i--)
            {
                Pit pit = pits[i];
                Pawn p = pit.cell.GetFirstPawn(map);
                if (p == null || p.Dead || pit.faction == null || p.Faction == null || !p.Faction.HostileTo(pit.faction)) continue;
                pits.RemoveAt(i);
                // No instigator: the ground gave way, nobody struck them.
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 30f, 0.5f, -1f, null));
                if (!p.Dead) p.stances?.stunner?.StunFor(240, null, false);
                MoteMaker.ThrowText(p.DrawPos, map, "RZ_FellInPit".Translate(), new Color(0.85f, 0.7f, 0.5f), 2f);
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxBurst { at = pit.cell.ToVector3Shifted(), col = new Color(0.6f, 0.48f, 0.35f), radius = 1f, sparks = 10, smoke = new Color(0.5f, 0.42f, 0.32f, 0.6f) });
                    FxManager.Add(map, new FxPit { at = pit.cell.ToVector3Shifted() });
                }
            }
        }

        /// <summary>The player sees their own pits, faintly.</summary>
        public void DrawFor(FxDraw d, float clock)
        {
            foreach (Pit p in pits)
                if (p.faction == Faction.OfPlayerSilentFail)
                    d.Sprite(FxMats.Shade, new Color(0.25f, 0.18f, 0.12f, 0.35f), p.cell.ToVector3Shifted(), 0.9f, 0f, d.Ground + 0.001f);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pits, "pits", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { pits ??= new List<Pit>(); pits.RemoveAll(p => p == null); }
        }
    }

    // ───────────────────────── Carmilla's arts ─────────────────────────

    public enum BrideArt { Gaze, Veil, ToughHeart, Heartstop }

    public class CompProperties_BrideArt : CompProperties_AbilityEffect
    {
        public BrideArt art;
        public float strain = 0.1f;
        public CompProperties_BrideArt() => compClass = typeof(CompAbilityEffect_BrideArt);
    }

    public class CompAbilityEffect_BrideArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_BrideArt Props => (CompProperties_BrideArt)props;
        public bool AISkip => Props.art == BrideArt.ToughHeart || Props.art == BrideArt.Veil && parent.pawn.health.hediffSet.HasHediff(RZ_WrathLustDefOf.RZ_FacelessVeil)
                              || Props.art == BrideArt.Heartstop && !Captives(parent.pawn).Any(p => p.health.hediffSet.GetFirstHediff<Hediff_Captivated>().Severity >= 0.4f);

        public static IEnumerable<Pawn> Captives(Pawn b) =>
            b.Map == null ? Enumerable.Empty<Pawn>() : b.Map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && p.health.hediffSet.GetFirstHediff<Hediff_Captivated>()?.captivator == b);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            if (Props.art == BrideArt.Gaze && (t == null || t == c || t.Dead)) return false;
            if (Props.art == BrideArt.ToughHeart && (t == null || t == c || t.Dead || !t.RaceProps.Humanlike || t.Faction != c.Faction)) return false;
            return base.Valid(target, throwMessages);
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.art == BrideArt.ToughHeart && parent.pawn.Map != null
                && parent.pawn.Map.mapPawns.AllPawnsSpawned.Count(p => p.health.hediffSet.GetFirstHediff<Hediff_ToughHeart>()?.bride == parent.pawn) >= 4)
            { reason = "RZ_GuardsFull".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case BrideArt.Gaze:
                {
                    // One long look: they start out already deep.
                    if (Carmilla.ToughHeart(t) || LustUtility.Sight(t) <= 0.05f) { MoteMaker.ThrowText(t.DrawPos, map, "RZ_ToughHeartResists".Translate(), new Color(1f, 0.75f, 0.85f), 2f); break; }
                    LustUtility.Captivate(t, c, 1f);
                    Hediff_Captivated h = t.health.hediffSet.GetFirstHediff<Hediff_Captivated>();
                    if (h != null) h.Severity = Mathf.Max(h.Severity, 0.45f);
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = FxAnchor.Of(c), to = FxAnchor.Of(t), col = new Color(1f, 0.55f, 0.75f), width = 0.12f, life = 1.2f, impact = false });
                    break;
                }
                case BrideArt.Veil:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_WrathLustDefOf.RZ_FacelessVeil) ?? c.health.AddHediff(RZ_WrathLustDefOf.RZ_FacelessVeil);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    break;
                }
                case BrideArt.ToughHeart:
                {
                    var h = (Hediff_ToughHeart)(t.health.hediffSet.GetFirstHediffOfDef(RZ_WrathLustDefOf.RZ_ToughHeart) ?? t.health.AddHediff(RZ_WrathLustDefOf.RZ_ToughHeart));
                    h.bride = c;
                    Hediff_Captivated cap = t.health.hediffSet.GetFirstHediff<Hediff_Captivated>();
                    if (cap != null) t.health.RemoveHediff(cap);
                    if (FxManager.On) FxManager.Add(map, new FxBrideBeat { at = FxAnchor.Of(t), col = new Color(0.95f, 0.85f, 0.7f), beats = 2 });
                    break;
                }
                case BrideArt.Heartstop:
                {
                    // One last beat, and every heart she holds stops with it.
                    int n = 0;
                    foreach (Pawn p in Captives(c).ToList())
                    {
                        Hediff_Captivated h = p.health.hediffSet.GetFirstHediff<Hediff_Captivated>();
                        if (h == null) continue;
                        if (FxManager.On) FxManager.Add(map, new FxBrideBeat { at = FxAnchor.Of(p), col = new Color(1f, 0.4f, 0.6f), beats = 3, flatline = h.Severity >= 0.4f });
                        if (h.Severity >= 0.4f) { h.cap = 1f; h.Severity = 1f; n++; }
                        else h.Severity += 0.3f;
                    }
                    Messages.Message("RZ_HeartsStopped".Translate(c.Named("PAWN"), n), c, MessageTypeDefOf.NeutralEvent, false);
                    break;
                }
            }
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, LustUtility.LustGene(c));
        }
    }

    /// <summary>One of the Bride's guards: a heart tough enough not to be lost to her, and fiercer at her side.</summary>
    public class Hediff_ToughHeart : HediffWithComps
    {
        public Pawn bride;

        public override bool ShouldRemove => base.ShouldRemove || bride == null || bride.Dead;

        public override string LabelInBrackets => bride?.LabelShort;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref bride, "bride");
        }
    }
}
