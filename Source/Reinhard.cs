using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Reinhard van Astrea, and the first Sword Saint, Reid. The Sword Saint can ask Od Lagna for any Divine Protection
    // he feels he needs (sometimes the request is garbled) and discard ones he doesn't; his full-power slash sucks the
    // mana out of the air, freezes it, and blows apart everything in front of him, and the sword with it (Reid, drawn,
    // survives it and splits the sky); he leaps to the clouds; he hears and sees everything. His Gate can't let mana
    // out, only in: magic barely touches him, nobody near him can cast while he draws it in, and with a touch he can
    // drain someone to sleep. Lesser spirits flock to heal him, even a lost limb. Reid reached the "Heavenly Sword":
    // he cuts the intangible (magic, Authorities) with or without a blade, and channels blunt blows out through his feet.

    [DefOf]
    public static class RZ_ReinhardDefOf
    {
        public static TraitDef RZ_ExcessMana;
        public static TraitDef RZ_HeavenlySword;
        public static HediffDef RZ_DrawingMana;
        public static HediffDef RZ_DrainedSleep;
        static RZ_ReinhardDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ReinhardDefOf));
    }

    public static class ReinhardArts
    {
        private static readonly List<Pawn> drawers = new List<Pawn>();

        public static bool SwordSaint(Pawn p) => DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_SwordSaint);
        public static bool Excess(Pawn p) => RZMod.Settings.reinhard && p?.story?.traits?.HasTrait(RZ_ReinhardDefOf.RZ_ExcessMana) == true;
        public static bool Heavenly(Pawn p) => RZMod.Settings.reinhard && p?.story?.traits?.HasTrait(RZ_ReinhardDefOf.RZ_HeavenlySword) == true;

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool saint = RZMod.Settings.reinhard && SwordSaint(p);
            Set(p, "RZ_RequestDP", saint);
            Set(p, "RZ_DiscardDP", saint);
            Set(p, "RZ_MaxSlash", saint || Cecilus.Is(p));
            Set(p, "RZ_SaintLeap", saint);
            Set(p, "RZ_DrawInMana", Excess(p));
            Set(p, "RZ_DrainSleep", Excess(p));
            Set(p, "RZ_HeavenlySlash", Heavenly(p));
        }

        private static void Set(Pawn p, string n, bool want)
        {
            AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>Who is drawing in the air's mana right now (refreshed twice a second).</summary>
        public static void Track(Pawn p)
        {
            bool on = p.Spawned && RZ_ReinhardDefOf.RZ_DrawingMana != null && p.health.hediffSet.HasHediff(RZ_ReinhardDefOf.RZ_DrawingMana);
            if (on && !drawers.Contains(p)) drawers.Add(p);
            else if (!on) drawers.Remove(p);
        }

        /// <summary>With all the mana in the air diverting to him, nobody near Reinhard can cast; spirits can't draw on it either.</summary>
        public static bool Starved(Pawn p)
        {
            if (drawers.Count == 0 || p?.Map == null) return false;
            for (int i = drawers.Count - 1; i >= 0; i--)
            {
                Pawn d = drawers[i];
                if (d.Destroyed || !d.Spawned) { drawers.RemoveAt(i); continue; }
                if (d != p && d.Map == p.Map && d.Position.InHorDistOf(p.Position, 9.9f)) return true;
            }
            return false;
        }

        /// <summary>The Sword Saint's senses: nobody hidden near him stays hidden.</summary>
        public static void Senses(Pawn p)
        {
            if (RZMod.Settings.reinhard && SwordSaint(p) && p.Spawned && !p.Downed) Crusch.Unveil(p, 19.9f);
        }

        /// <summary>
        /// Damage on Reinhard or Reid: magic all but vanishes into a Gate that only draws in; blunt force channelled
        /// out through Reid's feet; spells cut apart by Reid with nothing in his hands.
        /// </summary>
        public static bool OnDamage(Pawn victim, ref DamageInfo dinfo)
        {
            if (dinfo.Def == null) return false;
            bool magic = dinfo.Def.HasModExtension<MagicDamage>();
            if (Heavenly(victim) && !victim.Downed)
            {
                if (magic && !MagicArts.PiercingAuthority && Rand.Chance(0.6f))
                {
                    if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_FormulaCutApart".Translate(), new Color(1f, 0.95f, 0.85f), 1.6f);
                    return true;
                }
                if (dinfo.Def.armorCategory?.defName == "Blunt" && !dinfo.Def.isExplosive)
                {
                    if (victim.Spawned && Rand.Chance(0.3f)) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Channelled".Translate(), new Color(0.9f, 0.9f, 0.95f), 1.6f);
                    return true;
                }
            }
            // Ezzo's trick: a spell whose composition is rewritten mid-cast slips past the Excess Mana Circulation.
            if (magic && Excess(victim) && !Legacy.Rewriting(dinfo.Instigator as Pawn)) dinfo.SetAmount(dinfo.Amount * 0.15f);
            return false;
        }

        /// <summary>Reid's blows cut what can't be cut: an Authority doesn't stop them.</summary>
        public static bool CutsTheIntangible(DamageInfo dinfo) =>
            dinfo.Instigator is Pawn by && Heavenly(by) && dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive;

        /// <summary>Lesser spirits around a Sword Saint can even grow back a limb.</summary>
        public static void Regrow(Pawn p)
        {
            if (!SwordSaint(p) || !Rand.Chance(0.05f)) return;
            Hediff_MissingPart m = p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                .FirstOrDefault(x => x.lastInjury != HediffDefOf.SurgicalCut && (x.Part.parent == null || !p.health.hediffSet.PartIsMissing(x.Part.parent)));
            if (m == null) return;
            p.health.RestorePart(m.Part);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Regrown".Translate(m.Part.Label), new Color(0.8f, 1f, 0.85f), 2.5f);
        }
    }

    public enum SaintArt { RequestDP, DiscardDP, MaxSlash, Leap, DrawInMana, DrainSleep, HeavenlySlash }

    public class CompProperties_SaintArt : CompProperties_AbilityEffect
    {
        public SaintArt art;
        public CompProperties_SaintArt() => compClass = typeof(CompAbilityEffect_SaintArt);
    }

    public class CompAbilityEffect_SaintArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_SaintArt Props => (CompProperties_SaintArt)props;
        public bool AISkip => Props.art != SaintArt.HeavenlySlash;

        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (Props.art == SaintArt.MaxSlash && p.equipment?.Primary?.def.IsMeleeWeapon != true) { reason = "RZ_MaxSlashNeedsSword".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (Props.art == SaintArt.Leap && (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))) return false;
            if (Props.art == SaintArt.DrainSleep && (target.Pawn == null || target.Pawn == p)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == SaintArt.DrawInMana) GenDraw.DrawRadiusRing(parent.pawn.Position, 9.9f);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            switch (Props.art)
            {
                case SaintArt.RequestDP: Request(c); break;
                case SaintArt.DiscardDP:
                {
                    List<Trait> held = DivineProtections.Held(c).Where(t => t.def != RZ_DPDefOf.RZ_DP_SwordSaint).ToList();
                    if (held.Count == 0) break;
                    Find.WindowStack.Add(new FloatMenu(held.Select(t => new FloatMenuOption(t.LabelCap, () => DivineProtections.Remove(c, t))).ToList()));
                    break;
                }
                case SaintArt.MaxSlash: if (map != null) Slash(c, map, target); break;
                case SaintArt.Leap:
                    JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
                    if (map != null && FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.9f, 0.9f, 1f), radius = 3f, count = 2 });
                    break;
                case SaintArt.DrawInMana:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_ReinhardDefOf.RZ_DrawingMana);
                    if (h != null) c.health.RemoveHediff(h); else c.health.AddHediff(RZ_ReinhardDefOf.RZ_DrawingMana);
                    ReinhardArts.Track(c);
                    break;
                }
                case SaintArt.DrainSleep: Drain(c, target.Pawn); break;
                case SaintArt.HeavenlySlash: if (map != null) Heavenly(c, map, target); break;
            }
        }

        /// <summary>
        /// Ask Od Lagna for a Divine Protection. Usually it's granted; sometimes the request is garbled and something
        /// else (or nothing) comes. One that someone else already holds alone, he won't ask for.
        /// </summary>
        private static void Request(Pawn c)
        {
            List<TraitDef> can = DivineProtections.All.Where(t => !DivineProtections.HasTrait(c, t) && t != RZ_DPDefOf.RZ_DP_SwordSaint
                                                                     && !(t.GetModExtension<DivineProtectionExt>().unique && DivineProtections.AnyoneHolds(t))).ToList();
            if (can.Count == 0) return;
            void Ask(TraitDef t)
            {
                if (Rand.Chance(0.15f))
                {
                    TraitDef wrong = can.Where(x => x != t && x.GetModExtension<DivineProtectionExt>().tier <= 1).RandomElementWithFallback();
                    if (wrong == null || Rand.Chance(0.5f)) { Messages.Message("RZ_RequestLost".Translate(c.Named("PAWN")), c, MessageTypeDefOf.NeutralEvent); return; }
                    DivineProtections.Give(c, wrong);
                    Messages.Message("RZ_RequestGarbled".Translate(c.Named("PAWN"), wrong.degreeDatas[0].label), c, MessageTypeDefOf.NeutralEvent);
                    return;
                }
                DivineProtections.Give(c, t);
                Messages.Message("RZ_RequestGranted".Translate(c.Named("PAWN"), t.degreeDatas[0].label), c, MessageTypeDefOf.PositiveEvent);
            }
            if (!c.IsColonistPlayerControlled) { Ask(can.RandomElement()); return; }
            Find.WindowStack.Add(new FloatMenu(can.OrderBy(t => t.degreeDatas[0].label).Select(t => new FloatMenuOption(t.degreeDatas[0].LabelCap, () => Ask(t))).ToList()));
        }

        /// <summary>
        /// Full power: the mana is sucked out of the air (casters nearby are left empty), the air goes cold, and
        /// everything in front of him is blown apart. The sword can't survive it, unless it's Reid, drawn: then the
        /// sky itself splits.
        /// </summary>
        private void Slash(Pawn c, Map map, LocalTargetInfo target)
        {
            CompEnchantedSword sw = EnchantedSwords.Wielded(c);
            bool reid = sw != null && sw.Kind == SwordKind.Reid && sw.drawn;
            float len = reid ? 30f : 15f, dmg = reid ? 200f : 90f;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, 12f, true).OfType<Pawn>())
            {
                Need_Mana n = ManaUtility.GateOf(p)?.Need;
                if (n != null && p != c) n.CurLevel *= 0.3f;
            }
            Vector3 a = c.DrawPos, dir = FxMath.Flat(target.CenterVector3 - a).normalized;
            float baseAng = dir.AngleFlat();
            if (reid) MagicArts.PiercingAuthority = true;
            try
            {
                foreach (Thing t in GenRadial.RadialDistinctThingsAround(c.Position, map, len, true).ToList())
                {
                    if (t == c || t.Destroyed) continue;
                    Vector3 v = FxMath.Flat(t.DrawPos - a);
                    if (v.magnitude < 0.5f || Mathf.Abs(Mathf.DeltaAngle(baseAng, v.AngleFlat())) > 25f) continue;
                    if (t is Pawn p) { if (!p.Dead && p.HostileTo(c)) p.TakeDamage(new DamageInfo(DamageDefOf.Cut, dmg, 2f, -1f, c)); }
                    else if (t is Building b && b.def.useHitPoints && b.Faction != c.Faction) b.TakeDamage(new DamageInfo(DamageDefOf.Bomb, dmg * 2f, 2f, -1f, c));
                }
            }
            finally { MagicArts.PiercingAuthority = false; }
            FxManager.Shake(reid ? 8f : 4f);
            if (FxManager.On)
            {
                // The swing, then the cut it throws: a vast crescent of white light tearing out ahead of the blade.
                FxManager.Add(map, new FxSlash { at = a, dir = dir, col = Color.white, radius = 1.8f, arc = 160f, life = 0.3f });
                FxManager.Add(map, new FxCrescentSlash { from = a, dir = dir, range = len, span = reid ? 9f : 5f, bulge = 0.7f, thickness = reid ? 1.4f : 0.9f, col = new Color(0.88f, 0.94f, 1f), life = reid ? 0.75f : 0.6f });
                FxManager.Add(map, new FxCrescentSlash { from = a, dir = dir, range = len * 0.85f, span = reid ? 7f : 4f, bulge = 0.8f, thickness = reid ? 0.6f : 0.4f, col = Color.white, life = reid ? 0.7f : 0.55f, delay = 0.06f, cutLine = false });
                FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.85f, 0.92f, 1f), radius = len * 0.35f, count = 2 });
            }
            // An Enchanted Sword, or a blade of masterwork quality or better, holds; anything less shatters.
            ThingWithComps held = c.equipment?.Primary;
            bool holds = held is EnchantedSword || (held != null && held.TryGetQuality(out QualityCategory q) && q >= QualityCategory.Masterwork);
            if (held != null && !holds)
            {
                Messages.Message("RZ_SwordShattered".Translate(c.Named("PAWN"), c.equipment.Primary.LabelShort), c, MessageTypeDefOf.NeutralEvent, false);
                c.equipment.DestroyEquipment(c.equipment.Primary);
            }
        }

        /// <summary>
        /// Reid's swing, with or without a sword: a thin line of light that cuts through whatever's in it, Authorities
        /// and barriers included. Cheap, fast, and he does it all the time.
        /// </summary>
        private static void Heavenly(Pawn c, Map map, LocalTargetInfo target)
        {
            Vector3 a = c.DrawPos, dir = FxMath.Flat(target.CenterVector3 - a).normalized;
            const float len = 18f;
            MagicArts.PiercingAuthority = true;
            try
            {
                HashSet<Thing> hit = new HashSet<Thing>();
                for (float s = 1f; s <= len; s += 0.5f)
                {
                    IntVec3 cell = (a + dir * s).ToIntVec3();
                    if (!cell.InBounds(map)) break;
                    foreach (Thing t in cell.GetThingList(map).ToList())
                    {
                        if (t == c || !hit.Add(t) || t.Destroyed) continue;
                        if (t is Pawn p) { if (!p.Dead && p.HostileTo(c)) p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 45f, 1.5f, -1f, c)); }
                        else if (t is Building b && b.def.useHitPoints && b.Faction != c.Faction) b.TakeDamage(new DamageInfo(DamageDefOf.Cut, 120f, 1.5f, -1f, c));
                    }
                }
            }
            finally { MagicArts.PiercingAuthority = false; }
            if (FxManager.On)
            {
                // A flick of the wrist, and a thin crescent flies off it: fast, narrow, and gone.
                FxManager.Add(map, new FxSlash { at = a, dir = dir, col = Color.white, radius = 1.2f, arc = 120f, life = 0.22f });
                FxManager.Add(map, new FxCrescentSlash { from = a, dir = dir, range = len, span = 1.8f, bulge = 1f, thickness = 0.22f, col = new Color(1f, 0.97f, 0.88f), life = 0.32f });
            }
        }

        /// <summary>Drain someone gently and they sleep; their mana goes too. A spirit drained this way doesn't survive it.</summary>
        private static void Drain(Pawn c, Pawn t)
        {
            if (Spirits.IsSpirit(t)) { t.Kill(null); return; }
            Need_Mana n = ManaUtility.GateOf(t)?.Need;
            if (n != null) n.CurLevel = 0f;
            Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_ReinhardDefOf.RZ_DrainedSleep) ?? t.health.AddHediff(RZ_ReinhardDefOf.RZ_DrainedSleep);
            h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxBeam { from = FxAnchor.Of(t), to = FxAnchor.Of(c), col = new Color(0.8f, 0.9f, 1f), width = 0.2f, life = 0.8f, impact = false });
        }
    }

    public static class ReinhardFx
    {
        /// <summary>Drawing in the air's mana: faint motes streaming into him from all around.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_ReinhardDefOf.RZ_DrawingMana == null || d.Light || !p.health.hediffSet.HasHediff(RZ_ReinhardDefOf.RZ_DrawingMana)) return;
            for (int k = 0; k < 10; k++)
            {
                float ph = Mathf.Repeat(clock * 0.6f + k / 10f, 1f);
                Vector3 at = p.DrawPos + FxMath.Dir(k * 36f + clock * 10f) * 4f * (1f - ph);
                d.Sprite(FxMats.Glow, FxMath.A(new Color(0.8f, 0.9f, 1f), ph * 0.8f), at, 0.16f, 0f, 0.003f);
            }
        }
    }
}
