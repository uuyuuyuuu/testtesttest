using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Two bloodlines the realms still count.
    //  - Royal blood: kin of Lugunica's royal family, the line a plague all but ended. The Council would still rather crown
    //    one of them, so a candidate with it has the legitimacy everyone else has to earn. Not required, though.
    //  - Imperial blood: kin of the Vollachian imperial family. They can manifest the Yang Sword Vollachia, the sword that
    //    chooses the emperor: the first time, it judges them and either answers or burns them. The fewer people alive who
    //    could draw it, the brighter it burns for each of them; the Imperial Selection Ceremony exists to make that number one.

    [DefOf]
    public static class RZ_BloodDefOf
    {
        public static TraitDef RZ_T_RoyalBlood, RZ_T_ImperialBlood;
        public static HediffDef RZ_YangHeir, RZ_YangChosen, RZ_Emperor;
        public static AbilityDef RZ_ManifestYang;
        public static ThingDef RZ_YangSwordVollachia;
        static RZ_BloodDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_BloodDefOf));
    }

    public static class Bloodlines
    {
        public static bool On => RZMod.Settings.bloodlines;

        public static bool Royal(Pawn p) => p?.story?.traits?.HasTrait(RZ_BloodDefOf.RZ_T_RoyalBlood) == true;
        public static bool Imperial(Pawn p) => p?.story?.traits?.HasTrait(RZ_BloodDefOf.RZ_T_ImperialBlood) == true;
        public static bool Chosen(Pawn p) => p?.health?.hediffSet?.HasHediff(RZ_BloodDefOf.RZ_YangChosen) == true;

        // ───── how many could draw it ─────

        private static int count = 1, countAt = -999999;

        /// <summary>Everyone alive, anywhere in the world, with imperial blood. Recounted every in-game hour or so.</summary>
        public static int Manifesters
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                if (now - countAt > 2500 || now < countAt)
                {
                    countAt = now;
                    int n = 0;
                    try { foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_Alive) if (Imperial(p)) n++; }
                    catch { n = count; }
                    count = Mathf.Max(1, n);
                }
                return count;
            }
        }

        public static void Recount() => countAt = -999999;

        /// <summary>How much harder the Yang Sword hits for one of its blood: double and more for a sole heir, barely more among many.</summary>
        public static float Might => 1f + 1.2f / Manifesters;

        public static float YangMight(Pawn wielder) => On && Imperial(wielder) ? Might : 1f;

        public static string HeirLabel(int n) => n <= 1 ? "RZ_Heir_Sole".Translate().ToString() : "RZ_Heir_OneOf".Translate(n).ToString();

        // ───── who is born with it ─────

        /// <summary>Lugunican nobles are now and then kin of the royal line; Vollachian nobles and generals of the imperial one.</summary>
        public static void Roll(Pawn p, Nation n, string role)
        {
            if (!On || p?.story?.traits == null || p.DevelopmentalStage.Juvenile()) return;
            float royal = n == Nation.Lugunica ? role == "noble" ? 0.06f : role == "elite" ? 0.02f : 0f : 0f;
            float imperial = n == Nation.Vollachia ? role == "noble" ? 0.05f : role == "elite" ? 0.03f : 0f : 0f;
            if (Rand.Chance(royal))
            {
                SideStories.Trait(p, RZ_BloodDefOf.RZ_T_RoyalBlood);
                // The line's mark: golden hair, as every generation of the royal family has had.
                if (Rand.Chance(0.8f)) SideStories.Hair(p, new Color(0.95f, 0.82f, 0.38f));
            }
            else if (Rand.Chance(imperial)) { SideStories.Trait(p, RZ_BloodDefOf.RZ_T_ImperialBlood); Recount(); }
        }

        /// <summary>Keeps the heir's mark (and its button) on everyone with imperial blood, and off everyone without.</summary>
        public static void Sync(Pawn p)
        {
            if (p?.health?.hediffSet == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_BloodDefOf.RZ_YangHeir);
            bool should = On && Imperial(p);
            if (should && h == null) { p.health.AddHediff(RZ_BloodDefOf.RZ_YangHeir); Recount(); }
            else if (!should && h != null) p.health.RemoveHediff(h);
            // Farsale's blood: the Divine Dragon still answers it.
            AbilityDef speak = RZ_ExDefOf.RZ_SpeakToDragon;
            if (speak != null && p.abilities != null)
            {
                bool want = On && Royal(p) && p.IsColonist;
                bool has = p.abilities.GetAbility(speak, true) != null;
                if (want && !has) p.abilities.GainAbility(speak);
                else if (!want && has) p.abilities.RemoveAbility(speak);
            }
        }

        public static void OnKill(Pawn victim)
        {
            if (!Imperial(victim)) return;
            Recount();
            ImperialSelectionWorld.I?.Notify_HeirDied(victim);
        }

        // ───── the sword ─────

        /// <summary>Where the Yang Sword is right now, and who has it, if anyone.</summary>
        public static Thing FindYang(out Pawn holder)
        {
            holder = null;
            ThingDef d = RZ_BloodDefOf.RZ_YangSwordVollachia;
            if (d == null) return null;
            foreach (Map m in Find.Maps)
            {
                Thing t = m.listerThings.ThingsOfDef(d).FirstOrDefault();
                if (t != null) return t;
            }
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead)
            {
                if (p.equipment?.Primary?.def == d) { holder = p; return p.equipment.Primary; }
                Hediff_SwordSheath sh = p.health?.hediffSet?.hediffs.OfType<Hediff_SwordSheath>().FirstOrDefault(x => x.sword?.def == d);
                if (sh != null) { holder = p; return sh.sword; }
                Thing inv = p.inventory?.innerContainer?.FirstOrDefault(x => x.def == d);
                if (inv != null) { holder = p; return inv; }
            }
            return null;
        }

        public static float TrialChance(Pawn p)
        {
            if (p?.skills == null) return 0.3f;
            if (EnchantedSwords.WorthyOfYang(p)) return 0.9f;
            float social = p.skills.GetSkill(SkillDefOf.Social).Level, melee = p.skills.GetSkill(SkillDefOf.Melee).Level;
            float c = 0.3f + 0.022f * (social + melee);
            if (Royal(p)) c -= 0.1f;   // Lugunican blood in the veins: the sword notices
            return Mathf.Clamp(c, 0.25f, 0.85f);
        }

        /// <summary>The first manifestation: the sword weighs them. Returns whether it answered.</summary>
        public static bool Trial(Pawn p)
        {
            if (Rand.Chance(TrialChance(p)))
            {
                p.health.AddHediff(RZ_BloodDefOf.RZ_YangChosen);
                Find.LetterStack.ReceiveLetter("RZ_Yang_ChosenLabel".Translate(), "RZ_Yang_Chosen".Translate(p.Named("PAWN"), Manifesters), LetterDefOf.PositiveEvent, p);
                ImperialSelectionWorld.I?.Notify_Chosen(p);
                return true;
            }
            // It doesn't refuse politely.
            List<BodyPartRecord> arm = p.health.hediffSet.GetNotMissingParts()
                .Where(b => b.def.tags != null && (b.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore) || b.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment))).ToList();
            for (int i = 0; i < 2 && !p.Dead; i++) p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 9f, 1f, -1f, null, arm.RandomElementWithFallback()));
            if (p.Spawned) FleckMaker.ThrowFireGlow(p.DrawPos, p.Map, 1.5f);
            Find.LetterStack.ReceiveLetter("RZ_Yang_TrialFailLabel".Translate(), "RZ_Yang_TrialFail".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
            return false;
        }

        /// <summary>Pulls the Yang Sword out of the sky and into their hand, from wherever it is (or makes it, if it's lost).</summary>
        public static bool Manifest(Pawn p, bool quiet = false)
        {
            if (p?.equipment == null) return false;
            Thing s = FindYang(out Pawn holder);
            if (holder == p) return false;
            if (holder != null && !holder.Dead && Chosen(holder) && Imperial(holder))
            {
                // It answers its own blood. Two of them, and it answers the one already holding it.
                if (!quiet) Messages.Message("RZ_Yang_HeldByKin".Translate(p.Named("PAWN"), holder.Named("KIN")), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (s != null)
            {
                if (s.Spawned) s.DeSpawn();
                else if (holder != null && holder.equipment?.Primary == s) holder.equipment.Remove((ThingWithComps)s);
                else if (holder?.health?.hediffSet.hediffs.OfType<Hediff_SwordSheath>().FirstOrDefault(x => x.sword == s) is Hediff_SwordSheath sh)
                {
                    sh.sword = null;
                    holder.health.RemoveHediff(sh);
                }
                else s.holdingOwner?.Remove(s);
                if (holder != null && !holder.Dead && holder != p && !quiet)
                    Messages.Message("RZ_Yang_Taken".Translate(holder.Named("PAWN")), holder, MessageTypeDefOf.NeutralEvent, false);
            }
            else
            {
                s = ThingMaker.MakeThing(RZ_BloodDefOf.RZ_YangSwordVollachia);
                EnchantedSwordComponent.Instance?.made.Add(s.def.defName);
            }
            if (p.equipment.Primary != null) p.equipment.TryTransferEquipmentToContainer(p.equipment.Primary, p.inventory.innerContainer);
            p.equipment.AddEquipment((ThingWithComps)s);
            if (p.Spawned)
            {
                SpellFx.Burst(p.DrawPos, p.Map, new Color(1f, 0.55f, 0.25f), 10, 1.2f, 2.2f);
                Find.CameraDriver?.shaker?.DoShake(1.2f);
                if (!quiet) Messages.Message("RZ_Yang_Manifested".Translate(p.Named("PAWN"), HeirLabel(Manifesters), Might.ToStringPercent()), p, MessageTypeDefOf.PositiveEvent, false);
            }
            return true;
        }
    }

    /// <summary>On everyone with imperial blood: how many share it, which is how strong the sword (and they) are.</summary>
    public class Hediff_YangHeir : HediffWithComps
    {
        public override string LabelInBrackets => Bloodlines.HeirLabel(Bloodlines.Manifesters);

        public override string TipStringExtra =>
            base.TipStringExtra + "\n" + "RZ_Heir_Tip".Translate(Bloodlines.Manifesters, Bloodlines.Might.ToStringPercent());

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            Severity = 1f / Bloodlines.Manifesters;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(2500, delta)) Severity = 1f / Bloodlines.Manifesters;
        }
    }

    public class CompProperties_ManifestYang : CompProperties_AbilityEffect
    {
        public CompProperties_ManifestYang() => compClass = typeof(CompAbilityEffect_ManifestYang);
    }

    public class CompAbilityEffect_ManifestYang : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn p = parent.pawn;
            if (!Bloodlines.Chosen(p) && !Bloodlines.Trial(p)) return;
            Bloodlines.Manifest(p);
        }

        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (p.equipment?.Primary?.def == RZ_BloodDefOf.RZ_YangSwordVollachia || p.health.hediffSet.hediffs.OfType<Hediff_SwordSheath>().Any(h => h.sword?.def == RZ_BloodDefOf.RZ_YangSwordVollachia))
            {
                reason = "RZ_Yang_AlreadyHeld".Translate();
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    /// <summary>A Lugunican looks at someone of the old royal line and sees the kingdom that was.</summary>
    public class ThoughtWorker_RoyalBloodRespect : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!Bloodlines.On || !RZMod.Settings.nations || !p.RaceProps.Humanlike || !other.RaceProps.Humanlike) return false;
            return NationDefs.Of(p) == Nation.Lugunica && Bloodlines.Royal(other);
        }
    }

    /// <summary>A Vollachian looks at someone the Yang Sword chose and sees, possibly, their emperor.</summary>
    public class ThoughtWorker_ImperialBloodAwe : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!Bloodlines.On || !RZMod.Settings.nations || !p.RaceProps.Humanlike || !other.RaceProps.Humanlike) return false;
            return NationDefs.Of(p) == Nation.Vollachia && Bloodlines.Chosen(other);
        }
    }
}
