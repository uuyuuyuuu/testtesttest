using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Insect Cage Tribe of Vollachia. They take magical insects from the cave they call Abyss into their bodies,
    // the insect's Od merging with theirs, and fight with what the insects give them: purple thorns fired like spears
    // or grown into binding vines, six wings, a golden insect in the ribs that hollows out whatever they're aimed at,
    // black carapace gauntlets, red antennae snapped off and fired like cannonballs, blades of wind and bullets of light,
    // a white insect that lays an egg in an enemy's wound, Elcain's insects that burrow into a Gate and eat its mana.
    // The insects feed on mana, then on life; with neither, they eat their host from inside. More insects, more power,
    // and more risk of them turning on each other. A host of enough of them grows an organ all their own.
    //
    // Nobody outside the tribe knows what the insects really look like; here they show only in what they do.

    public enum InsectKind { Thorns, Vines, Wings, Ribs, Carapace, Antennae, WindBlades, LightBullets, EggLayer, ManaDevourer, CompoundEyes, Sickles }

    [DefOf]
    public static class RZ_InsectDefOf
    {
        public static GeneDef RZ_InsectCage;
        public static HediffDef RZ_Chrysalis;
        public static HediffDef RZ_InsectsFeeding;
        public static HediffDef RZ_InsectEgg;
        public static HediffDef RZ_GateParasite;
        public static AbilityDef RZ_InsectOrgan;
        public static ThingDef RZ_AbyssInsect;
        static RZ_InsectDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_InsectDefOf));
    }

    /// <summary>On an insect's HediffDef: which insect it is, and the ability it gives its host.</summary>
    public class InsectExt : DefModExtension
    {
        public InsectKind kind;
        public AbilityDef ability;
    }

    public static class Insects
    {
        public static readonly Color Purple = new Color(0.62f, 0.3f, 0.85f), Gold = new Color(1f, 0.82f, 0.3f), Red = new Color(0.9f, 0.2f, 0.2f);

        public static bool Tribe(Pawn p) => RZ_InsectDefOf.RZ_InsectCage != null && p?.genes?.HasActiveGene(RZ_InsectDefOf.RZ_InsectCage) == true;

        public static List<Hediff> Of(Pawn p) => p?.health?.hediffSet?.hediffs.Where(h => h.def.HasModExtension<InsectExt>()).ToList() ?? new List<Hediff>();

        public static bool Has(Pawn p, InsectKind k) => p?.health?.hediffSet?.hediffs.Any(h => h.def.GetModExtension<InsectExt>()?.kind == k) == true;

        public static HediffDef DefFor(InsectKind k) => DefDatabase<HediffDef>.AllDefsListForReading.FirstOrDefault(d => d.GetModExtension<InsectExt>()?.kind == k);

        /// <summary>The insects' abilities in step with the insects. Six or more grow the organ that belongs to none of them.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            List<Hediff> mine = Of(p);
            foreach (HediffDef d in DefDatabase<HediffDef>.AllDefsListForReading)
            {
                AbilityDef a = d.GetModExtension<InsectExt>()?.ability;
                if (a == null) continue;
                bool want = RZMod.Settings.insectCage && mine.Any(h => h.def == d);
                bool has = p.abilities.GetAbility(a, true) != null;
                if (want && !has) p.abilities.GainAbility(a);
                else if (!want && has) p.abilities.RemoveAbility(a);
            }
            AbilityDef organ = RZ_InsectDefOf.RZ_InsectOrgan;
            if (organ != null)
            {
                bool want = RZMod.Settings.insectCage && mine.Count >= 6;
                bool has = p.abilities.GetAbility(organ, true) != null;
                if (want && !has)
                {
                    p.abilities.GainAbility(organ);
                    if (PawnUtility.ShouldSendNotificationAbout(p)) Messages.Message("RZ_InsectOrganGrown".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent);
                }
                else if (!want && has) p.abilities.RemoveAbility(organ);
            }
        }

        public static void Give(Pawn p, InsectKind k)
        {
            HediffDef d = DefFor(k);
            if (d == null || Has(p, k)) return;
            p.health.AddHediff(d);
            Sync(p);
        }

        /// <summary>
        /// The insects need feeding for every use: mana first, then the host's own life (hunger). With neither, they
        /// eat the host from the inside.
        /// </summary>
        public static void Feed(Pawn p, float amount)
        {
            if (amount <= 0f) return;
            if (Tribe(p)) amount *= 0.7f;   // a vessel prepared from birth feeds them more easily
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g?.Need != null && !g.broken && g.Need.CurLevel >= amount) { g.Need.CurLevel -= amount; return; }
            Need_Food food = p.needs?.food;
            if (food != null && food.CurLevel >= amount * 1.5f) { food.CurLevel -= amount * 1.5f; return; }
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_InsectDefOf.RZ_InsectsFeeding) ?? p.health.AddHediff(RZ_InsectDefOf.RZ_InsectsFeeding);
            h.Severity = Mathf.Min(1f, h.Severity + amount * 0.5f);
        }

        /// <summary>An implanted egg burns, if its host is burned badly enough.</summary>
        public static void BurnEgg(Pawn victim, DamageInfo dinfo)
        {
            if (!IceMagic.IsHeat(dinfo.Def) || dinfo.Amount < 5f) return;
            Hediff egg = victim.health.hediffSet.GetFirstHediffOfDef(RZ_InsectDefOf.RZ_InsectEgg);
            if (egg == null) return;
            egg.Severity -= 0.35f;
            if (egg.Severity <= 0.01f) { victim.health.RemoveHediff(egg); Messages.Message("RZ_EggBurned".Translate(victim.Named("PAWN")), victim, MessageTypeDefOf.PositiveEvent, false); }
        }
    }

    /// <summary>
    /// An insect living in its host. Every few hours of a host carrying three or more, there's a chance two of them
    /// fight: pain, and something inside torn. A tribe-born vessel suffers it far less often.
    /// </summary>
    public class Hediff_Insect : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead || !RZMod.Settings.insectCannibalism) return;
            List<Hediff> all = Insects.Of(pawn);
            if (all.Count < 3 || all[0] != this) return;   // only one of them rolls for the whole host
            float chance = (all.Count - 2) * 0.004f * (Insects.Tribe(pawn) ? 0.35f : 1f);
            if (!Rand.Chance(chance)) return;
            BodyPartRecord organ = pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside).RandomElementWithFallback();
            var d = new DamageInfo(DamageDefOf.Cut, Rand.Range(4f, 9f), 1f, -1f, null, organ);
            d.SetIgnoreArmor(true);
            pawn.TakeDamage(d);
            if (PawnUtility.ShouldSendNotificationAbout(pawn)) Messages.Message("RZ_InsectsFought".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent, false);
        }
    }

    /// <summary>Starved insects eating their host from inside. It eases as they're fed again; badly, it tears at organs.</summary>
    public class Hediff_InsectsFeeding : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead) return;
            Hediff_Gate g = ManaUtility.GateOf(pawn);
            bool fed = (g?.Need != null && g.Need.CurLevelPercentage > 0.3f) || (pawn.needs?.food?.CurLevelPercentage ?? 0f) > 0.4f;
            Severity += fed ? -0.08f : 0.02f;
            if (Severity <= 0.01f) { pawn.health.RemoveHediff(this); return; }
            if (Severity > 0.6f && Rand.Chance(0.3f))
            {
                BodyPartRecord organ = pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside).RandomElementWithFallback();
                var d = new DamageInfo(DamageDefOf.Bite, 3f, 1f, -1f, null, organ);
                d.SetIgnoreArmor(true);
                pawn.TakeDamage(d);
            }
        }
    }

    /// <summary>
    /// Taking in an insect: three days and nights in a chrysalis while the insect tests its vessel. It accepts it, or
    /// it dissolves and eats it. A body prepared from birth by the tribe is far likelier to be accepted, but every extra
    /// insect makes it harder.
    /// </summary>
    public class Hediff_Chrysalis : HediffWithComps
    {
        public InsectKind kind;

        public override string LabelInBrackets => ("RZ_Insect_" + kind).Translate();

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.Dead || ageTicks < GenDate.TicksPerDay * 3) return;
            int have = Insects.Of(pawn).Count;
            float chance = Insects.Tribe(pawn) ? 0.92f - 0.07f * have : 0.3f - 0.08f * have;
            if (pawn.story?.traits?.HasTrait(TraitDef.Named("Tough")) == true) chance += 0.1f;
            chance = Mathf.Clamp(chance, 0.05f, 0.97f);
            pawn.health.RemoveHediff(this);
            if (Rand.Chance(chance))
            {
                Insects.Give(pawn, kind);
                if (PawnUtility.ShouldSendNotificationAbout(pawn))
                    Find.LetterStack.ReceiveLetter("RZ_InsectAcceptedLabel".Translate(), "RZ_InsectAccepted".Translate(pawn.Named("PAWN"), ("RZ_Insect_" + kind).Translate()), LetterDefOf.PositiveEvent, pawn);
                return;
            }
            // Rejected: the insect dissolves its vessel. A tribe-born body sometimes survives it, without the insect.
            if (Insects.Tribe(pawn) && Rand.Chance(0.5f))
            {
                HealthUtility.AdjustSeverity(pawn, HediffDefOf.BloodLoss, 0.4f);
                if (PawnUtility.ShouldSendNotificationAbout(pawn))
                    Find.LetterStack.ReceiveLetter("RZ_InsectRejectedLabel".Translate(), "RZ_InsectRejectedSurvived".Translate(pawn.Named("PAWN")), LetterDefOf.NegativeEvent, pawn);
                return;
            }
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Find.LetterStack.ReceiveLetter("RZ_InsectRejectedLabel".Translate(), "RZ_InsectRejectedDied".Translate(pawn.Named("PAWN")), LetterDefOf.Death, pawn);
            pawn.Kill(null);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref kind, "kind");
        }
    }

    /// <summary>
    /// An insect's egg laid in a wound. It hatches and transfigures its host: most bodies can't take it and die in
    /// agony; a tribe-born one may adapt and keep the insect. Healing magic closes the wound but can't stop it. Fire
    /// on the host can burn it out.
    /// </summary>
    public class Hediff_InsectEgg : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead) return;
            Severity += ageTicks < GenDate.TicksPerHour * 6 ? 0.01f : 0.07f;
            if (Severity < 1f) return;
            pawn.health.RemoveHediff(this);
            if (Insects.Tribe(pawn) && Rand.Chance(0.5f))
            {
                InsectKind k = ((InsectKind[])System.Enum.GetValues(typeof(InsectKind))).Where(x => !Insects.Has(pawn, x)).RandomElementWithFallback(InsectKind.Thorns);
                Insects.Give(pawn, k);
                Messages.Message("RZ_EggAdapted".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent);
                return;
            }
            Messages.Message("RZ_EggTransfigured".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent);
            pawn.Kill(null);
        }
    }

    /// <summary>Elcain's insects: they burrow into a Gate and eat its mana, and nothing more gets in while they're there.</summary>
    public class Hediff_GateParasite : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(60, delta)) return;
            Need_Mana n = ManaUtility.GateOf(pawn)?.Need;
            if (n != null) n.CurLevel = Mathf.Max(0f, n.CurLevel - 0.02f);
        }
    }

    public class Projectile_ManaLeech : Projectile_Spell
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            base.Impact(hitThing, blockedByShield);
            if (hitThing is Pawn p && !p.Dead && ManaUtility.GateOf(p) != null && RZ_InsectDefOf.RZ_GateParasite != null)
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_InsectDefOf.RZ_GateParasite) ?? p.health.AddHediff(RZ_InsectDefOf.RZ_GateParasite);
                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            }
        }
    }

    /// <summary>The antenna, snapped off and fired: it hits like a cannonball and throws its target back.</summary>
    public class Projectile_Antenna : Projectile_Spell
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Vector3 dir = (destination - origin).normalized;
            Thing by = launcher;
            base.Impact(hitThing, blockedByShield);
            if (hitThing is Pawn p && !p.Dead && p.Spawned) SlothArts.Knockback(p, dir, 4, by as Pawn);
        }
    }

    public class CompProperties_InsectArt : CompProperties_AbilityEffect
    {
        public InsectKind kind;
        public float nourish = 0.1f;
        public float burden;          // body strain (the ribs)
        public float selfHarm;        // pain of tearing something off (the antennae)
        public float radius = 2.9f;
        public bool organ;
        public CompProperties_InsectArt() => compClass = typeof(CompAbilityEffect_InsectArt);
    }

    /// <summary>
    /// One insect's power, used. Its cost is paid by feeding the insects. Most of the attack itself is a projectile or a
    /// ray in a sibling comp; this does what's special about each.
    /// </summary>
    public class CompAbilityEffect_InsectArt : CompAbilityEffect
    {
        public new CompProperties_InsectArt Props => (CompProperties_InsectArt)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (Props.kind == InsectKind.Wings && !Props.organ && (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))) return false;
            if (Props.kind == InsectKind.EggLayer && !Props.organ && (target.Pawn == null || !target.Pawn.health.hediffSet.hediffs.Any(h => h is Hediff_Injury) || target.Pawn.health.hediffSet.HasHediff(RZ_InsectDefOf.RZ_InsectEgg)))
            {
                if (throwMessages) Messages.Message("RZ_EggNeedsWound".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.organ) GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);
            else if (Props.kind == InsectKind.Vines) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Insects.Feed(c, Props.nourish);
            if (Props.burden > 0f) DivineProtections.Burden(c, Props.burden, DPBurden.Body);
            if (Props.selfHarm > 0f)
            {
                BodyPartRecord shoulder = c.health.hediffSet.GetNotMissingParts().Where(x => x.def.defName == "Shoulder").RandomElementWithFallback();
                c.TakeDamage(new DamageInfo(DamageDefOf.Cut, Props.selfHarm, 1f, -1f, null, shoulder));
            }
            if (Props.organ) { Organ(c, map); return; }
            switch (Props.kind)
            {
                case InsectKind.Vines: Vines(c, map, target.Cell); break;
                case InsectKind.Wings:
                    JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
                    if (FxManager.On && c.ParentHolder is Thing flyer && flyer.Spawned) FxManager.Add(flyer.Map, new FxInsectWings { flyer = flyer });
                    break;
                case InsectKind.Ribs:
                    if (FxManager.On) FxManager.Add(map, new FxRibs { pawn = c, dir = FxMath.Flat(target.CenterVector3 - c.DrawPos).normalized });
                    break;
                case InsectKind.EggLayer:
                {
                    Pawn t = target.Pawn;
                    t.health.AddHediff(RZ_InsectDefOf.RZ_InsectEgg);
                    t.TakeDamage(new DamageInfo(DamageDefOf.Stab, 4f, 0.5f, -1f, c));
                    break;
                }
            }
        }

        /// <summary>Thorns on vines, thrown out over everyone in the area and holding them fast. Something huge breaks free sooner, and tearing them hurts the insect.</summary>
        private void Vines(Pawn c, Map map, IntVec3 at)
        {
            foreach (Pawn p in IceMagic.HostilesNear(c, at, Props.radius))
            {
                int ticks = Mathf.RoundToInt(300 / Mathf.Max(1f, Mathf.Sqrt(p.BodySize)));
                p.stances?.stunner?.StunFor(ticks, c, true, true, false);
                p.TakeDamage(new DamageInfo(DamageDefOf.Stab, 4f, 0.3f, -1f, c));
                if (p.BodySize >= 3f) c.TakeDamage(new DamageInfo(DamageDefOf.Cut, 3f, 1f, -1f, null));
                if (FxManager.On) FxManager.Add(map, new FxBeam { from = FxAnchor.Of(c), to = FxAnchor.Of(p), col = new Color(0.45f, 0.6f, 0.3f), width = 0.18f, jagged = 0.6f, life = 1.2f, impact = false });
            }
        }

        /// <summary>The organ the insects grew together: the chest opens, and the shockwave turns warriors to red mist.</summary>
        private void Organ(Pawn c, Map map)
        {
            foreach (Pawn p in IceMagic.HostilesNear(c, c.Position, Props.radius))
            {
                BodyPartRecord inside = p.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside).RandomElementWithFallback();
                var d = new DamageInfo(DamageDefOf.Blunt, 34f, 1f, -1f, c, inside);
                d.SetIgnoreArmor(true);
                p.TakeDamage(d);
                if (!p.Dead) { SlothArts.Knockback(p, p.DrawPos - c.DrawPos, 3, c); p.stances?.stunner?.StunFor(180, c, true, true, false); }
            }
            FxManager.Shake(3f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = c.DrawPos, col = Insects.Red, radius = Props.radius, count = 3 });
                FxManager.Add(map, new FxBurst { at = c.DrawPos, col = Insects.Red, radius = Props.radius * 0.6f, sparks = 30, smoke = new Color(0.6f, 0.05f, 0.08f, 0.6f) });
            }
        }
    }

    // ───────────────────────── Taking an insect in ─────────────────────────

    /// <summary>An insect from Abyss, which kind it is decided when it's found.</summary>
    public class CompAbyssInsect : ThingComp
    {
        public InsectKind kind;
        private bool rolled;

        public override void PostPostMake()
        {
            base.PostPostMake();
            if (rolled) return;
            kind = ((InsectKind[])System.Enum.GetValues(typeof(InsectKind))).RandomElement();
            rolled = true;
        }

        public override string TransformLabel(string label) => label + " (" + ("RZ_Insect_" + kind).Translate() + ")";

        public override string CompInspectStringExtra() => ("RZ_InsectDesc_" + kind).Translate();

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref rolled, "rolled");
        }
    }

    public class CompProperties_TakeInsect : CompProperties_UseEffect
    {
        public CompProperties_TakeInsect() => compClass = typeof(CompUseEffect_TakeInsect);
    }

    public class CompUseEffect_TakeInsect : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!RZMod.Settings.insectCage) return "RZ_Disabled".Translate();
            if (p.ageTracker.AgeBiologicalYears < 12) return "RZ_InsectTooYoung".Translate();
            if (p.health.hediffSet.HasHediff(RZ_InsectDefOf.RZ_Chrysalis)) return "RZ_InsectAlreadyPupa".Translate();
            CompAbyssInsect ins = parent.TryGetComp<CompAbyssInsect>();
            if (ins != null && Insects.Has(p, ins.kind)) return "RZ_InsectAlreadyHas".Translate();
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            var h = (Hediff_Chrysalis)HediffMaker.MakeHediff(RZ_InsectDefOf.RZ_Chrysalis, usedBy);
            h.kind = parent.TryGetComp<CompAbyssInsect>()?.kind ?? InsectKind.Thorns;
            usedBy.health.AddHediff(h);
            Messages.Message("RZ_ChrysalisBegins".Translate(usedBy.Named("PAWN")), usedBy, MessageTypeDefOf.NeutralEvent);
        }
    }

    // ───────────────────────── Assassins ─────────────────────────

    /// <summary>
    /// Insect Cage assassins, hired out of Vollachia: a small, deadly group, each carrying one to three insects (and
    /// now and then a veteran with five).
    /// </summary>
    public class IncidentWorker_InsectAssassins : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => RZMod.Settings.insectCage && RZMod.Settings.insectAssassins && parms.target is Map;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
            if (f == null || !f.def.humanlikeFaction) return false;
            parms.faction = f;
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            parms.points = Mathf.Max(200f, parms.points * 0.55f);
            parms.forced = true;
            var before = new HashSet<Pawn>(map.mapPawns.SpawnedPawnsInFaction(f));
            if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) return false;
            var kinds = (InsectKind[])System.Enum.GetValues(typeof(InsectKind));
            foreach (Pawn p in map.mapPawns.SpawnedPawnsInFaction(f).Where(p => !before.Contains(p) && p.RaceProps.Humanlike).ToList())
            {
                if (p.genes != null && !Insects.Tribe(p)) p.genes.AddGene(RZ_InsectDefOf.RZ_InsectCage, true);
                int n = Rand.Chance(0.12f) ? 5 : Rand.RangeInclusive(1, 3);
                foreach (InsectKind k in kinds.InRandomOrder().Take(n)) Insects.Give(p, k);
            }
            Find.LetterStack.ReceiveLetter("RZ_InsectAssassinsLabel".Translate(), "RZ_InsectAssassins".Translate(f.Name), LetterDefOf.ThreatBig, new LookTargets(map.mapPawns.SpawnedPawnsInFaction(f).Where(p => !before.Contains(p))));
            return true;
        }
    }

    // ───────────────────────── Effects ─────────────────────────

    /// <summary>Six wings, long and veined, beating too fast to see: in and out of view.</summary>
    public class FxInsectWings : FxEffect
    {
        public Thing flyer;
        public override bool Done => flyer == null || flyer.Destroyed || !flyer.Spawned;
        public FxInsectWings() { life = 6f; }

        public override void Draw(FxDraw d, float age)
        {
            if (Done) return;
            InsectFx.Wings(d, flyer.DrawPos, age, 1f);
        }
    }

    /// <summary>The ribs opening out of the chest toward the target, golden, and closing again.</summary>
    public class FxRibs : FxEffect
    {
        public Pawn pawn;
        public Vector3 dir = Vector3.forward;
        private static readonly List<Vector3> pts = new List<Vector3>(6);
        private static readonly List<float> w = new List<float>(6);

        public FxRibs() { life = 1.1f; }

        public override void Draw(FxDraw d, float age)
        {
            if (pawn == null || !pawn.Spawned) return;
            float open = FxMath.Pulse(age / life, 0f, 1f);
            Vector3 c = pawn.DrawPos;
            Vector3 side = FxMath.Perp(dir);
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 4; k++)
                {
                    pts.Clear(); w.Clear();
                    for (int i = 0; i < 5; i++)
                    {
                        float t = i / 4f;
                        Vector3 p = c + side * s * (0.12f + 0.55f * open * Mathf.Sin(t * Mathf.PI * 0.9f)) + dir * (0.1f + t * 0.7f * open) + Vector3.forward * (0.25f - k * 0.12f);
                        pts.Add(p); w.Add(0.06f * (1f - t * 0.6f));
                    }
                    d.Ribbon(FxMats.ShadeHard, new Color(0.95f, 0.85f, 0.6f, open), pts, w, 0.2f, 0.8f, 0.0035f);
                }
            d.Sprite(FxMats.Glow, FxMath.A(Insects.Gold, open), c + dir * 0.5f, 1.4f * open, 0f, 0.0036f);
        }
    }

    public static class InsectFx
    {
        private static readonly List<Vector3> rim = new List<Vector3>(8);

        /// <summary>Six long, veined, iridescent wings, three a side, blurring as they beat.</summary>
        public static void Wings(FxDraw d, Vector3 at, float clock, float alpha)
        {
            Vector3 root = at + Vector3.forward * 0.2f;
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 3; k++)
                {
                    float beat = Mathf.Sin(clock * 40f + k * 1.3f) * 12f;
                    float a = s * (40f + k * 32f + beat);
                    Vector3 dir = FxMath.Dir(a), perp = FxMath.Perp(dir);
                    float len = 1.2f - k * 0.15f;
                    rim.Clear();
                    rim.Add(root + perp * 0.04f);
                    rim.Add(root + dir * len * 0.5f + perp * 0.16f);
                    rim.Add(root + dir * len);
                    rim.Add(root + dir * len * 0.55f - perp * 0.12f);
                    rim.Add(root - perp * 0.04f);
                    Color iri = Color.Lerp(new Color(0.6f, 0.9f, 0.85f), new Color(0.85f, 0.6f, 0.95f), 0.5f + 0.5f * Mathf.Sin(clock * 3f + k));
                    d.Fan(FxMats.Shade, FxMath.A(iri, 0.35f * alpha), root + dir * len * 0.45f, rim, 0.0006f + k * 0.00002f);
                    d.Quad(FxMats.Streak, FxMath.A(new Color(0.3f, 0.25f, 0.35f), 0.6f * alpha), root + dir * len * 0.5f, 0.02f, len, a, 0.00065f);
                }
        }

        /// <summary>What shows of the insects on a host: purple thorns along the forearms, black carapace on the hands, red antennae at the shoulders, compound eyes.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_InsectDefOf.RZ_InsectCage == null || !p.RaceProps.Humanlike || !p.Drafted) return;
            Vector3 c = p.DrawPos;
            if (Insects.Has(p, InsectKind.Antennae))
                for (int s = -1; s <= 1; s += 2)
                    d.Quad(FxMats.Streak, new Color(0.85f, 0.15f, 0.15f, 0.9f), c + new Vector3(s * 0.28f, 0f, 0.38f), 0.05f, 0.38f, s * 25f, 0.0042f);
            if (Insects.Has(p, InsectKind.CompoundEyes) && p.Rotation != Rot4.North)
                for (int s = -1; s <= 1; s += 2)
                    d.Sprite(FxMats.Glow, new Color(0.9f, 0.4f, 0.9f, 0.6f), c + new Vector3(s * 0.07f, 0f, 0.32f), 0.12f, 0f, 0.0043f);
        }
    }
}
