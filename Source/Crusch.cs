using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Crusch Karsten, the Valkyrie. Wind Reading (one holder in the world: she sees the wind people give off, so lies,
    // intent and hidden things are plain to her, and it sharpens her swordsmanship), One Blow, One Hundred Felled (an
    // invisible blade of wind that cuts whatever she can see, stronger the closer it is, or let loose in every
    // direction), and the Dragon Eye that came after the Dragon's Blood curse was lifted: she sees the smallest
    // movements and the formulas of magic forming, can cut a spell before it's a spell, and can strike the "dead spot"
    // of a technique to erase it. It exhausts her. And the curse leaves the body starving when it finally goes.

    [DefOf]
    public static class RZ_CruschDefOf
    {
        public static HediffDef RZ_DragonEye;
        public static HediffDef RZ_DragonEyeOpen;
        public static HediffDef RZ_CurseAftermath;
        public static HediffDef RZ_CurseThrob;
        public static HediffDef RZ_WindRead;
        public static AbilityDef RZ_OpenDragonEye;
        public static AbilityDef RZ_DeadSpot;
        public static AbilityDef RZ_TakeTheCurse;
        static RZ_CruschDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CruschDefOf));
    }

    public static class Crusch
    {
        public static readonly Color Wind = new Color(0.72f, 1f, 0.8f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.3f);

        public static bool HasEye(Pawn p) => p?.health?.hediffSet?.HasHediff(RZ_CruschDefOf.RZ_DragonEye) == true;
        public static bool EyeOpen(Pawn p) => p?.health?.hediffSet?.HasHediff(RZ_CruschDefOf.RZ_DragonEyeOpen) == true;
        public static bool WindReader(Pawn p) => DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_WindReading);

        public static bool Cursed(Pawn p) => RZ_LustDefOf.RZ_DragonBloodCurse != null && p?.health?.hediffSet != null &&
            (p.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonBloodCurse) || p.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonBlooded));

        /// <summary>Keep the eye's and the curse's abilities in step with the body.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            Set(p, RZ_CruschDefOf.RZ_OpenDragonEye, HasEye(p));
            Set(p, RZ_CruschDefOf.RZ_DeadSpot, HasEye(p));
            Set(p, RZ_CruschDefOf.RZ_TakeTheCurse, RZMod.Settings.curseSharing && Cursed(p));
        }

        private static void Set(Pawn p, AbilityDef a, bool want)
        {
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>After the curse goes, the left eye it ate into comes back golden and slit-pupilled: a dragon's.</summary>
        public static void AwakenEye(Pawn p, bool letter)
        {
            if (p == null || p.Dead || HasEye(p)) return;
            BodyPartDef eyeDef = DefDatabase<BodyPartDef>.GetNamedSilentFail("Eye");
            List<BodyPartRecord> eyes = p.health.hediffSet.GetNotMissingParts().Where(x => x.def == eyeDef).ToList();
            BodyPartRecord eye = eyes.FirstOrDefault(x => x.Label.ToLowerInvariant().Contains("left")) ?? eyes.FirstOrDefault();
            p.health.AddHediff(RZ_CruschDefOf.RZ_DragonEye, eye);
            Sync(p);
            if (letter && PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_DragonEyeLabel".Translate(), "RZ_DragonEyeAwakened".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        /// <summary>
        /// The eye sees things as they really are: enemies hidden by magic or a robe show, and illusions on the holder
        /// fall away. It can't see what has no form at all (Sloth's hands stay unseen).
        /// </summary>
        public static void Unveil(Pawn p, float radius)
        {
            if (!p.Spawned) return;
            Hediff own = RZ_MagicDefOf.RZ_BanisherIllusion != null ? p.health.hediffSet.GetFirstHediffOfDef(RZ_MagicDefOf.RZ_BanisherIllusion) : null;
            if (own != null) p.health.RemoveHediff(own);
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(p.Position, p.Map, radius, true).OfType<Pawn>())
            {
                if (o.Dead || !o.HostileTo(p)) continue;
                foreach (HediffDef d in new[] { RZ_MagicDefOf.RZ_Camouflage, RZ_IceDefOf.RZ_RecognitionObstructed, RZ_DPDefOf.RZ_DP_Concealed })
                {
                    Hediff h = d != null ? o.health.hediffSet.GetFirstHediffOfDef(d) : null;
                    if (h == null) continue;
                    o.health.RemoveHediff(h);
                    MoteMaker.ThrowText(o.DrawPos, o.Map, "RZ_DragonEyeSees".Translate(), Gold, 2f);
                }
            }
        }

        /// <summary>
        /// With the eye open and a blade in hand, a spell can be cut before it becomes a spell: the formula is struck
        /// apart. Only magic: an Authority isn't a formula.
        /// </summary>
        public static bool CutFormula(Pawn victim, DamageInfo dinfo)
        {
            if (dinfo.Def == null || !dinfo.Def.HasModExtension<MagicDamage>() || !EyeOpen(victim) || victim.Downed) return false;
            ThingWithComps w = victim.equipment?.Primary;
            if (w == null || !w.def.IsMeleeWeapon || !Rand.Chance(0.6f)) return false;
            if (victim.Spawned)
            {
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_FormulaCut".Translate(), Gold, 1.8f);
                if (FxManager.On)
                {
                    Vector3 dir = dinfo.Instigator != null && dinfo.Instigator.Spawned ? (dinfo.Instigator.DrawPos - victim.DrawPos).normalized : FxMath.Dir(Rand.Range(0f, 360f));
                    FxManager.Add(victim.Map, new FxSlash { at = victim.DrawPos + dir * 0.6f, dir = dir, col = Gold, radius = 0.9f, arc = 120f, life = 0.3f });
                }
            }
            DivineProtections.Burden(victim, 0.03f, DPBurden.Body);
            return true;
        }

        public static void Exhaust(Pawn p, float burden)
        {
            DivineProtections.Burden(p, burden, DPBurden.Body);
            if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Max(0f, p.needs.rest.CurLevel - 0.15f);
            // Pushed past the limit, she passes out.
            Hediff b = p.health.hediffSet.GetFirstHediffOfDef(RZ_DPDefOf.RZ_BurdenBody);
            if (b != null && b.Severity >= 0.95f && !p.health.hediffSet.HasHediff(HediffDefOf.Anesthetic))
            {
                p.health.AddHediff(HediffDefOf.Anesthetic);
                if (PawnUtility.ShouldSendNotificationAbout(p)) Messages.Message("RZ_DragonEyeFaint".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeHealthEvent, false);
            }
        }
    }

    /// <summary>
    /// The Dragon's Blood curse, keeping track of how bad it got. Endured long enough to go deep (it reached the
    /// bedridden stage), its removal leaves a dragon's eye behind, and a body that remembers starving.
    /// </summary>
    public class Hediff_DragonBloodCurse : HediffWithComps
    {
        public float peak;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta)) peak = Mathf.Max(peak, Severity);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn == null || pawn.Dead) return;
            peak = Mathf.Max(peak, Severity);
            if (peak < 0.5f) return;
            if (RZ_CruschDefOf.RZ_CurseAftermath != null) pawn.health.AddHediff(RZ_CruschDefOf.RZ_CurseAftermath);
            if (RZMod.Settings.dragonEyeAwakening) Crusch.AwakenEye(pawn, true);
            Crusch.Sync(pawn);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref peak, "peak");
        }
    }

    /// <summary>The eye open: every small movement seen, and the formulas of magic as they form. Closing it costs.</summary>
    public class Hediff_DragonEyeOpen : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(30, delta)) Crusch.Unveil(pawn, 14.9f);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn != null && !pawn.Dead) Crusch.Exhaust(pawn, 0.25f);
        }
    }

    public enum CruschArt { OpenEye, DeadSpot, ReadWind, TakeCurse }

    public class CompProperties_CruschArt : CompProperties_DP
    {
        public CruschArt art;
        public CompProperties_CruschArt() => compClass = typeof(CompAbilityEffect_CruschArt);
    }

    public class CompAbilityEffect_CruschArt : CompAbilityEffect_DP, IAIGuard
    {
        public CompProperties_CruschArt Props => (CompProperties_CruschArt)props;

        public bool AISkip => Props.art == CruschArt.ReadWind || Props.art == CruschArt.TakeCurse;

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.art == CruschArt.DeadSpot && !Crusch.EyeOpen(parent.pawn)) { reason = "RZ_DeadSpotNeedsEye".Translate(); return true; }
            if (Props.art == CruschArt.OpenEye && Crusch.EyeOpen(parent.pawn)) { reason = "RZ_DragonEyeAlreadyOpen".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            if (Props.art == CruschArt.ReadWind && (t == null || t == parent.pawn || !t.RaceProps.Humanlike || t.Dead)) return false;
            if (Props.art == CruschArt.TakeCurse && (t == null || t == parent.pawn || t.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_DragonBloodCurse) == null))
            {
                if (throwMessages) Messages.Message("RZ_TakeCurseNeedsCurse".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == CruschArt.DeadSpot) GenDraw.DrawRadiusRing(target.Cell, 2.9f);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            switch (Props.art)
            {
                case CruschArt.OpenEye:
                    c.health.AddHediff(RZ_CruschDefOf.RZ_DragonEyeOpen);
                    Crusch.Unveil(c, 14.9f);
                    if (c.Spawned && FxManager.On) FxManager.Add(c.Map, new FxBurst { at = c.DrawPos + Vector3.forward * 0.3f, col = Crusch.Gold, radius = 0.5f, sparks = 8 });
                    break;
                case CruschArt.DeadSpot: DeadSpot(c, target); break;
                case CruschArt.ReadWind: ReadWind(c, target.Pawn); break;
                case CruschArt.TakeCurse: TakeCurse(c, target.Pawn); break;
            }
        }

        /// <summary>
        /// Strike the dead spot of a technique and it simply stops: fire goes out, a barrier or a field of ice falls
        /// apart, a spell being cast comes undone, magic holding a person is cut away. Not an Authority, and not an
        /// explosion made by other means.
        /// </summary>
        internal static void DeadSpot(Pawn c, LocalTargetInfo target)
        {
            Map map = c.Map;
            if (map == null) return;
            IntVec3 cell = target.Cell;
            IceMagic.PutOutFires(map, cell, 2.9f);
            IceFields.Of(map)?.Dispel(cell);
            MagicBarriers.Of(map)?.Dispel(cell);
            Pawn t = target.Pawn;
            if (t != null)
            {
                bool foe = t.HostileTo(c);
                // A spell still forming comes apart.
                if (foe && t.stances?.curStance is Stance_Warmup w && w.verb is Verb_CastAbility) t.stances.CancelBusyStanceSoft();
                var undo = foe
                    ? new[] { RZ_IceDefOf.RZ_HumaVeil, RZ_MagicDefOf.RZ_Camouflage, RZ_MagicDefOf.RZ_Nect, RZ_MagicDefOf.RZ_Flow, RZ_IceDefOf.RZ_RecognitionObstructed, DefDatabase<HediffDef>.GetNamedSilentFail("RZ_YangBlessing") }
                    : new[] { RZ_IceDefOf.RZ_FrozenSolid, RZ_IceDefOf.RZ_Freezing, RZ_IceDefOf.RZ_IceFlower, RZ_MagicDefOf.RZ_Chilled, RZ_MagicDefOf.RZ_OlShamakSeal, RZ_MagicDefOf.RZ_DarknessSleep, RZ_SpiritsDefOf.RZ_Possessed };
                foreach (HediffDef d in undo)
                {
                    if (d == null) continue;
                    foreach (Hediff h in t.health.hediffSet.hediffs.Where(h => h.def == d).ToList()) t.health.RemoveHediff(h);
                }
            }
            if (FxManager.On)
            {
                Vector3 at = target.HasThing ? target.Thing.DrawPos : cell.ToVector3Shifted();
                FxManager.Add(map, new FxDeadSpot { at = at });
            }
        }

        /// <summary>
        /// Read the wind someone gives off: what they really feel, whether they're hiding something. A prisoner read
        /// this way has nowhere to hide, and their resistance gives a little.
        /// </summary>
        private static void ReadWind(Pawn c, Pawn t)
        {
            float mood = t.needs?.mood?.CurLevel ?? 0.5f;
            int opinion = t.relations?.OpinionOf(c) ?? 0;
            bool factor = WitchFactorUtility.FactorsOf(t).Any();
            string feel = factor ? "RZ_Wind_Black".Translate() : mood < 0.25f ? "RZ_Wind_Storm".Translate() : mood < 0.45f ? "RZ_Wind_Grey".Translate() : mood < 0.7f ? "RZ_Wind_Calm".Translate() : "RZ_Wind_Warm".Translate();
            string toward = opinion <= -20 ? "RZ_Wind_Hostile".Translate() : opinion >= 20 ? "RZ_Wind_Friendly".Translate() : "RZ_Wind_Neutral".Translate();
            var sb = new System.Text.StringBuilder();
            sb.Append("RZ_WindReadResult".Translate(c.Named("READER"), t.Named("PAWN"), feel, toward));
            if (t.InMentalState) sb.Append(" ").Append("RZ_Wind_Mental".Translate(t.MentalStateDef.label));
            if (t.IsPrisonerOfColony && t.guest != null && !t.health.hediffSet.HasHediff(RZ_CruschDefOf.RZ_WindRead))
            {
                float drop = Mathf.Min(t.guest.resistance, 3f);
                t.guest.resistance -= drop;
                t.health.AddHediff(RZ_CruschDefOf.RZ_WindRead);
                if (drop > 0f) sb.Append(" ").Append("RZ_Wind_Prisoner".Translate(drop.ToString("0.#")));
            }
            Find.LetterStack.ReceiveLetter("RZ_WindReadLabel".Translate(t.LabelShort), sb.ToString(), LetterDefOf.NeutralEvent, t);
            if (t.Spawned && FxManager.On)
            {
                Color col = factor ? new Color(0.15f, 0.08f, 0.2f) : Color.Lerp(new Color(0.55f, 0.6f, 0.75f), new Color(0.75f, 1f, 0.7f), mood);
                FxManager.Add(t.Map, new FxAura { pawn = t, col = col, size = 1.2f, motes = 14, life = 2.5f });
            }
        }

        /// <summary>
        /// Someone carrying the same cursed blood can draw it out of another. It costs them about ten times what it
        /// takes away.
        /// </summary>
        private static void TakeCurse(Pawn c, Pawn t)
        {
            Hediff theirs = t.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_DragonBloodCurse);
            if (theirs == null) return;
            const float take = 0.06f;
            theirs.Severity -= take;
            Hediff mine = c.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_DragonBloodCurse);
            if (mine != null) mine.Severity += take * 6f;
            else
            {
                Hediff throb = c.health.hediffSet.GetFirstHediffOfDef(RZ_CruschDefOf.RZ_CurseThrob) ?? c.health.AddHediff(RZ_CruschDefOf.RZ_CurseThrob);
                throb.Severity = Mathf.Min(1f, throb.Severity + 0.35f);
                throb.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            }
            if (c.Spawned && FxManager.On) FxManager.Add(c.Map, new FxBeam { from = FxAnchor.Of(t), to = FxAnchor.Of(c), col = new Color(0.25f, 0.05f, 0.12f), width = 0.2f, life = 1f });
        }
    }

    // ───────────────────────── One Blow, One Hundred Felled ─────────────────────────

    public class CompProperties_HundredFelled : CompProperties_AbilityEffect
    {
        public bool gale;            // let loose in every direction instead of at one target
        public float damage = 40f;
        public float radius = 5.9f;
        public CompProperties_HundredFelled() => compClass = typeof(CompAbilityEffect_HundredFelled);
    }

    /// <summary>
    /// An invisible blade of wind, read and shaped by Wind Reading, that cuts whatever the caster can see. It loses
    /// strength with distance, and is at its most terrible up close and indoors. It needs no sword: a bare hand will do.
    /// Let loose in every direction, it throws everyone nearby off their feet and into whatever is behind them.
    /// </summary>
    public class CompAbilityEffect_HundredFelled : CompAbilityEffect
    {
        public new CompProperties_HundredFelled Props => (CompProperties_HundredFelled)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.gale) GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);
        }

        public override string ExtraTooltipPart()
        {
            if (Props.gale) return null;
            return "RZ_HundredFelledTip".Translate();
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            float amp = SpellAmp.For(c) * (c.Position.Roofed(map) ? 1.25f : 1f);
            if (c.equipment?.Primary != null && c.equipment.Primary.def.IsMeleeWeapon) amp *= 1.15f;
            if (Props.gale) { Gale(c, map, amp); return; }
            Thing t = target.Thing;
            if (t == null) return;
            float range = Mathf.Max(1f, parent.verb.verbProps.range);
            float dist = c.Position.DistanceTo(t.Position);
            float f = Mathf.Lerp(1.6f, 0.35f, Mathf.Clamp01(dist / range));
            float dmg = Props.damage * f * amp;
            Vector3 dir = (t.DrawPos - c.DrawPos).normalized;
            if (t is Pawn p)
            {
                p.TakeDamage(new DamageInfo(DamageDefOf.Cut, dmg, 0.7f, Vector3.SignedAngle(Vector3.forward, dir, Vector3.up), c));
                if (!p.Dead) p.TakeDamage(new DamageInfo(DamageDefOf.Cut, dmg * 0.4f, 0.7f, -1f, c));
                // Even a creature the size of the White Whale goes over.
                if (!p.Dead && p.BodySize >= 3f) p.stances?.stunner?.StunFor(Mathf.RoundToInt(150 * f), c, true, true, false);
            }
            else if (t.def.useHitPoints) t.TakeDamage(new DamageInfo(DamageDefOf.Cut, dmg * 2f, 0.7f, -1f, c));
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWindBlade { from = c.DrawPos, to = t.DrawPos, life = 0.5f });
                FxManager.Add(map, new FxSlash { at = t.DrawPos, dir = FxMath.Perp(dir), col = Crusch.Wind, radius = 0.8f + 0.5f * f, arc = 160f, life = 0.35f });
            }
        }

        private void Gale(Pawn c, Map map, float amp)
        {
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, Props.radius, true).OfType<Pawn>().ToList())
            {
                if (p == c || p.Dead || !p.HostileTo(c)) continue;
                Vector3 dir = p.DrawPos - c.DrawPos;
                if (dir.sqrMagnitude < 0.01f) dir = FxMath.Dir(Rand.Range(0f, 360f));
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Props.damage * 0.25f * amp, 0.2f, -1f, c));
                if (p.Dead) continue;
                SlothArts.Knockback(p, dir, 4, c, 25f);
                p.stances?.stunner?.StunFor(240, c, true, true, false);
            }
            FxManager.Shake(1.5f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = c.DrawPos, col = Crusch.Wind, radius = Props.radius, count = 3 });
                FxManager.Add(map, new FxBurst { at = c.DrawPos, col = Crusch.Wind, radius = Props.radius * 0.5f, sparks = 30, smoke = new Color(0.8f, 0.9f, 0.85f, 0.25f) });
            }
        }
    }

    // ───────────────────────── Updraft ─────────────────────────

    public class CompProperties_Updraft : CompProperties_AbilityEffect
    {
        public CompProperties_Updraft() => compClass = typeof(CompAbilityEffect_Updraft);
    }

    /// <summary>A gentle updraft: an ally (fallen, or just in the wrong place) is carried to your side; an enemy is lifted and dropped.</summary>
    public class CompAbilityEffect_Updraft : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            if (t == null || c.Map == null || t.Map != c.Map) return;
            if (FxManager.On) FxManager.Add(c.Map, new FxWaves { at = t.DrawPos, col = Crusch.Wind, radius = 1.6f, count = 2 });
            if (t.HostileTo(c))
            {
                t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 5f, 0f, -1f, c));
                if (t.Dead) return;
                SlothArts.Knockback(t, t.DrawPos - c.DrawPos, 3, c);
                t.stances?.stunner?.StunFor(120, c, true, true, false);
                return;
            }
            IntVec3 to = CellFinder.StandableCellNear(c.Position, c.Map, 1.9f, x => x != c.Position && x.GetFirstPawn(c.Map) == null);
            if (!to.IsValid) return;
            t.Position = to;
            t.Notify_Teleported(true, false);
            if (FxManager.On) FxManager.Add(c.Map, new FxWaves { at = to.ToVector3Shifted(), col = Crusch.Wind, radius = 1.2f, count = 1 });
        }
    }

    // ───────────────────────── Effects ─────────────────────────

    /// <summary>The blade itself is invisible: only a faint ripple in the air along its path, gone in an instant.</summary>
    public class FxWindBlade : FxEffect
    {
        public Vector3 from, to;
        private static readonly List<Vector3> pts = new List<Vector3>(2);
        private static readonly List<float> w = new List<float>(2);

        public override void Draw(FxDraw d, float age)
        {
            float t = Mathf.Clamp01(age / 0.08f), fade = 1f - Mathf.Clamp01(age / life);
            pts.Clear(); w.Clear();
            pts.Add(from); pts.Add(Vector3.Lerp(from, to, t));
            w.Add(0.05f * fade); w.Add(0.12f * fade);
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Crusch.Wind, 0.22f * fade), pts, w, 0.2f, 0.8f, 0.003f);
            d.Ribbon(FxMats.StreakShade, new Color(1f, 1f, 1f, 0.12f * fade), pts, w, 0f, 1f, 0.0029f);
        }
    }

    /// <summary>The dead spot: a pinpoint of gold, then everything around it collapses inward and is gone.</summary>
    public class FxDeadSpot : FxEffect
    {
        public Vector3 at;
        public FxDeadSpot() { life = 0.7f; }

        public override void Draw(FxDraw d, float age)
        {
            float t = age / life;
            d.Sprite(FxMats.Ring, FxMath.A(Crusch.Gold, 1f - t), at, Mathf.Lerp(3.2f, 0.2f, FxMath.OutCubic(t)), 0f, 0.003f);
            d.Sprite(FxMats.Glow, FxMath.A(Color.white, FxMath.Pulse(t, 0f, 0.5f)), at, 0.5f, 0f, 0.0032f);
            d.Quad(FxMats.Streak, FxMath.A(Crusch.Gold, FxMath.Pulse(t, 0.3f, 0.8f)), at, 0.06f, 2.4f, 45f, 0.0031f);
        }
    }

    public static class CruschFx
    {
        /// <summary>The Dragon Eye: a golden slit glowing in the left eye, brighter while it's open.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_CruschDefOf.RZ_DragonEye == null || !p.RaceProps.Humanlike || p.Rotation == Rot4.North) return;
            bool open = Crusch.EyeOpen(p);
            if (!open && !Crusch.HasEye(p)) return;
            Vector3 head = p.DrawPos + Vector3.forward * 0.3f;
            // Her left eye is on the viewer's right from the front; in profile only one eye shows.
            Vector3 eye = p.Rotation == Rot4.South ? head + Vector3.right * 0.075f : head + Vector3.right * (p.Rotation == Rot4.East ? 0.1f : -0.1f);
            float a = open ? 0.85f + 0.15f * Mathf.Sin(clock * 6f) : 0.35f;
            d.Sprite(FxMats.Glow, FxMath.A(Crusch.Gold, a), eye, open ? 0.22f : 0.12f, 0f, 0.004f);
            d.Quad(FxMats.Streak, FxMath.A(new Color(0.25f, 0.1f, 0f), a), eye, 0.012f, 0.06f, 0f, 0.0041f);
            if (!open || d.Light) return;
            for (int k = 0; k < 3; k++)
            {
                float ph = Mathf.Repeat(clock * 0.8f + k / 3f, 1f);
                d.Sprite(FxMats.Ring, FxMath.A(Crusch.Gold, 0.35f * (1f - ph)), p.DrawPos, 1f + 2.5f * ph, 0f, 0.0025f);
            }
        }
    }
}
