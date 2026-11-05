using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_AspectDefOf
    {
        public static HediffDef RZ_Famine;
        public static HediffDef RZ_Apastia;
        public static HediffDef RZ_OvereatingBite;
        public static HediffDef RZ_DevotedGuard;
        public static ThoughtDef RZ_OvereatingLost;
        public static AbilityDef RZ_LunarEclipse;
        public static AbilityDef RZ_SolarEclipse;
        static RZ_AspectDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_AspectDefOf));
    }

    // ═════════════════════════ Devourer (the Witch's own Gluttony) ═════════════════════════

    public class CompProperties_Devour : CompProperties_AbilityEffect
    {
        public float humanDamage = 30f;
        public float beastDamage = 80f;
        public float armorPenetration = 0.6f;
        public float heal = 20f;
        public float strain = 0.2f;
        public CompProperties_Devour() => compClass = typeof(CompAbilityEffect_Devour);
    }

    /// <summary>
    /// One bite out of anything: people, beasts, machines, entities, corpses. Non-people die easily and are eaten whole;
    /// the bigger they are, the bigger the bite. The bearer is fed and mends a little.
    /// </summary>
    public class CompAbilityEffect_Devour : CompAbilityEffect
    {
        public new CompProperties_Devour Props => (CompProperties_Devour)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            bool ok = target.Thing is Corpse || (target.Pawn != null && target.Pawn != parent.pawn && !target.Pawn.Dead);
            if (!ok && throwMessages) Messages.Message("RZ_InvalidTarget".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn eater = parent.pawn;
            Gene_WitchFactor gene = GluttonyUtility.GluttonyGene(eater);
            GluttonyUtility.TryFavouriteMeal(eater, (target.Thing as Corpse)?.InnerPawn ?? target.Pawn, strangeMeal: true);
            if (target.Thing is Corpse corpse)
            {
                if (corpse.InnerPawn.RaceProps.Humanlike) GluttonyUtility.Capture(corpse.InnerPawn, eater, false, true, 0.6f);
                Splatter(corpse.Position, corpse.Map);
                corpse.Destroy();
            }
            else
            {
                Pawn v = target.Pawn;
                Splatter(v.Position, v.Map);
                if (v.RaceProps.Humanlike)
                    v.TakeDamage(new DamageInfo(DamageDefOf.Bite, Props.humanDamage, Props.armorPenetration, -1f, eater));
                else
                {
                    float dmg = Props.beastDamage * Mathf.Max(1f, v.BodySize / 2f);
                    v.TakeDamage(new DamageInfo(DamageDefOf.Bite, dmg, 1f, -1f, eater));
                    if (v.Dead) v.Corpse?.Destroy();   // eaten whole
                }
            }
            GluttonyUtility.Feed(eater, 1f);
            foreach (Hediff_Injury inj in eater.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).Take(3).ToList())
                inj.Heal(Props.heal / 3f);
            WitchFactorUtility.AddStrain(eater, Props.strain, gene?.def);
        }

        private static void Splatter(IntVec3 c, Map map)
        {
            if (map == null) return;
            for (int i = 0; i < 4; i++) FleckMaker.ThrowDustPuffThick(c.ToVector3Shifted(), map, Rand.Range(1f, 1.8f), new Color(0.45f, 0.08f, 0.1f));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_MagicEye : CompProperties_AbilityEffect
    {
        public HediffDef hediff;
        public float strain = 0.12f;
        public bool binge;   // Famine: force a food binge on people
        public CompProperties_MagicEye() => compClass = typeof(CompAbilityEffect_MagicEye);
    }

    /// <summary>A glance from one of the two magic eyes. Needs line of sight; there is no dodging a look.</summary>
    public class CompAbilityEffect_MagicEye : CompAbilityEffect
    {
        public new CompProperties_MagicEye Props => (CompProperties_MagicEye)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn v = target.Pawn;
            if (v == null || v == parent.pawn || v.Dead || v.needs?.food == null)
            {
                if (throwMessages) Messages.Message("RZ_EyeNeedsHunger".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn;
            Hediff old = v.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
            if (old != null) v.health.RemoveHediff(old);
            v.health.AddHediff(Props.hediff);
            v.needs.food.CurLevel = 0f;
            if (Props.binge && v.RaceProps.Humanlike && !v.Downed && v.mindState?.mentalStateHandler != null)
            {
                MentalStateDef binge = DefDatabase<MentalStateDef>.GetNamedSilentFail("Binging_Food");
                if (binge != null) v.mindState.mentalStateHandler.TryStartMentalState(binge, "RZ_FamineReason".Translate(), true, false, false, null, false, false, false);
            }
            if (v.Spawned) MoteMaker.ThrowText(v.DrawPos, v.Map, Props.hediff.label, new Color(0.8f, 0.25f, 0.25f), 2.5f);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GluttonyUtility.GluttonyGene(parent.pawn)?.def);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>Famine: ravenous hunger. People abandon everything to binge; anyone left wanting gnaws on their own arms.</summary>
    public class Hediff_Famine : HediffWithComps
    {
        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (!pawn.IsHashIntervalTick(400, delta) || pawn.Downed || pawn.Dead || !Rand.Chance(0.25f)) return;
            if (pawn.needs?.food != null && pawn.needs.food.CurLevelPercentage > 0.5f) return;   // fed enough for now
            BodyPartRecord arm = pawn.health.hediffSet.GetNotMissingParts().Where(p => p.def.tags != null &&
                (p.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment) || p.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbDigit)))
                .RandomElementWithFallback();
            pawn.TakeDamage(new DamageInfo(DamageDefOf.Bite, 3f, 0f, -1f, pawn, arm));
            if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_GnawsSelf".Translate(), new Color(0.8f, 0.25f, 0.25f), 2f);
        }
    }

    /// <summary>
    /// Apastia (made up: canon never shows it). The body refuses all nourishment: food does nothing, wounds stop
    /// knitting, and the flesh starts feeding on itself.
    /// </summary>
    public class Hediff_Apastia : HediffWithComps
    {
        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || pawn.Dead) return;
            if (pawn.needs?.food != null) pawn.needs.food.CurLevel = 0f;
            Hediff mal = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.Malnutrition);
            if (mal == null)
            {
                mal = HediffMaker.MakeHediff(HediffDefOf.Malnutrition, pawn);
                mal.Severity = 0.01f;
                Pawn self = pawn;
                Hediff toAdd = mal;
                WitchFactorComponent.Instance?.Defer(() => { if (!self.Dead) self.health.AddHediff(toAdd); });
            }
            else mal.Severity += 0.01f;
        }
    }

    // ═════════════════════════ Overeating ═════════════════════════

    public static class Overeating
    {
        public static bool IsBearer(Pawn p) => WitchFactorUtility.FactorsOf(p).Any(f => f.Ext?.overeating == true);

        /// <summary>Someone who would look at them and feel sorry for them right now.</summary>
        public static bool Pitiable(Pawn p) =>
            p.Downed || p.IsPrisoner || p.IsSlave || p.health.summaryHealth.SummaryHealthPercent < 0.8f
            || (p.needs?.mood != null && p.needs.mood.CurLevelPercentage < 0.35f) || p.InBed();

        public static bool CanFeelPity(Pawn p) =>
            p != null && p.RaceProps.Humanlike && !p.Dead && p.story?.traits != null
            && !p.story.traits.HasTrait(TraitDefOf.Psychopath) && !WitchFactorUtility.FactorsOf(p).Any();

        public static Hediff_OvereatingBite BiteOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_OvereatingBite>();

        /// <summary>Pity was shown: leave a bite mark, or deepen an existing one.</summary>
        public static void Bite(Pawn victim, Pawn bearer, float amount)
        {
            if (!CanFeelPity(victim) || victim == bearer) return;
            Hediff_OvereatingBite bite = BiteOf(victim);
            if (bite != null)
            {
                if (bite.bearer == bearer) bite.Severity = Mathf.Min(bite.def.maxSeverity, bite.Severity + amount);
                return;   // only one person can be painted over everyone
            }
            bite = (Hediff_OvereatingBite)HediffMaker.MakeHediff(RZ_AspectDefOf.RZ_OvereatingBite, victim);
            bite.bearer = bearer;
            bite.Severity = Mathf.Max(0.02f, amount);
            victim.health.AddHediff(bite);
            if (PawnUtility.ShouldSendNotificationAbout(victim) || PawnUtility.ShouldSendNotificationAbout(bearer))
                Messages.Message("RZ_BiteMark".Translate(victim.Named("VICTIM"), bearer.Named("BEARER")), victim, MessageTypeDefOf.NeutralEvent, false);
        }

        public static IEnumerable<Pawn> Followers(Pawn bearer, float minSeverity)
        {
            if (bearer?.MapHeld == null) yield break;
            foreach (Pawn p in bearer.MapHeld.mapPawns.AllPawnsSpawned)
            {
                var b = BiteOf(p);
                if (b != null && b.bearer == bearer && b.Severity >= minSeverity) yield return p;
            }
        }

        /// <summary>Damage hook: a devoted follower nearby throws themselves in the way.</summary>
        public static bool TryShield(Pawn bearer, DamageInfo dinfo)
        {
            if (!bearer.Spawned || !dinfo.Def.ExternalViolenceFor(bearer) || !IsBearer(bearer)) return false;
            Pawn guard = Followers(bearer, 0.5f)
                .Where(f => !f.Downed && f.Position.InHorDistOf(bearer.Position, 3.9f) && f != dinfo.Instigator)
                .OrderByDescending(f => BiteOf(f).Severity).FirstOrDefault();
            if (guard == null || !Rand.Chance(BiteOf(guard).Severity * 0.6f)) return false;
            MoteMaker.ThrowText(guard.DrawPos, guard.Map, "RZ_Shielded".Translate(), new Color(0.95f, 0.75f, 0.75f), 2f);
            // Fresh damage info: the original may already name a body part of the bearer's body.
            guard.TakeDamage(new DamageInfo(dinfo.Def, dinfo.Amount, dinfo.ArmorPenetrationInt, dinfo.Angle, dinfo.Instigator, null, dinfo.Weapon));
            return true;
        }
    }

    /// <summary>
    /// The bite mark. It grows by itself (see the def's SeverityPerDay), faster whenever more pity is shown.
    /// As it grows, the people in the victim's life are painted over one by one, least important first.
    /// Prisoners stop resisting, slaves stop rebelling, and once it runs deep enough outsiders defect.
    /// </summary>
    public class Hediff_OvereatingBite : HediffWithComps
    {
        public Pawn bearer;
        private List<Pawn> painted = new List<Pawn>();
        private bool defected;

        public override string LabelInBrackets => bearer?.LabelShort;

        public override bool ShouldRemove => bearer == null || bearer.Dead || bearer.Discarded;

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || bearer == null || bearer.Dead || pawn.Dead) return;

            Paint();
            // Painted-over people stay painted over: any new feelings toward them get swallowed too.
            var mem = pawn.needs?.mood?.thoughts?.memories;
            if (mem != null) foreach (Pawn p in painted) if (p != null && p != bearer) mem.RemoveMemoriesWhereOtherPawnIs(p);

            bool bearerIsPlayer = bearer.Faction == Faction.OfPlayerSilentFail;
            if (bearerIsPlayer && pawn.IsPrisonerOfColony && pawn.guest != null)
            {
                pawn.guest.resistance = Mathf.Max(0f, pawn.guest.resistance - Severity * 2f);
                pawn.guest.will = Mathf.Max(0f, pawn.guest.will - Severity * 0.5f);
            }
            if (bearerIsPlayer && pawn.IsSlaveOfColony)
            {
                Need sup = pawn.needs?.TryGetNeed<Need_Suppression>();
                if (sup != null) sup.CurLevel = Mathf.Max(sup.CurLevel, Severity);
            }
            if (!defected && RZMod.Settings.overeatingDefection && Severity >= 0.75f && bearer.Faction != null && pawn.Faction != bearer.Faction)
                Defect();
        }

        private void Paint()
        {
            // How many people should be painted over by now: a share of everyone they know, by bite depth.
            List<Pawn> known = Known();
            int want = Mathf.FloorToInt(known.Count * Mathf.Clamp01(Severity / 0.9f));
            foreach (Pawn other in known.Where(k => !painted.Contains(k)).Take(Mathf.Max(0, want - painted.Count)).ToList())
            {
                painted.Add(other);
                pawn.needs?.mood?.thoughts?.memories?.RemoveMemoriesWhereOtherPawnIs(other);
                // At the very end even the ones they loved are replaced.
                if (Severity >= 0.9f && RZMod.Settings.overeatingPaintsLovers && pawn.relations != null)
                    foreach (DirectPawnRelation r in pawn.relations.DirectRelations.Where(r => r.otherPawn == other && LoverRelation(r.def)).ToList())
                        pawn.relations.RemoveDirectRelation(r);
            }
        }

        private static bool LoverRelation(PawnRelationDef d) =>
            d == PawnRelationDefOf.Lover || d == PawnRelationDefOf.Spouse || d == PawnRelationDefOf.Fiance;

        /// <summary>Everyone the victim knows, least important to them first, family and lovers last.</summary>
        private List<Pawn> Known()
        {
            var set = new HashSet<Pawn>();
            if (pawn.relations != null) foreach (DirectPawnRelation r in pawn.relations.DirectRelations) set.Add(r.otherPawn);
            if (pawn.MapHeld != null)
                foreach (Pawn p in pawn.MapHeld.mapPawns.AllPawnsSpawned)
                    if (p.RaceProps.Humanlike && p.Faction == pawn.Faction) set.Add(p);
            set.Remove(pawn); set.Remove(bearer); set.RemoveWhere(p => p == null || p.Dead);
            return set.OrderBy(p => pawn.relations != null && pawn.relations.DirectRelations.Any(r => r.otherPawn == p) ? 1 : 0)
                      .ThenBy(p => pawn.relations == null ? 0 : Mathf.Abs(pawn.relations.OpinionOf(p))).ToList();
        }

        private void Defect()
        {
            defected = true;
            bool wasOurs = pawn.Faction == Faction.OfPlayerSilentFail;
            if (pawn.IsPrisonerOfColony) InteractionWorker_RecruitAttempt.DoRecruit(bearer, pawn, true);
            else pawn.SetFaction(bearer.Faction, bearer);

            // Our own people, painted over by a bearer we hold captive: they turn on us and break the bearer out.
            if (wasOurs && bearer.IsPrisonerOfColony && bearer.Spawned && !PrisonBreakUtility.IsPrisonBreaking(bearer))
            {
                try { PrisonBreakUtility.StartPrisonBreak(bearer); }
                catch (System.Exception e) { Log.Warning($"[Re:Zero] Overeating prison break failed: {e.Message}"); }
            }
            Find.LetterStack.ReceiveLetter("RZ_DefectLabel".Translate(),
                (wasOurs ? "RZ_DefectOurs" : "RZ_Defect").Translate(pawn.Named("VICTIM"), bearer.Named("BEARER")),
                wasOurs ? LetterDefOf.ThreatBig : LetterDefOf.PositiveEvent, new LookTargets(pawn, bearer));
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (bearer != null && bearer.Dead && !pawn.Dead)
                pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_AspectDefOf.RZ_OvereatingLost);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref bearer, "bearer", true);
            Scribe_Collections.Look(ref painted, "painted", LookMode.Reference);
            Scribe_Values.Look(ref defected, "defected");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { painted ??= new List<Pawn>(); painted.RemoveAll(p => p == null); }
        }
    }

    /// <summary>Bitten people's opinion of the bearer, by how deep the bite runs.</summary>
    public class ThoughtWorker_OvereatingOpinion : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            Hediff_OvereatingBite b = Overeating.BiteOf(p);
            if (b == null || b.bearer != other) return ThoughtState.Inactive;
            return ThoughtState.ActiveAtStage(Mathf.Min(b.CurStageIndex, def.stages.Count - 1));
        }
    }

    public class CompProperties_Plead : CompProperties_AbilityEffect
    {
        public float bite = 0.08f;
        public float strain = 0.08f;
        public CompProperties_Plead() => compClass = typeof(CompAbilityEffect_Plead);
    }

    /// <summary>Plead for pity. Kind people give it freely, hostile ones rarely, psychopaths never.</summary>
    public class CompAbilityEffect_Plead : CompAbilityEffect
    {
        public new CompProperties_Plead Props => (CompProperties_Plead)props;

        public static float PityChance(Pawn v, Pawn bearer)
        {
            if (!Overeating.CanFeelPity(v)) return 0f;
            float c = 0.55f;
            if (v.story.traits.HasTrait(TraitDefOf.Kind)) c += 0.4f;
            if (v.HostileTo(bearer)) c -= 0.35f;
            if (Overeating.Pitiable(bearer)) c += 0.25f;
            if (v.relations != null) c += v.relations.OpinionOf(bearer) / 200f;
            return Mathf.Clamp01(c);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!Overeating.CanFeelPity(target.Pawn) || target.Pawn == parent.pawn)
            {
                if (throwMessages) Messages.Message("RZ_NoPity".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, b = parent.pawn;
            WitchFactorUtility.AddStrain(b, Props.strain, GluttonyUtility.GluttonyGene(b)?.def);
            if (Rand.Chance(PityChance(v, b))) Overeating.Bite(v, b, Props.bite);
            else if (v.Spawned) MoteMaker.ThrowText(v.DrawPos, v.Map, "RZ_Unmoved".Translate(), Color.gray, 2f);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null ? "RZ_PityChance".Translate(PityChance(target.Pawn, parent.pawn).ToStringPercent()) : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_FaithfulShield : CompProperties_AbilityEffect
    {
        public float radius = 29.9f;
        public float strain = 0.1f;
        public CompProperties_FaithfulShield() => compClass = typeof(CompAbilityEffect_FaithfulShield);
    }

    /// <summary>Call the devoted: followers rush to the bearer's side, faster and harder to stop for a short while.</summary>
    public class CompAbilityEffect_FaithfulShield : CompAbilityEffect
    {
        public new CompProperties_FaithfulShield Props => (CompProperties_FaithfulShield)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn b = parent.pawn;
            int n = 0;
            foreach (Pawn f in Overeating.Followers(b, 0.5f).Where(f => !f.Downed && f.Position.InHorDistOf(b.Position, Props.radius)).ToList())
            {
                f.health.AddHediff(RZ_AspectDefOf.RZ_DevotedGuard);
                if (f.IsColonistPlayerControlled && CellFinder.TryFindRandomReachableNearbyCell(b.Position, b.Map, 2.5f, TraverseParms.For(f), c => c.Standable(b.Map), null, out IntVec3 cell))
                    f.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, cell), JobTag.Misc);
                n++;
            }
            WitchFactorUtility.AddStrain(b, Props.strain, GluttonyUtility.GluttonyGene(b)?.def);
            Messages.Message("RZ_FaithfulCome".Translate(b.Named("BEARER"), n), b, MessageTypeDefOf.NeutralEvent, false);
        }

        public override string ExtraTooltipPart() =>
            "RZ_FollowersNow".Translate(Overeating.Followers(parent.pawn, 0.5f).Count()) + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }
}
