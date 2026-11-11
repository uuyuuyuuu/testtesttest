using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Mana and the Gate. Everyone has a Gate, but only about one person in five has one worth casting with.
    // A caster's Gate draws mana from the air into a pool (the Mana need); spells spend it. Casting without enough
    // pulls Od from the body instead: mana sickness, and the Gate itself starts to tear. Push it far enough and it breaks.

    public enum ManaElement { Fire, Water, Wind, Earth, Yin, Yang }

    /// <summary>Gates differ: some are unusually wide or fast, others narrow, leaking, or unable to draw mana at all.</summary>
    public enum GateQuirk { Wide, Swift, Efficient, SpiritTouched, Narrow, Leaky, Starved, Volatile, Pseudo }

    [DefOf]
    public static class RZ_ManaDefOf
    {
        public static HediffDef RZ_Gate;
        public static HediffDef RZ_GateDormant;
        public static HediffDef RZ_OdDrain;
        public static NeedDef RZ_Mana;
        static RZ_ManaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ManaDefOf));
    }

    /// <summary>On a FactionDef: how common casters are among its people (1 = normal).</summary>
    public class ManaFactionFactor : DefModExtension
    {
        public float factor = 1f;
    }

    /// <summary>On a spell's AbilityDef: which element and rank it belongs to.</summary>
    public class SpellInfo : DefModExtension
    {
        public ManaElement element;
        public int tier;              // 0 base, 1 El, 2 Ul, 3 Al (grimoire only)
        public bool spirit;           // a quasi-spirit art (Julius's)
        public bool anyElement;       // known by any caster of enough aptitude, whatever their elements
        public int minAptitude = 1;
        public List<ManaElement> alsoElements;   // the same spell from another element too (Huma: fire or water)
        public List<ManaElement> requires;       // compound magic: needs every one of these, from the Gate or a spirit
        public bool forbidden;                   // a forbidden art: only ever learned from a forbidden grimoire
        public float minCapacity;                // only a Gate this deep can hold it at all (Emilia's Absolute Zero)
        public bool yinPartner;                  // cast together with a yin mage of your side (Cocytus)
        public TraitDef requiresDP;              // a unique spell built on a Divine Protection (One Blow, One Hundred Felled)
        public int minAlKnown;                   // multifold Al magic: this many Al-rank spells already mastered
        public int minElements;                  // only for someone holding this many elements in their Gate

        public bool Compound => requires != null && requires.Count > 0;

        public bool HasElement(Hediff_Gate g) => g.elements.Contains(element) || (alsoElements != null && alsoElements.Any(g.elements.Contains));

        /// <summary>The element of the caster's this spell practises (and draws its speed from).</summary>
        public ManaElement PracticedElement(Hediff_Gate g)
        {
            if (g.elements.Contains(element) || alsoElements == null) return element;
            foreach (ManaElement e in alsoElements) if (g.elements.Contains(e)) return e;
            return element;
        }

        /// <summary>Compound magic woven entirely by spirits: no burden on the caster's own Gate.</summary>
        public bool SpiritsCarry(Hediff_Gate g) => Compound && requires.All(g.spirits.Contains);
    }

    /// <summary>Marks a DamageDef as magic (the White Whale's hairs scatter it).</summary>
    public class MagicDamage : DefModExtension
    {
        public ManaElement element;
    }

    public static class ManaUtility
    {
        public static readonly string[] AptitudeKeys = { "RZ_Apt_None", "RZ_Apt_Weak", "RZ_Apt_Average", "RZ_Apt_Gifted", "RZ_Apt_Prodigy" };
        private static readonly float[] Capacity = { 0f, 0.5f, 1f, 1.6f, 2.5f };
        public static readonly int[] PracticeFor = { 0, 300, 1200 };

        public static Color ColorOf(ManaElement e) => e switch
        {
            ManaElement.Fire => new Color(1f, 0.45f, 0.15f),
            ManaElement.Water => new Color(0.35f, 0.7f, 1f),
            ManaElement.Wind => new Color(0.6f, 1f, 0.7f),
            ManaElement.Earth => new Color(0.75f, 0.58f, 0.35f),
            ManaElement.Yin => new Color(0.55f, 0.35f, 0.85f),
            _ => new Color(1f, 0.95f, 0.65f),
        };

        public static string Label(ManaElement e) => ("RZ_Elem_" + e).Translate();

        /// <summary>A living, flesh-and-blood person: not a ghoul or shambler, not a mechanical race.</summary>
        public static bool Eligible(Pawn p) =>
            p?.RaceProps != null && p.RaceProps.Humanlike && p.RaceProps.IsFlesh && !p.Dead && !p.IsMutant && p.health?.hediffSet != null;

        public static Hediff_Gate GateOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Gate>();

        public static float CapacityFor(int aptitude) => Capacity[Mathf.Clamp(aptitude, 0, 4)];

        /// <summary>How strongly this pawn's mana stands out (what the Great Rabbit follows).</summary>
        public static float ManaPresence(Pawn p)
        {
            Hediff_Gate g = GateOf(p);
            return g != null ? g.Capacity * 2f + (g.Mana) : p.GetStatValue(StatDefOf.PsychicSensitivity) * 0.3f;
        }

        public static bool HasRolled(Pawn p) =>
            p.health?.hediffSet != null && (p.health.hediffSet.HasHediff(RZ_ManaDefOf.RZ_Gate) || p.health.hediffSet.HasHediff(RZ_ManaDefOf.RZ_GateDormant)
                || RZ_OrganDefOf.RZ_GateExtracted != null && p.health.hediffSet.HasHediff(RZ_OrganDefOf.RZ_GateExtracted));

        public static float FactionFactor(Faction f)
        {
            if (f == null) return 1f;
            ManaFactionFactor ext = f.def.GetModExtension<ManaFactionFactor>();
            if (ext != null) return ext.factor;
            string n = f.def.defName;
            if (n.Contains("Pirate") || n.Contains("Savage") || n.Contains("Cannibal")) return 0.4f;
            if (n.Contains("Tribe")) return 0.8f;
            if (n.Contains("Empire")) return 1.4f;
            return 1f;
        }

        /// <summary>Give a pawn their Gate (once): dormant for most, a caster's Gate for about one in five.</summary>
        public static void Roll(Pawn p)
        {
            if (!RZMod.Settings.mana || !Eligible(p) || HasRolled(p)) return;
            float sens = Mathf.Clamp(p.GetStatValue(StatDefOf.PsychicSensitivity), 0.6f, 1.5f);
            // Elf blood runs thick with mana: most half-elves can cast.
            float chance = RZMod.Settings.casterChance * FactionFactor(p.Faction) * sens;
            if (HalfElf.Is(p)) chance = Mathf.Max(0.6f, chance * 3f);
            // Magic was once the demi-humans' and spirits'; elves above all. The Multi-Arm Tribe barely has a Gate.
            if (Demihumans.Has(p, RZ_DemiDefOf.RZ_Elf)) chance = Mathf.Max(0.85f, chance * 4f);
            if (Demihumans.Has(p, RZ_DemiDefOf.RZ_MultiArm)) chance *= 0.15f;
            if (!Rand.Chance(chance))
            {
                p.health.AddHediff(RZ_ManaDefOf.RZ_GateDormant);
                return;
            }
            MakeCaster(p, 0);
        }

        /// <summary>Give someone a caster's Gate (replacing a dormant one), at least this aptitude.</summary>
        public static void MakeCaster(Pawn p, int minAptitude)
        {
            if (p?.health?.hediffSet == null || GateOf(p) != null) return;
            Hediff dormant = p.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_GateDormant);
            if (dormant != null) p.health.RemoveHediff(dormant);
            var g = (Hediff_Gate)HediffMaker.MakeHediff(RZ_ManaDefOf.RZ_Gate, p);
            float r = Rand.Value;
            g.aptitude = Mathf.Max(minAptitude, r < 0.5f ? 1 : r < 0.82f ? 2 : r < 0.96f ? 3 : 4);
            var basics = new List<ManaElement> { ManaElement.Fire, ManaElement.Water, ManaElement.Wind, ManaElement.Earth };
            if (g.aptitude == 4 && Rand.Chance(0.1f))
                g.elements.AddRange(new[] { ManaElement.Fire, ManaElement.Water, ManaElement.Wind, ManaElement.Earth, ManaElement.Yin, ManaElement.Yang });   // like Roswaal
            else
            {
                if (Rand.Chance(0.1f)) g.elements.Add(Rand.Bool ? ManaElement.Yin : ManaElement.Yang);
                else g.elements.Add(basics.RandomElement());
                if (Rand.Chance(0.25f + 0.1f * g.aptitude)) g.elements.Add(basics.Where(e => !g.elements.Contains(e)).RandomElement());
            }
            // Variants and defects. A Gate can have one of each.
            if (Rand.Chance(0.2f)) g.quirks.Add(new[] { GateQuirk.Wide, GateQuirk.Swift, GateQuirk.Efficient, GateQuirk.SpiritTouched }.RandomElement());
            if (Rand.Chance(0.18f))
                g.quirks.Add(new[] { (GateQuirk.Narrow, 3f), (GateQuirk.Leaky, 3f), (GateQuirk.Volatile, 2f), (GateQuirk.Starved, 1f) }.RandomElementByWeight(x => x.Item2).Item1);
            p.health.AddHediff(g);
        }

        public static string QuirkLabel(GateQuirk q) => ("RZ_Quirk_" + q).Translate();
        public static bool Defect(GateQuirk q) => q >= GateQuirk.Narrow;
    }

    // ───────────────────────── The Gate ─────────────────────────

    public class Hediff_GateDormant : HediffWithComps
    {
        public override bool Visible => false;
    }

    public class Hediff_Gate : HediffWithComps
    {
        public int aptitude = 1;
        public List<ManaElement> elements = new List<ManaElement>();
        public float damage;
        public bool broken;
        public bool pearlRead;
        public Dictionary<ManaElement, float> practice = new Dictionary<ManaElement, float>();
        public List<AbilityDef> grimoires = new List<AbilityDef>();
        public List<ManaElement> spirits = new List<ManaElement>();
        public int spiritsTiredUntil;
        public List<GateQuirk> quirks = new List<GateQuirk>();
        public bool bloomed;          // quasi-spirits grown into true spirits (a renewed contract, or long years together)
        public int formerSpirits;     // spirits lost to a severed contract, waiting to be renewed
        public float spiritBond;      // days spent with three or more spirits
        public List<ManaElement> fullSpirits = new List<ManaElement>();   // contracted spirits of the full grade, not quasi-spirits

        public bool Has(GateQuirk q) => quirks.Contains(q);
        public bool SpiritFriend => Has(GateQuirk.SpiritTouched) || DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_GatheringSpirits);

        /// <summary>
        /// Whether spirits will deal with this person at all. Most casters never manage a contract: spirit arts take an
        /// affinity few people have. Elves and half-elves usually do, Gustekans more often than most, and anyone the spirits
        /// already answer (a contract, a spirit-touched Gate, the Protection of Gathering Spirits) obviously does. Read from the
        /// pawn itself, so it never changes and needs nothing saved.
        /// </summary>
        public bool SpiritUser
        {
            get
            {
                if (spirits.Count > 0 || fullSpirits.Count > 0 || formerSpirits > 0 || SpiritFriend) return true;
                float chance = RZMod.Settings.spiritUserChance;
                if (HalfElf.Is(pawn) || Demihumans.Has(pawn, RZ_DemiDefOf.RZ_Elf)) chance = Mathf.Max(chance, 0.75f);
                else if (NationDefs.Of(pawn) == Nation.Gusteko) chance = Mathf.Max(chance, chance * 3f);
                return Rand.ValueSeeded(pawn.thingIDNumber ^ 0x5B1A7) < chance;
            }
        }

        public Need_Mana Need => pawn.needs?.TryGetNeed<Need_Mana>();
        public float Mana => Need?.CurLevel ?? 0f;
        public float Capacity => broken ? 0f : ManaUtility.CapacityFor(aptitude) * (1f - 0.5f * damage) * (1f + 0.08f * spirits.Count)
                                                * (Has(GateQuirk.Wide) ? 1.5f : 1f) * (Has(GateQuirk.Narrow) ? 0.5f : 1f) * (Has(GateQuirk.Pseudo) ? 0.8f : 1f)
                                                * ManaMods.CapacityFactor(pawn);
        public float RegenPerDay
        {
            get
            {
                if (broken) return 0f;
                // A starved Gate can't draw mana from the air at all: only its quasi-spirits, or another caster, can fill it.
                float natural = Has(GateQuirk.Starved) ? 0f : Capacity * 3f * (1f - 0.7f * damage) * (Has(GateQuirk.Swift) ? 1.6f : 1f) * (Has(GateQuirk.Leaky) ? 0.5f : 1f);
                return (natural * (1f + 0.15f * spirits.Count) + (Has(GateQuirk.Starved) ? 0.15f * spirits.Count : 0f)) * ManaMods.RegenFactor(pawn);
            }
        }
        public int SpiritSlots => (aptitude switch { 1 => 1, 2 => 3, 3 => 4, _ => 6 }) + (SpiritFriend ? 2 : 0) + (ManaMods.Glintstone(pawn) != null ? 2 : 0);

        public override string LabelInBrackets =>
            broken ? "RZ_GateBroken".Translate().ToString()
                   : $"{ManaUtility.AptitudeKeys[aptitude].Translate()}, {string.Join("/", elements.Select(ManaUtility.Label))}";

        public override string TipStringExtra
        {
            get
            {
                var sb = new System.Text.StringBuilder(base.TipStringExtra);
                sb.AppendLine("RZ_GateTipMana".Translate(Mana.ToString("0.00"), Capacity.ToString("0.00"), RegenPerDay.ToString("0.0")));
                if (damage > 0f && !broken) sb.AppendLine("RZ_GateTipDamage".Translate(damage.ToStringPercent()));
                foreach (ManaElement e in elements)
                    sb.AppendLine($"  {ManaUtility.Label(e)}: {Practice(e):0} {"RZ_GateTipPractice".Translate()}");
                if (spirits.Count > 0) sb.AppendLine("RZ_GateTipSpirits".Translate(string.Join(", ", spirits.Select(ManaUtility.Label))));
                foreach (GateQuirk q in quirks)
                    sb.AppendLine($"{(ManaUtility.Defect(q) ? "-" : "+")} {ManaUtility.QuirkLabel(q)}: {("RZ_Quirk_" + q + "Desc").Translate()}");
                return sb.ToString().TrimEnd();
            }
        }

        public float Practice(ManaElement e) => practice.TryGetValue(e, out float v) ? v : 0f;

        /// <summary>Send the spirits to rest. Bloomed spirits recover twice as fast; spirits that dote on their contractor, a little faster.</summary>
        public void TireSpirits(int ticks) =>
            spiritsTiredUntil = Find.TickManager.TicksGame + Mathf.RoundToInt(ticks * (bloomed ? 0.5f : 1f) * (SpiritFriend ? 0.75f : 1f));

        public int MaxTier => Mathf.Min(2, (aptitude switch { 1 => 0, 2 => 1, _ => 2 }) + Progression.TierBonus(pawn));

        public bool Knows(AbilityDef def, SpellInfo s)
        {
            if (s.forbidden) return RZMod.Settings.forbiddenArts && grimoires.Contains(def);
            if (s.minAlKnown > 0 && Roswaal.AlKnown(this) < s.minAlKnown) return false;
            if (s.minElements > 0 && elements.Count < s.minElements) return false;
            // Compound magic: every element it needs, from the Gate's own or a contracted spirit's. Spirit arts need the spirits.
            if (s.Compound)
            {
                if (s.spirit ? !RZMod.Settings.spiritArts : !RZMod.Settings.compoundMagic) return false;
                if (s.spirit) return (aptitude >= s.minAptitude || SpiritFriend) && s.requires.All(spirits.Contains);
                if (aptitude < s.minAptitude) return false;
                return s.requires.All(e => elements.Contains(e) || spirits.Contains(e)) && (s.tier < 3 || grimoires.Contains(def));
            }
            // Roswaal can't heal: whatever lets a person heal others is missing from someone who trusts nobody.
            if (RZMod.Settings.psychopathNoHealing && def.comps != null && def.comps.Any(c => c is CompProperties_SpellHeal) && pawn.story?.traits?.HasTrait(TraitDefOf.Psychopath) == true) return false;
            // Spirits can befriend a weak caster if the Gate (or a Divine Protection) draws them.
            if (s.spirit) return (aptitude >= s.minAptitude || SpiritFriend) && (s.tier == 0 || spirits.Count >= 3);
            if (aptitude < s.minAptitude) return false;
            if (s.minCapacity > 0f && Capacity < s.minCapacity) return false;
            if (s.requiresDP != null && !DivineProtections.HasTrait(pawn, s.requiresDP)) return false;
            if (s.anyElement) return true;
            if (!s.HasElement(this)) return false;
            if (s.tier == 3) return grimoires.Contains(def);
            return s.tier <= MaxTier && Practice(s.PracticedElement(this)) >= ManaUtility.PracticeFor[s.tier];
        }

        /// <summary>Give the pawn exactly the spells they know now, announcing new ones.</summary>
        public void RefreshSpells(bool announce)
        {
            if (pawn.abilities == null) return;
            foreach (AbilityDef def in DefDatabase<AbilityDef>.AllDefsListForReading)
            {
                SpellInfo s = def.GetModExtension<SpellInfo>();
                if (s == null) continue;
                bool knows = Knows(def, s), has = pawn.abilities.GetAbility(def, true) != null;
                if (knows && !has && !Progression.Blocks(pawn, def))
                {
                    pawn.abilities.GainAbility(def);
                    if (announce && PawnUtility.ShouldSendNotificationAbout(pawn))
                        Messages.Message("RZ_SpellLearned".Translate(pawn.Named("PAWN"), def.LabelCap), pawn, MessageTypeDefOf.PositiveEvent);
                }
                else if (!knows && has) pawn.abilities.RemoveAbility(def);
            }
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            pawn.needs?.AddOrRemoveNeedsAsAppropriate();
            RefreshSpells(false);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta)) return;
            if (broken) { ManaPoisoning.Hourly(this); return; }
            SpiritKnight.Hourly(this);
            Spirits.Hourly(this);
            if (damage > 0f) damage = Mathf.Max(0f, damage - 0.1f / 24f);   // a torn Gate mends slowly: about 10% a day
        }

        /// <summary>Pay for a spell. Short of mana, the rest comes out of Od: the body, and the Gate itself.</summary>
        public void Cast(SpellInfo s, float cost, float xp)
        {
            if (s.Compound ? s.SpiritsCarry(this) : spirits.Contains(s.element)) cost *= 0.5f;   // a quasi-spirit draws from the air for you
            if (Has(GateQuirk.Efficient)) cost *= 0.8f;
            if (s.spirit && SpiritFriend) cost *= 0.8f;   // spirits fight each other to work for someone they adore
            if (pawn.health.hediffSet.HasHediff(RZ_MeteorDefOf.RZ_Collared)) cost *= 1.5f;   // the collar chokes the Gate
            cost *= ManaMods.CostFactor(pawn);
            // A volatile Gate sometimes lashes back at its owner.
            if (Has(GateQuirk.Volatile) && Rand.Chance(0.1f))
            {
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, Rand.Range(3f, 7f), 0f, -1f, pawn));
                if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_Backfire".Translate(), new Color(1f, 0.5f, 0.4f), 1.8f);
            }
            Need_Mana need = Need;
            if (need != null)
            {
                float have = need.CurLevel;
                if (have >= cost) need.CurLevel = have - cost;
                else if (ManaMods.ShatterGlintstone(pawn)) { }   // a glintstone pays for it, and breaks
                else
                {
                    float deficit = cost - have;
                    need.CurLevel = 0f;
                    Overdraw(deficit);
                }
            }
            // Every bit of mana that passes through the Gate deepens it.
            Progression.ManaXp(pawn, cost * 100f);
            // Compound magic cast alone is a burden on the body; spirits weaving it for you carry that burden instead.
            if (s.Compound && !s.SpiritsCarry(this))
            {
                Hediff od = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? pawn.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
                od.Severity += 0.04f * s.requires.Count;
            }
            if (!s.spirit && !s.Compound)
            {
                float learn = xp * pawn.GetStatValue(StatDefOf.GlobalLearningFactor) * (aptitude == 4 ? 1.5f : 1f) * RZMod.Settings.practiceMultiplier * Progression.PracticeFactor(pawn);
                ManaElement e = s.PracticedElement(this);
                // Yin and Yang pull against each other: advancing in one holds the other back.
                if ((e == ManaElement.Yin || e == ManaElement.Yang) && elements.Contains(ManaElement.Yin) && elements.Contains(ManaElement.Yang)) learn *= 0.6f;
                practice[e] = Practice(e) + learn;
                RefreshSpells(true);
            }
        }

        public void Overdraw(float deficit)
        {
            Hediff od = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? pawn.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
            od.Severity += deficit * 0.6f / Mathf.Max(0.5f, ManaUtility.CapacityFor(aptitude)) * Progression.OverdrawFactor(pawn);
            damage += deficit * 0.3f * (Has(GateQuirk.Narrow) ? 2f : 1f) * Progression.OverdrawFactor(pawn);
            // Magic out of Od is paid for in life: the body ages.
            if (RZMod.Settings.odAging && pawn.ageTracker != null) pawn.ageTracker.AgeBiologicalTicks += (long)(deficit * 0.5f * GenDate.TicksPerYear);
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_Overdrew".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent, false);
            if (damage >= 1f) Break();
        }

        public void Break()
        {
            if (broken) return;
            broken = true;
            damage = 1f;
            if (Need != null) Need.CurLevel = 0f;
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Find.LetterStack.ReceiveLetter("RZ_GateBrokeLabel".Translate(pawn.LabelShortCap), "RZ_GateBroke".Translate(pawn.Named("PAWN")), LetterDefOf.NegativeEvent, pawn);
        }

        public void Mend(float amount)
        {
            if (broken || damage <= 0f) return;
            damage = Mathf.Max(0f, damage - amount);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref aptitude, "aptitude", 1);
            Scribe_Collections.Look(ref elements, "elements", LookMode.Value);
            Scribe_Values.Look(ref damage, "damage");
            Scribe_Values.Look(ref broken, "broken");
            Scribe_Values.Look(ref pearlRead, "pearlRead");
            Scribe_Collections.Look(ref practice, "practice", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref grimoires, "grimoires", LookMode.Def);
            Scribe_Collections.Look(ref spirits, "spirits", LookMode.Value);
            Scribe_Values.Look(ref spiritsTiredUntil, "spiritsTiredUntil");
            Scribe_Collections.Look(ref quirks, "quirks", LookMode.Value);
            Scribe_Values.Look(ref bloomed, "bloomed");
            Scribe_Values.Look(ref formerSpirits, "formerSpirits");
            Scribe_Values.Look(ref spiritBond, "spiritBond");
            Scribe_Collections.Look(ref fullSpirits, "fullSpirits", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                elements ??= new List<ManaElement>();
                practice ??= new Dictionary<ManaElement, float>();
                grimoires ??= new List<AbilityDef>();
                grimoires.RemoveAll(d => d == null);
                spirits ??= new List<ManaElement>();
                quirks ??= new List<GateQuirk>();
                fullSpirits ??= new List<ManaElement>();
            }
        }
    }

    public class Need_Mana : Need
    {
        public Need_Mana(Pawn pawn) : base(pawn)
        {
            threshPercents = new List<float> { 0.25f };
        }

        private Hediff_Gate Gate => ManaUtility.GateOf(pawn);

        public override float MaxLevel => Mathf.Max(0.01f, Gate?.Capacity ?? 0.01f);

        public override int GUIChangeArrow => Gate?.broken == true || CurLevel >= MaxLevel ? 0 : 1;

        public override void SetInitialLevel() => CurLevelPercentage = 1f;

        public override void NeedInterval()
        {
            Hediff_Gate g = Gate;
            if (g == null || IsFrozen) return;
            CurLevel = Mathf.Min(MaxLevel, CurLevel + g.RegenPerDay * 150f / GenDate.TicksPerDay);
            ManaMods.UpdateFlow(pawn, g, CurLevelPercentage);
        }

        public override string GetTipString()
        {
            Hediff_Gate g = Gate;
            string s = base.GetTipString();
            return g == null ? s : s + "\n\n" + "RZ_GateTipMana".Translate(CurLevel.ToString("0.00"), g.Capacity.ToString("0.00"), g.RegenPerDay.ToString("0.0"));
        }
    }

    // ───────────────────────── Every new person gets their Gate ─────────────────────────

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_GeneratePawn
    {
        public static void Postfix(Pawn __result)
        {
            if (__result == null) return;
            try
            {
                ManaUtility.Roll(__result);
                DivineProtections.Roll(__result);
                Curses.Roll(__result);
            }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Gate/protection roll failed: {e}", 0x52A40); }
        }
    }

    /// <summary>Saves from before Gates existed: everyone already alive gets theirs once.</summary>
    public class ManaComponent : GameComponent
    {
        public ManaComponent(Game game) { }

        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(Backfill);
        public override void StartedNewGame() => LongEventHandler.ExecuteWhenFinished(Backfill);

        private static void Backfill()
        {
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_Alive.ToList())
            {
                if (p?.RaceProps?.Humanlike != true) continue;
                if (!ManaUtility.HasRolled(p))
                {
                    ManaUtility.Roll(p);
                    DivineProtections.Roll(p);
                    Curses.Roll(p);
                }
                ManaUtility.GateOf(p)?.RefreshSpells(false);
                DivineProtections.EnsureExtras(p);
                Curses.EnsureExtras(p);
            }
        }
    }
}
