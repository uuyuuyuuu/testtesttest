using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The rest of the forbidden Ol rank, one for every element that didn't have one. Like Ol Shamak, each survives only
    // in a forbidden grimoire, needs a gifted Gate, and costs the caster: the Od burns.
    //
    //  - Ol Goa (fire): a second sun. It forms over the target, swelling for three seconds (long enough to run, for
    //    whoever has the sense to), then comes down, and everything near where it lands burns.
    //  - Ol Huma (water): the deep sea, called up as a sphere. It swallows everyone in it and holds them there, unable
    //    to breathe, for ten seconds; then it bursts, putting out every fire around.
    //  - Ol Fura (wind): heaven's cut. A single stroke of wind forty-five cells long that cuts through flesh, trees and
    //    walls alike and throws people aside.
    //  - Ol Dona (earth): a mountain grave. The ground heaves, a ring of living rock rises around the target and walls
    //    them in, and whoever stood at its heart is crushed.
    //  - Ol Jiwald (yang): a dawn without end. A pillar of white light for six seconds: friends inside are healed and
    //    their miasma burned away; enemies burn, and the dead, witchbeasts and Witch Factor bearers three times over.

    public enum OlKind { Goa, Huma, Fura, Dona, Jiwald }

    public class CompProperties_OlSpell : CompProperties_AbilityEffect
    {
        public OlKind kind;
        public float radius = 6.9f;
        public float odBurn = 0.5f;
        public CompProperties_OlSpell() => compClass = typeof(CompAbilityEffect_OlSpell);
    }

    public class CompAbilityEffect_OlSpell : CompAbilityEffect
    {
        public new CompProperties_OlSpell Props => (CompProperties_OlSpell)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.kind == OlKind.Fura)
            {
                Pawn c = parent.pawn;
                Vector3 dir = (target.CenterVector3 - c.DrawPos).normalized;
                GenDraw.DrawLineBetween(c.DrawPos, c.DrawPos + FxMath.Flat(dir) * 45f, SimpleColor.White);
            }
            else GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Burn(c);
            switch (Props.kind)
            {
                case OlKind.Goa: Sun(c, map, target.Cell); break;
                case OlKind.Huma: Deep(c, map, target.Cell); break;
                case OlKind.Fura: Cut(c, map, target.CenterVector3); break;
                case OlKind.Dona: Grave(c, map, target.Cell); break;
                case OlKind.Jiwald: Dawn(c, map, target.Cell); break;
            }
        }

        /// <summary>The price of a forbidden art: the Od itself burns.</summary>
        private void Burn(Pawn c)
        {
            if (RZ_ManaDefOf.RZ_OdDrain == null) return;
            Hediff od = c.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? c.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
            od.Severity += Props.odBurn;
        }

        private static void Hurt(Pawn p, DamageDef d, float amount, Pawn by, float pen = 0.5f)
        {
            if (p == null || p.Dead) return;
            var di = new DamageInfo(d ?? DamageDefOf.Blunt, amount, pen, -1f, by);
            p.TakeDamage(di);
        }

        // ───── Ol Goa ─────

        private void Sun(Pawn c, Map map, IntVec3 at)
        {
            float r = Props.radius;
            if (FxManager.On) FxManager.Add(map, new FxSun { at = at.ToVector3Shifted(), radius = r * 0.45f, life = 3.4f });
            RZSfx.Play("ChargeFire", map, at.ToVector3Shifted());
            RZSfx.Play("ChargeFire", map, at.ToVector3Shifted(), 1.2f);
            WitchFactorComponent.Instance?.After(180, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                FxManager.Shake(6f);
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(1f, 0.6f, 0.2f), radius = r * 0.7f, sparks = 50, smoke = new Color(0.25f, 0.12f, 0.08f, 0.7f) });
                    FxManager.Add(map, new FxWaves { at = at.ToVector3Shifted(), col = new Color(1f, 0.55f, 0.2f), radius = r + 2f, count = 3, silent = true });
                }
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, r, true).OfType<Pawn>().ToList())
                {
                    float f = 1f - p.Position.DistanceTo(at) / (r + 1f);
                    Hurt(p, RZ_MagicDefOf.RZ_MagicFire ?? DamageDefOf.Flame, 30f + 55f * f, c, 0.6f);
                }
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(at, r, true))
                    if (cell.InBounds(map) && Rand.Chance(0.45f)) FireUtility.TryStartFireIn(cell, map, Rand.Range(0.4f, 1f), c);
            });
        }

        // ───── Ol Huma ─────

        private void Deep(Pawn c, Map map, IntVec3 at)
        {
            float r = Props.radius * 0.85f;
            var held = GenRadial.RadialDistinctThingsAround(at, map, r, true).OfType<Pawn>().Where(p => p != c && !p.Dead && p.HostileTo(c)).ToList();
            if (FxManager.On) FxManager.Add(map, new FxDeepSphere { at = at.ToVector3Shifted(), radius = r, life = 10.5f });
            RZSfx.Play("CastWater", map, at.ToVector3Shifted());
            foreach (Pawn p in held) p.stances?.stunner?.StunFor(600, c, false, false);
            for (int k = 1; k <= 5; k++)
            {
                int kk = k;
                WitchFactorComponent.Instance?.After(kk * 120, () =>
                {
                    if (!Find.Maps.Contains(map)) return;
                    foreach (Pawn p in held.Where(p => p.Spawned && !p.Dead && p.Position.InHorDistOf(at, r + 1f)))
                    {
                        var di = new DamageInfo(DamageDefOf.Blunt, 7f, 1f, -1f, c);
                        di.SetIgnoreArmor(true);
                        p.TakeDamage(di);   // no breath to be had in it
                    }
                    if (kk == 5)
                    {
                        RZSfx.Play("HitWater", map, at.ToVector3Shifted(), 0f, 1f);
                        if (FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(0.3f, 0.55f, 1f), radius = r, sparks = 30, silent = true });
                        foreach (Fire f in GenRadial.RadialDistinctThingsAround(at, map, r * 2f, true).OfType<Fire>().ToList()) f.Destroy();
                    }
                });
            }
        }

        // ───── Ol Fura ─────

        private void Cut(Pawn c, Map map, Vector3 toward)
        {
            Vector3 from = c.DrawPos, dir = FxMath.Flat(toward - from).normalized;
            if (dir.sqrMagnitude < 0.01f) return;
            Vector3 side = FxMath.Perp(dir);
            var hit = new HashSet<Thing>();
            for (float s = 1.5f; s <= 45f; s += 0.5f)
                for (int w = -1; w <= 1; w++)
                {
                    IntVec3 cell = (from + dir * s + side * w).ToIntVec3();
                    if (!cell.InBounds(map)) continue;
                    foreach (Thing t in cell.GetThingList(map).ToList())
                    {
                        if (t == c || !hit.Add(t)) continue;
                        if (t is Pawn p)
                        {
                            Hurt(p, RZ_MagicDefOf.RZ_MagicWind ?? DamageDefOf.Cut, 55f, c, 0.6f);
                            if (!p.Dead && p.Spawned)
                            {
                                IntVec3 thrown = (p.DrawPos + side * (w >= 0 ? 3f : -3f)).ToIntVec3();
                                if (thrown.InBounds(map) && thrown.Standable(map)) { p.Position = thrown; p.Notify_Teleported(true, false); }
                            }
                        }
                        else if (t is Plant pl && pl.def.plant?.IsTree == true) pl.TakeDamage(new DamageInfo(DamageDefOf.Cut, 500f, 1f, -1f, c));
                        else if (t is Building b && b.def.useHitPoints) b.TakeDamage(new DamageInfo(DamageDefOf.Cut, 160f, 1f, -1f, c));
                    }
                }
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBeam { from = from, to = from + dir * 45f, col = new Color(0.75f, 1f, 0.8f), width = 0.9f, life = 0.7f, impact = false, silent = true });
                for (int k = 0; k < 9; k++)
                    FxManager.Add(map, new FxSlash { at = from + dir * (3f + k * 5f), dir = dir, col = new Color(0.8f, 1f, 0.85f), radius = 2.2f, delay = k * 0.03f, silent = k > 0 });
            }
            RZSfx.Play("SlashHeavy", map, from);
            RZSfx.Play("CastWind", map, from + dir * 20f, 0.1f);
            FxManager.Shake(2.5f);
        }

        // ───── Ol Dona ─────

        private void Grave(Pawn c, Map map, IntVec3 at)
        {
            float r = Props.radius * 0.8f;
            ThingDef rock = DefDatabase<ThingDef>.GetNamedSilentFail("Granite") ?? DefDatabase<ThingDef>.GetNamedSilentFail("Sandstone");
            if (FxManager.On)
            {
                FxManager.Add(map, new FxQuakeCracks { at = at.ToVector3Shifted(), radius = r + 1.5f });
                FxManager.Add(map, new FxRockSpikes { at = at.ToVector3Shifted(), radius = r, count = 18, height = 1.8f, silent = true });
            }
            FxManager.Shake(4f);
            RZSfx.Play("HitEarth", map, at.ToVector3Shifted());
            WitchFactorComponent.Instance?.After(40, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                // the heart of it is crushed
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, 2.5f, true).OfType<Pawn>().Where(p => p != c).ToList())
                {
                    Hurt(p, RZ_MagicDefOf.RZ_MagicEarth ?? DamageDefOf.Crush, 45f, c, 0.5f);
                    if (!p.Dead) p.stances?.stunner?.StunFor(240, c, false, false);
                }
                // and a ring of living rock closes over it
                if (rock == null) return;
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(at, r + 0.6f, true).Where(x => x.DistanceTo(at) > r - 0.6f))
                {
                    if (!cell.InBounds(map) || cell.GetEdifice(map) != null || cell.GetFirstPawn(map) != null || !cell.Walkable(map)) continue;
                    GenSpawn.Spawn(rock, cell, map, WipeMode.VanishOrMoveAside);
                }
                RZSfx.Play("BoomBig", map, at.ToVector3Shifted(), 0f, 0.6f);
            });
        }

        // ───── Ol Jiwald ─────

        private void Dawn(Pawn c, Map map, IntVec3 at)
        {
            float r = Props.radius * 0.75f;
            if (FxManager.On)
            {
                FxManager.Add(map, new FxLightPillar { at = at.ToVector3Shifted(), radius = r, height = 12f, life = 6.2f });
                FxManager.Add(map, new FxRays { at = at.ToVector3Shifted(), length = r + 2f, count = 20, life = 6f });
            }
            RZSfx.Play("CastLight", map, at.ToVector3Shifted());
            for (int k = 0; k < 6; k++)
            {
                int kk = k;
                WitchFactorComponent.Instance?.After(kk * 60, () =>
                {
                    if (!Find.Maps.Contains(map)) return;
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, r, true).OfType<Pawn>().ToList())
                    {
                        if (p.Dead) continue;
                        if (!p.HostileTo(c))
                        {
                            foreach (Hediff_Injury h in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).ToList()) h.Heal(h.Severity * 0.15f + 0.5f);
                            if (kk == 5 && RZ_MiasmaDefOf.RZ_MiasmaSickness != null)
                            {
                                Hediff mi = p.health.hediffSet.GetFirstHediffOfDef(RZ_MiasmaDefOf.RZ_MiasmaSickness);
                                if (mi != null) p.health.RemoveHediff(mi);   // the light burns the miasma out of them
                            }
                            continue;
                        }
                        bool dark = Undead.Is(p) || p.def.defName.StartsWith("RZ_") && p.RaceProps.Animal || WitchFactorUtility.FactorsOf(p).Any();
                        Hurt(p, RZ_MagicDefOf.RZ_MagicLight ?? DamageDefOf.Burn, dark ? 30f : 10f, c, 0.8f);
                    }
                    if (kk == 5) RZSfx.Play("HitLight", map, at.ToVector3Shifted());
                });
            }
        }
    }

    /// <summary>A second sun: swelling, burning white at the heart, its corona turning.</summary>
    public class FxSun : FxEffect
    {
        public FxAnchor at;
        public float radius = 2f;
        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map) + new Vector3(0f, 0f, 1.2f * (1f - Mathf.Clamp01((age - 2.6f) / 0.4f)));
            float grow = FxMath.OutCubic(Mathf.Min(1f, age / 2.6f));
            float fall = Mathf.Clamp01((age - 2.6f) / 0.4f);
            float r = radius * (0.3f + 0.7f * grow) * (1f - 0.3f * fall);
            float a = 1f - Mathf.Clamp01((age - 3f) / 0.4f);
            d.Sprite(FxMats.Glow, FxMath.A(new Color(1f, 0.5f, 0.15f), 0.5f * a), at.Pos(map), r * 5f, 0f, d.Ground);
            d.Sprite(FxMats.Glow, FxMath.A(new Color(1f, 0.6f, 0.2f), 0.9f * a), c, r * 3f, 0f, 0.004f);
            d.Sprite(FxMats.Flash, FxMath.A(new Color(1f, 0.8f, 0.4f), 0.8f * a), c, r * 3.4f, age * 40f, 0.0042f);
            d.Sprite(FxMats.Flash, FxMath.A(new Color(1f, 0.6f, 0.2f), 0.6f * a), c, r * 4f, -age * 25f + 22f, 0.0041f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, a), c, r * 1.3f, 0f, 0.0045f);
            d.Sprite(FxMats.Ring, FxMath.A(new Color(1f, 0.7f, 0.3f), 0.5f * a * (0.6f + 0.4f * Mathf.Sin(age * 9f))), c, r * 2.2f, 0f, 0.0043f);
        }
    }

    /// <summary>A sphere of deep water, turning slowly, with breath that won't come rising through it.</summary>
    public class FxDeepSphere : FxEffect
    {
        public FxAnchor at;
        public float radius = 5f;
        public override void Draw(FxDraw d, float age)
        {
            Vector3 c = at.Pos(map);
            float inT = FxMath.OutBack(Mathf.Min(1f, age / 0.5f));
            float outA = 1f - Mathf.Clamp01((age - (life - 0.5f)) / 0.5f);
            float r = radius * 2f * inT;
            d.Sprite(FxMats.Glow, FxMath.A(new Color(0.15f, 0.35f, 0.8f), 0.55f * outA), c, r * 1.15f, 0f, 0.0025f);
            d.Sprite(FxMats.Smoke[0], FxMath.A(new Color(0.2f, 0.45f, 0.9f, 0.6f), 0.45f * outA), c, r, age * 12f, 0.0026f);
            d.Sprite(FxMats.Smoke[1], FxMath.A(new Color(0.3f, 0.6f, 1f, 0.5f), 0.35f * outA), c, r * 0.8f, -age * 18f, 0.0027f);
            d.Sprite(FxMats.Shock, FxMath.A(new Color(0.6f, 0.85f, 1f), 0.6f * outA), c, r * 1.02f, age * 8f, 0.0028f);
            for (int k = 0; k < 14; k++)
            {
                float ph = (age * 0.6f + FxMath.Range(seed, k, 0f, 1f)) % 1f;
                float ang = FxMath.Range(seed, k + 30, 0f, 360f);
                Vector3 p = c + FxMath.Dir(ang) * radius * 0.7f * FxMath.Range(seed, k + 60, 0.1f, 1f) + Vector3.forward * (ph * radius * 0.8f - radius * 0.4f);
                d.Sprite(FxMats.Ring, FxMath.A(new Color(0.85f, 0.95f, 1f), Mathf.Sin(ph * Mathf.PI) * 0.8f * outA), p, 0.22f, 0f, 0.0029f);
            }
        }
    }
}
