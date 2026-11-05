using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using RimWorld.Planet;

namespace ReZeroAuthorities
{
    // Dragonkin: a race a dragon made of itself, human in shape. Long-lived, horned, clawed, keen-nosed and far
    // stronger than people. Each is bound to the dragon that made them and can step into its husk and drive it.
    //  - The Divine lineage (Volcanica's, like Clind): lightning from the feet and horns, and power kept behind
    //    self-imposed shackles. Loosen the second and the lightning becomes a dragon's defence; loosen the third and
    //    their blows go through even Volcanica's reverse scale.
    //  - The Cloud lineage (Mezoreia's, like Madelyn): wind gathered on the claws, a body hot enough to boil snow,
    //    a bloodhound's nose, and the bond to command lesser dragons (a whole flock of flying dragons, if called).
    // The Flying Winged Blade, a boomerang heavier than anyone but a dragonkin can throw, comes back to the hand.

    public class DragonLineageExt : DefModExtension
    {
        public ThingDef dragon;
    }

    public static class Dragonkin
    {
        public static readonly Color Lightning = new Color(0.78f, 0.86f, 1f);
        public static readonly Color Wind = new Color(0.85f, 0.95f, 1f);

        public static bool Is(Pawn p) => RZ_DragonDefOf.RZ_Dragonkin != null && p?.genes?.HasActiveGene(RZ_DragonDefOf.RZ_Dragonkin) == true;
        public static bool Divine(Pawn p) => RZ_DragonDefOf.RZ_Lineage_Divine != null && p?.genes?.HasActiveGene(RZ_DragonDefOf.RZ_Lineage_Divine) == true;
        public static bool Cloud(Pawn p) => RZ_DragonDefOf.RZ_Lineage_Cloud != null && p?.genes?.HasActiveGene(RZ_DragonDefOf.RZ_Lineage_Cloud) == true;

        public static ThingDef DragonOf(Pawn p)
        {
            if (p?.genes == null) return null;
            foreach (Gene g in p.genes.GenesListForReading)
                if (g.Active && g.def.GetModExtension<DragonLineageExt>()?.dragon is ThingDef d) return d;
            return null;
        }

        public static Hediff_Shackles ShacklesOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Shackles>();
        public static int Stage(Pawn p) => ShacklesOf(p)?.Stage ?? 1;
        public static float Power(Pawn p) => Stage(p) >= 3 ? 2f : Stage(p) == 2 ? 1.5f : 1f;

        public static bool PiercesScales(Pawn by) => by != null && Stage(by) >= 3 && ShacklesOf(by) != null;

        /// <summary>Damage hook: the lightning mantle takes hits until it's spent; a dragonkin's heat shrugs off cold.</summary>
        public static bool OnDamage(Pawn victim, ref DamageInfo d)
        {
            HediffSet set = victim.health.hediffSet;
            Hediff_LightningMantle m = set.GetFirstHediff<Hediff_LightningMantle>();
            if (m != null && m.Absorb(d)) return true;
            if (RZ_DragonDefOf.RZ_BodyHeat != null && set.HasHediff(RZ_DragonDefOf.RZ_BodyHeat) && d.Def != null &&
                (d.Def == DamageDefOf.Frostbite || d.Def.defName.Contains("Ice") || d.Def.defName.Contains("Frost") || d.Def.defName.Contains("Cold")))
                d.SetAmount(d.Amount * 0.25f);
            return false;
        }

        /// <summary>Every few seconds: the nose finds what's hiding nearby; body heat boils off the snow underfoot.</summary>
        public static void Track(Pawn p)
        {
            if (!RZMod.Settings.dragons || !Is(p)) return;
            if (Cloud(p) && p.Spawned && !p.Downed) Crusch.Unveil(p, 14.9f);
            if (p.Spawned && RZ_DragonDefOf.RZ_BodyHeat != null && p.health.hediffSet.HasHediff(RZ_DragonDefOf.RZ_BodyHeat))
                foreach (IntVec3 c in GenRadial.RadialCellsAround(p.Position, 2.9f, true))
                    if (c.InBounds(p.Map) && p.Map.snowGrid.GetDepth(c) > 0f) p.Map.snowGrid.SetDepth(c, 0f);
        }

        /// <summary>Every dragonkin has a body to match and a dragon; the Divine lineage has its shackles.</summary>
        public static void Sync(Pawn p)
        {
            if (p.health?.hediffSet == null || p.Dead) return;
            Hediff body = RZ_DragonDefOf.RZ_DragonkinBody != null ? p.health.hediffSet.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_DragonkinBody) : null;
            if (!Is(p))
            {
                if (body != null) p.health.RemoveHediff(body);
                return;
            }
            if (body == null && RZ_DragonDefOf.RZ_DragonkinBody != null) p.health.AddHediff(RZ_DragonDefOf.RZ_DragonkinBody);
            if (DragonOf(p) == null)
            {
                Gene base_ = p.genes.GetGene(RZ_DragonDefOf.RZ_Dragonkin);
                GeneDef lineage = Rand.Bool ? RZ_DragonDefOf.RZ_Lineage_Divine : RZ_DragonDefOf.RZ_Lineage_Cloud;
                if (lineage != null) p.genes.AddGene(lineage, base_ != null && p.genes.IsXenogene(base_));
            }
            if (Divine(p) && RZ_DragonDefOf.RZ_Shackles != null && !p.health.hediffSet.HasHediff(RZ_DragonDefOf.RZ_Shackles))
                p.health.AddHediff(RZ_DragonDefOf.RZ_Shackles).Severity = 1f;
        }

        public static void OnDeath(Pawn p)
        {
            // A dragonkin's death kills its dragon's spirit too: what's left is only instinct.
            ThingDef d = DragonOf(p);
            if (d == null || !Is(p) || Dragons.Slain(d)) return;
            if (p.Faction == Faction.OfPlayerSilentFail || p.IsColonist)
                Find.LetterStack.ReceiveLetter("RZ_DragonOrphanLabel".Translate(), "RZ_DragonOrphan".Translate(p.Named("PAWN"), d.label.Named("DRAGON")), LetterDefOf.NegativeEvent, new TargetInfo(p.PositionHeld, p.MapHeld));
            DragonWorld.Of?.orphaned.AddDistinct(d);
        }

        // ───── The flock ─────

        public static List<Pawn> Flock(Pawn caster)
        {
            var list = new List<Pawn>();
            if (caster?.Map == null) return list;
            IReadOnlyList<Pawn> all = caster.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
                if (all[i].health?.hediffSet?.GetFirstHediff<Hediff_FlockBound>()?.caster == caster) list.Add(all[i]);
            return list;
        }

        private static Texture2D iconAttack, iconFollow, iconRelease;

        public static IEnumerable<Gizmo> Gizmos(Pawn caster)
        {
            if (caster?.Map == null || !Cloud(caster)) yield break;
            List<Pawn> mine = Flock(caster);
            if (mine.Count == 0) yield break;
            iconAttack ??= ContentFinder<Texture2D>.Get("ReZero/Spells/FlockAttack");
            iconFollow ??= ContentFinder<Texture2D>.Get("ReZero/Spells/FlockFollow");
            iconRelease ??= ContentFinder<Texture2D>.Get("ReZero/Spells/FlockRelease");
            yield return new Command_Target
            {
                defaultLabel = "RZ_FlockAttack".Translate(mine.Count),
                defaultDesc = "RZ_FlockAttackDesc".Translate(),
                icon = iconAttack,
                targetingParams = new TargetingParameters { canTargetLocations = true, canTargetPawns = true, canTargetBuildings = false },
                action = t => Order(caster, t.Pawn != null && t.Pawn.HostileTo(caster) ? IceOrder.Attack : IceOrder.Hold, t),
            };
            yield return new Command_Action
            {
                defaultLabel = "RZ_FlockFollow".Translate(),
                defaultDesc = "RZ_FlockFollowDesc".Translate(),
                icon = iconFollow,
                action = () => Order(caster, IceOrder.Follow, LocalTargetInfo.Invalid),
            };
            yield return new Command_Action
            {
                defaultLabel = "RZ_FlockRelease".Translate(),
                defaultDesc = "RZ_FlockReleaseDesc".Translate(),
                icon = iconRelease,
                action = () => { foreach (Pawn s in Flock(caster)) Dragons.FlyAway(s); },
            };
        }

        public static void Order(Pawn caster, IceOrder order, LocalTargetInfo target)
        {
            foreach (Pawn s in Flock(caster))
            {
                Hediff_FlockBound b = s.health.hediffSet.GetFirstHediff<Hediff_FlockBound>();
                b.order = order;
                b.hold = order == IceOrder.Hold ? target.Cell : IntVec3.Invalid;
                b.target = order == IceOrder.Attack ? target.Pawn : null;
                s.jobs?.EndCurrentJob(JobCondition.InterruptForced);
            }
        }
    }

    // ───────────────────────── Genes ─────────────────────────

    /// <summary>The dragonkin body. If no lineage came with it, one is chosen: every dragonkin has a dragon.</summary>
    public class Gene_Dragonkin : Gene
    {
        public override void PostAdd()
        {
            base.PostAdd();
            Pawn p = pawn;
            Gene self = this;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p?.genes == null || p.Dead || !p.genes.GenesListForReading.Contains(self)) return;
                if (RZ_DragonDefOf.RZ_DragonkinBody != null && !p.health.hediffSet.HasHediff(RZ_DragonDefOf.RZ_DragonkinBody)) p.health.AddHediff(RZ_DragonDefOf.RZ_DragonkinBody);
                if (Dragonkin.DragonOf(p) == null)
                {
                    GeneDef lineage = Rand.Bool ? RZ_DragonDefOf.RZ_Lineage_Divine : RZ_DragonDefOf.RZ_Lineage_Cloud;
                    if (lineage != null) p.genes.AddGene(lineage, p.genes.IsXenogene(self));
                }
            });
        }

        public override void PostRemove()
        {
            base.PostRemove();
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                Hediff h = p?.health?.hediffSet?.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_DragonkinBody);
                if (h != null) p.health.RemoveHediff(h);
            });
        }
    }

    /// <summary>The Divine lineage keeps its power behind shackles.</summary>
    public class Gene_DragonLineage : Gene
    {
        public override void PostAdd()
        {
            base.PostAdd();
            if (def != RZ_DragonDefOf.RZ_Lineage_Divine) return;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p?.health != null && !p.Dead && RZ_DragonDefOf.RZ_Shackles != null && !p.health.hediffSet.HasHediff(RZ_DragonDefOf.RZ_Shackles))
                    p.health.AddHediff(RZ_DragonDefOf.RZ_Shackles).Severity = 1f;
            });
        }

        public override void PostRemove()
        {
            base.PostRemove();
            Pawn p = pawn;
            if (def != RZ_DragonDefOf.RZ_Lineage_Divine) return;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                Hediff h = p?.health?.hediffSet?.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_Shackles);
                if (h != null) p.health.RemoveHediff(h);
            });
        }
    }

    // ───────────────────────── Hediffs ─────────────────────────

    /// <summary>Severity 1, 2 or 3: how many shackles are off. The third can't be kept off for long.</summary>
    public class Hediff_Shackles : HediffWithComps
    {
        public int thirdSince = -1;
        public int Stage => Mathf.Clamp(Mathf.RoundToInt(Severity), 1, 3);

        public void Set(int stage)
        {
            Severity = stage;
            thirdSince = stage >= 3 ? Find.TickManager.TicksGame : -1;
            if (!pawn.Spawned) return;
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, ("RZ_ShackleStage" + stage).Translate(), Dragonkin.Lightning, 2.5f);
            if (FxManager.On && stage > 1)
            {
                FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = Dragonkin.Lightning, radius = 2f + stage, count = stage });
                for (int k = 0; k < 2 + stage * 2; k++)
                    FxManager.Add(pawn.Map, new FxBeam { from = pawn.DrawPos, to = pawn.DrawPos + FxMath.Dir(Rand.Range(0f, 360f)) * Rand.Range(1f, 2f + stage), col = Dragonkin.Lightning, width = 0.06f, jagged = 0.6f, life = 0.25f, impact = false, delay = k * 0.03f });
            }
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Stage >= 3 && thirdSince > 0 && pawn.IsHashIntervalTick(60, delta) && Find.TickManager.TicksGame - thirdSince > 2500) Set(2);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref thirdSince, "thirdSince", -1);
        }
    }

    /// <summary>Lightning wrapped around the body: blows and spells break on it until it's spent.</summary>
    public class Hediff_LightningMantle : HediffWithComps
    {
        public float pool;
        private int lastFx;
        protected virtual Color Col => Dragonkin.Lightning;

        public bool Absorb(DamageInfo d)
        {
            if (pool <= 0f || d.Amount <= 0f) return false;
            pool -= d.Amount;
            int now = Find.TickManager.TicksGame;
            if (pawn.Spawned && FxManager.On && now - lastFx > 10)
            {
                lastFx = now;
                FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = Col, radius = 0.6f, sparks = 10, smoke = new Color(0, 0, 0, 0) });
            }
            if (pool <= 0f)
            {
                if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_MantleSpent".Translate(), Col, 2f);
                WitchFactorComponent.Instance?.Defer(() => { if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this); });
            }
            return true;
        }

        public override string LabelInBrackets => Mathf.CeilToInt(pool).ToString();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref pool, "pool");
        }
    }

    /// <summary>Called by a Cloud dragonkin: a flying dragon that follows them, and flies off when its day is up.</summary>
    public class Hediff_FlockBound : Hediff_Summoned
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            if (caster == null || caster.Dead || ageTicks > 60000) Dragons.FlyAway(pawn);
        }
    }

    // ───────────────────────── Arts ─────────────────────────

    public enum KinArt { LightningStep, ThunderKick, LightningMantle, Shackles, SoulPerception, WindStrike, BodyHeat, DragonCommand, CallFlock, Possess, Release, TakeWing }

    public class CompProperties_KinArt : CompProperties_AbilityEffect
    {
        public KinArt art;
        public CompProperties_KinArt() => compClass = typeof(CompAbilityEffect_KinArt);
    }

    public class CompAbilityEffect_KinArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_KinArt Props => (CompProperties_KinArt)props;

        public bool AISkip => Props.art == KinArt.Possess || Props.art == KinArt.Release || Props.art == KinArt.Shackles || Props.art == KinArt.SoulPerception
                              || Props.art == KinArt.DragonCommand || Props.art == KinArt.BodyHeat || Props.art == KinArt.TakeWing || Props.art == KinArt.LightningStep || Props.art == KinArt.CallFlock;

        public override bool GizmoDisabled(out string reason)
        {
            Pawn c = parent.pawn;
            if (Props.art == KinArt.Possess)
            {
                ThingDef d = Dragonkin.DragonOf(c);
                if (d == null) { reason = "RZ_NoDragon".Translate(); return true; }
                if (Dragons.Slain(d)) { reason = "RZ_DragonGone".Translate(d.label); return true; }
                if (Possession.Of(c) != null) { reason = "RZ_AlreadyPossessing".Translate(); return true; }
                Pawn h = Dragons.Husk(d, false);
                if (h != null && h.Spawned && h.Map != c.Map) { reason = "RZ_HuskElsewhere".Translate(d.label); return true; }
                if (h != null && Dragons.InUse(h)) { reason = "RZ_HuskInUse".Translate(d.label); return true; }
            }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn;
            switch (Props.art)
            {
                case KinArt.LightningStep:
                case KinArt.TakeWing:
                    if (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map)) return false;
                    break;
                case KinArt.ThunderKick:
                case KinArt.SoulPerception:
                    if (target.Pawn == null || target.Pawn == c) return false;
                    break;
                case KinArt.DragonCommand:
                    if (!Dragons.IsLesserDragon(target.Pawn) || target.Pawn.Dead)
                    {
                        if (throwMessages) Messages.Message("RZ_NotLesserDragon".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float pow = Dragonkin.Power(c);
            switch (Props.art)
            {
                case KinArt.LightningStep:
                {
                    // Lightning from the soles: a crack, and they're already there. Anyone in the way is struck.
                    Vector3 from = c.DrawPos, to = target.Cell.ToVector3Shifted();
                    Vector3 dir = FxMath.Flat(to - from);
                    float len = dir.magnitude;
                    foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
                    {
                        if (p == c || p.Dead || !p.HostileTo(c)) continue;
                        Vector3 rel = FxMath.Flat(p.DrawPos - from);
                        float s = len > 0.01f ? Vector3.Dot(rel, dir / len) : 0f;
                        if (s < 0f || s > len || (rel - dir / Mathf.Max(0.01f, len) * s).magnitude > 1.4f) continue;
                        p.TakeDamage(new DamageInfo(RZ_DragonDefOf.RZ_DragonLightning, 14f * pow, 0.4f, -1f, c));
                        if (!p.Dead) p.stances?.stunner?.StunFor(60, c, true, true, false);
                    }
                    c.Position = target.Cell;
                    c.Notify_Teleported(true, false);
                    if (FxManager.On)
                    {
                        FxManager.Add(map, new FxBeam { from = from, to = to, col = Dragonkin.Lightning, width = 0.22f, jagged = 0.9f, life = 0.4f });
                        FxManager.Add(map, new FxBeam { from = from, to = to, col = Color.white, width = 0.08f, jagged = 0.9f, life = 0.3f, impact = false });
                        FxManager.Add(map, new FxBurst { at = to, col = Dragonkin.Lightning, radius = 0.9f, sparks = 14 });
                    }
                    FxManager.Shake(1f);
                    break;
                }
                case KinArt.ThunderKick:
                {
                    // One kick knocked Volcanica's head down.
                    Pawn t = target.Pawn;
                    t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 22f * pow, 0.5f, -1f, c));
                    if (!t.Dead) t.TakeDamage(new DamageInfo(RZ_DragonDefOf.RZ_DragonLightning, 12f * pow, 0.6f, -1f, c));
                    if (!t.Dead)
                    {
                        bool big = Dragons.IsTrueDragon(t) || t.BodySize >= 3f;
                        t.stances?.stunner?.StunFor(big ? 240 : 120, c, true, true, false);
                        if (big) MoteMaker.ThrowText(t.DrawPos, map, "RZ_KnockedDown".Translate(), Dragonkin.Lightning, 2.5f);
                        else SlothArts.Knockback(t, t.DrawPos - c.DrawPos, 3, c);
                    }
                    if (FxManager.On)
                    {
                        FxManager.Add(map, new FxImpact { at = t.DrawPos, col = Dragonkin.Lightning, size = 1.2f });
                        FxManager.Add(map, new FxBeam { from = c.DrawPos + new Vector3(0, 0, 0.4f), to = t.DrawPos, col = Dragonkin.Lightning, width = 0.12f, jagged = 0.8f, life = 0.3f });
                    }
                    FxManager.Shake(2f);
                    break;
                }
                case KinArt.LightningMantle:
                {
                    Hediff old = c.health.hediffSet.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_LightningMantle);
                    if (old != null) c.health.RemoveHediff(old);
                    var m = (Hediff_LightningMantle)c.health.AddHediff(RZ_DragonDefOf.RZ_LightningMantle);
                    m.pool = 60f * pow;
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = Dragonkin.Lightning, radius = 1.8f, count = 2 });
                    break;
                }
                case KinArt.Shackles:
                {
                    Hediff_Shackles s = Dragonkin.ShacklesOf(c) ?? (Hediff_Shackles)c.health.AddHediff(RZ_DragonDefOf.RZ_Shackles);
                    s.Set(s.Stage >= 3 ? 1 : s.Stage + 1);
                    break;
                }
                case KinArt.SoulPerception:
                {
                    Pawn t = target.Pawn;
                    Crusch.Unveil(t, 1.5f);
                    var bits = new List<string>();
                    foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(t)) bits.Add(f.def.label);
                    foreach (Trait tr in DivineProtections.Held(t)) bits.Add(tr.LabelCap);
                    string about = bits.Count > 0 ? string.Join(", ", bits) : "RZ_SoulPlain".Translate().ToString();
                    string purity = WitchFactorUtility.FactorsOf(t).Any() ? "RZ_SoulReeks".Translate().ToString() : "RZ_SoulClean".Translate().ToString();
                    Find.LetterStack.ReceiveLetter("RZ_SoulPerceptionLabel".Translate(t.LabelShortCap), "RZ_SoulPerception".Translate(c.Named("PAWN"), t.Named("TARGET"), about, purity), LetterDefOf.NeutralEvent, t);
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = FxAnchor.Of(t), radius = 1f, col = Dragonkin.Lightning, life = 1.4f });
                    break;
                }
                case KinArt.WindStrike:
                {
                    // Wind gathered on the claws, flung out with the swipe. Strong enough to send Emilia bouncing.
                    Vector3 from = c.DrawPos;
                    Vector3 dir = FxMath.Flat(target.CenterVector3 - from).normalized;
                    Pawn first = null;
                    for (float s = 1f; s <= 14.9f && first == null; s += 0.5f)
                    {
                        IntVec3 cell = (from + dir * s).ToIntVec3();
                        if (!cell.InBounds(map) || cell.Impassable(map)) break;
                        first = cell.GetFirstPawn(map);
                        if (first != null && (first == c || !first.HostileTo(c))) first = null;
                    }
                    Vector3 end = first?.DrawPos ?? from + dir * 14.9f;
                    if (first != null)
                    {
                        first.TakeDamage(new DamageInfo(DamageDefOf.Cut, 24f, 0.4f, -1f, c));
                        if (!first.Dead) { SlothArts.Knockback(first, dir, 3, c); first.stances?.stunner?.StunFor(60, c, true, true, false); }
                    }
                    if (FxManager.On)
                    {
                        FxManager.Add(map, new FxSlash { at = from + dir * 0.8f, dir = dir, radius = 1.3f, arc = 120f, travel = (end - from).magnitude, col = Dragonkin.Wind, life = 0.45f });
                        FxManager.Add(map, new FxWindBlade { from = from, to = end, life = 0.35f });
                        FxManager.Add(map, new FxQuakeCracks { at = end, radius = 1.6f, life = 1f });
                    }
                    break;
                }
                case KinArt.BodyHeat:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_BodyHeat);
                    if (h != null) c.health.RemoveHediff(h);
                    else
                    {
                        c.health.AddHediff(RZ_DragonDefOf.RZ_BodyHeat);
                        if (FxManager.On) FxManager.Add(map, new FxMist { at = c.DrawPos, radius = 1.6f, col = new Color(1f, 0.95f, 0.9f, 0.45f), puffs = 10 });
                    }
                    break;
                }
                case KinArt.DragonCommand:
                {
                    Pawn t = target.Pawn;
                    t.mindState?.mentalStateHandler?.Reset();
                    if (t.Faction != c.Faction)
                    {
                        if (c.Faction == Faction.OfPlayerSilentFail && t.Faction == null) InteractionWorker_RecruitAttempt.DoRecruit(c, t, true);
                        else t.SetFaction(c.Faction);
                    }
                    if (t.Faction == c.Faction && c.relations != null && t.relations != null && !c.relations.DirectRelationExists(PawnRelationDefOf.Bond, t))
                        c.relations.AddDirectRelation(PawnRelationDefOf.Bond, t);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_DragonHeeds".Translate(), Dragonkin.Wind, 2.5f);
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = FxAnchor.Of(t), col = Dragonkin.Wind, width = 0.08f, chain = false, life = 0.6f, impact = false });
                    break;
                }
                case KinArt.CallFlock:
                {
                    PawnKindDef k = RZ_DragonKindDefOf.RZ_FlyingDragonBound;
                    if (k == null) break;
                    int n = 3 + (Rand.Chance(0.5f) ? 1 : 0);
                    for (int i = 0; i < n; i++)
                    {
                        IntVec3 at = CellFinder.RandomClosewalkCellNear(c.Position, map, 5);
                        Pawn b = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, c.Faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                        GenSpawn.Spawn(b, at, map);
                        var bound = (Hediff_FlockBound)(b.health.hediffSet.GetFirstHediff<Hediff_FlockBound>() ?? b.health.AddHediff(RZ_DragonDefOf.RZ_FlockBound));
                        bound.caster = c;
                        if (FxManager.On)
                        {
                            FxManager.Add(map, new FxWaves { at = b.DrawPos, col = Dragonkin.Wind, radius = 2.2f, count = 2, delay = i * 0.12f });
                            FxManager.Add(map, new FxMist { at = b.DrawPos, radius = 1.5f, col = new Color(0.92f, 0.94f, 0.97f, 0.5f), delay = i * 0.12f });
                        }
                    }
                    Messages.Message("RZ_FlockArrives".Translate(c.Named("PAWN")), c, MessageTypeDefOf.PositiveEvent, false);
                    break;
                }
                case KinArt.Possess:
                    Possession.Begin(c);
                    // Driving a dragon's body is no small thing: it takes days to be ready to do it again.
                    if (Possession.Of(c) != null) parent.StartCooldown(Mathf.RoundToInt(Mathf.Max(0.1f, RZMod.Settings.possessCooldownDays) * GenDate.TicksPerDay));
                    break;
                case KinArt.Release:
                    Possession.Of(c)?.Release(true);
                    break;
                case KinArt.TakeWing:
                    // Dragons fly on mana; the wings only steady them.
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.9f, 0.95f, 1f), radius = 3f, count = 2 });
                    JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
                    break;
            }
        }
    }

    // ───────────────────────── Possession ─────────────────────────

    /// <summary>
    /// A dragonkin steps into its dragon's husk. In game terms they become the dragon: its body, its scales and halo,
    /// its breath. If the husk was here it's taken up; if not, it comes down from above the clouds. A husk someone else
    /// has taken can only be won back once its Heart Stone is exposed. When they step out, a husk taken from here is
    /// left standing; one called down goes back up.
    /// </summary>
    public static class Possession
    {
        public static Hediff_Possessing Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Possessing>();

        public static void Begin(Pawn c)
        {
            ThingDef d = Dragonkin.DragonOf(c);
            if (d == null || Of(c) != null) return;
            Pawn husk = Dragons.Husk(d, true);
            if (husk == null) return;
            bool fromMap = false;
            if (husk.Spawned)
            {
                if (husk.Map != c.Map) return;
                bool usurped = husk.InAggroMentalState || (husk.Faction != null && husk.Faction != c.Faction);
                if (usurped && Dragons.HideOf(husk)?.Exposed != true)
                {
                    Messages.Message("RZ_HuskUsurped".Translate(husk.Named("PAWN")), husk, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                if (usurped) Messages.Message("RZ_HuskReclaimed".Translate(c.Named("PAWN"), husk.Named("DRAGON")), c, MessageTypeDefOf.PositiveEvent, false);
                fromMap = true;
                if (FxManager.On) FxManager.Add(husk.Map, new FxBeam { from = c.DrawPos, to = husk.DrawPos, col = Dragonkin.Lightning, width = 0.2f, life = 0.6f, impact = false });
                husk.mindState?.mentalStateHandler?.Reset();
                husk.jobs?.StopAll();
                CompDragon comp = husk.TryGetComp<CompDragon>();
                if (comp != null) comp.leaveAt = -1;
                if (husk.Position.InBounds(c.Map) && husk.Position.Standable(c.Map)) { c.Position = husk.Position; c.Notify_Teleported(true, false); }
                husk.DeSpawn();
                Find.WorldPawns.PassToWorld(husk, PawnDiscardDecideMode.KeepForever);
            }
            var h = (Hediff_Possessing)HediffMaker.MakeHediff(RZ_DragonDefOf.RZ_Possessing, c);
            h.dragon = d;
            h.husk = husk;
            h.fromMap = fromMap;
            c.health.AddHediff(h);
            HediffComp_Disappears gone = h.TryGetComp<HediffComp_Disappears>();
            if (gone != null) gone.ticksToDisappear = Mathf.Max(600, Mathf.RoundToInt(RZMod.Settings.possessHours * GenDate.TicksPerHour));
            if (c.Spawned && FxManager.On)
            {
                Color col = Dragons.Ext(d)?.breath ?? Color.white;
                FxManager.Add(c.Map, new FxWaves { at = c.DrawPos, col = col, radius = 5f, count = 3 });
                FxManager.Add(c.Map, new FxMist { at = c.DrawPos, radius = 3f, col = new Color(0.9f, 0.92f, 0.96f, 0.5f), puffs = 16 });
            }
            FxManager.Shake(2.5f);
        }
    }

    public class Hediff_Possessing : HediffWithComps
    {
        public ThingDef dragon;
        public Pawn husk;
        public bool fromMap;
        public Thing stowed;
        private bool released;
        private Graphic graphic;

        public Graphic Graphic
        {
            get
            {
                if (graphic == null)
                {
                    DragonExt e = Dragons.Ext(dragon);
                    graphic = GraphicDatabase.Get<Graphic_Multi>(e?.texPath ?? "Things/ReZero/Dragon/Volcanica", ShaderDatabase.Cutout, Vector2.one * (e?.drawSize ?? 6f) * 0.8f, Color.white);
                }
                return graphic;
            }
        }

        public override string LabelInBrackets => husk?.LabelShortCap ?? dragon?.label;

        private IEnumerable<AbilityDef> Arts()
        {
            DragonExt e = Dragons.Ext(dragon);
            if (e != null)
                foreach (DragonArt a in e.arts)
                {
                    AbilityDef ab = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_DA_" + a);
                    if (ab != null) yield return ab;
                }
            AbilityDef w = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_DA_TakeWing");
            if (w != null) yield return w;
            AbilityDef r = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_DA_Release");
            if (r != null) yield return r;
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (pawn.abilities != null) foreach (AbilityDef a in Arts()) if (pawn.abilities.GetAbility(a, true) == null) pawn.abilities.GainAbility(a);
            // The husk's own guard comes with it, worn down or not.
            var hide = (Hediff_DragonHide)HediffMaker.MakeHediff(RZ_DragonDefOf.RZ_DragonHide, pawn);
            hide.source = dragon;
            Hediff_DragonHide own = Dragons.HideOf(husk);
            if (own != null) { hide.scales = own.scales; hide.halo = own.halo; hide.exposedUntil = own.exposedUntil; }
            pawn.health.AddHediff(hide);
            // Claws can't hold a sword.
            ThingWithComps eq = pawn.equipment?.Primary;
            if (eq != null && pawn.inventory != null && pawn.equipment.TryTransferEquipmentToContainer(eq, pawn.inventory.innerContainer)) stowed = eq;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!released && pawn.Downed && pawn.IsHashIntervalTick(30, delta))
            {
                if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_PossessionBroken".Translate(), Dragons.Heart, 3f);
                Release(true);
            }
        }

        /// <summary>Step out of the husk. leaveHusk: put a husk taken from here back where the dragonkin stands.</summary>
        public void Release(bool leaveHusk)
        {
            if (released) return;
            released = true;
            if (pawn.abilities != null) foreach (AbilityDef a in Arts()) if (pawn.abilities.GetAbility(a, true) != null) pawn.abilities.RemoveAbility(a);
            Hediff_DragonHide hide = pawn.health.hediffSet.hediffs.OfType<Hediff_DragonHide>().FirstOrDefault(x => x.source == dragon);
            Hediff_DragonHide own = Dragons.HideOf(husk);
            if (hide != null)
            {
                if (own != null) { own.scales = hide.scales; own.halo = hide.halo; own.exposedUntil = hide.exposedUntil; }
                pawn.health.RemoveHediff(hide);
            }
            if (stowed != null && !stowed.Destroyed && pawn.inventory != null && pawn.inventory.innerContainer.Contains(stowed) && pawn.equipment != null && pawn.equipment.Primary == null && !pawn.Dead)
            {
                pawn.inventory.innerContainer.Remove(stowed);
                pawn.equipment.AddEquipment((ThingWithComps)stowed);
            }
            stowed = null;
            if (husk != null && !husk.Dead && fromMap && leaveHusk && pawn.Spawned)
            {
                IntVec3 at = CellFinder.RandomClosewalkCellNear(pawn.Position, pawn.Map, 3);
                Dragons.Arrive(husk, pawn.Map, at);
            }
            if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this);
            // Coming back to a body this small is hard: a couple of days of feeling wrong in it.
            if (!pawn.Dead && RZ_DragonDefOf.RZ_HuskStrain != null && RZMod.Settings.possessStrain)
            {
                Hediff s = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_HuskStrain) ?? pawn.health.AddHediff(RZ_DragonDefOf.RZ_HuskStrain);
                s.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            }
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (!released) Release(true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref dragon, "dragon");
            Scribe_References.Look(ref husk, "husk", true);
            Scribe_Values.Look(ref fromMap, "fromMap");
            Scribe_References.Look(ref stowed, "stowed");
            Scribe_Values.Look(ref released, "released");
        }
    }

    // ───────────────────────── The Flying Winged Blade ─────────────────────────

    /// <summary>Thrown, it comes back. Anyone without a dragonkin's strength mostly fumbles it.</summary>
    public class Verb_ThrowWingedBlade : Verb_Shoot
    {
        protected override bool TryCastShot()
        {
            if (CasterIsPawn && !Dragonkin.Is(CasterPawn) && Rand.Chance(0.7f))
            {
                if (CasterPawn.Spawned) MoteMaker.ThrowText(CasterPawn.DrawPos, CasterPawn.Map, "RZ_TooHeavy".Translate(), Color.white, 2f);
                return true;
            }
            return base.TryCastShot();
        }
    }

    public class Projectile_WingedBlade : Bullet
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 at = ExactPosition;
            Thing back = launcher;
            base.Impact(hitThing, blockedByShield);
            // It wheels round and comes back to the hand.
            if (map == null || back == null || !back.Spawned || back.Map != map || RZ_DragonDefOf.RZ_Proj_WingedBladeReturn == null) return;
            IntVec3 from = at.ToIntVec3();
            if (!from.InBounds(map)) return;
            var ret = (Projectile)GenSpawn.Spawn(RZ_DragonDefOf.RZ_Proj_WingedBladeReturn, from, map);
            ret.Launch(back, at, back, back, ProjectileHitFlags.None, false, null, null);
        }
    }

    /// <summary>The blade on its way back: it hurts nobody, it just lands in its owner's hand.</summary>
    public class Projectile_WingedReturn : Projectile
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false) => Destroy();
    }

    // ───────────────────────── Arrival ─────────────────────────

    /// <summary>A dragonkin, hiding among people like Clind or out on her own like Madelyn, asks to join.</summary>
    public class IncidentWorker_DragonkinJoins : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.dragons && ModsConfig.BiotechActive && parms.target is Map map && XenoDef != null && CellFinder.TryFindRandomEdgeCellWith(c => map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Neutral, out _);

        private static XenotypeDef XenoDef => DefDatabase<XenotypeDef>.GetNamedSilentFail("RZ_DragonkinRace");

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!CellFinder.TryFindRandomEdgeCellWith(c => map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Neutral, out IntVec3 at)) return false;
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Villager, Faction.OfPlayer, forceGenerateNewPawn: true, forcedXenotype: XenoDef,
                biologicalAgeRange: new FloatRange(16f, 30f)));
            GenSpawn.Spawn(p, at, map);
            if (Dragonkin.Cloud(p) && RZ_DragonDefOf.RZ_FlyingWingedBlade != null && p.equipment != null && Rand.Chance(0.6f))
            {
                p.equipment.DestroyAllEquipment();
                p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(RZ_DragonDefOf.RZ_FlyingWingedBlade));
            }
            SendStandardLetter("RZ_DragonkinJoinsLabel".Translate(), "RZ_DragonkinJoins".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, parms, p);
            return true;
        }
    }
}
