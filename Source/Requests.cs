using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_RequestDefOf
    {
        public static QuestScriptDef RZ_Request;
        public static ThoughtDef RZ_ColonyRenown;
        [MayRequire("Ludeon.RimWorld.Ideology")] public static ThoughtDef RZ_ArchbishopSlainGlad;
        static RZ_RequestDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_RequestDefOf));
    }

    public enum RequestKind { Bounty, CultCell, Capture, Delivery, Envoy, WhiteWhale, Lifeblood, Sparka, ShinobiPurge, Undead, FieldHospital, Duel }

    /// <summary>
    /// One posted request, living inside a real vanilla quest so it shows in the Quests tab with its accept button and expiry.
    /// All of its logic runs from <see cref="RequestsWorld"/>; this only holds the terms and the tally.
    /// </summary>
    public class QuestPart_RZRequest : QuestPart
    {
        public RequestKind kind;
        public Faction giver;
        public string patron = "Kingdom";
        public int need = 1, have;
        public ThingDef item;
        public int days = 6;
        public int deadline = -1, fireAt = -1;
        public bool fired, envoyHunted;
        public int silver, goodwill, renown, honor;
        public ThingDef bonus;
        public int bonusCount;
        public Pawn envoy;
        public Map map;
        public string baseDescription;
        public List<Pawn> wounded = new List<Pawn>();

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                if (envoy != null && envoy.Spawned) yield return envoy;
                foreach (Pawn p in wounded) if (p != null && p.Spawned) yield return p;
            }
        }

        public override IEnumerable<Faction> InvolvedFactions
        {
            get { if (giver != null) yield return giver; }
        }

        public override bool RequiresAccepter => honor > 0;
        public override bool QuestPartReserves(Pawn p) => p != null && (p == envoy || wounded.Contains(p));

        public override void Notify_PawnDiscarded(Pawn pawn)
        {
            if (pawn == envoy) envoy = null;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref kind, "kind");
            Scribe_References.Look(ref giver, "giver");
            Scribe_Values.Look(ref patron, "patron", "Kingdom");
            Scribe_Values.Look(ref need, "need", 1);
            Scribe_Values.Look(ref have, "have");
            Scribe_Defs.Look(ref item, "item");
            Scribe_Values.Look(ref days, "days", 6);
            Scribe_Values.Look(ref deadline, "deadline", -1);
            Scribe_Values.Look(ref fireAt, "fireAt", -1);
            Scribe_Values.Look(ref fired, "fired");
            Scribe_Values.Look(ref envoyHunted, "envoyHunted");
            Scribe_Values.Look(ref silver, "silver");
            Scribe_Values.Look(ref goodwill, "goodwill");
            Scribe_Values.Look(ref renown, "renown");
            Scribe_Values.Look(ref honor, "honor");
            Scribe_Defs.Look(ref bonus, "bonus");
            Scribe_Values.Look(ref bonusCount, "bonusCount");
            Scribe_References.Look(ref envoy, "envoy");
            Scribe_References.Look(ref map, "map");
            Scribe_Values.Look(ref baseDescription, "baseDescription");
            Scribe_Collections.Look(ref wounded, "wounded", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) wounded ??= new List<Pawn>();
        }

        public string Progress()
        {
            switch (kind)
            {
                case RequestKind.Delivery: return "RZ_Req_ProgressDeliver".Translate(need, item?.label ?? "?", RequestsWorld.Stocked(this));
                case RequestKind.Envoy: return envoy == null || envoy.Dead ? "RZ_Req_ProgressEnvoyLost".Translate().ToString() : "RZ_Req_ProgressEnvoy".Translate(envoy.Named("PAWN"));
                case RequestKind.Capture: return "RZ_Req_ProgressCapture".Translate(have, need);
                case RequestKind.FieldHospital:
                    return !fired ? "RZ_Req_ProgressWaiting".Translate().ToString()
                        : "RZ_Req_ProgressHospital".Translate(wounded.Count(p => p != null && !p.Dead && !p.Downed), wounded.Count, wounded.Count(p => p == null || p.Dead)).ToString();
                case RequestKind.Duel:
                    return !fired ? "RZ_Req_ProgressWaiting".Translate().ToString() : envoy == null ? "RZ_Req_ProgressEnvoyLost".Translate().ToString() : "RZ_Req_ProgressDuel".Translate(envoy.Named("PAWN")).ToString();
                default: return "RZ_Req_ProgressKills".Translate(have, need);
            }
        }

        public string TimeLeft()
        {
            if (deadline < 0) return "";
            int left = deadline - Find.TickManager.TicksGame;
            return left > 0 ? "RZ_Req_TimeLeft".Translate(left.ToStringTicksToPeriod()).ToString() : "";
        }

        public string RewardText()
        {
            var bits = new List<string> { silver + " " + ThingDefOf.Silver.label };
            if (bonus != null && bonusCount > 0) bits.Add(bonusCount + "x " + bonus.label);
            if (goodwill > 0 && giver != null) bits.Add("RZ_Req_Goodwill".Translate(goodwill, giver.Name));
            if (honor > 0) bits.Add("RZ_Req_Honor".Translate(honor));
            bits.Add("RZ_Req_Renown".Translate(renown));
            return bits.ToCommaList();
        }
    }

    /// <summary>
    /// The colony's standing in the realm, and the requests that come of it. Renown rises with every request kept and every
    /// Archbishop, great witchbeast and dragon brought down; each tier pays better, and the higher ones bring caravans and knights.
    /// </summary>
    public class RequestsWorld : WorldComponent
    {
        public int renown, tierGiven;
        public int nextOffer = -1, nextCaravan = -1;
        public int beastsSlain, bishopsSlain, dragonsSlain, greatSlain, kept, broken;

        public static readonly int[] Tiers = { 0, 6, 16, 32, 60 };

        public RequestsWorld(World world) : base(world) { }
        public static RequestsWorld I => Find.World?.GetComponent<RequestsWorld>();

        public int Tier
        {
            get
            {
                int t = 0;
                for (int i = 0; i < Tiers.Length; i++) if (renown >= Tiers[i]) t = i;
                return t;
            }
        }

        public float Pay => 1f + 0.15f * Tier;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref renown, "renown");
            Scribe_Values.Look(ref tierGiven, "tierGiven");
            Scribe_Values.Look(ref nextOffer, "nextOffer", -1);
            Scribe_Values.Look(ref nextCaravan, "nextCaravan", -1);
            Scribe_Values.Look(ref beastsSlain, "beastsSlain");
            Scribe_Values.Look(ref bishopsSlain, "bishopsSlain");
            Scribe_Values.Look(ref dragonsSlain, "dragonsSlain");
            Scribe_Values.Look(ref greatSlain, "greatSlain");
            Scribe_Values.Look(ref kept, "kept");
            Scribe_Values.Look(ref broken, "broken");
        }

        public static IEnumerable<(Quest q, QuestPart_RZRequest r)> Open()
        {
            if (Find.QuestManager == null) yield break;
            foreach (Quest q in Find.QuestManager.QuestsListForReading)
            {
                if (q.State != QuestState.NotYetAccepted && q.State != QuestState.Ongoing) continue;
                QuestPart_RZRequest r = q.GetFirstPartOfType<QuestPart_RZRequest>();
                if (r != null) yield return (q, r);
            }
        }

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 250 == 191)
                foreach (var (q, r) in Open().ToList()) Update(q, r, now);
            if (now % 2500 != 2111) return;
            CheckTier();
            if (!RZMod.Settings.requests || now < 3 * GenDate.TicksPerDay) return;
            if (nextOffer < 0) nextOffer = now + (int)(Rand.Range(2f, 4f) * GenDate.TicksPerDay);
            if (now >= nextOffer && Open().Count() < 2)
            {
                Offer(null);
                nextOffer = now + (int)(Rand.Range(5f, 9f) * GenDate.TicksPerDay / Mathf.Max(0.1f, RZMod.Settings.requestFrequency));
            }
            if (Tier >= 2 && now >= nextCaravan) { nextCaravan = now + 15 * GenDate.TicksPerDay; SendCaravan(); }
        }

        // ───────────── Offering ─────────────

        private static readonly string[] Patrons = { "Crusch", "Anastasia", "Priscilla", "Felt", "Emilia", "Kingdom", "Vollachia", "Kararagi" };

        public static Map Home() => Find.Maps.Where(m => m.IsPlayerHome && m.mapPawns.FreeColonistsSpawnedCount > 0).OrderByDescending(m => m.mapPawns.FreeColonistsSpawnedCount).FirstOrDefault();

        public bool Offer(RequestKind? forced)
        {
            Map map = Home();
            if (map == null) return false;
            var r = new QuestPart_RZRequest { map = map, patron = Patrons.RandomElement() };
            r.giver = Find.FactionManager.AllFactionsVisible
                .Where(f => !f.IsPlayer && !f.defeated && !f.temporary && f.def.humanlikeFaction && !f.HostileTo(Faction.OfPlayer) && f != WitchCultDefs.Get())
                .RandomElementWithFallback();
            if (r.giver != null && r.giver == Faction.OfEmpire) r.patron = "Empire";
            switch (NationDefs.Of(r.giver))
            {
                case Nation.Lugunica: r.patron = new[] { "Crusch", "Anastasia", "Priscilla", "Felt", "Emilia", "Kingdom" }.RandomElement(); break;
                case Nation.Vollachia: r.patron = "Vollachia"; break;
                case Nation.Kararagi: r.patron = Rand.Bool ? "Kararagi" : "Anastasia"; break;
                case Nation.Gusteko: r.patron = "Gusteko"; break;
                case Nation.Shudraq: r.patron = "Shudraq"; break;
            }

            int day = GenDate.DaysPassed;
            var kinds = new List<RequestKind> { RequestKind.Bounty, RequestKind.Delivery, RequestKind.Delivery };
            if (RZMod.Settings.witchCult && WitchCultDefs.Get() != null) { kinds.Add(RequestKind.CultCell); if (day >= 15) kinds.Add(RequestKind.Capture); }
            if (r.giver != null && day >= 10) kinds.Add(RequestKind.Envoy);
            if (day >= 40 && RZMod.Settings.witchbeasts && Tier >= 1 && Rand.Chance(0.35f)) kinds.Add(RequestKind.WhiteWhale);
            // The Shudraq test outsiders with the Lifeblood Ritual; Vollachia's Gladiator Island with Sparka.
            if (NationDefs.Of(r.giver) == Nation.Shudraq && DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_Elgina") != null) { kinds.Add(RequestKind.Lifeblood); kinds.Add(RequestKind.Lifeblood); }
            if (NationDefs.Of(r.giver) == Nation.Vollachia && day >= 8 && DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_Guiltylowe") != null) kinds.Add(RequestKind.Sparka);
            if (RZMod.Settings.shinobi && RZMod.Settings.shinobiAssassins && day >= 20) kinds.Add(RequestKind.ShinobiPurge);
            if (RZMod.Settings.undead && RZMod.Settings.undeadRaids && day >= 12) kinds.Add(RequestKind.Undead);
            if (r.giver != null && day >= 5) { kinds.Add(RequestKind.FieldHospital); kinds.Add(RequestKind.FieldHospital); }
            if (day >= 10) kinds.Add(RequestKind.Duel);
            r.kind = forced ?? kinds.RandomElement();

            float points = StorytellerUtility.DefaultThreatPointsNow(map);
            float value;
            switch (r.kind)
            {
                case RequestKind.Bounty:
                    r.need = Mathf.Clamp(Mathf.RoundToInt(points / 220f), 3, 9);
                    r.days = 5; value = 70f * r.need; r.renown = 2; break;
                case RequestKind.CultCell:
                    r.need = Mathf.Clamp(Mathf.RoundToInt(points / 260f), 3, 8);
                    r.days = 6; value = 110f * r.need; r.renown = 3; break;
                case RequestKind.Capture:
                    r.need = 1; r.days = 8; value = 900f; r.renown = 3; break;
                case RequestKind.Envoy:
                    r.days = Rand.RangeInclusive(3, 5); value = 260f * r.days; r.renown = 2; break;
                case RequestKind.WhiteWhale:
                    r.need = 1; r.days = 10; value = 6000f; r.renown = 10; break;
                case RequestKind.Lifeblood:
                    r.need = 1; r.days = 5; value = 500f; r.renown = 2; break;
                case RequestKind.Sparka:
                    r.need = 1; r.days = 5; value = 900f; r.renown = 2; break;
                case RequestKind.ShinobiPurge:
                    r.need = Mathf.Clamp(Mathf.RoundToInt(points / 300f), 2, 6);
                    r.days = 6; value = 150f * r.need; r.renown = 3; break;
                case RequestKind.Undead:
                    r.need = Mathf.Clamp(Mathf.RoundToInt(points / 250f), 3, 10);
                    r.days = 6; value = 70f * r.need; r.renown = 2; break;
                case RequestKind.FieldHospital:
                    r.need = Rand.RangeInclusive(2, 4); r.days = 6; value = 320f * r.need; r.renown = 3; break;
                case RequestKind.Duel:
                    r.need = 1; r.days = 4; value = 1200f; r.renown = 3; break;
                default:
                    PickDelivery(r, map);
                    value = r.item.BaseMarketValue * r.need * 1.6f; r.days = 7; r.renown = 1; break;
            }
            value *= Pay;
            // Kararagi pays in hard silver and little else.
            if (NationDefs.Of(r.giver) == Nation.Kararagi) value *= 1.25f;
            r.silver = Mathf.Max(50, GenMath.RoundTo((int)value, 10));
            r.goodwill = r.giver != null ? Mathf.Clamp(r.renown * 5, 5, 25) : 0;
            // Pass the Lifeblood Ritual and the Shudraq are yours.
            if (r.kind == RequestKind.Lifeblood) r.goodwill = 40;
            // Saving their own people means more to them than anything they could pay.
            if (r.kind == RequestKind.FieldHospital && r.giver != null) r.goodwill = Mathf.Clamp(10 * r.need, 20, 40);
            if (r.giver != null && r.giver == Faction.OfEmpire) r.honor = Mathf.Clamp(r.renown * 2, 2, 12);
            if (r.kind != RequestKind.Delivery && Rand.Chance(0.35f + 0.1f * Tier)) PickBonus(r);

            Quest q = Quest.MakeRaw();
            q.root = RZ_RequestDefOf.RZ_Request;
            q.challengeRating = r.kind == RequestKind.WhiteWhale ? 3 : r.kind == RequestKind.Delivery ? 1 : 2;
            q.appearanceTick = Find.TickManager.TicksGame;
            q.acceptanceExpireTick = q.appearanceTick + 3 * GenDate.TicksPerDay;
            q.name = ("RZ_Req_Name_" + r.kind).Translate();
            string who = r.giver != null ? "RZ_Req_From".Translate(r.giver.Name, ("RZ_Patron_" + r.patron).Translate()).ToString()
                                         : "RZ_Req_FromNone".Translate(("RZ_Patron_" + r.patron).Translate()).ToString();
            r.baseDescription = who + "\n\n" + ("RZ_Req_Desc_" + r.kind).Translate(r.need, r.item?.label ?? "", r.days) + "\n\n" + "RZ_Req_Reward".Translate(r.RewardText());
            q.description = r.baseDescription;
            q.AddPart(r);
            Find.QuestManager.Add(q);
            QuestUtility.SendLetterQuestAvailable(q);
            return true;
        }

        private static void PickDelivery(QuestPart_RZRequest r, Map map)
        {
            var pool = new List<(ThingDef d, IntRange n)>
            {
                (ThingDefOf.MedicineIndustrial, new IntRange(8, 16)),
                (ThingDefOf.MealSimple, new IntRange(20, 35)),
                (ThingDefOf.Steel, new IntRange(150, 300)),
                (ThingDefOf.Cloth, new IntRange(100, 180)),
                (ThingDefOf.WoodLog, new IntRange(250, 400)),
            };
            void Add(string n, IntRange c) { ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n); if (d != null) pool.Add((d, c)); }
            Add("RZ_WitchbeastHorn", new IntRange(4, 10));
            Add("RZ_Mayonnaise", new IntRange(4, 8));
            Add("RZ_MagicCrystal", new IntRange(2, 5));
            // What the realm's scholars and healers want from the wider world, when it exists in this one.
            if (ModsConfig.BiotechActive) Add("HemogenPack", new IntRange(6, 12));
            if (ModsConfig.AnomalyActive) { Add("Bioferrite", new IntRange(30, 60)); Add("Shard", new IntRange(1, 2)); }
            var pick = pool.RandomElement();
            r.item = pick.d;
            r.need = pick.n.RandomInRange;
        }

        private static void PickBonus(QuestPart_RZRequest r)
        {
            var pool = new List<(string, int)> { ("RZ_MagicCrystal", 3), ("RZ_Glintstone", 1), ("RZ_BookOfWisdom", 1), ("RZ_BookOfTechniques", 1),
                ("RZ_Grimoire_Fire", 1), ("RZ_Grimoire_Water", 1), ("RZ_Grimoire_Wind", 1), ("RZ_Grimoire_Earth", 1), ("RZ_Mayonnaise", 6) };
            var ok = pool.Select(x => (DefDatabase<ThingDef>.GetNamedSilentFail(x.Item1), x.Item2)).Where(x => x.Item1 != null).ToList();
            if (ok.Count == 0) return;
            var b = ok.RandomElement();
            r.bonus = b.Item1;
            r.bonusCount = b.Item2;
        }

        // ───────────── Running ─────────────

        private void Update(Quest q, QuestPart_RZRequest r, int now)
        {
            if (q.State == QuestState.NotYetAccepted)
            {
                if (q.acceptanceExpireTick > 0 && now > q.acceptanceExpireTick) q.End(QuestEndOutcome.Unknown, false);
                return;
            }
            if (r.map == null || !Find.Maps.Contains(r.map)) r.map = Home();
            if (r.deadline < 0)
            {
                r.deadline = now + r.days * GenDate.TicksPerDay;
                r.fireAt = r.kind == RequestKind.Envoy ? now + 300 : now + (int)(Rand.Range(0.4f, 1.2f) * GenDate.TicksPerDay);
            }
            if (!r.fired && r.fireAt >= 0 && now >= r.fireAt && r.map != null) { r.fired = true; Fire(r); }

            if (r.kind == RequestKind.Capture) r.have = Find.Maps.Sum(m => m.mapPawns.PrisonersOfColonySpawned.Count(p => p.Faction == WitchCultDefs.Get()));
            q.description = r.baseDescription + "\n\n" + r.Progress() + (r.TimeLeft().NullOrEmpty() ? "" : "\n" + r.TimeLeft());

            switch (r.kind)
            {
                case RequestKind.Envoy:
                    if (r.fired && (r.envoy == null || r.envoy.Dead || r.envoy.IsPrisonerOfColony)) { Fail(q, r); return; }
                    if (now >= r.deadline) { Succeed(q, r); return; }
                    // Gone from the map: they left as planned near the end, or fled early.
                    if (r.fired && !r.envoy.Spawned && r.envoy.CarriedBy == null && r.envoy.ParentHolder is not Building)
                    {
                        if (now >= r.deadline - r.days * GenDate.TicksPerDay / 4) Succeed(q, r); else Fail(q, r);
                        return;
                    }
                    // Halfway through, someone comes for the envoy.
                    if (r.fired && r.envoy != null && r.envoy.Spawned && !r.envoyHunted && now >= r.deadline - r.days * GenDate.TicksPerDay / 2)
                    {
                        r.envoyHunted = true;
                        Hunters(r);
                    }
                    return;
                case RequestKind.Delivery:
                    break;
                case RequestKind.FieldHospital:
                    if (!r.fired) break;
                    if (r.wounded.Count == 0 || r.wounded.Any(p => p == null || p.Dead)) { Fail(q, r); return; }
                    // Everyone back on their feet (or still alive when the time's up): they go home.
                    if (r.wounded.All(p => !p.Downed && p.health.summaryHealth.SummaryHealthPercent >= 0.7f) || now >= r.deadline) { SendHome(r); Succeed(q, r); return; }
                    return;
                case RequestKind.Duel:
                    if (!r.fired) break;
                    if (r.envoy == null) { Fail(q, r); return; }
                    if (r.envoy.Dead || r.envoy.Downed || r.envoy.IsPrisonerOfColony) { Succeed(q, r); return; }
                    break;
                default:
                    if (r.have >= r.need) { Succeed(q, r); return; }
                    break;
            }
            if (now > r.deadline) Fail(q, r);
        }

        private static void Fire(QuestPart_RZRequest r)
        {
            Map map = r.map;
            switch (r.kind)
            {
                case RequestKind.Bounty:
                    SpawnBeasts(map, r.need);
                    break;
                case RequestKind.CultCell:
                case RequestKind.Capture:
                    Execute("RZ_WitchCultRaid", map, 1f);
                    break;
                case RequestKind.WhiteWhale:
                    Execute("RZ_WhiteWhaleArrives", map, 1f);
                    break;
                case RequestKind.Lifeblood:
                    SpawnOne(map, "RZ_Elgina", "RZ_Req_ElginaComes");
                    break;
                case RequestKind.Sparka:
                    SpawnOne(map, "RZ_Guiltylowe", "RZ_Req_SparkaBeast");
                    break;
                case RequestKind.Envoy:
                    r.envoy = SpawnEnvoy(r);
                    if (r.envoy == null) { r.fired = false; r.fireAt = Find.TickManager.TicksGame + 2500; }
                    break;
                case RequestKind.ShinobiPurge:
                    if (!Execute("RZ_ShinobiAssassins", map, 1f)) { r.fired = false; r.fireAt = Find.TickManager.TicksGame + 2500; }
                    break;
                case RequestKind.Undead:
                    if (!Execute("RZ_CorpseSoldierRaid", map, 1f)) { r.fired = false; r.fireAt = Find.TickManager.TicksGame + 2500; }
                    break;
                case RequestKind.FieldHospital:
                    SpawnWounded(r);
                    if (r.wounded.Count == 0) { r.fired = false; r.fireAt = Find.TickManager.TicksGame + 2500; }
                    break;
                case RequestKind.Duel:
                    r.envoy = SpawnChampion(r);
                    if (r.envoy == null) { r.fired = false; r.fireAt = Find.TickManager.TicksGame + 2500; }
                    break;
            }
        }

        /// <summary>Travellers of the requesting faction, found hurt on the road and brought to the colony's edge.</summary>
        private static void SpawnWounded(QuestPart_RZRequest r)
        {
            Map map = r.map;
            Faction f = r.giver;
            if (map == null || f == null || f.HostileTo(Faction.OfPlayer)) return;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return;
            r.wounded.Clear();
            for (int i = 0; i < r.need; i++)
            {
                PawnKindDef kind = f.RandomPawnKind() ?? PawnKindDefOf.Villager;
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, -1, forceGenerateNewPawn: true));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 5), map);
                HealthUtility.DamageUntilDowned(p, false);
                if (p.Dead) continue;
                r.wounded.Add(p);
            }
            if (r.wounded.Count > 0)
                Find.LetterStack.ReceiveLetter("RZ_Req_WoundedArrive".Translate(), "RZ_Req_WoundedArriveDesc".Translate(r.wounded.Count, f.Name, r.days), LetterDefOf.PositiveEvent, new LookTargets(r.wounded));
        }

        private static void SendHome(QuestPart_RZRequest r)
        {
            List<Pawn> up = r.wounded.Where(p => p != null && !p.Dead && p.Spawned && !p.Downed && !p.IsPrisonerOfColony).ToList();
            if (up.Count == 0 || r.map == null) return;
            foreach (Pawn p in up) p.GetLord()?.RemovePawn(p);
            LordMaker.MakeNewLord(up[0].Faction, new LordJob_ExitMapBest(Verse.AI.LocomotionUrgency.Walk, true, true), r.map, up);
        }

        /// <summary>A champion who has heard of the colony, come to test it: one strong fighter, alone, who won't run.</summary>
        private static Pawn SpawnChampion(QuestPart_RZRequest r)
        {
            Map map = r.map;
            Faction f = Thrones.HostileFor(null);
            if (map == null || f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile, false, null)) return null;
            PawnKindDef kind = null;
            for (int i = 0; i < 8; i++) { PawnKindDef k = f.RandomPawnKind(); if (k != null && k.RaceProps.Humanlike && (kind == null || k.combatPower > kind.combatPower)) kind = k; }
            if (kind == null) return null;
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, -1, forceGenerateNewPawn: true, mustBeCapableOfViolence: true));
            SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null && !melee.TotallyDisabled) melee.Level = Mathf.Max(melee.Level, 14);
            SkillRecord shoot = p.skills?.GetSkill(SkillDefOf.Shooting);
            if (shoot != null && !shoot.TotallyDisabled) shoot.Level = Mathf.Max(shoot.Level, 12);
            GenSpawn.Spawn(p, entry, map);
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, false, false, false, false, false), map, new[] { p });
            Find.LetterStack.ReceiveLetter("RZ_Req_ChampionArrives".Translate(), "RZ_Req_ChampionArrivesDesc".Translate(p.Named("PAWN"), f.Name), LetterDefOf.ThreatSmall, p);
            return p;
        }

        public static bool Execute(string incident, Map map, float pointsFactor)
        {
            IncidentDef d = DefDatabase<IncidentDef>.GetNamedSilentFail(incident);
            if (d == null || map == null) return false;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(d.category, map);
            parms.forced = true;
            parms.points *= pointsFactor;
            return d.Worker.TryExecute(parms);
        }

        private static readonly string[] BountyKinds = { "RZ_Wolgarm", "RZ_Guiltylowe", "RZ_SnowBlight", "RZ_Orthrus", "RZ_BlackWingedMouse" };

        private static void SpawnBeasts(Map map, int count)
        {
            var kinds = BountyKinds.Select(n => DefDatabase<PawnKindDef>.GetNamedSilentFail(n)).Where(k => k != null).ToList();
            if (kinds.Count == 0 || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Animal, false, null)) return;
            float budget = StorytellerUtility.DefaultThreatPointsNow(map) * 1.1f;
            var spawned = new List<Pawn>();
            for (int i = 0; i < count; i++)
            {
                PawnKindDef k = kinds.Where(x => x.combatPower <= Mathf.Max(80f, budget / count)).RandomElementWithFallback(kinds.MinBy(x => x.combatPower));
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, null));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 6), map);
                p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                spawned.Add(p);
            }
            Find.LetterStack.ReceiveLetter("RZ_Req_BeastsCome".Translate(), "RZ_Req_BeastsComeDesc".Translate(count), LetterDefOf.ThreatSmall, spawned);
        }

        private static void SpawnOne(Map map, string kind, string letter)
        {
            PawnKindDef k = DefDatabase<PawnKindDef>.GetNamedSilentFail(kind);
            if (k == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Animal, false, null)) return;
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, null));
            GenSpawn.Spawn(p, entry, map);
            p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            Find.LetterStack.ReceiveLetter((letter + "Label").Translate(), letter.Translate(), LetterDefOf.ThreatSmall, p);
        }

        private static Pawn SpawnEnvoy(QuestPart_RZRequest r)
        {
            Map map = r.map;
            Faction f = r.giver;
            if (f == null || map == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return null;
            PawnKindDef kind = f.def.basicMemberKind ?? PawnKindDefOf.Villager;
            Pawn envoy = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, -1, forceGenerateNewPawn: true));
            GenSpawn.Spawn(envoy, entry, map);
            if (!RCellFinder.TryFindRandomSpotJustOutsideColony(envoy, out IntVec3 chill)) chill = map.Center;
            int left = Mathf.Max(GenDate.TicksPerHour, r.deadline - Find.TickManager.TicksGame);
            LordMaker.MakeNewLord(f, new LordJob_VisitColony(f, chill, left), map, new[] { envoy });
            Find.LetterStack.ReceiveLetter("RZ_Req_EnvoyArrives".Translate(), "RZ_Req_EnvoyArrivesDesc".Translate(envoy.Named("PAWN"), r.days), LetterDefOf.PositiveEvent, envoy);
            return envoy;
        }

        private static void Hunters(QuestPart_RZRequest r)
        {
            bool cult = RZMod.Settings.witchCult && WitchCultDefs.Get() != null && Rand.Chance(0.5f);
            bool sent = cult ? Execute("RZ_WitchCultRaid", r.map, 0.6f) : Execute("RZ_ShinobiAssassins", r.map, 0.8f);
            if (!sent) sent = Execute("RZ_WitchCultRaid", r.map, 0.6f);
            if (sent) Messages.Message("RZ_Req_EnvoyHunted".Translate(r.envoy.Named("PAWN")), r.envoy, MessageTypeDefOf.ThreatBig);
        }

        // ───────────── Delivery ─────────────

        public static int Stocked(QuestPart_RZRequest r)
        {
            if (r.item == null) return 0;
            int n = 0;
            foreach (Map m in Find.Maps.Where(m => m.IsPlayerHome))
                foreach (Thing t in m.listerThings.ThingsOfDef(r.item))
                    if (Usable(t, m)) n += t.stackCount;
            return n;
        }

        private static bool Usable(Thing t, Map m) => !t.IsForbidden(Faction.OfPlayer) && t.ParentHolder is Map && (m.areaManager.Home[t.Position] || t.IsInAnyStorage());

        public static bool HandOver(Quest q, QuestPart_RZRequest r)
        {
            if (Stocked(r) < r.need) return false;
            int left = r.need;
            foreach (Map m in Find.Maps.Where(m => m.IsPlayerHome).ToList())
                foreach (Thing t in m.listerThings.ThingsOfDef(r.item).Where(t => Usable(t, m)).ToList())
                {
                    if (left <= 0) break;
                    int take = Mathf.Min(left, t.stackCount);
                    t.SplitOff(take).Destroy();
                    left -= take;
                }
            I?.Succeed(q, r);
            return true;
        }

        // ───────────── Outcome ─────────────

        private void Succeed(Quest q, QuestPart_RZRequest r)
        {
            Map map = r.map ?? Home();
            var things = new List<Thing>();
            if (r.silver > 0) { Thing s = ThingMaker.MakeThing(ThingDefOf.Silver); s.stackCount = r.silver; things.Add(s); }
            if (r.bonus != null && r.bonusCount > 0)
            {
                Thing b = ThingMaker.MakeThing(r.bonus, GenStuff.DefaultStuffFor(r.bonus));
                b.stackCount = Mathf.Min(r.bonusCount, r.bonus.stackLimit);
                things.Add(b);
            }
            if (map != null && things.Count > 0) DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, things, 110, false, false, true);
            if (r.giver != null && r.goodwill > 0 && !r.giver.HostileTo(Faction.OfPlayer))
                r.giver.TryAffectGoodwillWith(Faction.OfPlayer, r.goodwill, true, true, HistoryEventDefOf.QuestGoodwillReward);
            if (r.honor > 0 && r.giver != null && q.AccepterPawn?.royalty != null) q.AccepterPawn.royalty.GainFavor(r.giver, r.honor);
            kept++;
            Gain(r.renown, ("RZ_Req_Name_" + r.kind).Translate());
            AnimeCompat.RequestKept(map, r.renown);
            q.End(QuestEndOutcome.Success, true);
        }

        private void Fail(Quest q, QuestPart_RZRequest r)
        {
            broken++;
            renown = Mathf.Max(0, renown - 1);
            if (r.giver != null && !r.giver.HostileTo(Faction.OfPlayer)) r.giver.TryAffectGoodwillWith(Faction.OfPlayer, -Mathf.Max(3, r.goodwill / 2), true, false, HistoryEventDefOf.QuestGoodwillReward);
            q.End(QuestEndOutcome.Fail, true);
        }

        // ───────────── Renown ─────────────

        public void Gain(int amount, string why)
        {
            if (!RZMod.Settings.renown || amount <= 0) return;
            renown += amount;
            Messages.Message("RZ_Renown_Gain".Translate(amount, why, renown), MessageTypeDefOf.PositiveEvent, false);
            CheckTier();
        }

        private void CheckTier()
        {
            int t = Tier;
            while (tierGiven < t)
            {
                tierGiven++;
                foreach (Faction f in Find.FactionManager.AllFactionsVisible.Where(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction))
                    f.TryAffectGoodwillWith(Faction.OfPlayer, 6, false, false, HistoryEventDefOf.QuestGoodwillReward);
                Find.LetterStack.ReceiveLetter("RZ_Renown_TierLabel".Translate(("RZ_Renown_Tier" + tierGiven).Translate()),
                    ("RZ_Renown_TierDesc" + tierGiven).Translate(), LetterDefOf.PositiveEvent);
                if (tierGiven == 4) RoyalGift();
            }
        }

        private static void RoyalGift()
        {
            Map map = Home();
            if (map == null) return;
            var things = new List<Thing>();
            foreach (string n in new[] { "RZ_Grimoire_Fire", "RZ_Grimoire_Water", "RZ_Grimoire_Wind", "RZ_Grimoire_Earth", "RZ_Grimoire_Yin", "RZ_Grimoire_Yang" })
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d != null) things.Add(ThingMaker.MakeThing(d, GenStuff.DefaultStuffFor(d)));
            }
            Thing s = ThingMaker.MakeThing(ThingDefOf.Silver); s.stackCount = 3000; things.Add(s);
            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, things, 110, false, false, true);
        }

        private static void SendCaravan()
        {
            Map map = Home();
            if (map == null) return;
            Faction f = Find.FactionManager.AllFactionsVisible.Where(x => !x.IsPlayer && x.def.caravanTraderKinds.Any() && !x.HostileTo(Faction.OfPlayer) && !x.def.hidden).RandomElementWithFallback();
            if (f == null) return;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, map);
            parms.faction = f;
            parms.forced = true;
            IncidentDefOf.TraderCaravanArrival.Worker.TryExecute(parms);
        }

        /// <summary>From tier 3 the realm's knights ride to the colony's aid against the cult, if an ally can send them.</summary>
        public static void MaybeAid(Map map)
        {
            RequestsWorld w = I;
            if (w == null || w.Tier < 3 || map == null || !Rand.Chance(0.5f)) return;
            Faction ally = Find.FactionManager.AllFactionsVisible.Where(f => !f.IsPlayer && f.PlayerRelationKind == FactionRelationKind.Ally && f.def.humanlikeFaction).RandomElementWithFallback();
            if (ally == null) return;
            WitchFactorComponent.Instance?.After(GenDate.TicksPerHour, () =>
            {
                if (!Find.Maps.Contains(map)) return;
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
                parms.faction = ally;
                parms.forced = true;
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                parms.raidStrategy = RaidStrategyDefOf.ImmediateAttackFriendly;
                if (IncidentDefOf.RaidFriendly.Worker.TryExecute(parms))
                    Messages.Message("RZ_Renown_Aid".Translate(ally.Name), MessageTypeDefOf.PositiveEvent, false);
            });
        }

        private static HashSet<string> great = new HashSet<string> { "RZ_WhiteWhale", "RZ_GreatRabbit", "RZ_BlackSerpent" };

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            RequestsWorld w = I;
            if (w == null || victim == null) return;
            Pawn killer = dinfo?.Instigator as Pawn;
            bool ours = killer?.Faction == Faction.OfPlayer || victim.MapHeld?.IsPlayerHome == true;
            Faction cult = WitchCultDefs.Get();

            if (AnimeCompat.CountsAsBeast(victim) && ours)
            {
                w.beastsSlain++;
                if (great.Contains(victim.kindDef.defName)) { w.greatSlain++; w.Gain(victim.kindDef.defName == "RZ_WhiteWhale" ? 8 : 5, victim.LabelShortCap); }
                foreach (var (q, r) in Open().Where(x => x.q.State == QuestState.Ongoing))
                    if (r.kind == RequestKind.Bounty || (r.kind == RequestKind.WhiteWhale && victim.kindDef.defName == "RZ_WhiteWhale")) r.have++;
            }
            if (ours && victim.kindDef != null)
            {
                foreach (var (q, r) in Open().Where(x => x.q.State == QuestState.Ongoing))
                    if (r.kind == RequestKind.Lifeblood && victim.kindDef.defName == "RZ_Elgina" || r.kind == RequestKind.Sparka && victim.kindDef.defName == "RZ_Guiltylowe"
                        || r.kind == RequestKind.ShinobiPurge && Shinobi.Rank(victim) > 0 && victim.Faction != Faction.OfPlayer
                        || r.kind == RequestKind.Undead && Undead.Is(victim) && victim.Faction != Faction.OfPlayer) r.have++;
            }
            if (cult != null && victim.Faction == cult && ours)
            {
                foreach (var (q, r) in Open().Where(x => x.q.State == QuestState.Ongoing))
                    if (r.kind == RequestKind.CultCell) r.have++;
                if (victim.kindDef == WitchCultDefs.Archbishop)
                {
                    w.bishopsSlain++;
                    w.Gain(4, victim.LabelShortCap);
                    if (ModsConfig.IdeologyActive && RZ_RequestDefOf.RZ_ArchbishopSlainGlad != null)
                        foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
                            if (Precepts.Holds(p, "RZ_WitchFactors_Abhorrent")) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_RequestDefOf.RZ_ArchbishopSlainGlad);
                }
            }
            if (Dragons.IsTrueDragon(victim) && ours && victim.Faction != Faction.OfPlayer)
            {
                w.dragonsSlain++;
                w.Gain(6, victim.LabelShortCap);
            }
            Precepts.OnDragonDeath(victim);
        }
    }

    public class ThoughtWorker_ColonyRenown : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!RZMod.Settings.renown || p.Faction != Faction.OfPlayer) return ThoughtState.Inactive;
            int t = RequestsWorld.I?.Tier ?? 0;
            return t <= 0 ? ThoughtState.Inactive : ThoughtState.ActiveAtStage(Mathf.Min(t, 4) - 1);
        }
    }

    /// <summary>A request the colony could fulfil right now: the goods are in the stockpile, waiting in the ledger.</summary>
    public class Alert_RZRequestReady : Alert
    {
        public Alert_RZRequestReady()
        {
            defaultLabel = "RZ_Alert_RequestReady".Translate();
            defaultExplanation = "RZ_Alert_RequestReadyDesc".Translate();
        }

        public override AlertReport GetReport()
        {
            int now = Find.TickManager.TicksGame;
            if (now - lastCheck < 60 && now >= lastCheck) return cached;
            lastCheck = now;
            cached = RequestsWorld.Open().Any(x => x.q.State == QuestState.Ongoing && x.r.kind == RequestKind.Delivery && RequestsWorld.Stocked(x.r) >= x.r.need);
            return cached;
        }

        private static bool cached;
        private static int lastCheck = -9999;

        protected override void OnClick()
        {
            MainButtonDef b = DefDatabase<MainButtonDef>.GetNamedSilentFail("RZ_Ledger");
            if (b != null) Find.MainTabsRoot.SetCurrentTab(b);
        }
    }
}
