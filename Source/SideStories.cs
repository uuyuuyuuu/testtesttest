using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Side stories: the people around the main story that the mod didn't have yet.
    //  - The Evil Eye Tribe's rarer eyes: Melty's Bewitchment, Black Dog's Magic Absorption, Melinda's Pride and Vainglory
    //    (sometimes both, one in each socket), Salum's Avarice, and Palladio's marking eye.
    //  - Capella's Beloved Children: Dandon, Clarissa (pebbles that shatter the ground), Reborn (silence and giant shears),
    //    Tornel (Detour), Bellaris (Ring Finger: sulfur and emotion), Arbalest, Tiga (Divine Protection of Insensitivity),
    //    and sometimes Sithonia, an imperfect curse doll. And afterwards, two of them who ran: White Sheep and Black Dog.
    //  - The Gustekan Church: Temple Knights with the Silver Blessing, Itinerant Preachers with their seal and steel gloves,
    //    the Muskrim flower, and Witch Hunts that come for half-elves, the black-haired and the Witch-touched.
    //  - The Omega Party passing through: Omega (the Witch of Greed in Ryuzu Shima's body), Colette, Palmyra and Noelle.
    //  - Goz Ralfon's golden mace and its Howl, the Pruning Corps' shears, Carol Remendis's aerial swordsmanship,
    //    a Ryuzu copy's self-destruction, and a handful of traits (Valga's strategist, Goz's hearing, Lamia's poison,
    //    Colette and Palmyra's miasma resistance, Sphinx's "observation: required").

    [DefOf]
    public static class RZ_SideDefOf
    {
        public static AbilityDef RZ_EvilEye_Bewitch, RZ_EvilEye_Absorb, RZ_EvilEye_Pride, RZ_EvilEye_Vainglory, RZ_EvilEye_Avarice, RZ_EvilEye_Mark;
        public static AbilityDef RZ_RyuzuSelfDestruct, RZ_LionsHowl, RZ_ShatterPebble, RZ_Silence, RZ_Detour, RZ_RingFinger, RZ_RemendisStyle;
        public static HediffDef RZ_EyeAbsorbing, RZ_ConfrontingSins, RZ_EyeMarked, RZ_Silenced, RZ_Detoured, RZ_EmotionsAmplified, RZ_Illusion;
        public static HediffDef RZ_SilverBlessing, RZ_PreacherSeal, RZ_CurseDoll, RZ_BelovedChild, RZ_UnderCommand, RZ_MuskrimSleep, RZ_RemendisFlight;
        public static ThoughtDef RZ_Bewitched;
        public static TraitDef RZ_DP_Insensitivity, RZ_T_Strategist, RZ_T_KeenHearing, RZ_T_Poisoner, RZ_T_MiasmaResistant;
        public static ThingDef RZ_SteelGloves, RZ_LionKnightMace, RZ_PruningShears, RZ_MuskrimPowder;
        public static IncidentDef RZ_SixTonguesDefectors;
        static RZ_SideDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SideDefOf));
    }

    public static class SideStories
    {
        public static bool On => RZMod.Settings.sideStories;
        public static readonly Color Gold = new Color(1f, 0.82f, 0.35f);
        public static readonly Color Glass = new Color(0.8f, 0.92f, 1f);
        public static readonly Color Sulfur = new Color(1f, 0.9f, 0.3f);

        public static bool Has(Pawn p, TraitDef t) => t != null && p?.story?.traits?.HasTrait(t) == true;

        /// <summary>Tiga's Divine Protection, or a Gustekan preacher's seal: nothing from outside gets into their head.</summary>
        public static bool Warded(Pawn p) =>
            p?.health?.hediffSet != null && (Has(p, RZ_SideDefOf.RZ_DP_Insensitivity) || p.health.hediffSet.HasHediff(RZ_SideDefOf.RZ_PreacherSeal));

        /// <summary>The chance an art that reaches into someone's mind takes hold.</summary>
        public static float TakeChance(Pawn t)
        {
            if (Warded(t)) return 0f;
            if (!t.RaceProps.Humanlike) return 0.85f;
            return Mathf.Clamp(t.GetStatValue(StatDefOf.PsychicSensitivity) * 0.85f, 0.15f, 0.95f);
        }

        public static void Resisted(Pawn t) { if (t.Spawned) MoteMaker.ThrowText(t.DrawPos, t.Map, "RZ_Resisted".Translate(), Color.white, 1.6f); }

        public static Need_Mana Mana(Pawn p) => p?.needs?.TryGetNeed<Need_Mana>();

        public static void Refresh(Pawn p, HediffDef d, int ticks, float severity = -1f)
        {
            if (d == null || p?.health == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(d);
            if (h == null) { h = HediffMaker.MakeHediff(d, p); if (severity > 0f) h.Severity = severity; p.health.AddHediff(h); }
            else if (severity > 0f) h.Severity = Mathf.Max(h.Severity, severity);
            HediffComp_Disappears dis = h.TryGetComp<HediffComp_Disappears>();
            if (dis != null) dis.ticksToDisappear = Mathf.Max(dis.ticksToDisappear, ticks);
        }

        /// <summary>Which eye an Evil Eye Tribe child is born with. The first three are the common ones; the rest are rarer.</summary>
        public static int RollEye()
        {
            if (!On) return Rand.Range(0, 3);
            if (Rand.Chance(0.55f)) return Rand.Range(0, 3);
            int e = Rand.Range(3, 10);
            if (e == 9 && Rand.Chance(0.6f)) e = Rand.Range(3, 9);   // Melinda's pair is the rarest of all
            return e;
        }

        public static AbilityDef[] Eyes => new[] { RZ_DemiDefOf.RZ_EvilEye_Binding, RZ_DemiDefOf.RZ_EvilEye_Insight, RZ_DemiDefOf.RZ_EvilEye_Withering,
            RZ_SideDefOf.RZ_EvilEye_Bewitch, RZ_SideDefOf.RZ_EvilEye_Absorb, RZ_SideDefOf.RZ_EvilEye_Pride, RZ_SideDefOf.RZ_EvilEye_Vainglory,
            RZ_SideDefOf.RZ_EvilEye_Avarice, RZ_SideDefOf.RZ_EvilEye_Mark };

        /// <summary>Does someone born with this eye (9 = Melinda's pair) get the eye at index i?</summary>
        public static bool EyeGives(int eye, int i) => eye == i || eye == 9 && (i == 5 || i == 6);

        // ───── Hooks ─────

        public static void PreHit(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (!On || dinfo.Def == null) return;
            HediffSet s = victim.health.hediffSet;
            if (dinfo.Def.HasModExtension<MagicDamage>())
            {
                // Black Dog's eye drinks the spell whole, and keeps the mana.
                if (RZ_SideDefOf.RZ_EyeAbsorbing != null && s.HasHediff(RZ_SideDefOf.RZ_EyeAbsorbing))
                {
                    absorbed = true;
                    Need_Mana m = Mana(victim);
                    if (m != null) m.CurLevel = Mathf.Min(m.MaxLevel, m.CurLevel + dinfo.Amount * 0.01f);
                    if (victim.Spawned)
                    {
                        MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_EyeDrank".Translate(), Demihumans.EyeViolet, 1.8f);
                        if (FxManager.On) FxManager.Add(victim.Map, new FxSigil { at = FxAnchor.Of(victim), radius = 0.7f, col = Demihumans.EyeViolet, life = 0.6f });
                    }
                    return;
                }
                if (RZ_SideDefOf.RZ_SilverBlessing != null && s.HasHediff(RZ_SideDefOf.RZ_SilverBlessing)) dinfo.SetAmount(dinfo.Amount * 0.6f);
                else if (RZ_SideDefOf.RZ_PreacherSeal != null && s.HasHediff(RZ_SideDefOf.RZ_PreacherSeal)) dinfo.SetAmount(dinfo.Amount * 0.5f);
            }
            if (!(dinfo.Instigator is Pawn by)) return;
            if (s.GetFirstHediff<Hediff_EyeMark>() is Hediff_EyeMark mark && mark.by != null && by.Faction != null && by.Faction == mark.by.Faction)
                dinfo.SetAmount(dinfo.Amount * 1.15f);
            if (dinfo.Def.isRanged || !dinfo.Def.harmsHealth) return;
            // Carol's style: a sword-wielder in the air turns blades aside.
            if (RZ_SideDefOf.RZ_RemendisFlight != null && s.HasHediff(RZ_SideDefOf.RZ_RemendisFlight) && victim.equipment?.Primary?.def.IsMeleeWeapon == true && Rand.Chance(0.25f))
            {
                absorbed = true;
                if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Deflected".Translate(), Color.white, 1.4f);
                return;
            }
            if ((Has(by, RZ_SideDefOf.RZ_T_Poisoner) || Has(by, RZ_Persona2DefOf.RZ_P_PoisonPrincess)) && victim.RaceProps.IsFlesh && !Warded(victim))
                HealthUtility.AdjustSeverity(victim, HediffDefOf.ToxicBuildup, 0.04f);
            // A preacher's steel gloves harden when mana runs through them.
            if (dinfo.Weapon == RZ_SideDefOf.RZ_SteelGloves && Mana(by) is Need_Mana nm && nm.CurLevel >= 0.03f)
            {
                nm.CurLevel -= 0.03f;
                dinfo.SetAmount(dinfo.Amount * 1.4f);
            }
        }

        /// <summary>Every few seconds, for every humanlike on the map.</summary>
        public static void Track(Pawn p)
        {
            if (!On || !p.Spawned || p.Downed) return;
            // Goz hears what the wind is carrying: nobody hides near him.
            if (Has(p, RZ_SideDefOf.RZ_T_KeenHearing)) Crusch.Unveil(p, 12.9f);
            // Valga, Berstetz, Lamia: give them an army and it fights better.
            if (Has(p, RZ_SideDefOf.RZ_T_Strategist) && (p.Drafted || p.mindState?.enemyTarget != null || p.Faction != Faction.OfPlayer && p.GetLord() != null))
            {
                IReadOnlyList<Pawn> all = p.Map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn o = all[i];
                    if (o == p || o.Faction != p.Faction || !o.RaceProps.Humanlike || o.Downed || !o.Position.InHorDistOf(p.Position, 11.9f)) continue;
                    if (o.Faction == Faction.OfPlayer && !o.Drafted) continue;
                    Refresh(o, RZ_SideDefOf.RZ_UnderCommand, 400);
                }
            }
        }

        /// <summary>Every ten seconds, for every humanlike on the map.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            AbilityDef boom = RZ_SideDefOf.RZ_RyuzuSelfDestruct;
            if (boom == null) return;
            bool want = On && Echidna.IsRyuzu(p);
            bool has = p.abilities.GetAbility(boom, true) != null;
            if (want && !has) p.abilities.GainAbility(boom);
            else if (!want && has) p.abilities.RemoveAbility(boom);
        }

        /// <summary>Who a nation's people are: the Gustekan Church's knights and preachers, the Empire's shears and maces.</summary>
        public static void NationFlavor(Pawn p, Nation n, string role, bool fighter)
        {
            if (!On || !fighter || p?.health == null) return;
            if (n == Nation.Gusteko)
            {
                if ((role == "elite" || role == "noble") && Rand.Chance(0.45f)) MakeTempleKnight(p);
                else if (Rand.Chance(0.12f)) MakePreacher(p);
            }
            else if (n == Nation.Lugunica) Lugunica.NationFlavor(p, role, fighter);
            else if (n == Nation.Vollachia && role == "elite" && p.equipment != null)
            {
                DivineGenerals.Maybe(p, role);
                if (Rand.Chance(0.08f)) Equip(p, RZ_SideDefOf.RZ_LionKnightMace);
                else if (Rand.Chance(0.15f)) Equip(p, RZ_SideDefOf.RZ_PruningShears);
            }
        }

        public static void MakeTempleKnight(Pawn p)
        {
            if (!p.health.hediffSet.HasHediff(RZ_SideDefOf.RZ_SilverBlessing)) p.health.AddHediff(RZ_SideDefOf.RZ_SilverBlessing);
            Skill(p, SkillDefOf.Melee, 3);
            // The Church's executioners are hard to keep dead: a blessing that refuses one death, sometimes two.
            if (RZMod.Settings.gusteko && RZ_ThroneDefOf.RZ_TempleBlessing != null && !p.health.hediffSet.HasHediff(RZ_ThroneDefOf.RZ_TempleBlessing))
            {
                var h = (Hediff_HunterLives)HediffMaker.MakeHediff(RZ_ThroneDefOf.RZ_TempleBlessing, p);
                h.lives = Rand.Chance(0.3f) ? 2 : 1;
                p.health.AddHediff(h);
            }
        }

        public static void MakePreacher(Pawn p)
        {
            if (!p.health.hediffSet.HasHediff(RZ_SideDefOf.RZ_PreacherSeal)) p.health.AddHediff(RZ_SideDefOf.RZ_PreacherSeal);
            Equip(p, RZ_SideDefOf.RZ_SteelGloves);
            Skill(p, SkillDefOf.Melee, 2);
        }

        public static void Equip(Pawn p, ThingDef d)
        {
            if (d == null || p.equipment == null) return;
            p.equipment.DestroyAllEquipment();
            p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(d, GenStuff.DefaultStuffFor(d)));
        }

        public static void Skill(Pawn p, SkillDef s, int add, int min = 0)
        {
            SkillRecord r = p.skills?.GetSkill(s);
            if (r == null || r.TotallyDisabled) return;
            r.Level = Mathf.Clamp(Mathf.Max(r.Level + add, min), 0, 20);
        }

        public static void Trait(Pawn p, TraitDef t)
        {
            if (t != null && p.story?.traits != null && !p.story.traits.HasTrait(t)) p.story.traits.GainTrait(new Trait(t));
        }

        public static void Hair(Pawn p, Color c) { if (p.story != null) p.story.HairColor = c; }

        /// <summary>A short berserk or panic that ends on its own: Vainglory's counterfeit world, Bellaris's chemicals.</summary>
        public static void Snap(Pawn t, MentalStateDef state, int ticks)
        {
            if (t.InMentalState || t.Downed) return;
            if (!t.mindState.mentalStateHandler.TryStartMentalState(state, null, true)) return;
            Refresh(t, RZ_SideDefOf.RZ_Illusion, ticks);
        }

        public static IEnumerable<Pawn> Around(Map map, IntVec3 at, float r) =>
            GenRadial.RadialDistinctThingsAround(at, map, r, true).OfType<Pawn>().Where(o => !o.Dead).ToList();

        public static Pawn Generate(PawnKindDef kind, Faction f, Gender g, float age, bool violent = true)
        {
            if (!ModsConfig.BiotechActive) age = Mathf.Max(age, 18f);
            return PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, fixedGender: g,
                fixedBiologicalAge: age, mustBeCapableOfViolence: violent, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
        }

        /// <summary>Give someone a particular evil eye (Biotech's genes where they exist, the ability alone otherwise).</summary>
        public static void GiveEye(Pawn p, int eye)
        {
            if (p.genes != null && ModsConfig.BiotechActive && RZ_DemiDefOf.RZ_EvilEye != null)
            {
                if (!p.genes.HasActiveGene(RZ_DemiDefOf.RZ_EvilEye)) p.genes.AddGene(RZ_DemiDefOf.RZ_EvilEye, true);
                if (p.genes.GetGene(RZ_DemiDefOf.RZ_EvilEye) is Gene_EvilEye g) g.eye = eye;
                Demihumans.Sync(p);
            }
            else if (p.abilities != null)
            {
                AbilityDef[] eyes = Eyes;
                for (int i = 0; i < eyes.Length; i++) if (eyes[i] != null && EyeGives(eye, i)) p.abilities.GainAbility(eyes[i]);
            }
        }
    }

    // ───────────────────────── Arts ─────────────────────────

    public enum SideArt { Bewitch, Absorb, Pride, Vainglory, Avarice, Mark, RyuzuBlast, Howl, Shatter, Silence, Detour, RingFinger, Remendis }

    public class CompProperties_SideArt : CompProperties_AbilityEffect
    {
        public SideArt art;
        public CompProperties_SideArt() => compClass = typeof(CompAbilityEffect_SideArt);
    }

    public class CompAbilityEffect_SideArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_SideArt Props => (CompProperties_SideArt)props;
        public bool AISkip => Props.art == SideArt.RyuzuBlast;

        private bool TargetsPawn => Props.art == SideArt.Bewitch || Props.art == SideArt.Pride || Props.art == SideArt.Vainglory || Props.art == SideArt.Avarice || Props.art == SideArt.Mark;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (TargetsPawn && (target.Pawn == null || target.Pawn == parent.pawn || target.Pawn.Dead)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Pawn t = target.Pawn;
            Color eye = Demihumans.EyeViolet;
            switch (Props.art)
            {
                case SideArt.Bewitch:
                {
                    // Melty: a touch, a request, and someone who likes her can't say no.
                    Personalities2.UsedEye(c);
                    if (SideStories.Warded(t)) { SideStories.Resisted(t); break; }
                    if (t.IsPrisonerOfColony && t.guest != null)
                    {
                        t.guest.resistance = Mathf.Max(0f, t.guest.resistance - 12f);
                        MoteMaker.ThrowText(t.DrawPos, map, "RZ_BewitchPrisoner".Translate(), eye, 2f);
                    }
                    else if (t.HostileTo(c))
                    {
                        if (t.RaceProps.Humanlike && Rand.Chance(SideStories.TakeChance(t)))
                        {
                            SideStories.Snap(t, MentalStateDefOf.PanicFlee, 2500);
                            MoteMaker.ThrowText(t.DrawPos, map, "RZ_BewitchGo".Translate(), eye, 2f);
                        }
                        else SideStories.Resisted(t);
                    }
                    else if (t.RaceProps.Humanlike)
                    {
                        if (t.InMentalState && t.MentalStateDef != MentalStateDefOf.SocialFighting) t.MentalState.RecoverFromState();
                        if (RZ_SideDefOf.RZ_Bewitched != null) t.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SideDefOf.RZ_Bewitched, c);
                        MoteMaker.ThrowText(t.DrawPos, map, "RZ_BewitchFriend".Translate(), eye, 2f);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = FxAnchor.Of(t), radius = 0.8f, col = new Color(1f, 0.75f, 0.9f), life = 1f });
                    break;
                }
                case SideArt.Absorb:
                    SideStories.Refresh(c, RZ_SideDefOf.RZ_EyeAbsorbing, 600);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = eye, radius = 1.6f, count = 2 });
                    break;
                case SideArt.Pride:
                {
                    // Melinda's right eye: an iniquitous soul has to face what it did. Someone who never killed barely notices.
                    if (Lugunica.Expose(t, c)) break;
                    if (!Rand.Chance(SideStories.TakeChance(t))) { SideStories.Resisted(t); break; }
                    float kills = t.records?.GetValue(RecordDefOf.KillsHumanlikes) ?? 0f;
                    float sev = Mathf.Clamp(0.15f + kills * 0.05f, 0.15f, 1f);
                    SideStories.Refresh(t, RZ_SideDefOf.RZ_ConfrontingSins, 1800, sev);
                    t.stances?.stunner?.StunFor(Mathf.RoundToInt(Mathf.Lerp(30f, 480f, sev)), c, false, false, false);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_FacingSins".Translate(), new Color(0.85f, 0.25f, 0.3f), 2.2f);
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = t.DrawPos, radius = 1f, col = new Color(0.45f, 0.08f, 0.12f, 0.55f), puffs = 8 });
                    break;
                }
                case SideArt.Vainglory:
                {
                    // Melinda's left eye: a counterfeit world, and they fight whatever they see in it.
                    if (!t.RaceProps.Humanlike || !Rand.Chance(SideStories.TakeChance(t))) { SideStories.Resisted(t); break; }
                    SideStories.Snap(t, MentalStateDefOf.Berserk, 900);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_Counterfeit".Translate(), new Color(1f, 0.85f, 0.45f), 2.2f);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = t.DrawPos, col = new Color(1f, 0.85f, 0.45f), radius = 1.4f, count = 3 });
                    break;
                }
                case SideArt.Avarice:
                {
                    // Salum's eyes take mana from whatever has it: a mage's Gate, or a body's own Od.
                    Need_Mana from = SideStories.Mana(t), to = SideStories.Mana(c);
                    float took = 0.15f;
                    if (from != null) { took = Mathf.Min(0.4f, from.CurLevel); from.CurLevel -= took; }
                    else
                    {
                        if (t.needs?.rest != null) t.needs.rest.CurLevel = Mathf.Max(0f, t.needs.rest.CurLevel - 0.2f);
                        t.stances?.stunner?.StunFor(90, c, false, false, false);
                    }
                    if (to != null) to.CurLevel = Mathf.Min(to.MaxLevel, to.CurLevel + took);
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = FxAnchor.Of(t), to = FxAnchor.Of(c), col = new Color(0.4f, 0.85f, 0.65f), width = 0.1f, life = 0.6f });
                    break;
                }
                case SideArt.Mark:
                {
                    // Palladio's eye: a sharp pain in the chest, and an eye-shaped brand that tells him where they are.
                    Lugunica.Expose(t, c);
                    if (SideStories.Warded(t)) { SideStories.Resisted(t); break; }
                    Hediff old = t.health.hediffSet.GetFirstHediffOfDef(RZ_SideDefOf.RZ_EyeMarked);
                    if (old != null) t.health.RemoveHediff(old);
                    var m = (Hediff_EyeMark)HediffMaker.MakeHediff(RZ_SideDefOf.RZ_EyeMarked, t);
                    m.by = c;
                    t.health.AddHediff(m);
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = FxAnchor.Of(t), radius = 0.7f, col = new Color(0.35f, 0.9f, 0.4f), life = 1.4f });
                    break;
                }
                case SideArt.RyuzuBlast:
                {
                    // Ordered to, a copy can blow herself up like a magic bomb.
                    IntVec3 at = c.Position;
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(1f, 0.7f, 0.85f), radius = 3.5f, sparks = 40, smoke = new Color(0.6f, 0.45f, 0.55f, 0.6f) });
                    FxManager.Shake(3f);
                    if (!c.Dead) c.Kill(null);
                    GenExplosion.DoExplosion(at, map, 3.9f, DamageDefOf.Bomb, null, 38);
                    break;
                }
                case SideArt.Howl:
                {
                    // Goz strikes the shaft into the mace's head; the sound only hurts what it was tuned to.
                    float mult = c.GetStatValue(StatDefOf.MeleeDamageFactor);
                    foreach (Pawn o in SideStories.Around(map, c.Position, 9.9f))
                    {
                        if (o == c || !o.HostileTo(c) || o.Downed) continue;
                        o.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 15f * mult, 0.35f, -1f, c));
                        if (!o.Dead) o.stances?.stunner?.StunFor(90, c, true, true, false);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = SideStories.Gold, radius = 9.9f, count = 4 });
                    FxManager.Shake(1.5f);
                    break;
                }
                case SideArt.Shatter:
                {
                    // Clarissa breaks a pebble and the ground breaks with it, as if it had all turned to glass.
                    IntVec3 at = target.Cell;
                    foreach (Thing th in GenRadial.RadialDistinctThingsAround(at, map, 4.9f, true).ToList())
                    {
                        if (th.Destroyed) continue;
                        if (th is Building b && b.def.useHitPoints) b.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 140f, 1f, -1f, c));
                        else if (th is Pawn o && !o.Dead && o != c && o.Faction != c.Faction)
                        {
                            o.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 12f, 0.2f, -1f, c));
                            if (!o.Dead) o.stances?.stunner?.StunFor(60, c, true, true, false);
                        }
                    }
                    if (FxManager.On)
                    {
                        FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = SideStories.Glass, radius = 4.9f, sparks = 50, smoke = new Color(0.75f, 0.8f, 0.85f, 0.4f) });
                        FxManager.Add(map, new FxWaves { at = at.ToVector3Shifted(), col = SideStories.Glass, radius = 4.9f, count = 2 });
                    }
                    FxManager.Shake(2.5f);
                    break;
                }
                case SideArt.Silence:
                {
                    // Reborn: within his sight, no sound gets out. No incantation, no call for help.
                    foreach (Pawn o in SideStories.Around(map, c.Position, 19.9f))
                        if (o != c && o.HostileTo(c) && !SideStories.Warded(o) && GenSight.LineOfSight(c.Position, o.Position, map))
                            SideStories.Refresh(o, RZ_SideDefOf.RZ_Silenced, 900);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.4f, 0.8f, 0.9f), radius = 19.9f, count = 1 });
                    break;
                }
                case SideArt.Detour:
                {
                    // Tornel: wherever they mean to go, they never quite get there.
                    foreach (Pawn o in SideStories.Around(map, c.Position, 14.9f))
                        if (o != c && o.HostileTo(c) && !SideStories.Warded(o)) SideStories.Refresh(o, RZ_SideDefOf.RZ_Detoured, 1200);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.45f, 0.6f, 1f), radius = 14.9f, count = 2 });
                    break;
                }
                case SideArt.RingFinger:
                {
                    // Bellaris: the smell of sulfur, fireworks, and then everyone's feelings with the limiter taken off.
                    IntVec3 at = target.Cell;
                    GenExplosion.DoExplosion(at, map, 2.9f, DamageDefOf.Bomb, c, 16);
                    foreach (Pawn o in SideStories.Around(map, at, 6.9f))
                    {
                        if (o == c || !o.RaceProps.Humanlike || o.Faction == c.Faction || o.Downed || SideStories.Warded(o)) continue;
                        if (Rand.Chance(0.2f * SideStories.TakeChance(o))) SideStories.Snap(o, MentalStateDefOf.Berserk, 900);
                        else SideStories.Refresh(o, RZ_SideDefOf.RZ_EmotionsAmplified, 2500);
                    }
                    if (FxManager.On)
                    {
                        Color[] cols = { new Color(1f, 0.35f, 0.45f), SideStories.Sulfur, new Color(0.45f, 0.8f, 1f), new Color(0.7f, 0.45f, 1f) };
                        for (int k = 0; k < 4; k++)
                            FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted() + FxMath.Dir(k * 90f + 45f) * 1.2f, col = cols[k], radius = 1.4f, sparks = 16 });
                    }
                    break;
                }
                case SideArt.Remendis:
                    SideStories.Refresh(c, RZ_SideDefOf.RZ_RemendisFlight, 1500);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.75f, 0.9f, 1f), radius = 1.8f, count = 2 });
                    break;
            }
        }
    }

    // ───────────────────────── Hediffs ─────────────────────────

    /// <summary>Whoever marked them, so their side hits a little harder.</summary>
    public class Hediff_EyeMark : HediffWithComps
    {
        public Pawn by;
        public override string LabelInBrackets => by?.LabelShort;
        public override void ExposeData() { base.ExposeData(); Scribe_References.Look(ref by, "by"); }
    }

    /// <summary>Ends whatever berserk or panic it was holding up, when it runs out.</summary>
    public class Hediff_Illusion : HediffWithComps
    {
        public override bool Visible => false;
        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.InMentalState && (pawn.MentalStateDef == MentalStateDefOf.Berserk || pawn.MentalStateDef == MentalStateDefOf.PanicFlee))
                pawn.MentalState.RecoverFromState();
        }
    }

    /// <summary>Tornel's Detour: they set off somewhere and their feet take them somewhere else.</summary>
    public class Hediff_Detoured : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(90, delta) || pawn.Downed || pawn.pather == null || !pawn.pather.Moving || !Rand.Chance(0.55f)) return;
            IntVec3 to = CellFinder.RandomClosewalkCellNear(pawn.Position, pawn.Map, 6);
            if (!to.IsValid || to == pawn.Position) return;
            pawn.jobs.StartJob(JobMaker.MakeJob(JobDefOf.GotoWander, to), JobCondition.InterruptForced, null, false, true);
        }
    }

    // ───────────────────────── Muskrim ─────────────────────────

    /// <summary>Muskrim pollen: everyone breathing it falls asleep, except anyone the Church taught to shrug off drugs.</summary>
    public class DamageWorker_Muskrim : DamageWorker
    {
        public override DamageResult Apply(DamageInfo dinfo, Thing victim)
        {
            var res = new DamageResult();
            if (victim is Pawn p && !p.Dead && p.RaceProps.IsFlesh && !SideStories.Warded(p) && RZ_SideDefOf.RZ_MuskrimSleep != null
                && p.GetStatValue(StatDefOf.ToxicResistance) < 0.8f)
                SideStories.Refresh(p, RZ_SideDefOf.RZ_MuskrimSleep, 2500);
            return res;
        }
    }

    // ───────────────────────── Silence ─────────────────────────

    /// <summary>Under Reborn's silence, no incantation gets out: spells can't be cast. Authorities and arts don't need a voice.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.GizmoDisabled))]
    public static class Patch_SilencedSpells
    {
        public static void Postfix(Ability __instance, ref bool __result, ref string reason)
        {
            if (__result || RZ_SideDefOf.RZ_Silenced == null) return;
            Pawn p = __instance?.pawn;
            if (p?.health?.hediffSet == null || !p.health.hediffSet.HasHediff(RZ_SideDefOf.RZ_Silenced)) return;
            if (!__instance.def.HasModExtension<SpellInfo>()) return;
            __result = true;
            reason = "RZ_SilencedReason".Translate();
        }
    }

    // ───────────────────────── The Beloved Children ─────────────────────────

    public class IncidentWorker_BelovedChildren : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => SideStories.On && parms.target is Map && Faction(parms) != null;

        private static Faction Faction(IncidentParms parms)
        {
            Faction cult = WitchCultDefs.Get();
            if (cult != null && cult.HostileTo(RimWorld.Faction.OfPlayer)) return cult;
            return Find.FactionManager.AllFactionsVisible.Where(x => x.HostileTo(RimWorld.Faction.OfPlayer) && x.def.humanlikeFaction && !x.def.hidden).RandomElementWithFallback();
        }

        private static readonly string[] Children = { "Clarissa", "Reborn", "Tornel", "Bellaris", "Arbalest", "Tiga", "Sithonia" };

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Faction(parms);
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile, false, null)) return false;
            int n = Mathf.Clamp(2 + Mathf.RoundToInt(parms.points / 700f), 3, Children.Length);
            var who = new List<string> { "Dandon" };
            who.AddRange(Children.Where(k => k != "Sithonia" || Rand.Chance(0.35f)).InRandomOrder().Take(n));
            var came = new List<Pawn>();
            foreach (string k in who)
            {
                Pawn p = MakeChild(k, f);
                if (p == null) continue;
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 5), map);
                came.Add(p);
            }
            if (came.Count == 0) return false;
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, true, false, false, false, false), map, came);
            Find.LetterStack.ReceiveLetter("RZ_BelovedChildrenLabel".Translate(), "RZ_BelovedChildren".Translate(string.Join("\n", came.Select(p => "  - " + p.LabelShortCap + ": " + ("RZ_Child_" + p.LabelShort).Translate()))),
                LetterDefOf.ThreatBig, new LookTargets(came));
            // Two of Mama's children ran the last time she panicked. Maybe they'll come looking for whoever just beat her others.
            if (RZ_SideDefOf.RZ_SixTonguesDefectors != null && Rand.Chance(0.5f))
            {
                IncidentParms dp = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, map);
                Find.Storyteller.incidentQueue.Add(RZ_SideDefOf.RZ_SixTonguesDefectors, Find.TickManager.TicksGame + Rand.Range(3, 7) * GenDate.TicksPerDay, dp, GenDate.TicksPerDay * 2);
            }
            return true;
        }

        public static Pawn MakeChild(string k, Faction f)
        {
            PawnKindDef elite = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Elite") ?? PawnKindDefOf.Pirate;
            Pawn p;
            try
            {
                switch (k)
                {
                    case "Dandon":
                        p = SideStories.Generate(elite, f, Gender.Male, 38f);
                        SideStories.Trait(p, RZ_SideDefOf.RZ_T_Strategist);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_MamasChild);
                        SideStories.Skill(p, SkillDefOf.Melee, 0, 12);
                        SideStories.Hair(p, new Color(0.2f, 0.17f, 0.14f));
                        break;
                    case "Clarissa":
                        p = SideStories.Generate(elite, f, Gender.Female, 27f);
                        SideStories.Hair(p, new Color(0.12f, 0.3f, 0.2f));
                        p.abilities?.GainAbility(RZ_SideDefOf.RZ_ShatterPebble);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_MamasChild);
                        break;
                    case "Reborn":
                        p = SideStories.Generate(elite, f, Gender.Male, 17f);
                        SideStories.Hair(p, new Color(0.3f, 0.85f, 0.9f));
                        SideStories.Skill(p, SkillDefOf.Melee, 0, 16);
                        SideStories.Equip(p, RZ_SideDefOf.RZ_PruningShears);
                        p.abilities?.GainAbility(RZ_SideDefOf.RZ_Silence);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_HatesNoise);
                        break;
                    case "Tornel":
                        p = SideStories.Generate(elite, f, Gender.Male, 14f);
                        SideStories.Hair(p, new Color(0.5f, 0.3f, 0.15f));
                        p.abilities?.GainAbility(RZ_SideDefOf.RZ_Detour);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_Apologetic);
                        break;
                    case "Bellaris":
                        p = SideStories.Generate(elite, f, Gender.Female, 30f);
                        SideStories.Hair(p, new Color(0.2f, 0.1f, 0.25f));
                        p.abilities?.GainAbility(RZ_SideDefOf.RZ_RingFinger);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_LoveEverywhere);
                        break;
                    case "Arbalest":
                        p = SideStories.Generate(elite, f, Gender.Male, 64f);
                        SideStories.Hair(p, new Color(0.62f, 0.62f, 0.6f));
                        SideStories.Skill(p, SkillDefOf.Melee, 0, 11);
                        SideStories.Skill(p, SkillDefOf.Crafting, 0, 17);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_RespectYourElders);
                        SideStories.Equip(p, DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Club"));
                        break;
                    case "Tiga":
                        p = SideStories.Generate(elite, f, Gender.Male, 24f);
                        SideStories.Hair(p, new Color(0.45f, 0.95f, 0.4f));
                        SideStories.Skill(p, SkillDefOf.Melee, 0, 15);
                        SideStories.Equip(p, RZ_PookaDefOf.RZ_Shamshir);
                        SideStories.Trait(p, RZ_SideDefOf.RZ_DP_Insensitivity);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_Searching);
                        break;
                    default: // Sithonia
                        p = SideStories.Generate(elite, f, Gender.Female, 20f);
                        SideStories.Hair(p, new Color(0.7f, 0.05f, 0.08f));
                        p.health.AddHediff(RZ_SideDefOf.RZ_CurseDoll);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_LostSister);
                        break;
                }
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Could not make " + k + ": " + e.Message); return null; }
            p.Name = new NameSingle(k);
            p.health.AddHediff(RZ_SideDefOf.RZ_BelovedChild);
            return p;
        }
    }

    /// <summary>White Sheep and Black Dog: two of Mama's children who ran, now working for the Six Tongues, ask to join.</summary>
    public class IncidentWorker_SixTonguesDefectors : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => SideStories.On && parms.target is Map;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return false;
            var node = new DiaNode("RZ_DefectorsText".Translate());
            node.options.Add(new DiaOption("RZ_DefectorsAccept".Translate()) { action = () => Arrive(map, entry), resolveTree = true });
            node.options.Add(new DiaOption("RZ_DefectorsRefuse".Translate()) { resolveTree = true });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_DefectorsLabel".Translate()));
            return true;
        }

        public static void Arrive(Map map, IntVec3 entry)
        {
            var came = new List<Pawn>();
            Pawn sheep = SideStories.Generate(PawnKindDefOf.Colonist, Faction.OfPlayer, Gender.Female, 19f, false);
            sheep.Name = new NameTriple("Melty", "White Sheep", "Pristis");
            SideStories.Hair(sheep, new Color(0.25f, 0.22f, 0.55f));
            SideStories.GiveEye(sheep, 3);
            SideStories.Trait(sheep, RZ_Persona2DefOf.RZ_P_Timid);
            came.Add(sheep);
            Pawn dog = SideStories.Generate(PawnKindDefOf.Colonist, Faction.OfPlayer, Gender.Male, 22f);
            dog.Name = new NameSingle("Black Dog");
            SideStories.Hair(dog, new Color(0.6f, 0.45f, 0.2f));
            SideStories.Skill(dog, SkillDefOf.Melee, 0, 11);
            SideStories.GiveEye(dog, 4);
            SideStories.Trait(dog, RZ_Persona2DefOf.RZ_P_SneeringClown);
            came.Add(dog);
            ThingDef cloak = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_ConcealmentCloak");
            HediffDef mark = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_CurseMark");
            foreach (Pawn p in came)
            {
                if (cloak != null && p.apparel != null) try { p.apparel.Wear((Apparel)ThingMaker.MakeThing(cloak, GenStuff.DefaultStuffFor(cloak)), false); } catch { }
                if (mark != null) p.health.AddHediff(mark);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 4), map);
            }
            Find.LetterStack.ReceiveLetter("RZ_DefectorsArriveLabel".Translate(), "RZ_DefectorsArrive".Translate(), LetterDefOf.PositiveEvent, new LookTargets(came));
        }
    }

    // ───────────────────────── Gusteko ─────────────────────────

    /// <summary>A preacher comes with a letter from the Church: someone in the colony is a Witch.</summary>
    public class IncidentWorker_WitchHunt : IncidentWorker
    {
        private static Faction Church() => NationDefs.Get(Nation.Gusteko);

        public static IEnumerable<Pawn> Accusable(Map map) =>
            map.mapPawns.FreeColonistsSpawned.Where(p => p.RaceProps.Humanlike && !RBDComponent.IsHolder(p)
                && (Gusteko.Heretic(p) || WitchFactorUtility.FactorsOf(p).Any() || Has(p)));

        private static bool Has(Pawn p) => p.health.hediffSet.HasHediff(RZ_EchidnaDefOf.RZ_RyuzuCopy) || p.health.hediffSet.hediffs.Any(h => h.def.defName == "RZ_MiasmaUnleashed");

        protected override bool CanFireNowSub(IncidentParms parms) =>
            SideStories.On && RZMod.Settings.nations && parms.target is Map map && Church() is Faction g && !g.HostileTo(Faction.OfPlayer) && Accusable(map).Any();

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction g = Church();
            Pawn accused = Accusable(map).RandomElementWithFallback();
            if (g == null || accused == null) return false;
            Pawn advocate = map.mapPawns.FreeColonistsSpawned.Where(p => p != accused && p.skills?.GetSkill(SkillDefOf.Social) is SkillRecord s && !s.TotallyDisabled)
                .OrderByDescending(p => p.skills.GetSkill(SkillDefOf.Social).Level).FirstOrDefault() ?? accused;
            bool reallyAWitch = WitchFactorUtility.FactorsOf(accused).Any();
            int social = advocate.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
            float chance = Mathf.Clamp(0.25f + social * 0.035f - (reallyAWitch ? 0.25f : 0f), 0.05f, 0.9f);

            var node = new DiaNode("RZ_WitchHuntText".Translate(accused.Named("PAWN"), g.Name));
            node.options.Add(new DiaOption("RZ_WitchHuntHand".Translate(accused.Named("PAWN")))
            {
                action = () =>
                {
                    g.TryAffectGoodwillWith(Faction.OfPlayer, 25, true, false);
                    if (accused.Spawned) accused.DeSpawn();
                    Find.WorldPawns.PassToWorld(accused);
                    if (!accused.Dead) accused.Kill(null);
                    Find.LetterStack.ReceiveLetter("RZ_WitchHuntBurnedLabel".Translate(), "RZ_WitchHuntBurned".Translate(accused.Named("PAWN")), LetterDefOf.Death);
                },
                resolveTree = true
            });
            node.options.Add(new DiaOption("RZ_WitchHuntTrial".Translate(advocate.Named("ADVOCATE"), chance.ToStringPercent()))
            {
                action = () =>
                {
                    if (Rand.Chance(chance))
                    {
                        g.TryAffectGoodwillWith(Faction.OfPlayer, 10, true, false);
                        advocate.skills?.Learn(SkillDefOf.Social, 2000f, true);
                        Find.LetterStack.ReceiveLetter("RZ_WitchHuntAcquittedLabel".Translate(), "RZ_WitchHuntAcquitted".Translate(accused.Named("PAWN"), advocate.Named("ADVOCATE")), LetterDefOf.PositiveEvent, accused);
                    }
                    else
                    {
                        g.TryAffectGoodwillWith(Faction.OfPlayer, -75, true, true);
                        Find.LetterStack.ReceiveLetter("RZ_WitchHuntConvictedLabel".Translate(), "RZ_WitchHuntConvicted".Translate(accused.Named("PAWN")), LetterDefOf.ThreatBig, accused);
                        Retaliate(map, g);
                    }
                },
                resolveTree = true
            });
            node.options.Add(new DiaOption("RZ_WitchHuntRefuse".Translate())
            {
                action = () => { g.TryAffectGoodwillWith(Faction.OfPlayer, -45, true, true); Retaliate(map, g); },
                resolveTree = true
            });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_WitchHuntLabel".Translate()));
            return true;
        }

        private static void Retaliate(Map map, Faction g)
        {
            if (!g.HostileTo(Faction.OfPlayer)) return;
            IncidentParms rp = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
            rp.faction = g;
            rp.forced = true;
            Find.Storyteller.incidentQueue.Add(IncidentDefOf.RaidEnemy, Find.TickManager.TicksGame + GenDate.TicksPerHour * 8, rp, GenDate.TicksPerDay);
        }
    }

    // ───────────────────────── The Omega Party ─────────────────────────

    public class IncidentWorker_OmegaParty : IncidentWorker
    {
        private static Faction Host() =>
            new[] { NationDefs.Get(Nation.Lugunica), NationDefs.Get(Nation.Kararagi) }.FirstOrDefault(f => f != null && !f.HostileTo(Faction.OfPlayer))
            ?? Find.FactionManager.AllFactionsVisible.Where(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction && !f.def.hidden && !f.temporary).RandomElementWithFallback();

        protected override bool CanFireNowSub(IncidentParms parms) => SideStories.On && parms.target is Map && Host() != null;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Host();
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return false;
            PawnKindDef kind = f.def.basicMemberKind ?? PawnKindDefOf.Villager;
            var party = new List<Pawn>();
            Pawn Make(string name, float age, bool violent)
            {
                Pawn p = SideStories.Generate(kind, f, Gender.Female, age, violent);
                p.Name = name == "Noelle" ? (Name)new NameTriple("Noelle", "Noelle", "Tuérico") : new NameSingle(name);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 3), map);
                party.Add(p);
                return p;
            }
            Pawn omega = Make("Omega", 13f, false);
            SideStories.Hair(omega, new Color(0.78f, 0.72f, 0.76f));   // pink going grey, on its way to white
            if (RZ_EchidnaDefOf.RZ_RyuzuCopy != null) omega.health.AddHediff(RZ_EchidnaDefOf.RZ_RyuzuCopy);
            SideStories.Skill(omega, SkillDefOf.Intellectual, 0, 20);
            SideStories.Trait(omega, RZ_Persona2DefOf.RZ_P_WanderingWitch);
            if (omega.genes != null && ModsConfig.BiotechActive && RZ_IceDefOf.RZ_HalfElf != null && !omega.genes.HasActiveGene(RZ_IceDefOf.RZ_HalfElf)) omega.genes.AddGene(RZ_IceDefOf.RZ_HalfElf, true);
            Pawn colette = Make("Colette", 13f, false);
            SideStories.Hair(colette, new Color(0.55f, 0.35f, 0.2f));
            SideStories.Trait(colette, RZ_SideDefOf.RZ_T_MiasmaResistant);
            SideStories.Trait(colette, RZ_Persona2DefOf.RZ_P_Accepting);
            ThingDef bracelet = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_BeastBracelet");
            if (bracelet != null && colette.apparel != null) try { colette.apparel.Wear((Apparel)ThingMaker.MakeThing(bracelet, GenStuff.DefaultStuffFor(bracelet)), false); } catch { }
            Pawn palmyra = Make("Palmyra", 15f, true);
            SideStories.Hair(palmyra, new Color(0.85f, 0.7f, 0.35f));
            SideStories.Trait(palmyra, RZ_SideDefOf.RZ_T_MiasmaResistant);
            SideStories.Trait(palmyra, RZ_Persona2DefOf.RZ_P_Protector);
            Pawn noelle = Make("Noelle", 21f, true);
            SideStories.Hair(noelle, new Color(0.9f, 0.9f, 0.92f));
            SideStories.MakePreacher(noelle);
            SideStories.Skill(noelle, SkillDefOf.Melee, 0, 14);
            SideStories.Trait(noelle, RZ_Persona2DefOf.RZ_P_Vengeful);

            if (!RCellFinder.TryFindRandomSpotJustOutsideColony(omega, out IntVec3 chill)) chill = map.Center;
            LordMaker.MakeNewLord(f, new LordJob_VisitColony(f, chill, GenDate.TicksPerDay), map, party);

            // A Witch passing through can't resist correcting people. Everyone with a Gate learns something; the best mind learns a lot.
            int taught = 0;
            foreach (Pawn c in map.mapPawns.FreeColonistsSpawned)
                if (ManaUtility.GateOf(c) != null) { Progression.ManaXp(c, 300f); taught++; }
            Pawn mind = map.mapPawns.FreeColonistsSpawned.Where(c => c.skills?.GetSkill(SkillDefOf.Intellectual) is SkillRecord s && !s.TotallyDisabled)
                .OrderByDescending(c => c.skills.GetSkill(SkillDefOf.Intellectual).Level).FirstOrDefault();
            mind?.skills?.Learn(SkillDefOf.Intellectual, 4000f, true);
            // And she's still clumsy: she was cold, so she lit something.
            bool fire = Rand.Chance(0.3f);
            if (fire)
            {
                IntVec3 c = CellFinder.RandomClosewalkCellNear(omega.Position, map, 4);
                if (c.InBounds(map)) FireUtility.TryStartFireIn(c, map, 0.4f, omega);
            }
            Find.LetterStack.ReceiveLetter("RZ_OmegaPartyLabel".Translate(), "RZ_OmegaParty".Translate(f.Name, taught, mind?.LabelShort ?? "-").ToString() + (fire ? "\n\n" + "RZ_OmegaPartyFire".Translate().ToString() : ""),
                LetterDefOf.PositiveEvent, new LookTargets(party));
            return true;
        }
    }
}
