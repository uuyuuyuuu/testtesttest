using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // ───────────────────────── Defs & extensions ─────────────────────────

    /// <summary>One sin = one Witch Factor. Variants are GeneDefs whose WitchFactorExtension.sin points here.</summary>
    public class SinDef : Def
    {
        public int maxHolders = 1;
        public Color color = Color.white;
        public int order;

        private List<GeneDef> variantsCached;

        public List<GeneDef> Variants => variantsCached ??= DefDatabase<GeneDef>.AllDefsListForReading
            .Where(g => g.GetModExtension<WitchFactorExtension>()?.sin == this)
            .OrderBy(g => g.displayOrderInCategory).ToList();

        public static IEnumerable<SinDef> AllInOrder => DefDatabase<SinDef>.AllDefsListForReading.OrderBy(s => s.order);
    }

    public class TraitAffinity
    {
        public TraitDef trait;
        public int? degree;   // null = any degree
        public float weight;
    }

    public class PassionAffinity
    {
        public SkillDef skill;
        public float minor;
        public float major;
    }

    public class WitchFactorExtension : DefModExtension
    {
        public SinDef sin;
        public string authorityLabel;
        public bool uniqueVariant;           // only one living holder of this exact variant (Gluttony aspects)
        public float baseAffinity = 1f;
        public float strainGainFactor = 1f;  // multiplies every Authority Strain gain for this variant
        public List<TraitAffinity> traitAffinities;
        public List<PassionAffinity> passionAffinities;

        // Sloth: fragments planted in "fingers" carry the Authority on after death.
        public bool heirs;
        // Sloth: hands that catch bullets and blades before they land (passive, costs a little strain per catch).
        public float catchRangedChance;
        public float parryMeleeChance;
        public float catchStrain = 0.01f;
        // Gluttony: memory library, eclipse tuning per aspect.
        public bool memoryLibrary;
        public float memoryPotency = 1f;          // how much of an eaten memory is usable
        public bool potencyFromDistinction;       // Gourmet: potency scales with how remarkable the victim was
        public bool eatsCorpsesAndBeasts;         // Bizarre Eating
        public bool freeSolar;                    // Satiation: no identity strain from Solar Eclipse
        public float solarStrainFactor = 1f;      // brothers pay extra for Solar Eclipse
        public int extraLunarSlots;
        public bool overeating;
        public FavouritePrey favouritePrey;       // the aspect's favourite kind of meal: a small mood lift when eaten
        // Greed (Book of Wisdom): foresight lets the bearer sidestep shots they saw coming.
        public float foresightChance;                   // Overeating: pity leaves bite marks (see GluttonyAspects.cs)
        // Any variant: a hediff the bearer always carries while holding the factor (e.g. the Devourer's hunger).
        public HediffDef bearerHediff;
        public bool ratEscape;
        public bool retribution;
        public bool returnByDeath;
        // Envy / Vainglory: the bearer comes back from death (delay, cooldown, and only below this much strain).
        public int reviveDelayTicks;
        public float reviveCooldownDays = 5f;
        public float reviveMaxStrain = 1f;
        public float reviveStrain;
        public string reviveText;
        // Melancholy: never compatible with anyone; paid compensation (Od Lagna) buys clean uses.
        public bool alwaysIncompatible;
        public bool odLagna;
        // Vainglory: an unassigned factor. Anyone it didn't choose can still use it cleanly by paying Od Lagna, as
        // Clind and Petra did with Melancholy; whoever it fits uses it freely.
        public bool odLagnaIfIncompatible;                // the Witch's favor: death returns the holder to a checkpoint                  // Judgment: a guilty hand that strikes the bearer crumbles                    // Transmutation: a captive bearer slips away as a swarm of rats

        public float AffinityFor(Pawn pawn)
        {
            float score = baseAffinity;
            if (pawn.story?.traits != null && traitAffinities != null)
                foreach (TraitAffinity ta in traitAffinities)
                {
                    Trait t = pawn.story.traits.GetTrait(ta.trait);
                    if (t != null && (ta.degree == null || t.Degree == ta.degree)) score += ta.weight;
                }
            if (pawn.skills != null && passionAffinities != null)
                foreach (PassionAffinity pa in passionAffinities)
                {
                    Passion p = pawn.skills.GetSkill(pa.skill)?.passion ?? Passion.None;
                    if (p == Passion.Minor) score += pa.minor;
                    else if (p == Passion.Major) score += pa.major;
                }
            return score;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string e in base.ConfigErrors()) yield return e;
            if (sin == null) yield return "WitchFactorExtension has no sin";
        }
    }

    [DefOf]
    public static class RZ_DefOf
    {
        public static HediffDef RZ_AuthorityStrain;
        public static StatDef RZ_AuthorityStrainGain;
        public static ScenPartDef RZ_StartWithWitchFactor;
        static RZ_DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DefOf));
    }

    // ───────────────────────── The gene ─────────────────────────

    public class Gene_WitchFactor : Gene
    {
        public WitchFactorExtension Ext => def.GetModExtension<WitchFactorExtension>();
        public SinDef Sin => Ext?.sin;

        // Compatibility (see Compatibility.cs). Saves from before this existed load as compatible.
        public bool compatible = true;
        public float attunement;
        public int lastReviveTick = -99999999;
        public int odCharges;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref compatible, "compatible", true);
            Scribe_Values.Look(ref attunement, "attunement");
            Scribe_Values.Look(ref lastReviveTick, "lastReviveTick", -99999999);
            Scribe_Values.Look(ref odCharges, "odCharges");
        }

        public override void PostAdd()
        {
            base.PostAdd();
            // Enforce exclusivity no matter how the gene arrived (dev tools, inheritance, other mods).
            if (!WitchFactorUtility.HasRoomFor(pawn, def, out string reason))
            {
                Compatibility.arrivingChosen = null;
                WitchFactorComponent.Instance?.QueueRemoval(this);
                if (pawn.Faction == Faction.OfPlayerSilentFail)
                    Messages.Message("RZ_FactorRejected".Translate(pawn.Named("PAWN"), def.label.Named("FACTOR"), reason.Named("REASON")),
                        pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Compatibility.Decide(this);
            EnsureBearerHediff();
        }

        public void EnsureBearerHediff()
        {
            HediffDef hd = Ext?.bearerHediff;
            if (hd == null) return;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p != null && !p.Dead && p.genes != null && p.genes.GenesListForReading.Contains(this) && !p.health.hediffSet.HasHediff(hd))
                    p.health.AddHediff(hd);
            });
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Ext?.ratEscape == true && pawn.IsHashIntervalTick(2500, delta)) RatEscape.TryEscape(pawn);
        }

        public override void PostRemove()
        {
            base.PostRemove();
            HediffDef hd = Ext?.bearerHediff;
            Pawn p = pawn;
            if (hd != null && p != null)
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    Hediff h = p.health?.hediffSet?.GetFirstHediffOfDef(hd);
                    if (h != null) p.health.RemoveHediff(h);
                });
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            // Coming back (Envy, Vainglory): the death doesn't count, so nothing is released, inherited or reset.
            if (Revival.Handle(pawn)) return;
            // Return by Death: the whole timeline is about to be thrown away; nothing else needs to happen here.
            if (Ext?.returnByDeath == true && pawn.Faction == Faction.OfPlayerSilentFail)
            {
                Pawn holder = pawn;
                DamageInfo? how = dinfo;
                RBDComponent.Instance?.QueueHolderDeath(holder, how);
                return;
            }
            // Gluttony: whatever this bearer hadn't finished digesting goes back to its owners.
            if (Ext?.memoryLibrary == true)
            {
                Pawn deadEater = pawn;
                WitchFactorComponent.Instance?.Defer(() => GluttonyUtility.Regurgitate(deadEater));
            }
            // Sloth: hand the Authority to a finger, after the death has finished processing.
            if (Ext?.heirs == true && SlothUtility.FingersOf(pawn).Any())
            {
                Pawn dead = pawn;
                WitchFactorComponent.Instance?.Defer(() => SlothUtility.TransferToHeir(dead, this));
                return;
            }
            // Died near the Return by Death holder: the factor may move into them.
            if (RBDHooks.TryAbsorb(pawn, this)) return;
            // An outsider's factor with nowhere to go is left behind in a box.
            WitchCult.DropFactorBox(pawn, this);
            // Dead holders don't count against the limit, so the sin is free to find a new bearer.
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_FactorReleased".Translate(pawn.Named("PAWN"), Sin.label.Named("SIN")),
                    new TargetInfo(pawn.PositionHeld, pawn.MapHeld), MessageTypeDefOf.NeutralEvent);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            // Vanilla Gene.GetGizmos() returns null rather than an empty sequence.
            IEnumerable<Gizmo> baseGizmos = base.GetGizmos();
            if (baseGizmos != null) foreach (Gizmo g in baseGizmos) yield return g;
            // One strain gizmo per pawn, from whichever Witch Factor comes first.
            if (pawn?.genes != null && pawn.Faction == Faction.OfPlayerSilentFail && pawn.genes.GenesListForReading.FirstOrDefault(x => x is Gene_WitchFactor) == this)
                yield return new Gizmo_AuthorityStrain(pawn);
            if (Ext?.memoryLibrary == true && pawn.Faction == Faction.OfPlayerSilentFail)
                yield return GluttonyUtility.LibraryCommand(pawn);
            if (Ext?.returnByDeath == true && pawn.Faction == Faction.OfPlayerSilentFail)
                yield return RBDHooks.JournalCommand();
            if (PaysOdLagna && pawn.Faction == Faction.OfPlayerSilentFail)
                yield return MelancholyUtility.OfferCommand(this);
        }

        /// <summary>Whether this bearer pays Od Lagna for clean uses (Melancholy always; Vainglory if it didn't choose them).</summary>
        public bool PaysOdLagna => Ext != null && (Ext.odLagna || (Ext.odLagnaIfIncompatible && !compatible));

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            IEnumerable<StatDrawEntry> baseStats = base.SpecialDisplayStats();
            if (baseStats != null) foreach (StatDrawEntry s in baseStats) yield return s;
            if (Sin == null) yield break;
            yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_Sin".Translate(), Sin.LabelCap,
                Sin.description, 1000);
            if (!Ext.authorityLabel.NullOrEmpty())
                yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_Authority".Translate(), Ext.authorityLabel,
                    "RZ_Stat_AuthorityDesc".Translate(), 999);
            if (Ext.catchRangedChance > 0f || Ext.parryMeleeChance > 0f)
                yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_Catch".Translate(),
                    $"{Ext.catchRangedChance.ToStringPercent()} / {Ext.parryMeleeChance.ToStringPercent()}", "RZ_Stat_CatchDesc".Translate(), 997);
            if (Ext.reviveDelayTicks > 0)
                yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_Revive".Translate(), Revival.Status(this), "RZ_Stat_ReviveDesc".Translate(), 995);
            if (PaysOdLagna)
                yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_OdLagna".Translate(), odCharges.ToString(), "RZ_OdLagnaDesc".Translate(), 994);
            if (RZMod.Settings.compatibility && !Ext.returnByDeath)
                yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_Compat".Translate(),
                    compatible ? "RZ_Compat_Yes".Translate().ToString() : "RZ_Compat_No".Translate(attunement.ToStringPercent()).ToString(),
                    "RZ_Stat_CompatDesc".Translate(), 996);
            yield return new StatDrawEntry(StatCategoryDefOf.Genetics, "RZ_Stat_Bearers".Translate(),
                $"{WitchFactorUtility.CountHolders(Sin, null)} / {Sin.maxHolders}", "RZ_Stat_BearersDesc".Translate(), 998);
        }
    }

    // ───────────────────────── Utility ─────────────────────────

    public static class WitchFactorUtility
    {
        public static IEnumerable<Gene_WitchFactor> FactorsOf(Pawn pawn)
        {
            if (pawn?.genes == null) yield break;
            foreach (Gene g in pawn.genes.GenesListForReading)
                if (g is Gene_WitchFactor wf) yield return wf;
        }

        public static bool HasSin(Pawn pawn, SinDef sin) => FactorsOf(pawn).Any(f => f.Sin == sin);

        /// <summary>Every living pawn in the game (maps, world, caravans, temporary) holding this sin.</summary>
        public static IEnumerable<Pawn> Holders(SinDef sin)
        {
            List<Pawn> all = PawnCache.WorldAlive;
            for (int i = 0; i < all.Count; i++)
                if (HasSin(all[i], sin)) yield return all[i];
        }

        public static int CountHolders(SinDef sin, Pawn except) => Holders(sin).Count(p => p != except);

        public static int CountVariant(GeneDef variant, Pawn except) =>
            PawnCache.WorldAlive.Count(p => p != except && p.genes != null && p.genes.HasActiveGene(variant));

        /// <summary>Would this pawn fit within the world limits if they held this variant? Ignores whether they already hold it.</summary>
        public static bool HasRoomFor(Pawn pawn, GeneDef variant, out string reason)
        {
            var ext = variant.GetModExtension<WitchFactorExtension>();
            reason = null;
            if (ext?.sin == null) { reason = "not a Witch Factor"; return false; }
            if (FactorsOf(pawn).Count(f => f.Sin == ext.sin) > 1) { reason = "RZ_Reason_AlreadySin".Translate(ext.sin.label); return false; }
            if (CountHolders(ext.sin, pawn) >= ext.sin.maxHolders) { reason = "RZ_Reason_SinFull".Translate(ext.sin.label, ext.sin.maxHolders); return false; }
            if (ext.uniqueVariant && CountVariant(variant, pawn) > 0) { reason = "RZ_Reason_VariantTaken".Translate(); return false; }
            if (!RZMod.Settings.allowMultipleSins && FactorsOf(pawn).Any(f => f.Sin != ext.sin)) { reason = "RZ_Reason_OneSinOnly".Translate(); return false; }
            return true;
        }

        public static bool CanReceive(Pawn pawn, GeneDef variant, out string reason)
        {
            reason = null;
            if (pawn?.genes == null || !pawn.RaceProps.Humanlike) { reason = "RZ_Reason_NotHumanlike".Translate(); return false; }
            if (pawn.Dead) { reason = "RZ_Reason_Dead".Translate(); return false; }
            if (pawn.IsMutant) { reason = "RZ_Reason_Mutant".Translate(); return false; }
            var ext = variant.GetModExtension<WitchFactorExtension>();
            if (ext == null) { reason = "not a Witch Factor"; return false; }
            if (!RZMod.Settings.SinEnabled(ext.sin)) { reason = "RZ_Reason_SinDisabled".Translate(ext.sin.label); return false; }
            if (HasSin(pawn, ext.sin)) { reason = "RZ_Reason_AlreadySin".Translate(ext.sin.label); return false; }
            return HasRoomFor(pawn, variant, out reason);
        }

        /// <summary>The variant whose personality profile fits this pawn best, among those still available. Null if none fit.</summary>
        public static GeneDef ChooseVariant(Pawn pawn, SinDef sin)
        {
            GeneDef best = null;
            float bestScore = float.MinValue;
            foreach (GeneDef v in sin.Variants)
            {
                if (!CanReceive(pawn, v, out _)) continue;
                // Tiny seeded jitter so ties break the same way for the same pawn every time.
                float score = v.GetModExtension<WitchFactorExtension>().AffinityFor(pawn)
                              + Rand.ValueSeeded(pawn.thingIDNumber ^ v.shortHash) * 0.01f;
                if (score > bestScore) { bestScore = score; best = v; }
            }
            return best;
        }

        /// <param name="chosen">True when the factor chose this bearer (scenario, personality, heirs); false when it was
        /// taken or forced in (absorbed by Return by Death). Decides compatibility.</param>
        public static bool TryGrant(Pawn pawn, SinDef sin, GeneDef variant, out string reason, bool notify = true, bool chosen = true)
        {
            variant ??= ChooseVariant(pawn, sin);
            if (variant == null) { reason = "RZ_Reason_NoVariant".Translate(sin.label); return false; }
            if (!CanReceive(pawn, variant, out reason)) return false;

            Compatibility.arrivingChosen = chosen;
            try { pawn.genes.AddGene(variant, xenogene: false); }
            finally { Compatibility.arrivingChosen = null; }
            if (notify && RZMod.Settings.lettersOnGrant && PawnUtility.ShouldSendNotificationAbout(pawn))
            {
                var ext = variant.GetModExtension<WitchFactorExtension>();
                Find.LetterStack.ReceiveLetter(
                    "RZ_LetterGrantedLabel".Translate(sin.label.CapitalizeFirst()),
                    "RZ_LetterGranted".Translate(pawn.Named("PAWN"), sin.label.Named("SIN"), ext.authorityLabel.Named("AUTHORITY"), variant.description.Named("DESC")),
                    LetterDefOf.NeutralEvent, pawn);
            }
            return true;
        }

        public static void RemoveAll(Pawn pawn)
        {
            foreach (Gene_WitchFactor f in FactorsOf(pawn).ToList()) pawn.genes.RemoveGene(f);
        }

        // ── Authority Strain ──

        public static float GetStrain(Pawn pawn) =>
            pawn?.health?.hediffSet?.GetFirstHediffOfDef(RZ_DefOf.RZ_AuthorityStrain)?.Severity ?? 0f;

        /// <summary>Add strain from using an Authority. Applies the pawn's stat, the variant factor and settings. Overflow past 100% risks a heart attack.</summary>
        public static void AddStrain(Pawn pawn, float amount, GeneDef sourceVariant = null)
        {
            if (pawn?.health == null || amount <= 0f) return;
            amount *= pawn.GetStatValue(RZ_DefOf.RZ_AuthorityStrainGain) * RZMod.Settings.strainGainMultiplier;
            if (sourceVariant != null) amount *= sourceVariant.GetModExtension<WitchFactorExtension>()?.strainGainFactor ?? 1f;
            if (amount <= 0f) return;

            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_DefOf.RZ_AuthorityStrain);
            float before = h?.Severity ?? 0f;
            float overflow = before + amount - 1f;
            if (h == null)
            {
                h = HediffMaker.MakeHediff(RZ_DefOf.RZ_AuthorityStrain, pawn);
                h.Severity = Mathf.Min(amount, 1f);
                pawn.health.AddHediff(h);
            }
            else h.Severity = Mathf.Min(before + amount, 1f);

            if (overflow > 0f && RZMod.Settings.overflowBacklash && Rand.Chance(Mathf.Clamp01(overflow * 3f)))
                WitchsGrip(pawn);
        }

        public static void WitchsGrip(Pawn pawn)
        {
            HediffDef heartAttack = DefDatabase<HediffDef>.GetNamedSilentFail("HeartAttack");
            BodyPartRecord heart = pawn.health.hediffSet.GetNotMissingParts().FirstOrDefault(p => p.def.tags != null && p.def.tags.Contains(BodyPartTagDefOf.BloodPumpingSource)); // alien races' hearts too
            if (heartAttack == null || heart == null || pawn.health.hediffSet.HasHediff(heartAttack)) return;
            pawn.health.AddHediff(heartAttack, heart);
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_WitchsGrip".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent);
        }
    }

    // ───────────────────────── Game component ─────────────────────────

    /// <summary>Removes rejected genes outside the gene tracker's own loops, and audits limits once a day.</summary>
    public class WitchFactorComponent : GameComponent
    {
        public static WitchFactorComponent Instance => Current.Game?.GetComponent<WitchFactorComponent>();

        private readonly List<Gene> pendingRemoval = new List<Gene>();
        private readonly List<Action> deferred = new List<Action>();

        /// <summary>Run something next tick, outside whatever loop we are inside now (death processing, gene lists).</summary>
        public void Defer(Action action) => deferred.Add(action);

        private readonly List<(int tick, Action action)> timed = new List<(int, Action)>();

        /// <summary>Run something a few ticks from now: a blow that lands when the hand actually arrives. Not saved (it's at most a second or two).</summary>
        public void After(int ticks, Action action)
        {
            if (ticks <= 0) { action(); return; }
            timed.Add((Find.TickManager.TicksGame + ticks, action));
        }

        public WitchFactorComponent(Game game) { PawnCache.Reset(); }

        public void QueueRemoval(Gene gene)
        {
            if (!pendingRemoval.Contains(gene)) pendingRemoval.Add(gene);
        }

        public override void GameComponentTick()
        {
            if (pendingRemoval.Count > 0)
            {
                foreach (Gene g in pendingRemoval)
                    if (g.pawn?.genes != null && g.pawn.genes.GenesListForReading.Contains(g))
                        g.pawn.genes.RemoveGene(g);
                pendingRemoval.Clear();
            }
            if (deferred.Count > 0)
            {
                var run = deferred.ToList();
                deferred.Clear();
                foreach (Action a in run)
                {
                    try { a(); }
                    catch (Exception e) { Log.Error($"[Re:Zero] Deferred action failed: {e}"); }
                }
            }
            if (timed.Count > 0)
            {
                int now = Find.TickManager.TicksGame;
                for (int i = timed.Count - 1; i >= 0; i--)
                {
                    if (timed[i].tick > now) continue;
                    Action a = timed[i].action;
                    timed.RemoveAt(i);
                    try { a(); }
                    catch (Exception e) { Log.Error($"[Re:Zero] Timed action failed: {e}"); }
                }
            }
            if (Find.TickManager.TicksGame % GenDate.TicksPerDay == 1234) Audit();
        }

        // Runs once the load has finished, on the main thread: these touch pawns, and other mods react to that.
        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(AfterLoad);

        private void AfterLoad()
        {
            Audit();
            // Saves made before an Authority gained new abilities: give holders anything their gene now grants.
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p))
                {
                    f.EnsureBearerHediff();
                    if (f.def.abilities != null && p.abilities != null)
                        foreach (AbilityDef a in f.def.abilities)
                            if (p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
                }
        }

        /// <summary>Safety net: if more pawns hold a sin than allowed, strip the extras, keeping player pawns first.</summary>
        public void Audit()
        {
            foreach (SinDef sin in DefDatabase<SinDef>.AllDefsListForReading)
            {
                List<Pawn> holders = WitchFactorUtility.Holders(sin)
                    .OrderByDescending(p => p.Faction == Faction.OfPlayerSilentFail).ThenBy(p => p.thingIDNumber).ToList();
                var seenUnique = new HashSet<GeneDef>();
                for (int i = 0; i < holders.Count; i++)
                    foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(holders[i]).Where(f => f.Sin == sin).ToList())
                    {
                        bool dupVariant = f.Ext.uniqueVariant && !seenUnique.Add(f.def);
                        if (i >= sin.maxHolders || dupVariant)
                        {
                            Log.Warning($"[Re:Zero] {holders[i]} held an extra {f.def.defName}; removed to keep the {sin.label} limit.");
                            holders[i].genes.RemoveGene(f);
                        }
                    }
            }
        }
    }

    // ───────────────────────── Settings ─────────────────────────

    public enum FavouritePrey { None, Remarkable, Strange, Social, Large, Devoted }
    public enum HandVisibility { Always, SensitiveOnly, Never }
    public enum EatPermanence { Permanent, CurableBySerum, Fades }
    public enum OverwriteMode { Soft, Hard }

    public class RZSettings : ModSettings
    {
        public float strainGainMultiplier = 1f;
        public float strainRecoveryMultiplier = 1f;
        public bool overflowBacklash = true;
        public bool allowMultipleSins = true;
        public bool lettersOnGrant = true;

        // Greed
        public int littleKingMaxHosts = 8;
        public int secondShiftMinOpinion = 20;
        // Sloth
        public bool heirTakesName = true;
        public HandVisibility handVisibility = HandVisibility.Always;
        public int fxLevel = 2;   // 2 full, 1 lighter, 0 off
        public bool sfx = true;   // the mod's own sound effects
        public bool satchelOtherMods = true;   // other mods' abilities listed (and managed) in the Grimoire's satchel
        public bool factorless = true;         // Authorities inherited through a half-open door
        public float doorRate = 1f;
        // Gluttony
        public EatPermanence eatPermanence = EatPermanence.CurableBySerum;
        public float eatFadeDays = 15f;
        public OverwriteMode overwriteMode = OverwriteMode.Soft;
        public float overwriteFadeDays = 5f;
        public bool overwriteRenames;
        public float overwriteRatio = 1.35f;
        public float refuseRatio = 2.2f;
        public float aliasChance = 0.15f;
        public float daysToConfessName = 2f;
        public int lunarSlots = 2;
        public bool overeatingDefection = true;
        public float digestHours = 4f;
        public bool wrathDisasters = true;
        public bool rbdEnabled = true;
        public bool rbdInPermadeath = true;
        public float rbdCheckpointMinDays = 1f;
        public float rbdCheckpointMaxDays = 4f;
        public float rbdXpCarry = 0.5f;
        public bool rbdReplay = true;
        public bool rbdSuppressNew = true;
        public bool rbdAbsorb = true;
        public float rbdResetChance = 0.6f;
        public float rbdListenerDeath = 0.25f;
        public float rbdMiasmaPerDeath = 0.1f;
        public bool rbdCinematic = true;
        public bool compatibility = true;
        public float boxTraderChance = 0.15f;
        public bool witchbeasts = true;
        public bool dragons = true;
        public bool demihumansInFactions = true;
        public bool progression = true;
        public bool watchtower = true;
        public bool towerShaula = true;
        public bool bookCinematic = true;
        public int patchworkPieces = 5;
        public bool patchworkPhantoms = true, purgeCoin = true, natsukiNames = true;
        public int lovelessDays = 10;
        public bool fiveObstacles = true, sanctuary = true, greatSpirits = true, characterTraits = true, subaruExtras = true;
        public bool requests = true, renown = true, ledgerButton = true;
        public float requestFrequency = 1f;
        public bool rbdFinishOff = true, nations = true, nationDrift = true, animeCompat = true;
        public float rbdFinishOffChance = 1f;
        public bool arc8 = true, arc8Colossus = true, arc8StarCircle = true, sideStories = true, royalSelection = true, kugelschreiber = true;
        public bool olShamakOrbs = true, cultMembership = true;
        public bool bloodlines = true, imperialSelection = true, gusteko = true, kararagi = true, vollachia = true;
        public int obstaclesHours = 24, obstaclesDelayHours = 8;
        public bool displacement = true;
        public float possessCooldownDays = 10f;
        public bool ceCompat = true;
        public float ceSharpScale = 12f;
        public float ceBluntScale = 30f;
        public bool earthBrandArts = true;
        public float possessHours = 2f;
        public bool possessStrain = true;
        public int shaulaSnipeSeconds = 8;
        public int towerSnipeSeconds = 20;
        public float towerMiasma = 1f;
        public float progressionXp = 1f;
        public float spellPointCost = 1f;
        public int progressionStartPoints = 1;
        public bool witchCult = true;
        public bool enemyMagic = true;
        public bool shaula = true;
        public bool mana = true;
        public float casterChance = 0.07f;
        public float spiritUserChance = 0.12f;
        public float difficulty = 1f, cultStrength = 0.65f;
        public int settingsVersion;
        public bool manaPoisoning = true;
        public bool miasma = true;
        public float dpChance = 0.03f;
        public float curseChance = 0.015f;
        public float grimoireTraderChance = 0.25f;
        public float grimoireLootChance = 0.03f;
        public bool wildWitchbeasts = true;
        public int rabbitCap = 100;
        public float boxLootChance = 0.02f;
        public float meteorTraderChance = 0.4f;
        public float meteorLootChance = 0.04f;
        public float swordTraderChance = 0.06f;
        public float swordLootChance = 0.01f;
        public float compatThreshold = 3f;
        public float incompatStrainFactor = 1.5f;
        public float attunementRate = 1f;
        public bool rbdSounds = true;
        public bool abilitySounds = true;
        public float wrathDebtMultiplier = 1f;
        public float wrathLocalShare = 0.4f;
        public bool deathRestoresUndigested = true;
        public bool overeatingPaintsLovers = true;

        // Which sins exist at all (by defName). A disabled sin can't be granted, inherited or carried by the cult.
        public List<string> disabledSins = new List<string>();
        // Mana and magic
        public float manaRegenMultiplier = 1f;
        public float spellCostMultiplier = 1f;
        public float spellDamageMultiplier = 1f;
        public float practiceMultiplier = 1f;
        public bool compoundMagic = true;
        public bool spiritArts = true;
        public bool forbiddenArts = true;
        public float forbiddenGrimoireWeight = 0.15f;
        public bool twofold = true;
        public bool rewriting = true;
        public bool silentCasting = true;
        public bool noh = true;
        public bool spiritEaters = true;
        public bool reinhard = true;
        public bool halibel = true;
        public bool cecilus = true;
        public bool miscArts = true;
        public bool wrathCantHurt = true;
        public bool undead = true;
        public bool undeadRaids = true;
        public bool greatDisaster = true;
        public bool undeadRise = true;
        public bool undeadReform = true;
        public bool parasites = true;
        public bool saintInherits = true;
        public bool shinobi = true;
        public bool shinobiPromotion = true;
        public bool shinobiAssassins = true;
        public bool wildSpirits = true;
        public bool evilSpirits = true;
        public bool lesserSpiritHealing = true;
        public bool overContract = true;
        public bool insectCage = true;
        public bool insectCannibalism = true;
        public bool insectAssassins = true;
        public bool oni = true;
        public bool oniFerocity = true;
        public bool hornSevering = true;
        public bool hornInfusion = true;
        public bool faJin = true;
        public bool soulTranscription = true;
        public bool spiritBloom = true;
        public bool nameSeversSpirits = true;
        public bool yinSeal = true;
        public bool dragonEyeAwakening = true;
        public bool curseSharing = true;
        public bool iceFreezing = true;
        public bool absoluteZeroSparesAllies = false;
        public bool iceBrandArts = true;
        public bool iceBrandInvent = true;
        public int iceSoldierMax = 7;
        public bool halfElfStigma = true;
        public bool recognitionRobe = true;
        public bool puck = true;
        public bool puckBeast = true;
        public bool puckBeastHostile = true;
        public int puckBeastHours = 8;
        public bool magicOverflow = true;
        public float overflowChance = 0.3f;
        public bool flowMethod = true;
        public int flowMinMelee = 10;
        public int flowSeconds = 60;
        public int flowMasterSeconds = 300;
        public bool colonyAutoCast = true;
        public bool flowAwakening = true;
        public bool odAging = true;
        public bool odMemory = true;
        public float odMemoryDays = 3f;
        public bool manaFlow = true;
        public bool psychopathNoHealing = true;
        public bool yangVariance = true;
        // World
        public float cultFrequency = 1f;
        public float witchbeastFrequency = 1f;
        public bool cultCarriesMiasma = true;
        public bool cultThrowsLagmite = true;
        public bool cultApparel = true;
        public float miasmaStrength = 1f;
        public bool miasmaWitchbeasts = true;
        public bool manaTrade = true;

        public bool SinEnabled(SinDef sin) => sin == null || !disabledSins.Contains(sin.defName);

        public override void ExposeData()
        {
            Scribe_Values.Look(ref littleKingMaxHosts, "littleKingMaxHosts", 8);
            Scribe_Values.Look(ref secondShiftMinOpinion, "secondShiftMinOpinion", 20);
            Scribe_Values.Look(ref heirTakesName, "heirTakesName", true);
            Scribe_Values.Look(ref handVisibility, "handVisibility", HandVisibility.Always);
            Scribe_Values.Look(ref fxLevel, "fxLevel", 2);
            Scribe_Values.Look(ref sfx, "sfx", true);
            Scribe_Values.Look(ref satchelOtherMods, "satchelOtherMods", true);
            Scribe_Values.Look(ref eatPermanence, "eatPermanence", EatPermanence.CurableBySerum);
            Scribe_Values.Look(ref eatFadeDays, "eatFadeDays", 15f);
            Scribe_Values.Look(ref overwriteMode, "overwriteMode", OverwriteMode.Soft);
            Scribe_Values.Look(ref overwriteFadeDays, "overwriteFadeDays", 5f);
            Scribe_Values.Look(ref overwriteRenames, "overwriteRenames", false);
            Scribe_Values.Look(ref overwriteRatio, "overwriteRatio", 1.35f);
            Scribe_Values.Look(ref refuseRatio, "refuseRatio", 2.2f);
            Scribe_Values.Look(ref aliasChance, "aliasChance", 0.15f);
            Scribe_Values.Look(ref daysToConfessName, "daysToConfessName", 2f);
            Scribe_Values.Look(ref lunarSlots, "lunarSlots", 2);
            Scribe_Values.Look(ref overeatingDefection, "overeatingDefection", true);
            Scribe_Values.Look(ref digestHours, "digestHours", 4f);
            Scribe_Values.Look(ref wrathDisasters, "wrathDisasters", true);
            Scribe_Values.Look(ref rbdEnabled, "rbdEnabled", true);
            Scribe_Values.Look(ref rbdInPermadeath, "rbdInPermadeath", true);
            Scribe_Values.Look(ref rbdCheckpointMinDays, "rbdCheckpointMinDays", 1f);
            Scribe_Values.Look(ref rbdCheckpointMaxDays, "rbdCheckpointMaxDays", 4f);
            Scribe_Values.Look(ref rbdXpCarry, "rbdXpCarry", 0.5f);
            Scribe_Values.Look(ref rbdReplay, "rbdReplay", true);
            Scribe_Values.Look(ref rbdSuppressNew, "rbdSuppressNew", true);
            Scribe_Values.Look(ref rbdAbsorb, "rbdAbsorb", true);
            Scribe_Values.Look(ref rbdResetChance, "rbdResetChance", 0.6f);
            Scribe_Values.Look(ref rbdListenerDeath, "rbdListenerDeath", 0.25f);
            Scribe_Values.Look(ref rbdMiasmaPerDeath, "rbdMiasmaPerDeath", 0.1f);
            Scribe_Values.Look(ref rbdCinematic, "rbdCinematic", true);
            Scribe_Values.Look(ref compatibility, "compatibility", true);
            Scribe_Values.Look(ref boxTraderChance, "boxTraderChance", 0.15f);
            Scribe_Values.Look(ref witchbeasts, "witchbeasts", true);
            Scribe_Values.Look(ref dragons, "dragons", true);
            Scribe_Values.Look(ref demihumansInFactions, "demihumansInFactions", true);
            Scribe_Values.Look(ref progression, "progression", true);
            Scribe_Values.Look(ref watchtower, "watchtower", true);
            Scribe_Values.Look(ref towerShaula, "towerShaula", true);
            Scribe_Values.Look(ref bookCinematic, "bookCinematic", true);
            Scribe_Values.Look(ref patchworkPieces, "patchworkPieces", 5);
            Scribe_Values.Look(ref patchworkPhantoms, "patchworkPhantoms", true);
            Scribe_Values.Look(ref purgeCoin, "purgeCoin", true);
            Scribe_Values.Look(ref natsukiNames, "natsukiNames", true);
            Scribe_Values.Look(ref lovelessDays, "lovelessDays", 10);
            Scribe_Values.Look(ref fiveObstacles, "fiveObstacles", true);
            Scribe_Values.Look(ref sanctuary, "sanctuary", true);
            Scribe_Values.Look(ref greatSpirits, "greatSpirits", true);
            Scribe_Values.Look(ref characterTraits, "characterTraits", true);
            Scribe_Values.Look(ref subaruExtras, "subaruExtras", true);
            Scribe_Values.Look(ref factorless, "factorless", true);
            Scribe_Values.Look(ref doorRate, "doorRate", 1f);
            Scribe_Values.Look(ref requests, "requests", true);
            Scribe_Values.Look(ref renown, "renown", true);
            Scribe_Values.Look(ref ledgerButton, "ledgerButton", true);
            Scribe_Values.Look(ref requestFrequency, "requestFrequency", 1f);
            Scribe_Values.Look(ref rbdFinishOff, "rbdFinishOff", true);
            Scribe_Values.Look(ref rbdFinishOffChance, "rbdFinishOffChance", 1f);
            Scribe_Values.Look(ref arc8, "arc8", true);
            Scribe_Values.Look(ref arc8Colossus, "arc8Colossus", true);
            Scribe_Values.Look(ref arc8StarCircle, "arc8StarCircle", true);
            Scribe_Values.Look(ref sideStories, "sideStories", true);
            Scribe_Values.Look(ref royalSelection, "royalSelection", true);
            Scribe_Values.Look(ref kugelschreiber, "kugelschreiber", true);
            Scribe_Values.Look(ref bloodlines, "bloodlines", true);
            Scribe_Values.Look(ref olShamakOrbs, "olShamakOrbs", true);
            Scribe_Values.Look(ref cultMembership, "cultMembership", true);
            Scribe_Values.Look(ref imperialSelection, "imperialSelection", true);
            Scribe_Values.Look(ref gusteko, "gustekoExp", true);
            Scribe_Values.Look(ref kararagi, "kararagiExp", true);
            Scribe_Values.Look(ref vollachia, "vollachiaExp", true);
            Scribe_Values.Look(ref nations, "nations", true);
            Scribe_Values.Look(ref nationDrift, "nationDrift", true);
            Scribe_Values.Look(ref animeCompat, "animeCompat", true);
            Scribe_Values.Look(ref obstaclesHours, "obstaclesHours", 24);
            Scribe_Values.Look(ref obstaclesDelayHours, "obstaclesDelayHours", 8);
            Scribe_Values.Look(ref displacement, "displacement", true);
            Scribe_Values.Look(ref possessCooldownDays, "possessCooldownDays", 10f);
            Scribe_Values.Look(ref ceCompat, "ceCompat", true);
            Scribe_Values.Look(ref ceSharpScale, "ceSharpScale", 12f);
            Scribe_Values.Look(ref ceBluntScale, "ceBluntScale", 30f);
            Scribe_Values.Look(ref earthBrandArts, "earthBrandArts", true);
            Scribe_Values.Look(ref possessHours, "possessHours", 2f);
            Scribe_Values.Look(ref possessStrain, "possessStrain", true);
            Scribe_Values.Look(ref shaulaSnipeSeconds, "shaulaSnipeSeconds", 8);
            Scribe_Values.Look(ref towerSnipeSeconds, "towerSnipeSeconds", 20);
            Scribe_Values.Look(ref towerMiasma, "towerMiasma", 1f);
            Scribe_Values.Look(ref progressionXp, "progressionXp", 1f);
            Scribe_Values.Look(ref spellPointCost, "spellPointCost", 1f);
            Scribe_Values.Look(ref progressionStartPoints, "progressionStartPoints", 1);
            Scribe_Values.Look(ref witchCult, "witchCult", true);
            Scribe_Values.Look(ref enemyMagic, "enemyMagic", true);
            Scribe_Values.Look(ref shaula, "shaula", true);
            Scribe_Values.Look(ref mana, "mana", true);
            Scribe_Values.Look(ref casterChance, "casterChance", 0.07f);
            Scribe_Values.Look(ref spiritUserChance, "spiritUserChance", 0.12f);
            Scribe_Values.Look(ref difficulty, "difficulty", 1f);
            Scribe_Values.Look(ref cultStrength, "cultStrength", 0.65f);
            Scribe_Values.Look(ref settingsVersion, "settingsVersion", 0);
            // Settings saved before 0.92 kept the old, far too common Gate default: bring an untouched value down.
            if (Scribe.mode == LoadSaveMode.LoadingVars && settingsVersion < 92)
            {
                if (Mathf.Abs(casterChance - 0.2f) < 0.001f) casterChance = 0.07f;
                settingsVersion = 92;
            }
            Scribe_Values.Look(ref manaPoisoning, "manaPoisoning", true);
            Scribe_Values.Look(ref miasma, "miasma", true);
            Scribe_Values.Look(ref dpChance, "dpChance", 0.03f);
            Scribe_Values.Look(ref curseChance, "curseChance", 0.015f);
            Scribe_Values.Look(ref grimoireTraderChance, "grimoireTraderChance", 0.25f);
            Scribe_Values.Look(ref grimoireLootChance, "grimoireLootChance", 0.03f);
            Scribe_Values.Look(ref wildWitchbeasts, "wildWitchbeasts", true);
            Scribe_Values.Look(ref rabbitCap, "rabbitCap", 100);
            Scribe_Values.Look(ref boxLootChance, "boxLootChance", 0.02f);
            Scribe_Values.Look(ref meteorTraderChance, "meteorTraderChance", 0.4f);
            Scribe_Values.Look(ref meteorLootChance, "meteorLootChance", 0.04f);
            Scribe_Values.Look(ref swordTraderChance, "swordTraderChance", 0.06f);
            Scribe_Values.Look(ref swordLootChance, "swordLootChance", 0.01f);
            Scribe_Values.Look(ref compatThreshold, "compatThreshold", 3f);
            Scribe_Values.Look(ref incompatStrainFactor, "incompatStrainFactor", 1.5f);
            Scribe_Values.Look(ref attunementRate, "attunementRate", 1f);
            Scribe_Values.Look(ref rbdSounds, "rbdSounds", true);
            Scribe_Values.Look(ref abilitySounds, "abilitySounds", true);
            Scribe_Values.Look(ref wrathDebtMultiplier, "wrathDebtMultiplier", 1f);
            Scribe_Values.Look(ref wrathLocalShare, "wrathLocalShare", 0.4f);
            Scribe_Values.Look(ref deathRestoresUndigested, "deathRestoresUndigested", true);
            Scribe_Values.Look(ref overeatingPaintsLovers, "overeatingPaintsLovers", true);
            Scribe_Values.Look(ref strainGainMultiplier, "strainGainMultiplier", 1f);
            Scribe_Values.Look(ref strainRecoveryMultiplier, "strainRecoveryMultiplier", 1f);
            Scribe_Values.Look(ref overflowBacklash, "overflowBacklash", true);
            Scribe_Values.Look(ref allowMultipleSins, "allowMultipleSins", true);
            Scribe_Values.Look(ref lettersOnGrant, "lettersOnGrant", true);
            Scribe_Collections.Look(ref disabledSins, "disabledSins", LookMode.Value);
            Scribe_Values.Look(ref manaRegenMultiplier, "manaRegenMultiplier", 1f);
            Scribe_Values.Look(ref spellCostMultiplier, "spellCostMultiplier", 1f);
            Scribe_Values.Look(ref spellDamageMultiplier, "spellDamageMultiplier", 1f);
            Scribe_Values.Look(ref practiceMultiplier, "practiceMultiplier", 1f);
            Scribe_Values.Look(ref compoundMagic, "compoundMagic", true);
            Scribe_Values.Look(ref spiritArts, "spiritArts", true);
            Scribe_Values.Look(ref forbiddenArts, "forbiddenArts", true);
            Scribe_Values.Look(ref forbiddenGrimoireWeight, "forbiddenGrimoireWeight", 0.15f);
            Scribe_Values.Look(ref twofold, "twofold", true);
            Scribe_Values.Look(ref rewriting, "rewriting", true);
            Scribe_Values.Look(ref silentCasting, "silentCasting", true);
            Scribe_Values.Look(ref noh, "noh", true);
            Scribe_Values.Look(ref spiritEaters, "spiritEaters", true);
            Scribe_Values.Look(ref reinhard, "reinhard", true);
            Scribe_Values.Look(ref halibel, "halibel", true);
            Scribe_Values.Look(ref cecilus, "cecilus", true);
            Scribe_Values.Look(ref miscArts, "miscArts", true);
            Scribe_Values.Look(ref wrathCantHurt, "wrathCantHurt", true);
            Scribe_Values.Look(ref undead, "undead", true);
            Scribe_Values.Look(ref undeadRaids, "undeadRaids", true);
            Scribe_Values.Look(ref greatDisaster, "greatDisaster", true);
            Scribe_Values.Look(ref undeadRise, "undeadRise", true);
            Scribe_Values.Look(ref undeadReform, "undeadReform", true);
            Scribe_Values.Look(ref parasites, "parasites", true);
            Scribe_Values.Look(ref saintInherits, "saintInherits", true);
            Scribe_Values.Look(ref shinobi, "shinobi", true);
            Scribe_Values.Look(ref shinobiPromotion, "shinobiPromotion", true);
            Scribe_Values.Look(ref shinobiAssassins, "shinobiAssassins", true);
            Scribe_Values.Look(ref wildSpirits, "wildSpirits", true);
            Scribe_Values.Look(ref evilSpirits, "evilSpirits", true);
            Scribe_Values.Look(ref lesserSpiritHealing, "lesserSpiritHealing", true);
            Scribe_Values.Look(ref overContract, "overContract", true);
            Scribe_Values.Look(ref insectCage, "insectCage", true);
            Scribe_Values.Look(ref insectCannibalism, "insectCannibalism", true);
            Scribe_Values.Look(ref insectAssassins, "insectAssassins", true);
            Scribe_Values.Look(ref oni, "oni", true);
            Scribe_Values.Look(ref oniFerocity, "oniFerocity", true);
            Scribe_Values.Look(ref hornSevering, "hornSevering", true);
            Scribe_Values.Look(ref hornInfusion, "hornInfusion", true);
            Scribe_Values.Look(ref faJin, "faJin", true);
            Scribe_Values.Look(ref soulTranscription, "soulTranscription", true);
            Scribe_Values.Look(ref spiritBloom, "spiritBloom", true);
            Scribe_Values.Look(ref nameSeversSpirits, "nameSeversSpirits", true);
            Scribe_Values.Look(ref yinSeal, "yinSeal", true);
            Scribe_Values.Look(ref dragonEyeAwakening, "dragonEyeAwakening", true);
            Scribe_Values.Look(ref curseSharing, "curseSharing", true);
            Scribe_Values.Look(ref iceFreezing, "iceFreezing", true);
            Scribe_Values.Look(ref absoluteZeroSparesAllies, "absoluteZeroSparesAllies", false);
            Scribe_Values.Look(ref iceBrandArts, "iceBrandArts", true);
            Scribe_Values.Look(ref iceBrandInvent, "iceBrandInvent", true);
            Scribe_Values.Look(ref iceSoldierMax, "iceSoldierMax", 7);
            Scribe_Values.Look(ref halfElfStigma, "halfElfStigma", true);
            Scribe_Values.Look(ref recognitionRobe, "recognitionRobe", true);
            Scribe_Values.Look(ref puck, "puck", true);
            Scribe_Values.Look(ref puckBeast, "puckBeast", true);
            Scribe_Values.Look(ref puckBeastHostile, "puckBeastHostile", true);
            Scribe_Values.Look(ref puckBeastHours, "puckBeastHours", 8);
            Scribe_Values.Look(ref magicOverflow, "magicOverflow", true);
            Scribe_Values.Look(ref overflowChance, "overflowChance", 0.3f);
            Scribe_Values.Look(ref flowMethod, "flowMethod", true);
            Scribe_Values.Look(ref flowMinMelee, "flowMinMelee", 10);
            Scribe_Values.Look(ref flowSeconds, "flowSeconds", 60);
            Scribe_Values.Look(ref flowMasterSeconds, "flowMasterSeconds", 300);
            Scribe_Values.Look(ref colonyAutoCast, "colonyAutoCast", true);
            Scribe_Values.Look(ref flowAwakening, "flowAwakening", true);
            Scribe_Values.Look(ref odAging, "odAging", true);
            Scribe_Values.Look(ref odMemory, "odMemory", true);
            Scribe_Values.Look(ref odMemoryDays, "odMemoryDays", 3f);
            Scribe_Values.Look(ref manaFlow, "manaFlow", true);
            Scribe_Values.Look(ref psychopathNoHealing, "psychopathNoHealing", true);
            Scribe_Values.Look(ref yangVariance, "yangVariance", true);
            Scribe_Values.Look(ref cultFrequency, "cultFrequency", 1f);
            Scribe_Values.Look(ref witchbeastFrequency, "witchbeastFrequency", 1f);
            Scribe_Values.Look(ref cultCarriesMiasma, "cultCarriesMiasma", true);
            Scribe_Values.Look(ref cultThrowsLagmite, "cultThrowsLagmite", true);
            Scribe_Values.Look(ref cultApparel, "cultApparel", true);
            Scribe_Values.Look(ref miasmaStrength, "miasmaStrength", 1f);
            Scribe_Values.Look(ref miasmaWitchbeasts, "miasmaWitchbeasts", true);
            Scribe_Values.Look(ref manaTrade, "manaTrade", true);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) disabledSins ??= new List<string>();
        }
    }

    public class RZMod : Mod
    {
        public static RZSettings Settings;

        public RZMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<RZSettings>();
            RZHarmony.Apply();
        }

        public override string SettingsCategory() => "Re:Zero — Authorities";

        public override void DoSettingsWindowContents(Rect inRect) => SettingsWindow.Draw(inRect, Settings);

        public override void WriteSettings()
        {
            base.WriteSettings();
            GluttonyUtility.ApplyCurability();
        }
    }
}
