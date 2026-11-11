using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Magic as the world knows it, deeper: Yang light that pierces and severs, compound magic (lightning, flight,
    // camouflage, a six-element barrier, weather), Julius's prismatic spirit arts, two forbidden arts (Ol Shamak and
    // Al Shario), the warriors' Flow Method, casting without an incantation, Roswaal-style twofold casting, rewriting
    // hostile spells into mana, and magic that breaks loose when a caster watches someone they love die.

    [DefOf]
    public static class RZ_MagicDefOf
    {
        public static HediffDef RZ_Flow;
        public static HediffDef RZ_FlowAwakened;
        public static HediffDef RZ_Overflowed;
        public static HediffDef RZ_OlShamakSeal;
        public static HediffDef RZ_Nect;
        public static HediffDef RZ_Camouflage;
        public static HediffDef RZ_Chilled;
        public static HediffDef RZ_DarknessSleep;
        public static HediffDef RZ_BanisherIllusion;
        public static DamageDef RZ_MagicLight;
        public static DamageDef RZ_MagicFire;
        public static DamageDef RZ_MagicIce;
        public static DamageDef RZ_MagicWind;
        public static DamageDef RZ_MagicEarth;
        public static AbilityDef RZ_FlowMethod;
        static RZ_MagicDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_MagicDefOf));
    }

    public static class MagicArts
    {
        /// <summary>Set while Al Clauzeria's rainbow lands: it tears through Authorities that would otherwise stop it.</summary>
        public static bool PiercingAuthority;

        public static bool OlShamakSealed(Pawn p) => p?.health?.hediffSet?.HasHediff(RZ_MagicDefOf.RZ_OlShamakSeal) == true;

        public static void Hit(Pawn victim, DamageDef def, float amount, float pen, Pawn by, bool pierceAuthority = false)
        {
            PiercingAuthority = pierceAuthority;
            try { victim.TakeDamage(new DamageInfo(def, amount, pen, -1f, by)); }
            finally { PiercingAuthority = false; }
        }

        public static readonly ManaElement[] Six = { ManaElement.Fire, ManaElement.Water, ManaElement.Wind, ManaElement.Earth, ManaElement.Yin, ManaElement.Yang };
    }

    // ───────────────────────── Rays (Jiwald, Al Jiwald, Al Clauzeria) ─────────────────────────

    public class CompProperties_SpellLine : CompProperties_AbilityEffect
    {
        public DamageDef damage;
        public FloatRange amount = new FloatRange(10f, 14f);
        public float armorPenetration = 0.5f;
        public int rays = 1;
        public float spread;           // degrees across all the rays
        public int maxHits = 1;        // per ray; 0 = everything in the line
        public float buildingDamage;   // > 0: goes through walls, wrecking them
        public float width = 0.3f;
        public bool pierceAuthority;
        public bool rainbow;
        public bool tiresSpirits;      // the spirits who made it need a day's rest after
        public bool claw;              // the rays are dragged down across the target like a claw: everything in the fan is cut
        public Color color = new Color(1f, 0.95f, 0.7f);
        public CompProperties_SpellLine() => compClass = typeof(CompAbilityEffect_SpellLine);
    }

    public class CompAbilityEffect_SpellLine : CompAbilityEffect
    {
        public new CompProperties_SpellLine Props => (CompProperties_SpellLine)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float amp = SpellAmp.For(c);
            Vector3 from = c.DrawPos, aim = FxMath.Flat(target.CenterVector3 - from);
            if (aim.sqrMagnitude < 0.01f) return;
            float baseAng = aim.AngleFlat(), range = parent.verb.verbProps.range;
            var clawed = new HashSet<Thing>();
            for (int r = 0; r < Props.rays; r++)
            {
                float ang = baseAng + (Props.rays > 1 ? Props.spread * (r / (float)(Props.rays - 1) - 0.5f) : 0f);
                if (Props.claw) ang += Props.spread * 0.6f;   // they start raised, and come down
                Vector3 dir = FxMath.Dir(ang), end = from + dir * range;
                int hits = 0;
                var done = new HashSet<Thing>();
                IntVec3 last = c.Position;
                for (float d = 1f; d <= range; d += 0.5f)
                {
                    IntVec3 cell = (from + dir * d).ToIntVec3();
                    if (!cell.InBounds(map)) { end = from + dir * d; break; }
                    if (cell == last) continue;
                    last = cell;
                    Building wall = cell.GetEdifice(map);
                    if (wall != null && wall.def.passability == Traversability.Impassable)
                    {
                        if (Props.buildingDamage <= 0f) { end = cell.ToVector3Shifted(); break; }
                        if (done.Add(wall)) wall.TakeDamage(new DamageInfo(Props.damage ?? DamageDefOf.Bomb, Props.buildingDamage * amp, 1f, -1f, c));
                    }
                    bool stop = false;
                    foreach (Thing t in cell.GetThingList(map).ToList())
                    {
                        if (!(t is Pawn p) || p == c || p.Dead || !p.HostileTo(c) || !done.Add(p)) continue;
                        clawed.Add(p);
                        MagicArts.Hit(p, Props.damage, Props.amount.RandomInRange * amp, Props.armorPenetration, c, Props.pierceAuthority);
                        if (Props.maxHits > 0 && ++hits >= Props.maxHits) { stop = true; end = p.DrawPos; break; }
                    }
                    if (stop) break;
                }
                if (!FxManager.On) continue;
                if (Props.claw)
                {
                    FxManager.Add(map, new FxClawRay { from = from, ang = ang, sweep = -Props.spread * 1.2f, range = (end - from).magnitude, col = Props.color, delay = r * 0.03f });
                    continue;
                }
                if (Props.rainbow)
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 side = FxMath.Perp(dir) * ((k - 2.5f) * Props.width * 0.18f);
                        FxManager.Add(map, new FxBeam { from = (FxAnchor)(from + side), to = (FxAnchor)(end + side), col = ManaUtility.ColorOf(MagicArts.Six[k]), width = Props.width * 0.45f, life = 0.7f, impact = k == 0 });
                    }
                else FxManager.Add(map, new FxBeam { from = (FxAnchor)from, to = (FxAnchor)end, col = Props.color, width = Props.width, life = Props.width > 1f ? 0.7f : 0.3f, impact = true });
            }
            // The claw comes down: everything in the fan it sweeps through is cut too.
            if (Props.claw)
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, range, true).OfType<Pawn>().ToList())
                {
                    if (p == c || p.Dead || !p.HostileTo(c) || clawed.Contains(p)) continue;
                    float da = Mathf.Abs(Mathf.DeltaAngle(baseAng, FxMath.Flat(p.DrawPos - from).AngleFlat()));
                    if (da > Props.spread * 0.6f || !GenSight.LineOfSight(c.Position, p.Position, map)) continue;
                    MagicArts.Hit(p, Props.damage, Props.amount.RandomInRange * amp, Props.armorPenetration, c, Props.pierceAuthority);
                }
            if (Props.width > 1f) FxManager.Shake(1.5f);
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (Props.tiresSpirits && g != null) g.TireSpirits(GenDate.TicksPerDay);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawLineBetween(parent.pawn.DrawPos, target.CenterVector3, SimpleColor.Yellow);
        }
    }

    /// <summary>El Jiwald: a heat ray from a fingertip, dragged down across the target like one finger of a claw.</summary>
    public class FxClawRay : FxEffect
    {
        public Vector3 from;
        public float ang, sweep, range = 10f;
        public Color col = Color.white;
        private static readonly List<Vector3> pts = new List<Vector3>(2);
        private static readonly List<float> w = new List<float>(2), w2 = new List<float>(2);

        public FxClawRay() { life = 0.45f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = FxMath.OutCubic(Mathf.Clamp01(age / 0.3f));
            float fade = 1f - Mathf.Clamp01((age - 0.3f) / 0.15f);
            Vector3 end = from + FxMath.Dir(ang + sweep * t) * range;
            pts.Clear(); w.Clear(); w2.Clear();
            pts.Add(from); pts.Add(end);
            w.Add(0.12f * fade); w.Add(0.3f * fade); w2.Add(0.04f * fade); w2.Add(0.1f * fade);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.6f * fade), pts, w, 0.15f, 1f, 0.0025f);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.white, fade), pts, w2, 0.15f, 1f, 0.0026f);
            d.Sprite(FxMats.Glow, FxMath.A(col, fade), end, 0.6f, 0f, 0.0027f);
        }
    }

    // ───────────────────────── Lightning ─────────────────────────

    public class CompProperties_SpellLightning : CompProperties_AbilityEffect
    {
        public int strikes = 3;
        public float radius = 2.9f;
        public CompProperties_SpellLightning() => compClass = typeof(CompAbilityEffect_SpellLightning);
    }

    /// <summary>Fire and water raise a thundercloud, earth and wind make a lightning rod of the target: the bolt comes down.</summary>
    public class CompAbilityEffect_SpellLightning : CompAbilityEffect
    {
        public new CompProperties_SpellLightning Props => (CompProperties_SpellLightning)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Map map = parent.pawn.Map;
            if (map == null) return;
            int n = Mathf.RoundToInt(Props.strikes * SpellAmp.For(parent.pawn));
            for (int i = 0; i < n; i++)
            {
                IntVec3 cell = i == 0 ? target.Cell : CellFinder.RandomClosewalkCellNear(target.Cell, map, Mathf.CeilToInt(Props.radius));
                map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningStrike(map, cell));
            }
        }
    }

    // ───────────────────────── Flying magic ─────────────────────────

    public class CompProperties_SpellFlight : CompProperties_AbilityEffect
    {
        public CompProperties_SpellFlight() => compClass = typeof(CompAbilityEffect_SpellFlight);
    }

    public class CompAbilityEffect_SpellFlight : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))
            {
                if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            if (FxManager.On && p.Map != null)
            {
                FxManager.Add(p.Map, new FxWaves { at = FxAnchor.Of(p), col = new Color(0.8f, 1f, 0.85f), radius = 2.5f, count = 2 });
                FxManager.Add(p.Map, new FxBurst { at = p.DrawPos, col = new Color(1f, 0.95f, 0.7f), radius = 1f });
            }
            JumpUtility.DoJump(p, target, null, parent.verb.verbProps, parent, target, null);
        }
    }

    // ───────────────────────── The six-element barrier ─────────────────────────

    public class CompProperties_SpellBarrier : CompProperties_AbilityEffect
    {
        public float radius = 5.9f;
        public int durationTicks = 1200;
        public CompProperties_SpellBarrier() => compClass = typeof(CompAbilityEffect_SpellBarrier);
    }

    public class CompAbilityEffect_SpellBarrier : CompAbilityEffect
    {
        public new CompProperties_SpellBarrier Props => (CompProperties_SpellBarrier)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            MagicBarriers.Of(c.Map)?.Raise(c, c.Position, Props.radius, Props.durationTicks);
        }
    }

    /// <summary>Domes of all six elements. Nothing fired from outside gets in to anyone of the caster's side within.</summary>
    public class MagicBarriers : MapComponent
    {
        private class Dome { public IntVec3 center; public float radius; public int until; public Faction faction; public Pawn caster; }
        private readonly List<Dome> domes = new List<Dome>();

        public MagicBarriers(Map map) : base(map) { }
        public static MagicBarriers Of(Map map) => map?.GetComponent<MagicBarriers>();

        public void Raise(Pawn caster, IntVec3 at, float radius, int ticks)
        {
            domes.Add(new Dome { center = at, radius = radius, until = Find.TickManager.TicksGame + ticks, faction = caster.Faction, caster = caster });
            if (FxManager.On) FxManager.Add(map, new FxBarrierDome { at = at.ToVector3Shifted(), radius = radius, life = ticks / 60f });
        }

        public override void MapComponentTick()
        {
            if (domes.Count > 0 && Find.TickManager.TicksGame % 60 == 0) domes.RemoveAll(d => Find.TickManager.TicksGame > d.until);
        }

        /// <summary>Struck at its dead spot: any dome over this cell comes apart.</summary>
        public void Dispel(IntVec3 cell) => domes.RemoveAll(d => cell.InHorDistOf(d.center, d.radius));

        public static bool Shields(Pawn victim, DamageInfo dinfo)
        {
            if (!victim.Spawned || dinfo.Def == null || !(dinfo.Def.isRanged || dinfo.Def.isExplosive)) return false;
            MagicBarriers m = Of(victim.Map);
            if (m == null || m.domes.Count == 0) return false;
            foreach (Dome d in m.domes)
            {
                if (!victim.Position.InHorDistOf(d.center, d.radius)) continue;
                if (d.faction != null && victim.Faction != null && d.faction.HostileTo(victim.Faction)) continue;
                Thing from = dinfo.Instigator;
                if (from != null && from.Spawned && from.Map == victim.Map && from.Position.InHorDistOf(d.center, d.radius)) continue;
                if (FxManager.On) FxManager.Add(victim.Map, new FxBurst { at = victim.DrawPos, col = ManaUtility.ColorOf(MagicArts.Six[Rand.Range(0, 6)]), radius = 0.5f, sparks = 6 });
                return true;
            }
            return false;
        }
    }

    public class FxBarrierDome : FxEffect
    {
        public Vector3 at;
        public float radius = 6f;

        public override void Draw(FxDraw d, float age)
        {
            float fade = Mathf.Clamp01(age / 0.5f) * Mathf.Clamp01((life - age) / 1f);
            for (int k = 0; k < 6; k++)
            {
                Color c = ManaUtility.ColorOf(MagicArts.Six[k]);
                float r = radius * 2f * (0.97f + 0.015f * k) + 0.05f * Mathf.Sin(age * 2f + k);
                d.Sprite(FxMats.Ring, FxMath.A(c, 0.35f * fade), at, r, age * (8f + k * 3f), 0.0015f + k * 0.0001f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(new Color(0.85f, 0.9f, 1f), 0.08f * fade), at, radius * 2.2f, 0f, 0.001f);
        }
    }

    // ───────────────────────── Nect ─────────────────────────

    public class CompProperties_SpellNect : CompProperties_AbilityEffect
    {
        public float radius = 7.9f;
        public int maxLinked = 5;
        public CompProperties_SpellNect() => compClass = typeof(CompAbilityEffect_SpellNect);
    }

    /// <summary>Yin and Yang spirits join the Gates of everyone nearby: shared senses, each seeing what the others see.</summary>
    public class CompAbilityEffect_SpellNect : CompAbilityEffect
    {
        public new CompProperties_SpellNect Props => (CompProperties_SpellNect)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            var linked = GenRadial.RadialDistinctThingsAround(c.Position, c.Map, Props.radius, true).OfType<Pawn>()
                .Where(p => !p.Dead && p.RaceProps.Humanlike && SpellFx.Ally(c, p)).Take(Props.maxLinked).ToList();
            foreach (Pawn p in linked)
            {
                Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_MagicDefOf.RZ_Nect);
                if (old != null) p.health.RemoveHediff(old);
                p.health.AddHediff(RZ_MagicDefOf.RZ_Nect);
                if (FxManager.On && p != c) FxManager.Add(c.Map, new FxBeam { from = FxAnchor.Of(c), to = FxAnchor.Of(p), col = new Color(0.85f, 0.75f, 1f), width = 0.12f, life = 1.2f, chain = true, impact = false });
            }
        }
    }

    // ───────────────────────── Weather magic ─────────────────────────

    public class CompProperties_SpellWeather : CompProperties_AbilityEffect
    {
        public CompProperties_SpellWeather() => compClass = typeof(CompAbilityEffect_SpellWeather);
    }

    /// <summary>Weather manipulation: too complex to cast unaided. It needs a glintstone as a catalyst, and the stone is spent.</summary>
    public class CompAbilityEffect_SpellWeather : CompAbilityEffect
    {
        private static readonly string[] Choices = { "Clear", "Rain", "Fog", "FoggyRain", "SnowGentle", "SnowHard", "RainyThunderstorm", "DryThunderstorm" };

        public override bool GizmoDisabled(out string reason)
        {
            if (ManaMods.Glintstone(parent.pawn) == null) { reason = "RZ_WeatherNeedsGlint".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            var opts = new List<FloatMenuOption>();
            foreach (string n in Choices)
            {
                WeatherDef w = DefDatabase<WeatherDef>.GetNamedSilentFail(n);
                if (w == null) continue;
                opts.Add(new FloatMenuOption(w.LabelCap, () =>
                {
                    Thing g = ManaMods.Glintstone(c);
                    if (g == null) return;
                    g.SplitOff(1).Destroy();
                    map.weatherManager.TransitionTo(w);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = FxAnchor.Of(c), col = new Color(0.8f, 0.9f, 1f), radius = 12f, count = 4 });
                    Messages.Message("RZ_WeatherChanged".Translate(c.Named("PAWN"), w.label), c, MessageTypeDefOf.NeutralEvent, false);
                }));
            }
            if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
        }
    }

    // ───────────────────────── Forbidden arts ─────────────────────────

    public class CompProperties_OlShamak : CompProperties_AbilityEffect
    {
        public int sealTicks = 60000;
        public int boundTicks = 480;
        public CompProperties_OlShamak() => compClass = typeof(CompAbilityEffect_OlShamak);
    }

    /// <summary>
    /// Ol Shamak, the anti-Witch art. On someone carrying a Witch Factor it closes a black orb around them: they can't
    /// move, their Gate stops, no Authority answers, and nothing outside can reach in. Anyone else is only bound a while.
    /// </summary>
    public class CompAbilityEffect_OlShamak : CompAbilityEffect
    {
        public new CompProperties_OlShamak Props => (CompProperties_OlShamak)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, c = parent.pawn;
            if (v == null || v.Dead) return;
            // A person becomes an orb anyone can pick up and carry off; an orb around a Witch Factor is unbreakable.
            if (RZMod.Settings.olShamakOrbs && (v.RaceProps.Humanlike || Arc9.Bearer(v)) && Arc9.Seal(c, v) != null) return;
            if (WitchFactorUtility.FactorsOf(v).Any())
            {
                Hediff h = HediffMaker.MakeHediff(RZ_MagicDefOf.RZ_OlShamakSeal, v);
                HediffComp_Disappears gone = h.TryGetComp<HediffComp_Disappears>();
                if (gone != null) gone.ticksToDisappear = Props.sealTicks;
                v.health.AddHediff(h);
                Find.LetterStack.ReceiveLetter("RZ_OlShamakLabel".Translate(), "RZ_OlShamakText".Translate(c.Named("PAWN"), v.Named("TARGET")), LetterDefOf.NeutralEvent, v);
            }
            else v.stances?.stunner?.StunFor(Props.boundTicks, c, false, false, false);
            if (FxManager.On && v.Spawned) FxManager.Add(v.Map, new FxBurst { at = v.DrawPos, col = new Color(0.25f, 0.1f, 0.4f), radius = 1.3f, smoke = new Color(0.02f, 0f, 0.04f, 0.9f) });
        }
    }

    /// <summary>Inside the black orb of Ol Shamak: held still, out of reach.</summary>
    public class Hediff_OlShamakSeal : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.Spawned && pawn.IsHashIntervalTick(60, delta)) pawn.stances?.stunner?.StunFor(90, null, false, false, false);
        }
    }

    public class CompProperties_StarFall : CompProperties_AbilityEffect
    {
        public float radius = 7.9f;
        public int damage = 90;
        public float delay = 2.5f;
        public CompProperties_StarFall() => compClass = typeof(CompAbilityEffect_StarFall);
    }

    /// <summary>Al Shario: draw down one of the burning stars of mana by the pull between like mana. Nothing under it survives.</summary>
    public class CompAbilityEffect_StarFall : CompAbilityEffect
    {
        public new CompProperties_StarFall Props => (CompProperties_StarFall)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            IntVec3 cell = target.Cell;
            if (FxManager.On) FxManager.Add(map, new FxFallingStar { at = cell.ToVector3Shifted(), life = Props.delay + 0.1f });
            Messages.Message("RZ_StarFalling".Translate(c.Named("PAWN")), new TargetInfo(cell, map), MessageTypeDefOf.ThreatBig, false);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(Props.delay), () =>
            {
                if (!Find.Maps.Contains(map)) return;
                GenExplosion.DoExplosion(cell, map, Props.radius, DamageDefOf.Bomb, c, Props.damage);
                foreach (IntVec3 x in GenRadial.RadialCellsAround(cell, Props.radius * 0.7f, true))
                    if (x.InBounds(map) && Rand.Chance(0.3f)) FireUtility.TryStartFireIn(x, map, 0.5f, c);
                FxManager.Shake(5f);
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxBurst { at = cell.ToVector3Shifted(), col = new Color(1f, 0.95f, 0.8f), radius = Props.radius, sparks = 40 });
                    FxManager.Add(map, new FxWaves { at = cell.ToVector3Shifted(), col = new Color(1f, 0.85f, 0.5f), radius = Props.radius * 1.6f, count = 4 });
                }
            });
        }
    }

    /// <summary>A star coming down out of the sky, its trail burning, onto the target.</summary>
    public class FxFallingStar : FxEffect
    {
        public Vector3 at;
        private static readonly List<Vector3> pts = new List<Vector3>(12);
        private static readonly List<float> w = new List<float>(12), w2 = new List<float>(12);

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / Mathf.Max(0.1f, life - 0.1f));
            Vector3 start = at + new Vector3(-14f, 0f, 22f);
            Vector3 head = Vector3.Lerp(start, at, FxMath.InCubic(t));
            pts.Clear(); w.Clear(); w2.Clear();
            for (int k = 0; k < 10; k++)
            {
                float s = k / 9f;
                pts.Add(Vector3.Lerp(head, start, s * 0.45f));
                w.Add(Mathf.Lerp(1.6f, 0.05f, s)); w2.Add(Mathf.Lerp(0.6f, 0.02f, s));
            }
            d.Ribbon(FxMats.GlowStrip, new Color(1f, 0.6f, 0.25f, 0.7f), pts, w, 0f, 1f, 0.004f);
            d.Ribbon(FxMats.GlowStrip, new Color(1f, 0.95f, 0.8f, 1f), pts, w2, 0f, 1f, 0.0045f);
            d.Sprite(FxMats.Glow, new Color(1f, 0.9f, 0.7f, 1f), head, 2.4f + 2f * t, 0f, 0.005f);
            // A growing ring on the ground where it will land.
            d.Sprite(FxMats.Ring, new Color(1f, 0.6f, 0.3f, 0.6f * t), at, 3f + 10f * t, age * 30f, d.Ground + 0.002f);
        }
    }

    // ───────────────────────── The Flow Method ─────────────────────────

    public class CompProperties_FlowMethod : CompProperties_AbilityEffect
    {
        public float restCost = 0.08f;
        public CompProperties_FlowMethod() => compClass = typeof(CompAbilityEffect_FlowMethod);
    }

    /// <summary>
    /// Mana run through the body instead of out of it: a warrior's art, not a mage's. Harder, faster, stronger for a
    /// while. Those born with it (melee 18+) do it without tiring and hold it twice as long.
    /// </summary>
    public class CompAbilityEffect_FlowMethod : CompAbilityEffect
    {
        public new CompProperties_FlowMethod Props => (CompProperties_FlowMethod)props;

        private bool Master => (parent.pawn.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 18 || Cecilus.Is(parent.pawn);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_MagicDefOf.RZ_Flow);
            // A toggle: run it again to let the mana settle.
            if (old != null)
            {
                p.health.RemoveHediff(old);
                parent.StartCooldown(180);
                if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_FlowReleased".Translate(), new Color(0.85f, 0.9f, 1f), 2f);
                return;
            }
            Hediff h = HediffMaker.MakeHediff(RZ_MagicDefOf.RZ_Flow, p);
            HediffComp_Disappears gone = h.TryGetComp<HediffComp_Disappears>();
            if (gone != null) gone.ticksToDisappear = Mathf.Max(60, (Master ? RZMod.Settings.flowMasterSeconds : RZMod.Settings.flowSeconds) * 60);
            p.health.AddHediff(h);
            if (!Master) SlothUtility.DrainRest(p, Props.restCost);
            if (FxManager.On && p.Spawned) FxManager.Add(p.Map, new FxAura { pawn = p, col = new Color(0.85f, 0.9f, 1f), size = 1f, life = 1.4f });
        }

        public override string ExtraTooltipPart() => Master ? "RZ_FlowMaster".Translate() : "RZ_RestCost".Translate(Props.restCost.ToStringPercent());
    }

    /// <summary>
    /// Who has the Flow Method: any fighter of real skill (melee 10+), and anyone whose unused Gate burst open once in
    /// a moment of mortal danger.
    /// </summary>
    public class MagicPassives : MapComponent
    {
        public MagicPassives(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 600 != 211 || RZ_MagicDefOf.RZ_FlowMethod == null) return;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p.abilities == null || p.skills == null || !p.RaceProps.Humanlike) continue;
                SoulMarriage.Sync(p);
                // Colonists learn it in the grimoire's martial arts tree; everyone else picks it up with skill, as before.
                bool should = RZMod.Settings.flowMethod && (Cecilus.Is(p) || (Progression.Applies(p)
                    ? Progression.MartialKnown(p, RZ_MagicDefOf.RZ_FlowMethod)
                    : (p.skills.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= RZMod.Settings.flowMinMelee || p.health.hediffSet.HasHediff(RZ_MagicDefOf.RZ_FlowAwakened)));
                bool has = p.abilities.GetAbility(RZ_MagicDefOf.RZ_FlowMethod, true) != null;
                if (should && !has) p.abilities.GainAbility(RZ_MagicDefOf.RZ_FlowMethod);
                else if (!should && has) p.abilities.RemoveAbility(RZ_MagicDefOf.RZ_FlowMethod);
            }
        }

        /// <summary>In mortal danger, a Gate that never opened may open on its own, and the body learns the Flow Method.</summary>
        public static void MaybeAwaken(Pawn p)
        {
            if (!RZMod.Settings.flowMethod || !RZMod.Settings.flowAwakening) return;
            if (p.skills == null || !p.RaceProps.Humanlike || p.Dead || p.health.summaryHealth.SummaryHealthPercent > 0.4f) return;
            if ((p.skills.GetSkill(SkillDefOf.Melee)?.Level ?? 0) < 5 || p.health.hediffSet.HasHediff(RZ_MagicDefOf.RZ_FlowAwakened)) return;
            if (p.abilities?.GetAbility(RZ_MagicDefOf.RZ_FlowMethod, true) != null || !Rand.Chance(0.03f)) return;
            p.health.AddHediff(RZ_MagicDefOf.RZ_FlowAwakened);
            if (Progression.Applies(p))
            {
                // The body felt it once. Now it can be learned, whatever the skill.
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Messages.Message("RZ_FlowAwakenedLearn".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent);
                return;
            }
            p.abilities?.GainAbility(RZ_MagicDefOf.RZ_FlowMethod);
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Messages.Message("RZ_FlowAwakened".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent);
        }
    }

    // ───────────────────────── Mastery: no incantation, twofold casting, rewriting ─────────────────────────

    /// <summary>A caster deep in an element's practice needs no incantation: its spells come faster.</summary>
    [HarmonyPatch(typeof(Verb), nameof(Verb.WarmupTime), MethodType.Getter)]
    public static class Patch_Verb_WarmupTime_Incantation
    {
        public static void Postfix(Verb __instance, ref float __result)
        {
            if (!RZMod.Settings.silentCasting || !(__instance is Verb_CastAbility v) || v.ability?.pawn == null) return;
            SpellInfo s = v.ability.def.GetModExtension<SpellInfo>();
            if (s == null || s.spirit || s.Compound) return;
            Hediff_Gate g = ManaUtility.GateOf(v.ability.pawn);
            if (g == null) return;
            float pr = g.Practice(s.PracticedElement(g));
            if (pr >= 1500f) __result *= 0.6f;
            else if (pr >= 600f) __result *= 0.8f;
        }
    }

    /// <summary>
    /// Multiplefold magic: a prodigy with more than one element now and then casts the same spell twice at once
    /// (Roswaal managed six; Ezzo two).
    /// </summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityActivate_Twofold
    {
        public static void Postfix(Ability __instance, LocalTargetInfo target, LocalTargetInfo dest, bool __result)
        {
            if (!__result || __instance?.pawn == null || !RZMod.Settings.twofold) return;
            SpellInfo s = __instance.def.GetModExtension<SpellInfo>();
            if (s == null || s.forbidden || s.tier >= 3) return;
            Hediff_Gate g = ManaUtility.GateOf(__instance.pawn);
            if (g == null || g.broken) return;
            // A spirit knight lets two spirits cast at once; a prodigy casts a spell twice over.
            bool weave = s.spirit && s.tier == 0 && g.spirits.Count >= 4 && Rand.Chance(g.bloomed ? 0.3f : 0.15f);
            bool twice = !s.spirit && !s.Compound && g.aptitude >= 4 && g.elements.Count >= 2 && Rand.Chance(0.15f);
            // Sixfold casting: every ordinary spell goes off once per element held, and the body pays for each extra.
            int extra = !s.Compound && !s.spirit && __instance.def.comps?.Any(c => c is CompProperties_GiveHediff gh && gh.hediff == RZ_RoswaalDefOf.RZ_Multifold) != true ? MultifoldCasting.Extra(__instance.pawn) : 0;
            if (extra > 0)
            {
                try
                {
                    for (int i = 0; i < extra; i++)
                        foreach (CompAbilityEffect c in __instance.EffectComps)
                            if (!(c is CompAbilityEffect_Spell)) c.Apply(target, dest);
                    Hediff od = __instance.pawn.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? __instance.pawn.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
                    od.Severity += 0.02f * extra;
                    if (__instance.pawn.Spawned) MoteMaker.ThrowText(__instance.pawn.DrawPos, __instance.pawn.Map, "RZ_Multifold".Translate(extra + 1), new Color(0.85f, 0.85f, 1f), 2f);
                }
                catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Multifold cast failed: {e}", 0x52A91); }
                return;
            }
            if (!weave && !twice) return;
            try
            {
                foreach (CompAbilityEffect c in __instance.EffectComps)
                    if (!(c is CompAbilityEffect_Spell)) c.Apply(target, dest);
                if (__instance.pawn.Spawned) MoteMaker.ThrowText(__instance.pawn.DrawPos, __instance.pawn.Map, "RZ_Twofold".Translate(), new Color(0.85f, 0.85f, 1f), 2f);
            }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Twofold cast failed: {e}", 0x52A90); }
        }
    }

    public static class MagicDefense
    {
        /// <summary>A prodigy can rewrite a hostile spell's composition mid-flight and drink it in as mana.</summary>
        public static bool TryRewrite(Pawn p, DamageInfo dinfo)
        {
            if (!RZMod.Settings.rewriting || dinfo.Def == null || !dinfo.Def.HasModExtension<MagicDamage>()) return false;
            Hediff_Gate g = ManaUtility.GateOf(p);
            // The more of magic's composition a mage commands, the surer the rewrite: Roswaal, holding all six, half the time.
            if (g == null || g.broken || g.aptitude < 4 || p.Downed || !p.Awake() || g.Need == null || !Rand.Chance(Mathf.Min(0.5f, 0.25f + 0.05f * (g.elements.Count - 2)))) return false;
            g.Need.CurLevel = Mathf.Min(g.Need.MaxLevel, g.Need.CurLevel + dinfo.Amount * 0.02f);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Rewritten".Translate(), new Color(0.75f, 0.85f, 1f), 1.8f);
            return true;
        }
    }

    // ───────────────────────── When magic breaks loose ─────────────────────────

    /// <summary>
    /// A gifted caster who watches someone they love die may lose control of their magic entirely, the way Emilia
    /// froze all of Elior Forest, and herself with it.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill_Overflow
    {
        private static readonly Dictionary<int, int> lastOverflow = new Dictionary<int, int>();

        public static void Prefix(Pawn __instance, out (Map, IntVec3) __state) =>
            __state = __instance != null && __instance.Spawned ? (__instance.Map, __instance.Position) : (null, IntVec3.Invalid);

        public static void Postfix(Pawn __instance, (Map, IntVec3) __state)
        {
            (Map map, IntVec3 at) = __state;
            if (map == null || __instance == null || !__instance.Dead || !RZMod.Settings.mana || !RZMod.Settings.magicOverflow || !__instance.RaceProps.Humanlike) return;
            try
            {
                foreach (Pawn w in map.mapPawns.AllPawnsSpawned.ToList())
                {
                    if (w == __instance || w.Dead || w.Downed || !w.RaceProps.Humanlike || !w.Position.InHorDistOf(at, 22f)) continue;
                    Hediff_Gate g = ManaUtility.GateOf(w);
                    if (g == null || g.broken || g.aptitude < 3 || g.elements.Count == 0) continue;
                    bool loved = w.GetRelations(__instance).Any(r => r.familyByBloodRelation || r == PawnRelationDefOf.Lover || r == PawnRelationDefOf.Spouse || r == PawnRelationDefOf.Fiance)
                                 || (w.relations?.OpinionOf(__instance) ?? 0) >= 75;
                    if (!loved) continue;
                    int now = Find.TickManager.TicksGame;
                    if (lastOverflow.TryGetValue(w.thingIDNumber, out int t) && now - t < 10 * GenDate.TicksPerDay) continue;
                    if (!Rand.Chance(RZMod.Settings.overflowChance)) continue;
                    lastOverflow[w.thingIDNumber] = now;
                    Overflow(w, g, __instance);
                }
            }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Magic overflow failed: {e}", 0x52A91); }
        }

        public static void Overflow(Pawn w, Hediff_Gate g, Pawn lost)
        {
            Map map = w.Map;
            ManaElement e = g.elements[0];
            const float R = 11.9f;
            Color col = ManaUtility.ColorOf(e);
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(w.Position, map, R, true).ToList())
            {
                if (t is Pawn p && p != w && !p.Dead)
                {
                    switch (e)
                    {
                        case ManaElement.Water:
                            p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicIce, 14f, 0.5f, -1f, w));
                            if (!p.Dead) { p.health.AddHediff(RZ_MagicDefOf.RZ_Chilled); p.stances?.stunner?.StunFor(360, w, false, false, false); }
                            break;
                        case ManaElement.Fire: p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicFire, 16f, 0.4f, -1f, w)); break;
                        case ManaElement.Wind: for (int i = 0; i < 2 && !p.Dead; i++) p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicWind, 9f, 0.4f, -1f, w)); break;
                        case ManaElement.Earth: p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicEarth, 15f, 0.4f, -1f, w)); if (!p.Dead) p.stances?.stunner?.StunFor(240, w, false, false, false); break;
                        case ManaElement.Yin: if (RZ_MagicDefOf.RZ_DarknessSleep != null) p.health.AddHediff(RZ_MagicDefOf.RZ_DarknessSleep); break;
                        default:
                            p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicLight, 12f, 0.4f, -1f, w));
                            if (!p.Dead) p.health.AddHediff(RZ_MagicDefOf.RZ_BanisherIllusion);
                            break;
                    }
                }
                else if (e == ManaElement.Earth && t is Building b && b.def.useHitPoints) b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 60f, 1f, -1f, w));
            }
            foreach (IntVec3 c in GenRadial.RadialCellsAround(w.Position, R, true))
            {
                if (!c.InBounds(map)) continue;
                if (e == ManaElement.Water) map.snowGrid.AddDepth(c, 0.8f);
                else if (e == ManaElement.Fire && Rand.Chance(0.25f)) FireUtility.TryStartFireIn(c, map, 0.5f, w);
            }
            // It takes the caster too: frozen in their own ice, burned out, emptied.
            Hediff h = w.health.AddHediff(RZ_MagicDefOf.RZ_Overflowed);
            g.damage = Mathf.Min(0.95f, g.damage + 0.3f);
            if (g.Need != null) g.Need.CurLevel = 0f;
            FxManager.Shake(3f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = FxAnchor.Of(w), col = col, radius = R, count = 5 });
                FxManager.Add(map, new FxBurst { at = FxAnchor.Of(w), col = col, radius = 3f, sparks = 30 });
                FxManager.Add(map, new FxMist { at = FxAnchor.Of(w), col = FxMath.A(col, 0.4f), radius = R * 0.7f, glow = true, life = 4f });
            }
            Find.LetterStack.ReceiveLetter("RZ_OverflowLabel".Translate(), "RZ_OverflowText".Translate(w.Named("PAWN"), lost.Named("LOST"), ManaUtility.Label(e)), LetterDefOf.NegativeEvent, w);
        }
    }

    // ───────────────────────── Yang's unreliable strength ─────────────────────────

    /// <summary>
    /// Yang strengthening is famously unreliable: it depends on the caster's state of mind and the mana, and the body
    /// it strengthens often feels like someone else's. The better the mood, the better the odds.
    /// </summary>
    public class Hediff_YangBlessing : HediffWithComps
    {
        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (!RZMod.Settings.yangVariance) { Severity = 0.75f; return; }
            float mood = pawn.needs?.mood?.CurLevel ?? 0.5f;
            Severity = Mathf.Clamp(Rand.Value * 0.85f + (mood - 0.5f) * 0.5f + 0.1f, 0.01f, 1f);
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>
    /// Optical camouflage: Yang bends the light, Wind hides the presence. It holds only while the caster keeps still;
    /// moving breaks it.
    /// </summary>
    public class Hediff_Camouflage : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (ageTicks > 60 && pawn.Spawned && pawn.pather != null && pawn.pather.MovingNow) pawn.health.RemoveHediff(this);
        }
    }

    public static class MagicArtsFx
    {
        /// <summary>Ol Shamak's black orb around whoever it holds.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (!MagicArts.OlShamakSealed(p)) return;
            Vector3 c = p.DrawPos;
            float pulse = 1f + 0.03f * Mathf.Sin(clock * 1.7f);
            d.Sprite(FxMats.Glow, new Color(0.35f, 0.1f, 0.55f, 0.5f), c, 2.6f * pulse, 0f, 0.002f);
            d.Sprite(FxMats.Puff, new Color(0.01f, 0f, 0.02f, 0.95f), c, 1.9f * pulse, clock * 10f, 0.0025f);
            d.Sprite(FxMats.Puff, new Color(0.02f, 0f, 0.04f, 0.9f), c, 1.6f * pulse, -clock * 14f, 0.0026f);
            d.Sprite(FxMats.Ring, new Color(0.55f, 0.3f, 0.9f, 0.7f), c, 2f * pulse, clock * 20f, 0.003f);
        }
    }
}
