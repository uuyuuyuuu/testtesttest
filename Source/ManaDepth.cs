using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The deeper workings of mana: what flows through a Gate keeps the body well; magic out of Od costs years; a broken
    // Gate still drinks mana in with no way to let it out (mana poisoning); Roswaal's Pseudo-Gate; Od that remembers the
    // body's shape for a while after a part is lost; anti-mana crystals and Evil Sealing Stones; glintstones.

    [DefOf]
    public static class RZ_ManaDepthDefOf
    {
        public static HediffDef RZ_ManaFlow;
        public static HediffDef RZ_ManaPoisoning;
        public static HediffDef RZ_Hexcel;
        public static AbilityDef RZ_VentMana;
        public static ThingDef RZ_Glintstone;
        static RZ_ManaDepthDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ManaDepthDefOf));
    }

    public static class ManaMods
    {
        public static bool Hexcel(Pawn p) => p.health.hediffSet.HasHediff(RZ_ManaDepthDefOf.RZ_Hexcel);

        public static float CapacityFactor(Pawn p) => p?.health?.hediffSet == null ? 1f : (Hexcel(p) ? 1.5f : 1f) * (HalfElf.Is(p) ? 1.5f : 1f) * Demihumans.ManaFactor(p) * Progression.CapacityFactor(p) * AnimeCompat.CapacityFactor(p);

        public static float RegenFactor(Pawn p)
        {
            if (p?.health?.hediffSet == null) return 1f;
            if (ManaFields.AntiMana(p)) return 0f;   // the crystal turns mana in the air colourless and still
            if (RZ_InsectDefOf.RZ_GateParasite != null && p.health.hediffSet.HasHediff(RZ_InsectDefOf.RZ_GateParasite)) return 0f;   // insects in the Gate eat it all
            // An oni's horn, out, draws mana from the air like a second Gate.
            return (Hexcel(p) ? 4f : 1f) * (Puck.Awake(p) ? 2f : 1f) * (Oni.HornOut(p) ? 3f : 1f) * RZMod.Settings.manaRegenMultiplier * Progression.RegenFactor(p) * AnimeCompat.RegenFactor(p);
        }

        public static float CostFactor(Pawn p) => (ManaFields.AntiMana(p) ? 2f : 1f) * (Hexcel(p) ? 0.6f : 1f) * (Puck.Awake(p) ? 0.75f : 1f) * (RamWand.Holds(p) ? 0.8f : 1f) * (Spirits.HoldsSphere(p) ? 0.7f : 1f) * MiscMagic.CostFactor(p) * (Sphinx.HoldsStaff(p) ? 0.85f : 1f) * RZMod.Settings.spellCostMultiplier * Progression.CostFactor(p) * AnimeCompat.CostFactor(p);

        /// <summary>Mana flowing freely through an open Gate keeps the body well. Toggled from the mana need.</summary>
        public static void UpdateFlow(Pawn p, Hediff_Gate g, float pct)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDepthDefOf.RZ_ManaFlow);
            bool flowing = RZMod.Settings.manaFlow && !g.broken && pct >= (h != null ? 0.45f : 0.5f) && !ManaFields.AntiMana(p);
            if (flowing && h == null) p.health.AddHediff(RZ_ManaDepthDefOf.RZ_ManaFlow);
            else if (!flowing && h != null) p.health.RemoveHediff(h);
        }

        /// <summary>A glintstone the pawn carries, if any.</summary>
        public static Thing Glintstone(Pawn p)
        {
            ThingOwner inv = p?.inventory?.innerContainer;
            if (inv != null)
                for (int i = 0; i < inv.Count; i++)
                    if (inv[i].def == RZ_ManaDepthDefOf.RZ_Glintstone) return inv[i];
            Thing carried = p?.carryTracker?.CarriedThing;
            return carried?.def == RZ_ManaDepthDefOf.RZ_Glintstone ? carried : null;
        }

        /// <summary>Short of mana: a carried glintstone pays for the spell instead, and shatters.</summary>
        public static bool ShatterGlintstone(Pawn p)
        {
            Thing g = Glintstone(p);
            if (g == null) return false;
            g.SplitOff(1).Destroy();
            if (p.Spawned)
            {
                MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_GlintShattered".Translate(), new Color(0.85f, 0.95f, 1f), 2f);
                if (FxManager.On) FxManager.Add(p.Map, new FxBurst { at = FxAnchor.Of(p), col = new Color(0.85f, 0.95f, 1f), radius = 0.7f, sparks = 14 });
            }
            return true;
        }
    }

    // ───────────────────────── Mana poisoning ─────────────────────────

    /// <summary>
    /// A broken Gate still drinks mana from the air, but nothing lets it out again. It builds up in the Od until the Od
    /// breaks down. A quasi-spirit contract carries the excess off; venting it into a stone, an anti-mana crystal, or a
    /// Pseudo-Gate all help.
    /// </summary>
    public static class ManaPoisoning
    {
        public const float PerHour = 0.025f / 24f;   // about forty days from nothing to death, left alone

        public static void Hourly(Hediff_Gate g)
        {
            Pawn p = g.pawn;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDepthDefOf.RZ_ManaPoisoning);
            bool relieved = g.spirits.Count > 0 || ManaFields.AntiMana(p);
            if (RZMod.Settings.manaPoisoning && !relieved && !p.Dead)
            {
                if (h == null) { h = HediffMaker.MakeHediff(RZ_ManaDepthDefOf.RZ_ManaPoisoning, p); h.Severity = 0.01f; p.health.AddHediff(h); }
                else h.Severity += PerHour;
            }
            else if (h != null) h.Severity -= PerHour * 4f;
            // While there's enough built up, they can bleed it into a stone.
            bool canVent = h != null && h.Severity >= 0.2f;
            bool hasVent = p.abilities?.GetAbility(RZ_ManaDepthDefOf.RZ_VentMana, true) != null;
            if (canVent && !hasVent) p.abilities?.GainAbility(RZ_ManaDepthDefOf.RZ_VentMana);
            else if (!canVent && hasVent) p.abilities.RemoveAbility(RZ_ManaDepthDefOf.RZ_VentMana);
        }
    }

    public class CompProperties_VentMana : CompProperties_AbilityEffect
    {
        public float relief = 0.2f;
        public CompProperties_VentMana() => compClass = typeof(CompAbilityEffect_VentMana);
    }

    /// <summary>Press the trapped mana out into a stone, slowly and painfully. What comes out is a magic stone.</summary>
    public class CompAbilityEffect_VentMana : CompAbilityEffect
    {
        public new CompProperties_VentMana Props => (CompProperties_VentMana)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDepthDefOf.RZ_ManaPoisoning);
            if (h == null) return;
            h.Severity -= Props.relief;
            if (p.Spawned) GenPlace.TryPlaceThing(ThingMaker.MakeThing(RZ_MeteorDefOf.RZ_MagicStone), p.Position, p.Map, ThingPlaceMode.Near);
            else p.inventory?.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_MeteorDefOf.RZ_MagicStone));
            p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 2f, 0f, -1f, p));
        }
    }

    // ───────────────────────── Pseudo-Gate ─────────────────────────

    /// <summary>
    /// Roswaal J. Mathers' research, finished by her grandson: a Gate built out of magic crystals and a glintstone, for
    /// someone whose own is dormant or broken. It's weak, and it never grows past the simplest spells, but it works, and
    /// it ends mana poisoning.
    /// </summary>
    public class Recipe_PseudoGate : Recipe_Surgery
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            if (!(thing is Pawn p) || !ManaUtility.Eligible(p) || !base.AvailableOnNow(thing, part)) return false;
            Hediff_Gate g = ManaUtility.GateOf(p);
            return g == null || g.broken;
        }

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)) return;
            Hediff_Gate g = ManaUtility.GateOf(pawn);
            if (g == null)
            {
                ManaUtility.MakeCaster(pawn, 1);
                g = ManaUtility.GateOf(pawn);
                if (g == null) return;
                g.aptitude = 1;
                g.quirks.Clear();
            }
            else
            {
                g.broken = false;
                g.damage = 0f;
                g.aptitude = 1;
                g.quirks.RemoveAll(q => q == GateQuirk.Wide || q == GateQuirk.Narrow);
            }
            if (!g.quirks.Contains(GateQuirk.Pseudo)) g.quirks.Add(GateQuirk.Pseudo);
            Hediff poison = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDepthDefOf.RZ_ManaPoisoning);
            if (poison != null) pawn.health.RemoveHediff(poison);
            if (pawn.abilities?.GetAbility(RZ_ManaDepthDefOf.RZ_VentMana, true) != null) pawn.abilities.RemoveAbility(RZ_ManaDepthDefOf.RZ_VentMana);
            pawn.needs?.AddOrRemoveNeedsAsAppropriate();
            g.RefreshSpells(false);
            if (billDoer != null && PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_PseudoGateDone".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.PositiveEvent);
        }
    }

    /// <summary>The Pseudo-Gate surgery goes on every humanlike race, not just baseline humans.</summary>
    [StaticConstructorOnStartup]
    public static class PseudoGateInjector
    {
        static PseudoGateInjector()
        {
            RecipeDef r = DefDatabase<RecipeDef>.GetNamedSilentFail("RZ_InstallPseudoGate");
            if (r == null) return;
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (d.race == null || !d.race.Humanlike || !d.race.IsFlesh) continue;
                d.recipes ??= new List<RecipeDef>();
                if (d.recipes.Contains(r)) continue;
                d.recipes.Add(r);
                AccessTools.Field(typeof(ThingDef), "allRecipesCached")?.SetValue(d, null);
            }
        }
    }

    // ───────────────────────── Od remembers the body ─────────────────────────

    public static class OdMemory
    {
        public const int Days = 3;

        /// <summary>
        /// The Od still remembers the body's shape for a few days after a part is lost, and healing magic can follow
        /// that memory and put it back. Returns how many parts came back.
        /// </summary>
        public static int Restore(Pawn p, int max)
        {
            if (max <= 0 || p?.health?.hediffSet == null || !RZMod.Settings.odMemory) return 0;
            int limit = Mathf.RoundToInt(RZMod.Settings.odMemoryDays * GenDate.TicksPerDay), done = 0;
            while (done < max)
            {
                // The outermost recent loss first (restoring an arm brings its hand back with it).
                Hediff_MissingPart h = p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                    .Where(m => m.Part != null && m.ageTicks < limit && (m.Part.parent == null || !p.health.hediffSet.PartIsMissing(m.Part.parent))
                                && m.Part.depth == BodyPartDepth.Outside && m.lastInjury != HediffDefOf.SurgicalCut)   // severed, not harvested
                    .OrderByDescending(m => m.Part.coverageAbsWithChildren)
                    .FirstOrDefault();
                if (h == null) break;
                p.health.RestorePart(h.Part);
                done++;
            }
            if (done > 0 && p.Spawned)
                MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_OdRemembered".Translate(), new Color(0.7f, 0.95f, 1f), 3f);
            return done;
        }
    }

    // ───────────────────────── Anti-mana crystals, Evil Sealing Stones ─────────────────────────

    public enum ManaFieldKind { AntiMana, Sealing }

    public class CompProperties_ManaField : CompProperties
    {
        public ManaFieldKind kind;
        public float radius = 7.9f;
        public CompProperties_ManaField() => compClass = typeof(CompManaField);
    }

    public class CompManaField : ThingComp
    {
        public CompProperties_ManaField Props => (CompProperties_ManaField)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            ManaFields.Of(parent.Map)?.Register(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            ManaFields.Of(map)?.Deregister(this);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            GenDraw.DrawRadiusRing(parent.Position, Props.radius);
        }
    }

    /// <summary>Where on a map mana is dampened (anti-mana crystals) or Authorities are sealed (Evil Sealing Stones).</summary>
    public class ManaFields : MapComponent
    {
        private readonly List<CompManaField> fields = new List<CompManaField>();

        public ManaFields(Map map) : base(map) { }

        public static ManaFields Of(Map map) => map?.GetComponent<ManaFields>();

        public void Register(CompManaField c) { if (!fields.Contains(c)) fields.Add(c); }
        public void Deregister(CompManaField c) => fields.Remove(c);

        private bool In(IntVec3 cell, ManaFieldKind kind)
        {
            for (int i = 0; i < fields.Count; i++)
            {
                CompManaField f = fields[i];
                if (f.Props.kind == kind && f.parent.Spawned && cell.InHorDistOf(f.parent.Position, f.Props.radius)) return true;
            }
            return false;
        }

        public static bool AntiMana(Pawn p)
        {
            if (p == null || !p.Spawned) return false;
            ManaFields m = Of(p.Map);
            return m != null && m.fields.Count > 0 && m.In(p.Position, ManaFieldKind.AntiMana);
        }

        public static bool Sealed(Pawn p)
        {
            if (p == null || !p.Spawned) return false;
            ManaFields m = Of(p.Map);
            return m != null && m.fields.Count > 0 && m.In(p.Position, ManaFieldKind.Sealing);
        }
    }

    /// <summary>Next to an Evil Sealing Stone, no Authority answers.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.GizmoDisabled))]
    public static class Patch_Ability_GizmoDisabled_Sealed
    {
        public static void Postfix(Ability __instance, ref bool __result, ref string reason)
        {
            if (__result || __instance?.pawn == null || !__instance.def.defName.StartsWith("RZ_")) return;
            // Inside someone else's EMT, no mana answers: no spells, no conjured ice.
            if ((__instance.def.HasModExtension<SpellInfo>() || __instance.def.comps?.Any(c => c is CompProperties_IceArt) == true) && NegationFields.Negated(__instance.pawn))
            {
                __result = true;
                reason = "RZ_ManaNegated".Translate();
                return;
            }
            if (!(ManaFields.Sealed(__instance.pawn) || MagicArts.OlShamakSealed(__instance.pawn)) || Compatibility.SourceOf(__instance.pawn, __instance.def) == null) return;
            __result = true;
            reason = "RZ_SealedReason".Translate();
        }
    }
}
