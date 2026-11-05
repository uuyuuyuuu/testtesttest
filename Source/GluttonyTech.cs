using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // The Gluttony siblings, told apart. All three eat the same way, but what they do with it differs:
    //  - Lye (Gourmet): the picky one, the best of them hand to hand. Leaper is his own, and his Lunar Eclipse draws
    //    more out of a technique than his siblings' does.
    //  - Roy (Bizarre Eating): eats anyone. Eclipsing Binary: blended memories thrown at people, making them relive
    //    their worst agony.
    //  - Rui (Satiation), later Spica: lives in Solar Eclipse. She splits herself, attaches a split to someone
    //    (trapping their memories, taking them over now and then), takes over a fellow Gluttony bearer outright, and
    //    while wearing someone's face fires a blast that strips flesh. As Spica: Astral Eclipse eats the thread tying
    //    the undead to their revival, and she peels the ground up like a carpet and throws it.
    // And for every Eclipse: what was eaten now includes techniques. Lunar Eclipse lends a victim's arts (the traits
    // that carry them: shinobi ranks, Ice Brand Arts, curse arts, and the rest) and what their Gate knew, but only a
    // portion of the power; Solar Eclipse, wearing that one person, gets all of it. Never their Divine Protections,
    // spirit arts or Authorities. Named techniques from the wiki come out of the right kind of victim: Palm of the
    // Fist King, Serpent of the Twin Swords, Snow Vallum, Compactor, Saintess of a Thousand Visages, Blighted Love
    // Balladeer, Twilight Mage, Magic Manus Magister, Blood-Weeping Oni, Lord of Phantasmal Rainbows. And a soul too
    // big (a Sword Saint, Reid) risks swallowing the one who ate it.

    [DefOf]
    public static class RZ_GlutTechDefOf
    {
        public static HediffDef RZ_Feat_SnowVallum;
        public static HediffDef RZ_Feat_Saintess;
        public static HediffDef RZ_RelivedAgony;
        public static HediffDef RZ_RuiAttached;
        public static AbilityDef RZ_Feat_FistKing;
        public static AbilityDef RZ_Feat_Serpent;
        public static AbilityDef RZ_Feat_Compactor;
        public static AbilityDef RZ_Feat_Balladeer;
        public static AbilityDef RZ_Feat_TwilightMage;
        public static AbilityDef RZ_Feat_ManusMagister;
        public static AbilityDef RZ_Feat_BloodOni;
        public static AbilityDef RZ_Feat_Rainbows;
        static RZ_GlutTechDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_GlutTechDefOf));
    }

    public static class GlutTech
    {
        private static readonly HashSet<string> techTraits = new HashSet<string>
        {
            "RZ_Shinobi", "RZ_ShinobiMaster", "RZ_InfantilizationArt", "RZ_SoulMarriageArt", "RZ_IceBrandArts", "RZ_CurseArtist",
            "RZ_BlueLightning", "RZ_HeavenlySword", "RZ_ExplosionFormulas", "RZ_DreamArts", "RZ_OtherworldMagic",
        };

        /// <summary>A trait that carries a technique Gluttony can borrow (never a Divine Protection, spirit art or Authority).</summary>
        public static bool IsTechnique(TraitDef t) => t != null && !t.HasModExtension<DivineProtectionExt>() && techTraits.Contains(t.defName);

        public static Hediff_Eclipse EclipseOf(Pawn p) => p?.health?.hediffSet?.hediffs.OfType<Hediff_Eclipse>().FirstOrDefault();

        public static bool Variant(Pawn p, string v) => GluttonyUtility.GluttonyGene(p)?.def.defName == "RZ_WF_Gluttony_" + v;

        /// <summary>How much of a borrowed technique comes through: all of it in Solar Eclipse, a portion in Lunar (more for Lye).</summary>
        public static float Portion(Pawn p)
        {
            Hediff_Eclipse e = EclipseOf(p);
            if (e == null || e.solar) return 1f;
            return Variant(p, "Gourmet") ? 0.8f : 0.6f;
        }

        /// <summary>A spell borrowed in Lunar Eclipse lands with only a portion of its power.</summary>
        public static void ScaleSpell(ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn c) || dinfo.Def == null || !dinfo.Def.HasModExtension<MagicDamage>()) return;
            Hediff_Eclipse e = EclipseOf(c);
            if (e != null && !e.solar) dinfo.SetAmount(dinfo.Amount * Portion(c));
        }

        /// <summary>A soul too big to swallow: a Sword Saint, the Heavenly Sword, the Blue Lightning, the shinobi past every rank.</summary>
        public static bool BigSoul(Pawn v) => ReinhardArts.SwordSaint(v) || ReinhardArts.Heavenly(v) || Cecilus.Is(v) || Halibel.Is(v);

        /// <summary>Gene abilities added after a save was made: make sure a bearer has them.</summary>
        private static readonly string[] Signatures = { "RZ_EclipsingBinary", "RZ_AstralEclipse", "RZ_EarthThrow", "RZ_RuiSplit", "RZ_RuiAttach", "RZ_ErasingBlast" };

        public static void Sync(Pawn p)
        {
            // Any Witch Factor: abilities and bearer hediffs added to its gene after a save was made.
            if (p.abilities != null)
                foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p))
                {
                    if (f.def.abilities != null)
                        foreach (AbilityDef a in f.def.abilities)
                            if (p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
                    if (f.Ext?.bearerHediff != null && !p.health.hediffSet.HasHediff(f.Ext.bearerHediff)) p.health.AddHediff(f.Ext.bearerHediff);
                }
            Gene_WitchFactor g = GluttonyUtility.GluttonyGene(p);
            if (g?.def.abilities == null || p.abilities == null) return;
            foreach (AbilityDef a in g.def.abilities)
                if (p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
            // A signature art that belongs to a different sibling (an older save put Spica's arts on the Devourer).
            foreach (string n in Signatures)
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a != null && !g.def.abilities.Contains(a) && p.abilities.GetAbility(a, true) != null) p.abilities.RemoveAbility(a);
            }
        }

        /// <summary>What a victim's Gate knew: its elements and how far each was practised.</summary>
        public static void CaptureGate(Pawn v, StoredMemory m)
        {
            Hediff_Gate g = ManaUtility.GateOf(v);
            if (g == null || g.broken) return;
            m.gateElements = g.elements.ToList();
            m.gatePractice = g.elements.Select(e => g.Practice(e)).ToList();
            m.gateAptitude = g.aptitude;
        }

        private static TraitDef T(string n) => DefDatabase<TraitDef>.GetNamedSilentFail(n);

        /// <summary>The named techniques, from the right kind of victim.</summary>
        public static void DeriveMore(Pawn v, StoredMemory m)
        {
            if (!v.RaceProps.Humanlike) return;
            int S(SkillDef d) => v.skills?.GetSkill(d)?.Level ?? 0;
            bool Has(string t) => T(t) != null && v.story?.traits?.HasTrait(T(t)) == true;
            Hediff_Gate g = ManaUtility.GateOf(v);
            ThingWithComps w = v.equipment?.Primary;
            void A(AbilityDef a) { if (a != null && !m.featAbilities.Contains(a)) m.featAbilities.Add(a); }
            void H(HediffDef h) { if (h != null && !m.featHediffs.Contains(h)) m.featHediffs.Add(h); }

            if (S(SkillDefOf.Melee) >= 16) A(RZ_GlutTechDefOf.RZ_Feat_FistKing);
            if (S(SkillDefOf.Melee) >= 12 && (Has("Nimble") || (w != null && w.def.IsMeleeWeapon && w.GetStatValue(StatDefOf.Mass) <= 1f))) A(RZ_GlutTechDefOf.RZ_Feat_Serpent);
            if (Has("Tough")) H(RZ_GlutTechDefOf.RZ_Feat_SnowVallum);
            if (S(SkillDefOf.Construction) >= 14 || S(SkillDefOf.Mining) >= 15) A(RZ_GlutTechDefOf.RZ_Feat_Compactor);
            if (S(SkillDefOf.Shooting) >= 15) H(RZ_GlutTechDefOf.RZ_Feat_Saintess);
            if (S(SkillDefOf.Social) >= 14 || S(SkillDefOf.Artistic) >= 14) A(RZ_GlutTechDefOf.RZ_Feat_Balladeer);
            if (g != null && !g.broken)
            {
                if (g.elements.Contains(ManaElement.Water) && g.aptitude >= 2) A(RZ_GlutTechDefOf.RZ_Feat_TwilightMage);
                if (g.elements.Count >= 3) A(RZ_GlutTechDefOf.RZ_Feat_ManusMagister);
                if (g.aptitude >= 3 && S(SkillDefOf.Artistic) >= 8) A(RZ_GlutTechDefOf.RZ_Feat_Rainbows);
            }
            if ((Has("Bloodlust") && S(SkillDefOf.Melee) >= 8) || Oni.Is(v)) A(RZ_GlutTechDefOf.RZ_Feat_BloodOni);
        }

        public static int LibrarySize => GluttonyComponent.Instance?.library.Count ?? 0;
    }

    /// <summary>Saintess of a Thousand Visages: sight all the way round. Nothing hidden nearby, nothing from behind.</summary>
    public class Hediff_Saintess : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.Spawned && !pawn.Downed && pawn.IsHashIntervalTick(250, delta)) Crusch.Unveil(pawn, 11.9f);
        }
    }

    /// <summary>A split of Rui attached to someone: their memories trapped in the Corridor, and now and then, she's driving.</summary>
    public class Hediff_RuiAttached : HediffWithComps
    {
        public Pawn rui;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta)) return;
            if (rui == null || rui.Dead || rui.Destroyed || GluttonyUtility.GluttonyGene(rui) == null) { pawn.health.RemoveHediff(this); return; }
            if (!pawn.Spawned || pawn.Downed || pawn.InMentalState || !Rand.Chance(0.2f)) return;
            if (pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_RuiTakesOver".Translate(), true, true) == true)
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_RuiDriving".Translate(), new Color(0.85f, 0.4f, 0.55f), 2.5f);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref rui, "rui");
        }
    }

    public enum GlutArt
    {
        FistKing, Serpent, Compactor, Balladeer, TwilightMage, ManusMagister, BloodOni, Rainbows,
        EclipsingBinary, AstralEclipse, EarthThrow, RuiSplit, RuiAttach, ErasingBlast,
    }

    public class CompProperties_GlutArt : CompProperties_AbilityEffect
    {
        public GlutArt art;
        public float strain = 0.05f;
        public float radius;
        public CompProperties_GlutArt() => compClass = typeof(CompAbilityEffect_GlutArt);
    }

    public class CompAbilityEffect_GlutArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_GlutArt Props => (CompProperties_GlutArt)props;
        public bool AISkip => Props.art == GlutArt.RuiSplit || Props.art == GlutArt.RuiAttach || Props.art == GlutArt.AstralEclipse;

        private float Power => GlutTech.Portion(parent.pawn);

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.art == GlutArt.ErasingBlast && GlutTech.EclipseOf(parent.pawn)?.solar != true) { reason = "RZ_NeedsSolar".Translate(); return true; }
            if (Props.art == GlutArt.RuiSplit && Halibel.IsClone(parent.pawn)) { reason = "RZ_CloneCantClone".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.radius > 0f) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            switch (Props.art)
            {
                case GlutArt.FistKing:
                case GlutArt.Serpent:
                case GlutArt.Balladeer:
                case GlutArt.TwilightMage:
                    if (t == null || t == c || t.Dead) return false;
                    break;
                case GlutArt.RuiAttach:
                    if (t == null || t == c || t.Dead || !t.RaceProps.Humanlike) return false;
                    break;
                case GlutArt.AstralEclipse:
                    if (t == null || (!Undead.Is(t) && !Halibel.IsClone(t))) return false;
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Pawn t = target.Pawn;
            float pw = Power;
            switch (Props.art)
            {
                case GlutArt.FistKing:
                    // Palm of the Fist King: drills through steel and flesh alike.
                    t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 34f * pw, 1.2f, -1f, c));
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = t.DrawPos, col = new Color(1f, 0.85f, 0.7f), radius = 0.9f, sparks = 14 });
                    FxManager.Shake(1.5f);
                    break;
                case GlutArt.Serpent:
                    // Serpent of the Twin Swords: a flurry too fast to count.
                    for (int i = 0; i < 5 && !t.Dead; i++) t.TakeDamage(new DamageInfo(DamageDefOf.Cut, 8f * pw, 0.35f, -1f, c));
                    if (FxManager.On)
                        for (int i = 0; i < 5; i++) FxManager.Add(map, new FxSlash { at = t.DrawPos, dir = FxMath.Dir(i * 72f + Rand.Range(-20f, 20f)), col = new Color(0.9f, 0.85f, 0.9f), radius = 0.8f, arc = 120f, life = 0.2f + i * 0.04f });
                    break;
                case GlutArt.Compactor:
                    // Compactor: the earth from the edges of sight gathered into one spot and crushed together.
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().ToList())
                    {
                        if (p == c || p.Dead || !p.HostileTo(c)) continue;
                        p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 16f * pw, 0.3f, -1f, c));
                        p.stances?.stunner?.StunFor(90, c, false);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = target.Cell.ToVector3Shifted(), col = new Color(0.55f, 0.42f, 0.3f), radius = Props.radius, count = 3, shade = true });
                    break;
                case GlutArt.Balladeer:
                    // Blighted Love Balladeer: a cursed song, and they can't move.
                    t.stances?.stunner?.StunFor(Mathf.RoundToInt(240 * pw), c, false);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_FrozenBySong".Translate(), new Color(0.85f, 0.7f, 0.95f), 2f);
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.85f, 0.7f, 0.95f), radius = 3f, count = 2 });
                    break;
                case GlutArt.TwilightMage:
                    // Twilight Mage: two water serpents, and whatever magic is around the target comes undone.
                    CompAbilityEffect_CruschArt.DeadSpot(c, target);
                    for (int i = 0; i < 2 && !t.Dead; i++) t.TakeDamage(new DamageInfo(DefDatabase<DamageDef>.GetNamed("RZ_MagicIce"), 16f * pw, 0.3f, -1f, c));
                    if (FxManager.On)
                        for (int i = 0; i < 2; i++) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = FxAnchor.Of(t), col = new Color(0.45f, 0.7f, 1f), width = 0.5f, jagged = 0.6f, life = 0.7f, delay = i * 0.15f });
                    break;
                case GlutArt.ManusMagister:
                    // Magic Manus Magister: spears of flame, ice and earth at once, all homing in.
                    foreach (string b in new[] { "RZ_Bolt_ElGoa", "RZ_Bolt_ElHuma", "RZ_Bolt_ColorDona" })
                        Shinobi.Launch(c, DefDatabase<ThingDef>.GetNamedSilentFail(b), target, 1, 0f);
                    break;
                case GlutArt.BloodOni:
                {
                    // Blood-Weeping Oni: the spilt blood comes back in, and what's on the ground binds them.
                    foreach (Hediff_Injury i in c.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => i.Bleeding).ToList()) i.Tended(1f, 1f);
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, 4.9f, true).OfType<Pawn>().ToList())
                    {
                        if (p == c || p.Dead || !p.HostileTo(c)) continue;
                        p.TakeDamage(new DamageInfo(DamageDefOf.Stab, 7f * pw, 0.3f, -1f, c));
                        p.stances?.stunner?.StunFor(Mathf.RoundToInt(150 * pw), c, false);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.65f, 0.05f, 0.08f), radius = 4.9f, count = 2, shade = true });
                    break;
                }
                case GlutArt.Rainbows:
                {
                    // Lord of Phantasmal Rainbows: butterflies of every element, made from a witchbeast's leftover mana.
                    Corpse beast = GenRadial.RadialDistinctThingsAround(c.Position, map, 9.9f, true).OfType<Corpse>().FirstOrDefault(x => Witchbeasts.IsBeast(x.InnerPawn));
                    int n = beast != null ? 6 : 3;
                    beast?.Destroy();
                    List<Pawn> foes = GenRadial.RadialDistinctThingsAround(target.Cell, map, 5.9f, true).OfType<Pawn>().Where(p => !p.Dead && p.HostileTo(c)).ToList();
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 at = foes.Count > 0 ? foes[i % foes.Count].DrawPos : target.Cell.ToVector3Shifted() + FxMath.Dir(i * 60f) * 1.5f;
                        if (foes.Count > 0) foes[i % foes.Count].TakeDamage(new DamageInfo(DamageDefOf.Bomb, 10f * pw, 0.3f, -1f, c));
                        if (FxManager.On) FxManager.Add(map, new FxBurst { at = at, col = ManaUtility.ColorOf(MagicArts.Six[i % 6]), radius = 0.8f, sparks = 10, delay = i * 0.12f });
                    }
                    // What's left in the butterflies goes back into the caster.
                    Need_Mana mana = ManaUtility.GateOf(c)?.Need;
                    if (mana != null && beast != null) mana.CurLevel = Mathf.Min(mana.MaxLevel, mana.CurLevel + 0.3f);
                    break;
                }
                case GlutArt.EclipsingBinary:
                {
                    // Eclipsing Binary: memories of agony from the Stomach of Souls, thrown at them. They relive their own.
                    float sev = Mathf.Clamp(0.3f + GlutTech.LibrarySize * 0.03f, 0.3f, 1f);
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().ToList())
                    {
                        if (p == c || p.Dead || !p.RaceProps.Humanlike || !p.HostileTo(c)) continue;
                        Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_GlutTechDefOf.RZ_RelivedAgony) ?? p.health.AddHediff(RZ_GlutTechDefOf.RZ_RelivedAgony);
                        h.Severity = Mathf.Max(h.Severity, sev);
                        h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    }
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = target.Cell.ToVector3Shifted(), col = new Color(0.55f, 0.1f, 0.2f), radius = Props.radius, count = 3, shade = true });
                    break;
                }
                case GlutArt.AstralEclipse:
                {
                    // Astral Eclipse: eat the thread between them and whatever keeps bringing them back.
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_ThreadEaten".Translate(), new Color(0.75f, 0.7f, 1f), 2.5f);
                    if (Halibel.IsClone(t)) { Halibel.Vanish(t); break; }
                    Hediff_Undead u = Undead.Of(t);
                    if (u == null) break;
                    u.ended = true;
                    if (u.Kind == UndeadKind.Zombie) Undead.Crumble(t);
                    else t.Kill(null);
                    break;
                }
                case GlutArt.EarthThrow:
                    // The ground peels up as easily as a carpet, and hardens again in the air.
                    Shinobi.Launch(c, DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Bolt_ColorDona"), target, 3, 1.5f);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(0.55f, 0.42f, 0.3f), radius = 0.9f, sparks = 8, smoke = new Color(0.45f, 0.38f, 0.3f, 0.5f) });
                    break;
                case GlutArt.RuiSplit:
                    Halibel.MakeClones(c, 1, DefDatabase<HediffDef>.GetNamedSilentFail("RZ_RuiSplitBody"));
                    break;
                case GlutArt.RuiAttach:
                    if (GluttonyUtility.GluttonyGene(t) != null && t.Faction != c.Faction && RZ_MiscMagicDefOf.RZ_ImplantedThought != null)
                    {
                        // Another Gluttony bearer: she simply takes the body for a while.
                        var h = (Hediff_ImplantedThought)HediffMaker.MakeHediff(RZ_MiscMagicDefOf.RZ_ImplantedThought, t);
                        h.original = t.Faction;
                        t.SetFaction(c.Faction, c);
                        t.health.AddHediff(h);
                        MoteMaker.ThrowText(t.DrawPos, map, "RZ_RuiDriving".Translate(), new Color(0.85f, 0.4f, 0.55f), 2.5f);
                    }
                    else
                    {
                        var h = (Hediff_RuiAttached)(t.health.hediffSet.GetFirstHediffOfDef(RZ_GlutTechDefOf.RZ_RuiAttached) ?? t.health.AddHediff(RZ_GlutTechDefOf.RZ_RuiAttached));
                        h.rui = c;
                        h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    }
                    break;
                case GlutArt.ErasingBlast:
                {
                    // Worn on someone else's face: a blast that strips the flesh from whatever it grazes.
                    Vector3 a = c.DrawPos, dir = FxMath.Flat(target.CenterVector3 - a).normalized;
                    Pawn hit = null;
                    for (float s = 1f; s <= 18f && hit == null; s += 0.5f)
                    {
                        IntVec3 cell = (a + dir * s).ToIntVec3();
                        if (!cell.InBounds(map)) break;
                        hit = cell.GetThingList(map).OfType<Pawn>().FirstOrDefault(p => p != c && !p.Dead && (p == t || p.Faction == null || p.Faction != c.Faction));
                    }
                    if (hit == null && t != null && t != c && !t.Dead) hit = t;
                    if (hit != null)
                    {
                        for (int k = 0; k < 2 && !hit.Dead; k++) hit.TakeDamage(new DamageInfo(DamageDefOf.Burn, 14f, 0.6f, -1f, c));
                        MoteMaker.ThrowText(hit.DrawPos, map, "RZ_FleshStripped".Translate(), new Color(1f, 0.7f, 0.75f), 2f);
                    }
                    else if (target.Cell.InBounds(map)) FleckMaker.ThrowMicroSparks(target.CenterVector3, map);
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = a, to = hit != null ? hit.DrawPos : a + dir * 18f, col = new Color(1f, 0.75f, 0.8f), width = 0.45f, life = 0.45f });
                    break;
                }
            }
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, GluttonyUtility.GluttonyGene(c)?.def);
        }
    }
}
