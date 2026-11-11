using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // What makes a weapon more than its numbers.
    //  - Heavy: Rem's morningstar, Rom's club. Whoever isn't strong enough for it (an oni, a giant, a dragonkin, a
    //    master of the blade) is slowed by its weight; they carry it as if it were nothing.
    //  - Building-breaker: Rom's club crushes wood with ease, and anything else built hard enough.
    //  - Wears with use: Al's liuyedao. A plain blade that chips with every blow, faster in hands too strong for it
    //    (Cecilus's Blue Lightning broke one outright), and crumbles when it's spent. Al can always make another
    //    with earth magic.
    //  - Severs in the right hands: the fan Priscilla took from Lamia. A fan in anyone's hand; in a hand with the
    //    Vollachian imperial blood, it severs flesh.

    public class RZ_WeaponTraits : DefModExtension
    {
        public float heavyMoveSpeed;      // applied to anyone not strong enough (negative)
        public float buildingFactor = 1f; // damage to buildings, as a multiple of the blow
        public float woodFactor = 1f;     // ... to buildings made of wood
        public float wearPerHit;          // hit points lost per blow that lands
        public float bloodBonus;          // extra cutting damage in a hand with imperial (or royal) blood
    }

    public static class WeaponTraits
    {
        public static RZ_WeaponTraits Of(Pawn p) => p?.equipment?.Primary?.def.GetModExtension<RZ_WeaponTraits>();

        /// <summary>Strong enough that heavy weapons weigh nothing.</summary>
        public static bool Strong(Pawn p) =>
            Oni.Is(p) || Dragonkin.Is(p) || Demihumans.Has(p, RZ_DemiDefOf.RZ_Giant) || (p?.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 16;
    }

    /// <summary>A heavy weapon slows whoever isn't strong enough for it.</summary>
    public class StatPart_HeavyWeapon : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is Pawn p && WeaponTraits.Of(p) is RZ_WeaponTraits t && t.heavyMoveSpeed != 0f && !WeaponTraits.Strong(p))
                val += t.heavyMoveSpeed;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.Thing is Pawn p && WeaponTraits.Of(p) is RZ_WeaponTraits t && t.heavyMoveSpeed != 0f)
                return WeaponTraits.Strong(p)
                    ? "RZ_HeavyWeaponStrong".Translate(p.equipment.Primary.LabelCap).ToString()
                    : "RZ_HeavyWeapon".Translate(p.equipment.Primary.LabelCap) + ": " + t.heavyMoveSpeed.ToStringByStyle(ToStringStyle.FloatTwo, ToStringNumberSense.Offset);
            return null;
        }
    }

    [StaticConstructorOnStartup]
    public static class HeavyWeaponStat
    {
        static HeavyWeaponStat()
        {
            try
            {
                StatDef s = StatDefOf.MoveSpeed;
                s.parts ??= new List<StatPart>();
                if (!s.parts.Any(x => x is StatPart_HeavyWeapon)) s.parts.Add(new StatPart_HeavyWeapon { parentStat = s });
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] heavy weapons: " + e.Message); }
        }
    }

    /// <summary>After a melee blow lands: building damage, imperial blood, and wear.</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
    public static class Patch_WeaponTraitsOnHit
    {
        public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target, DamageWorker.DamageResult __result)
        {
            Pawn c = __instance.CasterPawn;
            ThingWithComps w = __instance.EquipmentSource;
            RZ_WeaponTraits t = w?.def.GetModExtension<RZ_WeaponTraits>();
            if (t == null || c == null || __result == null) return;
            float dealt = __result.totalDamageDealt;
            Thing hit = target.Thing;
            if (hit is Building b && !b.Destroyed && dealt > 0f)
            {
                float f = b.Stuff == ThingDefOf.WoodLog || b.def.costList?.Any(x => x.thingDef == ThingDefOf.WoodLog) == true ? t.woodFactor : t.buildingFactor;
                if (f > 1f) b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, dealt * (f - 1f), 0f, -1f, c, null, w.def));
            }
            if (hit is Pawn v && !v.Dead && t.bloodBonus > 0f && (Bloodlines.Imperial(c) || Bloodlines.Royal(c)))
                v.TakeDamage(new DamageInfo(DamageDefOf.Cut, t.bloodBonus, 0.3f, -1f, c, null, w.def));
            if (t.wearPerHit > 0f && !w.Destroyed)
            {
                float wear = t.wearPerHit * ((c.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 18 ? 3f : 1f);
                w.HitPoints -= Mathf.Max(1, Mathf.RoundToInt(wear));
                if (w.HitPoints <= 0)
                {
                    w.HitPoints = 1;
                    // After the swing, not during it: the attack still holds the weapon.
                    WitchFactorComponent.Instance?.Defer(() =>
                    {
                        if (w.Destroyed || c.equipment?.Primary != w) return;
                        if (c.Spawned) FleckMaker.ThrowDustPuff(c.DrawPos, c.Map, 1.2f);
                        if (PawnUtility.ShouldSendNotificationAbout(c))
                            Messages.Message("RZ_WeaponCrumbles".Translate(c.Named("PAWN"), w.LabelShort), c, MessageTypeDefOf.NegativeEvent, false);
                        c.equipment.DestroyEquipment(w);
                    });
                }
            }
        }
    }

    public class CompProperties_ConjureWeapon : CompProperties_AbilityEffect
    {
        public ThingDef thing;
        public CompProperties_ConjureWeapon() => compClass = typeof(CompAbilityEffect_ConjureWeapon);
    }

    /// <summary>A weapon drawn up out of the ground: into empty hands, or at the caster's feet.</summary>
    public class CompAbilityEffect_ConjureWeapon : CompAbilityEffect
    {
        public new CompProperties_ConjureWeapon Props => (CompProperties_ConjureWeapon)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            if (c?.Map == null || Props.thing == null) return;
            var w = (ThingWithComps)ThingMaker.MakeThing(Props.thing, GenStuff.DefaultStuffFor(Props.thing));
            w.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Colony);
            if (FxManager.On) FxManager.Add(c.Map, new FxBurst { at = c.DrawPos, col = new Color(0.75f, 0.55f, 0.3f), radius = 0.7f, sparks = 8 });
            if (c.equipment != null && c.equipment.Primary == null && c.WorkTagIsDisabled(WorkTags.Violent) == false) c.equipment.AddEquipment(w);
            else GenPlace.TryPlaceThing(w, c.Position, c.Map, ThingPlaceMode.Near);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => parent.pawn?.equipment != null && parent.pawn.equipment.Primary == null;
    }
}
