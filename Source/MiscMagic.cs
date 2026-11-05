using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    // A handful of odd arts from around the world:
    //  - Faust's explosion technique: magic formulas hung in the air ahead of time, invisible, that blow up whoever
    //    walks into them (or a flame touches them), each one setting off the next. Someone who can sense a disturbance
    //    in the mana in the air (or smell the miasma) sees them coming and gets clear of most of it.
    //  - Sergei's mana poisoning: born fouling the mana in the air around him. Casters near him pay more and hit
    //    softer, and oni (who live by the mana in their horns) all but choke.
    //  - Lilac's dream arts, the near-lost forbidden art: hypnosis (stop the mana flowing into someone's Od and they
    //    sleep), a whole crowd put to sleep at once, a thought implanted (they believe you're on their side for a
    //    while), and scouring someone's memories.
    //  - Shion's Musa and El Musa: grey magic from no element of this world, that breaks barriers.

    [DefOf]
    public static class RZ_MiscMagicDefOf
    {
        public static TraitDef RZ_ExplosionFormulas;
        public static TraitDef RZ_ManaPoisoner;
        public static TraitDef RZ_DreamArts;
        public static TraitDef RZ_OtherworldMagic;
        public static HediffDef RZ_ManaPoisoned;
        public static HediffDef RZ_Hypnotized;
        public static HediffDef RZ_ImplantedThought;
        public static HediffDef RZ_MemoriesScoured;
        static RZ_MiscMagicDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_MiscMagicDefOf));
    }

    public static class MiscMagic
    {
        private static readonly SpellInfo Practice = new SpellInfo { element = ManaElement.Yin, anyElement = true };
        private static readonly List<Pawn> poisoners = new List<Pawn>();
        public const float PoisonRange = 14.9f;

        public static bool Has(Pawn p, TraitDef t) => RZMod.Settings.miscArts && t != null && p?.story?.traits?.HasTrait(t) == true;

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            Set(p, new[] { "RZ_SetFormula", "RZ_DetonateFormulas" }, Has(p, RZ_MiscMagicDefOf.RZ_ExplosionFormulas));
            Set(p, new[] { "RZ_Hypnosis", "RZ_MassSleep", "RZ_ImplantThought", "RZ_ScourMemories" }, Has(p, RZ_MiscMagicDefOf.RZ_DreamArts));
            Set(p, new[] { "RZ_Musa", "RZ_ElMusa" }, Has(p, RZ_MiscMagicDefOf.RZ_OtherworldMagic));
        }

        private static void Set(Pawn p, string[] names, bool want)
        {
            foreach (string n in names)
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a == null) continue;
                bool has = p.abilities.GetAbility(a, true) != null;
                if (want && !has) p.abilities.GainAbility(a);
                else if (!want && has) p.abilities.RemoveAbility(a);
            }
        }

        public static bool CanUse(Pawn p, out string why)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            why = null;
            if (g == null) why = "RZ_NoGate".Translate();
            else if (g.broken) why = "RZ_GateBroken".Translate().CapitalizeFirst();
            return why == null;
        }

        public static void Pay(Pawn p, float mana, float xp) => ManaUtility.GateOf(p)?.Cast(Practice, mana, xp);

        // ───────────────────────── Mana poisoning ─────────────────────────

        public static void Track(Pawn p)
        {
            bool on = p.Spawned && !p.Dead && Has(p, RZ_MiscMagicDefOf.RZ_ManaPoisoner);
            if (on && !poisoners.Contains(p)) poisoners.Add(p);
            else if (!on) poisoners.Remove(p);
            // Oni near the poison choke on it.
            if (RZ_MiscMagicDefOf.RZ_ManaPoisoned == null || !Oni.Is(p)) return;
            bool near = Poisoned(p);
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_MiscMagicDefOf.RZ_ManaPoisoned);
            if (near && h == null) p.health.AddHediff(RZ_MiscMagicDefOf.RZ_ManaPoisoned);
            else if (!near && h != null) p.health.RemoveHediff(h);
        }

        /// <summary>Someone breathing the poisoned mana around a poisoner (not the poisoner himself).</summary>
        public static bool Poisoned(Pawn p)
        {
            if (poisoners.Count == 0 || p?.Map == null) return false;
            for (int i = poisoners.Count - 1; i >= 0; i--)
            {
                Pawn s = poisoners[i];
                if (s.Destroyed || !s.Spawned) { poisoners.RemoveAt(i); continue; }
                if (s != p && s.Map == p.Map && s.Position.InHorDistOf(p.Position, PoisonRange)) return true;
            }
            return false;
        }

        public static float CostFactor(Pawn p) => Poisoned(p) ? 1.5f : 1f;

        /// <summary>A spell cast in poisoned air comes out weaker.</summary>
        public static void WeakenSpell(ref DamageInfo dinfo)
        {
            if (poisoners.Count == 0 || !(dinfo.Instigator is Pawn c) || dinfo.Def == null || !dinfo.Def.HasModExtension<MagicDamage>()) return;
            if (Poisoned(c)) dinfo.SetAmount(dinfo.Amount * 0.6f);
        }

        // ───────────────────────── Dream arts ─────────────────────────

        /// <summary>Whether the art takes hold: the less psychically sensitive, the more they resist.</summary>
        public static bool Takes(Pawn t, float bonus = 0f)
        {
            if (t.RaceProps.IsMechanoid || ReinhardArts.Excess(t)) return false;
            if (!t.RaceProps.Humanlike) return Rand.Chance(0.9f + bonus);
            return Rand.Chance(Mathf.Clamp(t.GetStatValue(StatDefOf.PsychicSensitivity) * 0.8f + bonus, 0.1f, 0.95f));
        }

        public static void Hypnotize(Pawn t, int ticks)
        {
            Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_MiscMagicDefOf.RZ_Hypnotized) ?? t.health.AddHediff(RZ_MiscMagicDefOf.RZ_Hypnotized);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.Max(d.ticksToDisappear, ticks);
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxMist { at = t.DrawPos, radius = 0.8f, col = new Color(0.8f, 0.65f, 0.95f, 0.5f), glow = true, life = 2f });
        }

        public static void Resisted(Pawn t)
        {
            if (t.Spawned) MoteMaker.ThrowText(t.DrawPos, t.Map, "RZ_DreamResisted".Translate(), new Color(0.85f, 0.75f, 0.95f), 1.8f);
        }
    }

    /// <summary>A thought planted by dream arts: for a while they believe they're on your side. Then they wake up.</summary>
    public class Hediff_ImplantedThought : HediffWithComps
    {
        public Faction original;
        public bool wasPrisoner;

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.Dead || pawn.Destroyed || pawn.Faction == original) return;
            Faction back = original;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p.Dead || p.Destroyed) return;
                if (back == null || back.defeated) { if (p.Faction != null && p.Faction != Faction.OfPlayerSilentFail) p.SetFaction(null); }
                else p.SetFaction(back);
                if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_ThoughtFaded".Translate(), new Color(0.85f, 0.75f, 0.95f), 2.5f);
                if (PawnUtility.ShouldSendNotificationAbout(p) || back == Faction.OfPlayerSilentFail)
                    Messages.Message("RZ_ThoughtFadedMsg".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref original, "original");
            Scribe_Values.Look(ref wasPrisoner, "wasPrisoner");
        }
    }

    public enum MiscArt { SetFormula, Detonate, Hypnosis, MassSleep, Implant, Scour, Musa, ElMusa }

    public class CompProperties_MiscArt : CompProperties_AbilityEffect
    {
        public MiscArt art;
        public float mana = 0.2f;
        public float xp = 5f;
        public float radius;
        public ThingDef projectile;
        public CompProperties_MiscArt() => compClass = typeof(CompAbilityEffect_MiscArt);
    }

    public class CompAbilityEffect_MiscArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_MiscArt Props => (CompProperties_MiscArt)props;
        public bool AISkip => Props.art == MiscArt.Detonate || Props.art == MiscArt.Implant || Props.art == MiscArt.Scour || Props.art == MiscArt.SetFormula;

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.mana > 0f && !MiscMagic.CanUse(parent.pawn, out reason)) return true;
            if (Props.art == MiscArt.Detonate && ExplosionFormulas.Of(parent.pawn.Map)?.CountOf(parent.pawn) == 0) { reason = "RZ_NoFormulas".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            if (Props.mana <= 0f) return null;
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            return "RZ_SpellCost".Translate((Props.mana * ManaMods.CostFactor(parent.pawn)).ToString("0.00"), (g?.Mana ?? 0f).ToString("0.00"));
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.radius > 0f) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn, c = parent.pawn;
            switch (Props.art)
            {
                case MiscArt.Hypnosis:
                case MiscArt.Implant:
                case MiscArt.Scour:
                    if (t == null || t == c || t.Dead) return false;
                    if (Props.art != MiscArt.Hypnosis && !t.RaceProps.Humanlike) return false;
                    if (Props.art == MiscArt.Implant && (t.Faction == c.Faction || t.Downed || t.IsPrisoner)) return false;
                    break;
                case MiscArt.SetFormula:
                    if (c.Map == null || !target.Cell.InBounds(c.Map) || target.Cell.Impassable(c.Map)) return false;
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            if (Props.mana > 0f) MiscMagic.Pay(c, Props.mana, Props.xp);
            Pawn t = target.Pawn;
            switch (Props.art)
            {
                case MiscArt.SetFormula: ExplosionFormulas.Of(map)?.Set(c, target.Cell); break;
                case MiscArt.Detonate: ExplosionFormulas.Of(map)?.DetonateAll(c); break;
                case MiscArt.Hypnosis:
                    if (MiscMagic.Takes(t)) MiscMagic.Hypnotize(t, 7500); else MiscMagic.Resisted(t);
                    break;
                case MiscArt.MassSleep:
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().ToList())
                    {
                        if (p == c || p.Dead || p.Faction == c.Faction || (p.Faction != null && c.Faction != null && !p.Faction.HostileTo(c.Faction) && p.Faction.def.humanlikeFaction && !p.HostileTo(c))) continue;
                        if (MiscMagic.Takes(p, -0.1f)) MiscMagic.Hypnotize(p, 15000);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = target.Cell.ToVector3Shifted(), radius = Props.radius, col = new Color(0.8f, 0.65f, 0.95f, 0.35f), glow = true, life = 3.5f });
                    break;
                case MiscArt.Implant: Implant(c, t); break;
                case MiscArt.Scour: Scour(c, t); break;
                case MiscArt.Musa:
                case MiscArt.ElMusa:
                    Shinobi.Launch(c, Props.projectile, target, 1, 0f);
                    break;
            }
        }

        /// <summary>They come to believe you're one of them, and turn on whoever was chasing you.</summary>
        private static void Implant(Pawn c, Pawn t)
        {
            if (!MiscMagic.Takes(t, -0.15f)) { MiscMagic.Resisted(t); return; }
            var h = (Hediff_ImplantedThought)HediffMaker.MakeHediff(RZ_MiscMagicDefOf.RZ_ImplantedThought, t);
            h.original = t.Faction;
            t.SetFaction(c.Faction, c);
            t.health.AddHediff(h);
            t.jobs?.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
            if (t.Spawned) MoteMaker.ThrowText(t.DrawPos, t.Map, "RZ_ThoughtImplanted".Translate(), new Color(0.85f, 0.75f, 0.95f), 2.5f);
        }

        /// <summary>Look through their memories: learn what they know, and leave them with less to hold on to.</summary>
        private static void Scour(Pawn c, Pawn t)
        {
            if (!t.Downed && !t.IsPrisoner && !t.health.hediffSet.HasHediff(RZ_MiscMagicDefOf.RZ_Hypnotized) && !MiscMagic.Takes(t, -0.2f)) { MiscMagic.Resisted(t); return; }
            SkillRecord best = t.skills?.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).FirstOrDefault();
            if (best != null && c.skills != null) c.skills.Learn(best.def, 3000f, true);
            if (t.guest != null && t.IsPrisonerOfColony)
            {
                t.guest.resistance *= 0.6f;
                if (ModsConfig.IdeologyActive) t.guest.will *= 0.8f;
            }
            if (RZ_MiscMagicDefOf.RZ_MemoriesScoured != null) t.health.AddHediff(RZ_MiscMagicDefOf.RZ_MemoriesScoured);
            Messages.Message("RZ_MemoriesScouredMsg".Translate(c.Named("PAWN"), t.Named("TARGET"), best?.def.label ?? "-"), new LookTargets(c, t), MessageTypeDefOf.PositiveEvent, false);
        }
    }

    // ───────────────────────── Explosion formulas ─────────────────────────

    public class ExplosionFormulas : MapComponent
    {
        private class Formula : IExposable
        {
            public Pawn caster;
            public Faction faction;
            public IntVec3 cell;
            public int fuse = -1;   // ticks until it goes off, once set off
            public void ExposeData()
            {
                Scribe_References.Look(ref caster, "caster");
                Scribe_References.Look(ref faction, "faction");
                Scribe_Values.Look(ref cell, "cell");
                Scribe_Values.Look(ref fuse, "fuse", -1);
            }
        }

        public const int Max = 8;
        private List<Formula> formulas = new List<Formula>();

        public ExplosionFormulas(Map map) : base(map) { }
        public static ExplosionFormulas Of(Map map) => map?.GetComponent<ExplosionFormulas>();

        public int CountOf(Pawn c) => formulas.Count(f => f.caster == c);

        public void Set(Pawn c, IntVec3 cell)
        {
            List<Formula> mine = formulas.Where(f => f.caster == c).ToList();
            if (mine.Count >= Max) formulas.Remove(mine[0]);
            formulas.Add(new Formula { caster = c, faction = c.Faction, cell = cell });
            if (FxManager.On && c.Faction == Faction.OfPlayerSilentFail)
                FxManager.Add(map, new FxSigil { at = cell.ToVector3Shifted(), col = new Color(1f, 0.6f, 0.35f), radius = 0.7f, life = 0.8f });
        }

        public void DetonateAll(Pawn c)
        {
            foreach (Formula f in formulas) if (f.caster == c && f.fuse < 0) f.fuse = 1;
        }

        /// <summary>Who feels the disturbance in the air (or smells the miasma) before they walk into it.</summary>
        public static bool Senses(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            return (g != null && g.aptitude >= 3) || Oni.Is(p) || Halibel.Is(p) || Cecilus.Is(p) || Crusch.HasEye(p);
        }

        public override void MapComponentTick()
        {
            if (formulas.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = formulas.Count - 1; i >= 0; i--)
            {
                Formula f = formulas[i];
                if (f.fuse > 0 && --f.fuse == 0) { formulas.RemoveAt(i); Blow(f); }
            }
            if (now % 15 != 0) return;
            foreach (Formula f in formulas)
            {
                if (f.fuse >= 0) continue;
                // A flame (a fire, a lit pipe) touching it sets it off as surely as a foot.
                if (f.cell.GetFirstThing(map, ThingDefOf.Fire) != null) { f.fuse = 1; continue; }
                foreach (Thing t in GenRadial.RadialDistinctThingsAround(f.cell, map, 1.2f, true))
                    if (t is Pawn p && !p.Dead && f.faction != null && p.Faction != null && p.Faction.HostileTo(f.faction)) { f.fuse = 1; break; }
            }
        }

        private void Blow(Formula f)
        {
            const float radius = 2.4f;
            Vector3 at = f.cell.ToVector3Shifted();
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(f.cell, map, radius, true).ToList())
            {
                if (t.Destroyed) continue;
                if (t is Pawn p)
                {
                    if (p.Dead) continue;
                    float dmg = 26f;
                    if (Senses(p))
                    {
                        dmg *= 0.35f;
                        if (Rand.Chance(0.4f)) MoteMaker.ThrowText(p.DrawPos, map, "RZ_SensedFormula".Translate(), new Color(1f, 0.8f, 0.6f), 1.6f);
                    }
                    p.TakeDamage(new DamageInfo(DamageDefOf.Bomb, dmg, 0.4f, -1f, f.caster));
                }
                else if (t is Building b && b.def.useHitPoints) b.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 40f, 0.4f, -1f, f.caster));
            }
            DamageDefOf.Bomb.soundExplosion?.PlayOneShot(new TargetInfo(f.cell, map));
            FleckMaker.Static(at, map, FleckDefOf.ExplosionFlash, radius * 4f);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = at, col = new Color(1f, 0.6f, 0.3f), radius = radius, sparks = 18 });
            // One sets off the next.
            foreach (Formula o in formulas)
                if (o.fuse < 0 && o.cell.InHorDistOf(f.cell, 5.9f)) o.fuse = 8;
        }

        /// <summary>The player sees their own formulas, faintly; nobody else does.</summary>
        public void DrawFor(FxDraw d, float clock)
        {
            foreach (Formula f in formulas)
            {
                if (f.faction != Faction.OfPlayerSilentFail) continue;
                Vector3 c = f.cell.ToVector3Shifted();
                float pulse = f.fuse > 0 ? 1f : 0.5f + 0.5f * Mathf.Sin(clock * 2f + f.cell.x);
                d.Band(FxMats.Runes, new Color(1f, 0.6f, 0.35f, 0.22f * pulse), c, 0.55f, 0.18f, clock * 20f, 24, 3f, d.Ground + 0.001f);
                d.Sprite(FxMats.Glow, new Color(1f, 0.55f, 0.3f, 0.18f * pulse), c, 0.6f, 0f, d.Ground + 0.0012f);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref formulas, "formulas", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { formulas ??= new List<Formula>(); formulas.RemoveAll(f => f == null); }
        }
    }

    // ───────────────────────── Musa ─────────────────────────

    /// <summary>Musa's grey ball: whatever barrier it touches comes apart. El Musa's is huge, and bursts.</summary>
    public class Projectile_Musa : Projectile_Spell
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 cell = Position;
            Thing launcher = Launcher;
            bool big = def.defName.Contains("ElMusa");
            base.Impact(hitThing, blockedByShield);
            if (map == null) return;
            float r = big ? 2.9f : 1.4f;
            foreach (IntVec3 x in GenRadial.RadialCellsAround(cell, r, true))
            {
                if (!x.InBounds(map)) continue;
                MagicBarriers.Of(map)?.Dispel(x);
                IceFields.Of(map)?.Dispel(x);
            }
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(cell, map, r, true).OfType<Pawn>().ToList())
            {
                foreach (HediffDef d in new[] { RZ_IceDefOf.RZ_HumaVeil, DefDatabase<HediffDef>.GetNamedSilentFail("RZ_YinBarrier"), DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MultiBarrier"), DefDatabase<HediffDef>.GetNamedSilentFail("RZ_EMM") })
                {
                    Hediff h = d != null ? p.health.hediffSet.GetFirstHediffOfDef(d) : null;
                    if (h == null) continue;
                    p.health.RemoveHediff(h);
                    MoteMaker.ThrowText(p.DrawPos, map, "RZ_BarrierBroken".Translate(), new Color(0.8f, 0.8f, 0.82f), 1.8f);
                }
                if (big && p != hitThing && !p.Dead && (launcher == null || p.HostileTo(launcher)))
                    p.TakeDamage(new DamageInfo(def.projectile.damageDef, 18f, 0.3f, -1f, launcher));
            }
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = cell.ToVector3Shifted(), col = new Color(0.72f, 0.72f, 0.75f), radius = r, sparks = big ? 20 : 8, smoke = new Color(0.5f, 0.5f, 0.52f, 0.5f) });
        }
    }
}
