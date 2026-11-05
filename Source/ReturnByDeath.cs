using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_RBDDefOf
    {
        public static MentalStateDef RZ_Confession;
        public static MentalStateDef RZ_ForceReset;
        public static JobDef RZ_Confess;
        public static JobDef RZ_EndItAll;
        public static HediffDef RZ_Miasma;
        public static HediffDef RZ_PhantomPain;
        public static HediffDef RZ_LoopTrauma;
        public static ThoughtDef RZ_RememberedDeath;
        public static ThoughtDef RZ_TheyDontRemember;
        public static DamageDef RZ_WitchsHand;
        public static SoundDef RZ_RBD_CallOfTheWitch;
        public static SoundDef RZ_RBD_Aishiteru;
        public static SoundDef RZ_RBD_Respawn;
        public static SoundDef RZ_RBD_DeathTheme;
        static RZ_RBDDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_RBDDefOf));
    }

    // ───────────────────────── Loop records ─────────────────────────
    // Everything here survives a reload, so it never holds live objects from the dead timeline:
    // factions by load ID, maps by unique ID, pawns by thing ID, defs by def.

    public class LoopEvent : IExposable
    {
        public int tick;
        public bool isDeath;
        public string text = "";
        // incident replay data
        public IncidentDef incident;
        public int mapId = -1;
        public bool worldTarget;
        public int factionId = -1;
        public float points;
        public RaidStrategyDef strategy;
        public PawnsArrivalModeDef arrival;
        public int seed;
        public bool hasSeed;
        public IntVec3 spawnCenter = IntVec3.Invalid;

        public void ExposeData()
        {
            Scribe_Values.Look(ref tick, "tick");
            Scribe_Values.Look(ref isDeath, "isDeath");
            Scribe_Values.Look(ref text, "text");
            Scribe_Defs.Look(ref incident, "incident");
            Scribe_Values.Look(ref mapId, "mapId", -1);
            Scribe_Values.Look(ref worldTarget, "worldTarget");
            Scribe_Values.Look(ref factionId, "factionId", -1);
            Scribe_Values.Look(ref points, "points");
            Scribe_Defs.Look(ref strategy, "strategy");
            Scribe_Defs.Look(ref arrival, "arrival");
            Scribe_Values.Look(ref seed, "seed");
            Scribe_Values.Look(ref hasSeed, "hasSeed");
            Scribe_Values.Look(ref spawnCenter, "spawnCenter", IntVec3.Invalid);
        }
    }

    public class LoopEntry : IExposable
    {
        public int loop;
        public int startTick;
        public int deathTick;
        public string cause = "";
        public List<LoopEvent> events = new List<LoopEvent>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref loop, "loop");
            Scribe_Values.Look(ref startTick, "startTick");
            Scribe_Values.Look(ref deathTick, "deathTick");
            Scribe_Values.Look(ref cause, "cause");
            Scribe_Collections.Look(ref events, "events", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) events ??= new List<LoopEvent>();
        }
    }

    /// <summary>What the holder brings back. Lives only in memory, handed from the dying game to the reloaded one.</summary>
    public class LoopCarry
    {
        public int holderId;
        public string checkpointName;
        public int checkpointTick;
        public int loops;
        public float miasma;
        public float trauma;
        public string cause;
        public Dictionary<SkillDef, float> xpGained = new Dictionary<SkillDef, float>();
        public List<ResearchProjectDef> research = new List<ResearchProjectDef>();
        public List<LoopEvent> events = new List<LoopEvent>();
        public List<LoopEntry> journal = new List<LoopEntry>();
        // Pride IF: the counters learned against whoever killed them. Greed IF: how practised the smile is.
        public Dictionary<string, int> counters = new Dictionary<string, int>();
        public float smile = -1f;
        // Arc 7: a loop that isn't Return by Death.
        public bool loveless;
        public int lovelessDeaths;
    }

    public static class LoopMemory
    {
        public static LoopCarry pending;
    }

    // ───────────────────────── Component ─────────────────────────

    public class RBDComponent : GameComponent
    {
        public static RBDComponent Instance => Current.Game?.GetComponent<RBDComponent>();

        public string checkpointName;
        public int checkpointTick = -1;
        public int holderId = -1;
        public int loops;
        public int replayUntil = -1;
        public Dictionary<SkillDef, float> xpAtCheckpoint = new Dictionary<SkillDef, float>();
        public List<ResearchProjectDef> researchAtCheckpoint = new List<ResearchProjectDef>();
        public List<LoopEvent> events = new List<LoopEvent>();
        public List<LoopEntry> journal = new List<LoopEntry>();
        public List<ResearchProjectDef> remembered = new List<ResearchProjectDef>();
        private List<int> recentColonistDeaths = new List<int>();
        public Dictionary<string, int> counters = new Dictionary<string, int>();
        public int lostSightUntil = -1, anchorTick = -1, lovelessDeaths;

        public RBDComponent(Game game) { }

        public bool Active => checkpointTick >= 0 && !checkpointName.NullOrEmpty();

        // Only the Multiplayer mod itself (not "compatibility" patches) makes reloading impossible.
        public static bool MultiplayerActive =>
            ModsConfig.ActiveModsInLoadOrder.Any(m => string.Equals(m.PackageIdPlayerFacing, "rwmt.Multiplayer", System.StringComparison.OrdinalIgnoreCase));

        public static bool Enabled =>
            RZMod.Settings.rbdEnabled && (!Find.GameInfo.permadeathMode || RZMod.Settings.rbdInPermadeath) && !MultiplayerActive;

        /// <summary>Everything that decides whether a return is possible, for the dev status action and the log.</summary>
        public string Diagnose()
        {
            Pawn h = Holder();
            string path = checkpointName.NullOrEmpty() ? "(none)" : GenFilePaths.FilePathForSavedGame(checkpointName);
            return $"enabled={RZMod.Settings.rbdEnabled}, permadeath={Find.GameInfo.permadeathMode} (allowed {RZMod.Settings.rbdInPermadeath}), multiplayer={MultiplayerActive}, "
                 + $"holder={h?.LabelShort ?? "none"}, checkpoint='{checkpointName}' at tick {checkpointTick} (now {Find.TickManager.TicksGame}), "
                 + $"file={path}, exists={(!checkpointName.NullOrEmpty() && File.Exists(path))}, loops={loops}, "
                 + $"threat on holder's map={(h?.MapHeld != null && GenHostility.AnyHostileActiveThreatToPlayer(h.MapHeld, false, false))}";
        }

        public static Pawn Holder()
        {
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
                if (WitchFactorUtility.FactorsOf(p).Any(f => f.Ext?.returnByDeath == true)) return p;
            return null;
        }

        public static bool IsHolder(Pawn p) => WitchFactorUtility.FactorsOf(p).Any(f => f.Ext?.returnByDeath == true);

        private string CheckpointFileName() =>
            GenText.SanitizeFilename("ReZero Checkpoint - " + (Faction.OfPlayerSilentFail?.Name ?? "colony"));

        public bool CheckpointExists => Active && File.Exists(GenFilePaths.FilePathForSavedGame(checkpointName));

        // ── Satella's choice: when to set the checkpoint. Never announced. ──

        public bool WantsCheckpoint()
        {
            if (!Enabled) return false;
            Pawn h = Holder();
            if (h == null || h.Downed || h.InMentalState) return false;
            float days = checkpointTick < 0 ? 999f : (Find.TickManager.TicksGame - checkpointTick) / (float)GenDate.TicksPerDay;
            // Never during a fight, unless it has been far too long.
            bool threat = h.MapHeld != null && GenHostility.AnyHostileActiveThreatToPlayer(h.MapHeld, false, false);
            if (threat && days < RZMod.Settings.rbdCheckpointMaxDays + 3f) return false;
            if (checkpointTick < 0) return true;
            float min = RZMod.Settings.rbdCheckpointMinDays, max = Mathf.Max(min + 0.5f, RZMod.Settings.rbdCheckpointMaxDays);
            if (days < min) return false;
            return Rand.Chance(Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(min, max, days)));
        }

        /// <summary>Record the checkpoint's state into this game, so the save written right after is self-consistent.</summary>
        public void Place()
        {
            Pawn h = Holder();
            if (h == null) return;
            checkpointName = CheckpointFileName();
            checkpointTick = Find.TickManager.TicksGame;
            holderId = h.thingIDNumber;
            xpAtCheckpoint.Clear();
            if (h.skills != null) foreach (SkillRecord s in h.skills.skills) xpAtCheckpoint[s.def] = s.XpTotalEarned;
            researchAtCheckpoint = DefDatabase<ResearchProjectDef>.AllDefsListForReading.Where(r => r.IsFinished).ToList();
            events.Clear();
        }

        /// <summary>Set and write a checkpoint now. The save is queued behind whatever is running, under the same "Autosaving" text.</summary>
        public void WriteCheckpoint()
        {
            Place();
            string name = checkpointName;
            if (name.NullOrEmpty()) return;
            LongEventHandler.QueueLongEvent(() =>
            {
                try { GameDataSaveLoader.SaveGame(name); }
                catch (System.Exception e) { Log.Error($"[Re:Zero] Writing the Return by Death checkpoint failed: {e}"); }
            }, "Autosaving", false, null);
        }

        /// <summary>Called right after the game starts a normal autosave: the best moment to hide a checkpoint.</summary>
        public void Notify_VanillaAutosave()
        {
            // While the Witch can't see them, nothing moves the point they return to but danger.
            if (Loveless.LostSight(this)) return;
            if (WantsCheckpoint()) WriteCheckpoint();
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 250 == 61) Loveless.Tick(this, now);
            if (now % 2500 != 1777) return;
            if (Loveless.LostSight(this)) return;
            // If autosaves are off or rare, Satella still marks a point, disguised as an autosave.
            if (!Enabled || Holder() == null) return;
            bool overdue = checkpointTick < 0 || !CheckpointExists
                           || (now - checkpointTick) > (RZMod.Settings.rbdCheckpointMaxDays + 1f) * GenDate.TicksPerDay;
            if (overdue && WantsCheckpoint()) WriteCheckpoint();
        }

        // ── Recording the timeline ──

        public void RecordIncident(IncidentDef def, IncidentParms parms)
        {
            if (!Active || parms == null) return;
            var e = new LoopEvent
            {
                tick = Find.TickManager.TicksGame,
                incident = def,
                points = parms.points,
                strategy = parms.raidStrategy,
                arrival = parms.raidArrivalMode,
                factionId = parms.faction?.loadID ?? -1,
                hasSeed = parms.pawnGroupMakerSeed.HasValue,
                seed = parms.pawnGroupMakerSeed ?? 0,
                spawnCenter = parms.spawnCenter,
            };
            if (parms.target is Map m) e.mapId = m.uniqueID;
            else if (parms.target is World) e.worldTarget = true;
            else return;   // caravans move on; their incidents can't be replayed meaningfully
            e.text = def.LabelCap + (parms.faction != null ? $" ({parms.faction.Name})" : "");
            events.Add(e);
        }

        public void RecordDeath(Pawn p, DamageInfo? dinfo)
        {
            int now = Find.TickManager.TicksGame;
            recentColonistDeaths.Add(now);
            recentColonistDeaths.RemoveAll(t => now - t > GenDate.TicksPerDay);
            if (!Active) return;
            events.Add(new LoopEvent { tick = now, isDeath = true, text = "RZ_JournalDied".Translate(p.LabelShortCap, CauseOf(dinfo)) });
        }

        public int DeathsToday => recentColonistDeaths.Count;

        public static string CauseOf(DamageInfo? dinfo) => dinfo?.Def?.label ?? "RZ_CauseUnknown".Translate().ToString();

        // ── Death and return ──

        /// <summary>
        /// Taken alive by another faction: the Witch won't let her chosen be carried off. The loop resets as if
        /// they had died. Without a checkpoint nothing happens, and they can still be rescued the normal way.
        /// </summary>
        public void OnHolderTaken(Pawn holder, Map map, IntVec3 cell)
        {
            if (!Enabled || !CheckpointExists)
            {
                Log.Message("[Re:Zero] Return by Death holder kidnapped, no return possible. " + Diagnose());
                return;
            }
            events.Add(new LoopEvent { tick = Find.TickManager.TicksGame, isDeath = true, text = "RZ_JournalTaken".Translate(holder.LabelShortCap) });
            OnHolderDied(holder, null, "RZ_CauseKidnapped".Translate().ToString(), map, cell);
        }

        private int handledDeathOf = -1, handledDeathTick = -99999;

        /// <summary>
        /// The holder died. Reached two ways (the Witch Factor gene hearing of the death, and the kill itself), so
        /// whichever comes first wins and the other is ignored. Wherever it happened: at home, at an enemy base, in a caravan.
        /// </summary>
        public void QueueHolderDeath(Pawn holder, DamageInfo? dinfo)
        {
            if (holder == null) return;
            int now = Find.TickManager.TicksGame;
            if (handledDeathOf == holder.thingIDNumber && now - handledDeathTick < 600) return;
            handledDeathOf = holder.thingIDNumber;
            handledDeathTick = now;
            Map map = holder.MapHeld;
            IntVec3 cell = holder.PositionHeld;
            WitchFactorComponent comp = WitchFactorComponent.Instance;
            if (comp == null) { OnHolderDied(holder, dinfo, null, map, cell); return; }
            comp.Defer(() =>
            {
                try { OnHolderDied(holder, dinfo, null, map, cell); }
                catch (System.Exception e) { Log.Error($"[Re:Zero] Return by Death failed to start: {e}\n{Diagnose()}"); }
            });
        }

        public void OnHolderDied(Pawn holder, DamageInfo? dinfo, string cause = null, Map focusMap = null, IntVec3 focusCell = default)
        {
            if (!Enabled || !CheckpointExists)
            {
                Log.Warning("[Re:Zero] Return by Death: no return possible. " + Diagnose());
                Window_RBDCinematic.Begin(null, holder, focusMap, focusCell);
                return;
            }
            var carry = new LoopCarry
            {
                holderId = holderId,
                checkpointName = checkpointName,
                checkpointTick = checkpointTick,
                loops = loops + 1,
                cause = cause ?? CauseOf(dinfo),
                miasma = (holder.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_Miasma)?.Severity ?? 0f) + RZMod.Settings.rbdMiasmaPerDeath,
                trauma = (holder.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_LoopTrauma)?.Severity ?? 0f) + 0.12f,
            };
            if (holder.skills != null)
                foreach (SkillRecord s in holder.skills.skills)
                    if (xpAtCheckpoint.TryGetValue(s.def, out float before) && s.XpTotalEarned > before) carry.xpGained[s.def] = s.XpTotalEarned - before;
            carry.research = DefDatabase<ResearchProjectDef>.AllDefsListForReading.Where(r => r.IsFinished && !researchAtCheckpoint.Contains(r)).ToList();
            carry.events = events.Where(e => e.tick >= checkpointTick).ToList();
            carry.journal = journal.ToList();
            carry.journal.Add(new LoopEntry
            {
                loop = carry.loops,
                startTick = checkpointTick,
                deathTick = Find.TickManager.TicksGame,
                cause = carry.cause,
                events = carry.events.ToList(),
            });
            while (carry.journal.Count > 6) carry.journal.RemoveAt(0);
            carry.counters = new Dictionary<string, int>(counters);
            IFRoutes.CountDeath(carry.counters, dinfo);
            carry.smile = IFRoutes.SmileAfterDeath(holder);
            if (Loveless.Applies(this))
            {
                // Not Return by Death: no arms, no "I love you". The same moment, again.
                carry.loveless = true;
                carry.lovelessDeaths = lovelessDeaths + 1;
                Find.WindowStack.Add(new Window_LovelessLoop(carry));
                return;
            }
            Window_RBDCinematic.Begin(carry, holder, focusMap, focusCell);
        }

        public override void LoadedGame()
        {
            LoopCarry c = LoopMemory.pending;
            if (c == null || c.checkpointName != checkpointName) return;
            LoopMemory.pending = null;
            loops = c.loops;
            journal = c.journal;
            checkpointTick = c.checkpointTick;
            counters = c.counters ?? new Dictionary<string, int>();
            lovelessDeaths = c.loveless ? c.lovelessDeaths : 0;
            events.Clear();
            // LoadedGame runs on the loading thread. Anything that touches pawns (skills, hediffs, thoughts) makes
            // other mods react with textures and motes, which must happen on the main thread: wait for the load to end.
            LongEventHandler.ExecuteWhenFinished(() => ApplyReturn(c));
        }

        private void ApplyReturn(LoopCarry c)
        {
            Pawn h = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.FirstOrDefault(p => p.thingIDNumber == c.holderId);
            if (h == null) { Window_ReturnFlash.Play(); return; }

            // What the mind keeps: part of the skill, the research it saw finished, the pain, the scent.
            if (h.skills != null)
                foreach (var kv in c.xpGained)
                    h.skills.GetSkill(kv.Key)?.Learn(kv.Value * RZMod.Settings.rbdXpCarry, true, true);
            foreach (ResearchProjectDef r in c.research) if (!remembered.Contains(r)) remembered.Add(r);
            SetSeverity(h, RZ_RBDDefOf.RZ_Miasma, c.miasma);
            SetSeverity(h, RZ_RBDDefOf.RZ_LoopTrauma, c.trauma);
            var pain = (Hediff_PhantomPain)HediffMaker.MakeHediff(RZ_RBDDefOf.RZ_PhantomPain, h);
            pain.cause = c.cause;
            Hediff oldPain = h.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_PhantomPain);
            if (oldPain != null) h.health.RemoveHediff(oldPain);
            h.health.AddHediff(pain);
            h.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_RBDDefOf.RZ_RememberedDeath);
            h.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_RBDDefOf.RZ_TheyDontRemember);

            IFRoutes.OnReturn(h, c);
            Loveless.OnReturn(h, c);
            if (RZMod.Settings.rbdReplay) Replay(c.events);
            Window_ReturnFlash.Play();
            Messages.Message("RZ_Returned".Translate(h.Named("PAWN"), c.loops), h, MessageTypeDefOf.NeutralEvent, false);
        }

        private static void SetSeverity(Pawn p, HediffDef def, float sev)
        {
            if (sev <= 0f) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) { h = HediffMaker.MakeHediff(def, p); h.Severity = sev; p.health.AddHediff(h); }
            else h.Severity = sev;
        }

        /// <summary>The world repeats: everything that happened last time is queued to happen again.</summary>
        private void Replay(List<LoopEvent> past)
        {
            int now = Find.TickManager.TicksGame;
            foreach (LoopEvent e in past.Where(x => !x.isDeath && x.incident != null && x.tick > now))
            {
                IIncidentTarget target = e.worldTarget ? (IIncidentTarget)Find.World : Find.Maps.FirstOrDefault(m => m.uniqueID == e.mapId);
                if (target == null) continue;
                var parms = new IncidentParms
                {
                    target = target,
                    points = e.points,
                    forced = true,
                    faction = e.factionId >= 0 ? Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.loadID == e.factionId) : null,
                    raidStrategy = e.strategy,
                    raidArrivalMode = e.arrival,
                    spawnCenter = e.spawnCenter,
                };
                if (e.hasSeed) parms.pawnGroupMakerSeed = e.seed;
                if (Find.Storyteller.incidentQueue.Add(e.incident, e.tick, parms, 2500)) replayUntil = Mathf.Max(replayUntil, e.tick);
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref checkpointName, "checkpointName");
            Scribe_Values.Look(ref checkpointTick, "checkpointTick", -1);
            Scribe_Values.Look(ref holderId, "holderId", -1);
            Scribe_Values.Look(ref loops, "loops");
            Scribe_Values.Look(ref replayUntil, "replayUntil", -1);
            Scribe_Collections.Look(ref xpAtCheckpoint, "xpAtCheckpoint", LookMode.Def, LookMode.Value);
            Scribe_Collections.Look(ref researchAtCheckpoint, "researchAtCheckpoint", LookMode.Def);
            Scribe_Collections.Look(ref events, "events", LookMode.Deep);
            Scribe_Collections.Look(ref journal, "journal", LookMode.Deep);
            Scribe_Collections.Look(ref remembered, "remembered", LookMode.Def);
            Scribe_Collections.Look(ref recentColonistDeaths, "recentColonistDeaths", LookMode.Value);
            Scribe_Collections.Look(ref counters, "counters", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref lostSightUntil, "lostSightUntil", -1);
            Scribe_Values.Look(ref anchorTick, "anchorTick", -1);
            Scribe_Values.Look(ref lovelessDeaths, "lovelessDeaths");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                counters ??= new Dictionary<string, int>();
                xpAtCheckpoint ??= new Dictionary<SkillDef, float>();
                researchAtCheckpoint ??= new List<ResearchProjectDef>();
                events ??= new List<LoopEvent>();
                journal ??= new List<LoopEntry>();
                remembered ??= new List<ResearchProjectDef>();
                recentColonistDeaths ??= new List<int>();
                researchAtCheckpoint.RemoveAll(r => r == null);
                remembered.RemoveAll(r => r == null);
            }
        }
    }

    // ───────────────────────── Hediffs & thoughts ─────────────────────────

    public class Hediff_PhantomPain : HediffWithComps
    {
        public string cause;
        public override string LabelInBrackets => cause;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref cause, "cause");
        }
    }

    /// <summary>The Witch's scent. Beasts go wild near it; it draws a dark haze around the holder.</summary>
    public class Hediff_Miasma : HediffWithComps
    {
        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (!pawn.Spawned) return;
            if (Severity >= 0.5f && pawn.IsHashIntervalTick(300, delta))
                FleckMaker.ThrowDustPuffThick(pawn.DrawPos, pawn.Map, 1.2f, new Color(0.08f, 0.06f, 0.1f, 0.6f));
            if (!pawn.IsHashIntervalTick(2500, delta) || !Rand.Chance(Severity * 0.15f)) return;
            Pawn beast = pawn.Map.mapPawns.AllPawnsSpawned
                .Where(a => a.RaceProps.Animal && a.Faction == null && !a.Downed && !a.InMentalState && a.Position.InHorDistOf(pawn.Position, 25f))
                .RandomElementWithFallback();
            if (beast != null && beast.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, "RZ_MiasmaReason".Translate(), true, false, false, null, false, false, false))
                Messages.Message("RZ_MiasmaBeast".Translate(beast.LabelShort, pawn.Named("PAWN")), beast, MessageTypeDefOf.ThreatSmall);
        }
    }

    /// <summary>The psychically sensitive can smell the Witch on the holder, and don't like it.</summary>
    public class ThoughtWorker_MiasmaScent : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (p.GetStatValue(StatDefOf.PsychicSensitivity) < 1.3f) return ThoughtState.Inactive;
            Hediff m = other.health?.hediffSet?.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_Miasma);
            if (m == null) return ThoughtState.Inactive;
            return ThoughtState.ActiveAtStage(m.Severity >= 0.6f ? 2 : m.Severity >= 0.25f ? 1 : 0);
        }
    }

    // ───────────────────────── Mental breaks ─────────────────────────

    public class MentalBreakWorker_Confession : MentalBreakWorker
    {
        public override bool BreakCanOccur(Pawn pawn) =>
            base.BreakCanOccur(pawn) && RBDComponent.IsHolder(pawn) && pawn.Spawned && MentalState_Confession.FindListener(pawn) != null;
    }

    /// <summary>Base for the two Return by Death states: they drive their own job, then end themselves.</summary>
    public abstract class MentalState_RBD : MentalState
    {
        protected abstract JobDef JobDef { get; }
        protected abstract Job MakeJob();

        public override void MentalStateTick(int delta)
        {
            base.MentalStateTick(delta);
            if (!pawn.IsHashIntervalTick(60, delta) || !pawn.Spawned || pawn.Downed) return;
            if (pawn.CurJobDef == JobDef) return;
            Job j = MakeJob();
            if (j == null) { RecoverFromState(); return; }
            pawn.jobs.StartJob(j, JobCondition.InterruptForced);
        }
    }

    /// <summary>Can't keep it in anymore: goes to the person they trust most to tell them everything.</summary>
    public class MentalState_Confession : MentalState_RBD
    {
        protected override JobDef JobDef => RZ_RBDDefOf.RZ_Confess;

        public static Pawn FindListener(Pawn p) => p.Map?.mapPawns.FreeColonistsSpawned
            .Where(o => o != p && !o.Downed && !o.Dead && p.CanReach(o, PathEndMode.Touch, Danger.Deadly))
            .OrderByDescending(o => p.relations?.OpinionOf(o) ?? 0).FirstOrDefault();

        protected override Job MakeJob()
        {
            Pawn l = FindListener(pawn);
            return l == null ? null : JobMaker.MakeJob(RZ_RBDDefOf.RZ_Confess, l);
        }
    }

    /// <summary>Something unbearable happened. They go somewhere quiet to die and start over.</summary>
    public class MentalState_ForceReset : MentalState_RBD
    {
        protected override JobDef JobDef => RZ_RBDDefOf.RZ_EndItAll;

        protected override Job MakeJob()
        {
            IntVec3 spot = pawn.ownership?.OwnedBed != null && pawn.CanReach(pawn.ownership.OwnedBed, PathEndMode.OnCell, Danger.Deadly)
                ? pawn.ownership.OwnedBed.Position
                : CellFinder.RandomClosewalkCellNear(pawn.Position, pawn.Map, 12);
            return JobMaker.MakeJob(RZ_RBDDefOf.RZ_EndItAll, spot);
        }
    }

    public class JobDriver_Confess : JobDriver
    {
        private Pawn Listener => (Pawn)job.targetA.Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil talk = Toils_General.Wait(180, TargetIndex.A);
            talk.WithProgressBarToilDelay(TargetIndex.A);
            yield return talk;
            yield return Toils_General.Do(() =>
            {
                Taboo.Trigger(pawn, Listener);
                if (pawn.MentalStateDef == RZ_RBDDefOf.RZ_Confession) pawn.MentalState.RecoverFromState();
            });
        }
    }

    public class JobDriver_EndItAll : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            Toil steel = Toils_General.Wait(900);
            steel.WithProgressBarToilDelay(TargetIndex.A);
            yield return steel;
            yield return Toils_General.Do(() =>
            {
                if (pawn.MentalStateDef != RZ_RBDDefOf.RZ_ForceReset) return;
                pawn.Kill(new DamageInfo(DamageDefOf.Cut, 99f, 999f, -1f, pawn));
                if (!pawn.Dead) pawn.MentalState?.RecoverFromState();
            });
        }
    }

    // ───────────────────────── The taboo ─────────────────────────

    public static class Taboo
    {
        /// <summary>Time stops, a hand reaches out, and a heart is squeezed: always the holder's, sometimes the listener's for good.</summary>
        public static void Trigger(Pawn holder, Pawn listener)
        {
            Map map = holder.Map;
            if (RZMod.Settings.rbdSounds) RZ_RBDDefOf.RZ_RBD_CallOfTheWitch?.PlayOneShotOnCamera(map);
            if (map != null)
            {
                SlothUtility.ShowCrush(map, holder.Position, 1.2f);
                if (listener != null) SlothUtility.ShowCrush(map, listener.Position, 1.2f);
            }
            int loops = RBDComponent.Instance?.loops ?? 0;
            float chance = Mathf.Clamp(RZMod.Settings.rbdListenerDeath + 0.05f * loops, 0f, 0.75f);
            bool listenerDies = listener != null && !listener.Dead && Rand.Chance(chance);
            WitchFactorUtility.WitchsGrip(holder);
            WitchFactorUtility.AddStrain(holder, 0.4f, WitchFactorUtility.FactorsOf(holder).FirstOrDefault(f => f.Ext?.returnByDeath == true)?.def);
            if (listenerDies)
            {
                BodyPartRecord heart = GreedUtility.Heart(listener);
                listener.Kill(new DamageInfo(RZ_RBDDefOf.RZ_WitchsHand, 99f, 999f, -1f, null, heart));
                Find.LetterStack.ReceiveLetter("RZ_TabooDeathLabel".Translate(), "RZ_TabooDeath".Translate(holder.Named("HOLDER"), listener.Named("LISTENER")),
                    LetterDefOf.Death, new LookTargets(holder, listener));
            }
            else
                Find.LetterStack.ReceiveLetter("RZ_TabooLabel".Translate(), "RZ_Taboo".Translate(holder.Named("HOLDER"), (listener?.LabelShort ?? "").Named("LISTENER")),
                    LetterDefOf.NegativeEvent, holder);
        }
    }

    // ───────────────────────── Loop Journal ─────────────────────────
    // A cheap notebook: off-white ruled paper, a red margin, graphite text. Nothing like the Witch Cult's gospels.

    public class Dialog_LoopJournal : Window
    {
        private static readonly Color Paper = new Color(0.95f, 0.94f, 0.9f);
        private static readonly Color Rule = new Color(0.55f, 0.65f, 0.78f, 0.45f);
        private static readonly Color MarginLine = new Color(0.85f, 0.3f, 0.3f, 0.7f);
        private static readonly Color Graphite = new Color(0.22f, 0.22f, 0.24f);
        private static readonly Color Red = new Color(0.7f, 0.12f, 0.12f);
        private Vector2 scroll;

        public Dialog_LoopJournal()
        {
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            doWindowBackground = false;
            drawShadow = true;
        }

        public override Vector2 InitialSize => new Vector2(620f, 680f);

        private static string When(int tick) => "RZ_JournalWhen".Translate(tick / GenDate.TicksPerDay + 1, tick % GenDate.TicksPerDay / GenDate.TicksPerHour);

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawBoxSolid(inRect, Paper);
            const float line = 22f;
            for (float y = inRect.y + 64f; y < inRect.yMax; y += line)
            {
                GUI.color = Rule; Widgets.DrawLineHorizontal(inRect.x, y, inRect.width);
            }
            GUI.color = MarginLine; Widgets.DrawLineVertical(inRect.x + 48f, inRect.y, inRect.height);
            GUI.color = Graphite;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x + 60f, inRect.y + 14f, inRect.width - 80f, 36f), "RZ_JournalTitle".Translate());
            Text.Font = GameFont.Small;

            var comp = RBDComponent.Instance;
            var lines = new List<(string text, Color color)>();
            if (comp == null || comp.journal.Count == 0) lines.Add(("RZ_JournalEmpty".Translate(), Graphite));
            else
                foreach (LoopEntry e in comp.journal.AsEnumerable().Reverse())
                {
                    lines.Add(("RZ_JournalLoop".Translate(e.loop, When(e.startTick), When(e.deathTick), e.cause), Red));
                    if (e.events.Count == 0) lines.Add(("    " + "RZ_JournalNothing".Translate(), Graphite));
                    foreach (LoopEvent ev in e.events)
                        lines.Add(($"    {When(ev.tick)}  —  {ev.text}", ev.isDeath ? Red : Graphite));
                    lines.Add(("", Graphite));
                }
            if (comp != null && comp.remembered.Any())
                lines.Add(("RZ_JournalResearch".Translate(string.Join(", ", comp.remembered.Select(r => r.label))), Graphite));

            Rect outR = new Rect(inRect.x + 56f, inRect.y + 64f - line + 2f, inRect.width - 66f, inRect.height - 70f);
            Rect view = new Rect(0f, 0f, outR.width - 16f, lines.Count * line + line);
            Widgets.BeginScrollView(outR, ref scroll, view);
            for (int i = 0; i < lines.Count; i++)
            {
                GUI.color = lines[i].color;
                Widgets.Label(new Rect(0f, (i + 1) * line - 18f, view.width, line), lines[i].text);
            }
            Widgets.EndScrollView();
            GUI.color = Color.white;
        }
    }

    // ───────────────────────── Hooks called from elsewhere ─────────────────────────

    public static class RBDHooks
    {
        private static readonly Texture2D JournalIcon = ContentFinder<Texture2D>.Get("ReZero/UI/LoopJournal");

        public static Command JournalCommand() => new Command_Action
        {
            defaultLabel = "RZ_JournalLabel".Translate(),
            defaultDesc = "RZ_JournalDesc".Translate(),
            icon = JournalIcon,
            action = () => Find.WindowStack.Add(new Dialog_LoopJournal()),
        };

        /// <summary>Any pawn died: record it, maybe hand a Witch Factor to the holder, maybe break the holder.</summary>
        public static void Notify_PawnKilled(Pawn dead, DamageInfo? dinfo)
        {
            var comp = RBDComponent.Instance;
            if (comp == null || !dead.RaceProps.Humanlike) return;
            if (dead.Faction == Faction.OfPlayerSilentFail) comp.RecordDeath(dead, dinfo);
            // The holder: a second, independent trigger for the return, in case the gene's death notice never came
            // (dying away from home, in a caravan, on a map that's about to close).
            if (RBDComponent.IsHolder(dead) && (dead.Faction == Faction.OfPlayerSilentFail || dead.HostFaction == Faction.OfPlayerSilentFail)
                && RevivalComponent.Instance?.IsPending(dead) != true)
            {
                comp.QueueHolderDeath(dead, dinfo);
                return;
            }

            Pawn holder = RBDComponent.Holder();
            if (holder == null || holder == dead || holder.Dead || !holder.Spawned || holder.InMentalState || !comp.CheckpointExists) return;
            var rel = holder.relations;
            bool loved = rel != null && (rel.DirectRelationExists(PawnRelationDefOf.Lover, dead) || rel.DirectRelationExists(PawnRelationDefOf.Spouse, dead)
                         || rel.DirectRelationExists(PawnRelationDefOf.Fiance, dead) || rel.FamilyByBlood.Contains(dead) || rel.OpinionOf(dead) >= 60);
            bool catastrophe = comp.DeathsToday >= 3;
            if ((loved || catastrophe) && Rand.Chance(RZMod.Settings.rbdResetChance))
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    if (!holder.Dead && !holder.InMentalState)
                        holder.mindState.mentalStateHandler.TryStartMentalState(RZ_RBDDefOf.RZ_ForceReset,
                            (loved ? "RZ_ResetReasonLoved" : "RZ_ResetReasonCatastrophe").Translate(dead.LabelShort), true, false, false, null, false, false, false);
                });
        }

        /// <summary>
        /// A sin bearer died near the Return by Death holder: the Witch Factor may find its way into them,
        /// the way Subaru came to hold Greed and Sloth. Returns true if it moved.
        /// </summary>
        public static bool TryAbsorb(Pawn dead, Gene_WitchFactor gene)
        {
            if (!RZMod.Settings.rbdAbsorb || gene.Ext?.returnByDeath == true || gene.Sin == null) return false;
            Pawn holder = RBDComponent.Holder();
            if (holder == null || holder == dead || holder.Dead || holder.MapHeld == null || holder.MapHeld != dead.MapHeld) return false;
            if (WitchFactorUtility.HasSin(holder, gene.Sin)) return false;
            SinDef sin = gene.Sin;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (dead.genes != null && dead.genes.GenesListForReading.Contains(gene)) dead.genes.RemoveGene(gene);
                // The same factor if it can fit, taken rather than chosen: it may not be compatible.
                GeneDef v = WitchFactorUtility.CanReceive(holder, gene.def, out _) ? gene.def : null;
                if (WitchFactorUtility.TryGrant(holder, sin, v, out _, notify: false, chosen: false))
                    Find.LetterStack.ReceiveLetter("RZ_AbsorbLabel".Translate(sin.label.CapitalizeFirst()),
                        "RZ_Absorb".Translate(dead.Named("DEAD"), holder.Named("HOLDER"), sin.label.Named("SIN")), LetterDefOf.NeutralEvent, holder);
            });
            return true;
        }
    }
}
