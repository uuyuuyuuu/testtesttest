using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Who rules, and how each country decides it.
    //  - Lugunica: the Royal Selection (Lugunica.cs). Five camps the Council recognised, and room for the colony's own.
    //  - Vollachia: the Imperial Selection Ceremony. Every sibling of imperial blood who takes up the Yang Sword fights the
    //    others until one is left. The colony can back one of them, or put forward its own heir, and then has to survive the
    //    others' assassins.
    //  - Kararagi: the League of Cities, ten mayors who pick a chief every year, and everyone's vote is for sale.
    //  - Gusteko: nobody campaigns. Odglass chooses the Holy King, and the Church rules in their name.

    [DefOf]
    public static class RZ_ThroneDefOf
    {
        public static LetterDef RZ_RegisterLetter;
        public static HediffDef RZ_Emperor, RZ_HolyKing, RZ_HiredBlade, RZ_DivineGeneral, RZ_TempleBlessing;
        public static ThoughtDef RZ_SparkaWon, RZ_SparkaLost;
        static RZ_ThroneDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ThroneDefOf));
    }

    /// <summary>Someone in the running for a throne: a recognised camp, a League mayor, or an heir of the imperial blood.</summary>
    public class Contender : IExposable
    {
        public string key, name, seat;
        public Pawn pawn;
        public float standing;
        public int funds;
        public bool fallen;
        public string fallenTo;

        public string Name => pawn?.Name != null ? pawn.Name.ToStringShort : !name.NullOrEmpty() ? name : ("RZ_Cand_" + key).Translate().ToString();

        public void ExposeData()
        {
            Scribe_Values.Look(ref key, "key");
            Scribe_Values.Look(ref name, "name");
            Scribe_Values.Look(ref seat, "seat");
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref standing, "standing");
            Scribe_Values.Look(ref funds, "funds");
            Scribe_Values.Look(ref fallen, "fallen");
            Scribe_Values.Look(ref fallenTo, "fallenTo");
        }
    }

    public static class Thrones
    {
        public const int Day = GenDate.TicksPerDay;

        /// <summary>The bloodline traits turn up on new people only while the setting's on.</summary>
        public static void ApplyCommonality()
        {
            var f = HarmonyLib.AccessTools.Field(typeof(TraitDef), "commonality");
            if (f == null) return;
            foreach (TraitDef t in new[] { RZ_BloodDefOf.RZ_T_RoyalBlood, RZ_BloodDefOf.RZ_T_ImperialBlood })
                if (t != null) f.SetValue(t, RZMod.Settings.bloodlines ? 0.004f : 0f);
        }

        public static void Letter(string label, string text, int page, LookTargets look = null)
        {
            var l = (Letter_Register)LetterMaker.MakeLetter(label, text, RZ_ThroneDefOf.RZ_RegisterLetter, look);
            l.page = page;
            Find.LetterStack.ReceiveLetter(l);
        }

        public static Map Home => Find.AnyPlayerHomeMap;

        // ───── money ─────

        private static IEnumerable<Thing> Coin(ThingDef d) =>
            Find.Maps.Where(m => m.IsPlayerHome).SelectMany(m => m.listerThings.ThingsOfDef(d)).Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer));

        public static int Have(ThingDef d = null) => Coin(d ?? ThingDefOf.Silver).Sum(t => t.stackCount);

        public static bool Pay(int n, ThingDef d = null)
        {
            d ??= ThingDefOf.Silver;
            if (Have(d) < n) return false;
            foreach (Thing t in Coin(d).ToList())
            {
                if (n <= 0) break;
                int take = Mathf.Min(n, t.stackCount);
                t.SplitOff(take).Destroy();
                n -= take;
            }
            return true;
        }

        public static Thing Make(ThingDef d, int n) { Thing t = ThingMaker.MakeThing(d); t.stackCount = n; return t; }

        public static void Gift(params Thing[] things)
        {
            Map m = Home;
            if (m == null) return;
            Lugunica.Drop(m, things.Where(t => t != null).ToList());
        }

        // ───── people ─────

        public static void Join(Pawn p, Map map)
        {
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 at, map, CellFinder.EdgeRoadChance_Friendly, false, null)) at = DropCellFinder.TradeDropSpot(map);
            p.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(at, map, 4), map);
        }

        /// <summary>A hostile band led by someone in particular: their own nation's soldiers if it's at war with the colony, hired swords if not.</summary>
        public static List<Pawn> Band(Map map, Pawn leader, Faction preferred, float pointsFactor)
        {
            Faction f = HostileFor(preferred);
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile, false, null)) return null;
            var came = new List<Pawn>();
            try
            {
                float pts = Mathf.Max(f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat) + 1f, StorytellerUtility.DefaultThreatPointsNow(map) * pointsFactor);
                came.AddRange(PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms { groupKind = PawnGroupKindDefOf.Combat, tile = map.Tile, faction = f, points = pts }));
            }
            catch (Exception e) { Log.Warning("[Re:Zero] Could not raise a band: " + e.Message); }
            if (leader != null && !leader.Dead && !leader.Spawned)
            {
                if (Find.WorldPawns.Contains(leader)) Find.WorldPawns.RemovePawn(leader);
                if (leader.Faction != f) leader.SetFaction(f);
                came.Insert(0, leader);
            }
            if (came.Count == 0) return null;
            foreach (Pawn p in came) GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 6), map);
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, true, false, false, false, true), map, came);
            return came;
        }

        /// <summary>Makes someone a wolf, tiger or leopard person (with Biotech; without it, nothing changes).</summary>
        public static void BeastPerson(Pawn p)
        {
            if (!ModsConfig.BiotechActive || p.genes == null || RZ_DemiDefOf.RZ_Beastfolk == null) return;
            GeneDef kind = new[] { RZ_DemiDefOf.RZ_Beast_Wolf, RZ_DemiDefOf.RZ_Beast_Wolf, RZ_DemiDefOf.RZ_Beast_Tiger, RZ_DemiDefOf.RZ_Beast_Leopard }.Where(g => g != null).RandomElementWithFallback();
            if (!p.genes.HasActiveGene(RZ_DemiDefOf.RZ_Beastfolk)) p.genes.AddGene(RZ_DemiDefOf.RZ_Beastfolk, true);
            if (kind != null && !p.genes.HasActiveGene(kind)) p.genes.AddGene(kind, true);
            Demihumans.Sync(p);
        }

        private static readonly string[] KararagiNames = { "Kiyomasa", "Rokuro", "Shinsuke", "Hanzo", "Tsuruko", "Ogin", "Matsu", "Sakon", "Gennai", "Yahei", "Kocho", "Ichibe" };
        private static readonly string[] GustekoNames = { "Aldric", "Sigrun", "Ostrel", "Vesna", "Ilmar", "Ragna", "Theodan", "Liesel", "Harvald", "Ysolde" };
        public static string KararagiName() => KararagiNames.RandomElement() + " " + new[] { "Kuzuha", "Tobiume", "Sagara", "Inaba", "Hoshizaki", "Naruse" }.RandomElement();
        public static string GustekoName() => GustekoNames.RandomElement();

        public static Faction HostileFor(Faction preferred) =>
            preferred != null && preferred.HostileTo(Faction.OfPlayer) ? preferred
            : Find.FactionManager.AllFactionsVisible.Where(x => x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction && !x.def.hidden && x != WitchCultDefs.Get() && !x.temporary).RandomElementWithFallback();

        public static Pawn Strongest(Map map) =>
            map?.mapPawns.FreeColonistsSpawned.Where(p => !p.Downed && !p.WorkTagIsDisabled(WorkTags.Violent)).OrderByDescending(Prowess).FirstOrDefault();

        public static float Prowess(Pawn p)
        {
            if (p?.skills == null) return 0f;
            float s = p.skills.GetSkill(SkillDefOf.Melee).Level * 1.5f + p.skills.GetSkill(SkillDefOf.Shooting).Level * 0.4f;
            s += p.equipment?.Primary?.GetStatValue(StatDefOf.MarketValue) is float v ? Mathf.Min(8f, v / 250f) : 0f;
            s += WitchFactorUtility.FactorsOf(p).Count() * 6f;
            if (Lugunica.HasDP(p)) s += 6f;
            if (p.equipment?.Primary is EnchantedSword) s += 8f;
            s *= p.health.summaryHealth.SummaryHealthPercent;
            return s;
        }

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            ImperialSelectionWorld.I?.Notify_Killed(victim, dinfo);
            CultWorld.I?.Notify_Killed(victim, dinfo);
            if (RZMod.Settings.vollachia && victim?.health?.hediffSet?.HasHediff(RZ_ThroneDefOf.RZ_DivineGeneral) == true && dinfo?.Instigator is Pawn k && k.Faction == Faction.OfPlayer)
            {
                // Vollachia respects whoever beats one of the Nine.
                NationDefs.Get(Nation.Vollachia)?.TryAffectGoodwillWith(Faction.OfPlayer, 8, false, false);
                if (RequestsWorld.I != null) RequestsWorld.I.renown += 4;
                Messages.Message("RZ_GeneralFell".Translate(victim.Named("PAWN"), k.Named("KILLER")), MessageTypeDefOf.PositiveEvent, false);
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class ThronesInit
    {
        static ThronesInit() { try { Thrones.ApplyCommonality(); } catch (Exception e) { Log.Warning("[Re:Zero] bloodlines: " + e.Message); } }
    }

    /// <summary>A letter that opens the Register of Thrones at the right page.</summary>
    public class Letter_Register : ChoiceLetter
    {
        public int page;

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                int pg = page;
                yield return new DiaOption((pg == 4 ? "RZ_Gospel_Open" : "RZ_Reg_Open").Translate())
                {
                    action = () => { Find.WindowStack.Add(pg == 4 ? (Window)new Dialog_Gospel() : new Dialog_Register(pg)); Find.LetterStack.RemoveLetter(this); },
                    resolveTree = true
                };
                if (lookTargets.IsValid()) yield return Option_JumpToLocation;
                yield return Option_Close;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref page, "page");
        }
    }

    // ───────────────────────── Vollachia: the Imperial Selection Ceremony ─────────────────────────

    public class ImperialSelectionWorld : WorldComponent
    {
        public List<Contender> heirs = new List<Contender>();
        public Pawn entrant, emperor;
        public string backing, emperorName;
        public bool started, over;
        public int startAt = -1, nextCull = -1, nextAssassins = -1, nextTribute = -1, held, nextSparka = -1, nextCeremony = -1;

        public ImperialSelectionWorld(World world) : base(world) { }
        public static ImperialSelectionWorld I => Find.World?.GetComponent<ImperialSelectionWorld>();
        public static bool On => RZMod.Settings.imperialSelection && RZMod.Settings.nations && Bloodlines.On;
        public static Faction Empire => NationDefs.Get(Nation.Vollachia);

        public bool Active => started && !over;
        public IEnumerable<Contender> Living => heirs.Where(h => !h.fallen);
        public Contender Backed => backing == null ? null : heirs.FirstOrDefault(h => h.key == backing);

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 1333 || !On || Empire == null) return;
            try { Tick(now); }
            catch (Exception e) { Log.ErrorOnce("[Re:Zero] Imperial Selection: " + e, 0x52CA1); }
        }

        private void Tick(int now)
        {
            if (emperor != null && emperor.Faction == Faction.OfPlayer && !emperor.Dead && now >= nextTribute && nextTribute > 0)
            {
                nextTribute = now + 15 * Thrones.Day;
                Thrones.Gift(Thrones.Make(ThingDefOf.Gold, 40), Thrones.Make(ThingDefOf.Silver, 500));
                Messages.Message("RZ_IS_Tribute".Translate(), MessageTypeDefOf.PositiveEvent, false);
            }
            if (!started || over)
            {
                // A new emperor dies eventually, and then it starts again; the first time, a month or two in.
                int due = over ? nextCeremony : startAt;
                if (due < 0) { if (over) nextCeremony = now + Rand.Range(3, 5) * GenDate.TicksPerYear; else startAt = now + Rand.Range(30, 70) * Thrones.Day; return; }
                if (now >= due && (emperor == null || emperor.Dead || emperor.Faction != Faction.OfPlayer)) Begin();
                return;
            }
            KeepHeirs();
            if (entrant != null && (entrant.Dead || entrant.Destroyed || entrant.Faction != Faction.OfPlayer)) EntrantLost();
            if (End()) return;
            if (now >= nextCull)
            {
                nextCull = now + (entrant != null ? Rand.Range(16, 26) : Rand.Range(8, 14)) * Thrones.Day;
                Cull();
                if (End()) return;
            }
            if (entrant != null && now >= nextAssassins)
            {
                nextAssassins = now + Rand.Range(12, 22) * Thrones.Day;
                SendAssassins();
            }
        }

        /// <summary>The heirs are real people, out in the world somewhere. Don't let the world forget them.</summary>
        private void KeepHeirs()
        {
            foreach (Contender c in heirs.Where(h => !h.fallen))
            {
                if (c.pawn == null || c.pawn.Dead || c.pawn.Destroyed || c.pawn.Discarded) { c.fallen = true; c.fallenTo ??= "RZ_IS_Unknown".Translate(); continue; }
                Find.WorldPawns.ForcefullyKeptPawns.Add(c.pawn);
            }
        }

        public void Begin()
        {
            int now = Find.TickManager.TicksGame;
            started = true; over = false; held++;
            heirs.Clear(); backing = null; emperor = null; emperorName = null; nextTribute = -1;
            int n = Rand.RangeInclusive(4, 6);
            for (int i = 0; i < n; i++)
            {
                Pawn p = MakeHeir();
                if (p == null) continue;
                heirs.Add(new Contender { key = "heir" + held + "_" + i, pawn = p, name = p.Name?.ToStringShort ?? p.LabelShort, standing = Mathf.Clamp01(Thrones.Prowess(p) / 40f + Rand.Range(0f, 0.25f)) });
            }
            nextCull = now + 12 * Thrones.Day;
            nextAssassins = -1;
            Bloodlines.Recount();
            Thrones.Letter("RZ_IS_BeginLabel".Translate(), "RZ_IS_Begin".Translate(Empire.Name, string.Join("\n", heirs.Select(h => "  - " + h.Name))), 1);
        }

        private static Pawn MakeHeir()
        {
            PawnKindDef kind = NationDefs.KindsOf(Nation.Vollachia, "elite", "noble", "blade").RandomElementWithFallback() ?? PawnKindDefOf.Villager;
            Pawn p = SideStories.Generate(kind, Empire, Rand.Bool ? Gender.Male : Gender.Female, Rand.Range(18f, 34f));
            if (p == null) return null;
            if (p.Name is NameTriple nt) p.Name = new NameTriple(nt.First, nt.Nick, "Vollachia");
            SideStories.Trait(p, RZ_BloodDefOf.RZ_T_ImperialBlood);
            SideStories.Skill(p, SkillDefOf.Melee, 4, 10);
            SideStories.Skill(p, SkillDefOf.Social, 3, 8);
            Bloodlines.Sync(p);
            if (!Find.WorldPawns.Contains(p)) Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
            Find.WorldPawns.ForcefullyKeptPawns.Add(p);
            return p;
        }

        /// <summary>One sibling kills another, somewhere far from here. The strong rarely lose; the colony's money helps.</summary>
        private void Cull()
        {
            var alive = Living.ToList();
            if (alive.Count < 2) return;
            Contender killer = alive.RandomElementByWeight(c => 0.2f + c.standing + c.funds / 4000f);
            Contender victim = alive.Where(c => c != killer).RandomElementByWeight(c => 1.3f - c.standing - Mathf.Min(0.5f, c.funds / 4000f));
            Fall(victim, killer.Name);
            killer.standing = Mathf.Min(1f, killer.standing + 0.1f);
            Messages.Message("RZ_IS_Fell".Translate(victim.Name, killer.Name, Living.Count() + (entrant != null ? 1 : 0)), MessageTypeDefOf.NeutralEvent, false);
            if (victim.key == backing) Thrones.Letter("RZ_IS_BackedFellLabel".Translate(), "RZ_IS_BackedFell".Translate(victim.Name, killer.Name), 1);
        }

        private void Fall(Contender c, string by)
        {
            c.fallen = true;
            c.fallenTo = by;
            if (c.pawn != null && !c.pawn.Dead)
            {
                Find.WorldPawns.ForcefullyKeptPawns.Remove(c.pawn);
                try { if (!c.pawn.Spawned) c.pawn.Kill(null); }
                catch (Exception e) { Log.Warning("[Re:Zero] An heir's death: " + e.Message); }
            }
            Bloodlines.Recount();
        }

        private void SendAssassins()
        {
            Map map = entrant?.MapHeld;
            if (map == null || !map.IsPlayerHome) return;
            Contender rival = Living.Where(c => c.pawn != null && !c.pawn.Spawned).OrderByDescending(c => c.standing).FirstOrDefault();
            if (rival == null) return;
            bool personally = Rand.Chance(0.6f);
            List<Pawn> came = Thrones.Band(map, personally ? rival.pawn : null, Empire, personally ? 0.7f : 1f);
            if (came == null) return;
            Thrones.Letter("RZ_IS_AssassinsLabel".Translate(), (personally ? "RZ_IS_RivalComes" : "RZ_IS_Assassins").Translate(rival.Name, entrant.Named("PAWN")), 1, new LookTargets(came));
        }

        public void Notify_Killed(Pawn victim, DamageInfo? dinfo)
        {
            if (!Active || victim == null) return;
            Contender c = heirs.FirstOrDefault(h => h.pawn == victim && !h.fallen);
            if (c == null) return;
            string by = dinfo?.Instigator is Pawn k ? k.LabelShort : "RZ_IS_Unknown".Translate().ToString();
            c.fallen = true;
            c.fallenTo = by;
            Find.WorldPawns.ForcefullyKeptPawns.Remove(victim);
            if (dinfo?.Instigator is Pawn kp && kp.Faction == Faction.OfPlayer)
            {
                Messages.Message("RZ_IS_RivalSlain".Translate(c.Name, by, Living.Count()), victim, MessageTypeDefOf.PositiveEvent, false);
                Empire?.TryAffectGoodwillWith(Faction.OfPlayer, 6, false, false);   // the Empire admires a heir who wins
            }
        }

        public void Notify_HeirDied(Pawn p)
        {
            if (Active && p == entrant) EntrantLost();
        }

        /// <summary>The Yang Sword chose someone of the colony's. If the ceremony is running, the register will take their name.</summary>
        public void Notify_Chosen(Pawn p)
        {
            if (!On || p.Faction != Faction.OfPlayer) return;
            if (Active && entrant == null)
                Thrones.Letter("RZ_IS_CanEnterLabel".Translate(), "RZ_IS_CanEnter".Translate(p.Named("PAWN")), 1, p);
        }

        public bool CanEnter(Pawn p, out string why)
        {
            why = null;
            if (!Active) why = "RZ_IS_NotRunning";
            else if (entrant != null) why = "RZ_IS_AlreadyEntered";
            else if (!Bloodlines.Imperial(p)) why = "RZ_IS_NoBlood";
            else if (!Bloodlines.Chosen(p)) why = "RZ_IS_NotChosen";
            return why == null;
        }

        public void Enter(Pawn p)
        {
            entrant = p;
            backing = null;
            nextAssassins = Find.TickManager.TicksGame + Rand.Range(6, 12) * Thrones.Day;
            Empire?.TryAffectGoodwillWith(Faction.OfPlayer, -10, false, false);   // they'd have preferred someone of their own
            Thrones.Letter("RZ_IS_EnteredLabel".Translate(), "RZ_IS_Entered".Translate(p.Named("PAWN"), Living.Count()), 1, p);
        }

        public void Back(Contender c, int silver)
        {
            if (!Thrones.Pay(silver)) return;
            if (backing != c.key) { backing = c.key; }
            c.funds += silver;
            c.standing = Mathf.Min(1f, c.standing + 0.04f * silver / 500f * (1f - c.standing * 0.5f));
            Empire?.TryAffectGoodwillWith(Faction.OfPlayer, Mathf.Max(1, silver / 250), false, false);
            Messages.Message("RZ_IS_Backed".Translate(c.Name, silver), MessageTypeDefOf.NeutralEvent, false);
        }

        private void EntrantLost()
        {
            Pawn e = entrant;
            entrant = null;
            Thrones.Letter("RZ_IS_EntrantLostLabel".Translate(), "RZ_IS_EntrantLost".Translate(e?.LabelShort ?? "?"), 1);
        }

        private bool End()
        {
            var alive = Living.ToList();
            int count = alive.Count + (entrant != null ? 1 : 0);
            if (count > 1) return false;
            over = true;
            nextCeremony = Find.TickManager.TicksGame + Rand.Range(3, 5) * GenDate.TicksPerYear;
            if (entrant != null) { CrownEntrant(); return true; }
            if (alive.Count == 1) { CrownHeir(alive[0]); return true; }
            Thrones.Letter("RZ_IS_EmptyLabel".Translate(), "RZ_IS_Empty".Translate(), 1);
            return true;
        }

        private void CrownEntrant()
        {
            Pawn e = entrant;
            emperor = e;
            emperorName = e.LabelShort;
            entrant = null;
            if (!e.health.hediffSet.HasHediff(RZ_BloodDefOf.RZ_Emperor)) e.health.AddHediff(RZ_BloodDefOf.RZ_Emperor);
            Empire?.TryAffectGoodwillWith(Faction.OfPlayer, 200, false, false);
            nextTribute = Find.TickManager.TicksGame + 15 * Thrones.Day;
            Map map = e.MapHeld ?? Thrones.Home;
            var guards = new List<Pawn>();
            if (map != null)
            {
                foreach (PawnKindDef k in NationDefs.KindsOf(Nation.Vollachia, "elite", "blade").InRandomOrder().Take(2))
                {
                    Pawn g = SideStories.Generate(k, Empire, Rand.Bool ? Gender.Male : Gender.Female, Rand.Range(22f, 40f));
                    if (g == null) continue;
                    Thrones.Join(g, map);
                    guards.Add(g);
                }
            }
            Thrones.Gift(Thrones.Make(ThingDefOf.Gold, 120));
            Find.LetterStack.ReceiveLetter("RZ_IS_CrownedLabel".Translate(), "RZ_IS_Crowned".Translate(e.Named("PAWN"), Bloodlines.HeirLabel(Bloodlines.Manifesters), Bloodlines.Might.ToStringPercent()),
                LetterDefOf.PositiveEvent, new LookTargets(guards.Prepend(e)));
        }

        private void CrownHeir(Contender c)
        {
            emperor = c.pawn;
            emperorName = c.Name;
            if (c.pawn != null)
            {
                if (!c.pawn.health.hediffSet.HasHediff(RZ_BloodDefOf.RZ_Emperor)) c.pawn.health.AddHediff(RZ_BloodDefOf.RZ_Emperor);
                if (c.pawn.Faction != Empire) c.pawn.SetFaction(Empire);
            }
            if (backing == c.key)
            {
                Empire?.TryAffectGoodwillWith(Faction.OfPlayer, 60, false, false);
                int silver = c.funds * 2 + 1000;
                Thrones.Gift(Thrones.Make(ThingDefOf.Silver, silver), Thrones.Make(ThingDefOf.Gold, 60), ImperialGift());
                Thrones.Letter("RZ_IS_BackedWonLabel".Translate(), "RZ_IS_BackedWon".Translate(c.Name, silver), 1);
            }
            else Thrones.Letter("RZ_IS_HeirWonLabel".Translate(), "RZ_IS_HeirWon".Translate(c.Name, Empire.Name), 1);
        }

        private static Thing ImperialGift()
        {
            ThingDef d = new[] { "RZ_BlueDragonSword", "RZ_LionKnightMace", "RZ_DragonBoneFlute", "RZ_PruningShears" }
                .Select(n => DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(x => x != null).RandomElementWithFallback();
            return d == null ? null : ThingMaker.MakeThing(d, GenStuff.DefaultStuffFor(d));
        }

        // ───── Ginunhive: a Sparka on the Gladiator Island ─────

        public bool CanSparka(out string why)
        {
            why = null;
            if (Empire == null || Empire.HostileTo(Faction.OfPlayer)) why = "RZ_Sparka_Hostile";
            else if (Find.TickManager.TicksGame < nextSparka) why = "RZ_Sparka_Soon";
            return why == null;
        }

        /// <summary>Sent to fight on Ginunhive. The island's sand decides; the fighter comes home with silver and glory or with scars.</summary>
        public void Sparka(Pawn p)
        {
            nextSparka = Find.TickManager.TicksGame + 20 * Thrones.Day;
            float me = Thrones.Prowess(p);
            float foe = Rand.Range(14f, 34f);
            bool won = me + Rand.Range(-8f, 8f) >= foe;
            if (won)
            {
                int silver = Mathf.RoundToInt(250 + foe * 30f);
                Thrones.Gift(Thrones.Make(ThingDefOf.Silver, silver));
                Empire?.TryAffectGoodwillWith(Faction.OfPlayer, 4, false, false);
                if (RZ_ThroneDefOf.RZ_SparkaWon != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ThroneDefOf.RZ_SparkaWon);
                SideStories.Skill(p, SkillDefOf.Melee, 1);
                Find.LetterStack.ReceiveLetter("RZ_Sparka_WonLabel".Translate(), "RZ_Sparka_Won".Translate(p.Named("PAWN"), silver), LetterDefOf.PositiveEvent, p);
            }
            else
            {
                for (int i = 0; i < 3 && !p.Dead; i++)
                {
                    BodyPartRecord part = p.health.hediffSet.GetNotMissingParts().Where(b => b.depth == BodyPartDepth.Outside && b.def != BodyPartDefOf.Head).RandomElementWithFallback();
                    if (part == null) break;
                    HediffDef cut = HediffDefOf.Cut;
                    Hediff_Injury inj = (Hediff_Injury)HediffMaker.MakeHediff(cut, p, part);
                    inj.Severity = Rand.Range(3f, 7f);
                    p.health.AddHediff(inj, part);
                }
                if (RZ_ThroneDefOf.RZ_SparkaLost != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ThroneDefOf.RZ_SparkaLost);
                Find.LetterStack.ReceiveLetter("RZ_Sparka_LostLabel".Translate(), "RZ_Sparka_Lost".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref heirs, "heirs", LookMode.Deep);
            Scribe_References.Look(ref entrant, "entrant");
            Scribe_References.Look(ref emperor, "emperor");
            Scribe_Values.Look(ref backing, "backing");
            Scribe_Values.Look(ref emperorName, "emperorName");
            Scribe_Values.Look(ref started, "started");
            Scribe_Values.Look(ref over, "over");
            Scribe_Values.Look(ref startAt, "startAt", -1);
            Scribe_Values.Look(ref nextCull, "nextCull", -1);
            Scribe_Values.Look(ref nextAssassins, "nextAssassins", -1);
            Scribe_Values.Look(ref nextTribute, "nextTribute", -1);
            Scribe_Values.Look(ref nextSparka, "nextSparka", -1);
            Scribe_Values.Look(ref nextCeremony, "nextCeremony", -1);
            Scribe_Values.Look(ref held, "held");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) heirs ??= new List<Contender>();
        }
    }

    // ───────────────────────── Kararagi: the League of Cities ─────────────────────────

    public class LeagueWorld : WorldComponent
    {
        public List<Contender> mayors = new List<Contender>();
        public string backing, chief;
        public int election = -1, nextNews = -1, round;
        public int contractEnds = -1;

        public LeagueWorld(World world) : base(world) { }
        public static LeagueWorld I => Find.World?.GetComponent<LeagueWorld>();
        public static bool On => RZMod.Settings.kararagi && RZMod.Settings.nations;
        public static Faction League => NationDefs.Get(Nation.Kararagi);
        public Contender Backed => backing == null ? null : mayors.FirstOrDefault(m => m.key == backing);

        private static readonly (string key, string seat)[] Seats =
        {
            ("Magoji", "Banan"), ("Hoshin", "Ivada"), ("Kyo", "Kyo"), ("Fusumi", "Fusumi"), ("Outou", "Outou"), ("Azamiki", "Azamiki"), ("Tenmitsu", "Tenmitsu"),
        };

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 1777 || !On || League == null) return;
            try
            {
                if (election < 0) { if (now >= 20 * Thrones.Day) NewRound(now, true); return; }
                if (now >= nextNews) News(now);
                if (now >= election) Decide(now);
            }
            catch (Exception e) { Log.ErrorOnce("[Re:Zero] League of Cities: " + e, 0x52CA2); }
        }

        private void NewRound(int now, bool announce)
        {
            round++;
            mayors.Clear();
            backing = null;
            foreach (var (key, seat) in Seats.InRandomOrder().Take(4))
            {
                string name = key == "Magoji" ? "RZ_League_Riften".Translate().ToString() : key == "Hoshin" ? "RZ_League_Anastasia".Translate().ToString()
                    : Thrones.KararagiName();
                mayors.Add(new Contender { key = key + round, name = name, seat = seat, standing = Rand.Range(0.2f, 0.6f) + (key == "Hoshin" ? 0.1f : 0f) });
            }
            election = now + 50 * Thrones.Day;
            nextNews = now + 12 * Thrones.Day;
            if (announce)
                Thrones.Letter("RZ_League_BeginLabel".Translate(), "RZ_League_Begin".Translate(string.Join("\n", mayors.Select(m => "  - " + m.Name + ", " + m.seat))), 2);
        }

        private void News(int now)
        {
            nextNews = now + Rand.Range(10, 16) * Thrones.Day;
            foreach (Contender m in mayors) m.standing = Mathf.Clamp(m.standing + Rand.Range(-0.06f, 0.06f), 0.05f, 0.95f);
            Contender bought = mayors.RandomElement();
            bought.standing = Mathf.Min(0.95f, bought.standing + 0.08f);
            Messages.Message("RZ_League_News".Translate(bought.Name, bought.seat), MessageTypeDefOf.NeutralEvent, false);
        }

        private void Decide(int now)
        {
            Contender win = mayors.OrderByDescending(m => m.standing + m.funds / 3000f + Rand.Range(0f, 0.15f)).FirstOrDefault();
            chief = win?.Name;
            if (win != null && win.key == backing)
            {
                int silver = win.funds * 2 + 600;
                League?.TryAffectGoodwillWith(Faction.OfPlayer, 25, false, false);
                Thrones.Gift(Thrones.Make(ThingDefOf.Silver, silver));
                // A chief remembers who paid for the votes: the League's caravans come first to you.
                Map m = Thrones.Home;
                if (m != null && League != null)
                {
                    IncidentParms p = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, m);
                    p.faction = League;
                    Find.Storyteller.incidentQueue.Add(IncidentDefOf.TraderCaravanArrival, now + 3 * Thrones.Day, p, 2 * Thrones.Day);
                }
                Thrones.Letter("RZ_League_BackedWonLabel".Translate(), "RZ_League_BackedWon".Translate(win.Name, win.seat, silver), 2);
            }
            else if (win != null)
                Messages.Message("RZ_League_Won".Translate(win.Name, win.seat), MessageTypeDefOf.NeutralEvent, false);
            NewRound(now, false);
            election = now + GenDate.TicksPerYear;
            nextNews = now + 30 * Thrones.Day;
        }

        public void Bribe(Contender c, int silver)
        {
            if (!Thrones.Pay(silver)) return;
            if (backing != c.key) backing = c.key;
            c.funds += silver;
            c.standing = Mathf.Min(0.95f, c.standing + 0.05f * silver / 300f);
            // Everyone knows. Nobody minds. It's Kararagi.
            Messages.Message("RZ_League_Bribed".Translate(c.Name, silver), MessageTypeDefOf.NeutralEvent, false);
        }

        // ───── mercenaries for hire ─────

        public const int HireCost = 1200, HireDays = 30;

        public bool CanHire(out string why)
        {
            why = null;
            if (League == null || League.HostileTo(Faction.OfPlayer)) why = "RZ_Hire_Hostile";
            else if (Find.TickManager.TicksGame < contractEnds) why = "RZ_Hire_Busy";
            else if (Thrones.Have() < HireCost) why = "RZ_Reg_NoSilver";
            return why == null;
        }

        public void Hire()
        {
            Map map = Thrones.Home;
            if (map == null || !Thrones.Pay(HireCost)) return;
            contractEnds = Find.TickManager.TicksGame + HireDays * Thrones.Day;
            var came = new List<Pawn>();
            var kinds = NationDefs.KindsOf(Nation.Kararagi, "guard", "heavy", "elite", "archer", "blade").ToList();
            for (int i = 0; i < 3 && kinds.Count > 0; i++)
            {
                Pawn p = SideStories.Generate(kinds.RandomElement(), League, Rand.Chance(0.7f) ? Gender.Male : Gender.Female, Rand.Range(20f, 40f));
                if (p == null) continue;
                // The Iron Fang: wolf, cat and dog people, most of them.
                if (Rand.Chance(0.7f)) Thrones.BeastPerson(p);
                Thrones.Join(p, map);
                var h = (Hediff_HiredBlade)HediffMaker.MakeHediff(RZ_ThroneDefOf.RZ_HiredBlade, p);
                h.until = contractEnds;
                h.employer = League;
                p.health.AddHediff(h);
                came.Add(p);
            }
            // They ride Ligers: big wolf-like mounts, faster and hardier than earth dragons over distance.
            PawnKindDef liger = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_Liger");
            if (liger != null)
                for (int i = 0; i < 2; i++)
                {
                    Pawn l = PawnGenerator.GeneratePawn(new PawnGenerationRequest(liger, Faction.OfPlayer, forceGenerateNewPawn: true));
                    Thrones.Join(l, map);
                    var lh = (Hediff_HiredBlade)HediffMaker.MakeHediff(RZ_ThroneDefOf.RZ_HiredBlade, l);
                    lh.until = contractEnds;
                    lh.employer = League;
                    l.health.AddHediff(lh);
                }
            if (came.Count > 0)
                Find.LetterStack.ReceiveLetter("RZ_Hire_ArrivedLabel".Translate(), "RZ_Hire_Arrived".Translate(HireDays, string.Join(", ", came.Select(p => p.LabelShort))), LetterDefOf.PositiveEvent, new LookTargets(came));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref mayors, "mayors", LookMode.Deep);
            Scribe_Values.Look(ref backing, "backing");
            Scribe_Values.Look(ref chief, "chief");
            Scribe_Values.Look(ref election, "election", -1);
            Scribe_Values.Look(ref nextNews, "nextNews", -1);
            Scribe_Values.Look(ref round, "round");
            Scribe_Values.Look(ref contractEnds, "contractEnds", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) mayors ??= new List<Contender>();
        }
    }

    /// <summary>An Iron Fang mercenary on contract. When it runs out they collect their things and walk home.</summary>
    public class Hediff_HiredBlade : HediffWithComps
    {
        public int until = -1;
        public Faction employer;

        public override string LabelInBrackets => until > 0 ? (until - Find.TickManager.TicksGame).ToStringTicksToPeriod() : null;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || until < 0 || Find.TickManager.TicksGame < until) return;
            until = -1;
            Pawn p = pawn;
            Faction home = employer ?? LeagueWorld.League;
            if (home == null || home.HostileTo(Faction.OfPlayer))
                home = Find.FactionManager.AllFactionsVisible.Where(x => !x.IsPlayer && !x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction && !x.def.hidden).RandomElementWithFallback();
            WitchFactorComponent.Instance?.Defer(() =>
            {
                p.health.RemoveHediff(this);
                if (p.Dead || p.Faction != Faction.OfPlayer || home == null) return;   // nowhere to go home to: they stay
                p.SetFaction(home);
                if (p.Spawned && !p.Downed) LordMaker.MakeNewLord(p.Faction, new LordJob_ExitMapBest(Verse.AI.LocomotionUrgency.Walk, true, true), p.Map, new List<Pawn> { p });
                Messages.Message("RZ_Hire_Ends".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref until, "until", -1);
            Scribe_References.Look(ref employer, "employer");
        }
    }

    // ───────────────────────── Gusteko: the Holy Kingdom ─────────────────────────

    public class HolyKingdomWorld : WorldComponent
    {
        public string holyKing;
        public Pawn holyKingPawn;
        public int nextLook = -1, nextFeatherrun = -1, nextTithe = -1;

        public HolyKingdomWorld(World world) : base(world) { }
        public static HolyKingdomWorld I => Find.World?.GetComponent<HolyKingdomWorld>();
        public static bool On => RZMod.Settings.gusteko && RZMod.Settings.nations;
        public static Faction Church => NationDefs.Get(Nation.Gusteko);
        public static bool Welcome => Church is Faction f && !f.HostileTo(Faction.OfPlayer) && f.PlayerGoodwill >= 0;

        public const int SpiritCost = 900, CurseCost = 1400, SealCost = 600;

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 2111 || !On || Church == null) return;
            try { Tick(now); }
            catch (Exception e) { Log.ErrorOnce("[Re:Zero] Gusteko: " + e, 0x52CA3); }
        }

        private void Tick(int now)
        {
            if (holyKing.NullOrEmpty()) holyKing = Thrones.GustekoName();
            if (holyKingPawn != null && (holyKingPawn.Dead || holyKingPawn.Faction != Faction.OfPlayer)) { holyKingPawn = null; holyKing = null; }
            if (holyKingPawn != null && now >= nextTithe)
            {
                nextTithe = now + 15 * Thrones.Day;
                Thrones.Gift(Thrones.Make(DefDatabase<ThingDef>.GetNamedSilentFail("RZ_MagicStone") ?? ThingDefOf.Silver, 12), Thrones.Make(ThingDefOf.Silver, 300));
                Messages.Message("RZ_HK_Tithe".Translate(holyKingPawn.Named("PAWN")), MessageTypeDefOf.PositiveEvent, false);
            }
            if (nextLook < 0) nextLook = now + Rand.Range(60, 120) * Thrones.Day;
            else if (now >= nextLook) { nextLook = now + Rand.Range(120, 200) * Thrones.Day; OdglassLooks(); }
            if (nextFeatherrun < 0) nextFeatherrun = now + Rand.Range(40, 80) * Thrones.Day;
            else if (now >= nextFeatherrun) { nextFeatherrun = now + Rand.Range(50, 90) * Thrones.Day; Featherrun(); }
        }

        public static int Spirits(Pawn p) => ManaUtility.GateOf(p)?.spirits?.Count ?? 0;

        /// <summary>
        /// Odglass picks the Holy King herself, from anyone who can talk to spirits. Race, blood and birth don't matter to her,
        /// and heresy only matters to the Church. Now and then she looks the colony over.
        /// </summary>
        private void OdglassLooks()
        {
            if (holyKingPawn != null) return;
            Pawn best = PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => Spirits(p) >= 2 && p.DevelopmentalStage.Adult()).OrderByDescending(Spirits).FirstOrDefault();
            if (best == null || !Rand.Chance(0.5f)) return;
            holyKingPawn = best;
            holyKing = best.LabelShort;
            nextTithe = Find.TickManager.TicksGame + 15 * Thrones.Day;
            if (!best.health.hediffSet.HasHediff(RZ_ThroneDefOf.RZ_HolyKing)) best.health.AddHediff(RZ_ThroneDefOf.RZ_HolyKing);
            bool heretic = Gusteko.Heretic(best);
            Church?.TryAffectGoodwillWith(Faction.OfPlayer, heretic ? 10 : 40, false, false);
            Thrones.Letter("RZ_HK_ChosenLabel".Translate(), (heretic ? "RZ_HK_ChosenHeretic" : "RZ_HK_Chosen").Translate(best.Named("PAWN")), 3, best);
        }

        /// <summary>The Church still keeps sisters for the work it won't admit to. A colony that shelters heretics gets a visit.</summary>
        private void Featherrun()
        {
            Map map = Thrones.Home;
            if (map == null || Church == null || Church.PlayerGoodwill > 10) return;
            var heretics = map.mapPawns.FreeColonistsSpawned.Where(Gusteko.Heretic).ToList();
            if (heretics.Count == 0) return;
            Pawn target = heretics.RandomElement();
            var sisters = new List<Pawn>();
            PawnKindDef kind = NationDefs.KindsOf(Nation.Gusteko, "blade", "elite").RandomElementWithFallback() ?? PawnKindDefOf.Villager;
            int n = Rand.RangeInclusive(2, 3);
            for (int i = 0; i < n; i++)
            {
                Pawn s = SideStories.Generate(kind, Church, Gender.Female, Rand.Range(16f, 28f));
                if (s == null) continue;
                SideStories.Skill(s, SkillDefOf.Melee, 5, 12);
                // A curse doll: the sisters regenerate, which is the point of them.
                HediffDef doll = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_CurseDoll");
                if (doll != null && !s.health.hediffSet.HasHediff(doll)) s.health.AddHediff(doll);
                ThingDef knife = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Knife");
                if (knife != null) SideStories.Equip(s, knife);
                sisters.Add(s);
            }
            if (sisters.Count == 0) return;
            // Sisters don't come under the Church's own banner: it never admits to them.
            Faction f = Thrones.HostileFor(Church);
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Neutral, false, null)) return;
            foreach (Pawn s in sisters) { s.SetFaction(f); GenSpawn.Spawn(s, CellFinder.RandomClosewalkCellNear(entry, map, 4), map); }
            LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, false, true, false, false, false), map, sisters);
            Thrones.Letter("RZ_Featherrun_Label".Translate(), "RZ_Featherrun".Translate(target.Named("PAWN"), sisters.Count), 3, new LookTargets(sisters));
        }

        // ───── services ─────

        public static bool CanServe(Pawn p, int cost, out string why)
        {
            why = null;
            if (!Welcome) why = "RZ_Church_Closed";
            else if (Gusteko.Heretic(p)) why = "RZ_Church_Heretic";
            else if (Thrones.Have() < cost) why = "RZ_Reg_NoSilver";
            return why == null;
        }

        /// <summary>A spirit priest binds another spirit to a caster.</summary>
        public static void BindSpirit(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null || !g.SpiritUser || !Thrones.Pay(SpiritCost)) return;
            var free = g.elements.Where(e => !g.spirits.Contains(e)).ToList();
            if (free.Count == 0) return;
            g.spirits.Add(free.RandomElement());
            g.RefreshSpells(true);
            Church?.TryAffectGoodwillWith(Faction.OfPlayer, 3, false, false);
            Messages.Message("RZ_Church_Bound".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>A curse-arts teacher, one of the many who came to Gusteko after the Great Calamity.</summary>
        public static void TeachCurses(Pawn p)
        {
            if (!Thrones.Pay(CurseCost)) return;
            if (!Curses.IsArtist(p)) p.story.traits.GainTrait(new Trait(RZ_CurseDefOf.RZ_CurseArtist, 0, true), true);
            Curses.EnsureExtras(p);
            Messages.Message("RZ_Church_Cursed".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>The Church's seal, the one Noelle carries: proof against outside magic and curse arts, for anyone sworn.</summary>
        public static void Seal(Pawn p)
        {
            if (!Thrones.Pay(SealCost)) return;
            if (!p.health.hediffSet.HasHediff(RZ_SideDefOf.RZ_PreacherSeal)) p.health.AddHediff(RZ_SideDefOf.RZ_PreacherSeal);
            Church?.TryAffectGoodwillWith(Faction.OfPlayer, 5, false, false);
            Messages.Message("RZ_Church_Sealed".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref holyKing, "holyKing");
            Scribe_References.Look(ref holyKingPawn, "holyKingPawn");
            Scribe_Values.Look(ref nextLook, "nextLook", -1);
            Scribe_Values.Look(ref nextFeatherrun, "nextFeatherrun", -1);
            Scribe_Values.Look(ref nextTithe, "nextTithe", -1);
        }
    }

    // ───────────────────────── the Nine Divine Generals ─────────────────────────

    public static class DivineGenerals
    {
        private static readonly string[] Nine = { "Cecilus", "Arakiya", "Olbart", "Chisha", "Goz", "Moguro", "Yorna", "Madelyn", "Balleroy" };

        /// <summary>Now and then an imperial general leads a Vollachian band. Each holds one of the Nine seats, and fights like it.</summary>
        public static void Maybe(Pawn p, string role)
        {
            if (!RZMod.Settings.vollachia || role != "elite" || p?.health == null || !Rand.Chance(0.12f)) return;
            if (p.health.hediffSet.HasHediff(RZ_ThroneDefOf.RZ_DivineGeneral)) return;
            int seat = Rand.RangeInclusive(1, 9);
            var h = (Hediff_DivineGeneral)HediffMaker.MakeHediff(RZ_ThroneDefOf.RZ_DivineGeneral, p);
            h.seat = seat;
            p.health.AddHediff(h);
            SideStories.Skill(p, SkillDefOf.Melee, 6, 16);
            if (Rand.Chance(0.5f)) DivineProtections.Roll(p);
        }

        public static string SeatLabel(int seat) => ("RZ_General_Seat" + Mathf.Clamp(seat, 1, 9)).Translate();
    }

    public class Hediff_DivineGeneral : HediffWithComps
    {
        public int seat = 9;
        public override string LabelInBrackets => DivineGenerals.SeatLabel(seat);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref seat, "seat", 9);
        }
    }
}
