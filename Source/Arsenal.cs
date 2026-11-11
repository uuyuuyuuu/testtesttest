using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Assassins, generals and knights:
    //  - Al's Domain: an appropriated Authority with no Witch Factor. Set a Matrix; die inside the Domain and time
    //    resets for you alone: whole again, back at the Matrix, remembering every way it went wrong. It costs the mind,
    //    and stray too far and it's gone. Turned around (the Aggressor side), it traps someone else in the loops until
    //    they break. It can wake in someone bound closely to a Witch Factor bearer (Echidna's theory of inheritance).
    //  - A keen nose (Elsa, Groovy, Todd): nobody hides from it nearby.
    //  - Elsa: a yang-warded cloak, Roswaal's work, that swallows one spell and is gone.
    //  - Balleroy's spear: magic bullets from its tip, a scope of yang light, a shroud of wind, and the existing optical camouflage.
    //  - Groovy: the blood hatchet thrown (it locks on to whoever carries his blood, and blows up), grappling cuffs,
    //    and his own poison, taken to fight through pain until the body gives out.
    //  - Yae: steel thread iaido and stepping on threads in the air; a jonin's body takes blunt force into the limbs.
    //  - Moguro: a crystal golem core that raises bronze golems.
    //  - Ferris: perpetual healing, and a hold over the body of anyone he's healed: paralysis, or pain shut off.
    //  - Heinkel's immortal knight: disease and poison don't take.
    //  - Ricardo's Roaring Wave: a blast of mana from the mouth; it tears the mouth unless a sibling shares the load.

    [DefOf]
    public static class RZ_ArsenalDefOf
    {
        public static TraitDef RZ_Domain;
        public static TraitDef RZ_KeenNose;
        public static HediffDef RZ_DomainExpanded;
        public static HediffDef RZ_DomainRecoil;
        public static HediffDef RZ_DomainTrapped;
        public static HediffDef RZ_Foreknowledge;
        public static HediffDef RZ_BloodMarked;
        public static HediffDef RZ_HealedBy;
        public static HediffDef RZ_PerpetualHealing;
        public static HediffDef RZ_PainNulled;
        public static HediffDef RZ_GolemBody;
        public static ThoughtDef RZ_TrappedInLoops;
        public static ThingDef RZ_WardedCloak;
        public static PawnKindDef RZ_Golem;
        static RZ_ArsenalDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ArsenalDefOf));
    }

    public static class Arsenal
    {
        public static readonly Color Domain = new Color(0.55f, 0.75f, 0.95f);

        private static readonly string[] DomainArts = { "RZ_Domain_Expand", "RZ_Domain_Aggressor", "RZ_Domain_Release" };

        public static void Sync(Pawn p)
        {
            if (p.abilities == null || p.story?.traits == null) return;
            bool domain = RZ_ArsenalDefOf.RZ_Domain != null && p.story.traits.HasTrait(RZ_ArsenalDefOf.RZ_Domain);
            foreach (string n in DomainArts)
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a == null) continue;
                bool has = p.abilities.GetAbility(a, true) != null;
                if (domain && !has) p.abilities.GainAbility(a);
                else if (!domain && has) p.abilities.RemoveAbility(a);
            }
            // Echidna's theory of inheritance: someone bound closely enough to a Witch Factor bearer can have the door
            // to an Authority half open from birth, and now and then it opens.
            if (!domain && p.IsColonist && p.relations != null && RZ_ArsenalDefOf.RZ_Domain != null && Rand.MTBEventOccurs(400f, GenDate.TicksPerDay, 600f)
                && p.relations.DirectRelations.Any(r => (r.def == PawnRelationDefOf.Spouse || r.def == PawnRelationDefOf.Lover || r.def == PawnRelationDefOf.Sibling) && r.otherPawn != null && WitchFactorUtility.FactorsOf(r.otherPawn).Any()))
            {
                p.story.traits.GainTrait(new Trait(RZ_ArsenalDefOf.RZ_Domain));
                Find.LetterStack.ReceiveLetter("RZ_DomainWakesLabel".Translate(), "RZ_DomainWakes".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
            }
            // The immortal knight: nothing takes hold, not plague and not poison.
            if (RZ_DragonDefOf.RZ_ImmortalKnight != null && p.health.hediffSet.HasHediff(RZ_DragonDefOf.RZ_ImmortalKnight))
                foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => h.def.isBad && (h.TryGetComp<HediffComp_Immunizable>() != null || h.def == HediffDefOf.ToxicBuildup
                    || h.def == RZ_MiscGearDefOf.RZ_GroovyPoison || h.def == RZ_MiscGearDefOf.RZ_Jiranme || h.def.defName.Contains("Venom") || h.def.defName.Contains("Plague"))).ToList())
                    p.health.RemoveHediff(h);
        }

        public static void Track(Pawn p)
        {
            if (p.Spawned && !p.Downed && RZ_ArsenalDefOf.RZ_KeenNose != null && p.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_KeenNose) == true) Crusch.Unveil(p, 14.9f);
        }

        // ───── Damage ─────

        /// <summary>Elsa's yang-warded cloak swallows one spell meant to hurt, and is gone.</summary>
        public static bool CloakCatch(Pawn victim, DamageInfo d)
        {
            if (RZ_ArsenalDefOf.RZ_WardedCloak == null || d.Def == null || !d.Def.HasModExtension<MagicDamage>()) return false;
            Apparel cloak = victim.apparel?.WornApparel.FirstOrDefault(a => a.def == RZ_ArsenalDefOf.RZ_WardedCloak);
            if (cloak == null) return false;
            if (victim.Spawned)
            {
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_CloakDispelled".Translate(), new Color(1f, 0.95f, 0.75f), 2.5f);
                if (FxManager.On) FxManager.Add(victim.Map, new FxBurst { at = victim.DrawPos, col = new Color(1f, 0.95f, 0.7f), radius = 1.2f, sparks = 20 });
            }
            WitchFactorComponent.Instance?.Defer(() => { if (!cloak.Destroyed) cloak.Destroy(); });
            return true;
        }

        /// <summary>A jonin shinobi takes a blunt blow into the limbs (Yae's impact redistribution).</summary>
        public static void PreHit(Pawn victim, ref DamageInfo d)
        {
            if (d.Def == null || (d.Def != DamageDefOf.Blunt && d.Def != DamageDefOf.Crush)) return;
            if (Shinobi.Rank(victim) >= 3) d.SetAmount(d.Amount * 0.7f);
        }

        /// <summary>Hurt someone holding a blood hatchet up close, and you've got their blood on you: it'll find you.</summary>
        public static void OnHit(Pawn victim, DamageInfo d)
        {
            if (RZ_MiscGearDefOf.RZ_BloodHatchet == null || victim.equipment?.Primary?.def != RZ_MiscGearDefOf.RZ_BloodHatchet) return;
            if (!(d.Instigator is Pawn by) || by == victim || by.Dead || !by.Position.InHorDistOf(victim.Position, 1.9f)) return;
            var m = by.health.hediffSet.GetFirstHediff<Hediff_BloodMark>() ?? (Hediff_BloodMark)by.health.AddHediff(RZ_ArsenalDefOf.RZ_BloodMarked);
            m.source = victim;
            HediffComp_Disappears dis = m.TryGetComp<HediffComp_Disappears>();
            if (dis != null) dis.ticksToDisappear = 60000;
        }

        public static void MarkHealed(Pawn p, Pawn healer)
        {
            if (p == null || healer == null || p == healer || RZ_ArsenalDefOf.RZ_HealedBy == null) return;
            var h = p.health.hediffSet.GetFirstHediff<Hediff_HealedBy>() ?? (Hediff_HealedBy)p.health.AddHediff(RZ_ArsenalDefOf.RZ_HealedBy);
            h.healer = healer;
        }

        public static bool HealedBy(Pawn p, Pawn healer) => p?.health?.hediffSet?.GetFirstHediff<Hediff_HealedBy>()?.healer == healer;
    }

    // ───────────────────────── Al's Domain ─────────────────────────

    public static class DomainAuthority
    {
        public const float Radius = 24.9f;

        public static Hediff_Domain Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Domain>();

        private static Pawn guardPawn, restoring;
        private static int guardTick = -1, guardCount;

        /// <summary>
        /// Death inside the Domain: time resets, for him alone. Whole again, back at the Matrix, remembering.
        /// The death is refused now, and the reset itself happens a tick later, once the blow that killed him has
        /// finished landing (otherwise the rest of that blow lands on the "restored" body). One death is one loop, however
        /// many times the game asks him to die while it's happening; and anything that keeps insisting within a single tick
        /// (a forced kill from a tool) gets its way.
        /// </summary>
        public static bool TryRewind(Pawn p)
        {
            Hediff_Domain d = Of(p);
            if (restoring == p) return true;
            if (d == null || !d.Inside) return false;
            int now = Find.TickManager.TicksGame;
            if (guardPawn == p && guardTick == now) { guardCount++; return true; }
            if (d.rewindPending) return true;
            Hediff recoil = p.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_DomainRecoil);
            if (recoil != null && recoil.Severity >= 0.95f)
            {
                if (p.Spawned) Messages.Message("RZ_DomainShattered".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeEvent, false);
                return false;
            }
            guardPawn = p; guardTick = now; guardCount = 1;
            d.rewindPending = true;
            WitchFactorComponent comp = WitchFactorComponent.Instance;
            if (comp == null) { Rewind(p, d); return !p.Dead; }
            comp.After(1, () => { try { Rewind(p, d); } catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Domain rewind failed: {e}", 0x52AB3); } });
            return true;
        }

        /// <summary>Undo everything that happened to his body since the Matrix was set.</summary>
        public static void Restore(Pawn p, Hediff_Domain d)
        {
            Pawn was = restoring;
            restoring = p;   // nothing that happens while his body is being put back counts as a death
            try { RestoreInner(p, d); }
            finally { restoring = was; }
        }

        private static bool Undoable(Hediff h) =>
            h is Hediff_Injury || h.def == HediffDefOf.BloodLoss || (h.def.isBad && !(h is Hediff_AddedPart) && !(h is Hediff_Implant) && !(h is Hediff_MissingPart));

        private static void RestoreInner(Pawn p, Hediff_Domain d)
        {
            HediffSet set = p.health.hediffSet;
            int since = d.ageTicks;
            bool Known(Hediff h) => d.snap != null ? d.snap.ContainsKey(h.loadID) : h.ageTicks > since;
            // Lost limbs and organs first (restoring a part restores what hangs off it).
            foreach (Hediff_MissingPart m in set.hediffs.OfType<Hediff_MissingPart>().Where(h => !Known(h)).ToList())
                if (m.Part != null && set.hediffs.Contains(m)) p.health.RestorePart(m.Part);
            foreach (Hediff h in set.hediffs.ToList())
            {
                if (h == d || !set.hediffs.Contains(h)) continue;
                if (h.def == RZ_ArsenalDefOf.RZ_DomainRecoil || h.def == RZ_ArsenalDefOf.RZ_Foreknowledge) continue;
                if (!Undoable(h)) continue;
                if (!Known(h)) { p.health.RemoveHediff(h); continue; }
                // Damage that landed on a wound he already had merges into it: wind that back too.
                if (d.snap != null && d.snap.TryGetValue(h.loadID, out float sev) && h.Severity > sev)
                {
                    if (sev <= 0.001f) p.health.RemoveHediff(h);
                    else h.Severity = sev;
                }
            }
            if (d.snap == null)
            {
                Hediff blood = set.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
                if (blood != null) blood.Severity = Mathf.Min(blood.Severity, 0.1f);
            }
            set.DirtyCache();
            // Whatever was already wrong before the Domain went up and is still killing him: patch that too.
            if (p.health.ShouldBeDead()) SoulMarriage.Revive(p);
        }

        private static void Rewind(Pawn p, Hediff_Domain d)
        {
            d.rewindPending = false;
            if (p == null || p.Dead || p.Destroyed || !p.health.hediffSet.hediffs.Contains(d)) return;
            Restore(p, d);
            if (p.Dead) return;
            if (p.health.ShouldBeDead())
            {
                Log.Warning("[Re:Zero] The Domain could not put " + p.LabelShort + " back together; the death stands.");
                p.Kill(null);
                return;
            }
            Hediff recoil = p.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_DomainRecoil);
            p.mindState?.mentalStateHandler?.Reset();
            Map map = p.Map;
            Vector3 was = p.DrawPos;
            if (p.Spawned && d.matrix.IsValid && d.matrix.Standable(map))
            {
                p.Position = d.matrix;
                p.Notify_Teleported(true, false);
                p.stances?.CancelBusyStanceSoft();
            }
            d.loops++;
            Hediff r = recoil ?? p.health.AddHediff(RZ_ArsenalDefOf.RZ_DomainRecoil);
            r.Severity = Mathf.Min(1f, (recoil == null ? 0f : r.Severity) + 0.12f);
            Hediff fk = p.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_Foreknowledge) ?? p.health.AddHediff(RZ_ArsenalDefOf.RZ_Foreknowledge);
            fk.Severity = Mathf.Min(1f, fk.Severity + 0.15f);
            if (p.Spawned)
            {
                // From everyone else's side, time just snapped.
                foreach (Pawn o in GenRadial.RadialDistinctThingsAround(p.Position, map, Radius, true).OfType<Pawn>().ToList())
                    if (o != p && o.HostileTo(p) && !o.Dead) o.stances?.stunner?.StunFor(60, p, false, false, false);
                MoteMaker.ThrowText(p.DrawPos, map, "RZ_DomainLoop".Translate(d.loops), Arsenal.Domain, 3f);
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxTimeRipple { at = was });
                    FxManager.Add(map, new FxTimeRipple { at = p.DrawPos });
                    FxManager.Add(map, new FxWaves { at = p.DrawPos, col = Arsenal.Domain, radius = Radius, count = 2 });
                }
            }
        }
    }

    /// <summary>The Domain is up: the Matrix is set here, and while he stays inside, death resets.</summary>
    public class Hediff_Domain : HediffWithComps
    {
        public IntVec3 matrix = IntVec3.Invalid;
        public int mapId = -1;
        public int loops;
        public bool rewindPending;
        /// <summary>The body as it was when the Matrix was set: every condition's load ID and its severity.</summary>
        public Dictionary<int, float> snap;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            TakeSnapshot();
        }

        public void TakeSnapshot()
        {
            snap = new Dictionary<int, float>();
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
                if (h != this) snap[h.loadID] = h.Severity;
        }

        public bool Inside => pawn.Spawned && pawn.Map.uniqueID == mapId && matrix.IsValid && pawn.Position.InHorDistOf(matrix, DomainAuthority.Radius);

        public override string LabelInBrackets => "RZ_DomainLoops".Translate(loops);

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(60, delta) || !pawn.Spawned) return;
            if (!Inside)
            {
                Messages.Message("RZ_DomainUndone".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, false);
                pawn.health.RemoveHediff(this);
            }
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            Hediff fk = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_Foreknowledge);
            if (fk != null) pawn.health.RemoveHediff(fk);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref matrix, "matrix", IntVec3.Invalid);
            Scribe_Values.Look(ref mapId, "mapId", -1);
            Scribe_Values.Look(ref loops, "loops");
            Scribe_Collections.Look(ref snap, "snap", LookMode.Value, LookMode.Value);
        }
    }

    public class Hediff_BloodMark : HediffWithComps
    {
        public Pawn source;
        public override void ExposeData() { base.ExposeData(); Scribe_References.Look(ref source, "source"); }
    }

    public class Hediff_HealedBy : HediffWithComps
    {
        public Pawn healer;
        public override string LabelInBrackets => healer?.LabelShortCap;
        public override void ExposeData() { base.ExposeData(); Scribe_References.Look(ref healer, "healer"); }
    }

    /// <summary>Groovy's poison, taken on purpose: no pain at all for a while, and then the poison's due.</summary>
    public class Hediff_SelfNumbed : HediffWithComps
    {
        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.Dead || RZ_MiscGearDefOf.RZ_GroovyPoison == null) return;
            Hediff p = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_MiscGearDefOf.RZ_GroovyPoison) ?? pawn.health.AddHediff(RZ_MiscGearDefOf.RZ_GroovyPoison);
            p.Severity = Mathf.Max(p.Severity, 0.35f);
        }
    }

    /// <summary>A golem raised from a crystal core: it follows whoever raised it, and crumbles when its day is up.</summary>
    public class Hediff_GolemBody : Hediff_Summoned
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            if (caster == null || caster.Dead || ageTicks > GenDate.TicksPerDay)
            {
                if (FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = new Color(0.75f, 0.55f, 0.3f), radius = 1f, sparks = 14, smoke = new Color(0.45f, 0.4f, 0.3f, 0.5f) });
                pawn.Destroy();
            }
        }
    }

    // ───────────────────────── Arts ─────────────────────────

    public enum ArsenalArt { DomainExpand, DomainAggressor, DomainRelease, HurlHatchet, Grapple, ThreadIaido, ThreadStep, PerpetualHealing, Paralyze, NullPain, RoaringWave }

    public class CompProperties_ArsenalArt : CompProperties_AbilityEffect
    {
        public ArsenalArt art;
        public CompProperties_ArsenalArt() => compClass = typeof(CompAbilityEffect_ArsenalArt);
    }

    public class CompAbilityEffect_ArsenalArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_ArsenalArt Props => (CompProperties_ArsenalArt)props;
        public bool AISkip => Props.art == ArsenalArt.DomainExpand || Props.art == ArsenalArt.DomainRelease || Props.art == ArsenalArt.DomainAggressor || Props.art == ArsenalArt.ThreadStep
                              || Props.art == ArsenalArt.PerpetualHealing || Props.art == ArsenalArt.NullPain;

        public override bool GizmoDisabled(out string reason)
        {
            Pawn c = parent.pawn;
            bool up = DomainAuthority.Of(c) != null;
            if (Props.art == ArsenalArt.DomainExpand && up) { reason = "RZ_DomainAlreadyUp".Translate(); return true; }
            if ((Props.art == ArsenalArt.DomainAggressor || Props.art == ArsenalArt.DomainRelease) && !up) { reason = "RZ_DomainNotUp".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            switch (Props.art)
            {
                case ArsenalArt.DomainAggressor:
                    if (t == null || t == c || !t.RaceProps.Humanlike || t.Dead) return false;
                    if (t.InAggroMentalState) { if (throwMessages) Messages.Message("RZ_DomainNoSanity".Translate(), MessageTypeDefOf.RejectInput, false); return false; }
                    break;
                case ArsenalArt.HurlHatchet:
                case ArsenalArt.Grapple:
                case ArsenalArt.PerpetualHealing:
                    if (t == null || t == c || t.Dead) return false;
                    break;
                case ArsenalArt.Paralyze:
                case ArsenalArt.NullPain:
                    if (t == null || t == c || t.Dead) return false;
                    if (!Arsenal.HealedBy(t, c)) { if (throwMessages) Messages.Message("RZ_NotHealedByYou".Translate(), MessageTypeDefOf.RejectInput, false); return false; }
                    break;
                case ArsenalArt.ThreadStep:
                    if (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map)) return false;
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
            switch (Props.art)
            {
                case ArsenalArt.DomainExpand:
                {
                    var d = (Hediff_Domain)HediffMaker.MakeHediff(RZ_ArsenalDefOf.RZ_DomainExpanded, c);
                    d.matrix = c.Position;
                    d.mapId = map.uniqueID;
                    c.health.AddHediff(d);
                    MoteMaker.ThrowText(c.DrawPos, map, "RZ_DomainExpanded".Translate(), Arsenal.Domain, 3f);
                    if (FxManager.On) { FxManager.Add(map, new FxWaves { at = c.DrawPos, col = Arsenal.Domain, radius = DomainAuthority.Radius, count = 3 }); FxManager.Add(map, new FxSigil { at = FxAnchor.Of(c), radius = 1.6f, col = Arsenal.Domain, life = 1.5f }); }
                    break;
                }
                case ArsenalArt.DomainRelease:
                {
                    Hediff_Domain d = DomainAuthority.Of(c);
                    if (d != null) c.health.RemoveHediff(d);
                    break;
                }
                case ArsenalArt.DomainAggressor:
                {
                    // Turned around: they're the one looping now, over and over, until their heart gives in.
                    Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_DomainTrapped);
                    if (h != null) t.health.RemoveHediff(h);
                    t.health.AddHediff(RZ_ArsenalDefOf.RZ_DomainTrapped);
                    t.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ArsenalDefOf.RZ_TrappedInLoops);
                    Hediff r = c.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_DomainRecoil) ?? c.health.AddHediff(RZ_ArsenalDefOf.RZ_DomainRecoil);
                    r.Severity = Mathf.Min(1f, r.Severity + 0.2f);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_DomainTrappedText".Translate(), Arsenal.Domain, 3f);
                    if (FxManager.On) FxManager.Add(map, new FxTimeRipple { at = t.DrawPos });
                    break;
                }
                case ArsenalArt.HurlHatchet:
                {
                    // It locks on to whoever has his blood on them: it can't miss, and it blows up.
                    bool locked = t.health.hediffSet.GetFirstHediff<Hediff_BloodMark>()?.source == c;
                    bool hit = locked || Rand.Chance(Mathf.Clamp(c.GetStatValue(StatDefOf.ShootingAccuracyPawn) * 0.8f, 0.3f, 0.85f));
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = FxAnchor.Of(t), col = new Color(0.8f, 0.25f, 0.25f), width = 0.1f, life = 0.3f, impact = hit });
                    if (!hit) { MoteMaker.ThrowText(t.DrawPos, map, "RZ_Missed".Translate(), Color.white, 1.5f); break; }
                    t.TakeDamage(new DamageInfo(DamageDefOf.Cut, 22f, 0.4f, -1f, c));
                    if (!t.Dead && t.Spawned)
                    {
                        BodyPartRecord inner = t.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside).RandomElementWithFallback();
                        if (inner != null) { var v = new DamageInfo(DamageDefOf.Blunt, 10f, 0f, -1f, c, inner); v.SetIgnoreArmor(true); t.TakeDamage(v); }
                    }
                    if (locked && t.Spawned) GenExplosion.DoExplosion(t.Position, map, 1.5f, DamageDefOf.Bomb, c, 12);
                    break;
                }
                case ArsenalArt.Grapple:
                {
                    // Hooks from the cuffs: they're dragged in, and the shoulder takes it.
                    IntVec3 to = GenAdj.CellsAdjacent8Way(c).Where(x => x.InBounds(map) && x.Standable(map) && x.GetFirstPawn(map) == null).OrderBy(x => x.DistanceToSquared(t.Position)).FirstOrDefault();
                    if (to.IsValid && to.InBounds(map) && !t.Dead && t.Spawned) { t.Position = to; t.Notify_Teleported(true, false); }
                    BodyPartRecord shoulder = t.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def.defName == "Shoulder");
                    t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 12f, 0.3f, -1f, c, shoulder));
                    if (!t.Dead) t.stances?.stunner?.StunFor(120, c, true, true, false);
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = FxAnchor.Of(t), col = new Color(0.7f, 0.72f, 0.78f), width = 0.06f, chain = true, life = 0.5f, impact = false });
                    break;
                }
                case ArsenalArt.ThreadIaido:
                {
                    // Every thread pressed together and swung like a drawn blade.
                    Vector3 from = c.DrawPos;
                    Vector3 dir = FxMath.Flat(target.CenterVector3 - from).normalized;
                    foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
                    {
                        if (p == c || p.Dead || !p.HostileTo(c)) continue;
                        Vector3 rel = FxMath.Flat(p.DrawPos - from);
                        float s = Vector3.Dot(rel, dir);
                        if (s < 0f || s > 10.9f || (rel - dir * s).magnitude > 1.3f) continue;
                        Arc9.Cut(c, p, 26f);
                    }
                    if (FxManager.On)
                        for (int k = -2; k <= 2; k++)
                            FxManager.Add(map, new FxBeam { from = from, to = from + dir * 10.9f + FxMath.Perp(dir) * k * 0.25f, col = new Color(0.9f, 0.92f, 1f), width = 0.03f, life = 0.25f, impact = false, delay = Mathf.Abs(k) * 0.02f });
                    break;
                }
                case ArsenalArt.ThreadStep:
                    JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
                    break;
                case ArsenalArt.PerpetualHealing:
                {
                    Hediff old = t.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_PerpetualHealing);
                    if (old != null) t.health.RemoveHediff(old);
                    t.health.AddHediff(RZ_ArsenalDefOf.RZ_PerpetualHealing);
                    Arsenal.MarkHealed(t, c);
                    if (FxManager.On) FxManager.Add(map, new FxAura { pawn = t, col = new Color(0.55f, 0.8f, 1f), size = 1.1f, life = 2f });
                    break;
                }
                case ArsenalArt.Paralyze:
                    // Having touched their mana, he can take their body out of their hands.
                    t.stances?.stunner?.StunFor(360, c, true, true, false);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_BodySeized".Translate(), new Color(0.55f, 0.8f, 1f), 2f);
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = FxAnchor.Of(t), radius = 0.8f, col = new Color(0.55f, 0.8f, 1f), life = 1f });
                    break;
                case ArsenalArt.NullPain:
                {
                    Hediff old = t.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_PainNulled);
                    if (old != null) t.health.RemoveHediff(old);
                    t.health.AddHediff(RZ_ArsenalDefOf.RZ_PainNulled);
                    break;
                }
                case ArsenalArt.RoaringWave:
                {
                    Vector3 from = c.DrawPos;
                    Vector3 dir = FxMath.Flat(target.CenterVector3 - from).normalized;
                    foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
                    {
                        if (p == c || p.Dead || !p.HostileTo(c)) continue;
                        Vector3 rel = FxMath.Flat(p.DrawPos - from);
                        float s = Vector3.Dot(rel, dir);
                        if (s < 0f || s > 14.9f || (rel - dir * s).magnitude > 1.5f) continue;
                        p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 22f, 0.4f, -1f, c));
                        if (!p.Dead) SlothArts.Knockback(p, dir, 2, c);
                    }
                    // Alone, it tears the corners of the mouth; a sibling beside them shares the load, as the triplets do.
                    bool shared = c.relations != null && GenRadial.RadialDistinctThingsAround(c.Position, map, 6f, true).OfType<Pawn>()
                        .Any(o => o != c && !o.Dead && Demihumans.Has(o, RZ_DemiDefOf.RZ_Beastfolk) && c.relations.DirectRelationExists(PawnRelationDefOf.Sibling, o));
                    if (!shared)
                    {
                        BodyPartRecord jaw = c.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def.defName == "Jaw");
                        c.TakeDamage(new DamageInfo(DamageDefOf.Cut, 5f, 0f, -1f, null, jaw));
                    }
                    if (FxManager.On)
                    {
                        // A roar: arcs of pressure rolling out one after another, widening as they go.
                        for (int k = 0; k < 4; k++)
                            FxManager.Add(map, new FxCrescentSlash { from = from, dir = dir, range = 14.9f, span = 1.6f + k * 0.5f, bulge = 1.3f, thickness = 0.35f, col = new Color(1f, 0.9f, 0.7f, 0.8f), life = 0.55f, delay = k * 0.09f, cutLine = false });
                    }
                    FxManager.Shake(1.5f);
                    break;
                }
            }
        }
    }

    // ───────────────────────── Moguro's crystal core ─────────────────────────

    public class CompProperties_GolemCore : CompProperties_UseEffect
    {
        public int golems = 3;
        public float rechargeDays = 5f;
        public CompProperties_GolemCore() => compClass = typeof(CompUseEffect_GolemCore);
    }

    /// <summary>A magic core like Moguro's: it shapes bronze golems out of the ground, and needs days to gather itself again.</summary>
    public class CompUseEffect_GolemCore : CompUseEffect
    {
        public CompProperties_GolemCore Props => (CompProperties_GolemCore)props;
        private int lastUsed = -9999999;

        private int Ready => lastUsed + (int)(Props.rechargeDays * GenDate.TicksPerDay);

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            int now = Find.TickManager.TicksGame;
            if (now < Ready) return "RZ_CoreRecharging".Translate((Ready - now).ToStringTicksToPeriod());
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn user)
        {
            base.DoEffect(user);
            Map map = user.Map;
            if (map == null || RZ_ArsenalDefOf.RZ_Golem == null) return;
            lastUsed = Find.TickManager.TicksGame;
            for (int i = 0; i < Props.golems; i++)
            {
                IntVec3 at = CellFinder.RandomClosewalkCellNear(user.Position, map, 4);
                Pawn g = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_ArsenalDefOf.RZ_Golem, user.Faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                g.Name = new NameSingle(g.kindDef.label, true);   // a numbered name, not none: other mods read it
                GenSpawn.Spawn(g, at, map);
                var body = (Hediff_GolemBody)(g.health.hediffSet.GetFirstHediff<Hediff_GolemBody>() ?? g.health.AddHediff(RZ_ArsenalDefOf.RZ_GolemBody));
                body.caster = user;
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxQuakeCracks { at = at.ToVector3Shifted(), radius = 1.8f, life = 1f });
                    FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(0.4f, 0.9f, 0.55f), radius = 1f, sparks = 14, smoke = new Color(0.45f, 0.4f, 0.3f, 0.6f) });
                }
            }
            FxManager.Shake(1.5f);
        }

        public override string CompInspectStringExtra()
        {
            int now = Find.TickManager.TicksGame;
            return now < Ready ? "RZ_CoreRecharging".Translate((Ready - now).ToStringTicksToPeriod()).ToString() : null;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastUsed, "lastUsed", -9999999);
        }
    }
}
