using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Divine Protections: powers Od Lagna gives some people at birth. They're traits that never come from the normal
    // trait roll; a few percent of people are born with one (setting), weighted by rarity: the "useless" ones are
    // common, the unique ones exist once in the world. Holding two is almost unheard of.
    //
    // Rules from the story:
    //  - Authorities beat Divine Protections (evasion etc. never stops an Authority).
    //  - Witch Factors and Divine Protections don't mix: a factor entering a protected body may erase the protection.
    //  - Inside Od Lagna's blind spot (a Yin spell) protections stop working.
    //  - Using one is a burden: body-focused ones wear the body out, mind-focused ones bring headaches and nosebleeds.
    //    A sturdy body halves bodily strain; healing magic eases both.

    public enum DPBurden { None, Body, Mind }

    [DefOf]
    public static class RZ_DPDefOf
    {
        public static TraitDef RZ_DP_WindReading;
        public static TraitDef RZ_DP_ArrowEvasion;
        public static TraitDef RZ_DP_SwordSaint;
        public static TraitDef RZ_DP_Phoenix;
        public static TraitDef RZ_DP_DeathGod;
        public static TraitDef RZ_DP_DemonManipulation;
        public static TraitDef RZ_DP_Linguistics;
        public static TraitDef RZ_DP_EarthSpirit;
        public static TraitDef RZ_DP_WindEvasion;
        public static TraitDef RZ_DP_Durability;
        public static TraitDef RZ_DP_Telepathy;
        public static TraitDef RZ_DP_Water;
        public static TraitDef RZ_DP_GatheringSpirits;
        public static TraitDef RZ_DP_Trisection;
        public static TraitDef RZ_DP_Sun;
        public static TraitDef RZ_DP_Evaluation;
        public static TraitDef RZ_DP_FarSight;
        public static TraitDef RZ_DP_MindChanging;
        public static TraitDef RZ_DP_Mindspeak;
        public static TraitDef RZ_DP_EarthAttributes;
        public static TraitDef RZ_DP_Ambushing;
        public static TraitDef RZ_DP_Morale;
        public static TraitDef RZ_DP_Coercion;
        public static TraitDef RZ_DP_Usurpation;
        public static TraitDef RZ_DP_Adaptability;
        public static TraitDef RZ_DP_Isolation;
        public static TraitDef RZ_DP_Repetition;
        public static TraitDef RZ_DP_Indomitability;
        public static TraitDef RZ_DP_Reminiscence;
        public static HediffDef RZ_EarthSpiritBlessing;
        public static HediffDef RZ_DPTicker;
        public static HediffDef RZ_PhoenixSpent;
        public static HediffDef RZ_IndomitableSpent;
        public static HediffDef RZ_Indomitable;
        public static HediffDef RZ_DeathGodMark;
        public static HediffDef RZ_DemonControlled;
        public static HediffDef RZ_BlindSpot;
        public static HediffDef RZ_BurdenBody;
        public static HediffDef RZ_BurdenMind;
        public static HediffDef RZ_DP_SunActive;
        public static HediffDef RZ_DP_MoraleHigh;
        public static HediffDef RZ_DP_MoraleLow;
        public static HediffDef RZ_DP_IsolationActive;
        public static HediffDef RZ_DP_RepetitionFlow;
        public static HediffDef RZ_DP_Adapted;
        public static HediffDef RZ_DP_Concealed;
        public static ThoughtDef RZ_TelepathicCompany;
        public static ThoughtDef RZ_WordsFromAfar;
        public static AbilityDef RZ_DemonManipulation;
        static RZ_DPDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DPDefOf));
    }

    public class DivineProtectionExt : DefModExtension
    {
        public int tier;                 // 0 minor, 1 useful, 2 rare, 3 very useful, 4 unique
        public bool unique;
        public DPBurden burden;
        public List<AbilityDef> abilities;
        public bool ticks;               // needs the shared ticker hediff
        // older field, still accepted
        public float weight = -1f;
    }

    public static class DivineProtections
    {
        // Lore ratios are 1:100, 1:1,000 … 1:1,000,000; compressed so the rarer ones still turn up in a long game.
        private static readonly float[] TierWeight = { 27f, 9f, 3f, 1f, 0.3f };

        public static bool HasTrait(Pawn p, TraitDef t) => t != null && p?.story?.traits?.HasTrait(t) == true;

        /// <summary>Has the protection and it's working (not inside Od Lagna's blind spot).</summary>
        public static bool Has(Pawn p, TraitDef t) => HasTrait(p, t) && !InBlindSpot(p);

        public static bool InBlindSpot(Pawn p) => p?.health?.hediffSet != null &&
            (p.health.hediffSet.HasHediff(RZ_DPDefOf.RZ_BlindSpot) || p.health.hediffSet.HasHediff(RZ_MeteorDefOf.RZ_Collared));   // a subservience collar dulls them too

        public static IEnumerable<TraitDef> All => DefDatabase<TraitDef>.AllDefsListForReading.Where(t => t.HasModExtension<DivineProtectionExt>());

        public static IEnumerable<Trait> Held(Pawn p) =>
            p?.story?.traits == null ? Enumerable.Empty<Trait>() : p.story.traits.allTraits.Where(t => t.def.HasModExtension<DivineProtectionExt>());

        public static bool HasAny(Pawn p) => AnyDP(p);

        public static bool AnyoneHolds(TraitDef t) => PawnCache.WorldAlive.Any(p => HasTrait(p, t));

        private static HashSet<TraitDef> dpDefs;
        /// <summary>Holds any Divine Protection at all? A quick test so ordinary pawns skip every per-protection check.</summary>
        public static bool AnyDP(Pawn p)
        {
            List<Trait> tr = p?.story?.traits?.allTraits;
            if (tr == null || tr.Count == 0) return false;
            dpDefs ??= new HashSet<TraitDef>(All);
            for (int i = 0; i < tr.Count; i++) if (dpDefs.Contains(tr[i].def)) return true;
            return false;
        }

        private static float Weight(TraitDef t)
        {
            DivineProtectionExt e = t.GetModExtension<DivineProtectionExt>();
            return TierWeight[Mathf.Clamp(e.tier, 0, 4)];
        }

        public static TraitDef Pick(Pawn p) =>
            All.Where(t => !HasTrait(p, t) && !(t.GetModExtension<DivineProtectionExt>().unique && AnyoneHolds(t))).RandomElementByWeightWithFallback(Weight);

        public static void Roll(Pawn p)
        {
            if (!RZMod.Settings.mana || p?.story?.traits == null || !ManaUtility.Eligible(p) || HasAny(p)) return;
            if (!Rand.Chance(RZMod.Settings.dpChance)) return;
            TraitDef pick = Pick(p);
            if (pick == null) return;
            Give(p, pick);
            // Holding more than one is "strange": it has only happened twice in history.
            if (Rand.Chance(0.01f)) { TraitDef second = Pick(p); if (second != null) Give(p, second); }
        }

        public static void Give(Pawn p, TraitDef t)
        {
            if (HasTrait(p, t)) return;
            p.story.traits.GainTrait(new Trait(t, 0, true), true);
            EnsureExtras(p);
            // The world dotes on its Sword Saint: Reinhard holds more protections than anyone alive.
            // There is only ever one Sword Saint: when it passes on, whoever held it before loses it (as Theresia did).
            if (t == RZ_DPDefOf.RZ_DP_SwordSaint && RZMod.Settings.saintInherits)
                foreach (Pawn old in PawnCache.WorldAlive.Where(x => x != p && HasTrait(x, t)).ToList())
                {
                    Remove(old, old.story.traits.GetTrait(t));
                    Find.LetterStack.ReceiveLetter("RZ_SaintTakenLabel".Translate(), "RZ_SaintTaken".Translate(old.Named("OLD"), p.Named("NEW")), LetterDefOf.NeutralEvent, p);
                }
            if (t == RZ_DPDefOf.RZ_DP_SwordSaint)
                for (int i = 0; i < 3; i++)
                {
                    TraitDef extra = All.Where(x => !HasTrait(p, x) && !x.GetModExtension<DivineProtectionExt>().unique).RandomElementWithFallback();
                    if (extra != null) Give(p, extra);
                }
            // Water: a gift for healing magic. A caster's Gate takes on the water element.
            if (t == RZ_DPDefOf.RZ_DP_Water)
            {
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g != null && !g.elements.Contains(ManaElement.Water)) { g.elements.Add(ManaElement.Water); g.RefreshSpells(false); }
            }
            // Sorcery: compatible with every element there is.
            if (t == RZ_RoswaalDefOf.RZ_DP_Sorcery && RZMod.Settings.mana && ManaUtility.Eligible(p))
            {
                if (ManaUtility.GateOf(p) == null) ManaUtility.MakeCaster(p, 3);
                Hediff_Gate sg = ManaUtility.GateOf(p);
                if (sg != null) { foreach (ManaElement e in MagicArts.Six) if (!sg.elements.Contains(e)) sg.elements.Add(e); sg.RefreshSpells(false); }
            }
            // Wind Reading goes with wind magic: Crusch reads the wind and cuts with it.
            if (t == RZ_DPDefOf.RZ_DP_WindReading && RZMod.Settings.mana && ManaUtility.Eligible(p))
            {
                if (ManaUtility.GateOf(p) == null) ManaUtility.MakeCaster(p, 2);
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g != null && !g.elements.Contains(ManaElement.Wind)) g.elements.Add(ManaElement.Wind);
                g?.RefreshSpells(false);
            }
            // Trisection is shared by siblings.
            if (t == RZ_DPDefOf.RZ_DP_Trisection && p.relations != null)
                foreach (Pawn sib in p.relations.FamilyByBlood.Where(s => s.RaceProps.Humanlike && !s.Dead && s.story?.traits != null && !HasTrait(s, t)).ToList())
                    if (p.relations.DirectRelationExists(PawnRelationDefOf.Sibling, sib) || sib.GetRelations(p).Contains(PawnRelationDefOf.Sibling))
                        Give(sib, t);
        }

        public static void Remove(Pawn p, Trait t)
        {
            p.story.traits.RemoveTrait(t);
            List<AbilityDef> abs = t.def.GetModExtension<DivineProtectionExt>()?.abilities;
            if (abs != null && p.abilities != null) foreach (AbilityDef a in abs) if (p.abilities.GetAbility(a, true) != null) p.abilities.RemoveAbility(a);
        }

        /// <summary>Abilities and the ticker that some protections need alongside their trait.</summary>
        public static void EnsureExtras(Pawn p)
        {
            if (p?.health == null) return;
            if (HasTrait(p, RZ_DPDefOf.RZ_DP_EarthSpirit) && !p.health.hediffSet.HasHediff(RZ_DPDefOf.RZ_EarthSpiritBlessing))
                p.health.AddHediff(RZ_DPDefOf.RZ_EarthSpiritBlessing);
            bool ticks = false;
            foreach (Trait t in Held(p))
            {
                DivineProtectionExt e = t.def.GetModExtension<DivineProtectionExt>();
                ticks |= e.ticks;
                if (e.abilities != null && p.abilities != null)
                    foreach (AbilityDef a in e.abilities) if (p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
            }
            if (ticks && !p.health.hediffSet.HasHediff(RZ_DPDefOf.RZ_DPTicker)) p.health.AddHediff(RZ_DPDefOf.RZ_DPTicker);
        }

        /// <summary>Is someone who can't be hidden from (Wind Reading, Far-Sight) close enough to this spot?</summary>
        public static bool WindReaderNear(Map map, IntVec3 c, float range) =>
            map != null && map.mapPawns.AllPawnsSpawned.Any(p => !p.Dead && (Has(p, RZ_DPDefOf.RZ_DP_WindReading) || Has(p, RZ_DPDefOf.RZ_DP_FarSight)) && p.Position.InHorDistOf(c, range));

        // ── Burdens ──

        public static void Burden(Pawn p, float amount, DPBurden kind)
        {
            if (p?.health == null || amount <= 0f || kind == DPBurden.None) return;
            if (kind == DPBurden.Body && (p.BodySize > 1.2f || p.story?.traits?.HasTrait(TraitDef.Named("Tough")) == true)) amount *= 0.5f;
            // A demi-human's body (Garfiel's) barely feels the backlash.
            if (kind == DPBurden.Body && Demihumans.ToughBody(p)) amount *= 0.25f;
            HediffDef def = kind == DPBurden.Body ? RZ_DPDefOf.RZ_BurdenBody : RZ_DPDefOf.RZ_BurdenMind;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def) ?? p.health.AddHediff(def);
            h.Severity = Mathf.Min(1f, h.Severity + amount);
        }

        public static void EaseBurden(Pawn p, float amount)
        {
            foreach (HediffDef d in new[] { RZ_DPDefOf.RZ_BurdenBody, RZ_DPDefOf.RZ_BurdenMind })
            {
                Hediff h = p?.health?.hediffSet?.GetFirstHediffOfDef(d);
                if (h != null) h.Severity -= amount;
            }
        }

        public static void BurdenFor(Pawn p, TraitDef t, float amount) => Burden(p, amount, t.GetModExtension<DivineProtectionExt>()?.burden ?? DPBurden.None);

        // ── Damage (from the shared PreApplyDamage patch). Returns true when the hit is cancelled. ──

        [System.ThreadStatic] private static bool splitting;

        public static bool OnDamage(Pawn victim, ref DamageInfo dinfo)
        {
            Pawn attacker = dinfo.Instigator as Pawn;
            DamageDef d = dinfo.Def;
            if (d == null) return false;
            // Nobody involved holds a protection (the usual case): nothing below can apply.
            if (!AnyDP(victim) && (attacker == null || (!AnyDP(attacker) && !attacker.health.hediffSet.HasHediff(RZ_DPDefOf.RZ_DP_Concealed)))) return false;
            // An Authority's power isn't something a Divine Protection can stop.
            bool authority = d.defName.StartsWith("RZ_") && !d.HasModExtension<MagicDamage>();
            bool ranged = d.isRanged && !d.isExplosive;
            if (DPMore.OnDamage(victim, ref dinfo, attacker, authority)) return true;

            if (!authority && ranged && attacker != victim)
            {
                float chance = Has(victim, RZ_DPDefOf.RZ_DP_ArrowEvasion) ? 0.75f : Has(victim, RZ_DPDefOf.RZ_DP_WindEvasion) ? 0.2f : 0f;
                // Arrow Evasion fails point-blank, and Arrow Striking and Arrow Evasion cancel each other out.
                if (attacker != null && (attacker.Position.InHorDistOf(victim.Position, 2f) || Has(attacker, RZ_DP2DefOf.RZ_DP_ArrowStriking))) chance = 0f;
                if (chance > 0f && Rand.Chance(chance))
                {
                    if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Evaded".Translate(), new Color(0.85f, 0.8f, 0.5f), 1.6f);
                    return true;
                }
            }

            // Adaptability: the same kind of harm, again and again, gets through less each time.
            if (!authority && Has(victim, RZ_DPDefOf.RZ_DP_Adaptability))
            {
                var ad = (Hediff_Adapted)(victim.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DP_Adapted) ?? victim.health.AddHediff(RZ_DPDefOf.RZ_DP_Adapted));
                dinfo.SetAmount(dinfo.Amount * ad.Adapt(d));
            }

            // Trisection: siblings who share it take a third each.
            if (!splitting && Has(victim, RZ_DPDefOf.RZ_DP_Trisection) && victim.Spawned && dinfo.Amount > 4f)
            {
                List<Pawn> share = victim.Map.mapPawns.AllPawnsSpawned
                    .Where(s => s != victim && !s.Dead && !s.Downed && Has(s, RZ_DPDefOf.RZ_DP_Trisection) && victim.relations?.FamilyByBlood.Contains(s) == true).Take(2).ToList();
                if (share.Count > 0)
                {
                    float part = dinfo.Amount / (share.Count + 1);
                    dinfo.SetAmount(part);
                    splitting = true;
                    try
                    {
                        foreach (Pawn s in share)
                        {
                            s.TakeDamage(new DamageInfo(DamageDefOf.Blunt, part, 0f, -1f, null));
                            BurdenFor(s, RZ_DPDefOf.RZ_DP_Trisection, 0.05f);
                        }
                    }
                    finally { splitting = false; }
                }
            }

            if (attacker == null || attacker == victim) return false;
            bool melee = !d.isRanged && !d.isExplosive;

            // Ambushing: the first blow from concealment lands twice as hard.
            if (melee && attacker.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DP_Concealed) is Hediff hidden)
            {
                if (!Has(victim, RZ_DP2DefOf.RZ_DP_Initiative)) dinfo.SetAmount(dinfo.Amount * 2f);   // Initiative is never taken by surprise
                attacker.health.RemoveHediff(hidden);
            }
            // Repetition: each swing in a fight is more refined than the last.
            if (melee && Has(attacker, RZ_DPDefOf.RZ_DP_Repetition))
            {
                Hediff r = attacker.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DP_RepetitionFlow) ?? attacker.health.AddHediff(RZ_DPDefOf.RZ_DP_RepetitionFlow);
                r.Severity = Mathf.Min(1f, r.Severity + 0.06f);
                BurdenFor(attacker, RZ_DPDefOf.RZ_DP_Repetition, 0.01f);
            }

            // Demon Manipulation: witchbeasts won't go through with it (the Great ones barely notice).
            if (Witchbeasts.IsBeast(attacker) && Has(victim, RZ_DPDefOf.RZ_DP_DemonManipulation))
            {
                if (attacker.kindDef == RZ_BeastDefOf.RZ_BlackSerpent) { attacker.stances?.stunner?.StunFor(60, victim, false, true, false); return false; }
                if (attacker.kindDef == RZ_BeastDefOf.RZ_WhiteWhale || attacker.kindDef == RZ_BeastDefOf.RZ_WhiteWhaleClone || attacker.kindDef == RZ_BeastDefOf.RZ_GreatRabbit) return false;
                attacker.MentalState?.RecoverFromState();
                return true;
            }
            // Linguistics: a maddened animal can be talked down.
            if (attacker.RaceProps.Animal && !Witchbeasts.IsBeast(attacker) && attacker.InAggroMentalState && Has(victim, RZ_DPDefOf.RZ_DP_Linguistics) && Rand.Chance(0.3f))
            {
                attacker.MentalState?.RecoverFromState();
                BurdenFor(victim, RZ_DPDefOf.RZ_DP_Linguistics, 0.05f);
                if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_TalkedDown".Translate(), new Color(0.7f, 0.9f, 0.7f), 1.8f);
                return true;
            }
            // Death God: wounds from their blades won't close.
            if (melee && d.armorCategory == DamageArmorCategoryDefOf.Sharp && Has(attacker, RZ_DPDefOf.RZ_DP_DeathGod) && victim.RaceProps.IsFlesh)
            {
                Pawn v = victim;
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    if (v.Dead) return;
                    Hediff m = v.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DeathGodMark);
                    if (m != null) v.health.RemoveHediff(m);
                    v.health.AddHediff(RZ_DPDefOf.RZ_DeathGodMark);
                });
            }
            return false;
        }

        // ── Death ──

        /// <summary>The Sword Saint's protection leaves the dead and finds a new holder: blood family first.</summary>
        public static void OnDeath(Pawn dead)
        {
            if (!HasTrait(dead, RZ_DPDefOf.RZ_DP_SwordSaint) || RevivalComponent.Instance?.IsPending(dead) == true) return;
            Remove(dead, dead.story.traits.GetTrait(RZ_DPDefOf.RZ_DP_SwordSaint));
            Pawn heir = dead.relations?.FamilyByBlood.Where(p => !p.Dead && p.RaceProps.Humanlike && p.story?.traits != null && !HasAny(p)).RandomElementWithFallback()
                        ?? PawnsFinder.AllMapsWorldAndTemporary_Alive.Where(p => p.RaceProps.Humanlike && p.story?.traits != null && !HasAny(p) && p.ageTracker.AgeBiologicalYears < 30).RandomElementWithFallback();
            if (heir == null) return;
            Give(heir, RZ_DPDefOf.RZ_DP_SwordSaint);
            if (heir.Faction == Faction.OfPlayerSilentFail || dead.Faction == Faction.OfPlayerSilentFail)
                Find.LetterStack.ReceiveLetter("RZ_SwordSaintPassedLabel".Translate(), "RZ_SwordSaintPassed".Translate(dead.Named("DEAD"), heir.Named("HEIR")),
                    LetterDefOf.NeutralEvent, heir.Spawned ? new LookTargets(heir) : LookTargets.Invalid);
        }

        /// <summary>A Witch Factor entering a protected body: either it devours the protection, or it can't settle in.</summary>
        public static bool ClashWithFactor(Gene_WitchFactor g)
        {
            Trait dp = Held(g.pawn).RandomElementWithFallback();
            if (dp == null) return false;
            if (Rand.Chance(0.5f))
            {
                Remove(g.pawn, dp);
                if (PawnUtility.ShouldSendNotificationAbout(g.pawn))
                    Find.LetterStack.ReceiveLetter("RZ_DPDevouredLabel".Translate(), "RZ_DPDevoured".Translate(g.pawn.Named("PAWN"), g.Sin.label.Named("SIN"), dp.LabelCap.Named("DP")),
                        LetterDefOf.NegativeEvent, g.pawn);
                return false;
            }
            return true;   // the factor stays, but it can't make itself at home: incompatible
        }
    }

    // ───────────────────────── Ticking protections ─────────────────────────

    /// <summary>One hidden hediff runs every protection that acts over time.</summary>
    public class Hediff_DPTicker : HediffWithComps
    {
        public override bool Visible => false;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || pawn.Dead) return;
            if (!DivineProtections.HasAny(pawn)) { pawn.health.RemoveHediff(this); return; }
            Map map = pawn.MapHeld;

            // Sun: half again as capable under the open sky by day.
            Toggle(RZ_DPDefOf.RZ_DP_SunActive, DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_Sun) && pawn.Spawned
                   && !pawn.Position.Roofed(map) && map.skyManager.CurSkyGlow > 0.6f, RZ_DPDefOf.RZ_DP_Sun, 0.004f);

            // Morale: stronger when spirits are high, weaker when low.
            if (DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_Morale) && pawn.needs?.mood != null)
            {
                float mood = pawn.needs.mood.CurLevel;
                Toggle(RZ_DPDefOf.RZ_DP_MoraleHigh, mood >= 0.65f, null, 0f);
                Toggle(RZ_DPDefOf.RZ_DP_MoraleLow, mood <= 0.3f, null, 0f);
            }

            // Isolation: fighting alone, they only get stronger.
            if (DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_Isolation) && pawn.Spawned)
            {
                bool hostileNear = GenRadial.RadialDistinctThingsAround(pawn.Position, map, 20f, true).OfType<Pawn>().Any(p => !p.Dead && !p.Downed && p.HostileTo(pawn));
                bool allyNear = GenRadial.RadialDistinctThingsAround(pawn.Position, map, 10f, true).OfType<Pawn>().Any(p => p != pawn && !p.Dead && p.RaceProps.Humanlike && !p.HostileTo(pawn) && p.Faction == pawn.Faction);
                Hediff iso = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DP_IsolationActive);
                if (hostileNear && !allyNear)
                {
                    iso ??= pawn.health.AddHediff(RZ_DPDefOf.RZ_DP_IsolationActive);
                    iso.Severity = Mathf.Min(1f, iso.Severity + 0.05f);
                    DivineProtections.BurdenFor(pawn, RZ_DPDefOf.RZ_DP_Isolation, 0.006f);
                }
                else if (iso != null) pawn.health.RemoveHediff(iso);
            }

            DPMore.Tick(pawn, pawn.IsHashIntervalTick(2500, delta));
            if (!pawn.IsHashIntervalTick(2500, delta)) return;

            // Durability: worn things hold together far better, as long as there's mana behind them.
            if (DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_Durability) && pawn.apparel != null)
            {
                Hediff_Gate g = ManaUtility.GateOf(pawn);
                if (g == null || g.Mana > 0.05f)
                    foreach (Apparel a in pawn.apparel.WornApparel)
                        if (a.def.useHitPoints && a.HitPoints < a.MaxHitPoints) a.HitPoints = Mathf.Min(a.MaxHitPoints, a.HitPoints + Mathf.CeilToInt(a.MaxHitPoints * 0.02f));
            }

            // Telepathy: friends hear their thoughts, and feel less alone.
            if (DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_Telepathy) && pawn.Spawned)
            {
                int n = 0;
                foreach (Pawn f in map.mapPawns.FreeColonistsSpawned)
                {
                    if (f == pawn || f.needs?.mood == null || f.relations == null || f.relations.OpinionOf(pawn) < 20) continue;
                    f.needs.mood.thoughts.memories.TryGainMemory(RZ_DPDefOf.RZ_TelepathicCompany, pawn);
                    n++;
                }
                if (n > 0) DivineProtections.BurdenFor(pawn, RZ_DPDefOf.RZ_DP_Telepathy, 0.02f * n);
            }
        }

        private void Toggle(HediffDef def, bool on, TraitDef burdenFrom, float burden)
        {
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (on && h == null) pawn.health.AddHediff(def);
            else if (!on && h != null) pawn.health.RemoveHediff(h);
            if (on && burdenFrom != null) DivineProtections.BurdenFor(pawn, burdenFrom, burden);
        }
    }

    /// <summary>Garfiel's protection: standing on natural ground, the earth knits the body back together.</summary>
    public class Hediff_EarthSpirit : HediffWithComps
    {
        public override bool Visible => false;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || !pawn.Spawned) return;
            if (!DivineProtections.HasTrait(pawn, RZ_DPDefOf.RZ_DP_EarthSpirit)) { pawn.health.RemoveHediff(this); return; }
            if (!DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_EarthSpirit)) return;
            TerrainDef terrain = pawn.Position.GetTerrain(pawn.Map);
            if (terrain == null || !terrain.natural) return;
            float left = 1.2f, healed = 0f;
            foreach (Hediff_Injury inj in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).ToList())
            {
                if (left <= 0f) break;
                float amt = Mathf.Min(left, inj.Severity);
                inj.Heal(amt);
                left -= amt;
                healed += amt;
            }
            if (healed > 0f) DivineProtections.BurdenFor(pawn, RZ_DPDefOf.RZ_DP_EarthSpirit, 0.004f * healed);
        }
    }

    /// <summary>Adaptability's memory of what has been hurting them.</summary>
    public class Hediff_Adapted : HediffWithComps
    {
        private DamageDef last;
        private int streak;

        public override bool Visible => streak > 1;
        public override string LabelInBrackets => last?.label;

        public float Adapt(DamageDef d)
        {
            if (d == last) streak = Mathf.Min(streak + 1, 6);
            else { last = d; streak = 1; }
            ageTicks = 0;
            return 1f - 0.08f * (streak - 1);   // down to 60% after a few hits of the same kind
        }

        public override bool ShouldRemove => base.ShouldRemove || ageTicks > 5000;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref last, "last");
            Scribe_Values.Look(ref streak, "streak");
        }
    }

    // ───────────────────────── Active protections ─────────────────────────

    /// <summary>Base for protection abilities: shows the burden it brings and checks the blind spot.</summary>
    public abstract class CompAbilityEffect_DP : CompAbilityEffect
    {
        public CompProperties_DP DProps => (CompProperties_DP)props;

        public override bool GizmoDisabled(out string reason)
        {
            if (DivineProtections.InBlindSpot(parent.pawn)) { reason = "RZ_InBlindSpot".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (DProps.burden > 0f) DivineProtections.Burden(parent.pawn, DProps.burden, DProps.burdenKind);
        }

        public override string ExtraTooltipPart() => DProps.burden > 0f ? "RZ_DPBurdenCost".Translate(("RZ_Burden_" + DProps.burdenKind).Translate()) : null;
    }

    public class CompProperties_DP : CompProperties_AbilityEffect
    {
        public float burden;
        public DPBurden burdenKind = DPBurden.Mind;
        public float radius = 10f;
    }

    /// <summary>Far-Sight: look anywhere on the map, as if standing there.</summary>
    public class CompAbilityEffect_FarSight : CompAbilityEffect_DP
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Map map = parent.pawn.Map;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(target.Cell, DProps.radius, true))
                if (c.InBounds(map)) map.fogGrid.Unfog(c);
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, DProps.radius, true).OfType<Pawn>().ToList())
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DP_Concealed) ?? p.health.hediffSet.GetFirstHediffOfDef(RZ_LesserBeastDefOf.RZ_ShadowLion);
                if (h != null) p.health.RemoveHediff(h);
            }
        }
    }

    /// <summary>Mind-Changing: a captive decides to join, an enemy loses the will to fight, a breakdown simply ends.</summary>
    public class CompAbilityEffect_MindChange : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && target.Pawn.RaceProps.Humanlike && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn p = target.Pawn, c = parent.pawn;
            if (p.InMentalState && !p.HostileTo(c)) p.MentalState.RecoverFromState();
            else if (p.IsPrisonerOfColony) InteractionWorker_RecruitAttempt.DoRecruit(c, p, true);
            else if (p.HostileTo(c)) p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.PanicFlee, "RZ_MindChanged".Translate(), true);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_MindChanged".Translate(), new Color(0.9f, 0.8f, 0.5f), 2f);
        }
    }

    /// <summary>Mindspeak: once a day, words that reach someone however far away they are.</summary>
    public class CompAbilityEffect_Mindspeak : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn?.needs?.mood != null && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            target.Pawn.needs.mood.thoughts.memories.TryGainMemory(RZ_DPDefOf.RZ_WordsFromAfar, parent.pawn);
        }
    }

    /// <summary>Earth Attributes: imbue a wall (or any building) so it takes half damage.</summary>
    public class CompAbilityEffect_ImbueWall : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Thing is Building b && b.def.useHitPoints && b.Faction == parent.pawn.Faction && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            var b = (Building)target.Thing;
            ImbuedWalls.Of(b.Map)?.Add(b);
            b.HitPoints = b.MaxHitPoints;
            FleckMaker.ThrowDustPuffThick(b.DrawPos, b.Map, 1.5f, new Color(0.6f, 0.5f, 0.35f));
        }
    }

    /// <summary>Ambushing: vanish from sight. Wind Reading and Far-Sight nearby see through it.</summary>
    public class CompAbilityEffect_Conceal : CompAbilityEffect_DP
    {
        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (p.Spawned && p.Map.mapPawns.AllPawnsSpawned.Any(o => o.HostileTo(p) && !o.Dead && (DivineProtections.Has(o, RZ_DPDefOf.RZ_DP_WindReading) || DivineProtections.Has(o, RZ_DPDefOf.RZ_DP_FarSight)) && o.Position.InHorDistOf(p.Position, 15f)))
            { reason = "RZ_ConcealCancelled".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Hediff old = parent.pawn.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_DP_Concealed);
            if (old != null) parent.pawn.health.RemoveHediff(old);
            parent.pawn.health.AddHediff(RZ_DPDefOf.RZ_DP_Concealed);
        }
    }

    /// <summary>Coercion: a spoken command they can't refuse. They drop their weapon and stand still.</summary>
    public class CompAbilityEffect_Coerce : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn.RaceProps.Humanlike && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn p = target.Pawn;
            if (p.equipment?.Primary != null && p.Spawned) p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position, false);
            p.stances?.stunner?.StunFor(300, parent.pawn, true, true, false);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Coerced".Translate(), new Color(0.9f, 0.7f, 0.5f), 2f);
        }
    }

    /// <summary>Usurpation: tear a Divine Protection out of someone helpless and take it.</summary>
    public class CompAbilityEffect_Usurp : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead || p == parent.pawn || !(p.Downed || p.IsPrisonerOfColony) || !DivineProtections.Held(p).Any(t => !DivineProtections.HasTrait(parent.pawn, t.def)))
            {
                if (throwMessages) Messages.Message("RZ_UsurpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn p = target.Pawn;
            Trait t = DivineProtections.Held(p).Where(x => !DivineProtections.HasTrait(parent.pawn, x.def)).RandomElementWithFallback();
            if (t == null) return;
            DivineProtections.Remove(p, t);
            DivineProtections.Give(parent.pawn, t.def);
            Messages.Message("RZ_Usurped".Translate(parent.pawn.Named("PAWN"), t.LabelCap, p.Named("VICTIM")), parent.pawn, MessageTypeDefOf.NeutralEvent);
        }
    }

    /// <summary>Reminiscence: read the memories held in an object. Each thing tells its story once; it turns into research.</summary>
    public class CompAbilityEffect_Reminisce : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Thing t = target.Thing;
            if (t == null || t is Pawn || DPComponent.Instance?.read.Contains(t.thingIDNumber) == true)
            {
                if (throwMessages) Messages.Message("RZ_ReminisceNothing".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Thing t = target.Thing;
            DPComponent.Instance?.read.Add(t.thingIDNumber);
            float points = Mathf.Clamp(t.MarketValue * t.stackCount * 0.03f, 20f, 400f);
            ResearchProjectDef proj = Find.ResearchManager.GetProject();
            if (proj != null) Find.ResearchManager.AddProgress(proj, points, parent.pawn);
            string memory = t is Corpse c && c.InnerPawn != null ? "RZ_ReminisceCorpse".Translate(c.InnerPawn.LabelShortCap) : "RZ_ReminisceItem".Translate(t.LabelShortCap);
            Messages.Message(memory + " " + "RZ_ReminiscePoints".Translate(points.ToString("0")), t, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    // ───────────────────────── Demon Manipulation ─────────────────────────

    public class CompProperties_DemonManipulation : CompProperties_AbilityEffect
    {
        public int maxControlled = 3;
        public CompProperties_DemonManipulation() => compClass = typeof(CompAbilityEffect_DemonManipulation);
    }

    /// <summary>Meili's protection: a witchbeast becomes theirs to command. The Great Witchbeasts can't be controlled.</summary>
    public class CompAbilityEffect_DemonManipulation : CompAbilityEffect
    {
        public new CompProperties_DemonManipulation Props => (CompProperties_DemonManipulation)props;

        private int Controlled => PawnCache.MapsAndCaravans
            .Count(p => p.health?.hediffSet?.GetFirstHediff<Hediff_DemonControlled>()?.master == parent.pawn);

        public override bool GizmoDisabled(out string reason)
        {
            if (DivineProtections.InBlindSpot(parent.pawn)) { reason = "RZ_InBlindSpot".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn b = target.Pawn;
            string why = null;
            if (b == null || b.Dead || !Witchbeasts.IsBeast(b)) why = "RZ_Demon_NotBeast";
            else if (b.kindDef == RZ_BeastDefOf.RZ_WhiteWhale || b.kindDef == RZ_BeastDefOf.RZ_WhiteWhaleClone || b.kindDef == RZ_BeastDefOf.RZ_GreatRabbit || b.kindDef == RZ_BeastDefOf.RZ_BlackSerpent) why = "RZ_Demon_Great";
            else if (b.Faction == Faction.OfPlayerSilentFail) why = "RZ_Demon_Already";
            else if (Controlled >= Props.maxControlled) why = "RZ_Demon_Full";
            if (why != null)
            {
                if (throwMessages) Messages.Message(why.Translate(Props.maxControlled), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn b = target.Pawn;
            b.MentalState?.RecoverFromState();
            b.SetFaction(parent.pawn.Faction);
            var h = (Hediff_DemonControlled)HediffMaker.MakeHediff(RZ_DPDefOf.RZ_DemonControlled, b);
            h.master = parent.pawn;
            b.health.AddHediff(h);
            DivineProtections.Burden(parent.pawn, 0.2f, DPBurden.Mind);
            if (b.Spawned) FleckMaker.ThrowDustPuffThick(b.DrawPos, b.Map, 1.5f, new Color(0.55f, 0.3f, 0.6f));
        }

        public override string ExtraTooltipPart() => "RZ_Demon_Count".Translate(Controlled, Props.maxControlled);
    }

    /// <summary>Under someone's Demon Manipulation. If they die, the beast goes wild again, and angry.</summary>
    public class Hediff_DemonControlled : HediffWithComps
    {
        public Pawn master;

        public override string LabelInBrackets => master?.LabelShort;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            if (master != null && !master.Dead && !master.Destroyed) return;
            pawn.health.RemoveHediff(this);
            if (pawn.Faction != null) pawn.SetFaction(null);
            if (pawn.Spawned) pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Manhunter, null, true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref master, "master");
        }
    }

    // ───────────────────────── Bookkeeping ─────────────────────────

    /// <summary>Walls imbued with Earth Attributes take half damage.</summary>
    public class ImbuedWalls : MapComponent
    {
        private HashSet<int> ids = new HashSet<int>();

        public ImbuedWalls(Map map) : base(map) { }

        public static ImbuedWalls Of(Map map) => map?.GetComponent<ImbuedWalls>();

        public void Add(Building b) => ids.Add(b.thingIDNumber);

        public bool Contains(Thing t) => ids.Contains(t.thingIDNumber);

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref ids, "ids", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) ids ??= new HashSet<int>();
        }
    }

    [HarmonyPatch(typeof(Building), nameof(Building.PreApplyDamage))]
    public static class Patch_Building_PreApplyDamage
    {
        public static void Postfix(Building __instance, ref DamageInfo dinfo)
        {
            if (__instance.Spawned && ImbuedWalls.Of(__instance.Map)?.Contains(__instance) == true) dinfo.SetAmount(dinfo.Amount * 0.5f);
            ProtectedRooms.Adjust(__instance, ref dinfo);
        }
    }

    public class DPComponent : GameComponent
    {
        public HashSet<int> read = new HashSet<int>();

        public static DPComponent Instance => Current.Game?.GetComponent<DPComponent>();

        public DPComponent(Game game) { }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref read, "read", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) read ??= new HashSet<int>();
        }
    }
}
