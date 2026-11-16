using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_WrathDefOf
    {
        public static HistoryEventDef RZ_WorldManaDrain;
        public static HediffDef RZ_Sorrow;
        public static HediffDef RZ_SoulLink;
        public static HediffDef RZ_WrathAnchor;
        public static ThoughtDef RZ_ResonanceJoy;
        public static ThoughtDef RZ_ResonanceSorrow;
        public static DamageDef RZ_SharedPain;
        static RZ_WrathDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_WrathDefOf));
    }

    // ═════════════════════════ World debt ═════════════════════════

    /// <summary>
    /// Mending Fist rewrites cause and effect with mana pulled from the world itself. Every use adds world debt.
    /// The more debt, the likelier each use sets off a disaster: on the bearer's own map, or somewhere far away,
    /// where a faction loses people and blames the colony. Debt slowly fades on its own.
    /// </summary>
    public class WrathComponent : GameComponent
    {
        public static WrathComponent Instance => Current.Game?.GetComponent<WrathComponent>();

        public float worldDebt;

        private static readonly string[] LocalDisasters = { "Flashstorm", "ToxicFallout", "ColdSnap", "HeatWave", "CropBlight", "VolcanicWinter", "SolarFlare" };

        public WrathComponent(Game game) { }

        public float DisasterChance => Mathf.Clamp(worldDebt * 0.03f, 0f, 0.5f);

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 2500 == 53 && worldDebt > 0f)
                worldDebt = Mathf.Max(0f, worldDebt - worldDebt * 0.15f * 2500f / GenDate.TicksPerDay - 0.02f);
        }

        public void AddDebt(Pawn source, float amount)
        {
            worldDebt += amount * RZMod.Settings.wrathDebtMultiplier;
            if (!RZMod.Settings.wrathDisasters || !Rand.Chance(DisasterChance)) return;
            worldDebt = Mathf.Max(0f, worldDebt - 6f);
            if (Rand.Chance(RZMod.Settings.wrathLocalShare) && TryLocalDisaster(source)) return;
            if (!TryDistantDisaster(source)) TryLocalDisaster(source);
        }

        private static bool TryLocalDisaster(Pawn source)
        {
            Map map = source?.MapHeld ?? Find.AnyPlayerHomeMap;
            if (map == null) return false;
            foreach (string name in LocalDisasters.InRandomOrder())
            {
                IncidentDef inc = DefDatabase<IncidentDef>.GetNamedSilentFail(name);
                if (inc == null) continue;
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(inc.category, map);
                parms.forced = true;
                if (!inc.Worker.CanFireNow(parms)) continue;
                Messages.Message("RZ_ManaDrainLocal".Translate(source.Named("PAWN")), MessageTypeDefOf.ThreatSmall);
                if (inc.Worker.TryExecute(parms)) return true;
            }
            return false;
        }

        private static bool TryDistantDisaster(Pawn source)
        {
            Faction f = Find.FactionManager.AllFactionsVisible
                .Where(x => !x.IsPlayer && !x.Hidden && !x.defeated && x.def.humanlikeFaction && !x.def.permanentEnemy)
                .RandomElementWithFallback();
            if (f == null) return false;
            string disaster = ("RZ_Disaster" + Rand.RangeInclusive(1, 5)).Translate();
            int dead = Rand.RangeInclusive(12, 300);
            int goodwill = -Rand.RangeInclusive(8, 20);
            f.TryAffectGoodwillWith(Faction.OfPlayer, goodwill, true, false, RZ_WrathDefOf.RZ_WorldManaDrain);
            Find.LetterStack.ReceiveLetter("RZ_ManaDrainDistantLabel".Translate(),
                "RZ_ManaDrainDistant".Translate(source.Named("PAWN"), f.Name, disaster, dead, -goodwill), LetterDefOf.NegativeEvent);
            return true;
        }

        public override void ExposeData() => Scribe_Values.Look(ref worldDebt, "worldDebt");
    }

    public static class WrathUtility
    {
        public static GeneDef WrathGene(Pawn p) => GreedUtility.FactorGene(p, "RZ_Wrath");

        public static string DebtText()
        {
            var c = WrathComponent.Instance;
            return c == null ? "" : "RZ_WorldDebt".Translate(c.worldDebt.ToString("0.#"), c.DisasterChance.ToStringPercent());
        }

        // Conditions the fist won't touch: other Authorities' marks, and its own cost.
        private static HediffDef[] untouchable;
        public static HediffDef[] Untouchable => untouchable ??= new[]
        {
            RZ_DefOf.RZ_AuthorityStrain, RZ_GluttonyDefOf.RZ_NameEaten, RZ_GluttonyDefOf.RZ_MemoryEaten, RZ_GluttonyDefOf.RZ_Hollowed,
            RZ_GluttonyDefOf.RZ_Overwritten, RZ_GreedDefOf.RZ_HeartFragment, RZ_SlothDefOf.RZ_SlothFinger, RZ_AspectDefOf.RZ_OvereatingBite,
        };

        // Wounds the Mending Fist overcomes that nothing else does: the Death God's, and Typhon's judgment.
        private static readonly string[] Overcomes = { "RZ_DeathGodMark", "RZ_LimbRot", "RZ_Strangled" };

        /// <summary>
        /// Close fresh wounds, then rewrite up to <paramref name="fixes"/> older ones: a scar, or a lost part grown back.
        /// Only wounds: never disease, curses, age, hunger, the mind, or a Lust transformation.
        /// </summary>
        public static void Mend(Pawn p, float injuryHeal, int fixes)
        {
            float left = injuryHeal;
            foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).OrderByDescending(i => i.Severity).ToList())
            {
                if (left <= 0f) break;
                float h = Mathf.Min(inj.Severity, left);
                inj.Heal(h);
                left -= h;
            }
            foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => Overcomes.Contains(h.def.defName)).ToList()) p.health.RemoveHediff(h);
            for (int i = 0; i < fixes; i++)
            {
                Hediff_MissingPart lost = p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                    .Where(m => m.Part.parent == null || !p.health.hediffSet.PartIsMissing(m.Part.parent))
                    .OrderByDescending(m => m.Part.coverageAbsWithChildren).FirstOrDefault();
                if (lost != null) { p.health.RestorePart(lost.Part); continue; }
                Hediff_Injury scar = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(x => x.IsPermanent()).OrderByDescending(x => x.Severity).FirstOrDefault();
                if (scar != null) { p.health.RemoveHediff(scar); continue; }
                break;
            }
        }

        public static void Repair(Thing t, float fraction)
        {
            if (!t.def.useHitPoints || t.HitPoints >= t.MaxHitPoints) return;
            t.HitPoints = Mathf.Min(t.MaxHitPoints, t.HitPoints + Mathf.CeilToInt(t.MaxHitPoints * fraction));
        }

        public static void Punch(Thing t, string text)
        {
            if (!t.Spawned) return;
            FleckMaker.ThrowLightningGlow(t.DrawPos, t.Map, 1.2f);
            MoteMaker.ThrowText(t.DrawPos, t.Map, text, new Color(1f, 0.6f, 0.3f), 2f);
        }
    }

    // ═════════════════════════ Mending Fist ═════════════════════════

    public class CompProperties_MendingBlow : CompProperties_AbilityEffect
    {
        public float injuryHeal = 999f;
        public int fixes = 3;
        public float strain = 0.08f;
        public float debt = 1f;
        public float thingDebt = 0.5f;
        public CompProperties_MendingBlow() => compClass = typeof(CompAbilityEffect_MendingBlow);
    }

    /// <summary>A punch that rewrites cause and effect: people are healed of almost anything, things are made whole.</summary>
    public class CompAbilityEffect_MendingBlow : CompAbilityEffect
    {
        public new CompProperties_MendingBlow Props => (CompProperties_MendingBlow)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Thing t = target.Thing;
            bool ok = t is Pawn p ? !p.Dead : t != null && t.def.useHitPoints && t.HitPoints < t.MaxHitPoints;
            if (!ok && throwMessages) Messages.Message("RZ_NothingToMend".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            if (target.Thing is Pawn p)
            {
                WrathUtility.Mend(p, Props.injuryHeal, Props.fixes);
                WrathComponent.Instance?.AddDebt(caster, Props.debt);
            }
            else
            {
                WrathUtility.Repair(target.Thing, 1f);
                WrathComponent.Instance?.AddDebt(caster, Props.thingDebt);
            }
            WrathUtility.Punch(target.Thing, "RZ_Mended".Translate());
            if (FxManager.On && target.Thing.Spawned)
                FxManager.Add(target.Thing.Map, new FxFistBarrage { at = FxAnchor.Of(target.Thing), from = caster.DrawPos, col = FistColor.Of(caster), count = 6, duration = 0.4f, spread = 40f, silent = true });
            WitchFactorUtility.AddStrain(caster, Props.strain, WrathUtility.WrathGene(caster));
        }

        public override string ExtraTooltipPart() =>
            WrathUtility.DebtText() + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_MendingQuake : CompProperties_AbilityEffect
    {
        public float radius = 6.9f;
        public float injuryHeal = 40f;
        public int fixes = 1;
        public float repairFraction = 0.35f;
        public float strain = 0.2f;
        public float debt = 4f;
        public CompProperties_MendingQuake() => compClass = typeof(CompAbilityEffect_MendingQuake);
    }

    /// <summary>Punch the ground: everyone friendly nearby is mended a little, and so is everything friendly nearby.</summary>
    public class CompAbilityEffect_MendingQuake : CompAbilityEffect
    {
        public new CompProperties_MendingQuake Props => (CompProperties_MendingQuake)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null) return;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(caster.Position, map, Props.radius, true).ToList())
            {
                if (t is Pawn p)
                {
                    if (p.Dead || p.HostileTo(caster)) continue;
                    WrathUtility.Mend(p, Props.injuryHeal, Props.fixes);
                    WrathUtility.Punch(p, "RZ_Mended".Translate());
                }
                else if (t is Building b && (b.Faction == null || !b.Faction.HostileTo(caster.Faction)))
                    WrathUtility.Repair(b, Props.repairFraction);
            }
            foreach (IntVec3 c in GenRadial.RadialCellsAround(caster.Position, Props.radius, true))
                if (c.InBounds(map) && Rand.Chance(0.25f)) FleckMaker.ThrowDustPuffThick(c.ToVector3Shifted(), map, 1.4f, new Color(0.9f, 0.55f, 0.3f));
            WrathComponent.Instance?.AddDebt(caster, Props.debt);
            WitchFactorUtility.AddStrain(caster, Props.strain, WrathUtility.WrathGene(caster));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);

        public override string ExtraTooltipPart() =>
            WrathUtility.DebtText() + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ═════════════════════════ Soulwashing ═════════════════════════

    public enum Emotion { Joy, Wrath, Sorrow }

    public class CompProperties_Resonance : CompProperties_AbilityEffect
    {
        public Emotion emotion;
        public float radius = 7.9f;
        public float strain = 0.12f;
        public CompProperties_Resonance() => compClass = typeof(CompAbilityEffect_Resonance);
    }

    /// <summary>
    /// Polarize one emotion and push it into everyone nearby. Joy soothes allies and snaps them out of breakdowns.
    /// Wrath drives enemies berserk; Sorrow drowns them. The more psychically sensitive, the harder it lands;
    /// the psychically deaf feel nothing.
    /// </summary>
    public class CompAbilityEffect_Resonance : CompAbilityEffect
    {
        public new CompProperties_Resonance Props => (CompProperties_Resonance)props;

        private static float Chance(Pawn p) => Mathf.Clamp01(0.6f * p.GetStatValue(StatDefOf.PsychicSensitivity));

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null) return;
            IntVec3 center = Props.emotion == Emotion.Joy ? caster.Position : target.Cell;
            int touched = 0;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.Position.InHorDistOf(center, Props.radius)).ToList())
            {
                bool hostile = p.HostileTo(caster);
                switch (Props.emotion)
                {
                    case Emotion.Joy:
                        if (hostile || !p.RaceProps.Humanlike) continue;
                        p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_WrathDefOf.RZ_ResonanceJoy);
                        if (p.InMentalState && !p.InAggroMentalState) p.MentalState.RecoverFromState();
                        break;
                    case Emotion.Wrath:
                        if (!hostile || p.mindState?.mentalStateHandler == null || !Rand.Chance(Chance(p))) continue;
                        p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_SoulwashReason".Translate(),
                            true, true, false, null, false, false, false);
                        break;
                    case Emotion.Sorrow:
                        if (!hostile || !Rand.Chance(Chance(p))) continue;
                        Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_WrathDefOf.RZ_Sorrow);
                        if (old != null) p.health.RemoveHediff(old);
                        p.health.AddHediff(RZ_WrathDefOf.RZ_Sorrow);
                        p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_WrathDefOf.RZ_ResonanceSorrow);
                        break;
                }
                touched++;
                FleckMaker.ThrowLightningGlow(p.DrawPos, map, 0.8f);
            }
            Messages.Message(("RZ_Resonance" + Props.emotion).Translate(caster.Named("PAWN"), touched), caster, MessageTypeDefOf.NeutralEvent, false);
            WitchFactorUtility.AddStrain(caster, Props.strain, WrathUtility.WrathGene(caster));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) =>
            GenDraw.DrawRadiusRing(Props.emotion == Emotion.Joy ? parent.pawn.Position : target.Cell, Props.radius);

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_SharedSenses : CompProperties_AbilityEffect
    {
        public float radius = 6.9f;
        public float strain = 0.25f;
        public CompProperties_SharedSenses() => compClass = typeof(CompAbilityEffect_SharedSenses);
    }

    /// <summary>Bind every enemy in an area together: what one feels, all feel. When one dies, the others may die the same way.</summary>
    public class CompAbilityEffect_SharedSenses : CompAbilityEffect
    {
        public new CompProperties_SharedSenses Props => (CompProperties_SharedSenses)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null) return;
            int group = Rand.Int;
            int n = 0;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.HostileTo(caster) && x.Position.InHorDistOf(target.Cell, Props.radius)).ToList())
            {
                Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_WrathDefOf.RZ_SoulLink);
                if (old != null) p.health.RemoveHediff(old);
                var h = (Hediff_SoulLink)HediffMaker.MakeHediff(RZ_WrathDefOf.RZ_SoulLink, p);
                h.group = group;
                h.linker = caster;
                p.health.AddHediff(h);
                FleckMaker.ThrowLightningGlow(p.DrawPos, map, 0.8f);
                n++;
            }
            Messages.Message("RZ_SoulsLinked".Translate(caster.Named("PAWN"), n), caster, MessageTypeDefOf.NeutralEvent, false);
            WitchFactorUtility.AddStrain(caster, Props.strain, WrathUtility.WrathGene(caster));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class Hediff_SoulLink : HediffWithComps
    {
        public int group;
        public Pawn linker;
        private static bool propagating;

        public IEnumerable<Pawn> Others()
        {
            if (pawn.MapHeld == null) yield break;
            foreach (Pawn p in pawn.MapHeld.mapPawns.AllPawnsSpawned)
            {
                if (p == pawn || p.Dead) continue;
                var h = p.health.hediffSet.GetFirstHediff<Hediff_SoulLink>();
                if (h != null && h.group == group) yield return p;
            }
        }

        /// <summary>Damage hook: half of every hit is felt by everyone else in the link.</summary>
        public void Share(DamageInfo dinfo)
        {
            if (propagating || dinfo.Amount <= 0f || !dinfo.Def.harmsHealth) return;
            propagating = true;
            try
            {
                foreach (Pawn o in Others().ToList())
                    o.TakeDamage(new DamageInfo(RZ_WrathDefOf.RZ_SharedPain, dinfo.Amount * 0.5f, 1f, -1f, linker));
            }
            finally { propagating = false; }
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            var others = Others().ToList();
            Pawn by = linker;
            // Die the same way: deferred, so we aren't killing pawns from inside another pawn's death.
            WitchFactorComponent.Instance?.Defer(() =>
            {
                foreach (Pawn o in others)
                {
                    if (o.Dead) continue;
                    // One echo per real death: unlink them first so their own death doesn't echo again.
                    Hediff link = o.health.hediffSet.GetFirstHediff<Hediff_SoulLink>();
                    if (link != null) o.health.RemoveHediff(link);
                    if (Rand.Chance(0.35f)) o.Kill(new DamageInfo(RZ_WrathDefOf.RZ_SharedPain, 99f, 1f, -1f, by));
                    else o.TakeDamage(new DamageInfo(RZ_WrathDefOf.RZ_SharedPain, 25f, 1f, -1f, by));
                }
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref group, "group");
            Scribe_References.Look(ref linker, "linker");
        }
    }

    public class CompProperties_HeartOfWrath : CompProperties_AbilityEffect
    {
        public float strain = 0.2f;
        public CompProperties_HeartOfWrath() => compClass = typeof(CompAbilityEffect_HeartOfWrath);
    }

    /// <summary>Tie your own soul into the link: anyone who hurts you feels it, and if you die, everyone you linked dies with you.</summary>
    public class CompAbilityEffect_HeartOfWrath : CompAbilityEffect
    {
        public new CompProperties_HeartOfWrath Props => (CompProperties_HeartOfWrath)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_WrathDefOf.RZ_WrathAnchor);
            if (old != null) p.health.RemoveHediff(old);
            p.health.AddHediff(RZ_WrathDefOf.RZ_WrathAnchor);
            WitchFactorUtility.AddStrain(p, Props.strain, WrathUtility.WrathGene(p));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class Hediff_WrathAnchor : HediffWithComps
    {
        private static bool reflecting;

        /// <summary>Damage hook: the attacker feels a third of what they dealt.</summary>
        public void Reflect(DamageInfo dinfo)
        {
            if (reflecting || !(dinfo.Instigator is Pawn attacker) || attacker == pawn || attacker.Dead || dinfo.Amount <= 0f) return;
            reflecting = true;
            try { attacker.TakeDamage(new DamageInfo(RZ_WrathDefOf.RZ_SharedPain, dinfo.Amount * 0.33f, 1f, -1f, pawn)); }
            finally { reflecting = false; }
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Pawn me = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.ToList())
                {
                    var link = p.health?.hediffSet?.GetFirstHediff<Hediff_SoulLink>();
                    if (link != null && link.linker == me) p.Kill(new DamageInfo(RZ_WrathDefOf.RZ_SharedPain, 99f, 1f, -1f, me));
                }
            });
        }
    }

    public static class WrathDamage
    {
        /// <summary>Called from the shared damage hook after everything that could absorb the hit.</summary>
        public static void OnDamage(Pawn p, DamageInfo dinfo)
        {
            p.health.hediffSet.GetFirstHediff<Hediff_SoulLink>()?.Share(dinfo);
            p.health.hediffSet.GetFirstHediff<Hediff_WrathAnchor>()?.Reflect(dinfo);
        }
    }
}
