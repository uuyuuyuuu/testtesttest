using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The oni, and Ram and Rem. Oni blood: a stronger body, a horn that manifests in battle (strength, claws,
    // regeneration, a sense for the intent hidden in mana, and a ferocity that can take over), and the nose that smells
    // the Witch's miasma. A horn can be cut off, as Ram's was: the power stays locked behind "shackles" she can only
    // loosen at a price (blood, collapse), and the stump has to be filled with mana by a skilled mage every so often or
    // it storms. Twins share Synesthesia, and one can lend the other her horn. Ram's wind arts (cladding herself in
    // wind, blades hidden in the air, illusions from a flower's scent), the oni's Clairvoyance, Rem's blood frozen into
    // spikes, a morningstar, and Ram's wand.

    [DefOf]
    public static class RZ_OniDefOf
    {
        public static GeneDef RZ_Oni;
        public static HediffDef RZ_OniHorn;
        public static HediffDef RZ_HornSevered;
        public static HediffDef RZ_OniForm;
        public static HediffDef RZ_OniRecoil;
        public static HediffDef RZ_BorrowedHorn;
        public static HediffDef RZ_ManaCirculation;
        public static HediffDef RZ_WindClad;
        public static HediffDef RZ_FlowerIllusion;
        public static HediffDef RZ_Clairvoyance;
        public static AbilityDef RZ_ManifestHorn;
        public static AbilityDef RZ_Shackles;
        public static AbilityDef RZ_LendHorn;
        public static AbilityDef RZ_Clairvoyance_Art;
        public static ThingDef RZ_RamWand;
        static RZ_OniDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_OniDefOf));
    }

    public static class Oni
    {
        public static readonly Color HornGlow = new Color(1f, 0.92f, 0.85f);

        public static bool Is(Pawn p) => RZ_OniDefOf.RZ_Oni != null && p?.genes?.HasActiveGene(RZ_OniDefOf.RZ_Oni) == true;
        public static bool Severed(Pawn p) => p?.health?.hediffSet?.HasHediff(RZ_OniDefOf.RZ_HornSevered) == true;
        public static bool HornOut(Pawn p) => p?.health?.hediffSet != null && (p.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_OniHorn) || p.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_OniForm));

        /// <summary>An oni sibling: the twin who shares Synesthesia.</summary>
        public static Pawn Twin(Pawn p)
        {
            if (!Is(p) || p.relations == null) return null;
            return p.relations.RelatedPawns.FirstOrDefault(o => o != p && !o.Dead && Is(o) && p.relations.DirectRelationExists(PawnRelationDefOf.Sibling, o));
        }

        /// <summary>The horn's abilities in step with the body: manifest it if it's whole, loosen shackles if it's gone.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool oni = RZMod.Settings.oni && Is(p);
            bool sev = Severed(p);
            Set(p, RZ_OniDefOf.RZ_ManifestHorn, oni && !sev);
            Set(p, RZ_OniDefOf.RZ_Shackles, oni && sev);
            Set(p, RZ_OniDefOf.RZ_LendHorn, oni && !sev && Twin(p) != null && Severed(Twin(p)));
            Set(p, RZ_OniDefOf.RZ_Clairvoyance_Art, oni);
        }

        private static void Set(Pawn p, AbilityDef a, bool want)
        {
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>Someone with a severed horn has the stump filled with mana. A real master does it gently; anyone less leaves them drained.</summary>
        public static void Infuse(Pawn target, Pawn by)
        {
            Hediff_HornSevered h = target?.health?.hediffSet?.GetFirstHediff<Hediff_HornSevered>();
            if (h == null) return;
            h.lastInfused = Find.TickManager.TicksGame;
            h.Severity = 0.1f;
            Hediff_Gate g = ManaUtility.GateOf(by);
            bool master = g != null && (g.aptitude >= 4 || g.spirits.Count >= 4);
            if (!master)
            {
                if (target.needs?.rest != null) target.needs.rest.CurLevel = Mathf.Max(0f, target.needs.rest.CurLevel - 0.4f);
                Messages.Message("RZ_InfusedRough".Translate(target.Named("PAWN"), by.Named("BY")), target, MessageTypeDefOf.NeutralEvent, false);
            }
            else Messages.Message("RZ_InfusedWell".Translate(target.Named("PAWN"), by.Named("BY")), target, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>A heavy cut to the head while the horn is out can take it off, the way Faust took Ram's.</summary>
        public static void MaybeSever(Pawn p, DamageInfo dinfo)
        {
            if (!RZMod.Settings.hornSevering || !Is(p) || Severed(p) || !p.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_OniHorn)) return;
            if (dinfo.Def != DamageDefOf.Cut || dinfo.Amount < 15f || dinfo.HitPart == null || dinfo.HitPart.def != BodyPartDefOf.Head || !Rand.Chance(0.25f)) return;
            SeverHorn(p);
        }

        public static void SeverHorn(Pawn p)
        {
            Hediff horn = p.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_OniHorn);
            if (horn != null) p.health.RemoveHediff(horn);
            if (!Severed(p)) p.health.AddHediff(RZ_OniDefOf.RZ_HornSevered);
            Sync(p);
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_HornSeveredLabel".Translate(), "RZ_HornSeveredText".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
        }

        /// <summary>With the horn out, intent hidden in mana gives an attack away before it lands: a chance to slip a blow that came unseen.</summary>
        public static bool SenseIntent(Pawn victim, DamageInfo dinfo)
        {
            if (!HornOut(victim) || victim.Downed || dinfo.Def == null || !(dinfo.Def.isRanged || dinfo.Def.HasModExtension<MagicDamage>())) return false;
            if (!(dinfo.Instigator is Pawn a)) return false;
            // The more the attacker wants them dead, the clearer it reads.
            float chance = 0.12f + (a.InMentalState ? 0.1f : 0f) + (a.HostileTo(victim) ? 0.05f : 0f);
            if (!Rand.Chance(chance)) return false;
            if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_SensedIntent".Translate(), HornGlow, 1.6f);
            return true;
        }

        /// <summary>Wind cladding: every blow cuts with wind too; arrows and bullets fired through it fly harder.</summary>
        public static void WindHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn by) || by == victim || dinfo.Def == null || dinfo.Def.HasModExtension<MagicDamage>()) return;
            if (!by.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_WindClad)) return;
            if (dinfo.Def.isRanged) { dinfo.SetAmount(dinfo.Amount * 1.3f); return; }
            if (dinfo.Def.isExplosive) return;
            dinfo.SetAmount(dinfo.Amount + 6f);
        }

        /// <summary>Synesthesia: when one twin is close to death, the other feels it, wherever she is.</summary>
        public static void FeelTwin(Pawn victim)
        {
            if (!Is(victim) || victim.Dead || victim.health.summaryHealth.SummaryHealthPercent > 0.4f) return;
            Pawn twin = Twin(victim);
            if (twin == null || twin.needs?.mood?.thoughts?.memories == null) return;
            ThoughtDef pain = DefDatabase<ThoughtDef>.GetNamedSilentFail("RZ_TwinPain");
            if (pain == null || twin.needs.mood.thoughts.memories.GetFirstMemoryOfDef(pain) != null) return;
            twin.needs.mood.thoughts.memories.TryGainMemory(pain, victim);
            if (PawnUtility.ShouldSendNotificationAbout(twin)) Messages.Message("RZ_TwinFelt".Translate(twin.Named("PAWN"), victim.Named("TWIN")), twin, MessageTypeDefOf.NegativeEvent, false);
        }

        /// <summary>The flower at the heart of the illusion burns, and the illusion with it.</summary>
        public static void BurnFlower(Pawn victim, DamageInfo dinfo)
        {
            if (!IceMagic.IsHeat(dinfo.Def)) return;
            Hediff h = victim.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_FlowerIllusion);
            if (h != null) victim.health.RemoveHediff(h);
        }
    }

    /// <summary>
    /// An oni's horn, out: far stronger, claws for nails, wounds closing as they're made. The ferocity comes with it,
    /// and an oni who keeps it out too long (or is in a black mood) may lose themselves to it. Afterwards, the recoil.
    /// </summary>
    public class Hediff_OniHorn : HediffWithComps
    {
        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn == null || pawn.Dead) return;
            Hediff r = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_OniRecoil) ?? pawn.health.AddHediff(RZ_OniDefOf.RZ_OniRecoil);
            r.Severity = Mathf.Max(r.Severity, 0.25f);
            float mood = pawn.needs?.mood?.CurLevel ?? 0.5f;
            if (RZMod.Settings.oniFerocity && pawn.Spawned && !pawn.InMentalState && Rand.Chance(mood < 0.3f ? 0.25f : 0.06f))
                pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_OniFerocity".Translate(), true);
        }
    }

    /// <summary>
    /// A severed horn: the oni's power locked away and the urge to kill gone with it. The stump has to be filled with
    /// mana by a skilled mage every week or so; left too long, the mana storms out of it, tearing at everything around
    /// and at the oni herself.
    /// </summary>
    public class Hediff_HornSevered : HediffWithComps
    {
        public int lastInfused = -1;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead) return;
            if (lastInfused < 0) lastInfused = Find.TickManager.TicksGame;
            if (!RZMod.Settings.hornInfusion) { Severity = 0.1f; return; }
            float days = (Find.TickManager.TicksGame - lastInfused) / (float)GenDate.TicksPerDay;
            Severity = Mathf.Clamp(days / 10f, 0.1f, 1f);
            if (days < 8f || !pawn.Spawned || !Rand.Chance(0.15f)) return;
            // A mana storm: wind blades around her, and around her own stump.
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 3.9f, true).OfType<Pawn>().ToList())
                if (!p.Dead) p.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicWind, Rand.Range(4f, 8f), 0.2f, -1f, null));
            if (FxManager.On) FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = ManaUtility.ColorOf(ManaElement.Wind), radius = 3.9f, count = 3 });
            if (PawnUtility.ShouldSendNotificationAbout(pawn)) Messages.Message("RZ_ManaStorm".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent, false);
        }

        public override string LabelInBrackets => lastInfused < 0 ? null : "RZ_DaysSinceInfused".Translate(((Find.TickManager.TicksGame - lastInfused) / (float)GenDate.TicksPerDay).ToString("0.#"));

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastInfused, "lastInfused", -1);
        }
    }

    /// <summary>
    /// The oni form without a horn: loosening the "shackles" on her power, a tenth at a time. Every shackle costs blood
    /// from where the horn was, and when it ends she collapses. Connected to her twin's horn she can safely go to half;
    /// alone, three tenths is all her body will take.
    /// </summary>
    public class Hediff_OniForm : HediffWithComps
    {
        public int Shackles => Mathf.RoundToInt(Severity * 10f);

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn == null || pawn.Dead) return;
            bool lent = pawn.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_BorrowedHorn);
            Hediff r = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_OniRecoil) ?? pawn.health.AddHediff(RZ_OniDefOf.RZ_OniRecoil);
            r.Severity = Mathf.Min(1f, r.Severity + Shackles * (lent ? 0.1f : 0.2f));
        }
    }

    public enum OniArt { Horn, Shackles, LendHorn, Clairvoyance, WindClad, HiddenBlades, FlowerIllusion, BloodSpikes }

    public class CompProperties_OniArt : CompProperties_AbilityEffect
    {
        public OniArt art;
        public float radius = 2.9f;
        public CompProperties_OniArt() => compClass = typeof(CompAbilityEffect_OniArt);
    }

    public class CompAbilityEffect_OniArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_OniArt Props => (CompProperties_OniArt)props;

        public bool AISkip => Props.art == OniArt.LendHorn || Props.art == OniArt.Clairvoyance || Props.art == OniArt.HiddenBlades;

        /// <summary>Half her power with her twin's horn lent, or her contractor's Authority (Cor Leonis) beside her; alone, three tenths.</summary>
        private int MaxShackles(Pawn p)
        {
            if (p.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_BorrowedHorn)) return 5;
            Pawn b = BeatriceArts.Beside(p, 9.9f);
            return b != null && RBDComponent.IsHolder(b) ? 5 : 3;
        }

        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (Props.art == OniArt.Horn && p.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_OniHorn)) { reason = "RZ_HornAlreadyOut".Translate(); return true; }
            if (Props.art == OniArt.Shackles && p.health.hediffSet.GetFirstHediff<Hediff_OniForm>() is Hediff_OniForm f && f.Shackles >= MaxShackles(p)) { reason = "RZ_ShacklesLimit".Translate(); return true; }
            if (Props.art == OniArt.LendHorn && Oni.Twin(p) == null) { reason = "RZ_NoTwin".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            if (Props.art == OniArt.BloodSpikes && (t == null || t.health.hediffSet.BleedRateTotal <= 0.01f))
            {
                if (throwMessages) Messages.Message("RZ_BloodSpikesNeedsBlood".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (Props.art == OniArt.Clairvoyance && (t == null || t == parent.pawn || !Clairvoyable(t)))
            {
                if (throwMessages) Messages.Message("RZ_ClairvoyanceClosed".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        /// <summary>Anyone can be seen through, except someone of high standing (a prodigy, a Witch Factor) who keeps their heart closed, or anyone with their eyes shut.</summary>
        private bool Clairvoyable(Pawn t)
        {
            if (!t.Awake() || t.health.capacities.GetLevel(PawnCapacityDefOf.Sight) <= 0.05f) return false;
            bool high = (ManaUtility.GateOf(t)?.aptitude ?? 0) >= 4 || WitchFactorUtility.FactorsOf(t).Any();
            return !(high && (t.HostileTo(parent.pawn) || (t.relations?.OpinionOf(parent.pawn) ?? 0) < 20));
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == OniArt.HiddenBlades || Props.art == OniArt.FlowerIllusion || Props.art == OniArt.BloodSpikes) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case OniArt.Horn:
                    c.health.AddHediff(RZ_OniDefOf.RZ_OniHorn);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos + Vector3.forward * 0.4f, col = Oni.HornGlow, radius = 0.6f, sparks = 10 });
                    break;
                case OniArt.Shackles: Loosen(c); break;
                case OniArt.LendHorn: Lend(c); break;
                case OniArt.Clairvoyance: See(c, target.Pawn); break;
                case OniArt.WindClad:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_WindClad) ?? c.health.AddHediff(RZ_OniDefOf.RZ_WindClad);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = ManaUtility.ColorOf(ManaElement.Wind), radius = 1.4f, count = 2 });
                    break;
                }
                case OniArt.HiddenBlades: WindBladeTraps.Of(map)?.Set(c, target.Cell, Props.radius, GenDate.TicksPerHour * 4); break;
                case OniArt.FlowerIllusion: Illusion(c, map, target.Cell); break;
                case OniArt.BloodSpikes: Spikes(c, map, target.Pawn); break;
            }
        }

        private void Loosen(Pawn c)
        {
            var f = c.health.hediffSet.GetFirstHediff<Hediff_OniForm>();
            if (f == null) { f = (Hediff_OniForm)HediffMaker.MakeHediff(RZ_OniDefOf.RZ_OniForm, c); f.Severity = 0.1f; c.health.AddHediff(f); }
            else { f.Severity = Mathf.Min(0.5f, f.Severity + 0.1f); f.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks(); }
            // Blood from where the horn was, and up out of her.
            bool lent = c.health.hediffSet.HasHediff(RZ_OniDefOf.RZ_BorrowedHorn);
            HealthUtility.AdjustSeverity(c, HediffDefOf.BloodLoss, lent ? 0.03f : 0.07f);
            BodyPartRecord head = c.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Head);
            if (head != null && !lent) c.TakeDamage(new DamageInfo(DamageDefOf.Cut, 2f, 1f, -1f, null, head));
            if (c.Spawned)
            {
                MoteMaker.ThrowText(c.DrawPos, c.Map, "RZ_ShackleLoosened".Translate(f.Shackles), Oni.HornGlow, 1.8f);
                if (FxManager.On) FxManager.Add(c.Map, new FxBurst { at = c.DrawPos + Vector3.forward * 0.4f, col = new Color(1f, 0.4f, 0.4f), radius = 0.5f + 0.15f * f.Shackles, sparks = 6 + f.Shackles * 2 });
            }
        }

        /// <summary>Through Synesthesia, a twin can be the horn her sister lost, for a day. It throws her own mana out of balance: her legs barely answer.</summary>
        private static void Lend(Pawn c)
        {
            Pawn twin = Oni.Twin(c);
            if (twin == null) return;
            Hediff b = twin.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_BorrowedHorn) ?? twin.health.AddHediff(RZ_OniDefOf.RZ_BorrowedHorn);
            b.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            Hediff m = c.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_ManaCirculation) ?? c.health.AddHediff(RZ_OniDefOf.RZ_ManaCirculation);
            m.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            Messages.Message("RZ_HornLent".Translate(c.Named("PAWN"), twin.Named("TWIN")), twin, MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>Clairvoyance: see through someone else's eyes for a while. Blood tears from one eye, shaking legs, and no guard while it lasts.</summary>
        private void See(Pawn c, Pawn t)
        {
            Map map = t.MapHeld;
            if (map == null) return;
            foreach (IntVec3 x in GenRadial.RadialCellsAround(t.PositionHeld, 13.9f, true))
                if (x.InBounds(map)) map.fogGrid.Unfog(x);
            c.stances?.stunner?.StunFor(240, null, false, false, false);
            Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_Clairvoyance) ?? c.health.AddHediff(RZ_OniDefOf.RZ_Clairvoyance);
            h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            HealthUtility.AdjustSeverity(c, HediffDefOf.BloodLoss, 0.03f);
            Messages.Message("RZ_ClairvoyanceSees".Translate(c.Named("PAWN"), t.Named("TARGET")), t, MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>A hallucinatory scent carried on the wind: everyone it reaches sees things that aren't there. Each illusion has a flower in it; burn the flower, and it ends.</summary>
        private void Illusion(Pawn c, Map map, IntVec3 at)
        {
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, Props.radius, true).OfType<Pawn>().ToList())
            {
                if (p.Dead || !p.HostileTo(c) || !p.RaceProps.IsFlesh) continue;
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_FlowerIllusion) ?? p.health.AddHediff(RZ_OniDefOf.RZ_FlowerIllusion);
                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            }
            if (FxManager.On) FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = Props.radius, col = new Color(0.95f, 0.75f, 0.9f, 0.45f), glow = true, life = 3f });
        }

        /// <summary>Rem's trick: freeze the blood pouring out of an enemy into spikes, and impale whoever is around them.</summary>
        private void Spikes(Pawn c, Map map, Pawn t)
        {
            float amp = SpellAmp.For(c);
            t.TakeDamage(new DamageInfo(DamageDefOf.Stab, 10f * amp, 0.4f, -1f, c));
            foreach (Pawn p in IceMagic.HostilesNear(c, t.Position, Props.radius))
            {
                if (p == t || p.Dead) continue;
                p.TakeDamage(new DamageInfo(DamageDefOf.Stab, 12f * amp, 0.4f, -1f, c));
                IceMagic.Chill(p, 0.15f);
            }
            if (FxManager.On)
                for (int k = 0; k < 8; k++)
                {
                    Vector3 d = FxMath.Dir(k * 45f + Rand.Range(-15f, 15f));
                    FxManager.Add(map, new FxIcePillar { at = t.DrawPos + d * Rand.Range(0.3f, Props.radius * 0.8f), height = Rand.Range(0.6f, 1.1f), width = 0.22f, life = 0.9f, delay = k * 0.03f });
                }
        }
    }

    /// <summary>Ram's copy of Gluttony's trick: blades of wind fixed in the air, invisible, cutting whoever walks into them.</summary>
    public class WindBladeTraps : MapComponent
    {
        private class Trap { public Pawn caster; public IntVec3 center; public float radius; public int until; public Faction faction; }
        private readonly List<Trap> traps = new List<Trap>();

        public WindBladeTraps(Map map) : base(map) { }
        public static WindBladeTraps Of(Map map) => map?.GetComponent<WindBladeTraps>();

        public void Set(Pawn c, IntVec3 at, float radius, int ticks) =>
            traps.Add(new Trap { caster = c, center = at, radius = radius, until = Find.TickManager.TicksGame + ticks, faction = c.Faction });

        public override void MapComponentTick()
        {
            if (traps.Count == 0 || Find.TickManager.TicksGame % 20 != 0) return;
            traps.RemoveAll(t => Find.TickManager.TicksGame > t.until);
            foreach (Trap t in traps)
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(t.center, map, t.radius, true).OfType<Pawn>().ToList())
                {
                    if (p.Dead || p.Faction == null || t.faction == null || !p.Faction.HostileTo(t.faction) || !p.pather.MovingNow) continue;
                    p.TakeDamage(new DamageInfo(DamageDefOf.Cut, Rand.Range(7f, 11f), 0.4f, -1f, t.caster));
                    if (FxManager.On) FxManager.Add(map, new FxSlash { at = p.DrawPos, dir = FxMath.Dir(Rand.Range(0f, 360f)), col = ManaUtility.ColorOf(ManaElement.Wind), radius = 0.6f, arc = 120f, life = 0.25f });
                }
        }

        /// <summary>The player sees where their own blades hang (faintly); nobody else does.</summary>
        public void DrawFor(FxDraw d, float clock)
        {
            foreach (Trap t in traps)
            {
                if (t.faction != Faction.OfPlayerSilentFail) continue;
                d.Band(FxMats.GlowStrip, new Color(0.7f, 1f, 0.8f, 0.18f), t.center.ToVector3Shifted(), t.radius, 0.06f, clock * 10f, 40, 1f, d.Ground + 0.001f);
            }
        }
    }

    public static class OniFx
    {
        /// <summary>The horn: a white horn of light on the brow, and around an oni with shackles loosened, a red haze.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_OniDefOf.RZ_OniHorn == null || !p.RaceProps.Humanlike) return;
            HediffSet set = p.health.hediffSet;
            bool horn = set.HasHediff(RZ_OniDefOf.RZ_OniHorn);
            Hediff form = set.GetFirstHediffOfDef(RZ_OniDefOf.RZ_OniForm);
            if (horn || form != null)
            {
                Vector3 brow = p.DrawPos + Vector3.forward * (p.Rotation == Rot4.North ? 0.42f : 0.5f);
                float pulse = 0.8f + 0.2f * Mathf.Sin(clock * 5f);
                d.Sprite(FxMats.Glow, FxMath.A(Oni.HornGlow, 0.7f * pulse), brow + Vector3.forward * 0.1f, 0.45f, 0f, 0.0041f);
                if (horn) IceShapes.Tri(d, FxMats.ShadeHard, new Color(0.97f, 0.95f, 0.9f, 0.95f), brow + Vector3.right * 0.045f, brow - Vector3.right * 0.045f, brow + Vector3.forward * 0.22f, 0.0042f);
                if (form != null)
                {
                    float s = form.Severity * 2f;
                    d.Sprite(FxMats.Puff, new Color(0.8f, 0.15f, 0.15f, 0.25f * s), p.DrawPos, 1.6f + s, clock * 30f, 0.0025f);
                }
            }
            if (set.HasHediff(RZ_OniDefOf.RZ_WindClad) && !d.Light)
                for (int k = 0; k < 4; k++)
                {
                    float a = clock * 300f + k * 90f;
                    d.Quad(FxMats.Streak, new Color(0.7f, 1f, 0.8f, 0.55f), p.DrawPos + FxMath.Dir(a) * 0.55f, 0.05f, 0.5f, a + 90f, 0.003f);
                }
        }
    }

    /// <summary>The oni can smell the Witch's miasma: on her cultists, on Witch Factor bearers, on someone she keeps sending back.</summary>
    public class ThoughtWorker_WitchScent : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!RZMod.Settings.oni || !Oni.Is(p) || Oni.Severed(p) || other == p) return false;
            bool reeks = RBDComponent.IsHolder(other) || WitchFactorUtility.FactorsOf(other).Any() ||
                         (RZ_CultDefOf.RZ_CultFervour != null && other.health.hediffSet.HasHediff(RZ_CultDefOf.RZ_CultFervour));
            return reeks;
        }
    }

    /// <summary>Ram's wand, made from her own horn: it channels mana so magic costs her less.</summary>
    public static class RamWand
    {
        public static bool Holds(Pawn p) => RZ_OniDefOf.RZ_RamWand != null && p?.equipment?.Primary?.def == RZ_OniDefOf.RZ_RamWand;
    }
}
