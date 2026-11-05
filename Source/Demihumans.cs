using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Demi-humans. Biotech's cosmetic genes (ears, tails, horns, bodies, skin) cover what they look like; these genes
    // add what makes each race itself:
    //  - Elves (ageless, deep Gates), giants (huge and strong, long-lived), dwarves (small and weak, but often born
    //    with a Divine Protection), the Evil Eye Tribe (each eye its own power), the Cyclops Tribe (sees far, sees heat
    //    and mana, reads feelings), weaponkin (metal limbs shaped into weapons), steelfolk (bodies of stone and metal),
    //    glow people (a glintstone in the brow that brightens with every soul it takes), the Multi-Arm Tribe (Kurgan's
    //    people: extra arms, huge, and almost no talent for magic).
    //  - Beastfolk: keener senses and tougher bodies (Divine Protections' bodily backlash barely touches them), with
    //    an animal's gift on top: a snake's regeneration and venom, a lizard's camouflage, a mole's or bat's night eyes,
    //    a centaur's javelin. Half- and quarter-bloods can beastify: Garfiel's golden tiger (huge strength, may lose
    //    their reason), Frederica's leopard (speed, never loses it), a werewolf's wolf (and every werewolf is born with
    //    the Divine Protection of Ambushing). Partial beastification turns just the arms.
    //  - Garfiel's Earth Spirit protection gains its earth arts; his twin shields.
    // Every one of these xenotypes turns up now and then in the world's factions.

    [DefOf]
    public static class RZ_DemiDefOf
    {
        public static GeneDef RZ_Elf;
        public static GeneDef RZ_Giant;
        public static GeneDef RZ_Dwarf;
        public static GeneDef RZ_EvilEye;
        public static GeneDef RZ_Cyclops;
        public static GeneDef RZ_GlowPeople;
        public static GeneDef RZ_Beastfolk;
        public static GeneDef RZ_Beast_Tiger;
        public static GeneDef RZ_Beast_Leopard;
        public static GeneDef RZ_Beast_Wolf;
        public static GeneDef RZ_MultiArm;
        public static GeneDef RZ_Steelfolk;
        public static HediffDef RZ_Radiance;
        public static HediffDef RZ_BeastArms;
        public static HediffDef RZ_EarthShield;
        public static HediffDef RZ_EyeWithered;
        public static AbilityDef RZ_EvilEye_Binding;
        public static AbilityDef RZ_EvilEye_Insight;
        public static AbilityDef RZ_EvilEye_Withering;
        public static ThingDef RZ_TwinShields;
        public static ThingDef RZ_DemonCleaver;
        static RZ_DemiDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DemiDefOf));
    }

    /// <summary>On a demi-human gene: a hediff its bearer always has (claws, a metal arm, keen senses).</summary>
    public class DemiGeneExt : DefModExtension
    {
        public HediffDef bearerHediff;
        public float manaFactor = 1f;
        public bool toughBody;          // a Divine Protection's bodily backlash barely touches them
        public float smellRadius;       // they sniff out whoever is hiding nearby
        public List<string> cosmeticGenes;   // Biotech look genes, added to the matching xenotype if they exist
    }

    public static class Demihumans
    {
        public static readonly Color EyeViolet = new Color(0.75f, 0.45f, 1f);
        public static readonly Color Earth = new Color(0.72f, 0.58f, 0.38f);

        public static bool Has(Pawn p, GeneDef g) => g != null && p?.genes != null && p.genes.HasActiveGene(g);

        private static List<GeneDef> demiGenes;
        private static List<GeneDef> DemiGenes => demiGenes ??= DefDatabase<GeneDef>.AllDefsListForReading.Where(g => g.HasModExtension<DemiGeneExt>()).ToList();

        private static IEnumerable<DemiGeneExt> Exts(Pawn p)
        {
            if (p?.genes == null) yield break;
            foreach (GeneDef g in DemiGenes) if (p.genes.HasActiveGene(g)) yield return g.GetModExtension<DemiGeneExt>();
        }

        /// <summary>Elves' Gates run twice as deep; dwarves' are small; the Multi-Arm Tribe barely has one.</summary>
        public static float ManaFactor(Pawn p)
        {
            if (p?.genes == null) return 1f;
            float f = 1f;
            foreach (DemiGeneExt e in Exts(p)) f *= e.manaFactor;
            return f;
        }

        public static bool ToughBody(Pawn p) => p?.genes != null && Exts(p).Any(e => e.toughBody);

        // ───── Every ten seconds ─────

        public static void Sync(Pawn p)
        {
            if (p?.genes == null || p.Dead) return;
            foreach (GeneDef g in DemiGenes)
            {
                HediffDef hd = g.GetModExtension<DemiGeneExt>().bearerHediff;
                if (hd == null) continue;
                bool want = p.genes.HasActiveGene(g);
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(hd);
                if (want && h == null) p.health.AddHediff(hd);
                else if (!want && h != null && !DemiGenes.Any(o => o != g && o.GetModExtension<DemiGeneExt>().bearerHediff == hd && p.genes.HasActiveGene(o))) p.health.RemoveHediff(h);
            }
            // Every werewolf is born with Ambushing.
            if (Has(p, RZ_DemiDefOf.RZ_Beast_Wolf) && RZ_DPDefOf.RZ_DP_Ambushing != null && !DivineProtections.HasTrait(p, RZ_DPDefOf.RZ_DP_Ambushing) && p.story?.traits != null)
                DivineProtections.Give(p, RZ_DPDefOf.RZ_DP_Ambushing);
            // An evil eye: whichever one this person was born with.
            if (p.abilities != null)
            {
                Gene_EvilEye eye = p.genes.GetGene(RZ_DemiDefOf.RZ_EvilEye) as Gene_EvilEye;
                AbilityDef[] eyes = { RZ_DemiDefOf.RZ_EvilEye_Binding, RZ_DemiDefOf.RZ_EvilEye_Insight, RZ_DemiDefOf.RZ_EvilEye_Withering };
                for (int i = 0; i < eyes.Length; i++)
                {
                    if (eyes[i] == null) continue;
                    bool want = eye != null && eye.Active && eye.eye == i;
                    bool has = p.abilities.GetAbility(eyes[i], true) != null;
                    if (want && !has) p.abilities.GainAbility(eyes[i]);
                    else if (!want && has) p.abilities.RemoveAbility(eyes[i]);
                }
            }
        }

        /// <summary>Every few seconds: a keen nose, or a cyclops' eye for heat and mana, finds whoever hides nearby.</summary>
        public static void Track(Pawn p)
        {
            if (!p.Spawned || p.Downed || p.genes == null) return;
            float r = 0f;
            foreach (DemiGeneExt e in Exts(p)) r = Mathf.Max(r, e.smellRadius);
            if (r > 0f) Crusch.Unveil(p, r);
        }

        // ───── Hooks ─────

        /// <summary>A glow person's glintstone takes in the soul of whoever they kill, and shines brighter.</summary>
        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!(dinfo?.Instigator is Pawn killer) || killer == victim || !Has(killer, RZ_DemiDefOf.RZ_GlowPeople) || !victim.RaceProps.Humanlike || RZ_DemiDefOf.RZ_Radiance == null) return;
            Hediff h = killer.health.hediffSet.GetFirstHediffOfDef(RZ_DemiDefOf.RZ_Radiance) ?? killer.health.AddHediff(RZ_DemiDefOf.RZ_Radiance);
            h.Severity = Mathf.Min(1f, h.Severity + 0.05f);
            if (killer.Spawned)
            {
                MoteMaker.ThrowText(killer.DrawPos, killer.Map, "RZ_SoulTaken".Translate(), new Color(0.85f, 0.95f, 1f), 2f);
                if (FxManager.On && victim.MapHeld == killer.Map)
                    FxManager.Add(killer.Map, new FxBeam { from = victim.PositionHeld.ToVector3Shifted(), to = FxAnchor.Of(killer), col = new Color(0.85f, 0.95f, 1f), width = 0.08f, life = 0.7f, impact = false });
            }
        }

        /// <summary>Garfiel's twin shields stop a quarter of the blows and shots that would land.</summary>
        public static bool ShieldBlock(Pawn victim, DamageInfo d)
        {
            if (RZ_DemiDefOf.RZ_TwinShields == null || victim.equipment?.Primary?.def != RZ_DemiDefOf.RZ_TwinShields) return false;
            if (d.Instigator == null || d.Def == null || d.Def.isExplosive || !d.Def.harmsHealth || !Rand.Chance(0.25f)) return false;
            if (victim.Spawned)
            {
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_ShieldBlocked".Translate(), new Color(0.9f, 0.85f, 0.7f), 1.6f);
                if (FxManager.On) FxManager.Add(victim.Map, new FxBurst { at = victim.DrawPos, col = new Color(1f, 0.9f, 0.6f), radius = 0.4f, sparks = 8, smoke = new Color(0, 0, 0, 0) });
            }
            return true;
        }
    }

    // ───────────────────────── Genes with a roll ─────────────────────────

    /// <summary>Dwarves are small and weak, but far more often than anyone else they're born with a Divine Protection.</summary>
    public class Gene_Dwarf : Gene
    {
        public bool rolled;

        public override void PostAdd()
        {
            base.PostAdd();
            if (rolled) return;
            rolled = true;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p?.story?.traits == null || p.Dead || DivineProtections.AnyDP(p) || !Rand.Chance(0.5f)) return;
                TraitDef dp = DivineProtections.Pick(p);
                if (dp != null) DivineProtections.Give(p, dp);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rolled, "rolled");
        }
    }

    /// <summary>The Evil Eye Tribe: each person's eye does its own thing. Which one is fixed at birth.</summary>
    public class Gene_EvilEye : Gene
    {
        public int eye = -1;

        public override void PostAdd()
        {
            base.PostAdd();
            if (eye < 0) eye = Rand.Range(0, 3);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref eye, "eye", -1);
        }
    }

    // ───────────────────────── Beastification ─────────────────────────

    /// <summary>On a beast-form hediff: which vanilla animal it looks like, how big, and what tint.</summary>
    public class BeastformExt : DefModExtension
    {
        public List<string> kinds = new List<string>();
        public float scale = 1.4f;
        public Color color = Color.white;
        public float berserkChance;      // per few seconds in a fight: Garfiel's tiger may lose its reason
    }

    public class Hediff_Beastform : HediffWithComps
    {
        private Graphic graphic;
        public BeastformExt Ext => def.GetModExtension<BeastformExt>();

        public Graphic Graphic
        {
            get
            {
                if (graphic != null) return graphic;
                BeastformExt e = Ext;
                if (e == null) return null;
                foreach (string k in e.kinds.Concat(new[] { "Cougar", "Panther", "Lynx", "Wolf_Timber", "Warg" }))
                {
                    GraphicData gd = DefDatabase<PawnKindDef>.GetNamedSilentFail(k)?.lifeStages?.LastOrDefault()?.bodyGraphicData;
                    if (gd?.texPath == null) continue;
                    graphic = GraphicDatabase.Get<Graphic_Multi>(gd.texPath, ShaderDatabase.Cutout, gd.drawSize * e.scale, e.color);
                    break;
                }
                return graphic;
            }
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (!pawn.Spawned) return;
            if (FxManager.On)
            {
                FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = Ext?.color ?? Color.white, radius = 1.4f, sparks = 18, smoke = new Color(0.5f, 0.45f, 0.35f, 0.5f) });
                FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = Ext?.color ?? Color.white, radius = 3f, count = 2 });
            }
            FxManager.Shake(1.5f);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            if (pawn.Downed) { pawn.health.RemoveHediff(this); return; }
            float chance = Ext?.berserkChance ?? 0f;
            if (chance > 0f && !pawn.InMentalState && Rand.Chance(chance) && Meteors.HostilesNear(pawn, 12f))
            {
                pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_BeastLostReason".Translate(), true);
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_LostReason".Translate(), new Color(1f, 0.4f, 0.3f), 3f);
            }
        }
    }

    public static class Beastform
    {
        public static Hediff_Beastform Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Beastform>();

        public static bool Form(Pawn p, out Graphic g, out float lift)
        {
            g = null; lift = 0f;
            if (p == null || p.Dead) return false;
            g = Of(p)?.Graphic;
            return g != null;
        }

        /// <summary>Which beast this person turns into: the tiger before the leopard before the wolf.</summary>
        public static HediffDef FormFor(Pawn p)
        {
            if (Demihumans.Has(p, RZ_DemiDefOf.RZ_Beast_Tiger)) return HediffDef.Named("RZ_Beastform_Tiger");
            if (Demihumans.Has(p, RZ_DemiDefOf.RZ_Beast_Leopard)) return HediffDef.Named("RZ_Beastform_Leopard");
            if (Demihumans.Has(p, RZ_DemiDefOf.RZ_Beast_Wolf)) return HediffDef.Named("RZ_Beastform_Wolf");
            return null;
        }
    }

    // ───────────────────────── Arts ─────────────────────────

    public enum DemiArt { Beastify, BeastArms, EyeBinding, EyeInsight, EyeWithering, Javelin, ArmFlurry }

    public class CompProperties_DemiArt : CompProperties_AbilityEffect
    {
        public DemiArt art;
        public ThingDef projectile;
        public CompProperties_DemiArt() => compClass = typeof(CompAbilityEffect_DemiArt);
    }

    public class CompAbilityEffect_DemiArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_DemiArt Props => (CompProperties_DemiArt)props;
        public bool AISkip => Props.art == DemiArt.EyeInsight;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if ((Props.art == DemiArt.EyeBinding || Props.art == DemiArt.EyeWithering || Props.art == DemiArt.ArmFlurry) && (target.Pawn == null || target.Pawn == parent.pawn || target.Pawn.Dead)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Pawn t = target.Pawn;
            switch (Props.art)
            {
                case DemiArt.Beastify:
                {
                    Hediff_Beastform cur = Beastform.Of(c);
                    if (cur != null) { c.health.RemoveHediff(cur); break; }
                    HediffDef form = Beastform.FormFor(c);
                    if (form != null) c.health.AddHediff(form);
                    break;
                }
                case DemiArt.BeastArms:
                {
                    Hediff old = c.health.hediffSet.GetFirstHediffOfDef(RZ_DemiDefOf.RZ_BeastArms);
                    if (old != null) c.health.RemoveHediff(old);
                    c.health.AddHediff(RZ_DemiDefOf.RZ_BeastArms);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(1f, 0.85f, 0.45f), radius = 0.8f, sparks = 10 });
                    break;
                }
                case DemiArt.EyeBinding:
                {
                    // The eye holds them where they stand. The less psychically sensitive, the better they shake it off.
                    float chance = Mathf.Clamp(t.GetStatValue(StatDefOf.PsychicSensitivity) * 0.85f, 0.15f, 0.95f);
                    if (!t.RaceProps.Humanlike) chance = 0.85f;
                    if (Rand.Chance(chance)) { t.stances?.stunner?.StunFor(240, c, true, true, false); MoteMaker.ThrowText(t.DrawPos, map, "RZ_EyeBound".Translate(), Demihumans.EyeViolet, 2f); }
                    else MoteMaker.ThrowText(t.DrawPos, map, "RZ_Resisted".Translate(), Color.white, 1.6f);
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = FxAnchor.Of(t), radius = 0.9f, col = Demihumans.EyeViolet, life = 1.2f });
                    break;
                }
                case DemiArt.EyeInsight:
                    Crusch.Unveil(c, 24.9f);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = Demihumans.EyeViolet, radius = 24.9f, count = 2 });
                    break;
                case DemiArt.EyeWithering:
                {
                    Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_DemiDefOf.RZ_EyeWithered);
                    if (h != null) t.health.RemoveHediff(h);
                    t.health.AddHediff(RZ_DemiDefOf.RZ_EyeWithered);
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = t.DrawPos, radius = 0.9f, col = new Color(0.35f, 0.2f, 0.45f, 0.6f), puffs = 8 });
                    break;
                }
                case DemiArt.Javelin:
                {
                    // A centaur's javelin, thrown at a gallop: it hits like a magic stone cannon.
                    if (Props.projectile == null) break;
                    var proj = (Projectile)GenSpawn.Spawn(Props.projectile, c.Position, map);
                    proj.Launch(c, c.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, null, null);
                    break;
                }
                case DemiArt.ArmFlurry:
                {
                    // Every arm strikes at once. With a demon cleaver in hand, the swings throw up a gale.
                    bool cleaver = c.equipment?.Primary?.def == RZ_DemiDefOf.RZ_DemonCleaver;
                    float mult = c.GetStatValue(StatDefOf.MeleeDamageFactor);
                    for (int i = 0; i < 4 && !t.Dead; i++)
                        t.TakeDamage(new DamageInfo(cleaver ? DamageDefOf.Cut : DamageDefOf.Blunt, (cleaver ? 22f : 10f) * mult, cleaver ? 0.5f : 0.2f, -1f, c));
                    if (!t.Dead) t.stances?.stunner?.StunFor(90, c, true, true, false);
                    Vector3 dir = FxMath.Flat(t.DrawPos - c.DrawPos).normalized;
                    if (cleaver)
                        foreach (Pawn o in DragonArts.Cone(c, t.Position, 5f, 100f))
                            if (o != t && o.HostileTo(c) && !o.Dead) SlothArts.Knockback(o, o.DrawPos - c.DrawPos, 2, c);
                    if (FxManager.On)
                        for (int k = 0; k < 4; k++)
                            FxManager.Add(map, new FxSlash { at = c.DrawPos + dir * 0.5f, dir = FxMath.Rot(dir, (k - 1.5f) * 25f), radius = 1.2f + k * 0.2f, travel = cleaver ? 3f : 0f, col = cleaver ? new Color(0.9f, 0.95f, 1f) : new Color(0.75f, 0.85f, 1f), life = 0.35f, delay = k * 0.06f });
                    break;
                }
            }
        }
    }

    // ───────────────────────── Garfiel's Earth Spirit arts ─────────────────────────

    /// <summary>A wall of earth thrown up around him: it takes blows and spells until it crumbles.</summary>
    public class Hediff_EarthShield : Hediff_LightningMantle
    {
        protected override Color Col => Demihumans.Earth;
    }

    public class CompAbilityEffect_EarthShield : CompAbilityEffect_DP
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Hediff old = c.health.hediffSet.GetFirstHediffOfDef(RZ_DemiDefOf.RZ_EarthShield);
            if (old != null) c.health.RemoveHediff(old);
            var h = (Hediff_EarthShield)c.health.AddHediff(RZ_DemiDefOf.RZ_EarthShield);
            h.pool = 90f;
            if (c.Spawned && FxManager.On)
            {
                FxManager.Add(c.Map, new FxQuakeCracks { at = c.DrawPos, radius = 2f, life = 1f });
                FxManager.Add(c.Map, new FxBurst { at = c.DrawPos, col = Demihumans.Earth, radius = 1.2f, sparks = 16, smoke = new Color(0.45f, 0.38f, 0.28f, 0.6f) });
            }
        }
    }

    /// <summary>The ground in front bursts: debris tears into everyone there and throws them back.</summary>
    public class CompAbilityEffect_EarthBurst : CompAbilityEffect_DP
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            foreach (Pawn p in DragonArts.Cone(c, target.Cell, 8f, 80f))
            {
                if (!p.HostileTo(c)) continue;
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 16f, 0.3f, -1f, c));
                if (!p.Dead) SlothArts.Knockback(p, p.DrawPos - c.DrawPos, 2, c);
            }
            if (!FxManager.On) return;
            Vector3 dir = FxMath.Flat(target.CenterVector3 - c.DrawPos).normalized;
            for (int k = 1; k <= 4; k++)
                FxManager.Add(map, new FxBurst { at = c.DrawPos + dir * k * 1.8f, col = Demihumans.Earth, radius = 0.9f + k * 0.15f, sparks = 12, smoke = new Color(0.45f, 0.38f, 0.28f, 0.6f), delay = k * 0.06f });
            FxManager.Add(map, new FxQuakeCracks { at = c.DrawPos + dir * 3f, radius = 3.5f, life = 1.2f });
            FxManager.Shake(1.5f);
        }
    }

    // ───────────────────────── Drawing ─────────────────────────

    public static class DemiFx
    {
        /// <summary>A glow person's glintstone, brighter the more souls it holds.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_DemiDefOf.RZ_GlowPeople == null || p.genes == null || d.Light || !p.genes.HasActiveGene(RZ_DemiDefOf.RZ_GlowPeople) || Beastform.Of(p) != null) return;
            float sev = p.health.hediffSet.GetFirstHediffOfDef(RZ_DemiDefOf.RZ_Radiance)?.Severity ?? 0f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 1.6f + p.thingIDNumber);
            d.Sprite(FxMats.Glow, new Color(0.8f, 0.95f, 1f, 0.15f + 0.5f * sev + 0.1f * pulse), p.DrawPos + new Vector3(0f, 0f, 0.42f), 0.25f + 0.35f * sev, 0f, 0.005f);
        }
    }

    // ───────────────────────── Setup ─────────────────────────

    /// <summary>
    /// Adds Biotech's look genes (pointed ears, tails, horns, bodies) to the demi-human xenotypes where those genes
    /// exist, and puts the xenotypes into the world's factions at a small chance each.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class DemiSetup
    {
        static DemiSetup()
        {
            if (!ModsConfig.BiotechActive) return;
            var xenos = DefDatabase<XenotypeDef>.AllDefsListForReading.Where(x => x.defName.StartsWith("RZ_X_")).ToList();
            foreach (XenotypeDef x in xenos)
            {
                DemiXenoExt e = x.GetModExtension<DemiXenoExt>();
                if (e?.lookGenes == null) continue;
                foreach (string n in e.lookGenes)
                {
                    GeneDef g = DefDatabase<GeneDef>.GetNamedSilentFail(n);
                    if (g != null && !x.genes.Contains(g)) x.genes.Add(g);
                }
            }
            if (!RZMod.Settings.demihumansInFactions) return;
            var field = AccessTools.Field(typeof(XenotypeSet), "xenotypeChances");
            if (field == null) return;
            foreach (FactionDef f in DefDatabase<FactionDef>.AllDefsListForReading)
            {
                if (!f.humanlikeFaction || f.isPlayer || f.hidden || f.xenotypeSet == null) continue;
                if (!(field.GetValue(f.xenotypeSet) is List<XenotypeChance> list)) continue;
                foreach (XenotypeDef x in xenos)
                {
                    float chance = x.GetModExtension<DemiXenoExt>()?.factionChance ?? 0f;
                    if (chance > 0f && !list.Any(c => c.xenotype == x)) list.Add(new XenotypeChance(x, chance));
                }
            }
        }
    }

    public class DemiXenoExt : DefModExtension
    {
        public List<string> lookGenes;
        public float factionChance = 0.004f;
    }
}
