using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_GreedDefOf
    {
        public static HediffDef RZ_LionsHeart;
        public static HediffDef RZ_HeartStall;
        public static HediffDef RZ_HeartFragment;
        public static HediffDef RZ_SecondShift;
        public static HediffDef RZ_BurdenTaken;
        public static HediffDef RZ_BurdenLifted;
        public static HediffDef RZ_Enlightened;
        public static HediffDef RZ_TomeOfWisdom;
        public static ThoughtDef RZ_SharedBurden;
        static RZ_GreedDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_GreedDefOf));
    }

    public static class GreedUtility
    {
        /// <summary>Prisoners and slaves carrying a fragment of this holder's heart.</summary>
        public static List<Pawn> HostsOf(Pawn holder)
        {
            var result = new List<Pawn>();
            if (holder == null) return result;
            foreach (Pawn p in PawnCache.MapsAndCaravans)
                if (p.health?.hediffSet?.GetFirstHediff<Hediff_HeartFragment>()?.holder == holder) result.Add(p);
            return result;
        }

        /// <summary>Colonists on the holder's map who think well enough of them to share the weight.</summary>
        public static List<Pawn> Volunteers(Pawn holder, int max)
        {
            if (holder?.MapHeld == null) return new List<Pawn>();
            return holder.MapHeld.mapPawns.FreeColonistsSpawned
                .Where(p => p != holder && !p.Downed && !p.Dead && !p.InMentalState && p.relations != null
                            && p.relations.OpinionOf(holder) >= RZMod.Settings.secondShiftMinOpinion)
                .OrderByDescending(p => p.relations.OpinionOf(holder))
                .Take(max).ToList();
        }

        public static BodyPartRecord Heart(Pawn p) => p.health.hediffSet.GetNotMissingParts()
            .FirstOrDefault(x => x.def.tags != null && x.def.tags.Contains(BodyPartTagDefOf.BloodPumpingSource));

        public static GeneDef FactorGene(Pawn p, string sinDefName) =>
            WitchFactorUtility.FactorsOf(p).FirstOrDefault(f => f.Sin?.defName == sinDefName)?.def;
    }

    // ───────────────────────── Lion's Heart ─────────────────────────

    public class CompProperties_LionsHeart : CompProperties_AbilityEffect
    {
        public int baseTicks = 300;       // alone: five heartbeats' worth of stopped time
        public int ticksPerHost = 1200;
        public float strain = 0.15f;
        public float lonelyStrain = 0.25f; // extra, paid when it ends with no hosts
        public CompProperties_LionsHeart() => compClass = typeof(CompAbilityEffect_LionsHeart);
    }

    public class CompAbilityEffect_LionsHeart : CompAbilityEffect
    {
        public new CompProperties_LionsHeart Props => (CompProperties_LionsHeart)props;

        private int Hosts => Mathf.Min(GreedUtility.HostsOf(parent.pawn).Count, RZMod.Settings.littleKingMaxHosts);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            var h = (Hediff_LionsHeart)HediffMaker.MakeHediff(RZ_GreedDefOf.RZ_LionsHeart, p);
            h.baseTicks = Props.baseTicks;
            h.ticksPerHost = Props.ticksPerHost;
            h.lonelyStrain = Props.lonelyStrain;
            p.health.AddHediff(h);
            WitchFactorUtility.AddStrain(p, Props.strain, GreedUtility.FactorGene(p, "RZ_Greed"));
            FleckMaker.ThrowLightningGlow(p.DrawPos, p.Map, 1.5f);
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_LionsHeart, p);
        }

        public override string ExtraTooltipPart()
        {
            int hosts = Hosts;
            return "RZ_LionsHeartTip".Translate(hosts, ((Props.baseTicks + hosts * Props.ticksPerHost) / 60f).ToString("0"))
                   + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (parent.pawn.health.hediffSet.HasHediff(RZ_GreedDefOf.RZ_LionsHeart)) { reason = "RZ_AlreadyActive".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }
    }

    /// <summary>
    /// The body is outside time: all damage is ignored (see Patch_Pawn_PreApplyDamage). It holds until it's let go.
    /// The safe time grows with each host's heart; past it, the stopped heart strains more and more, and the longer
    /// it was held past safe, the harder it is to restart (a lone heart, with no host to lean on, always restarts badly).
    /// </summary>
    public class Hediff_LionsHeart : HediffWithComps
    {
        public int baseTicks = 300, ticksPerHost = 1200;
        public float lonelyStrain = 0.25f;
        private int hostsAtStart, currentHosts;

        private int AllowedTicks => baseTicks + Mathf.Min(currentHosts, RZMod.Settings.littleKingMaxHosts) * ticksPerHost;
        public int TicksLeft => Mathf.Max(0, AllowedTicks - ageTicks);
        public int Overtime => Mathf.Max(0, ageTicks - AllowedTicks);

        // ── Everything about them stops with the heart: every stat, every capacity, every need, every condition stays
        //    exactly as it was at the moment it stopped, until it starts again.
        public static readonly Dictionary<Pawn, Hediff_LionsHeart> Frozen = new Dictionary<Pawn, Hediff_LionsHeart>();
        public Dictionary<StatDef, float> stats;
        public Dictionary<PawnCapacityDef, float> caps;
        private List<(Need need, float level)> needs;
        private List<(Hediff h, float sev)> conditions;
        private static bool snapshotting;

        public void Snapshot()
        {
            Frozen.Remove(pawn);
            snapshotting = true;
            try
            {
                stats = new Dictionary<StatDef, float>();
                foreach (StatDef s in DefDatabase<StatDef>.AllDefsListForReading)
                {
                    if (!s.Worker.ShouldShowFor(StatRequest.For(pawn))) continue;
                    try { stats[s] = pawn.GetStatValue(s, true, -1); } catch { }
                }
                caps = new Dictionary<PawnCapacityDef, float>();
                foreach (PawnCapacityDef c in DefDatabase<PawnCapacityDef>.AllDefsListForReading)
                    try { caps[c] = pawn.health.capacities.GetLevel(c); } catch { }
                needs = pawn.needs?.AllNeeds?.Select(n => (n, n.CurLevel)).ToList() ?? new List<(Need, float)>();
                conditions = pawn.health.hediffSet.hediffs.Where(h => h != this && !(h is Hediff_Injury) && !(h is Hediff_MissingPart) && h.def != RZ_GreedDefOf.RZ_HeartStall
                    && !h.def.defName.Contains("Strain")).Select(h => (h, h.Severity)).ToList();
            }
            finally { snapshotting = false; }
            Frozen[pawn] = this;
        }

        private void Hold()
        {
            if (needs != null) foreach (var (n, lv) in needs) if (n != null && pawn.needs.AllNeeds.Contains(n)) n.CurLevel = lv;
            if (conditions != null) foreach (var (h, sev) in conditions) if (h != null && pawn.health.hediffSet.hediffs.Contains(h) && h.Severity != sev) h.Severity = sev;
        }

        public static bool TryStat(Pawn p, StatDef s, out float v)
        {
            v = 0f;
            return !snapshotting && Frozen.TryGetValue(p, out var h) && h.stats != null && h.stats.TryGetValue(s, out v);
        }

        public static bool TryCapacity(Pawn p, PawnCapacityDef c, out float v)
        {
            v = 0f;
            return !snapshotting && Frozen.TryGetValue(p, out var h) && h.caps != null && h.caps.TryGetValue(c, out v);
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            hostsAtStart = currentHosts = GreedUtility.HostsOf(pawn).Count;
            Snapshot();
        }

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (stats == null) Snapshot();   // loaded from a save: freeze from here
            Hold();
            if (pawn.IsHashIntervalTick(30, delta))
            {
                int now = GreedUtility.HostsOf(pawn).Count;
                if (now < currentHosts && PawnUtility.ShouldSendNotificationAbout(pawn))
                    Messages.Message("RZ_HostLost".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeEvent, false);
                currentHosts = now;
            }
            if (!pawn.IsHashIntervalTick(60, delta) || Overtime <= 0) return;
            // Past the safe time: the heart's strain builds every second it stays stopped.
            WitchFactorUtility.AddStrain(pawn, 0.006f, GreedUtility.FactorGene(pawn, "RZ_Greed"));
            if (Overtime < 90) Messages.Message("RZ_LionsHeartOvertime".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.CautionInput, false);
            // Someone not under the player's hand lets go once it starts to hurt.
            if (!pawn.IsColonistPlayerControlled && Overtime > 600) pawn.health.RemoveHediff(this);
        }

        public override string LabelInBrackets => Overtime <= 0
            ? "RZ_LionsHeartSafe".Translate((TicksLeft / 60f).ToString("0.0"))
            : "RZ_LionsHeartOver".Translate((Overtime / 60f).ToString("0.0"));

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> baseGizmos = base.GetGizmos();
            if (baseGizmos != null) foreach (Gizmo g in baseGizmos) yield return g;
            if (pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_ReleaseLionsHeart".Translate(),
                defaultDesc = "RZ_ReleaseLionsHeartDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Abilities/LionsHeart"),
                defaultIconColor = new Color(0.6f, 0.6f, 0.6f),
                action = () => { if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this); },
            };
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            Frozen.Remove(pawn);
            if (pawn.Dead) return;
            int over = Overtime;
            if (currentHosts > 0 && over <= 0) return;
            // The heart restarts: badly without a host, and worse the longer it was held past safe.
            float sev = (currentHosts == 0 ? 0.35f : 0.15f) + over / 600f * 0.25f;
            float strain = (currentHosts == 0 ? lonelyStrain : 0f) + over / 600f * 0.1f;
            Pawn self = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (self.Dead) return;
                Hediff h = self.health.hediffSet.GetFirstHediffOfDef(RZ_GreedDefOf.RZ_HeartStall);
                if (h == null) { h = HediffMaker.MakeHediff(RZ_GreedDefOf.RZ_HeartStall, self, GreedUtility.Heart(self)); h.Severity = sev; self.health.AddHediff(h); }
                else h.Severity += sev;
                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                if (strain > 0f) WitchFactorUtility.AddStrain(self, strain, GreedUtility.FactorGene(self, "RZ_Greed"));
            });
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_HeartRestarts".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref baseTicks, "baseTicks", 300);
            Scribe_Values.Look(ref ticksPerHost, "ticksPerHost", 1200);
            Scribe_Values.Look(ref lonelyStrain, "lonelyStrain", 0.25f);
            Scribe_Values.Look(ref hostsAtStart, "hostsAtStart");
            Scribe_Values.Look(ref currentHosts, "currentHosts");
        }
    }

    // ───────────────────────── Little King ─────────────────────────

    public class CompProperties_LittleKing : CompProperties_AbilityEffect
    {
        public float strain = 0.08f;
        public CompProperties_LittleKing() => compClass = typeof(CompAbilityEffect_LittleKing);
    }

    public class CompAbilityEffect_LittleKing : CompAbilityEffect
    {
        public new CompProperties_LittleKing Props => (CompProperties_LittleKing)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            string why = null;
            if (t == null || t == parent.pawn || !t.RaceProps.Humanlike) why = "RZ_InvalidTarget".Translate();
            else if (!(t.IsPrisonerOfColony || t.IsSlaveOfColony)) why = "RZ_LittleKingOnlyCaptives".Translate();
            else if (t.health.hediffSet.HasHediff(RZ_GreedDefOf.RZ_HeartFragment)) why = "RZ_AlreadyHost".Translate();
            else if (GreedUtility.Heart(t) == null) why = "RZ_NoHeart".Translate();
            else if (GreedUtility.HostsOf(parent.pawn).Count >= RZMod.Settings.littleKingMaxHosts) why = "RZ_TooManyHosts".Translate(RZMod.Settings.littleKingMaxHosts);
            if (why != null)
            {
                if (throwMessages) Messages.Message(why, t, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn;
            var h = (Hediff_HeartFragment)HediffMaker.MakeHediff(RZ_GreedDefOf.RZ_HeartFragment, t, GreedUtility.Heart(t));
            h.holder = parent.pawn;
            t.health.AddHediff(h);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GreedUtility.FactorGene(parent.pawn, "RZ_Greed"));
            Messages.Message("RZ_FragmentPlanted".Translate(parent.pawn.Named("PAWN"), t.Named("HOST"),
                GreedUtility.HostsOf(parent.pawn).Count, RZMod.Settings.littleKingMaxHosts), t, MessageTypeDefOf.NeutralEvent, false);
        }

        public override string ExtraTooltipPart() =>
            "RZ_HostsNow".Translate(GreedUtility.HostsOf(parent.pawn).Count, RZMod.Settings.littleKingMaxHosts) + "\n" +
            "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>A sliver of the holder's heart. Withers if the host is freed or recruited, or the holder dies.</summary>
    public class Hediff_HeartFragment : HediffWithComps
    {
        public Pawn holder;

        public override bool ShouldRemove =>
            holder == null || holder.Dead || holder.Discarded || !(pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony);

        public override string LabelInBrackets => holder?.LabelShort;

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (!pawn.Dead && PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_FragmentWithers".Translate(pawn.Named("HOST")), pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref holder, "holder");
        }
    }

    // ───────────────────────── Cor Leonis ─────────────────────────

    public class CompProperties_SecondShift : CompProperties_AbilityEffect
    {
        public float strain = 0.15f;
        public float holderShare = 0.4f;
        public int maxVolunteers = 3;
        public CompProperties_SecondShift() => compClass = typeof(CompAbilityEffect_SecondShift);
    }

    public class CompAbilityEffect_SecondShift : CompAbilityEffect
    {
        public new CompProperties_SecondShift Props => (CompProperties_SecondShift)props;

        private Hediff Active => parent.pawn?.health?.hediffSet?.GetFirstHediffOfDef(RZ_GreedDefOf.RZ_SecondShift);

        /// <summary>A switch: on, it stays on until turned off.</summary>
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff on = Active;
            if (on != null)
            {
                p.health.RemoveHediff(on);
                if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_CorLeonisOff".Translate(), new Color(1f, 0.85f, 0.5f), 2f);
                return;
            }
            var h = (Hediff_SecondShift)HediffMaker.MakeHediff(RZ_GreedDefOf.RZ_SecondShift, p);
            h.holderShare = Props.holderShare;
            h.maxVolunteers = Props.maxVolunteers;
            p.health.AddHediff(h);
            WitchFactorUtility.AddStrain(p, Props.strain, GreedUtility.FactorGene(p, "RZ_Greed"));
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_CorLeonisOn".Translate(), new Color(1f, 0.85f, 0.5f), 2f);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => Active == null;

        public override string ExtraTooltipPart()
        {
            List<Pawn> v = GreedUtility.Volunteers(parent.pawn, Props.maxVolunteers);
            string names = v.Count == 0 ? "RZ_NoVolunteers".Translate().ToString() : string.Join(", ", v.Select(x => x.LabelShort));
            return "RZ_VolunteersNow".Translate(names, RZMod.Settings.secondShiftMinOpinion) + "\n" +
                   "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
        }
    }

    /// <summary>Incoming damage is split: the holder keeps holderShare, willing colonists take the rest as bruising.</summary>
    public class Hediff_SecondShift : HediffWithComps
    {
        public float holderShare = 0.4f;
        public int maxVolunteers = 9999;
        public static bool redistributing;

        public override string LabelInBrackets => "RZ_CorLeonisSharing".Translate(GreedUtility.Volunteers(pawn, maxVolunteers).Count);

        public void Share(ref DamageInfo dinfo)
        {
            if (redistributing || dinfo.Amount <= 0f || !dinfo.Def.harmsHealth) return;
            List<Pawn> volunteers = GreedUtility.Volunteers(pawn, maxVolunteers);
            if (volunteers.Count == 0) return;
            float shared = dinfo.Amount * (1f - holderShare);
            dinfo.SetAmount(dinfo.Amount - shared);
            float each = shared / volunteers.Count;
            redistributing = true;
            try
            {
                foreach (Pawn v in volunteers)
                {
                    // Volunteers pay in bruises, never armor-piercing: they took it on willingly.
                    v.TakeDamage(new DamageInfo(DamageDefOf.Blunt, each, 0f, -1f, null));
                    v.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GreedDefOf.RZ_SharedBurden, pawn);
                    if (v.Spawned) FleckMaker.ThrowLightningGlow(v.DrawPos, v.Map, 0.8f);
                }
            }
            finally { redistributing = false; }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref holderShare, "holderShare", 0.4f);
            Scribe_Values.Look(ref maxVolunteers, "maxVolunteers", 9999);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) maxVolunteers = 9999;   // no limit any more, old saves too
        }
    }

    public class CompProperties_ShoulderBurden : CompProperties_AbilityEffect
    {
        public float strain = 0.08f;
        public float restTransfer = 0.3f;
        public CompProperties_ShoulderBurden() => compClass = typeof(CompAbilityEffect_ShoulderBurden);
    }

    /// <summary>Cor Leonis proper: take an ally's exhaustion and pain onto yourself.</summary>
    public class CompAbilityEffect_ShoulderBurden : CompAbilityEffect
    {
        public new CompProperties_ShoulderBurden Props => (CompProperties_ShoulderBurden)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            if (t == null || t == parent.pawn || t.Faction != parent.pawn.Faction || !t.RaceProps.Humanlike)
            {
                if (throwMessages) Messages.Message("RZ_OnlyAllies".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn, p = parent.pawn;
            t.health.AddHediff(RZ_GreedDefOf.RZ_BurdenLifted);
            p.health.AddHediff(RZ_GreedDefOf.RZ_BurdenTaken);
            if (t.needs?.rest != null && p.needs?.rest != null)
            {
                float moved = Mathf.Min(Props.restTransfer, 1f - t.needs.rest.CurLevel);
                t.needs.rest.CurLevel += moved;
                p.needs.rest.CurLevel = Mathf.Max(0f, p.needs.rest.CurLevel - moved);
            }
            WitchFactorUtility.AddStrain(p, Props.strain, GreedUtility.FactorGene(p, "RZ_Greed"));
            if (t.Spawned) FleckMaker.ThrowLightningGlow(t.DrawPos, t.Map, 1f);
        }
    }

    // ───────────────────────── Book of Wisdom ─────────────────────────

    public class CompProperties_ConsultBook : CompProperties_AbilityEffect
    {
        public float strain = 0.15f;
        public float basePoints = 250f;
        public float pointsPerLevel = 30f;
        public CompProperties_ConsultBook() => compClass = typeof(CompAbilityEffect_ConsultBook);
    }

    public class CompAbilityEffect_ConsultBook : CompAbilityEffect
    {
        public new CompProperties_ConsultBook Props => (CompProperties_ConsultBook)props;

        private float Points => Props.basePoints + Props.pointsPerLevel * (parent.pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            p.health.AddHediff(RZ_GreedDefOf.RZ_Enlightened);
            ResearchProjectDef proj = Find.ResearchManager.GetProject();
            if (proj != null && !proj.IsFinished)
            {
                Find.ResearchManager.AddProgress(proj, Points, p);
                Messages.Message("RZ_BookResearch".Translate(p.Named("PAWN"), proj.LabelCap, Points.ToString("0")), p, MessageTypeDefOf.PositiveEvent, false);
            }
            else Messages.Message("RZ_BookNoProject".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false);
            WitchFactorUtility.AddStrain(p, Props.strain, GreedUtility.FactorGene(p, "RZ_Greed"));
        }

        public override string ExtraTooltipPart() =>
            "RZ_BookTip".Translate(Points.ToString("0"), Find.ResearchManager.GetProject()?.LabelCap ?? "RZ_None".Translate()) + "\n" +
            "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_ReadPerson : CompProperties_AbilityEffect
    {
        public float strain = 0.04f;
        public CompProperties_ReadPerson() => compClass = typeof(CompAbilityEffect_ReadPerson);
    }

    /// <summary>The book writes out a person's page: true name, traits, skills, Authority strength. Reveals aliases.</summary>
    public class CompAbilityEffect_ReadPerson : CompAbilityEffect
    {
        public new CompProperties_ReadPerson Props => (CompProperties_ReadPerson)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && target.Pawn.RaceProps.Humanlike && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn;
            string formerName = TrueNames.Reveal(t, quiet: true);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GreedUtility.FactorGene(parent.pawn, "RZ_Greed"));
            Find.WindowStack.Add(new Dialog_PersonPage(t, formerName));
        }
    }

    // ── Foresight and tomes ──

    /// <summary>Damage hook: the Book of Wisdom showed this shot coming. Bearers and tome carriers can step out of the way.</summary>
    public static class Foresight
    {
        public static float ChanceFor(Pawn p)
        {
            float c = 0f;
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p)) c = Mathf.Max(c, f.Ext?.foresightChance ?? 0f);
            if (p.health.hediffSet.GetFirstHediff<Hediff_Tome>() != null) c = Mathf.Max(c, 0.1f);
            // The Witch, having read the future: she already saw it coming.
            if (RZ_EchidnaDefOf.RZ_Foreseen != null && p.health.hediffSet.HasHediff(RZ_EchidnaDefOf.RZ_Foreseen)) c = Mathf.Max(c, 0.45f);
            return c;
        }

        public static bool TryDodge(Pawn p, DamageInfo dinfo)
        {
            if (!dinfo.Def.isRanged || !p.Spawned || p.Downed || !p.Awake()) return false;
            float chance = ChanceFor(p);
            if (chance <= 0f || !Rand.Chance(chance)) return false;
            MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Foreseen".Translate(), new Color(0.95f, 0.88f, 0.6f), 2f);
            return true;
        }
    }

    public class CompProperties_GrantTome : CompProperties_AbilityEffect
    {
        public int maxTomes = 3;
        public float strain = 0.08f;
        public CompProperties_GrantTome() => compClass = typeof(CompAbilityEffect_GrantTome);
    }

    /// <summary>Hand an ally a copy of a few pages: they learn faster, see attacks coming, and sidestep some shots.</summary>
    public class CompAbilityEffect_GrantTome : CompAbilityEffect
    {
        public new CompProperties_GrantTome Props => (CompProperties_GrantTome)props;

        public static int TomesGivenBy(Pawn giver) =>
            PawnCache.MapsAndCaravans.Count(p => p.health?.hediffSet?.GetFirstHediff<Hediff_Tome>()?.giver == giver);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            string why = null;
            if (t == null || t == parent.pawn || !t.RaceProps.Humanlike || t.Faction != parent.pawn.Faction) why = "RZ_OnlyAllies".Translate();
            else if (t.health.hediffSet.GetFirstHediff<Hediff_Tome>() != null) why = "RZ_AlreadyHasTome".Translate();
            else if (TomesGivenBy(parent.pawn) >= Props.maxTomes) why = "RZ_TooManyTomes".Translate(Props.maxTomes);
            if (why != null)
            {
                if (throwMessages) Messages.Message(why, t, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            var h = (Hediff_Tome)HediffMaker.MakeHediff(RZ_GreedDefOf.RZ_TomeOfWisdom, target.Pawn);
            h.giver = parent.pawn;
            target.Pawn.health.AddHediff(h);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GreedUtility.FactorGene(parent.pawn, "RZ_Greed"));
        }

        public override string ExtraTooltipPart() =>
            "RZ_TomesNow".Translate(TomesGivenBy(parent.pawn), Props.maxTomes) + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class Hediff_Tome : HediffWithComps
    {
        public Pawn giver;
        public override bool ShouldRemove => base.ShouldRemove || giver == null || giver.Dead;
        public override string LabelInBrackets => giver?.LabelShort;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref giver, "giver");
        }
    }

    /// <summary>A page from the Book of Wisdom: vellum, ink and a gilt rule, matching the strain gizmo.</summary>
    public class Dialog_PersonPage : Window
    {
        private static readonly Color Vellum = new Color(0.86f, 0.81f, 0.69f);
        private static readonly Color Ink = new Color(0.13f, 0.10f, 0.08f);
        private static readonly Color InkFaint = new Color(0.13f, 0.10f, 0.08f, 0.45f);
        private static readonly Color Gilt = new Color(0.62f, 0.48f, 0.22f);
        private readonly Pawn pawn;
        private readonly string formerName;

        public Dialog_PersonPage(Pawn pawn, string formerName)
        {
            this.pawn = pawn;
            this.formerName = formerName;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            forcePause = false;
            doWindowBackground = false;
            drawShadow = true;
        }

        public override Vector2 InitialSize => new Vector2(460f, 560f);

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawBoxSolid(inRect, Vellum);
            GUI.color = Gilt; Widgets.DrawBox(inRect.ContractedBy(4f), 1); GUI.color = Color.white;
            Rect r = inRect.ContractedBy(18f);
            float y = r.y;
            GUI.color = Ink;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(r.x, y, r.width, 18f), "RZ_PageHeader".Translate().ToString().ToUpper());
            y += 18f;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(r.x, y, r.width, 32f), pawn.Name?.ToStringFull ?? pawn.LabelCap);
            y += 32f;
            Text.Font = GameFont.Small;
            if (!formerName.NullOrEmpty())
            {
                GUI.color = new Color(0.45f, 0.08f, 0.08f);
                Widgets.Label(new Rect(r.x, y, r.width, 22f), "RZ_PageAlias".Translate(formerName));
                y += 22f;
            }
            GUI.color = Gilt; Widgets.DrawLineHorizontal(r.x, y + 4f, r.width); y += 10f;
            GUI.color = Ink;

            string info = $"{pawn.KindLabel.CapitalizeFirst()} · {pawn.Faction?.Name ?? "RZ_NoFaction".Translate().ToString()}";
            if (pawn.genes?.Xenotype != null) info += $" · {pawn.genes.XenotypeLabelCap}";
            if (pawn.Ideo != null) info += $" · {pawn.Ideo.name}";
            y = Line(r, y, info, 22f);

            float rating = GluttonyUtility.Rating(pawn);
            y = Line(r, y, "RZ_PageStrength".Translate(rating.ToString("0"), GluttonyUtility.Distinction(pawn).ToString("0.00")), 22f);
            var factors = WitchFactorUtility.FactorsOf(pawn).ToList();
            if (factors.Any())
                y = Line(r, y, "RZ_PageFactors".Translate(string.Join(", ", factors.Select(f => $"{f.Sin?.LabelCap.ToString()} ({f.Ext.authorityLabel})"))), 22f);

            y += 6f;
            if (pawn.story?.traits != null)
                y = Line(r, y, "RZ_PageTraits".Translate(string.Join(", ", pawn.story.traits.allTraits.Select(t => t.LabelCap))), 40f);

            if (pawn.skills != null)
            {
                y += 4f;
                foreach (SkillRecord s in pawn.skills.skills)
                {
                    Rect row = new Rect(r.x, y, r.width, 20f);
                    GUI.color = Ink;
                    Widgets.Label(row.LeftPart(0.4f), s.def.skillLabel.CapitalizeFirst() + (s.passion == Passion.Major ? " ‼" : s.passion == Passion.Minor ? " !" : ""));
                    Rect bar = new Rect(row.x + row.width * 0.42f, y + 6f, row.width * 0.5f, 8f);
                    GUI.color = InkFaint; Widgets.DrawBox(bar, 1);
                    if (!s.TotallyDisabled) Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * s.Level / 20f, bar.height), Ink);
                    GUI.color = Ink;
                    Text.Anchor = TextAnchor.MiddleRight;
                    Widgets.Label(row, s.TotallyDisabled ? "—" : s.Level.ToString());
                    Text.Anchor = TextAnchor.UpperLeft;
                    y += 20f;
                }
            }
            y += 6f;
            y = Line(r, y, "RZ_PageHealth".Translate(pawn.health.summaryHealth.SummaryHealthPercent.ToStringPercent()), 22f);
            GUI.color = Color.white;
        }

        private static float Line(Rect r, float y, string text, float h)
        {
            Widgets.Label(new Rect(r.x, y, r.width, h), text);
            return y + h;
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>A stopped heart holds every stat where it was.</summary>
    [HarmonyLib.HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new[] { typeof(StatRequest), typeof(bool) })]
    public static class Patch_LionsHeartStats
    {
        private static readonly HarmonyLib.AccessTools.FieldRef<StatWorker, StatDef> statRef = HarmonyLib.AccessTools.FieldRefAccess<StatWorker, StatDef>("stat");

        public static bool Prefix(StatWorker __instance, StatRequest req, ref float __result)
        {
            if (Hediff_LionsHeart.Frozen.Count == 0 || !(req.Thing is Pawn p)) return true;
            if (!Hediff_LionsHeart.TryStat(p, statRef(__instance), out float v)) return true;
            __result = v;
            return false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(PawnCapacitiesHandler), nameof(PawnCapacitiesHandler.GetLevel))]
    public static class Patch_LionsHeartCapacities
    {
        private static readonly HarmonyLib.AccessTools.FieldRef<PawnCapacitiesHandler, Pawn> pawnRef = HarmonyLib.AccessTools.FieldRefAccess<PawnCapacitiesHandler, Pawn>("pawn");

        public static bool Prefix(PawnCapacitiesHandler __instance, PawnCapacityDef capacity, ref float __result)
        {
            if (Hediff_LionsHeart.Frozen.Count == 0) return true;
            if (!Hediff_LionsHeart.TryCapacity(pawnRef(__instance), capacity, out float v)) return true;
            __result = v;
            return false;
        }
    }
}
