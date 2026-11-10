using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Arc 6, the end: once Louis has met the Return by Death holder in the white world, Gluttony moves on the tower,
    // and five things happen at once. None of them can be ignored, and solving one by sending your best fighter off
    // can make another impossible.
    //   1. A witchbeast horde, commanded by Gluttony, comes across the flower field (Meili can take it from them).
    //   2. Ley Batenkaitos, the Gourmet, inside the tower, eating names.
    //   3. Shaula, a tower rule broken, turns into the Crimson Scorpion.
    //   4. Roy Alphard eats Reid Astrea, and Reid takes his body: Reid loose in the tower, the body cracking under him.
    //   5. The Witch's shadow: a deadline. Deal with the other four before it comes, or it swallows the tower.
    // Beat all four and the shadow comes anyway, into the Green Room: for the holder, Louis, and whoever lies there
    // without a name.

    [DefOf]
    public static class RZ_CrisisDefOf
    {
        public static HediffDef RZ_VesselCracks;
        static RZ_CrisisDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CrisisDefOf));
    }

    public class TowerCrisis : MapComponent
    {
        public int scheduledAt = -1, startedAt = -1, deadline = -1;
        public bool done, hordeDone, gluttonyDone, scorpionDone, reidDone, calmed, meiliNoted;
        public List<Pawn> horde = new List<Pawn>();
        public List<Pawn> eatenByLey = new List<Pawn>();
        public Pawn ley, reid, scorpion;
        private int warned;

        public TowerCrisis(Map map) : base(map) { }
        public static TowerCrisis Of(Map map) => map?.GetComponent<TowerCrisis>();
        public bool Active => startedAt >= 0 && !done;

        public void Schedule(int at)
        {
            TowerInterior t = TowerInterior.Of(map);
            if (!RZMod.Settings.fiveObstacles || t == null || !t.active || t.conquered || done || startedAt >= 0 || scheduledAt >= 0) return;
            scheduledAt = at;
            Find.LetterStack.ReceiveLetter("RZ_CrisisSoonLabel".Translate(), "RZ_CrisisSoon".Translate(RZMod.Settings.obstaclesDelayHours), LetterDefOf.ThreatSmall, new TargetInfo(TowerLayout.Center(TowerFloor.GreenRoom), map));
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 60 != 29) return;
            if (scheduledAt >= 0 && now >= scheduledAt) { scheduledAt = -1; Start(now); }
            if (Active) Update(now);
        }

        // ───── Starting ─────

        private void Start(int now)
        {
            TowerInterior t = TowerInterior.Of(map);
            if (t == null || !t.active || t.conquered || done) return;
            startedAt = now;
            deadline = now + Mathf.Max(4, RZMod.Settings.obstaclesHours) * GenDate.TicksPerHour;
            ley = MakeLey();
            Horde(ley);
            reid = ReidInRoy();
            Scorpion();
            FxManager.Shake(2f);
            Find.LetterStack.ReceiveLetter("RZ_CrisisLabel".Translate(), "RZ_Crisis".Translate(Mathf.Max(4, RZMod.Settings.obstaclesHours)), LetterDefOf.ThreatBig,
                new LookTargets(new[] { ley, reid, scorpion }.Where(p => p != null && p.Spawned)));
        }

        private static Faction Cult => WitchCultDefs.Get() ?? Faction.OfAncientsHostile ?? Find.FactionManager.RandomEnemyFaction(false, false, true);

        private IntVec3 FloorCell(TowerFloor f) => TowerInterior.Arrival(map, f, null);

        /// <summary>Ley Batenkaitos, the Gourmet: inside the tower, on Shaula's floor, and very hungry.</summary>
        private Pawn MakeLey()
        {
            Faction f = Cult;
            var req = new PawnGenerationRequest(PawnKindDefOf.Villager, f, fixedGender: Gender.Male, fixedBiologicalAge: 16f, fixedChronologicalAge: 16f,
                canGeneratePawnRelations: false, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null);
            Pawn p = PawnGenerator.GeneratePawn(req);
            p.Name = new NameTriple("Ley", "Ley", "Batenkaitos");
            if (p.story != null) p.story.HairColor = new Color(0.35f, 0.22f, 0.14f);
            if (p.skills != null) { p.skills.GetSkill(SkillDefOf.Melee).Level = 17; p.skills.GetSkill(SkillDefOf.Shooting).Level = 8; }
            p.apparel?.DestroyAll();
            if (p.equipment != null)
            {
                p.equipment.DestroyAllEquipment();
                ThingDef knife = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Knife");
                if (knife != null) p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(knife, ThingDefOf.Steel));
            }
            SinDef g = DefDatabase<SinDef>.GetNamedSilentFail("RZ_Gluttony");
            GeneDef v = DefDatabase<GeneDef>.GetNamedSilentFail("RZ_WF_Gluttony_Gourmet");
            if (g != null) WitchFactorUtility.TryGrant(p, g, v, out _, notify: false, chosen: true);
            GenSpawn.Spawn(p, FloorCell(TowerFloor.Alcyone), map);
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, canKidnap: false, canTimeoutOrFlee: false, canSteal: false), map, new[] { p });
            return p;
        }

        /// <summary>The horde: witchbeasts out of the dunes across the flower field, Gluttony's to command.</summary>
        private void Horde(Pawn master)
        {
            string[] kinds = { "RZ_Wolgarm", "RZ_Wolgarm", "RZ_WolgarmLeader", "RZ_Guiltylowe", "RZ_Orthrus", "RZ_BlackWingedMouse", "RZ_BlackWingedMouse" };
            List<PawnKindDef> pool = kinds.Select(k => DefDatabase<PawnKindDef>.GetNamedSilentFail(k)).Where(k => k != null).ToList();
            if (pool.Count == 0) { hordeDone = true; return; }
            int n = Mathf.Clamp(12 + 2 * map.mapPawns.FreeColonistsSpawnedCount, 12, 30);
            HediffDef cmd = RZ_GlutBeastDefOf.RZ_GluttonyCommanded;
            for (int i = 0; i < n; i++)
            {
                IntVec3 near = new IntVec3(Rand.Range(14, DunesZones.EastX - 14), 0, Rand.Range(map.Size.z - 20, map.Size.z - 6));
                IntVec3 at = CellFinder.RandomClosewalkCellNear(near, map, 6, x => DunesZones.InField(x) && x.Standable(map));
                if (!at.IsValid || !DunesZones.InField(at)) continue;
                Pawn b = PawnGenerator.GeneratePawn(pool.RandomElement(), null);
                GenSpawn.Spawn(b, at, map);
                if (cmd != null && master != null)
                {
                    var h = (Hediff_DemonControlled)HediffMaker.MakeHediff(cmd, b);
                    h.master = master;
                    b.health.AddHediff(h);
                }
                b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                horde.Add(b);
            }
        }

        /// <summary>Roy Alphard ate Reid Astrea on Electra's floor, and Reid ate him back. The body won't hold for long.</summary>
        private Pawn ReidInRoy()
        {
            Pawn r = TowerInterior.MakeReid();
            if (r == null) { reidDone = true; return null; }
            if (RZ_TowerInDefOf.RZ_ReidSpecter != null)
            {
                Hediff s = r.health.hediffSet.GetFirstHediffOfDef(RZ_TowerInDefOf.RZ_ReidSpecter);
                if (s != null) r.health.RemoveHediff(s);
            }
            if (RZ_CrisisDefOf.RZ_VesselCracks != null) r.health.AddHediff(RZ_CrisisDefOf.RZ_VesselCracks);
            GenSpawn.Spawn(r, FloorCell(TowerFloor.Electra), map);
            r.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, null, forced: true, forceWake: true);
            return r;
        }

        /// <summary>Somebody broke the tower's rules. Shaula's eyes split into six, she starts to steam, and she isn't Shaula any more.</summary>
        private void Scorpion()
        {
            Pawn shaula = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.RaceProps.Humanlike && ShaulaUtility.IsShaula(p));
            if (shaula != null)
            {
                ShaulaUtility.Transform(shaula);
                scorpion = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.health.hediffSet.GetFirstHediff<Hediff_ScorpionForm>()?.original == shaula);
                Hediff_ScorpionForm form = scorpion?.health.hediffSet.GetFirstHediff<Hediff_ScorpionForm>();
                if (form != null) form.revertAt = int.MaxValue;   // not until she's brought down
            }
            else if (RZ_ShaulaDefOf.RZ_CrimsonScorpion != null)
            {
                IntVec3 at = CellFinder.RandomClosewalkCellNear(TowerLayout.DunesCenter + new IntVec3(0, 0, -28), map, 6, x => DunesZones.InField(x));
                scorpion = PawnGenerator.GeneratePawn(RZ_ShaulaDefOf.RZ_CrimsonScorpion, Faction.OfAncientsHostile);
                scorpion.Name = new NameSingle("Crimson Scorpion");
                scorpion.gender = Gender.Female;
                GenSpawn.Spawn(scorpion, at, map);
            }
            if (scorpion == null) { scorpionDone = true; return; }
            scorpion.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true, true);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = scorpion.DrawPos, col = new Color(0.9f, 0.15f, 0.15f), radius = 2.5f, sparks = 24 });
        }

        // ───── While it lasts ─────

        private static bool Out(Pawn p) => p == null || p.Dead || p.Downed || !p.Spawned || p.Destroyed;

        private void Update(int now)
        {
            TowerInterior t = TowerInterior.Of(map);
            // 1. The horde.
            horde.RemoveAll(b => b == null || b.Dead || b.Destroyed);
            if (!hordeDone)
            {
                MeiliTakesThem(now);
                if (now % 2500 < 60) GateIn();
                if (horde.Count(b => !Out(b) && b.Faction != Faction.OfPlayer && b.InAggroMentalState) <= 2) Solved(ref hordeDone, "RZ_CrisisHordeDone");
            }
            // The trial rewritten from Maia: the horde is no longer being driven at the tower.
            if (!calmed && t != null && t.conquered)
            {
                calmed = true;
                foreach (Pawn b in horde.Where(b => !Out(b) && b.Faction != Faction.OfPlayer)) b.MentalState?.RecoverFromState();
                Solved(ref hordeDone, "RZ_CrisisRulesRewritten");
            }
            // 2. Ley, eating names.
            if (!Out(ley))
            {
                if (now % 240 < 60) EatName();
                if (now % 3000 < 60) Hop(ley);
            }
            // 4. Reid, in Roy's body, cracking.
            if (!Out(reid))
            {
                if (!reid.InMentalState) reid.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, null, forced: true, forceWake: true);
                if (now % 4000 < 60) Hop(reid);
            }
            else if (!reidDone) Solved(ref reidDone, "RZ_CrisisReidDone");
            if (!gluttonyDone && Out(ley) && reidDone)
            {
                Solved(ref gluttonyDone, "RZ_CrisisGluttonyDone");
                // Ley defeated: the names he ate come back.
                if (RZ_GluttonyDefOf.RZ_NameEaten != null)
                    foreach (Pawn v in eatenByLey.Where(v => v != null && !v.Dead))
                    {
                        Hediff h = v.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_NameEaten);
                        if (h != null) v.health.RemoveHediff(h);
                    }
            }
            // 3. The scorpion.
            if (!scorpionDone && (scorpion == null || scorpion.Dead || scorpion.Destroyed || !scorpion.Spawned))
                Solved(ref scorpionDone, t != null && t.conquered ? "RZ_CrisisScorpionDoneRules" : "RZ_CrisisScorpionDone");
            // 5. The shadow.
            if (hordeDone && gluttonyDone && scorpionDone && reidDone) { Win(); return; }
            int left = deadline - now;
            if (warned < 1 && left < 6 * GenDate.TicksPerHour) { warned = 1; Messages.Message("RZ_CrisisShadowNear".Translate(6), MessageTypeDefOf.ThreatBig); }
            if (warned < 2 && left < 2 * GenDate.TicksPerHour) { warned = 2; Messages.Message("RZ_CrisisShadowNear".Translate(2), MessageTypeDefOf.ThreatBig); }
            if (left < 2 * GenDate.TicksPerHour && FxManager.On && now % 300 < 60)
            {
                IntVec3 c = TowerLayout.Center(TowerFloor.GreenRoom) + new IntVec3(Rand.Range(-8, 9), 0, Rand.Range(-8, 9));
                FxManager.Add(map, new FxShadowPool { at = c.ToVector3Shifted(), radius = Rand.Range(1.5f, 3.5f) });
            }
            if (left <= 0) Lose();
        }

        private void Solved(ref bool flag, string key)
        {
            if (flag) return;
            flag = true;
            Messages.Message(key.Translate(), MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>Meili's protection, turned on Gluttony's horde: one by one, they stop being Gluttony's and become hers.</summary>
        private void MeiliTakesThem(int now)
        {
            if (now % 600 >= 60) return;
            Pawn meili = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => !p.Downed && p.abilities?.abilities.Any(a => a.CompOfType<CompAbilityEffect_DemonManipulation>() != null) == true);
            if (meili == null || RZ_DPDefOf.RZ_DemonControlled == null) return;
            foreach (Pawn b in horde.Where(b => !Out(b) && b.Faction != Faction.OfPlayer && b.Position.InHorDistOf(meili.Position, 30f)).Take(2).ToList())
            {
                Hediff old = b.health.hediffSet.GetFirstHediffOfDef(RZ_GlutBeastDefOf.RZ_GluttonyCommanded);
                if (old != null) b.health.RemoveHediff(old);
                b.MentalState?.RecoverFromState();
                b.SetFaction(Faction.OfPlayer);
                var h = (Hediff_DemonControlled)HediffMaker.MakeHediff(RZ_DPDefOf.RZ_DemonControlled, b);
                h.master = meili;
                b.health.AddHediff(h);
                FleckMaker.ThrowDustPuffThick(b.DrawPos, map, 1.5f, new Color(0.55f, 0.3f, 0.6f));
            }
            if (!meiliNoted) { meiliNoted = true; Messages.Message("RZ_CrisisMeili".Translate(meili.Named("PAWN")), meili, MessageTypeDefOf.PositiveEvent); }
        }

        /// <summary>Beasts at the gate get in: straight into the entrance hall.</summary>
        private void GateIn()
        {
            Thing gate = RZ_TowerDefOf.RZ_TowerGate != null ? map.listerThings.ThingsOfDef(RZ_TowerDefOf.RZ_TowerGate).FirstOrDefault() : null;
            if (gate == null) return;
            bool any = false;
            foreach (Pawn b in horde.Where(b => !Out(b) && b.Faction != Faction.OfPlayer && b.Position.InHorDistOf(gate.Position, 7f)).ToList())
            {
                TowerInterior.Move(b, FloorCell(TowerFloor.Celaeno));
                any = true;
            }
            if (any) Messages.Message("RZ_CrisisInside".Translate(), MessageTypeDefOf.ThreatBig);
        }

        /// <summary>Ley's mouth on someone's neck: their name, gone from everyone else's memory.</summary>
        private void EatName()
        {
            if (RZ_GluttonyDefOf.RZ_NameEaten == null || eatenByLey.Count >= 3) return;
            Pawn v = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.Position.AdjacentTo8WayOrInside(ley.Position) && !p.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten));
            if (v == null) return;
            var h = (Hediff_NameEaten)HediffMaker.MakeHediff(RZ_GluttonyDefOf.RZ_NameEaten, v);
            h.Erase(v);
            v.health.AddHediff(h);
            eatenByLey.Add(v);
            Messages.Message("RZ_CrisisNameEaten".Translate(v.Named("PAWN")), v, MessageTypeDefOf.ThreatBig);
        }

        /// <summary>Nobody on their floor: they go looking (Ley leaps, Reid just walks wherever he likes).</summary>
        private void Hop(Pawn p)
        {
            TowerFloor? here = TowerLayout.FloorAt(p.Position);
            var counts = new Dictionary<TowerFloor, int>();
            foreach (Pawn c in map.mapPawns.FreeColonistsSpawned)
            {
                TowerFloor? f = TowerLayout.FloorAt(c.Position);
                if (f == null || f == TowerFloor.Corridor || f == TowerFloor.WhiteRoom) continue;
                counts.TryGetValue(f.Value, out int n);
                counts[f.Value] = n + 1;
            }
            if (counts.Count == 0 || (here != null && counts.ContainsKey(here.Value))) return;
            TowerFloor to = counts.OrderByDescending(kv => kv.Value).First().Key;
            if (FxManager.On) FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 1.2f, col = new Color(0.4f, 0.1f, 0.15f, 0.5f), puffs = 6, life = 1f });
            TowerInterior.Move(p, FloorCell(to));
        }

        // ───── How it ends ─────

        /// <summary>All four dealt with. And then the shadow comes up out of the Green Room floor anyway.</summary>
        private void Win()
        {
            done = true;
            CorridorState s = CorridorState.I;
            Find.LetterStack.ReceiveLetter("RZ_CrisisWonLabel".Translate(), "RZ_CrisisWon".Translate(), LetterDefOf.PositiveEvent, new TargetInfo(TowerLayout.Center(TowerFloor.GreenRoom), map));
            if (s == null) return;
            s.towerMap = map.uniqueID;
            if (s.louisBroken && s.louis == null) s.louisAppearAt = Find.TickManager.TicksGame + 250;
            s.shadowAt = Find.TickManager.TicksGame + 2500;
        }

        /// <summary>Too late: the shadow swallows the tower. The holder dies in it (and comes back, if they can).
        /// Everyone else is spat out on the sand, barely alive.</summary>
        private void Lose()
        {
            done = true;
            Pawn holder = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => RBDComponent.IsHolder(p) && TowerLayout.Inside(p.Position));
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => TowerLayout.Inside(p.Position)).ToList())
            {
                if (p == holder) continue;
                if (p.Faction == Faction.OfPlayer)
                {
                    IntVec3 to = CellFinder.RandomClosewalkCellNear(TowerLayout.DunesCenter + new IntVec3(0, 0, -20), map, 8, x => DunesZones.InField(x));
                    TowerInterior.Move(p, to);
                    p.health.AddHediff(HediffDefOf.Anesthetic);
                    p.TakeDamage(new DamageInfo(DamageDefOf.Crush, 8f, 0f, -1f, null));
                }
                else if (p == ley || p == reid || horde.Contains(p)) p.Destroy();
            }
            Find.LetterStack.ReceiveLetter("RZ_CrisisLostLabel".Translate(), "RZ_CrisisLost".Translate(), LetterDefOf.ThreatBig, new TargetInfo(TowerLayout.Center(TowerFloor.GreenRoom), map));
            if (holder != null) holder.Kill(new DamageInfo(DamageDefOf.Crush, 9999f, 999f, -1f, null));
        }

        // ───── The five, on a scrap of paper ─────

        private static Texture2D paper;
        private static readonly Color Ink = new Color(0.16f, 0.12f, 0.14f), InkRed = new Color(0.48f, 0.08f, 0.1f), Faint = new Color(0.4f, 0.34f, 0.32f);

        public override void MapComponentOnGUI()
        {
            if (!Active || Find.CurrentMap != map || WorldRendererUtility.WorldSelected) return;
            paper ??= ContentFinder<Texture2D>.Get("ReZero/UI/Register/Paper", false) ?? BaseContent.WhiteTex;
            Rect r = new Rect(12f, 96f, 250f, 186f);
            GUI.color = Color.white;
            GUI.DrawTexture(r, paper);
            Rect inner = r.ContractedBy(20f, 14f);
            Text.Font = GameFont.Small;
            GUI.color = Ink;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "RZ_CrisisTitle".Translate());
            int left = Mathf.Max(0, deadline - Find.TickManager.TicksGame);
            Text.Font = GameFont.Tiny;
            GUI.color = InkRed;
            Widgets.Label(new Rect(inner.x, inner.y + 22f, inner.width, 18f), "RZ_CrisisClock".Translate((left / (float)GenDate.TicksPerHour).ToString("0.0")));
            var rows = new[] { ("RZ_CrisisRow1", hordeDone), ("RZ_CrisisRow2", gluttonyDone), ("RZ_CrisisRow3", scorpionDone), ("RZ_CrisisRow4", reidDone), ("RZ_CrisisRow5", false) };
            for (int i = 0; i < rows.Length; i++)
            {
                var (key, ok) = rows[i];
                Rect row = new Rect(inner.x, inner.y + 44f + i * 20f, inner.width, 20f);
                GUI.color = ok ? Faint : Ink;
                string label = (i + 1) + ". " + key.Translate();
                Widgets.Label(row, label);
                if (ok)
                {
                    float w = Text.CalcSize(label).x + 4f;
                    Widgets.DrawLine(new Vector2(row.x - 2f, row.y + 9f), new Vector2(row.x + w, row.y + 8f), InkRed, 1.5f);
                }
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref scheduledAt, "scheduledAt", -1);
            Scribe_Values.Look(ref startedAt, "startedAt", -1);
            Scribe_Values.Look(ref deadline, "deadline", -1);
            Scribe_Values.Look(ref done, "done");
            Scribe_Values.Look(ref hordeDone, "hordeDone");
            Scribe_Values.Look(ref gluttonyDone, "gluttonyDone");
            Scribe_Values.Look(ref scorpionDone, "scorpionDone");
            Scribe_Values.Look(ref reidDone, "reidDone");
            Scribe_Values.Look(ref calmed, "calmed");
            Scribe_Values.Look(ref meiliNoted, "meiliNoted");
            Scribe_Values.Look(ref warned, "warned");
            Scribe_References.Look(ref ley, "ley");
            Scribe_References.Look(ref reid, "reid");
            Scribe_References.Look(ref scorpion, "scorpion");
            Scribe_Collections.Look(ref horde, "horde", LookMode.Reference);
            Scribe_Collections.Look(ref eatenByLey, "eatenByLey", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                horde ??= new List<Pawn>(); horde.RemoveAll(p => p == null);
                eatenByLey ??= new List<Pawn>(); eatenByLey.RemoveAll(p => p == null);
            }
        }
    }

    /// <summary>"Start Over": a Return by Death holder with something sharp to hand can end it themselves, and go
    /// back. Downed, they can still do it if the blade is within reach.</summary>
    public static class StartOver
    {
        private static Texture2D icon;
        private static Texture2D Icon => icon ??= ContentFinder<Texture2D>.Get("ReZero/UI/StartOver", false) ?? BaseContent.BadTex;

        public static bool Sharp(Thing t)
        {
            if (t?.def == null || !t.def.IsWeapon || t.def.tools == null) return false;
            return t.def.tools.Any(tool => tool.capacities != null && tool.capacities.Any(c => c.defName == "Cut" || c.defName == "Stab"));
        }

        public static Thing Blade(Pawn p)
        {
            if (Sharp(p.equipment?.Primary)) return p.equipment.Primary;
            Thing carried = p.inventory?.innerContainer?.FirstOrDefault(Sharp);
            if (carried != null) return carried;
            if (!p.Downed || p.Map == null) return null;
            foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(p).Concat(new[] { p.Position }))
            {
                if (!c.InBounds(p.Map)) continue;
                Thing t = c.GetThingList(p.Map).FirstOrDefault(Sharp);
                if (t != null) return t;
            }
            return null;
        }

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (p == null || !p.Spawned || p.Dead || p.Faction != Faction.OfPlayerSilentFail) yield break;
            foreach (Gizmo g in AlGizmos(p)) yield return g;
            if (!RBDComponent.IsHolder(p)) yield break;
            Thing blade = Blade(p);
            // No blade, but a poison capsule behind a molar: that works too.
            if (blade == null && Arc8.Capsule(p) != null)
            {
                var pc = new Command_Action
                {
                    defaultLabel = "RZ_StartOverPoison".Translate(),
                    defaultDesc = "RZ_StartOverPoisonDesc".Translate(),
                    icon = Icon,
                    action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_StartOverPoisonConfirm".Translate(p.Named("PAWN")), () => Arc8.BiteCapsule(p), true)),
                };
                if (!RBDComponent.Enabled || RBDComponent.Instance?.Active != true) pc.Disable("RZ_StartOverNoReturn".Translate());
                yield return pc;
                yield break;
            }
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_StartOver".Translate(),
                defaultDesc = "RZ_StartOverDesc".Translate(),
                icon = Icon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_StartOverConfirm".Translate(p.Named("PAWN"), blade.LabelShort.Named("BLADE")), () => Do(p, Blade(p)), true)),
            };
            if (blade == null) cmd.Disable("RZ_StartOverNoBlade".Translate());
            else if (!RBDComponent.Enabled || RBDComponent.Instance?.Active != true) cmd.Disable("RZ_StartOverNoReturn".Translate());
            yield return cmd;
        }

        /// <summary>
        /// Al's version: inside his own Domain, with the Matrix set, death only sends him back to it. He doesn't need a
        /// blade (he's done this more ways than anyone should know), and it works downed, which is the point.
        /// </summary>
        private static IEnumerable<Gizmo> AlGizmos(Pawn p)
        {
            bool al = RZ_ArsenalDefOf.RZ_Domain != null && p.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_Domain) == true;
            Hediff_Domain d = DomainAuthority.Of(p);
            if (!al && d == null) yield break;
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_StartOverAl".Translate(),
                defaultDesc = "RZ_StartOverAlDesc".Translate(),
                icon = Icon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_StartOverAlConfirm".Translate(p.Named("PAWN")), () => DoAl(p), true)),
            };
            Hediff recoil = RZ_ArsenalDefOf.RZ_DomainRecoil == null ? null : p.health.hediffSet.GetFirstHediffOfDef(RZ_ArsenalDefOf.RZ_DomainRecoil);
            if (d == null) cmd.Disable("RZ_StartOverAlNoDomain".Translate());
            else if (!d.Inside) cmd.Disable("RZ_StartOverAlOutside".Translate());
            else if (recoil != null && recoil.Severity >= 0.95f) cmd.Disable("RZ_StartOverAlBreaking".Translate());
            yield return cmd;
        }

        private static void DoAl(Pawn p)
        {
            if (p.Dead) return;
            Hediff_Domain d = DomainAuthority.Of(p);
            if (d == null || !d.Inside) return;
            if (p.Spawned && p.RaceProps.BloodDef != null) FilthMaker.TryMakeFilth(p.Position, p.Map, p.RaceProps.BloodDef);
            BodyPartRecord neck = p.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Neck);
            p.Kill(new DamageInfo(DamageDefOf.Cut, 9999f, 999f, -1f, p, neck));
        }

        private static void Do(Pawn p, Thing blade)
        {
            if (p.Dead || blade == null) return;
            BodyPartRecord neck = p.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Neck);
            if (p.Spawned)
            {
                FleckMaker.ThrowDustPuffThick(p.DrawPos, p.Map, 0.8f, new Color(0.55f, 0.05f, 0.05f));
                if (p.RaceProps.BloodDef != null) for (int i = 0; i < 4; i++) FilthMaker.TryMakeFilth(p.Position, p.Map, p.RaceProps.BloodDef);
            }
            p.Kill(new DamageInfo(DamageDefOf.Cut, 9999f, 999f, -1f, p, neck, blade.def));
        }
    }
}
