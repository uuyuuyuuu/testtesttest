using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The rest of the Unseen Hands' repertoire: a fist like a cannonball, a chop, a grab that ends in the ground, a rain
    // of blows, every hand joined into one, a cocoon of hands, the hands simply left out (everything comes faster),
    // and the web novel's Mental Contamination.

    [DefOf]
    public static class RZ_SlothArtsDefOf
    {
        public static HediffDef RZ_HandsManifest;
        public static HediffDef RZ_HandCocoon;
        public static HediffDef RZ_MindContamination;
        static RZ_SlothArtsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SlothArtsDefOf));
    }

    /// <summary>An ability comp the enemy AI should leave alone right now (a toggle that's already on, say).</summary>
    public interface IAIGuard
    {
        bool AISkip { get; }
    }

    public static class SlothArts
    {
        public const float ManifestWarmup = 0.4f, ManifestCooldown = 0.6f, ManifestCatch = 0.1f;

        private static HashSet<AbilityDef> arts;

        /// <summary>Is this one of the Sloth Authority's abilities (granted by any Sloth Witch Factor)?</summary>
        public static bool IsArt(AbilityDef def)
        {
            if (arts == null)
            {
                arts = new HashSet<AbilityDef>();
                foreach (GeneDef g in DefDatabase<GeneDef>.AllDefsListForReading)
                    if (g.abilities != null && g.GetModExtension<WitchFactorExtension>()?.sin?.defName == "RZ_Sloth")
                        arts.UnionWith(g.abilities);
            }
            return def != null && arts.Contains(def);
        }

        public static Hediff_HandsManifest Manifest(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_HandsManifest>();

        /// <summary>
        /// How many hands the bearer can bring out at once. Petelgeuse managed seven while pieces of the factor were out
        /// in his fingers; with them home, far more. Here: seven, and three more for each finger slot left empty.
        /// </summary>
        public static int HandCount(Pawn p)
        {
            string d = SlothUtility.SlothGene(p)?.defName ?? "";
            if (d.Contains("Providence")) return 1;   // Invisible Providence is one hand
            if (d.Contains("Crushing")) return 2;
            return 7 + 3 * Mathf.Max(0, 3 - SlothUtility.FingersOf(p).Count());
        }

        public static List<Pawn> HostilesNear(Pawn caster, IntVec3 at, float radius)
        {
            var list = new List<Pawn>();
            Map map = caster.Map;
            if (map == null) return list;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(at, map, radius, true))
                if (t is Pawn p && p != caster && !p.Dead && p.HostileTo(caster)) list.Add(p);
            return list;
        }

        /// <summary>
        /// Shove someone along the ground. A wall stops them (and hurts). They slide there rather than pop: the tweener
        /// carries their drawn position over.
        /// </summary>
        public static void Knockback(Pawn victim, Vector3 dir, int cells, Pawn caster, float wallDamage = 10f)
        {
            if (victim == null || !victim.Spawned || victim.Dead || cells <= 0) return;
            Map map = victim.Map;
            dir = FxMath.Flat(dir);
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            IntVec3 start = victim.Position, last = start;
            bool wall = false;
            for (int i = 1; i <= cells; i++)
            {
                IntVec3 c = (start.ToVector3Shifted() + dir * i).ToIntVec3();
                if (c == last) continue;
                if (!c.InBounds(map) || !c.Standable(map))
                {
                    wall = true;
                    Building b = c.InBounds(map) ? c.GetEdifice(map) : null;
                    if (b != null && b.def.useHitPoints && !b.Destroyed) b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 30f, 1f, -1f, caster));
                    break;
                }
                last = c;
            }
            if (last != start)
            {
                victim.Position = last;
                victim.Notify_Teleported(true, false);
            }
            if (wall && !victim.Dead) victim.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, wallDamage, 0f, -1f, caster));
        }

        public static void Stun(Pawn v, Pawn caster, int ticks)
        {
            if (ticks > 0 && v != null && !v.Dead && v.Spawned) v.stances?.stunner?.StunFor(ticks, caster, true, true, false);
        }

        public static string HandsText(Pawn p) => "RZ_HandsNow".Translate(HandCount(p));
    }

    // ───────────────────────── Fist, Chop, Slam ─────────────────────────

    public class CompProperties_SlothStrike : CompProperties_AbilityEffect
    {
        public string mode = "Fist";   // Fist, Chop, Slam
        public FloatRange damage = new FloatRange(16f, 22f);
        public float armorPenetration = 1f;
        public int knockback;
        public IntRange stunTicks = IntRange.Zero;
        public float splashRadius;
        public FloatRange splashDamage = new FloatRange(6f, 10f);
        public float dodgeFactor = 1f;
        public float strain = 0.08f;
        public float restCost;
        public CompProperties_SlothStrike() => compClass = typeof(CompAbilityEffect_SlothStrike);
    }

    public class CompAbilityEffect_SlothStrike : CompAbilityEffect
    {
        public new CompProperties_SlothStrike Props => (CompProperties_SlothStrike)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, c = parent.pawn;
            bool dodged = SlothUtility.TryDodge(v, Props.dodgeFactor);
            switch (Props.mode)
            {
                case "Chop":
                {
                    float t = SlothArtsFx.Chop(c, v, dodged);
                    if (!dodged) WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () => Chop(c, v));
                    break;
                }
                case "Slam":
                {
                    float t = SlothArtsFx.Grab(c, v, dodged);
                    if (!dodged) WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () => Slam(c, v));
                    break;
                }
                default:
                {
                    float t = SlothArtsFx.Punch(c, v, v.DrawPos);
                    if (!dodged) WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () => Punch(c, v));
                    break;
                }
            }
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
            SlothUtility.DrainRest(c, Props.restCost);
        }

        private void Punch(Pawn c, Pawn v)
        {
            if (v.Dead || !v.Spawned) return;
            Vector3 dir = FxMath.Flat(v.DrawPos - c.DrawPos);
            SlothArtsFx.Impact(v, dir, 1f);
            v.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, Props.armorPenetration, dir.AngleFlat(), c));
            SlothArts.Knockback(v, dir, Props.knockback, c);
            SlothArts.Stun(v, c, Props.stunTicks.RandomInRange);
        }

        private void Chop(Pawn c, Pawn v)
        {
            if (v.Dead || !v.Spawned) return;
            // The edge of the hand comes down on a limb.
            List<BodyPartRecord> limbs = v.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside)
                .Where(p => p.parent != null && p.def.tags != null && (p.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore)
                    || p.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment) || p.def.tags.Contains(BodyPartTagDefOf.MovingLimbCore)
                    || p.def.tags.Contains(BodyPartTagDefOf.MovingLimbSegment)))
                .ToList();
            BodyPartRecord part = limbs.Count > 0 ? limbs.RandomElement() : null;
            v.TakeDamage(new DamageInfo(DamageDefOf.Cut, Props.damage.RandomInRange, Props.armorPenetration, -1f, c, part));
            SlothArts.Stun(v, c, Props.stunTicks.RandomInRange);
        }

        private void Slam(Pawn c, Pawn v)
        {
            if (v.Dead || !v.Spawned) return;
            Map map = v.Map;
            IntVec3 at = v.Position;
            SlothArtsFx.SlamDown(c, v.DrawPos, Mathf.Max(1.2f, Props.splashRadius));
            v.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, Props.armorPenetration, -1f, c));
            SlothArts.Stun(v, c, Props.stunTicks.RandomInRange);
            if (Props.splashRadius > 0f && map != null)
                foreach (Pawn o in SlothArts.HostilesNear(c, at, Props.splashRadius))
                    if (o != v)
                    {
                        o.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.splashDamage.RandomInRange, 0.5f, -1f, c));
                        SlothArts.Stun(o, c, 45);
                    }
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null ? "RZ_DodgeChance".Translate((SlothUtility.DodgeChance(target.Pawn) * Props.dodgeFactor).ToStringPercent()) : null;

        public override string ExtraTooltipPart() => SlothUtility.CostText(Props.strain, Props.restCost);
    }

    // ───────────────────────── Barrage ─────────────────────────

    public class CompProperties_HandBarrage : CompProperties_AbilityEffect
    {
        public float radius = 3.9f;
        public FloatRange damage = new FloatRange(5f, 8f);
        public int extraHits = 4;
        public int maxHits = 20;
        public float strain = 0.2f;
        public float restCost;
        public CompProperties_HandBarrage() => compClass = typeof(CompAbilityEffect_HandBarrage);
    }

    /// <summary>Every hand the bearer has, punching down on an area one after another.</summary>
    public class CompAbilityEffect_HandBarrage : CompAbilityEffect
    {
        public new CompProperties_HandBarrage Props => (CompProperties_HandBarrage)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            IntVec3 center = target.Cell;
            List<Pawn> foes = SlothArts.HostilesNear(c, center, Props.radius);
            int hits = Mathf.Min(Props.maxHits, SlothArts.HandCount(c) + Props.extraHits);
            for (int k = 0; k < hits; k++)
            {
                Pawn v = foes.Count > 0 ? foes[k % foes.Count] : null;
                Vector3 at = v != null ? v.DrawPos : center.ToVector3Shifted() + FxMath.Dir(Rand.Range(0f, 360f)) * Rand.Range(0f, Props.radius * 0.8f);
                float t = SlothArtsFx.Punch(c, v, at, k, Mathf.Min(hits, 9), k * 0.085f, 0.75f);
                WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () =>
                {
                    if (v != null) SlothArtsFx.Impact(v, FxMath.Flat(v.DrawPos - c.DrawPos), 0.55f);
                    else if (Find.Maps.Contains(map)) SlothArtsFx.Impact(map, at, FxMath.Flat(at - c.DrawPos), 0.55f);
                    if (v == null || v.Dead || !v.Spawned || SlothUtility.TryDodge(v, 0.5f)) return;
                    v.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, 1f, -1f, c));
                    SlothArts.Stun(v, c, 25);
                });
            }
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
            SlothUtility.DrainRest(c, Props.restCost);
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override string ExtraTooltipPart() =>
            SlothArts.HandsText(parent.pawn) + "\n" + SlothUtility.CostText(Props.strain, Props.restCost);
    }

    // ───────────────────────── Joined Hands ─────────────────────────

    public class CompProperties_JoinedHands : CompProperties_AbilityEffect
    {
        public float range = 7.9f;
        public float angle = 110f;
        public FloatRange damage = new FloatRange(14f, 20f);
        public int knockback = 4;
        public IntRange stunTicks = new IntRange(90, 150);
        public float strain = 0.18f;
        public float restCost;
        public CompProperties_JoinedHands() => compClass = typeof(CompAbilityEffect_JoinedHands);
    }

    /// <summary>The hands fold into one enormous hand, and it sweeps everything in front of the bearer aside.</summary>
    public class CompAbilityEffect_JoinedHands : CompAbilityEffect
    {
        public new CompProperties_JoinedHands Props => (CompProperties_JoinedHands)props;

        private float Facing(LocalTargetInfo target)
        {
            Vector3 dir = FxMath.Flat(target.CenterVector3 - parent.pawn.DrawPos);
            return dir.sqrMagnitude < 0.01f ? parent.pawn.Rotation.AsAngle : dir.AngleFlat();
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            float face = Facing(target), half = Props.angle / 2f;
            // Sweep from the bearer's left to right (or the other way, now and then).
            float sgn = Rand.Bool ? 1f : -1f;
            float from = face - half * sgn, to = face + half * sgn;
            SlothArtsFx.Sweep(c, from, to, Props.range, SlothArts.HandCount(c), out float rise, out float sweep);
            foreach (Pawn v in SlothArts.HostilesNear(c, c.Position, Props.range))
            {
                Vector3 d = FxMath.Flat(v.DrawPos - c.DrawPos);
                float delta = Mathf.DeltaAngle(face, d.AngleFlat());
                if (Mathf.Abs(delta) > half + 8f) continue;
                float u = Mathf.Clamp01((delta * sgn + half) / Props.angle);
                Pawn victim = v;
                WitchFactorComponent.Instance?.After(SlothUtility.Ticks(rise + u * sweep), () =>
                {
                    if (victim.Dead || !victim.Spawned || SlothUtility.TryDodge(victim, 0.5f)) return;
                    // Knocked along the sweep and away.
                    Vector3 push = FxMath.Flat(victim.DrawPos - c.DrawPos).normalized + FxMath.Dir(face + 90f * sgn) * 0.8f;
                    SlothArtsFx.Impact(victim, push, 0.9f);
                    victim.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, 1f, push.AngleFlat(), c));
                    SlothArts.Knockback(victim, push, Props.knockback, c);
                    SlothArts.Stun(victim, c, Props.stunTicks.RandomInRange);
                });
            }
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
            SlothUtility.DrainRest(c, Props.restCost);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            float face = Facing(target), half = Props.angle / 2f;
            var cells = new List<IntVec3>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c.Position, Props.range, false))
                if (cell.InBounds(c.Map) && Mathf.Abs(Mathf.DeltaAngle(face, (cell - c.Position).ToVector3().AngleFlat())) <= half) cells.Add(cell);
            GenDraw.DrawFieldEdges(cells);
        }

        public override string ExtraTooltipPart() => SlothArts.HandsText(parent.pawn) + "\n" + SlothUtility.CostText(Props.strain, Props.restCost);
    }

    // ───────────────────────── Hand Cocoon ─────────────────────────

    public class CompProperties_HandCocoon : CompProperties_AbilityEffect
    {
        public int durationTicks = 1200;
        public int catches = 8;
        public float strain = 0.1f;
        public CompProperties_HandCocoon() => compClass = typeof(CompAbilityEffect_HandCocoon);
    }

    public class CompAbilityEffect_HandCocoon : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_HandCocoon Props => (CompProperties_HandCocoon)props;

        public bool AISkip => parent.pawn.health.hediffSet.GetFirstHediff<Hediff_HandCocoon>() != null;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff old = p.health.hediffSet.GetFirstHediff<Hediff_HandCocoon>();
            if (old != null) p.health.RemoveHediff(old);
            var h = (Hediff_HandCocoon)HediffMaker.MakeHediff(RZ_SlothArtsDefOf.RZ_HandCocoon, p);
            h.catches = Props.catches;
            h.hands = Mathf.Min(4, SlothArts.HandCount(p));
            HediffComp_Disappears gone = h.TryGetComp<HediffComp_Disappears>();
            if (gone != null) gone.ticksToDisappear = Props.durationTicks;
            p.health.AddHediff(h);
            WitchFactorUtility.AddStrain(p, Props.strain, SlothUtility.SlothGene(p));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>Hands wrapped around the bearer. Shots and blasts are caught (a few of them); blows land on hands first.</summary>
    public class Hediff_HandCocoon : HediffWithComps
    {
        public int catches = 8;
        public int hands = 2;

        public override string LabelInBrackets => catches.ToString();

        public bool TryAbsorb(DamageInfo dinfo)
        {
            if (catches <= 0 || dinfo.Def == null || !(dinfo.Def.isRanged || dinfo.Def.isExplosive)) return false;
            catches--;
            if (pawn.Spawned)
            {
                Vector3 from = dinfo.Instigator is Thing t && t.Spawned && t.Map == pawn.Map ? t.DrawPos : pawn.DrawPos + Vector3.forward;
                SlothArtsFx.CocoonCatch(pawn, from);
                if (Rand.Chance(0.5f)) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_Caught".Translate(), new Color(0.75f, 0.55f, 1f), 1.5f);
            }
            WitchFactorUtility.AddStrain(pawn, 0.01f, SlothUtility.SlothGene(pawn));
            if (catches <= 0) pawn.health.RemoveHediff(this);
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref catches, "catches", 8);
            Scribe_Values.Look(ref hands, "hands", 2);
        }
    }

    // ───────────────────────── Manifest Hands ─────────────────────────

    public class CompProperties_ManifestHands : CompProperties_AbilityEffect
    {
        public float strain = 0.03f;
        public CompProperties_ManifestHands() => compClass = typeof(CompAbilityEffect_ManifestHands);
    }

    /// <summary>Bring the hands out and leave them out, or put them away again.</summary>
    public class CompAbilityEffect_ManifestHands : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_ManifestHands Props => (CompProperties_ManifestHands)props;

        public bool AISkip => SlothArts.Manifest(parent.pawn) != null;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff_HandsManifest h = SlothArts.Manifest(p);
            if (h != null) { p.health.RemoveHediff(h); return; }
            h = (Hediff_HandsManifest)HediffMaker.MakeHediff(RZ_SlothArtsDefOf.RZ_HandsManifest, p);
            h.hands = SlothArts.HandCount(p);
            p.health.AddHediff(h);
            WitchFactorUtility.AddStrain(p, Props.strain, SlothUtility.SlothGene(p));
        }

        public override string ExtraTooltipPart() =>
            (SlothArts.Manifest(parent.pawn) != null ? "RZ_HandsAreOut".Translate() : SlothArts.HandsText(parent.pawn)) + "\n" +
            "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>
    /// The hands are out. Every Sloth art comes faster and recovers sooner, and more is caught out of the air. Strain
    /// stops easing while they're out, and past breaking point they go back in on their own.
    /// </summary>
    public class Hediff_HandsManifest : HediffWithComps
    {
        public int hands = 7;
        private const float StrainPerHour = 0.012f;

        public override string LabelInBrackets => hands.ToString();

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            if (pawn.Dead || pawn.Downed || SlothUtility.SlothGene(pawn) == null || WitchFactorUtility.GetStrain(pawn) > 0.92f)
            {
                if (pawn.Spawned && PawnUtility.ShouldSendNotificationAbout(pawn))
                    Messages.Message("RZ_HandsWithdrawn".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, false);
                pawn.health.RemoveHediff(this);
                return;
            }
            WitchFactorUtility.AddStrain(pawn, StrainPerHour * 250f / 2500f, SlothUtility.SlothGene(pawn));
            if (pawn.IsHashIntervalTick(2500, delta)) hands = SlothArts.HandCount(pawn);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref hands, "hands", 7);
        }
    }

    /// <summary>With the hands out, Sloth arts wind up in less than half the time.</summary>
    [HarmonyPatch(typeof(Verb), nameof(Verb.WarmupTime), MethodType.Getter)]
    public static class Patch_Verb_WarmupTime
    {
        public static void Postfix(Verb __instance, ref float __result)
        {
            if (!(__instance is Verb_CastAbility v) || v.ability?.pawn == null) return;
            if (SlothArts.IsArt(v.ability.def) && SlothArts.Manifest(v.ability.pawn) != null) __result *= SlothArts.ManifestWarmup;
        }
    }

    /// <summary>...and recover sooner.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityActivate_SlothCooldown
    {
        public static void Postfix(Ability __instance, bool __result)
        {
            if (!__result || __instance?.pawn == null || !SlothArts.IsArt(__instance.def)) return;
            if (__instance.CompOfType<CompAbilityEffect_ManifestHands>() != null || SlothArts.Manifest(__instance.pawn) == null) return;
            int left = __instance.CooldownTicksRemaining;
            if (left > 0) __instance.StartCooldown(Mathf.Max(1, Mathf.RoundToInt(left * SlothArts.ManifestCooldown)));
        }
    }

    // ───────────────────────── Mental Contamination ─────────────────────────

    public class CompProperties_MentalContamination : CompProperties_AbilityEffect
    {
        public float radius = 7.9f;
        public float breakChance = 0.35f;
        public float strain = 0.15f;
        public CompProperties_MentalContamination() => compClass = typeof(CompAbilityEffect_MentalContamination);
    }

    /// <summary>
    /// A black wave out of the bearer. Minds with no grounding in spiritual arts are flooded: hallucinations, voices,
    /// pain, eyes rolled back, foam at the mouth, sometimes madness. Anyone with a Gate or a Witch Factor shrugs most
    /// of it off. (From the web novel; cut from the light novel.)
    /// </summary>
    public class CompAbilityEffect_MentalContamination : CompAbilityEffect
    {
        public new CompProperties_MentalContamination Props => (CompProperties_MentalContamination)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            SlothArtsFx.MindWave(c, Props.radius);
            MentalStateDef mad = DefDatabase<MentalStateDef>.GetNamedSilentFail("Wander_Psychotic");
            foreach (Pawn v in SlothArts.HostilesNear(c, c.Position, Props.radius))
            {
                if (!v.RaceProps.Humanlike) continue;
                Pawn victim = v;
                float when = 0.1f + FxMath.Flat(v.DrawPos - c.DrawPos).magnitude / 9f;
                WitchFactorComponent.Instance?.After(SlothUtility.Ticks(when), () =>
                {
                    if (victim.Dead || !victim.Spawned) return;
                    bool resist = ManaUtility.GateOf(victim) != null || WitchFactorUtility.FactorsOf(victim).Any();
                    float sens = Mathf.Clamp(victim.GetStatValue(StatDefOf.PsychicSensitivity), 0f, 2f);
                    if (sens <= 0.01f) return;   // a mind that hears nothing can't be flooded
                    Hediff h = victim.health.hediffSet.GetFirstHediffOfDef(RZ_SlothArtsDefOf.RZ_MindContamination);
                    if (h == null) { h = HediffMaker.MakeHediff(RZ_SlothArtsDefOf.RZ_MindContamination, victim); victim.health.AddHediff(h); }
                    h.Severity = Mathf.Max(h.Severity, Mathf.Clamp((resist ? 0.25f : 0.6f) * sens, 0.15f, 1f));
                    SlothArtsFx.Contaminated(victim);
                    if (!resist && mad != null && !victim.InMentalState && Rand.Chance(Mathf.Clamp01(Props.breakChance * sens)))
                        victim.mindState?.mentalStateHandler?.TryStartMentalState(mad, "RZ_ContaminationReason".Translate(), true);
                });
            }
            WitchFactorUtility.AddStrain(c, Props.strain, SlothUtility.SlothGene(c));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }
}
