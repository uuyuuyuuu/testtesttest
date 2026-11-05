using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Lagmite, crystals and what people make of them: fire stones that explode (thrown, or buried as Otto's mines),
    // Night Banishers, crystal lamps that drink daylight, time crystals, and the Vollachian Magic Crystal Cannon.

    [DefOf]
    public static class RZ_LagmiteDefOf
    {
        public static ThingDef RZ_FireLagmite;
        public static ThingDef RZ_NightBanisher;
        public static ThingDef RZ_NightBanisherLight;
        public static HediffDef RZ_BanisherIllusion;
        static RZ_LagmiteDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_LagmiteDefOf));
    }

    // ───────────────────────── Throwing things you carry ─────────────────────────

    /// <summary>On an item: carrying it gives the carrier this ability (and each use spends one).</summary>
    public class ItemAbility : DefModExtension
    {
        public AbilityDef ability;
    }

    /// <summary>Gives anyone carrying fire lagmite or a Night Banisher the ability to throw it, and takes it away again.</summary>
    public class ItemAbilities : MapComponent
    {
        private static List<(ThingDef item, AbilityDef ability)> pairs;

        public ItemAbilities(Map map) : base(map) { }

        private static List<(ThingDef, AbilityDef)> Pairs =>
            pairs ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.GetModExtension<ItemAbility>()?.ability != null)
                .Select(d => (d, d.GetModExtension<ItemAbility>().ability)).ToList();

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 != 37 || Pairs.Count == 0) return;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p.abilities == null || p.inventory == null || !p.RaceProps.Humanlike) continue;
                foreach ((ThingDef item, AbilityDef ab) in Pairs)
                {
                    bool has = p.inventory.innerContainer.Any(t => t.def == item);
                    bool known = p.abilities.GetAbility(ab, true) != null;
                    if (has && !known) p.abilities.GainAbility(ab);
                    else if (!has && known) p.abilities.RemoveAbility(ab);
                }
            }
        }

        public static bool Spend(Pawn p, ThingDef item)
        {
            Thing t = p.inventory?.innerContainer.FirstOrDefault(x => x.def == item);
            if (t == null) return false;
            t.SplitOff(1).Destroy();
            return true;
        }
    }

    public class CompProperties_ThrowItem : CompProperties_AbilityEffect
    {
        public ThingDef item;
        public ThingDef projectile;
        public CompProperties_ThrowItem() => compClass = typeof(CompAbilityEffect_ThrowItem);
    }

    /// <summary>Throw one of the carried item at a spot.</summary>
    public class CompAbilityEffect_ThrowItem : CompAbilityEffect
    {
        public new CompProperties_ThrowItem Props => (CompProperties_ThrowItem)props;

        public override bool GizmoDisabled(out string reason)
        {
            if (parent.pawn.inventory?.innerContainer.Any(t => t.def == Props.item) != true) { reason = "RZ_NoneLeft".Translate(Props.item.label); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            if (p.Map == null || !ItemAbilities.Spend(p, Props.item)) return;
            var proj = (Projectile)GenSpawn.Spawn(Props.projectile, p.Position, p.Map);
            proj.Launch(p, p.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, null, null);
        }

        public override string ExtraTooltipPart() =>
            "RZ_Carrying".Translate(parent.pawn.inventory?.innerContainer.Where(t => t.def == Props.item).Sum(t => t.stackCount) ?? 0);
    }

    // ───────────────────────── Night Banisher ─────────────────────────

    /// <summary>
    /// A Night Banisher bursting overhead: a second sun for a few hours, and the illusions that come with it. A strong
    /// caster (or someone on Hexcel) can bend those illusions onto the enemy.
    /// </summary>
    public class Projectile_NightBanisher : Projectile
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 at = Position;
            Pawn by = launcher as Pawn;
            base.Impact(hitThing, blockedByShield);
            if (map == null) return;
            GenSpawn.Spawn(RZ_LagmiteDefOf.RZ_NightBanisherLight, at, map);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(1f, 0.97f, 0.85f), radius = 3f, sparks = 24 });
            Hediff_Gate g = ManaUtility.GateOf(by);
            bool bend = by != null && ((g != null && !g.broken && g.aptitude >= 3) || ManaMods.Hexcel(by));
            MentalStateDef lost = DefDatabase<MentalStateDef>.GetNamedSilentFail("Wander_Psychotic");
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(at, map, 16f, true).ToList())
            {
                if (!(t is Pawn p) || p.Dead || !p.RaceProps.Humanlike || (by != null && !p.HostileTo(by))) continue;
                p.health.AddHediff(RZ_LagmiteDefOf.RZ_BanisherIllusion);
                if (bend && lost != null && !p.InMentalState && Rand.Chance(0.3f))
                    p.mindState.mentalStateHandler.TryStartMentalState(lost, "RZ_LostInIllusion".Translate(), true);
            }
        }
    }

    // ───────────────────────── Lamps and clocks ─────────────────────────

    /// <summary>A crystal lamp: it drinks in daylight and gives it back after dark. No power needed.</summary>
    public class CompGlower_CrystalLamp : CompGlower
    {
        protected override bool ShouldBeLitNow => base.ShouldBeLitNow && parent.Spawned && parent.Map.skyManager.CurSkyGlow < 0.45f;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (parent.Spawned) UpdateLit(parent.Map);
        }
    }

    /// <summary>A time crystal: its light changes colour through the day, so anyone can roughly tell the hour by it.</summary>
    public class CompTimeCrystal : ThingComp
    {
        private int lastHour = -1;
        private static readonly Color[] Hours = new Color[24];
        private static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

        static CompTimeCrystal()
        {
            for (int h = 0; h < 24; h++)
            {
                Color c = h < 5 ? new Color(0.35f, 0.4f, 1f) : h < 8 ? new Color(1f, 0.6f, 0.35f) : h < 16 ? new Color(1f, 0.95f, 0.8f)
                        : h < 19 ? new Color(1f, 0.45f, 0.35f) : h < 21 ? new Color(0.7f, 0.4f, 1f) : new Color(0.35f, 0.4f, 1f);
                Hours[h] = c;
            }
        }

        private int Hour => parent.Spawned ? GenLocalDate.HourOfDay(parent.Map) : 12;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned) return;
            int h = Hour;
            if (h == lastHour) return;
            lastHour = h;
            CompGlower g = parent.GetComp<CompGlower>();
            if (g == null) return;
            Color c = Hours[h];
            bool lit = g.Glows;
            if (lit) parent.Map.glowGrid.DeRegisterGlower(g);
            g.GlowColor = new ColorInt((int)(c.r * 255f), (int)(c.g * 255f), (int)(c.b * 255f), 0);
            if (lit) parent.Map.glowGrid.RegisterGlower(g);
        }

        public override void PostDraw()
        {
            base.PostDraw();
            int h = Hour;
            if (!mats.TryGetValue(h, out Material m))
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("ReZero/Effects/Fx/Glow");
                m = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.MoteGlow, Hours[h]));
                mats[h] = m;
            }
            Vector3 pos = parent.DrawPos + new Vector3(0f, 0.05f, 0.25f);
            float pulse = 1.1f + 0.08f * Mathf.Sin(Find.TickManager.TicksGame / 60f);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(pulse, 1f, pulse)), m, 0);
        }
    }

    // ───────────────────────── Magic Crystal Cannon ─────────────────────────

    /// <summary>
    /// Vollachia's Magic Crystal Cannon, small enough for a colony: a crystal's whole charge loosed as one beam, through
    /// everything in its path. One crystal a shot.
    /// </summary>
    public class Verb_CrystalCannon : Verb
    {
        private const float PawnDamage = 55f, BuildingDamage = 220f;

        protected override bool TryCastShot()
        {
            Map map = caster.Map;
            if (map == null || !currentTarget.IsValid) return false;
            CompRefuelable fuel = (caster as ThingWithComps)?.GetComp<CompRefuelable>();
            if (fuel != null && !fuel.HasFuel) return false;
            Vector3 from = caster.DrawPos, dir = FxMath.Flat(currentTarget.CenterVector3 - from);
            if (dir.sqrMagnitude < 0.01f) return false;
            dir.Normalize();
            float range = verbProps.range;
            var hit = new HashSet<Thing>();
            IntVec3 last = caster.Position;
            for (float d = 1.5f; d <= range; d += 0.5f)
            {
                IntVec3 c = (from + dir * d).ToIntVec3();
                if (!c.InBounds(map)) break;
                if (c == last) continue;
                last = c;
                foreach (Thing t in c.GetThingList(map).ToList())
                {
                    if (t == caster || !hit.Add(t) || t.Destroyed) continue;
                    if (t is Pawn p) p.TakeDamage(new DamageInfo(DamageDefOf.Bomb, PawnDamage, 1f, dir.AngleFlat(), caster));
                    else if (t.def.useHitPoints && (t is Building || t.def.category == ThingCategory.Plant)) t.TakeDamage(new DamageInfo(DamageDefOf.Bomb, BuildingDamage, 1f, -1f, caster));
                }
            }
            Vector3 end = from + dir * range;
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBeam { from = (FxAnchor)from, to = (FxAnchor)end, col = new Color(0.55f, 0.95f, 1f), width = 1.1f, life = 0.6f, impact = false });
                FxManager.Add(map, new FxBurst { at = (FxAnchor)from, col = new Color(0.6f, 0.95f, 1f), radius = 1.6f, sparks = 16 });
            }
            FxManager.Shake(2f);
            fuel?.ConsumeFuel(1f);
            return true;
        }

        public override void DrawHighlight(LocalTargetInfo target)
        {
            base.DrawHighlight(target);
            if (target.IsValid && caster != null) GenDraw.DrawLineBetween(caster.DrawPos, target.CenterVector3, SimpleColor.Cyan);
        }
    }

    /// <summary>A crystal store is a bomb waiting for its core to fail. If the cannon is destroyed loaded, it goes up.</summary>
    public class CompProperties_CrystalOverload : CompProperties
    {
        public float baseRadius = 2.9f;
        public float radiusPerCrystal = 1.4f;
        public CompProperties_CrystalOverload() => compClass = typeof(CompCrystalOverload);
    }

    public class CompCrystalOverload : ThingComp
    {
        public CompProperties_CrystalOverload Props => (CompProperties_CrystalOverload)props;

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            if (mode != DestroyMode.KillFinalize || previousMap == null) return;
            float fuel = parent.GetComp<CompRefuelable>()?.Fuel ?? 0f;
            if (fuel < 1f) return;
            float r = Mathf.Min(12f, Props.baseRadius + fuel * Props.radiusPerCrystal);
            GenExplosion.DoExplosion(parent.Position, previousMap, r, DamageDefOf.Bomb, null, Mathf.RoundToInt(50 + 15 * fuel));
            Messages.Message("RZ_CannonOverload".Translate(), new TargetInfo(parent.Position, previousMap), MessageTypeDefOf.NegativeEvent);
        }
    }
}
