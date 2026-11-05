using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Emilia's ice. The Huma family as she uses it (a water barrier, a barrage of spears, pillars out of the ground, one
    // pillar to crush), Ice Flower, Ice Age, Absolute Zero, and Cocytus, cast with a yin mage. Ice that bites deep
    // enough freezes a body solid: down and helpless, but alive, so it can be taken instead of killed.

    [DefOf]
    public static class RZ_IceDefOf
    {
        public static HediffDef RZ_Freezing;
        public static HediffDef RZ_FrozenSolid;
        public static HediffDef RZ_HumaVeil;
        public static HediffDef RZ_IceFlower;
        public static TraitDef RZ_IceBrandArts;
        public static HediffDef RZ_IceBody;
        public static PawnKindDef RZ_IceSoldier;
        public static PawnKindDef RZ_IceBust;
        public static GeneDef RZ_HalfElf;
        public static HediffDef RZ_RecognitionObstructed;
        public static ThingDef RZ_RecognitionRobe;
        public static ThingDef RZ_PuckCrystal;
        public static HediffDef RZ_Puck;
        static RZ_IceDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_IceDefOf));
    }

    public static class IceMagic
    {
        public static readonly Color Ice = new Color(0.72f, 0.9f, 1f);
        public static readonly Color Deep = new Color(0.35f, 0.62f, 0.95f);

        /// <summary>Cold that bites. Enough of it, and the body freezes solid. Big creatures take longer.</summary>
        public static void Freeze(Pawn p, float amount, Pawn by)
        {
            if (p?.health?.hediffSet == null || p.Dead || amount <= 0f || !RZMod.Settings.iceFreezing) return;
            if (p.health.hediffSet.HasHediff(RZ_IceDefOf.RZ_FrozenSolid) || IceSoldiers.IsSoldier(p)) return;
            amount /= Mathf.Max(0.6f, Mathf.Sqrt(p.BodySize));
            if (p.GetStatValue(StatDefOf.ComfyTemperatureMin) < -30f) amount *= 0.6f;   // dragonkin and the like hold out longer
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_IceDefOf.RZ_Freezing);
            if (h == null) { h = HediffMaker.MakeHediff(RZ_IceDefOf.RZ_Freezing, p); h.Severity = 0.001f; p.health.AddHediff(h); }
            h.Severity += amount;
            if (h.Severity < 1f) return;
            p.health.RemoveHediff(h);
            FreezeSolid(p);
        }

        public static void FreezeSolid(Pawn p)
        {
            if (p.Dead || p.health.hediffSet.HasHediff(RZ_IceDefOf.RZ_FrozenSolid)) return;
            p.health.AddHediff(RZ_IceDefOf.RZ_FrozenSolid);
            p.stances?.stunner?.StunFor(120, null, false, false, false);
            if (p.Spawned)
            {
                if (FxManager.On) FxManager.Add(p.Map, new FxBurst { at = p.DrawPos, col = Ice, radius = 0.9f, sparks = 12, smoke = new Color(0.9f, 0.95f, 1f, 0.5f) });
                MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_FrozenSolidMote".Translate(), Ice, 2f);
            }
        }

        public static void Thaw(Pawn p)
        {
            Hediff h = p?.health?.hediffSet?.GetFirstHediffOfDef(RZ_IceDefOf.RZ_FrozenSolid);
            if (h != null) p.health.RemoveHediff(h);
        }

        public static bool IsHeat(DamageDef d) => d != null && (d == DamageDefOf.Flame || d == DamageDefOf.Burn || d == RZ_MagicDefOf.RZ_MagicFire || d.armorCategory?.defName == "Heat");

        public static void Chill(Pawn p, float severity)
        {
            if (p?.health?.hediffSet == null || p.Dead || RZ_MagicDefOf.RZ_Chilled == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_MagicDefOf.RZ_Chilled);
            if (h == null) { h = HediffMaker.MakeHediff(RZ_MagicDefOf.RZ_Chilled, p); h.Severity = 0.001f; p.health.AddHediff(h); }
            h.Severity += severity;
        }

        public static void Hypothermia(Pawn p, float severity)
        {
            if (p?.health?.hediffSet == null || p.Dead || !p.RaceProps.IsFlesh || IceSoldiers.IsSoldier(p)) return;
            HealthUtility.AdjustSeverity(p, HediffDefOf.Hypothermia, severity * Mathf.Clamp(1f - p.GetStatValue(StatDefOf.Insulation_Cold) / 120f, 0.3f, 1f));
        }

        /// <summary>Hit with ice from a spell: cut, chilled, and on the way to frozen.</summary>
        public static void Strike(Pawn victim, float amount, float pen, Pawn by, float freeze)
        {
            if (victim == null || victim.Dead) return;
            victim.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicIce, amount, pen, -1f, by));
            if (!victim.Dead && freeze > 0f) Freeze(victim, freeze, by);
        }

        public static void PutOutFires(Map map, IntVec3 c, float radius)
        {
            var fires = new List<Fire>();
            foreach (IntVec3 x in GenRadial.RadialCellsAround(c, radius, true))
                if (x.InBounds(map))
                    foreach (Thing t in x.GetThingList(map)) if (t is Fire f) fires.Add(f);
            foreach (Fire f in fires) if (!f.Destroyed) f.Destroy();
        }

        public static void Snow(Map map, IntVec3 c, float radius, float depth, float chance = 1f)
        {
            foreach (IntVec3 x in GenRadial.RadialCellsAround(c, radius, true))
                if (x.InBounds(map) && Rand.Chance(chance) && !x.Roofed(map) && x.GetTerrain(map)?.IsWater != true) map.snowGrid.AddDepth(x, depth);
        }

        public static List<Pawn> HostilesNear(Pawn c, IntVec3 at, float radius) =>
            GenRadial.RadialDistinctThingsAround(at, c.Map, radius, true).OfType<Pawn>().Where(p => !p.Dead && p.HostileTo(c)).ToList();
    }

    /// <summary>Frozen solid: cannot move a muscle, but alive. Fire thaws it at once; otherwise it melts off in a few hours.</summary>
    public class Hediff_FrozenSolid : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || !pawn.Spawned) return;
            // Warm surroundings thaw it faster.
            float t = pawn.AmbientTemperature;
            if (t > 20f && Rand.Chance((t - 20f) / 60f)) { pawn.health.RemoveHediff(this); return; }
            if (pawn.RaceProps.IsFlesh) IceMagic.Hypothermia(pawn, 0.006f);
        }
    }

    // ───────────────────────── Huma, as a barrier ─────────────────────────

    public class CompProperties_HumaVeil : CompProperties_AbilityEffect
    {
        public float strength = 30f;
        public CompProperties_HumaVeil() => compClass = typeof(CompAbilityEffect_HumaVeil);
    }

    public class CompAbilityEffect_HumaVeil : CompAbilityEffect
    {
        public new CompProperties_HumaVeil Props => (CompProperties_HumaVeil)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn ?? parent.pawn;
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            var h = t.health.hediffSet.GetFirstHediff<Hediff_HumaVeil>();
            if (h == null) { h = (Hediff_HumaVeil)HediffMaker.MakeHediff(RZ_IceDefOf.RZ_HumaVeil, t); t.health.AddHediff(h); }
            h.max = Props.strength * (0.5f + 0.4f * (g?.aptitude ?? 1)) * SpellAmp.For(parent.pawn);
            h.strength = h.max;
            h.Severity = 1f;
            h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
        }
    }

    /// <summary>
    /// A shining shell of water. Bullets and spells break on it until it runs out; anything stronger than what's left
    /// goes through it, and through the one inside.
    /// </summary>
    public class Hediff_HumaVeil : HediffWithComps
    {
        public float strength, max = 30f;

        public bool TryAbsorb(ref DamageInfo dinfo)
        {
            if (dinfo.Def == null || !(dinfo.Def.isRanged || dinfo.Def.isExplosive || dinfo.Def.HasModExtension<MagicDamage>())) return false;
            if (pawn.Spawned && FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = new Color(0.55f, 0.85f, 1f), radius = 0.7f, sparks = 8, smoke = new Color(0.7f, 0.9f, 1f, 0.3f) });
            if (dinfo.Amount <= strength)
            {
                strength -= dinfo.Amount;
                Severity = Mathf.Max(0.01f, strength / Mathf.Max(1f, max));
                return true;
            }
            // Stronger than the shield: it bursts, and the rest of the blow lands.
            dinfo.SetAmount(dinfo.Amount - strength);
            if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_VeilBroken".Translate(), new Color(0.6f, 0.85f, 1f), 1.8f);
            pawn.health.RemoveHediff(this);
            return false;
        }

        public override string LabelInBrackets => $"{strength:0}/{max:0}";

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref strength, "strength");
            Scribe_Values.Look(ref max, "max", 30f);
        }
    }

    // ───────────────────────── Ul Huma and Al Huma: pillars ─────────────────────────

    public class CompProperties_IcePillars : CompProperties_AbilityEffect
    {
        public bool fall;                  // Al Huma: one huge pillar dropped on the target
        public float radius = 3.9f;
        public int count = 5;
        public FloatRange amount = new FloatRange(12f, 18f);
        public float armorPenetration = 0.35f;
        public float freeze = 0.25f;
        public IntRange stunTicks = new IntRange(60, 120);
        public CompProperties_IcePillars() => compClass = typeof(CompAbilityEffect_IcePillars);
    }

    public class CompAbilityEffect_IcePillars : CompAbilityEffect
    {
        public new CompProperties_IcePillars Props => (CompProperties_IcePillars)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float amp = SpellAmp.For(c);
            if (Props.fall) { Fall(c, map, target.Cell, amp); return; }
            // Ul Huma: a pillar erupts under each enemy in the area, one after another; the rest burst up around them.
            List<Pawn> foes = IceMagic.HostilesNear(c, target.Cell, Props.radius).OrderBy(p => p.Position.DistanceToSquared(target.Cell)).ToList();
            int n = Mathf.RoundToInt(Props.count * amp);
            var cells = new List<IntVec3>();
            foreach (Pawn f in foes) { if (cells.Count >= n) break; cells.Add(f.Position); }
            for (int tries = 0; cells.Count < n && tries < 40; tries++)
            {
                IntVec3 x = target.Cell + GenRadial.RadialPattern[Rand.Range(0, GenRadial.NumCellsInRadius(Props.radius))];
                if (x.InBounds(map) && x.Standable(map) && !cells.Contains(x)) cells.Add(x);
            }
            for (int i = 0; i < cells.Count; i++)
            {
                IntVec3 at = cells[i];
                int delay = 6 + i * 7;
                if (FxManager.On) FxManager.Add(map, new FxIcePillar { at = at.ToVector3Shifted(), delay = delay / 60f, height = Rand.Range(1.6f, 2.4f), width = Rand.Range(0.55f, 0.75f), seed = Rand.Int });
                WitchFactorComponent.Instance?.After(delay, () =>
                {
                    if (!Find.Maps.Contains(map)) return;
                    foreach (Pawn p in at.GetThingList(map).OfType<Pawn>().ToList())
                    {
                        if (p.Dead || !p.HostileTo(c)) continue;
                        IceMagic.Strike(p, Props.amount.RandomInRange * amp, Props.armorPenetration, c, Props.freeze);
                        if (!p.Dead) p.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, c, true, true, false);
                    }
                    IceMagic.Snow(map, at, 1.5f, 0.15f, 0.6f);
                });
            }
        }

        private void Fall(Pawn c, Map map, IntVec3 cell, float amp)
        {
            if (FxManager.On) FxManager.Add(map, new FxIcePillar { at = cell.ToVector3Shifted(), fall = true, life = 3.2f, height = 6.5f, width = 2.6f, seed = Rand.Int });
            WitchFactorComponent.Instance?.After(48, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                FxManager.Shake(3f);
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(cell, map, Props.radius, true).OfType<Pawn>().ToList())
                {
                    if (p.Dead || p == c || !p.HostileTo(c)) continue;
                    float d = p.Position.DistanceTo(cell);
                    bool under = d <= 1.5f;
                    // Under the pillar: crushed. Around it: thrown down and frozen.
                    float dmg = Props.amount.RandomInRange * amp * (under ? 1f : 0.35f);
                    p.TakeDamage(new DamageInfo(under ? DamageDefOf.Blunt : RZ_MagicDefOf.RZ_MagicIce, dmg, Props.armorPenetration, -1f, c));
                    if (!p.Dead) { IceMagic.Freeze(p, Props.freeze * (under ? 1.5f : 0.7f), c); p.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, c, true, true, false); }
                }
                foreach (Thing b in GenRadial.RadialDistinctThingsAround(cell, map, 1.5f, true).Where(t => t is Building && t.def.useHitPoints).ToList())
                    b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Props.amount.max * 2f * amp, 0.5f, -1f, c));
                IceMagic.Snow(map, cell, Props.radius, 0.4f, 0.8f);
                IceMagic.PutOutFires(map, cell, Props.radius);
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxBurst { at = cell.ToVector3Shifted(), col = IceMagic.Ice, radius = Props.radius, sparks = 30, smoke = new Color(0.85f, 0.92f, 1f, 0.6f) });
                    FxManager.Add(map, new FxWaves { at = cell.ToVector3Shifted(), col = IceMagic.Ice, radius = Props.radius * 1.4f, count = 2 });
                }
            });
        }
    }

    // ───────────────────────── Ice Flower ─────────────────────────

    public class CompProperties_IceFlower : CompProperties_AbilityEffect
    {
        public float radius = 5.9f;
        public CompProperties_IceFlower() => compClass = typeof(CompAbilityEffect_IceFlower);
    }

    /// <summary>
    /// Flowers of ice bloom in the wounds of everyone in the area, drinking their blood. Until the caster has the
    /// practice to hold its edges, it takes friend and foe alike.
    /// </summary>
    public class CompAbilityEffect_IceFlower : CompAbilityEffect
    {
        public new CompProperties_IceFlower Props => (CompProperties_IceFlower)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public static bool Controlled(Pawn c)
        {
            Hediff_Gate g = ManaUtility.GateOf(c);
            return g != null && Mathf.Max(g.Practice(ManaElement.Water), g.Practice(ManaElement.Fire)) >= 2000f;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            bool controlled = Controlled(c);
            int n = 0;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().ToList())
            {
                if (p == c || p.Dead || !p.RaceProps.IsFlesh || IceSoldiers.IsSoldier(p)) continue;
                if (controlled && !p.HostileTo(c)) continue;
                List<Hediff_Injury> wounds = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(w => w.Part != null).ToList();
                if (wounds.Count == 0) continue;
                foreach (Hediff_Injury w in wounds.InRandomOrder().Take(2))
                {
                    if (p.health.hediffSet.hediffs.Any(h => h.def == RZ_IceDefOf.RZ_IceFlower && h.Part == w.Part)) continue;
                    var f = (Hediff_IceFlower)HediffMaker.MakeHediff(RZ_IceDefOf.RZ_IceFlower, p, w.Part);
                    f.caster = c;
                    f.Severity = 0.05f;
                    p.health.AddHediff(f);
                    n++;
                }
            }
            if (!controlled && n > 0 && map.mapPawns.FreeColonistsSpawned.Contains(c) &&
                GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().Any(p => p != c && !p.HostileTo(c) && p.health.hediffSet.HasHediff(RZ_IceDefOf.RZ_IceFlower)))
                Messages.Message("RZ_IceFlowerUncontrolled".Translate(c.Named("PAWN")), c, MessageTypeDefOf.CautionInput, false);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = target.Cell.ToVector3Shifted(), col = IceMagic.Ice, radius = Props.radius, count = 2 });
        }
    }

    /// <summary>A flower of ice growing out of a wound, drinking blood as it opens. Tending the wound breaks it off.</summary>
    public class Hediff_IceFlower : HediffWithComps
    {
        public Pawn caster;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || pawn.Dead) return;
            Severity += 0.03f;
            HealthUtility.AdjustSeverity(pawn, HediffDefOf.BloodLoss, 0.018f);
            IceMagic.Hypothermia(pawn, 0.004f);
            // The life it drinks flows back to whoever cast it.
            Hediff_Gate g = ManaUtility.GateOf(caster);
            if (g?.Need != null && !caster.Dead) g.Need.CurLevel = Mathf.Min(g.Need.MaxLevel, g.Need.CurLevel + 0.01f);
            if (Severity >= 1f)
            {
                // Full bloom: it shatters, and takes the flesh with it.
                pawn.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicIce, 5f, 1f, -1f, caster, Part));
                if (pawn.Spawned && FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = IceMagic.Ice, radius = 0.5f, sparks = 8 });
                pawn.health.RemoveHediff(this);
            }
        }

        public override void Tended(float quality, float maxQuality, int batchPosition = 0)
        {
            base.Tended(quality, maxQuality, batchPosition);
            pawn.health.RemoveHediff(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
        }
    }

    // ───────────────────────── Ice Age, Absolute Zero, Icicle Line ─────────────────────────

    public enum IceFieldKind { IceAge, Vacuum, IcicleLine, Beast }

    /// <summary>Lasting cold on a map: Ice Age's snowfall, the vacuum Absolute Zero leaves, Icicle Line's cage of particles.</summary>
    public class IceFields : MapComponent
    {
        public class Field
        {
            public IceFieldKind kind;
            public IntVec3 center;
            public float radius;
            public int until;
            public Pawn caster;
            public Faction faction;
            public float power = 1f;
            public HashSet<Pawn> trapped;
        }

        private readonly List<Field> fields = new List<Field>();
        public IceFields(Map map) : base(map) { }
        public static IceFields Of(Map map) => map?.GetComponent<IceFields>();
        public bool Any => fields.Count > 0;

        public Field Add(IceFieldKind kind, Pawn caster, IntVec3 center, float radius, int ticks, float power = 1f)
        {
            var f = new Field { kind = kind, caster = caster, faction = caster?.Faction, center = center, radius = radius, until = Find.TickManager.TicksGame + ticks, power = power };
            if (kind == IceFieldKind.IcicleLine)
                f.trapped = new HashSet<Pawn>(GenRadial.RadialDistinctThingsAround(center, map, radius, true).OfType<Pawn>().Where(p => !p.Dead && caster != null && p.HostileTo(caster)));
            fields.Add(f);
            return f;
        }

        private bool Hostile(Field f, Pawn p) => f.caster != null ? p.HostileTo(f.caster) : f.faction == null || (p.Faction != null && p.Faction.HostileTo(f.faction)) || p.Faction == null;

        public override void MapComponentTick()
        {
            if (fields.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            fields.RemoveAll(f => now > f.until);
            for (int i = 0; i < fields.Count; i++)
            {
                Field f = fields[i];
                switch (f.kind)
                {
                    case IceFieldKind.Vacuum: Vacuum(f); break;
                    case IceFieldKind.IcicleLine: Line(f, now); break;
                    default: if (now % 60 == 0) Winter(f); break;
                }
            }
        }

        /// <summary>Nothing burns and nothing flies in a vacuum: projectiles that enter it drop, fires go out.</summary>
        private void Vacuum(Field f)
        {
            List<Thing> projs = map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile);
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                Thing t = projs[i];
                if (!t.Spawned || !t.Position.InHorDistOf(f.center, f.radius)) continue;
                if (t is Projectile pr && pr.Launcher is Pawn lp && f.faction != null && lp.Faction == f.faction) continue;
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = t.DrawPos, col = IceMagic.Ice, radius = 0.4f, sparks = 5 });
                t.Destroy();
            }
            if (Find.TickManager.TicksGame % 30 == 0) IceMagic.PutOutFires(map, f.center, f.radius);
        }

        private void Line(Field f, int now)
        {
            if (f.trapped == null) return;
            f.trapped.RemoveWhere(p => p.Dead || !p.Spawned || p.Map != map);
            foreach (Pawn p in f.trapped)
            {
                // The particles let nobody out.
                if (!p.Position.InHorDistOf(f.center, f.radius - 0.5f))
                {
                    IntVec3 back = CellFinder.StandableCellNear(p.Position + (f.center - p.Position).ToVector3().normalized.ToIntVec3(), map, 1.5f);
                    if (back.IsValid && back.InHorDistOf(f.center, f.radius))
                    {
                        p.Position = back;
                        p.Notify_Teleported(true, false);
                        p.stances?.stunner?.StunFor(30, f.caster, false, false, false);
                    }
                }
                if ((now + p.thingIDNumber) % 60 != 0) continue;
                // Weapons form out of the particles from every side and strike. The tighter the cage, the colder it is.
                IceMagic.Strike(p, Rand.Range(3f, 6f) * f.power, 0.3f, f.caster, 0.07f * f.power);
                if (!p.Dead) { IceMagic.Chill(p, 0.06f * f.power); IceMagic.Hypothermia(p, 0.02f * f.power); }
                if (FxManager.On) FxManager.Add(map, new FxIceStab { at = p.DrawPos, dir = FxMath.Dir(Rand.Range(0f, 360f)), seed = Rand.Int });
            }
        }

        private void Winter(Field f)
        {
            IceMagic.Snow(map, f.center, f.radius, 0.03f * f.power, 0.25f);
            if (Rand.Chance(0.3f)) IceMagic.PutOutFires(map, f.center, f.radius);
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(f.center, map, f.radius, true).OfType<Pawn>().ToList())
            {
                if (p.Dead || p == f.caster || IceSoldiers.IsSoldier(p)) continue;
                if (f.kind == IceFieldKind.IceAge && !Hostile(f, p)) continue;
                if (f.kind == IceFieldKind.Beast && f.faction != null && p.Faction == f.faction) continue;
                IceMagic.Chill(p, 0.1f * f.power);
                IceMagic.Hypothermia(p, 0.02f * f.power);
                if (f.kind == IceFieldKind.Beast) IceMagic.Freeze(p, 0.08f * f.power, null);
            }
        }

        /// <summary>Inside Absolute Zero's vacuum, fire has nothing to burn with.</summary>
        public static bool Smothers(Pawn victim, DamageInfo dinfo)
        {
            if (!victim.Spawned || !IceMagic.IsHeat(dinfo.Def)) return false;
            IceFields m = Of(victim.Map);
            if (m == null || m.fields.Count == 0) return false;
            foreach (Field f in m.fields)
                if (f.kind == IceFieldKind.Vacuum && victim.Position.InHorDistOf(f.center, f.radius)) return true;
            return false;
        }

        public IEnumerable<Field> All => fields;

        /// <summary>Struck at its dead spot: whatever cold holds this cell lets go.</summary>
        public void Dispel(IntVec3 cell) => fields.RemoveAll(f => f.kind != IceFieldKind.Beast && cell.InHorDistOf(f.center, f.radius));
    }

    public class CompProperties_IceField : CompProperties_AbilityEffect
    {
        public IceFieldKind kind;
        public float radius = 8.9f;
        public int durationTicks = 2500;
        public CompProperties_IceField() => compClass = typeof(CompAbilityEffect_IceField);
    }

    /// <summary>Ice Age (an area of killing winter) and Absolute Zero (the air itself frozen out around the caster).</summary>
    public class CompAbilityEffect_IceField : CompAbilityEffect
    {
        public new CompProperties_IceField Props => (CompProperties_IceField)props;

        public override void DrawEffectPreview(LocalTargetInfo target) =>
            GenDraw.DrawRadiusRing(Props.kind == IceFieldKind.Vacuum ? parent.pawn.Position : target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float amp = SpellAmp.For(c);
            if (Props.kind == IceFieldKind.IceAge)
            {
                IceFields.Of(map)?.Add(IceFieldKind.IceAge, c, target.Cell, Props.radius, Props.durationTicks, amp);
                if (FxManager.On) FxManager.Add(map, new FxSnowfall { at = target.Cell.ToVector3Shifted(), radius = Props.radius, life = Props.durationTicks / 60f, seed = Rand.Int });
                return;
            }
            AbsoluteZero(c, map, Props.radius * Mathf.Min(1.5f, amp), Props.durationTicks);
        }

        public static void AbsoluteZero(Pawn c, Map map, float radius, int vacuumTicks)
        {
            IntVec3 at = c.Position;
            FxManager.Shake(4f);
            if (FxManager.On) FxManager.Add(map, new FxAbsoluteZero { at = at.ToVector3Shifted(), radius = radius, life = vacuumTicks / 60f + 1f, seed = Rand.Int });
            IceMagic.PutOutFires(map, at, radius);
            IceMagic.Snow(map, at, radius, 1f);
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, radius, true).OfType<Pawn>().ToList())
            {
                if (p == c || p.Dead || IceSoldiers.IsSoldier(p)) continue;
                if (p.HostileTo(c))
                {
                    // Almost nothing survives inside it.
                    for (int i = 0; i < 3 && !p.Dead; i++) p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicIce, Rand.Range(16f, 24f), 0.8f, -1f, c));
                    if (p.Dead) continue;
                    IceMagic.Hypothermia(p, 0.45f);
                    IceMagic.Freeze(p, 2f, c);
                }
                else if (!RZMod.Settings.absoluteZeroSparesAllies)
                {
                    IceMagic.Chill(p, 0.6f);
                    IceMagic.Hypothermia(p, 0.15f);
                }
            }
            IceFields.Of(map)?.Add(IceFieldKind.Vacuum, c, at, radius, vacuumTicks);
        }
    }

    // ───────────────────────── Cocytus ─────────────────────────

    public class CompProperties_Cocytus : CompProperties_AbilityEffect
    {
        public float radius = 3.9f;
        public float partnerRange = 9.9f;
        public float partnerMana = 0.4f;
        public CompProperties_Cocytus() => compClass = typeof(CompAbilityEffect_Cocytus);
    }

    /// <summary>
    /// Two mages at once: a yin mage hems the enemy in, and fire poured into a Minya turns it into a cage of ice that
    /// tears up the ground and lifts everything inside into the air. It comes down in pieces.
    /// </summary>
    public class CompAbilityEffect_Cocytus : CompAbilityEffect
    {
        public new CompProperties_Cocytus Props => (CompProperties_Cocytus)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public Pawn Partner()
        {
            Pawn c = parent.pawn;
            if (!c.Spawned) return null;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, c.Map, Props.partnerRange, true).OfType<Pawn>())
            {
                if (p == c || p.Dead || p.Downed || p.Faction != c.Faction || p.InMentalState) continue;
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g != null && !g.broken && (g.elements.Contains(ManaElement.Yin) || g.spirits.Contains(ManaElement.Yin))) return p;
            }
            return null;
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (Partner() == null) { reason = "RZ_CocytusNoPartner".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Pawn partner = Partner();
            Hediff_Gate pg = ManaUtility.GateOf(partner);
            if (pg?.Need != null)
            {
                if (pg.Need.CurLevel >= Props.partnerMana) pg.Need.CurLevel -= Props.partnerMana;
                else { float d = Props.partnerMana - pg.Need.CurLevel; pg.Need.CurLevel = 0f; pg.Overdraw(d); }
            }
            IntVec3 cell = target.Cell;
            float amp = SpellAmp.For(c);
            List<Pawn> caught = IceMagic.HostilesNear(c, cell, Props.radius);
            foreach (Pawn p in caught) p.stances?.stunner?.StunFor(420, c, true, true, false);
            if (FxManager.On) FxManager.Add(map, new FxIceCage { at = cell.ToVector3Shifted(), radius = Props.radius, life = 7.5f, seed = Rand.Int });
            if (partner != null && FxManager.On) FxManager.Add(map, new FxBeam { from = partner.DrawPos, to = cell.ToVector3Shifted(), col = ManaUtility.ColorOf(ManaElement.Yin), width = 0.25f, life = 0.8f });
            WitchFactorComponent.Instance?.After(400, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                FxManager.Shake(2.5f);
                foreach (Pawn p in caught)
                {
                    if (p.Dead) continue;
                    for (int i = 0; i < 2 && !p.Dead; i++) p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(12f, 18f) * amp, 0.3f, -1f, c));
                    if (!p.Dead) IceMagic.Freeze(p, 0.7f, c);
                }
                IceMagic.Snow(map, cell, Props.radius + 1f, 0.3f);
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = cell.ToVector3Shifted(), col = IceMagic.Ice, radius = Props.radius, sparks = 30 });
            });
        }
    }

    /// <summary>Ice that thaws: fire on a frozen body frees it, and soldiers of ice take double from heat.</summary>
    public static class IceDamage
    {
        public static void OnDamage(Pawn victim, ref DamageInfo dinfo)
        {
            if (!IceMagic.IsHeat(dinfo.Def)) return;
            IceMagic.Thaw(victim);
            if (IceSoldiers.IsSoldier(victim)) dinfo.SetAmount(dinfo.Amount * 2f);
        }
    }
}
