using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Roswaal L. Mathers, the court mage: magic of all six elements at the pinnacle of what a person can reach. The
    // Al multicasts (Duet, Trio, Quartet, Quintet, and Al Sextet with a second prodigy), sixfold casting as a trump card,
    // the Four Colors of Mana, magic bullets of light, the yellow eye that takes magic apart, the Divine Protection of
    // Sorcery (the web novel's), Fa Jin and the palm strike that hits from a distance, the black gloves that stop a holy
    // sword, and his Soul Transcription: dying, he overwrites a descendant and goes on.

    [DefOf]
    public static class RZ_RoswaalDefOf
    {
        public static HediffDef RZ_Multifold;
        public static TraitDef RZ_DP_Sorcery;
        public static TraitDef RZ_SoulTranscriber;
        public static AbilityDef RZ_FaJin;
        public static AbilityDef RZ_DistantPalm;
        public static ThingDef RZ_RoswaalGloves;
        static RZ_RoswaalDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_RoswaalDefOf));
    }

    public static class Roswaal
    {
        public static int AlKnown(Hediff_Gate g) => g?.grimoires?.Count(d => d.GetModExtension<SpellInfo>()?.tier == 3) ?? 0;

        public static bool Multifold(Pawn p) => RZ_RoswaalDefOf.RZ_Multifold != null && p?.health?.hediffSet?.HasHediff(RZ_RoswaalDefOf.RZ_Multifold) == true;

        /// <summary>A second prodigy of the caster's side nearby (Ezzo, for Al Sextet).</summary>
        public static Pawn ProdigyPartner(Pawn c, float range)
        {
            if (!c.Spawned) return null;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, c.Map, range, true).OfType<Pawn>())
            {
                if (p == c || p.Dead || p.Downed || p.Faction != c.Faction || p.InMentalState) continue;
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g != null && !g.broken && g.aptitude >= 4 && g.elements.Count >= 3) return p;
            }
            return null;
        }

        /// <summary>Fa Jin and the distant palm: a fighter's techniques, not magic. Kept in step with melee skill.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null || p.skills == null) return;
            int melee = p.skills.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
            if (Progression.Applies(p))
            {
                // Colonists learn them in the grimoire's martial arts tree.
                Set(p, RZ_RoswaalDefOf.RZ_FaJin, RZMod.Settings.faJin && Progression.MartialKnown(p, RZ_RoswaalDefOf.RZ_FaJin));
                Set(p, RZ_RoswaalDefOf.RZ_DistantPalm, RZMod.Settings.faJin && Progression.MartialKnown(p, RZ_RoswaalDefOf.RZ_DistantPalm));
                return;
            }
            Set(p, RZ_RoswaalDefOf.RZ_FaJin, RZMod.Settings.faJin && melee >= 14);
            Set(p, RZ_RoswaalDefOf.RZ_DistantPalm, RZMod.Settings.faJin && melee >= 17);
        }

        private static void Set(Pawn p, AbilityDef a, bool want)
        {
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>The black gloves catch a blade's edge, a holy sword's included.</summary>
        public static bool GlovesCatch(Pawn victim, DamageInfo dinfo)
        {
            if (RZ_RoswaalDefOf.RZ_RoswaalGloves == null || victim.apparel == null || victim.Downed || dinfo.Def == null) return false;
            if (dinfo.Def != DamageDefOf.Cut && dinfo.Def != DamageDefOf.Stab) return false;
            if (!(dinfo.Instigator is Pawn a) || !a.Spawned || !victim.Spawned || !a.Position.InHorDistOf(victim.Position, 1.9f)) return false;
            if (!victim.apparel.WornApparel.Any(w => w.def == RZ_RoswaalDefOf.RZ_RoswaalGloves) || !Rand.Chance(0.3f)) return false;
            MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_GlovesCaught".Translate(), new Color(0.8f, 0.8f, 0.85f), 1.8f);
            return true;
        }

        /// <summary>
        /// Soul Transcription: dying, the soul is written over a blood relative's (a descendant first), and goes on in
        /// that body: the name, the mind, the skills, the magic. The relative's own self is gone.
        /// </summary>
        public static void OnDeath(Pawn dead)
        {
            if (!RZMod.Settings.soulTranscription || RZ_RoswaalDefOf.RZ_SoulTranscriber == null || dead?.story?.traits?.HasTrait(RZ_RoswaalDefOf.RZ_SoulTranscriber) != true) return;
            if (dead.relations == null) return;
            Pawn vessel = dead.relations.FamilyByBlood
                .Where(r => r != dead && !r.Dead && r.RaceProps.Humanlike && r.story?.traits != null && r.ageTracker.AgeBiologicalYears >= 13)
                .OrderByDescending(r => r.relations.DirectRelationExists(PawnRelationDefOf.Parent, dead) ? 2 : dead.relations.DirectRelationExists(PawnRelationDefOf.Parent, r) ? 0 : 1)
                .ThenBy(r => r.ageTracker.AgeBiologicalYears).FirstOrDefault();
            if (vessel == null) return;
            Transcribe(dead, vessel);
        }

        /// <summary>Write one soul over another: name, traits, skills and magic carry over; the vessel's own self is gone.</summary>
        public static void Transcribe(Pawn dead, Pawn vessel)
        {
            string was = vessel.LabelShortCap;
            foreach (Trait tr in vessel.story.traits.allTraits.Where(x => x.sourceGene == null).ToList()) vessel.story.traits.RemoveTrait(tr, true);
            foreach (Trait tr in dead.story.traits.allTraits.Where(x => x.sourceGene == null)) if (!vessel.story.traits.HasTrait(tr.def)) vessel.story.traits.GainTrait(new Trait(tr.def, tr.Degree, true), true);
            SlothUtility.CopySkills(dead, vessel);
            if (dead.Name != null) vessel.Name = SlothUtility.CopyName(dead.Name);
            // The magic is the soul's, not the body's.
            Hediff_Gate from = ManaUtility.GateOf(dead);
            if (from != null)
            {
                if (ManaUtility.GateOf(vessel) == null) ManaUtility.MakeCaster(vessel, from.aptitude);
                Hediff_Gate to = ManaUtility.GateOf(vessel);
                if (to != null)
                {
                    to.aptitude = Mathf.Max(to.aptitude, from.aptitude);
                    foreach (ManaElement e in from.elements) if (!to.elements.Contains(e)) to.elements.Add(e);
                    foreach (var kv in from.practice) to.practice[kv.Key] = Mathf.Max(to.Practice(kv.Key), kv.Value);
                    foreach (AbilityDef d in from.grimoires) if (!to.grimoires.Contains(d)) to.grimoires.Add(d);
                    to.RefreshSpells(false);
                }
            }
            if (dead.Faction != null && vessel.Faction != dead.Faction)
            {
                if (vessel.IsPrisoner) vessel.guest?.SetGuestStatus(null);
                vessel.SetFaction(dead.Faction);
            }
            DivineProtections.EnsureExtras(vessel);
            Find.LetterStack.ReceiveLetter("RZ_TranscribedLabel".Translate(), "RZ_Transcribed".Translate(dead.Named("PAWN"), was), LetterDefOf.NeutralEvent, vessel);
        }
    }

    // ───────────────────────── The Al multicasts ─────────────────────────

    public enum AlMulti { Duet, Storm, Sextet }

    public class CompProperties_AlMulti : CompProperties_AbilityEffect
    {
        public AlMulti kind;
        public float radius = 6.9f;
        public int durationTicks = 360;
        public float power = 1f;
        public List<ManaElement> elements;
        public float partnerMana = 2f;
        public CompProperties_AlMulti() => compClass = typeof(CompAbilityEffect_AlMulti);
    }

    /// <summary>
    /// Al Duet: a sphere of water around the target, brought to the boil: a steam explosion. Al Trio and Al Quartet: a
    /// storm of three or four elements over an area, enough to wipe out a town or a city. Al Sextet (with a second
    /// prodigy): an aurora pillar that rewrites heaven and earth; it burns the target's own strength as fuel.
    /// </summary>
    public class CompAbilityEffect_AlMulti : CompAbilityEffect
    {
        public new CompProperties_AlMulti Props => (CompProperties_AlMulti)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.kind == AlMulti.Duet ? 2.9f : Props.radius);

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.kind == AlMulti.Sextet && Roswaal.ProdigyPartner(parent.pawn, 9.9f) == null) { reason = "RZ_SextetNoPartner".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float amp = SpellAmp.For(c);
            IntVec3 cell = target.Cell;
            switch (Props.kind)
            {
                case AlMulti.Duet: Duet(c, map, target, amp); break;
                case AlMulti.Storm:
                    MagicStorms.Of(map)?.Raise(c, cell, Props.radius, Props.durationTicks, Props.elements ?? new List<ManaElement> { ManaElement.Fire, ManaElement.Water, ManaElement.Wind }, Props.power * amp);
                    break;
                case AlMulti.Sextet: Sextet(c, map, cell, amp); break;
            }
        }

        private static void Duet(Pawn c, Map map, LocalTargetInfo target, float amp)
        {
            IntVec3 cell = target.Cell;
            List<Pawn> caught = IceMagic.HostilesNear(c, cell, 1.5f);
            foreach (Pawn p in caught) p.stances?.stunner?.StunFor(180, c, true, true, false);
            if (FxManager.On) FxManager.Add(map, new FxWaterSphere { at = cell.ToVector3Shifted(), life = 3.2f });
            WitchFactorComponent.Instance?.After(150, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                foreach (Pawn p in caught) if (!p.Dead) { var d = new DamageInfo(DamageDefOf.Burn, 30f * amp, 1f, -1f, c); d.SetIgnoreArmor(true); p.TakeDamage(d); }
                foreach (Pawn p in IceMagic.HostilesNear(c, cell, 3.9f)) if (!p.Dead) p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 12f * amp, 0.5f, -1f, c));
                FxManager.Shake(2f);
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = cell.ToVector3Shifted(), col = new Color(0.95f, 0.97f, 1f), radius = 3.9f, sparks = 24, smoke = new Color(0.95f, 0.95f, 0.98f, 0.7f) });
            });
        }

        private void Sextet(Pawn c, Map map, IntVec3 cell, float amp)
        {
            Pawn partner = Roswaal.ProdigyPartner(c, 9.9f);
            Hediff_Gate pg = ManaUtility.GateOf(partner);
            if (pg?.Need != null)
            {
                if (pg.Need.CurLevel >= Props.partnerMana) pg.Need.CurLevel -= Props.partnerMana;
                else { float d = Props.partnerMana - pg.Need.CurLevel; pg.Need.CurLevel = 0f; pg.Overdraw(d); }
            }
            if (FxManager.On) FxManager.Add(map, new FxAurora { at = cell.ToVector3Shifted(), radius = Props.radius, life = 3f });
            WitchFactorComponent.Instance?.After(90, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                FxManager.Shake(5f);
                foreach (Pawn p in IceMagic.HostilesNear(c, cell, Props.radius))
                {
                    // The stronger the target, the more fuel it gives the spell.
                    Hediff_Gate tg = ManaUtility.GateOf(p);
                    // It even shatters a dragon's halo (Al and Ezzo's Sextet against Volcanica).
                    if (Dragons.HideOf(p) is Hediff_DragonHide hide) { hide.halo = 0f; hide.scales *= 0.5f; }
                    float fuel = 50f + 30f * Mathf.Sqrt(p.BodySize) + (tg != null ? tg.aptitude * 15f : 0f) + (WitchFactorUtility.FactorsOf(p).Any() ? 40f : 0f) + (DivineProtections.AnyDP(p) ? 20f : 0f);
                    MagicArts.PiercingAuthority = true;
                    try
                    {
                        var d = new DamageInfo(RZ_MagicDefOf.RZ_MagicLight, fuel * amp, 1f, -1f, c);
                        d.SetIgnoreArmor(true);
                        p.TakeDamage(d);
                    }
                    finally { MagicArts.PiercingAuthority = false; }
                    // Every magic holding them up is torn off too.
                    foreach (HediffDef h in new[] { RZ_IceDefOf.RZ_HumaVeil, RZ_MagicDefOf.RZ_Camouflage, RZ_JuliusDefOf.RZ_SpiritStrength, RZ_JuliusDefOf.RZ_ClaristaEdge, RZ_MagicDefOf.RZ_Nect, DefDatabase<HediffDef>.GetNamedSilentFail("RZ_Cranvel") })
                    {
                        Hediff x = h != null && !p.Dead ? p.health.hediffSet.GetFirstHediffOfDef(h) : null;
                        if (x != null) p.health.RemoveHediff(x);
                    }
                }
            });
        }
    }

    /// <summary>Al Trio and Al Quartet: storms of several elements at once, raging over an area for a few seconds.</summary>
    public class MagicStorms : MapComponent
    {
        private class Storm { public Pawn caster; public IntVec3 center; public float radius, power; public int until; public List<ManaElement> elements; }
        private readonly List<Storm> storms = new List<Storm>();

        public MagicStorms(Map map) : base(map) { }
        public static MagicStorms Of(Map map) => map?.GetComponent<MagicStorms>();

        public void Raise(Pawn c, IntVec3 at, float radius, int ticks, List<ManaElement> elements, float power)
        {
            storms.Add(new Storm { caster = c, center = at, radius = radius, power = power, until = Find.TickManager.TicksGame + ticks, elements = elements });
            if (FxManager.On) FxManager.Add(map, new FxStorm { at = at.ToVector3Shifted(), radius = radius, life = ticks / 60f, elements = elements });
            FxManager.Shake(2f);
        }

        public override void MapComponentTick()
        {
            if (storms.Count == 0 || Find.TickManager.TicksGame % 30 != 0) return;
            storms.RemoveAll(s => Find.TickManager.TicksGame > s.until);
            foreach (Storm s in storms)
            {
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(s.center, map, s.radius, true).OfType<Pawn>().ToList())
                {
                    if (p.Dead || (s.caster != null ? !p.HostileTo(s.caster) : false) || !Rand.Chance(0.6f)) continue;
                    ManaElement e = s.elements.RandomElement();
                    DamageDef d = e == ManaElement.Fire ? RZ_MagicDefOf.RZ_MagicFire : e == ManaElement.Water ? RZ_MagicDefOf.RZ_MagicIce : e == ManaElement.Earth ? RZ_MagicDefOf.RZ_MagicEarth : RZ_MagicDefOf.RZ_MagicWind;
                    p.TakeDamage(new DamageInfo(d, Rand.Range(9f, 14f) * s.power, 0.4f, -1f, s.caster));
                    if (!p.Dead && e == ManaElement.Earth) p.stances?.stunner?.StunFor(40, s.caster, true, true, false);
                }
                // What stands in it is torn apart too: buildings battered, fires everywhere the fire touches.
                for (int i = 0; i < 3; i++)
                {
                    IntVec3 x = s.center + GenRadial.RadialPattern[Rand.Range(0, GenRadial.NumCellsInRadius(s.radius))];
                    if (!x.InBounds(map)) continue;
                    Building b = x.GetEdifice(map);
                    if (b != null && b.def.useHitPoints && b.Faction != s.caster?.Faction) b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 25f * s.power, 0.5f, -1f, s.caster));
                    if (s.elements.Contains(ManaElement.Fire) && Rand.Chance(0.3f)) FireUtility.TryStartFireIn(x, map, 0.4f, s.caster);
                }
            }
        }
    }

    // ───────────────────────── Sixfold casting ─────────────────────────

    /// <summary>While multifold casting holds, every ordinary spell goes off once per element (up to six at once). It strains the body.</summary>
    public static class MultifoldCasting
    {
        public static int Extra(Pawn p)
        {
            if (!Roswaal.Multifold(p)) return 0;
            Hediff_Gate g = ManaUtility.GateOf(p);
            return g == null ? 0 : Mathf.Clamp(g.elements.Count, 1, 6) - 1;
        }
    }

    // ───────────────────────── Yellow eye, Fa Jin ─────────────────────────

    public enum RoswaalArt { YellowEye, FaJin, DistantPalm }

    public class CompProperties_RoswaalArt : CompProperties_DP
    {
        public RoswaalArt art;
        public float radius = 3.9f;
        public float damage = 22f;
        public CompProperties_RoswaalArt() => compClass = typeof(CompAbilityEffect_RoswaalArt);
    }

    public class CompAbilityEffect_RoswaalArt : CompAbilityEffect_DP
    {
        public CompProperties_RoswaalArt Props => (CompProperties_RoswaalArt)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == RoswaalArt.YellowEye) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            if (Props.art == RoswaalArt.YellowEye) { YellowEye(c, target.Cell); return; }
            if (target.Pawn != null) Palm(c, target.Pawn, Props.art == RoswaalArt.DistantPalm);
        }

        /// <summary>
        /// The yellow eye, after a moment's concentration, takes magic apart: fields, barriers and negations in the area
        /// come undone, enemies lose the magic holding them up, and allies are freed from magic holding them down.
        /// </summary>
        private void YellowEye(Pawn c, IntVec3 cell)
        {
            Map map = c.Map;
            IceFields.Of(map)?.Dispel(cell);
            MagicBarriers.Of(map)?.Dispel(cell);
            NegationFields m = NegationFields.Of(map);
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(cell, map, Props.radius, true).OfType<Pawn>().ToList())
            {
                if (p.Dead) continue;
                if (m != null && m.Holds(p) && p != c) m.End(p);
                bool foe = p.HostileTo(c);
                HediffDef[] undo = foe
                    ? new[] { RZ_IceDefOf.RZ_HumaVeil, RZ_MagicDefOf.RZ_Camouflage, RZ_MagicDefOf.RZ_Nect, RZ_JuliusDefOf.RZ_SpiritStrength, RZ_JuliusDefOf.RZ_ClaristaEdge, RZ_IceDefOf.RZ_RecognitionObstructed, RZ_BeatriceDefOf.RZ_EMM, RZ_RoswaalDefOf.RZ_Multifold, DefDatabase<HediffDef>.GetNamedSilentFail("RZ_Cranvel") }
                    : new[] { RZ_MagicDefOf.RZ_OlShamakSeal, RZ_IceDefOf.RZ_FrozenSolid, RZ_IceDefOf.RZ_Freezing, RZ_IceDefOf.RZ_IceFlower, RZ_BeatriceDefOf.RZ_IceSeed, RZ_JuliusDefOf.RZ_SpiritWeakened, RZ_MagicDefOf.RZ_DarknessSleep, RZ_MagicDefOf.RZ_BanisherIllusion, RZ_SpiritsDefOf.RZ_Possessed };
                foreach (HediffDef d in undo)
                {
                    if (d == null) continue;
                    foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => h.def == d).ToList()) p.health.RemoveHediff(h);
                }
            }
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = cell.ToVector3Shifted(), col = new Color(1f, 0.9f, 0.3f), radius = Props.radius, count = 2 });
                FxManager.Add(map, new FxDeadSpot { at = cell.ToVector3Shifted() });
            }
        }

        /// <summary>
        /// Fa Jin: one blow whose force goes through muscle into the organs behind it. Armour doesn't help. A fire
        /// mage's palm scorches them too. The distant palm sends the same force across the room.
        /// </summary>
        private void Palm(Pawn c, Pawn t, bool far)
        {
            BodyPartRecord organ = t.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside)
                .Where(x => x.parent != null && x.parent.def == BodyPartDefOf.Torso).RandomElementWithFallback();
            float dmg = Props.damage * (c.GetStatValue(StatDefOf.MeleeDamageFactor));
            var d = new DamageInfo(DamageDefOf.Blunt, dmg, 1f, -1f, c, organ);
            d.SetIgnoreArmor(true);
            t.TakeDamage(d);
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (!t.Dead && g != null && !g.broken && g.elements.Contains(ManaElement.Fire))
            {
                var b = new DamageInfo(DamageDefOf.Burn, dmg * 0.4f, 1f, -1f, c, organ);
                b.SetIgnoreArmor(true);
                t.TakeDamage(b);
            }
            if (!t.Dead) t.stances?.stunner?.StunFor(60, c, true, true, false);
            if (FxManager.On)
            {
                if (far) FxManager.Add(c.Map, new FxBeam { from = FxAnchor.Of(c), to = FxAnchor.Of(t), col = new Color(0.9f, 0.9f, 1f, 0.6f), width = 0.3f, life = 0.25f });
                FxManager.Add(c.Map, new FxWaves { at = t.DrawPos, col = g != null && g.elements.Contains(ManaElement.Fire) ? new Color(1f, 0.55f, 0.3f) : new Color(0.9f, 0.9f, 1f), radius = 1f, count = 1 });
            }
        }
    }

    // ───────────────────────── Effects ─────────────────────────

    /// <summary>Al Duet: a sphere of water closing round the target, brought to the boil.</summary>
    public class FxWaterSphere : FxEffect
    {
        public Vector3 at;

        public override void Draw(FxDraw d, float age)
        {
            float grow = FxMath.OutBack(Mathf.Clamp01(age / 0.4f));
            float boil = Mathf.Clamp01((age - 1f) / 1.5f);
            Color water = Color.Lerp(new Color(0.35f, 0.65f, 1f), new Color(0.95f, 0.95f, 1f), boil);
            d.Sprite(FxMats.Glow, FxMath.A(water, 0.35f), at, 3.2f * grow, 0f, 0.003f);
            d.Sprite(FxMats.Ring, FxMath.A(water, 0.9f), at, 2.6f * grow * (1f + 0.04f * Mathf.Sin(age * 20f * boil)), age * 30f, 0.0031f);
            if (d.Light) return;
            for (int k = 0; k < 10; k++)
            {
                float ph = Mathf.Repeat(age * (0.8f + boil * 2f) + k / 10f, 1f);
                d.Sprite(FxMats.Glow, FxMath.A(Color.white, boil * (1f - ph)), at + FxMath.Dir(k * 36f) * 0.8f * ph, 0.18f, 0f, 0.0032f);
            }
        }
    }

    /// <summary>Al Trio / Al Quartet: each element's colour whirling over the area, with streaks and flashes through it.</summary>
    public class FxStorm : FxEffect
    {
        public Vector3 at;
        public float radius = 7f;
        public List<ManaElement> elements;

        public override void Draw(FxDraw d, float age)
        {
            float fade = Mathf.Clamp01(age / 0.5f) * (1f - Mathf.Clamp01((age - (life - 0.8f)) / 0.8f));
            int n = elements?.Count ?? 3;
            for (int i = 0; i < n; i++)
            {
                Color col = ManaUtility.ColorOf(elements[i]);
                d.Band(FxMats.GlowStrip, FxMath.A(col, 0.45f * fade), at, radius * (0.55f + 0.15f * i), 0.5f, age * (90f + 30f * i) * (i % 2 == 0 ? 1f : -1f), 64, 3f, 0.003f + i * 0.0001f);
                d.Sprite(FxMats.Puff, FxMath.A(col, 0.18f * fade), at + FxMath.Dir(age * 50f + i * 120f) * radius * 0.4f, radius * 1.1f, age * 40f, 0.0028f);
            }
            if (d.Light) return;
            for (int k = 0; k < 16; k++)
            {
                float a = FxMath.Range(seed, k, 0f, 360f) + age * 160f;
                float r = radius * Mathf.Sqrt(FxMath.Hash(seed, k + 30));
                Color col = ManaUtility.ColorOf(elements[k % n]);
                d.Quad(FxMats.Streak, FxMath.A(col, fade), at + FxMath.Dir(a) * r, 0.1f, 1.2f, a + 90f, 0.0033f);
            }
        }
    }

    /// <summary>Al Sextet: an aurora pillar coming down, every colour of every element.</summary>
    public class FxAurora : FxEffect
    {
        public Vector3 at;
        public float radius = 4f;

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / 1.5f);
            float fade = 1f - Mathf.Clamp01((age - (life - 0.8f)) / 0.8f);
            for (int k = 0; k < 6; k++)
            {
                Color col = ManaUtility.ColorOf(MagicArts.Six[k]);
                float off = (k - 2.5f) * radius * 0.22f + Mathf.Sin(age * 2f + k) * 0.3f;
                d.Quad(FxMats.GlowStrip, FxMath.A(col, 0.55f * t * fade), at + Vector3.right * off + Vector3.forward * 6f, radius * 0.45f, 14f, 0f, 0.0034f + k * 0.00005f);
            }
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, t * fade), at, radius * 2.4f * t, 0f, 0.0036f);
            d.Sprite(FxMats.Ring, FxMath.A(new Color(0.9f, 1f, 0.95f), fade), at, radius * 2f * (0.6f + 0.4f * t), age * 20f, 0.0035f);
        }
    }
}
