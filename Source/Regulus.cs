using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Lion's Heart, used the way Regulus used it: not just stopping his own body, but stopping the time of anything he
    // touches. A breath of stopped air cuts like a blade; kicked sand and stones become bullets that punch through
    // walls; breath left hanging in the air is an invisible trap; a person whose time he stops goes flying until it
    // wears off, through anything in the way. Every one of these needs Lion's Heart to be running.

    public class CompProperties_TimeStop : CompProperties_AbilityEffect
    {
        public string mode;          // Wind, Stone, Trap, Banish
        public float range = 22f;
        public float damage = 30f;
        public int pellets = 14;
        public float strain = 0.04f;
        public CompProperties_TimeStop() => compClass = typeof(CompAbilityEffect_TimeStop);
    }

    public class CompAbilityEffect_TimeStop : CompAbilityEffect
    {
        public new CompProperties_TimeStop Props => (CompProperties_TimeStop)props;
        private static readonly Color Gold = new Color(1f, 0.85f, 0.45f, 1f), Earth = new Color(0.85f, 0.65f, 0.35f, 1f);

        public override bool GizmoDisabled(out string reason)
        {
            if (!parent.pawn.health.hediffSet.HasHediff(RZ_GreedDefOf.RZ_LionsHeart)) { reason = "RZ_NeedsLionsHeart".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.mode == "Banish")
            {
                Pawn p = target.Pawn;
                if (p == null || p == parent.pawn || p.Dead || p.BodySize > 4f) return false;
            }
            if (Props.mode == "Trap" && (!target.Cell.InBounds(parent.pawn.Map) || !target.Cell.Standable(parent.pawn.Map))) return false;
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Pawn c = parent.pawn;
            if (!c.Spawned) return;
            if (Props.mode == "Wind" || Props.mode == "Banish") GenDraw.DrawLineBetween(c.DrawPos, End(c, target.Cell, Props.mode == "Banish" ? 40f : Props.range).ToVector3Shifted(), SimpleColor.Yellow);
            if (Props.mode == "Stone") GenDraw.DrawFieldEdges(Cone(c, target.Cell).ToList());
        }

        private static IntVec3 End(Pawn c, IntVec3 target, float range)
        {
            Vector3 dir = (target - c.Position).ToVector3();
            if (dir.sqrMagnitude < 0.01f) dir = c.Rotation.FacingCell.ToVector3();
            return (c.Position.ToVector3Shifted() + dir.normalized * range).ToIntVec3();
        }

        private IEnumerable<IntVec3> Cone(Pawn c, IntVec3 target)
        {
            float a0 = (target - c.Position).ToVector3().AngleFlat();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c.Position, Props.range, false))
            {
                if (!cell.InBounds(c.Map)) continue;
                float a = (cell - c.Position).ToVector3().AngleFlat();
                if (Mathf.Abs(Mathf.DeltaAngle(a, a0)) <= 30f) yield return cell;
            }
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.mode)
            {
                case "Wind": Wind(c, map, target.Cell); break;
                case "Stone": Stones(c, map, target.Cell); break;
                case "Trap": BreathTraps.Of(map)?.Place(target.Cell, c); break;
                case "Banish": if (target.Pawn != null) Banish(c, target.Pawn, map); break;
            }
            WitchFactorUtility.AddStrain(c, Props.strain, GreedUtility.FactorGene(c, "RZ_Greed"));
        }

        /// <summary>Stopped air, swung like a blade: it takes limbs off anyone in its path.</summary>
        private void Wind(Pawn c, Map map, IntVec3 target)
        {
            IntVec3 end = End(c, target, Props.range).ClampInsideMap(map);
            Vector3 dir = FxMath.Flat(end.ToVector3Shifted() - c.DrawPos).normalized;
            if (FxManager.On)
            {
                FxManager.Add(map, new FxSlash { at = FxAnchor.Of(c), dir = dir, col = Gold, radius = 0.9f, arc = 120f, travel = Props.range, life = 0.35f });
                FxManager.Add(map, new FxBeam { from = FxAnchor.Of(c), to = (FxAnchor)end.ToVector3Shifted(), col = new Color(1f, 0.95f, 0.8f, 0.6f), width = 0.08f, life = 0.3f, impact = false });
            }
            var hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(c.Position, end))
            {
                if (!cell.InBounds(map)) break;
                foreach (Thing t in cell.GetThingList(map).ToList())
                {
                    if (t == c || !hit.Add(t)) continue;
                    if (t is Pawn p && !p.Dead && p.HostileTo(c))
                    {
                        BodyPartRecord limb = p.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside)
                            .Where(b => b.def.tags != null && (b.def.tags.Contains(BodyPartTagDefOf.MovingLimbCore) || b.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore)))
                            .RandomElementWithFallback();
                        var di = new DamageInfo(DamageDefOf.Cut, limb != null ? Mathf.Max(Props.damage, limb.def.GetMaxHealth(p) * 1.1f) : Props.damage, 1f, -1f, c, limb);
                        di.SetIgnoreArmor(true);
                        p.TakeDamage(di);
                    }
                    else if (t is Building || t is Plant) t.TakeDamage(new DamageInfo(DamageDefOf.Cut, 160f, 1f, -1f, c));
                }
            }
        }

        /// <summary>A kick sends a spray of sand and stones, each one stopped in time: they go through anything.</summary>
        private void Stones(Pawn c, Map map, IntVec3 target)
        {
            float a0 = (target - c.Position).ToVector3().AngleFlat();
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos + Vector3.back * 0.3f, col = Earth, radius = 0.6f, smoke = new Color(0.45f, 0.36f, 0.24f, 0.6f) });
            for (int k = 0; k < Props.pellets; k++)
            {
                float a = a0 + Rand.Range(-28f, 28f);
                IntVec3 end = (c.Position.ToVector3Shifted() + FxMath.Dir(a) * Props.range).ToIntVec3().ClampInsideMap(map);
                if (FxManager.On)
                    FxManager.Add(map, new FxBeam { from = FxAnchor.Of(c), to = (FxAnchor)end.ToVector3Shifted(), col = Earth, width = 0.05f, life = 0.16f, impact = false, delay = k * 0.008f });
                var hit = new HashSet<Thing>();
                foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(c.Position, end))
                {
                    if (!cell.InBounds(map)) break;
                    foreach (Thing t in cell.GetThingList(map).ToList())
                    {
                        if (t == c || !hit.Add(t) || t.Destroyed) continue;
                        if (t is Pawn p && !p.Dead && p.HostileTo(c))
                        {
                            var di = new DamageInfo(DamageDefOf.Bullet, Props.damage, 1f, -1f, c);
                            di.SetIgnoreArmor(true);
                            p.TakeDamage(di);
                        }
                        else if (t is Building && t.def.useHitPoints) t.TakeDamage(new DamageInfo(DamageDefOf.Bullet, 45f, 1f, -1f, c));
                    }
                }
            }
            FxManager.Shake(0.8f);
        }

        /// <summary>
        /// Stop someone's time and send them flying. Nothing stops them until it wears off: walls along the way are
        /// punched through, and if the edge of the world comes first, they're simply gone.
        /// </summary>
        private void Banish(Pawn c, Pawn victim, Map map)
        {
            Vector3 dir = FxMath.Flat(victim.DrawPos - c.DrawPos);
            if (dir.sqrMagnitude < 0.01f) dir = c.Rotation.FacingCell.ToVector3();
            dir.Normalize();
            IntVec3 last = victim.Position;
            bool offMap = false;
            for (int i = 1; i <= 40; i++)
            {
                IntVec3 cell = (victim.Position.ToVector3Shifted() + dir * i).ToIntVec3();
                if (!cell.InBounds(map)) { offMap = true; break; }
                foreach (Thing t in cell.GetThingList(map).ToList())
                    if (t is Building b && b.def.useHitPoints && !b.Destroyed) b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 260f, 1f, -1f, c));
                if (cell.Standable(map)) last = cell;
            }
            Vector3 from = victim.DrawPos;
            Vector3 to = offMap ? from + dir * 45f : last.ToVector3Shifted();
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBurst { at = from, col = Gold, radius = 1f });
                FxManager.Add(map, new FxBeam { from = (FxAnchor)from, to = (FxAnchor)to, col = new Color(1f, 0.92f, 0.7f, 1f), width = 0.45f, life = 0.45f, impact = !offMap });
            }
            FxManager.Shake(1.6f);
            if (offMap && victim.Faction != Faction.OfPlayerSilentFail)
            {
                Messages.Message("RZ_SentFlying".Translate(victim.Named("PAWN")), new TargetInfo(last, map), MessageTypeDefOf.PositiveEvent);
                victim.ExitMap(false, Rot4.Invalid);
                return;
            }
            if (victim.Spawned)
            {
                victim.Position = last;
                victim.Notify_Teleported(true, true);
                victim.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 18f, 0f, -1f, c));
                if (!victim.Dead) victim.stances?.stunner?.StunFor(240, c, true, true, false);
            }
        }

        public override string ExtraTooltipPart() => "RZ_NeedsLionsHeartTip".Translate() + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>Breath whose time was stopped and left hanging in the air: invisible, until someone walks into it.</summary>
    public class BreathTraps : MapComponent
    {
        private class Trap : IExposable
        {
            public IntVec3 cell;
            public int until;
            public Faction faction;
            public Pawn owner;
            public void ExposeData()
            {
                Scribe_Values.Look(ref cell, "cell");
                Scribe_Values.Look(ref until, "until");
                Scribe_References.Look(ref faction, "faction");
                Scribe_References.Look(ref owner, "owner");
            }
        }

        private List<Trap> traps = new List<Trap>();
        public const int MaxPerOwner = 3;

        public BreathTraps(Map map) : base(map) { }

        public static BreathTraps Of(Map map) => map?.GetComponent<BreathTraps>();

        public void Place(IntVec3 cell, Pawn owner)
        {
            List<Trap> mine = traps.Where(t => t.owner == owner).ToList();
            if (mine.Count >= MaxPerOwner) traps.Remove(mine.OrderBy(t => t.until).First());
            traps.Add(new Trap { cell = cell, until = Find.TickManager.TicksGame + GenDate.TicksPerDay, faction = owner.Faction, owner = owner });
            if (FxManager.On && owner.Faction == Faction.OfPlayerSilentFail)
                FxManager.Add(map, new FxSigil { at = cell.ToVector3Shifted(), col = new Color(1f, 0.88f, 0.55f), radius = 0.5f, life = 0.8f, points = 5 });
        }

        /// <summary>Drawn faintly for their owner's side; the enemy sees nothing at all.</summary>
        public void DrawFor(FxDraw d, float clock)
        {
            foreach (Trap t in traps)
            {
                if (t.faction != Faction.OfPlayerSilentFail) continue;
                Vector3 c = t.cell.ToVector3Shifted();
                float shimmer = 0.25f + 0.15f * Mathf.Sin(clock * 3f + t.cell.x);
                d.Sprite(FxMats.Ring, new Color(1f, 0.9f, 0.6f, shimmer), c, 0.9f, clock * 10f, d.Ground + 0.001f);
                d.Sprite(FxMats.Glow, new Color(1f, 0.9f, 0.6f, shimmer * 0.5f), c, 0.7f, 0f, d.Ground + 0.001f);
            }
        }

        public override void MapComponentTick()
        {
            if (traps.Count == 0 || Find.TickManager.TicksGame % 15 != 3) return;
            int now = Find.TickManager.TicksGame;
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                Trap t = traps[i];
                if (now > t.until) { traps.RemoveAt(i); continue; }
                foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(new TargetInfo(t.cell, map)).Concat(new[] { t.cell }))
                {
                    if (!c.InBounds(map)) continue;
                    Pawn p = c.GetFirstPawn(map);
                    if (p == null || p.Dead || p.Faction == t.faction || (t.faction != null && !p.HostileTo(t.faction))) continue;
                    Spring(t, p);
                    traps.RemoveAt(i);
                    break;
                }
            }
        }

        private void Spring(Trap t, Pawn p)
        {
            BodyPartRecord leg = p.health.hediffSet.GetNotMissingParts(BodyPartHeight.Bottom, BodyPartDepth.Outside)
                .Where(b => b.def.tags != null && b.def.tags.Contains(BodyPartTagDefOf.MovingLimbCore)).RandomElementWithFallback();
            var di = new DamageInfo(DamageDefOf.Cut, leg != null ? Mathf.Max(35f, leg.def.GetMaxHealth(p) * 1.1f) : 35f, 1f, -1f, t.owner, leg);
            di.SetIgnoreArmor(true);
            p.TakeDamage(di);
            if (!p.Dead) p.stances?.stunner?.StunFor(120, t.owner, true, true, false);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = p.DrawPos, col = new Color(1f, 0.9f, 0.6f, 1f), radius = 0.9f });
            if (PawnUtility.ShouldSendNotificationAbout(p)) Messages.Message("RZ_BreathTrapSprung".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeHealthEvent);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref traps, "traps", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) traps ??= new List<Trap>();
        }
    }

    /// <summary>
    /// What Lion's Heart and Little King look like: a clock face under a body whose time has stopped, its hand
    /// frozen; a frozen ripple where a blow simply stops; and a dark, sickly heart beating in each host's chest,
    /// faster while it's beating for the holder.
    /// </summary>
    public static class GreedFx
    {
        private static readonly Color Gold = new Color(1f, 0.84f, 0.42f, 1f);
        private static readonly Dictionary<int, float> lastRipple = new Dictionary<int, float>();
        private static readonly List<Vector3> pts = new List<Vector3>(4);
        private static readonly List<float> w = new List<float>(4);

        public static void Nullified(Pawn p)
        {
            FxManager m = FxManager.Of(p.Map);
            if (m == null || !FxManager.On) return;
            if (lastRipple.TryGetValue(p.thingIDNumber, out float t) && m.clock - t < 0.15f && m.clock >= t) return;
            lastRipple[p.thingIDNumber] = m.clock;
            FxManager.Add(p.Map, new FxTimeRipple { at = p.DrawPos });
        }

        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            Hediff_LionsHeart lh = p.health.hediffSet.GetFirstHediff<Hediff_LionsHeart>();
            if (lh != null)
            {
                Vector3 c = p.DrawPos;
                float y = d.Ground + 0.0015f;
                d.Sprite(FxMats.Glow, FxMath.A(Gold, 0.3f), c, 2.6f, 0f, y - 0.0005f);
                d.Sprite(FxMats.Ring, FxMath.A(Gold, 0.85f), c, 2f, 0f, y);
                d.Sprite(FxMats.Ring, FxMath.A(Gold, 0.5f), c, 1.55f, 0f, y);
                // Twelve hour marks, and a hand that doesn't move.
                for (int k = 0; k < 12; k++)
                {
                    pts.Clear(); w.Clear();
                    Vector3 dir = FxMath.Dir(k * 30f);
                    pts.Add(c + dir * (k % 3 == 0 ? 0.62f : 0.7f)); pts.Add(c + dir * 0.86f);
                    w.Add(0.05f); w.Add(0.05f);
                    d.Ribbon(FxMats.GlowStrip, FxMath.A(Gold, 0.9f), pts, w, 0.2f, 1f, y + 0.0002f);
                }
                pts.Clear(); w.Clear();
                pts.Add(c); pts.Add(c + FxMath.Dir(lh.loadID % 360) * 0.55f);
                w.Add(0.07f); w.Add(0.03f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.white, 0.9f), pts, w, 0.2f, 1f, y + 0.0003f);
                // The body itself, glazed over like something under glass.
                d.Sprite(FxMats.Glow, FxMath.A(new Color(1f, 0.95f, 0.8f, 1f), 0.25f + 0.05f * Mathf.Sin(clock * 2f)), c, 1.3f, 0f, 0.0025f);
            }
            Hediff_HeartFragment frag = p.health.hediffSet.GetFirstHediff<Hediff_HeartFragment>();
            if (frag != null)
            {
                bool lending = frag.holder?.health?.hediffSet?.HasHediff(RZ_GreedDefOf.RZ_LionsHeart) == true;
                FxHeart.Blob(d, p.DrawPos - Vector3.forward * 0.16f, clock + p.thingIDNumber * 0.37f, lending ? 0.42f : 0.32f,
                    new Color(0.75f, 0.12f, 0.22f, 1f), new Color(0.09f, 0.02f, 0.05f, 0.9f), lending ? 1f : 0.75f, lending ? 2.4f : 1.1f);
            }
        }
    }

    /// <summary>Time stopping around the point a blow should have landed: a ring that freezes mid-ripple, and cracks in the air.</summary>
    public class FxTimeRipple : FxEffect
    {
        public Vector3 at;
        private static readonly List<Vector3> pts = new List<Vector3>(4);
        private static readonly List<float> w = new List<float>(4);

        public FxTimeRipple() { life = 0.7f; }

        public override void Draw(FxDraw d, float age)
        {
            // It expands fast, then simply stops expanding.
            float r = 0.4f + 0.9f * FxMath.OutCubic(Mathf.Min(1f, age / 0.12f));
            float env = 1f - FxMath.InCubic(Mathf.Clamp01((age - 0.3f) / 0.4f));
            Color gold = new Color(1f, 0.88f, 0.55f, 1f);
            d.Sprite(FxMats.Ring, FxMath.A(gold, env), at, r * 2f, 0f, 0.003f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, env * 0.5f), at, r * 1.2f, 0f, 0.003f);
            for (int k = 0; k < 6; k++)
            {
                pts.Clear(); w.Clear();
                Vector3 dir = FxMath.Dir(FxMath.Range(seed, k, 0f, 360f));
                pts.Add(at + dir * r * 0.3f); pts.Add(at + dir * r * FxMath.Range(seed, k + 9, 0.7f, 1f));
                w.Add(0.04f); w.Add(0.01f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(gold, env), pts, w, 0.2f, 1f, 0.0035f);
            }
        }
    }
}
