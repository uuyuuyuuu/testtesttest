using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_CompatDefOf
    {
        public static HediffDef RZ_FactorRejection;
        static RZ_CompatDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CompatDefOf));
    }

    /// <summary>
    /// Witch Factors choose who carries them. A factor that chose its bearer fits them (unless their nature is set
    /// against its sin); one that was taken, absorbed or forced in fits only a bearer whose nature already leans
    /// toward the sin. An incompatible Authority still works, but it demands compensation every time: more strain,
    /// a rejection that tears at the body and mind, and slowly it rewrites who the bearer is. Used long enough, it can
    /// become their own, and the bearer is left lacking something they once had.
    /// </summary>
    public static class Compatibility
    {
        /// <summary>Set by whoever is about to add a Witch Factor gene: true when the factor chose this bearer.</summary>
        public static bool? arrivingChosen;

        public static bool Incompatible(Gene_WitchFactor g) => RZMod.Settings.compatibility && g != null && !g.compatible;

        public static void Decide(Gene_WitchFactor g)
        {
            if (Scribe.mode != LoadSaveMode.Inactive) return;   // being loaded: keep what was saved
            bool chosen = arrivingChosen ?? false;
            arrivingChosen = null;
            g.attunement = 0f;
            if (!RZMod.Settings.compatibility || g.Ext == null || g.Ext.returnByDeath) { g.compatible = true; return; }
            float affinity = g.Ext.AffinityFor(g.pawn);
            g.compatible = !g.Ext.alwaysIncompatible && affinity >= (chosen ? 0f : RZMod.Settings.compatThreshold);
            // Witch Factors and Divine Protections don't mix: the factor erases the protection, or can't settle in.
            if (DivineProtections.ClashWithFactor(g)) g.compatible = false;
            if (!g.compatible && PawnUtility.ShouldSendNotificationAbout(g.pawn))
                Find.LetterStack.ReceiveLetter("RZ_FactorIncompatibleLabel".Translate(),
                    (g.Ext.odLagna ? "RZ_FactorIncompatibleOdLagna" : "RZ_FactorIncompatible").Translate(g.pawn.Named("PAWN"), g.Sin.label.Named("SIN"), g.Ext.authorityLabel.Named("AUTHORITY")),
                    LetterDefOf.NegativeEvent, g.pawn);
        }

        /// <summary>The Witch Factor whose gene grants this ability, if any.</summary>
        public static Gene_WitchFactor SourceOf(Pawn p, AbilityDef def) =>
            WitchFactorUtility.FactorsOf(p).FirstOrDefault(f => f.def.abilities != null && f.def.abilities.Contains(def));

        /// <summary>The compensation for using an Authority that isn't yours.</summary>
        public static void OnIncompatibleUse(Pawn p, Gene_WitchFactor g, float strainSpent)
        {
            if (p == null || p.Dead || p.health == null) return;
            float spent = strainSpent > 0f ? strainSpent : 0.05f;

            // 1. It costs more.
            float extra = spent * Mathf.Max(0f, RZMod.Settings.incompatStrainFactor - 1f);
            float mult = Mathf.Max(0.01f, p.GetStatValue(RZ_DefOf.RZ_AuthorityStrainGain) * RZMod.Settings.strainGainMultiplier);
            if (extra > 0f) WitchFactorUtility.AddStrain(p, extra / mult);

            // 2. The factor rejects them.
            Hediff rej = p.health.hediffSet.GetFirstHediffOfDef(RZ_CompatDefOf.RZ_FactorRejection);
            if (rej == null) { rej = HediffMaker.MakeHediff(RZ_CompatDefOf.RZ_FactorRejection, p); rej.Severity = 0.001f; p.health.AddHediff(rej); }
            float add = Mathf.Clamp(spent * 0.8f, 0.04f, 0.2f);
            if (rej.Severity + add >= 1f)
            {
                rej.Severity = 0.85f;
                WitchFactorUtility.WitchsGrip(p);
                if (p.Dead) return;
            }
            else rej.Severity += add;
            float sev = rej.Severity;

            // 3. It pushes back: crushing an organ from the inside, now and then a fit of madness, and
            //    once it has its hooks in, rewriting who they are.
            if (Rand.Chance(0.08f + 0.45f * sev)) Backlash(p, g);
            if (sev >= 0.5f && !g.Ext.alwaysIncompatible && Rand.Chance(0.06f)) AlterPersonality(p, g);
            if (sev >= 0.75f && !p.InMentalState && !p.Downed && Rand.Chance(0.12f))
                p.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, "RZ_FactorMadness".Translate(g.Sin.label), true);

            // 4. And every use is a step toward making it theirs (except Melancholy, which was only ever Hector's).
            if (!g.Ext.alwaysIncompatible) Attune(p, g);
        }

        private static void Backlash(Pawn p, Gene_WitchFactor g)
        {
            List<BodyPartRecord> organs = p.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside)
                .Where(b => b.def.defName != "Brain" && b.def != BodyPartDefOf.Heart && b.def.tags?.Contains(BodyPartTagDefOf.ConsciousnessSource) != true && b.def.hitPoints > 0).ToList();
            BodyPartRecord part = organs.Count > 0 ? organs.RandomElement() : null;
            p.TakeDamage(new DamageInfo(RZ_RBDDefOf.RZ_WitchsHand, Rand.Range(3f, 7f), 999f, -1f, null, part));
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Messages.Message("RZ_Backlash".Translate(p.Named("PAWN"), g.Sin.label.Named("SIN")), p, MessageTypeDefOf.NegativeHealthEvent);
        }

        /// <summary>Like Petelgeuse: the factor bends its bearer toward its sin, or wears away what stands against it.</summary>
        public static void AlterPersonality(Pawn p, Gene_WitchFactor g)
        {
            TraitSet traits = p.story?.traits;
            List<TraitAffinity> aff = g.Ext?.traitAffinities;
            if (traits == null || aff == null) return;
            foreach (TraitAffinity ta in aff.Where(a => a.weight > 0f).OrderByDescending(a => a.weight))
            {
                if (traits.HasTrait(ta.trait)) continue;
                if (traits.allTraits.Any(t => ta.trait.ConflictsWith(t) || t.def.ConflictsWith(ta.trait))) continue;
                int degree = ta.degree ?? (ta.trait.degreeDatas?.Count > 0 ? ta.trait.degreeDatas[0].degree : 0);
                var trait = new Trait(ta.trait, degree, true);
                traits.GainTrait(trait, true);
                Letter(p, "RZ_FactorAltersGain".Translate(p.Named("PAWN"), g.Sin.label.Named("SIN"), trait.LabelCap.Named("TRAIT")));
                return;
            }
            Trait opposed = OpposedTrait(p, g);
            if (opposed != null)
            {
                traits.RemoveTrait(opposed);
                Letter(p, "RZ_FactorAltersLose".Translate(p.Named("PAWN"), g.Sin.label.Named("SIN"), opposed.LabelCap.Named("TRAIT")));
            }
        }

        private static void Letter(Pawn p, string text)
        {
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_FactorAltersLabel".Translate(), text, LetterDefOf.NegativeEvent, p);
        }

        /// <summary>The trait of theirs that this factor likes least (most negative affinity), if any.</summary>
        private static Trait OpposedTrait(Pawn p, Gene_WitchFactor g)
        {
            Trait worst = null;
            float worstW = 0f;
            if (p.story?.traits == null || g.Ext?.traitAffinities == null) return null;
            foreach (TraitAffinity ta in g.Ext.traitAffinities.Where(a => a.weight < 0f))
            {
                Trait t = p.story.traits.GetTrait(ta.trait);
                if (t != null && t.sourceGene == null && (ta.degree == null || t.Degree == ta.degree) && ta.weight < worstW) { worst = t; worstW = ta.weight; }
            }
            return worst;
        }

        private static void Attune(Pawn p, Gene_WitchFactor g)
        {
            float affinity = g.Ext?.AffinityFor(p) ?? 0f;
            g.attunement += 0.025f * RZMod.Settings.attunementRate * Mathf.Clamp(1f + 0.25f * affinity, 0.3f, 2f);
            if (g.attunement >= 1f) BecomeCompatible(p, g);
        }

        /// <summary>The factor becomes theirs, and the one who becomes compatible is left lacking something they once had.</summary>
        public static void BecomeCompatible(Pawn p, Gene_WitchFactor g)
        {
            g.compatible = true;
            g.attunement = 1f;
            string lost = TakePrice(p, g);
            Hediff rej = p.health?.hediffSet?.GetFirstHediffOfDef(RZ_CompatDefOf.RZ_FactorRejection);
            if (rej != null) p.health.RemoveHediff(rej);
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_FactorAttunedLabel".Translate(),
                    "RZ_FactorAttuned".Translate(p.Named("PAWN"), g.Sin.label.Named("SIN"), lost.Named("LOST")), LetterDefOf.NeutralEvent, p);
        }

        private static string TakePrice(Pawn p, Gene_WitchFactor g)
        {
            TraitSet traits = p.story?.traits;
            if (traits != null)
            {
                // What stood in the way goes first; otherwise any part of who they were.
                Trait t = OpposedTrait(p, g);
                if (t == null)
                {
                    var keep = new HashSet<TraitDef>(g.Ext?.traitAffinities?.Where(a => a.weight > 0f).Select(a => a.trait) ?? Enumerable.Empty<TraitDef>());
                    t = traits.allTraits.Where(x => x.sourceGene == null && !keep.Contains(x.def)).RandomElementWithFallback();
                }
                if (t != null)
                {
                    traits.RemoveTrait(t);
                    return "RZ_LostTrait".Translate(t.LabelCap);
                }
            }
            SkillRecord s = p.skills?.skills?.Where(x => x.passion != Passion.None).OrderByDescending(x => (int)x.passion).FirstOrDefault();
            if (s != null)
            {
                s.passion = Passion.None;
                return "RZ_LostPassion".Translate(s.def.label);
            }
            return "RZ_LostNothing".Translate();
        }
    }

    /// <summary>Every Authority use goes through Ability.Activate: measure the strain it cost and charge the compensation.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityActivate
    {
        public static void Prefix(Ability __instance, out float __state)
        {
            __state = -1f;
            Pawn p = __instance?.pawn;
            if (p == null || __instance.def == null) return;
            if (Compatibility.Incompatible(Compatibility.SourceOf(p, __instance.def))) __state = WitchFactorUtility.GetStrain(p);
        }

        public static void Postfix(Ability __instance, bool __result, float __state)
        {
            if (__state < 0f || !__result) return;
            Pawn p = __instance.pawn;
            Gene_WitchFactor g = Compatibility.SourceOf(p, __instance.def);
            if (g == null) return;
            float spent = WitchFactorUtility.GetStrain(p) - __state;
            // Melancholy: compensation already paid to Od Lagna covers the use.
            if (g.Ext.odLagna)
            {
                int cost = MelancholyUtility.CostOf(__instance.def);
                if (g.odCharges >= cost) { g.odCharges -= cost; return; }
            }
            Pawn pawn = p;
            WitchFactorComponent.Instance?.Defer(() => Compatibility.OnIncompatibleUse(pawn, g, spent));
        }
    }
}
