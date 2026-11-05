using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // More of the world's creatures:
    //  - Hungry Horse Kings: blind centaur-shaped witchbeasts from under the Augria Sand Dunes, six or seven metres long.
    //    Their back is always burning, and they throw the fire. They grow back anything that's lost (a burnt wound
    //    excepted: fire cauterises what it touches, their own fire included) and harden against whatever hurt them.
    //  - The Centipede Coffin: Daphne's iron maiden on crab legs. It can't think; it only goes where its rider wills it.
    //    The Witch of Gluttony rides inside so as not to waste energy moving; no mind in it for Pride to judge.
    //  - Earth dragons of the Diana species (Patrasche's): the first earth dragons, born with the Divine Protection of
    //    Wind Evasion. Proud, rare, feisty about being ridden, at home on any ground.

    [DefOf]
    public static class RZ_Beasts3DefOf
    {
        public static HediffDef RZ_InCoffin;
        public static HediffDef RZ_Hardened;
        static RZ_Beasts3DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Beasts3DefOf));
    }

    public static class Coffins
    {
        public static bool In(Pawn p) => RZ_Beasts3DefOf.RZ_InCoffin != null && p?.health?.hediffSet?.HasHediff(RZ_Beasts3DefOf.RZ_InCoffin) == true;
    }

    public class CompProperties_CentipedeCoffin : CompProperties_AbilityEffect
    {
        public CompProperties_CentipedeCoffin() => compClass = typeof(CompAbilityEffect_CentipedeCoffin);
    }

    /// <summary>Get into the Centipede Coffin, or out of it.</summary>
    public class CompAbilityEffect_CentipedeCoffin : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_Beasts3DefOf.RZ_InCoffin);
            if (h != null) p.health.RemoveHediff(h); else p.health.AddHediff(RZ_Beasts3DefOf.RZ_InCoffin);
            LustUtility.Refresh(p);
            if (p.Spawned && FxManager.On) FxManager.Add(p.Map, new FxBurst { at = p.DrawPos, col = new Color(0.55f, 0.3f, 0.75f), radius = 0.9f, sparks = 8, smoke = new Color(0.12f, 0.08f, 0.15f, 0.6f) });
        }
    }

    /// <summary>
    /// A Hungry Horse King's body: it mends itself and grows back what it loses (not what fire has cauterised), and
    /// every kind of harm it meets, it hardens against.
    /// </summary>
    public class CompHorseKing : ThingComp
    {
        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn p) || p.Dead || !p.Spawned || !p.IsHashIntervalTick(250, delta)) return;
            if (!p.health.hediffSet.hediffs.Any(h => h is Hediff_Injury || h is Hediff_MissingPart)) return;
            float heal = 6f;
            foreach (Hediff_Injury i in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !Burnt(i.def)).ToList())
            {
                if (heal <= 0f) break;
                float h = Mathf.Min(heal, i.Severity); i.Heal(h); heal -= h;
            }
            if (p.IsHashIntervalTick(1500, delta))
            {
                Hediff_MissingPart lost = p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                    .FirstOrDefault(m => !Burnt(m.lastInjury) && (m.Part.parent == null || !p.health.hediffSet.PartIsMissing(m.Part.parent)));
                if (lost != null)
                {
                    BodyPartRecord part = lost.Part;
                    WitchFactorComponent.Instance?.Defer(() => { if (!p.Dead) p.health.RestorePart(part); });
                    MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_GrewBack".Translate(part.Label), new Color(0.9f, 0.4f, 0.3f), 2f);
                }
            }
        }

        private static bool Burnt(HediffDef d) => d != null && d.defName.Contains("Burn");

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);
            if (!(parent is Pawn p) || p.Dead || totalDamageDealt <= 0f || RZ_Beasts3DefOf.RZ_Hardened == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_Beasts3DefOf.RZ_Hardened);
            Pawn me = p;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (me.Dead) return;
                Hediff hh = me.health.hediffSet.GetFirstHediffOfDef(RZ_Beasts3DefOf.RZ_Hardened) ?? me.health.AddHediff(RZ_Beasts3DefOf.RZ_Hardened);
                hh.Severity = Mathf.Min(1f, hh.Severity + 0.04f);
            });
        }
    }

    public class CompProperties_HorseKing : CompProperties
    {
        public CompProperties_HorseKing() => compClass = typeof(CompHorseKing);
    }
}

namespace ReZeroAuthorities
{
    // Snakes and swine of the Vollachian jungle and the forests:
    //  - Elgina: a ten-metre jungle snake, venom that kills a grown man, a tail that kills with a graze, and a pit
    //    organ that sees heat: nothing warm stays hidden from it.
    //  - Double-headed serpents (Abonsconda): arm-thick black snakes with red eyes and two heads. Both heads strike;
    //    cut one off and the other keeps biting. (Canon says little else.)
    //  - Rock pigs (Wagpigs): jet-black skin as hard as stone, a mouth big enough to swallow a giant, legs that
    //    flatten anything. The paler belly is soft: hit there and the armour doesn't count.
    [DefOf]
    public static class RZ_Beasts4DefOf
    {
        public static ThingDef RZ_Elgina;
        public static ThingDef RZ_RockPig;
        public static HediffDef RZ_ElginaVenom;
        static RZ_Beasts4DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Beasts4DefOf));
    }

    public static class Beasts4
    {
        /// <summary>Before the hit lands: a rock pig's soft belly.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (victim.def != RZ_Beasts4DefOf.RZ_RockPig || dinfo.Def == null || dinfo.Def.isExplosive || !Rand.Chance(0.25f)) return;
            dinfo.SetIgnoreArmor(true);
            if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_SoftBelly".Translate(), new Color(0.85f, 0.8f, 0.7f), 1.6f);
        }

        /// <summary>After it lands: an Elgina's bite leaves its venom.</summary>
        public static void OnHit(Pawn victim, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn b) || b.def != RZ_Beasts4DefOf.RZ_Elgina || victim.Dead || !victim.RaceProps.IsFlesh || dinfo.Def == null) return;
            if (dinfo.Def != DamageDefOf.Bite && dinfo.Def.defName != "ToxicBite") return;
            Pawn v = victim;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (v.Dead) return;
                Hediff h = v.health.hediffSet.GetFirstHediffOfDef(RZ_Beasts4DefOf.RZ_ElginaVenom);
                if (h == null) v.health.AddHediff(RZ_Beasts4DefOf.RZ_ElginaVenom);
                else h.Severity = Mathf.Min(1f, h.Severity + 0.2f);
            });
        }
    }

    /// <summary>A pit organ: it sees heat, so nothing warm stays hidden from it.</summary>
    public class CompPitOrgan : ThingComp
    {
        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (parent is Pawn p && p.Spawned && !p.Dead && !p.Downed && p.IsHashIntervalTick(300, delta)) Crusch.Unveil(p, 12.9f);
        }
    }

    public class CompProperties_PitOrgan : CompProperties
    {
        public CompProperties_PitOrgan() => compClass = typeof(CompPitOrgan);
    }
}
