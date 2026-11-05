using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The spirit eaters: a secret technique of frontier tribes, wiped out for what it could do. They eat spirits,
    // become one with them, and wield their element without any contract, until the spirit is digested. A lesser spirit
    // gives a little; a whole spirit a great deal; a great spirit's power could make the body burst, and acclimating to
    // it can take the eater over. Every spirit eaten paints over a little more of who they are: too much, and they stop
    // being human for a while. A great flood of mana makes them sick. They imprint on one person, their "pillar", who
    // holds their sense of self together; losing their pillar is the worst thing that can happen to them.

    [DefOf]
    public static class RZ_EaterDefOf
    {
        public static TraitDef RZ_SpiritEater;
        public static HediffDef RZ_SpiritSaturation;
        public static HediffDef RZ_ManaFlooded;
        public static HediffDef RZ_Pillar;
        public static HediffDef RZ_FlameBody;
        public static HediffDef RZ_LightBody;
        public static ThoughtDef RZ_PillarLost;
        public static ThingDef RZ_EaterWand;
        static RZ_EaterDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_EaterDefOf));
    }

    /// <summary>On an "eaten spirit" HediffDef: the element it gives.</summary>
    public class EatenExt : DefModExtension
    {
        public ManaElement element;
        public List<AbilityDef> abilities;
    }

    public static class SpiritEaters
    {
        public static bool Is(Pawn p) => RZMod.Settings.spiritEaters && RZ_EaterDefOf.RZ_SpiritEater != null && p?.story?.traits?.HasTrait(RZ_EaterDefOf.RZ_SpiritEater) == true;

        public static HediffDef EatenDef(ManaElement e) => DefDatabase<HediffDef>.GetNamedSilentFail("RZ_Eaten_" + e);

        public static Hediff Eaten(Pawn p, ManaElement e)
        {
            HediffDef d = EatenDef(e);
            return d == null ? null : p.health.hediffSet.GetFirstHediffOfDef(d);
        }

        public static bool Wand(Pawn p) => RZ_EaterDefOf.RZ_EaterWand != null && p?.equipment?.Primary?.def == RZ_EaterDefOf.RZ_EaterWand;

        public static Pawn PillarOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Pillar>()?.pillar;

        /// <summary>The powers of whatever spirits are inside them now; the devouring itself, for the trait.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool eater = Is(p);
            foreach (string n in new[] { "RZ_DevourLesser", "RZ_DevourSpirit", "RZ_ChoosePillar" }) Set(p, DefDatabase<AbilityDef>.GetNamedSilentFail(n), eater);
            foreach (HediffDef d in DefDatabase<HediffDef>.AllDefsListForReading)
            {
                EatenExt ext = d.GetModExtension<EatenExt>();
                if (ext?.abilities == null) continue;
                bool has = eater && p.health.hediffSet.HasHediff(d);
                foreach (AbilityDef a in ext.abilities) Set(p, a, has);
            }
            // Mana in great quantity makes a spirit eater sick: a heap of magic stones and crystals right beside them.
            if (eater && p.Spawned && RZ_EaterDefOf.RZ_ManaFlooded != null)
            {
                int n = 0;
                foreach (Thing t in GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 2.9f, true))
                    if (t.def.defName == "RZ_MagicStone" || t.def.defName == "RZ_MagicCrystal" || t.def.defName == "RZ_Glintstone") n += t.stackCount * (t.def.defName == "RZ_MagicCrystal" ? 3 : 1);
                if (n >= 8)
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_EaterDefOf.RZ_ManaFlooded) ?? p.health.AddHediff(RZ_EaterDefOf.RZ_ManaFlooded);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                }
            }
        }

        private static void Set(Pawn p, AbilityDef a, bool want)
        {
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>Take a spirit in. How much of the eater it paints over depends on what was eaten, and on whether they have a pillar holding them together.</summary>
        public static void Eat(Pawn p, ManaElement e, float power, float saturation)
        {
            Hediff h = Eaten(p, e) ?? p.health.AddHediff(EatenDef(e));
            h.Severity = Mathf.Min(3f, h.Severity + power);
            float sat = saturation * (PillarOf(p) != null ? 0.6f : 1f) * (Wand(p) ? 0.6f : 1f);
            Hediff s = p.health.hediffSet.GetFirstHediffOfDef(RZ_EaterDefOf.RZ_SpiritSaturation) ?? p.health.AddHediff(RZ_EaterDefOf.RZ_SpiritSaturation);
            s.Severity = Mathf.Min(1f, s.Severity + sat);
            Sync(p);
            if (p.Spawned && FxManager.On) FxManager.Add(p.Map, new FxWaves { at = p.DrawPos, col = ManaUtility.ColorOf(e), radius = 1.4f, count = 2 });
        }

        /// <summary>Using a spirit's power digests it faster.</summary>
        public static void Spend(Pawn p, ManaElement e)
        {
            Hediff h = Eaten(p, e);
            if (h == null) return;
            h.Severity -= Wand(p) ? 0.08f : 0.12f;
            if (h.Severity <= 0.001f) { p.health.RemoveHediff(h); Sync(p); }
        }

        /// <summary>A body made of fire can't be grabbed or struck properly, and burns whoever tries; a body of light lets half of everything pass through, and flashes back.</summary>
        public static bool Body(Pawn victim, ref DamageInfo dinfo)
        {
            HediffSet set = victim.health.hediffSet;
            Pawn a = dinfo.Instigator as Pawn;
            if (RZ_EaterDefOf.RZ_LightBody != null && set.HasHediff(RZ_EaterDefOf.RZ_LightBody) && !MagicArts.PiercingAuthority && Rand.Chance(0.5f))
            {
                if (a != null && a != victim && !a.Dead) a.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicLight, 6f, 0.5f, -1f, victim));
                if (victim.Spawned && FxManager.On) FxManager.Add(victim.Map, new FxBurst { at = victim.DrawPos, col = ManaUtility.ColorOf(ManaElement.Yang), radius = 0.6f, sparks = 8 });
                return true;
            }
            if (RZ_EaterDefOf.RZ_FlameBody != null && set.HasHediff(RZ_EaterDefOf.RZ_FlameBody) && dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive && !dinfo.Def.HasModExtension<MagicDamage>())
            {
                dinfo.SetAmount(dinfo.Amount * 0.3f);
                if (a != null && a != victim && !a.Dead && a.Spawned && victim.Spawned && a.Position.InHorDistOf(victim.Position, 1.9f)) a.TakeDamage(new DamageInfo(DamageDefOf.Burn, 6f, 0.3f, -1f, victim));
            }
            return false;
        }
    }

    /// <summary>
    /// How much of themselves a spirit eater has painted over with spirits. It fades with time. Pushed too far they
    /// stop being human for a while: the body turns on everything around it.
    /// </summary>
    public class Hediff_SpiritSaturation : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead || !pawn.Spawned || pawn.InMentalState) return;
            if (Severity >= 0.95f || (Severity >= 0.75f && Rand.Chance(0.15f)))
            {
                pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_SpiritsTakeOver".Translate(), true);
                if (Severity >= 0.95f) pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, Rand.Range(6f, 12f), 1f, -1f, null));
            }
        }
    }

    /// <summary>The one person a spirit eater has imprinted on. Near them, stronger and steadier; if they die, the world ends.</summary>
    public class Hediff_Pillar : HediffWithComps
    {
        public Pawn pillar;

        public override string LabelInBrackets => pillar?.LabelShort;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            if (pillar == null || pillar.Dead)
            {
                if (pillar != null) pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EaterDefOf.RZ_PillarLost, pillar);
                pawn.health.RemoveHediff(this);
                return;
            }
            Severity = pillar.Spawned && pawn.Spawned && pillar.Map == pawn.Map && pillar.Position.InHorDistOf(pawn.Position, 20f) ? 1f : 0.4f;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref pillar, "pillar");
        }
    }

    public enum EaterArt { DevourLesser, DevourSpirit, ChoosePillar, FlameBody, FlameBurst, FlameFist, GalePalm, WindBody, WaterJet, WaterBody, LightBody, LightBelt, Crystals, ShadowDive }

    public class CompProperties_EaterArt : CompProperties_AbilityEffect
    {
        public EaterArt art;
        public ManaElement element;
        public HediffDef hediff;
        public ThingDef projectile;
        public float radius = 3.9f;
        public float damage = 20f;
        public CompProperties_EaterArt() => compClass = typeof(CompAbilityEffect_EaterArt);
    }

    public class CompAbilityEffect_EaterArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_EaterArt Props => (CompProperties_EaterArt)props;
        public bool AISkip => Props.art == EaterArt.DevourLesser || Props.art == EaterArt.DevourSpirit || Props.art == EaterArt.ChoosePillar;

        private static bool NearMiasma(Pawn p) => RZ_MiasmaDefOf.RZ_MiasmaStone != null && GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 8f, true).Any(t => t.def == RZ_MiasmaDefOf.RZ_MiasmaStone);

        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (Props.art == EaterArt.DevourLesser && p.Spawned && (p.Position.Roofed(p.Map) || NearMiasma(p))) { reason = "RZ_NoLesserSpiritsHere".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn;
            if (Props.art == EaterArt.DevourSpirit)
            {
                bool sphere = target.Thing?.def == RZ_SpiritsDefOf.RZ_LightSphereItem;
                Hediff_SpiritBody b = Spirits.BodyOf(target.Pawn);
                if (!sphere && (b == null || b.caster == c))
                {
                    if (throwMessages) Messages.Message("RZ_DevourNeedsSpirit".Translate(), MessageTypeDefOf.RejectInput, false);
                    return false;
                }
            }
            if (Props.art == EaterArt.ChoosePillar && (target.Pawn == null || target.Pawn == c || !target.Pawn.RaceProps.Humanlike)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == EaterArt.FlameBurst || Props.art == EaterArt.GalePalm) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case EaterArt.DevourLesser: DevourLesser(c); return;
                case EaterArt.DevourSpirit: DevourSpirit(c, target); return;
                case EaterArt.ChoosePillar:
                {
                    Hediff_Pillar old = c.health.hediffSet.GetFirstHediff<Hediff_Pillar>();
                    if (old != null) c.health.RemoveHediff(old);
                    var h = (Hediff_Pillar)HediffMaker.MakeHediff(RZ_EaterDefOf.RZ_Pillar, c);
                    h.pillar = target.Pawn;
                    c.health.AddHediff(h);
                    Messages.Message("RZ_PillarChosen".Translate(c.Named("PAWN"), target.Pawn.Named("PILLAR")), c, MessageTypeDefOf.PositiveEvent, false);
                    return;
                }
            }
            SpiritEaters.Spend(c, Props.element);
            float amp = 1f + 0.25f * Mathf.Max(0f, (SpiritEaters.Eaten(c, Props.element)?.Severity ?? 0f) - 1f);
            switch (Props.art)
            {
                case EaterArt.FlameBody:
                case EaterArt.WindBody:
                case EaterArt.WaterBody:
                case EaterArt.LightBody:
                case EaterArt.ShadowDive:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(Props.hediff) ?? c.health.AddHediff(Props.hediff);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = ManaUtility.ColorOf(Props.element), radius = 0.9f, sparks = 12 });
                    break;
                }
                case EaterArt.FlameBurst:
                    foreach (Pawn p in IceMagic.HostilesNear(c, target.Cell, Props.radius)) p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicFire, Props.damage * amp, 0.4f, -1f, c));
                    foreach (IntVec3 x in GenRadial.RadialCellsAround(target.Cell, Props.radius, true)) if (x.InBounds(map) && Rand.Chance(0.35f)) FireUtility.TryStartFireIn(x, map, 0.5f, c);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = target.Cell.ToVector3Shifted(), col = new Color(0.4f, 0.6f, 1f), radius = Props.radius, sparks = 30, smoke = new Color(0.3f, 0.2f, 0.2f, 0.5f) });
                    FxManager.Shake(2f);
                    break;
                case EaterArt.FlameFist:
                {
                    Pawn t = target.Pawn;
                    if (t == null) break;
                    t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Props.damage * amp, 0.5f, -1f, c));
                    if (!t.Dead) { t.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicFire, Props.damage * 0.5f * amp, 0.3f, -1f, c)); SlothArts.Knockback(t, t.DrawPos - c.DrawPos, 5, c, 40f); }
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = t.DrawPos, col = new Color(1f, 0.5f, 0.2f), radius = 2.4f, sparks = 20 });
                    break;
                }
                case EaterArt.GalePalm:
                    foreach (Pawn p in IceMagic.HostilesNear(c, target.Cell, Props.radius))
                    {
                        p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Props.damage * amp, 0.3f, -1f, c));
                        if (!p.Dead) { SlothArts.Knockback(p, p.DrawPos - target.Cell.ToVector3Shifted() + (p.DrawPos - c.DrawPos).normalized, 6, c, 40f); p.stances?.stunner?.StunFor(150, c, true, true, false); }
                    }
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = target.Cell.ToVector3Shifted(), col = ManaUtility.ColorOf(ManaElement.Wind), radius = Props.radius, count = 3 });
                    break;
                case EaterArt.WaterJet:
                case EaterArt.LightBelt:
                    Line(c, map, target, Props.art == EaterArt.LightBelt ? RZ_MagicDefOf.RZ_MagicLight : DamageDefOf.Cut, Props.damage * amp, ManaUtility.ColorOf(Props.element), Props.art == EaterArt.LightBelt ? 0.9f : 0.5f);
                    break;
                case EaterArt.Crystals:
                    Shinobi.Launch(c, Props.projectile, target, 8, 2f);
                    break;
            }
        }

        private void Line(Pawn c, Map map, LocalTargetInfo target, DamageDef dmg, float amount, Color col, float width)
        {
            Vector3 a = c.DrawPos, dir = FxMath.Flat(target.CenterVector3 - a).normalized;
            float len = parent.verb.verbProps.range;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => p != c && !p.Dead && p.HostileTo(c)).ToList())
            {
                Vector3 v = FxMath.Flat(p.DrawPos - a);
                float along = Vector3.Dot(v, dir);
                if (along < 0f || along > len || (v - dir * along).magnitude > width) continue;
                p.TakeDamage(new DamageInfo(dmg, amount, 0.7f, -1f, c));
            }
            if (FxManager.On) FxManager.Add(map, new FxBeam { from = a, to = a + dir * len, col = col, width = width * 0.6f, life = 0.5f });
        }

        private static void DevourLesser(Pawn c)
        {
            void Eat(ManaElement e) => SpiritEaters.Eat(c, e, 0.6f, 0.1f);
            if (!c.IsColonistPlayerControlled) { Eat(MagicArts.Six.RandomElement()); return; }
            Find.WindowStack.Add(new FloatMenu(MagicArts.Six.Select(e => new FloatMenuOption(ManaUtility.Label(e), () => Eat(e))).ToList()));
        }

        /// <summary>
        /// Eat a whole spirit. An evil one is a bad meal. A great spirit's power (Zarestia's Light Sphere) may make the
        /// body burst; if it holds, it takes the eater over while they acclimate.
        /// </summary>
        private static void DevourSpirit(Pawn c, LocalTargetInfo target)
        {
            if (target.Thing?.def == RZ_SpiritsDefOf.RZ_LightSphereItem)
            {
                target.Thing.Destroy();
                if (Rand.Chance(0.25f))
                {
                    for (int i = 0; i < 4 && !c.Dead; i++) c.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 14f, 1f, -1f, null));
                    Find.LetterStack.ReceiveLetter("RZ_GreatSpiritBurstLabel".Translate(), "RZ_GreatSpiritBurst".Translate(c.Named("PAWN")), LetterDefOf.NegativeEvent, c);
                    return;
                }
                foreach (ManaElement e in MagicArts.Six) SpiritEaters.Eat(c, e, 2f, 0.15f);
                Hediff s = c.health.hediffSet.GetFirstHediffOfDef(RZ_EaterDefOf.RZ_SpiritSaturation);
                if (s != null) s.Severity = Mathf.Max(s.Severity, 0.8f);
                c.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_Acclimating".Translate(), true);
                Find.LetterStack.ReceiveLetter("RZ_GreatSpiritEatenLabel".Translate(), "RZ_GreatSpiritEaten".Translate(c.Named("PAWN")), LetterDefOf.ThreatSmall, c);
                return;
            }
            Pawn sp = target.Pawn;
            Hediff_SpiritBody b = Spirits.BodyOf(sp);
            if (b == null) return;
            ManaElement el = b.evil ? ManaElement.Yin : b.element;
            bool evil = b.evil;
            if (FxManager.On) FxManager.Add(sp.Map, new FxBeam { from = FxAnchor.Of(sp), to = FxAnchor.Of(c), col = ManaUtility.ColorOf(el), width = 0.3f, life = 0.6f });
            sp.Destroy();
            SpiritEaters.Eat(c, el, 1.2f, evil ? 0.5f : 0.3f);
            if (evil && Rand.Chance(0.35f)) c.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_SpiritsTakeOver".Translate(), true);
        }
    }

    public static class EaterFx
    {
        /// <summary>A body of fire, of light, of water, gone into the wind; crystals of earth jutting from the back.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_EaterDefOf.RZ_FlameBody == null || !p.RaceProps.Humanlike) return;
            HediffSet set = p.health.hediffSet;
            Vector3 c = p.DrawPos;
            if (set.HasHediff(RZ_EaterDefOf.RZ_FlameBody))
            {
                d.Sprite(FxMats.Glow, new Color(1f, 0.5f, 0.2f, 0.55f), c, 1.8f, 0f, 0.0028f);
                if (!d.Light)
                    for (int k = 0; k < 6; k++)
                    {
                        float ph = Mathf.Repeat(clock * 1.4f + k / 6f, 1f);
                        d.Sprite(FxMats.PuffGlow, FxMath.A(Color.Lerp(new Color(1f, 0.8f, 0.4f), new Color(0.3f, 0.5f, 1f), ph), 1f - ph), c + FxMath.Dir(k * 60f) * 0.25f + Vector3.forward * ph * 0.9f, 0.4f * (1f - ph * 0.5f), clock * 200f, 0.0032f);
                    }
            }
            if (set.HasHediff(RZ_EaterDefOf.RZ_LightBody))
                d.Sprite(FxMats.Glow, new Color(1f, 0.97f, 0.8f, 0.6f + 0.2f * Mathf.Sin(clock * 9f)), c, 1.6f, 0f, 0.0035f);
            HediffDef water = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_WaterBody");
            if (water != null && set.HasHediff(water))
                d.Sprite(FxMats.Ring, new Color(0.5f, 0.75f, 1f, 0.55f), c, 1.3f + 0.05f * Mathf.Sin(clock * 5f), clock * 30f, 0.003f);
            if (SpiritEaters.Eaten(p, ManaElement.Earth) is Hediff earth && earth.Severity >= 1f && p.Rotation != Rot4.South && !d.Light)
                for (int s = -1; s <= 1; s += 2)
                    for (int k = 0; k < 3; k++)
                        IceShapes.Crystal(d, c + new Vector3(s * 0.15f, 0f, 0.15f), FxMath.Dir(s * (35f + k * 22f)), 0.5f - k * 0.08f, 0.12f, 0.8f, 0.0006f, p.thingIDNumber + k + s * 7);
        }
    }
}
