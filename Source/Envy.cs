using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Envy. Nobody knows what the Authority of Envy really is, so this one is built from what the Witch of Envy
    // has been seen to do: shadows that seize, impale and devour, hands that pass through flesh to the heart,
    // a veil no blow can touch, a watch kept over one beloved, and a body that will not stay dead.

    [DefOf]
    public static class RZ_EnvyDefOf
    {
        public static HediffDef RZ_ShadowVeil;
        public static HediffDef RZ_SwollenShadow;
        public static HediffDef RZ_Watched;
        public static HediffDef RZ_Buried;
        public static ThoughtDef RZ_RewrittenMemory;
        public static DamageDef RZ_Compression;
        static RZ_EnvyDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_EnvyDefOf));
    }

    public static class EnvyUtility
    {
        public static readonly Color Shadow = new Color(0.05f, 0.03f, 0.08f);

        public static GeneDef EnvyGene(Pawn p) => GreedUtility.FactorGene(p, "RZ_Envy");

        public static void Smoke(Vector3 at, Map map, int puffs = 3, float size = 1.2f)
        {
            if (map == null) return;
            for (int i = 0; i < puffs; i++)
                FleckMaker.ThrowDustPuffThick(at + new Vector3(Rand.Range(-0.5f, 0.5f), 0f, Rand.Range(-0.5f, 0.5f)), map, size * Rand.Range(0.7f, 1.3f), Shadow);
        }

        /// <summary>A trail of shadow from the caster to the target.</summary>
        public static void Trail(Pawn from, Vector3 to)
        {
            if (!from.Spawned) return;
            Vector3 a = from.DrawPos;
            for (int i = 1; i <= 7; i++) Smoke(Vector3.Lerp(a, to, i / 7f), from.Map, 1, 0.9f);
        }

        public static BodyPartRecord RandomOrgan(Pawn p) =>
            p.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside)
                .Where(b => b.def.defName != "Brain" && b.def != BodyPartDefOf.Heart && b.def.hitPoints > 0).RandomElementWithFallback();

        /// <summary>Someone the Envy bearer watches over was hurt: sometimes a shadow hand finds the one who did it.</summary>
        public static void OnHurt(Pawn victim, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn attacker) || attacker == victim || attacker.Dead) return;
            Hediff_Watched w = victim.health.hediffSet.GetFirstHediff<Hediff_Watched>();
            if (w?.watcher == null || w.watcher == attacker || w.watcher.Dead || !Rand.Chance(0.35f)) return;
            Pawn watcher = w.watcher;
            float reach = victim.Spawned && attacker.Spawned && attacker.Map == victim.Map ? EnvyFx.Heart(watcher, attacker, victim) : 0f;
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(reach), () =>
            {
                if (attacker.Dead || attacker.health == null) return;
                BodyPartRecord heart = GreedUtility.Heart(attacker);
                if (attacker.Spawned && !FxManager.On) Smoke(attacker.DrawPos, attacker.Map, 4);
                attacker.stances?.stunner?.StunFor(180, watcher, true, true, false);
                attacker.TakeDamage(new DamageInfo(RZ_RBDDefOf.RZ_WitchsHand, Rand.Range(4f, 7f), 999f, -1f, watcher, heart));
                if (PawnUtility.ShouldSendNotificationAbout(watcher) || PawnUtility.ShouldSendNotificationAbout(victim))
                    Messages.Message("RZ_WatchStrikes".Translate(watcher.Named("WATCHER"), victim.Named("VICTIM"), attacker.Named("ATTACKER")), attacker, MessageTypeDefOf.NeutralEvent);
            });
        }
    }

    // ───────────────────────── Shadow Tendrils ─────────────────────────

    public class CompProperties_ShadowTendrils : CompProperties_AbilityEffect
    {
        public IntRange stunTicks = new IntRange(120, 200);
        public int stabs = 2;
        public FloatRange damagePerStab = new FloatRange(7f, 10f);
        public float armorPenetration = 0.4f;
        public FloatRange innerDamage = new FloatRange(6f, 10f);
        public int innerMinInjuries = 2;
        public float strain = 0.1f;
        public CompProperties_ShadowTendrils() => compClass = typeof(CompAbilityEffect_ShadowTendrils);
    }

    /// <summary>Tendrils seize and impale. Into someone already wounded, the shadow slips through the wounds and bursts outward.</summary>
    public class CompAbilityEffect_ShadowTendrils : CompAbilityEffect
    {
        public new CompProperties_ShadowTendrils Props => (CompProperties_ShadowTendrils)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, caster = parent.pawn;
            float reach = EnvyFx.Tendrils(caster, v, Props.stabs + 1);
            if (!FxManager.On) EnvyUtility.Trail(caster, v.DrawPos);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(reach), () =>
            {
                if (v.Dead || !v.Spawned) return;
                int wounds = v.health.hediffSet.hediffs.OfType<Hediff_Injury>().Count();
                v.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, caster, true, true, false);
                for (int i = 0; i < Props.stabs && !v.Dead; i++)
                    v.TakeDamage(new DamageInfo(DamageDefOf.Stab, Props.damagePerStab.RandomInRange, Props.armorPenetration, -1f, caster));
                if (!v.Dead && wounds >= Props.innerMinInjuries)
                {
                    BodyPartRecord organ = EnvyUtility.RandomOrgan(v);
                    if (organ != null) v.TakeDamage(new DamageInfo(RZ_RBDDefOf.RZ_WitchsHand, Props.innerDamage.RandomInRange, 999f, -1f, caster, organ));
                }
                if (v.Spawned && !FxManager.On) EnvyUtility.Smoke(v.DrawPos, v.Map, 4);
            });
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, EnvyUtility.EnvyGene(parent.pawn));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null && target.Pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Count() >= Props.innerMinInjuries ? "RZ_TendrilsInside".Translate().ToString() : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Shadow Hand ─────────────────────────

    public class CompProperties_ShadowHeart : CompProperties_AbilityEffect
    {
        public FloatRange damage = new FloatRange(6f, 9f);
        public int stunTicks = 240;
        public float strain = 0.15f;
        public CompProperties_ShadowHeart() => compClass = typeof(CompAbilityEffect_ShadowHeart);
    }

    /// <summary>An intangible hand passes through the chest and squeezes the heart.</summary>
    public class CompAbilityEffect_ShadowHeart : CompAbilityEffect
    {
        public new CompProperties_ShadowHeart Props => (CompProperties_ShadowHeart)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead || p == parent.pawn) return false;
            if (GreedUtility.Heart(p) == null)
            {
                if (throwMessages) Messages.Message("RZ_NoHeartToSqueeze".Translate(p.Named("PAWN")), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, caster = parent.pawn;
            float reach = EnvyFx.Heart(caster, v);
            if (v.Spawned && !FxManager.On) EnvyUtility.Smoke(v.DrawPos, v.Map, 3, 0.9f);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(reach + 0.15f), () =>
            {
                if (v.Dead) return;
                v.stances?.stunner?.StunFor(Props.stunTicks, caster, true, true, false);
                BodyPartRecord heart = GreedUtility.Heart(v);
                if (heart != null) v.TakeDamage(new DamageInfo(RZ_RBDDefOf.RZ_WitchsHand, Props.damage.RandomInRange, 999f, -1f, caster, heart));
            });
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, EnvyUtility.EnvyGene(parent.pawn));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Devouring Shadow ─────────────────────────

    public class CompProperties_DevouringShadow : CompProperties_AbilityEffect
    {
        public float radius = 4.9f;
        public FloatRange damage = new FloatRange(8f, 14f);
        public float massPerThing = 0.04f;
        public float strain = 0.25f;
        public CompProperties_DevouringShadow() => compClass = typeof(CompAbilityEffect_DevouringShadow);
    }

    /// <summary>
    /// Shadow floods an area and swallows everything loose in it: items, corpses, filth. Hostiles caught in it are
    /// crushed. The more it swallows, the heavier the bearer's own shadow grows (tougher, harder-hitting, fading over days).
    /// </summary>
    public class CompAbilityEffect_DevouringShadow : CompAbilityEffect
    {
        public new CompProperties_DevouringShadow Props => (CompProperties_DevouringShadow)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null) return;
            EnvyFx.Devour(caster, target.Cell.ToVector3Shifted(), Props.radius);
            int eaten = 0;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).ToList())
            {
                if (t.Destroyed) continue;
                if (t is Pawn p)
                {
                    if (p == caster || p.Dead || !p.HostileTo(caster)) continue;
                    p.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, 1f, -1f, caster));
                    if (!p.Dead && RZ_SlothDefOf.RZ_PressedFlat != null) p.health.AddHediff(RZ_SlothDefOf.RZ_PressedFlat);
                    if (!p.Dead) MiasmaUtility.Expose(p, 0.35f);   // the Witch's shadow is miasma, and it gets in
                }
                else if ((t.def.category == ThingCategory.Item || t.def.category == ThingCategory.Filth) && t.def.destroyable)
                {
                    if (t.def.category == ThingCategory.Item) eaten++;
                    t.Destroy(DestroyMode.Vanish);
                }
            }
            if (!FxManager.On)
                foreach (IntVec3 c in GenRadial.RadialCellsAround(target.Cell, Props.radius, true))
                    if (c.InBounds(map) && Rand.Chance(0.35f)) EnvyUtility.Smoke(c.ToVector3Shifted(), map, 1, 1.6f);
            if (eaten > 0)
            {
                Hediff h = caster.health.hediffSet.GetFirstHediffOfDef(RZ_EnvyDefOf.RZ_SwollenShadow) ?? caster.health.AddHediff(RZ_EnvyDefOf.RZ_SwollenShadow);
                h.Severity = Mathf.Min(1f, h.Severity + eaten * Props.massPerThing);
                Messages.Message("RZ_ShadowAte".Translate(caster.Named("PAWN"), eaten), caster, MessageTypeDefOf.NeutralEvent, false);
            }
            WitchFactorUtility.AddStrain(caster, Props.strain, EnvyUtility.EnvyGene(caster));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Shadow Veil ─────────────────────────

    /// <summary>A veil of shadow over the body: cuts and blows simply dissipate on it. Each one costs a little strain.</summary>
    public class Hediff_ShadowVeil : HediffWithComps
    {
        public bool TryAbsorb(DamageInfo dinfo)
        {
            DamageArmorCategoryDef cat = dinfo.Def?.armorCategory;
            if (cat == null || (cat != DamageArmorCategoryDefOf.Sharp && cat.defName != "Blunt")) return false;
            if (pawn.Spawned)
            {
                if (FxManager.On) EnvyFx.Catch(pawn, dinfo.Instigator is Thing t && t.Spawned ? t.DrawPos : pawn.DrawPos + Vector3.forward);
                else EnvyUtility.Smoke(pawn.DrawPos, pawn.Map, 2, 0.8f);
            }
            if (pawn.Spawned && Rand.Chance(0.4f))
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_Dissipated".Translate(), new Color(0.6f, 0.5f, 0.85f), 1.5f);
            WitchFactorUtility.AddStrain(pawn, 0.02f, EnvyUtility.EnvyGene(pawn));
            return true;
        }
    }

    // ───────────────────────── Watch Over ─────────────────────────

    public class CompProperties_WatchOver : CompProperties_AbilityEffect
    {
        public float strain = 0.05f;
        public CompProperties_WatchOver() => compClass = typeof(CompAbilityEffect_WatchOver);
    }

    /// <summary>Limited omniscience, turned on one person: whatever happens to them, the bearer knows, and answers.</summary>
    public class CompAbilityEffect_WatchOver : CompAbilityEffect
    {
        public new CompProperties_WatchOver Props => (CompProperties_WatchOver)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && target.Pawn.RaceProps.Humanlike && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            // Only one at a time: her gaze moves on.
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                Hediff_Watched old = p.health?.hediffSet?.GetFirstHediff<Hediff_Watched>();
                if (old != null && old.watcher == caster) p.health.RemoveHediff(old);
            }
            var w = (Hediff_Watched)HediffMaker.MakeHediff(RZ_EnvyDefOf.RZ_Watched, target.Pawn);
            w.watcher = caster;
            target.Pawn.health.AddHediff(w);
            if (target.Pawn.Spawned)
            {
                if (FxManager.On) EnvyFx.Watch(caster, target.Pawn);
                else EnvyUtility.Smoke(target.Pawn.DrawPos, target.Pawn.Map, 2, 0.7f);
            }
            WitchFactorUtility.AddStrain(caster, Props.strain, EnvyUtility.EnvyGene(caster));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class Hediff_Watched : HediffWithComps
    {
        public Pawn watcher;
        private bool warnedDowned;

        public override string LabelInBrackets => watcher?.LabelShort;

        public override bool ShouldRemove => base.ShouldRemove || watcher == null || watcher.Destroyed || EnvyUtility.EnvyGene(watcher) == null;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            // She knows the moment they fall.
            if (pawn.Downed && !warnedDowned)
            {
                warnedDowned = true;
                if (watcher != null && !watcher.Dead && PawnUtility.ShouldSendNotificationAbout(watcher))
                    Find.LetterStack.ReceiveLetter("RZ_WatchedDownedLabel".Translate(pawn.LabelShortCap),
                        "RZ_WatchedDowned".Translate(watcher.Named("WATCHER"), pawn.Named("PAWN")), LetterDefOf.NegativeEvent, pawn);
            }
            else if (!pawn.Downed) warnedDowned = false;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref watcher, "watcher");
            Scribe_Values.Look(ref warnedDowned, "warnedDowned");
        }
    }
}
