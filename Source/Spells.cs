using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // ───────────────────────── The cost of every spell ─────────────────────────

    /// <summary>First comp on every spell: checks the Gate, pays the mana (or Od), and records practice.</summary>
    public class CompProperties_Spell : CompProperties_AbilityEffect
    {
        public float mana = 0.15f;
        public float xp = 15f;
        public CompProperties_Spell() => compClass = typeof(CompAbilityEffect_Spell);
    }

    public class CompAbilityEffect_Spell : CompAbilityEffect
    {
        public new CompProperties_Spell Props => (CompProperties_Spell)props;
        private SpellInfo Info => parent.def.GetModExtension<SpellInfo>();

        public float Cost(Hediff_Gate g) => g == null || Info == null ? Props.mana
            : Props.mana * ((Info.Compound ? Info.SpiritsCarry(g) : g.spirits.Contains(Info.element)) ? 0.5f : 1f) * (g.Has(GateQuirk.Efficient) ? 0.8f : 1f)
              * (Info.spirit && g.SpiritFriend ? 0.8f : 1f) * ManaMods.CostFactor(parent.pawn);

        public override bool GizmoDisabled(out string reason)
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            if (g == null) { reason = "RZ_NoGate".Translate(); return true; }
            if (g.broken) { reason = "RZ_GateBroken".Translate().CapitalizeFirst(); return true; }
            if (ReinhardArts.Excess(parent.pawn)) { reason = "RZ_GateOnlyIn".Translate(); return true; }
            if (ReinhardArts.Starved(parent.pawn)) { reason = "RZ_ManaDrawnAway".Translate(); return true; }
            if (Info?.spirit == true && Info.tier > 0 && Find.TickManager.TicksGame < g.spiritsTiredUntil) { reason = "RZ_SpiritsTired".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            // Through the amplifying tube: five times the spell for twice the mana.
            bool amp = SpellAmp.TryConsume(parent.pawn);
            if (g != null && Info != null) g.Cast(Info, Props.mana * (amp ? 2f : 1f), Props.xp);
        }

        public override string ExtraTooltipPart()
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            string s = "RZ_SpellCost".Translate(Cost(g).ToString("0.00"), (g?.Mana ?? 0f).ToString("0.00"));
            if (g != null && Cost(g) > g.Mana) s += "\n" + "RZ_SpellOverdraw".Translate();
            return s;
        }
    }

    public static class SpellFx
    {
        public static void Burst(Vector3 at, Map map, Color c, int n, float spread, float size)
        {
            if (map == null) return;
            for (int i = 0; i < n; i++)
                FleckMaker.ThrowDustPuffThick(at + new Vector3(Rand.Range(-spread, spread), 0f, Rand.Range(-spread, spread)), map, size * Rand.Range(0.7f, 1.3f), c);
        }

        public static bool Ally(Pawn caster, Pawn p) => p == caster || (!p.HostileTo(caster) && (p.Faction == caster.Faction || p.IsPrisonerOfColony || p.IsSlaveOfColony));
    }

    // ───────────────────────── Bolts (Goa, Huma, Fura, El Minya…) ─────────────────────────

    public class CompProperties_SpellBolt : CompProperties_AbilityEffect
    {
        public ThingDef projectile;
        public int count = 1;
        public List<ThingDef> alsoProjectiles;   // compound spells that throw several kinds at once (Four Colors)
        public CompProperties_SpellBolt() => compClass = typeof(CompAbilityEffect_SpellBolt);
    }

    public class CompAbilityEffect_SpellBolt : CompAbilityEffect
    {
        public new CompProperties_SpellBolt Props => (CompProperties_SpellBolt)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (!c.Spawned || Props.projectile == null) return;
            int count = Mathf.RoundToInt(Props.count * SpellAmp.For(c));
            var kinds = new List<ThingDef> { Props.projectile };
            if (Props.alsoProjectiles != null) kinds.AddRange(Props.alsoProjectiles.Where(x => x != null));
            foreach (ThingDef kind in kinds)
                for (int i = 0; i < count; i++)
                {
                    var p = (Projectile)GenSpawn.Spawn(kind, c.Position, c.Map);
                    Vector3 origin = c.DrawPos + (count > 1 || kinds.Count > 1 ? new Vector3(Rand.Range(-0.4f, 0.4f), 0f, Rand.Range(-0.4f, 0.4f)) : Vector3.zero);
                    p.Launch(c, origin, target, target, ProjectileHitFlags.IntendedTarget, false, null, null);
                }
        }
    }

    // ───────────────────────── Areas (Ul Goa, Shamak, Ul Dona…) ─────────────────────────

    public class CompProperties_SpellArea : CompProperties_AbilityEffect
    {
        public float radius = 2.9f;
        public DamageDef damage;
        public FloatRange amount = FloatRange.Zero;
        public int hits = 1;
        public IntRange stunTicks = IntRange.Zero;
        public HediffDef hediff;
        public bool hostileOnly = true;
        public float fireChance;
        public Color color = Color.white;
        public CompProperties_SpellArea() => compClass = typeof(CompAbilityEffect_SpellArea);
    }

    public class CompAbilityEffect_SpellArea : CompAbilityEffect
    {
        public new CompProperties_SpellArea Props => (CompProperties_SpellArea)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float amp = SpellAmp.For(c);
            float radius = Mathf.Min(GenRadial.MaxRadialPatternRadius - 1f, Props.radius * (amp > 1f ? 1.6f : 1f));
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(target.Cell, radius, true))
            {
                if (!cell.InBounds(map)) continue;
                if (Rand.Chance(0.4f)) SpellFx.Burst(cell.ToVector3Shifted(), map, Props.color, 1, 0.3f, 1.2f);
                if (Props.fireChance > 0f && Rand.Chance(Props.fireChance)) FireUtility.TryStartFireIn(cell, map, 0.4f, c);
            }
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, radius, true).OfType<Pawn>().ToList())
            {
                if (p.Dead || (Props.hostileOnly ? !p.HostileTo(c) : p == c)) continue;
                if (Props.stunTicks.max > 0) p.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, c, true, true, false);
                if (Props.hediff != null) p.health.AddHediff(Props.hediff);
                if (Props.damage != null)
                    for (int i = 0; i < Props.hits && !p.Dead; i++)
                        p.TakeDamage(new DamageInfo(Props.damage, Props.amount.RandomInRange * amp, 0.3f, -1f, c));
            }
        }
    }

    // ───────────────────────── Healing (Water, Yang) ─────────────────────────

    public class CompProperties_SpellHeal : CompProperties_AbilityEffect
    {
        public float heal = 15f;
        public float radius;          // > 0: every ally in the area
        public float gateMend;        // also mends a torn Gate
        public bool full;             // every injury, and blood loss
        public CompProperties_SpellHeal() => compClass = typeof(CompAbilityEffect_SpellHeal);
    }

    public class CompAbilityEffect_SpellHeal : CompAbilityEffect
    {
        public new CompProperties_SpellHeal Props => (CompProperties_SpellHeal)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.radius > 0f) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            IEnumerable<Pawn> who = Props.radius > 0f
                ? GenRadial.RadialDistinctThingsAround(target.Cell, c.Map, Props.radius, true).OfType<Pawn>().Where(p => !p.Dead && SpellFx.Ally(c, p)).ToList()
                : target.Pawn != null ? new[] { target.Pawn } : new Pawn[0];
            // The divine protection of Water: a gift for healing magic.
            float mult = (DivineProtections.Has(c, RZ_DPDefOf.RZ_DP_Water) ? 2f : 1f) * SpellAmp.For(c);
            foreach (Pawn p in who.ToList())
            {
                Heal(p, mult);
                // A healer touches the mana of whoever they heal; with the Water protection, that's a hold they can use later.
                if (DivineProtections.Has(c, RZ_DPDefOf.RZ_DP_Water)) Arsenal.MarkHealed(p, c);
                // Light Disentanglement: most of the light passes on through them to someone else who needs it.
                if (DivineProtections.Has(p, RZ_DP2DefOf.RZ_DP_LightDisentanglement) && p.Spawned)
                {
                    Pawn other = GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 6f, true).OfType<Pawn>()
                        .FirstOrDefault(o => o != p && !o.Dead && SpellFx.Ally(c, o) && o.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any());
                    if (other != null) Heal(other, mult * 0.8f);
                }
            }
        }

        private void Heal(Pawn p, float mult)
        {
            float left = Props.full ? 9999f : Props.heal * mult;
            foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).OrderByDescending(h => h.Severity).ToList())
            {
                if (left <= 0f) break;
                float amt = Mathf.Min(left, inj.Severity);
                inj.Heal(amt);
                left -= amt;
            }
            if (Props.full)
            {
                // Healing magic closes every wound, but it can't make blood: lost blood only comes back with time.
                foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList()) if (inj.Bleeding) inj.Tended(1f, 1f);
            }
            if (Props.gateMend > 0f) ManaUtility.GateOf(p)?.Mend(Props.gateMend * mult);
            // Higher healing magic can still follow the Od's memory of a part lost in the last few days.
            int tier = parent.def.GetModExtension<SpellInfo>()?.tier ?? 0;
            OdMemory.Restore(p, Props.full ? 99 : tier);
            Hediff_Gate hg = ManaUtility.GateOf(parent.pawn);
            SpellInfo si = parent.def.GetModExtension<SpellInfo>();
            if (hg != null && si != null) BeatriceArts.Regenerate(parent.pawn, p, si.PracticedElement(hg));
            DivineProtections.EaseBurden(p, 0.3f);   // healing magic eases the burden of a Divine Protection
            if (p.Spawned) SpellFx.Burst(p.DrawPos, p.Map, new Color(0.7f, 0.95f, 1f), 3, 0.4f, 0.9f);
        }
    }

    // ───────────────────────── Mana Transfer ─────────────────────────

    public class CompProperties_ManaTransfer : CompProperties_AbilityEffect
    {
        public float amount = 0.4f;
        public CompProperties_ManaTransfer() => compClass = typeof(CompAbilityEffect_ManaTransfer);
    }

    /// <summary>Pour mana into another caster's Gate (the only way a starved Gate fills, like Roswaal keeping Ram going).</summary>
    public class CompAbilityEffect_ManaTransfer : CompAbilityEffect
    {
        public new CompProperties_ManaTransfer Props => (CompProperties_ManaTransfer)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Hediff_Gate g = ManaUtility.GateOf(target.Pawn);
            if (target.Pawn == null || target.Pawn == parent.pawn || g == null || g.broken || g.Need == null)
            {
                if (throwMessages) Messages.Message("RZ_TransferNoGate".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Need_Mana n = ManaUtility.GateOf(target.Pawn)?.Need;
            if (n == null) return;
            n.CurLevel += Props.amount;
            Oni.Infuse(target.Pawn, parent.pawn);   // a severed horn filled with mana
            if (target.Pawn.Spawned) SpellFx.Burst(target.Pawn.DrawPos, target.Pawn.Map, new Color(0.6f, 0.75f, 1f), 3, 0.4f, 0.9f);
        }
    }

    // ───────────────────────── El Dona: a wall of stone ─────────────────────────

    public class CompProperties_SpellWall : CompProperties_AbilityEffect
    {
        public ThingDef wall;
        public int length = 3;
        public CompProperties_SpellWall() => compClass = typeof(CompAbilityEffect_SpellWall);
    }

    public class CompAbilityEffect_SpellWall : CompAbilityEffect
    {
        public new CompProperties_SpellWall Props => (CompProperties_SpellWall)props;

        private IEnumerable<IntVec3> Cells(LocalTargetInfo target)
        {
            IntVec3 d = target.Cell - parent.pawn.Position;
            IntVec3 side = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? IntVec3.North : IntVec3.East;   // across the line to the target
            int half = Props.length / 2;
            for (int i = -half; i <= half; i++) yield return target.Cell + side * i;
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawFieldEdges(Cells(target).ToList());

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Map map = parent.pawn.Map;
            foreach (IntVec3 c in Cells(target))
            {
                if (!c.InBounds(map) || !c.Standable(map) || c.GetFirstPawn(map) != null) continue;
                GenSpawn.Spawn(ThingMaker.MakeThing(Props.wall), c, map);
                SpellFx.Burst(c.ToVector3Shifted(), map, new Color(0.6f, 0.5f, 0.38f), 2, 0.4f, 1.2f);
            }
        }
    }

    // ───────────────────────── Quasi-spirits ─────────────────────────

    public class CompProperties_ContractSpirit : CompProperties_AbilityEffect
    {
        public CompProperties_ContractSpirit() => compClass = typeof(CompAbilityEffect_ContractSpirit);
    }

    /// <summary>
    /// Call a quasi-spirit (a small orb of one element, like Julius's six) into a contract. Each one floats around the
    /// caster, adds a little to their mana, and halves the cost of that element's spells. Slots depend on aptitude.
    /// </summary>
    public class CompAbilityEffect_ContractSpirit : CompAbilityEffect
    {
        private ManaElement? Next(Hediff_Gate g)
        {
            if (g == null || g.spirits.Count >= g.SpiritSlots) return null;
            foreach (ManaElement e in g.elements) if (!g.spirits.Contains(e)) return e;   // their own elements answer first
            foreach (ManaElement e in System.Enum.GetValues(typeof(ManaElement))) if (!g.spirits.Contains(e)) return e;
            return null;
        }

        public override bool GizmoDisabled(out string reason)
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            if (g != null && Next(g) == null) { reason = "RZ_SpiritsFull".Translate(g.SpiritSlots); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            ManaElement? e = Next(g);
            if (e == null) return;
            g.spirits.Add(e.Value);
            g.RefreshSpells(true);
            QuasiSpiritRenderer.Dirty();
            Messages.Message("RZ_SpiritContracted".Translate(parent.pawn.Named("PAWN"), ManaUtility.Label(e.Value)), parent.pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        public override string ExtraTooltipPart()
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            return g == null ? null : "RZ_SpiritSlots".Translate(g.spirits.Count, g.SpiritSlots);
        }
    }

    public class CompProperties_Clarista : CompProperties_AbilityEffect
    {
        public float damagePerSpirit = 11f;
        public int restTicks = 60000;
        public CompProperties_Clarista() => compClass = typeof(CompAbilityEffect_Clarista);
    }

    /// <summary>Al Clarista: every contracted quasi-spirit poured into one rainbow strike. They need a day's rest after.</summary>
    public class CompAbilityEffect_Clarista : CompAbilityEffect
    {
        public new CompProperties_Clarista Props => (CompProperties_Clarista)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (g == null || c.Map == null) return;
            // A beam of every spirit's light, through the target and on to the end of its reach: it cuts whatever is in
            // its path, and melts the target's weapon. Bloomed spirits reach much further.
            Vector3 a = c.DrawPos, b = target.CenterVector3;
            Vector3 dir = FxMath.Flat(b - a).normalized;
            float reach = parent.verb.verbProps.range * (g.bloomed ? 1.6f : 1f);
            Vector3 end = a + dir * reach;
            if (FxManager.On)
                for (int i = 0; i < g.spirits.Count; i++)
                    FxManager.Add(c.Map, new FxBeam { from = a, to = end + FxMath.Perp(dir) * (i - g.spirits.Count / 2f) * 0.12f, col = ManaUtility.ColorOf(g.spirits[i]), width = 0.22f, life = 0.7f, impact = i == 0 });
            else
                for (int i = 0; i < g.spirits.Count; i++)
                    for (int k = 1; k <= 8; k++)
                        SpellFx.Burst(Vector3.Lerp(a, b, k / 8f), c.Map, ManaUtility.ColorOf(g.spirits[i]), 1, 0.25f, 0.8f);
            float dmg = Props.damagePerSpirit * g.spirits.Count;
            foreach (Pawn p in c.Map.mapPawns.AllPawnsSpawned.Where(p => p != c && !p.Dead && p.HostileTo(c)).ToList())
            {
                Vector3 v = FxMath.Flat(p.DrawPos - a);
                float along = Vector3.Dot(v, dir);
                if (along < 0f || along > reach || (v - dir * along).magnitude > 0.9f) continue;
                p.TakeDamage(new DamageInfo(DamageDefOf.Cut, dmg, 0.9f, -1f, c));
            }
            ThingWithComps w = target.Pawn?.equipment?.Primary;
            if (w != null && w.def.useHitPoints && !w.Destroyed) w.TakeDamage(new DamageInfo(DamageDefOf.Burn, w.MaxHitPoints * 0.5f, 1f, -1f, c));
            g.TireSpirits(Props.restTicks);
        }
    }

    /// <summary>Draws each contracted quasi-spirit as a small glowing orb circling its contractor.</summary>
    [StaticConstructorOnStartup]
    public class QuasiSpiritRenderer : MapComponent
    {
        private static readonly Texture2D Orb = ContentFinder<Texture2D>.Get("ReZero/Effects/QuasiSpirit");
        private static readonly Dictionary<ManaElement, Material> mats = new Dictionary<ManaElement, Material>();
        private static int dirtyStamp;
        private int seenStamp = -1, nextScan;
        private readonly List<(Pawn pawn, Hediff_Gate gate)> holders = new List<(Pawn, Hediff_Gate)>();

        public QuasiSpiritRenderer(Map map) : base(map) { }

        public static void Dirty() => dirtyStamp++;

        private static Material Mat(ManaElement e)
        {
            if (!mats.TryGetValue(e, out Material m)) mats[e] = m = MaterialPool.MatFrom(Orb, ShaderDatabase.MoteGlow, ManaUtility.ColorOf(e));
            return m;
        }

        public override void MapComponentUpdate()
        {
            if (FxManager.On) return;   // the effects engine draws them (QuasiSpiritFx)
            if (Find.CurrentMap != map || WorldRendererUtility.WorldSelected) return;
            if (seenStamp != dirtyStamp || Time.frameCount >= nextScan)
            {
                seenStamp = dirtyStamp;
                nextScan = Time.frameCount + 120;
                holders.Clear();
                foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
                {
                    Hediff_Gate g = p.RaceProps.Humanlike ? ManaUtility.GateOf(p) : null;
                    if (g != null && g.spirits.Count > 0) holders.Add((p, g));
                }
            }
            float t = Time.realtimeSinceStartup;
            float y = AltitudeLayer.MoteOverhead.AltitudeFor();
            foreach (var (p, g) in holders)
            {
                if (!p.Spawned || p.Map != map || p.Dead) continue;
                int n = g.spirits.Count;
                bool tired = Find.TickManager.TicksGame < g.spiritsTiredUntil;
                for (int i = 0; i < n; i++)
                {
                    float a = t * (tired ? 0.4f : 1.2f) + i * Mathf.PI * 2f / n;
                    Vector3 pos = p.DrawPos + new Vector3(Mathf.Cos(a) * 0.7f, 0f, Mathf.Sin(a) * 0.45f + 0.35f + Mathf.Sin(t * 2.3f + i) * 0.06f);
                    pos.y = y;
                    float s = tired ? 0.22f : 0.32f;
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(s, 1f, s)), Mat(g.spirits[i]), 0);
                }
            }
        }
    }

    // ───────────────────────── Grimoires (the Al spells) ─────────────────────────

    public class CompProperties_Grimoire : CompProperties_UseEffect
    {
        public AbilityDef spell;
        public CompProperties_Grimoire() => compClass = typeof(CompUseEffect_Grimoire);
    }

    /// <summary>A grimoire teaches its element's Al spell to a gifted caster of that element. The book isn't used up.</summary>
    public class CompUseEffect_Grimoire : CompUseEffect
    {
        public CompProperties_Grimoire Props => (CompProperties_Grimoire)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            SpellInfo s = Props.spell?.GetModExtension<SpellInfo>();
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (s == null) return false;
            if (g == null || g.broken) return "RZ_NoGate".Translate();
            if (!s.anyElement && !(s.Compound ? s.requires.All(e => g.elements.Contains(e) || g.spirits.Contains(e)) : s.HasElement(g)))
                return "RZ_Grimoire_WrongElement".Translate(ManaUtility.Label(s.element));
            if (g.aptitude < Mathf.Max(3, s.minAptitude)) return "RZ_Grimoire_NotGifted".Translate();
            if (g.grimoires.Contains(Props.spell)) return "RZ_Grimoire_Known".Translate();
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Hediff_Gate g = ManaUtility.GateOf(usedBy);
            if (g == null) return;
            g.grimoires.Add(Props.spell);
            g.RefreshSpells(true);
            // With progression on, reading only opens the spell in the grimoire; it still has to be learned with points.
            if (Progression.Applies(usedBy) && usedBy.abilities?.GetAbility(Props.spell, true) == null)
                Messages.Message("RZ_GrimoireRead".Translate(usedBy.Named("PAWN"), Props.spell.LabelCap), usedBy, MessageTypeDefOf.PositiveEvent);
        }
    }

    public class StockGenerator_Grimoire : StockGenerator
    {
        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (!Rand.Chance(RZMod.Settings.grimoireTraderChance)) yield break;
            // Forbidden arts are far rarer than ordinary grimoires.
            ThingDef d = Grimoires.All.RandomElementByWeightWithFallback(t => Grimoires.Forbidden(t) ? (RZMod.Settings.forbiddenArts ? RZMod.Settings.forbiddenGrimoireWeight : 0f) : 1f);
            if (d != null) yield return ThingMaker.MakeThing(d);
        }

        public override bool HandlesThingDef(ThingDef thingDef) => Grimoires.All.Contains(thingDef);
    }

    public static class Grimoires
    {
        private static List<ThingDef> all;
        public static List<ThingDef> All => all ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.comps != null && d.comps.Any(c => c is CompProperties_Grimoire)).ToList();

        public static bool Forbidden(ThingDef d) => d.comps.OfType<CompProperties_Grimoire>().Any(c => c.spell?.GetModExtension<SpellInfo>()?.forbidden == true);
    }
}
