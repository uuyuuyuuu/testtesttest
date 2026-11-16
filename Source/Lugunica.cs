using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // The Dragon Kingdom of Lugunica, and Valga Cromwell.
    //  - The Royal Selection: a Dragon Insignia shines in one of your people's hands. They become a candidate with a knight
    //    at their side, the Kingdom's nobles back them (or don't), the Witch Cult tries to kill them, and after three years
    //    the Dragon Ceremony decides whether they're crowned.
    //  - Color titles: master an element and the Kingdom names you its Blue, Red, Green, Yellow, Black or White.
    //  - The Dragon History Stone foretells a threat; the Divine Dragon Church's Saintess heals with her sacraments;
    //    the Royal Guard and Marcos Gildark; Replacement Dolls among the Kingdom's envoys; Six Tongues bird letters that
    //    burn up in the wrong hands.
    //  - Valga: ancestral bones and a magic circle that make a man a ten-metre giant, the Night-Banishing stone, and the
    //    man who has killed more Divine Protection holders than anyone.

    [DefOf]
    public static class RZ_LugDefOf
    {
        public static HediffDef RZ_DragonMaiden, RZ_CandidateKnight, RZ_KnightsVow, RZ_Monarch, RZ_ColorTitle, RZ_DragonTouched, RZ_RoyalGuard, RZ_KnightRank,
            RZ_AncestralGiant, RZ_GiantAche, RZ_ReplacementDoll;
        public static ThingDef RZ_DragonInsignia, RZ_NightBanishingStone, RZ_AncestralBone, RZ_SixTonguesLetter;
        public static GameConditionDef RZ_NightBanished;
        public static TraitDef RZ_T_ProtectionSlayer;
        static RZ_LugDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_LugDefOf));
    }

    public static class Lugunica
    {
        public static bool On => RZMod.Settings.royalSelection && RZMod.Settings.nations;
        public static Faction Kingdom => NationDefs.Get(Nation.Lugunica);
        public static bool Friendly => Kingdom is Faction f && !f.HostileTo(Faction.OfPlayer);

        public static readonly ManaElement[] TitleElements = { ManaElement.Water, ManaElement.Fire, ManaElement.Wind, ManaElement.Earth, ManaElement.Yin, ManaElement.Yang };
        public static readonly string[] TitleKeys = { "RZ_Color_Blue", "RZ_Color_Red", "RZ_Color_Green", "RZ_Color_Yellow", "RZ_Color_Black", "RZ_Color_White" };

        public static bool HasDP(Pawn p) => p?.story?.traits?.allTraits?.Any(t => t.def.HasModExtension<DivineProtectionExt>()) == true;

        public static void Drop(Map map, List<Thing> things)
        {
            if (map == null || things.Count == 0) return;
            IntVec3 at = DropCellFinder.TradeDropSpot(map);
            DropPodUtility.DropThingsNear(at, map, things, 110, false, false, true);
        }

        public static Thing Silver(int n) { Thing t = ThingMaker.MakeThing(ThingDefOf.Silver); t.stackCount = n; return t; }

        public static Map HomeOf(Pawn p) => p?.MapHeld ?? Find.AnyPlayerHomeMap;

        /// <summary>The insignia goes into the candidate's own keeping (on the ground beside them only if they can't carry it).</summary>
        public static Thing GiveInsignia(Pawn p)
        {
            Thing ins = ThingMaker.MakeThing(RZ_LugDefOf.RZ_DragonInsignia);
            if (p.inventory?.innerContainer.TryAdd(ins) != true && p.MapHeld != null) GenPlace.TryPlaceThing(ins, p.PositionHeld, p.MapHeld, ThingPlaceMode.Near);
            return ins;
        }

        // ───── Hooks ─────

        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn by) || RZ_LugDefOf.RZ_T_ProtectionSlayer == null) return;
            // Valga: nobody has killed more Divine Protection holders. He finds out what it is, and goes around it.
            if (by.story?.traits?.HasTrait(RZ_LugDefOf.RZ_T_ProtectionSlayer) == true && HasDP(victim)) dinfo.SetAmount(dinfo.Amount * 1.3f);
        }

        /// <summary>Every ten seconds, per humanlike: color titles.</summary>
        public static void Sync(Pawn p)
        {
            if (!On || p.Faction != Faction.OfPlayer || !Friendly) return;
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) return;
            RoyalSelectionWorld w = RoyalSelectionWorld.I;
            if (w == null) return;
            for (int i = 0; i < TitleElements.Length; i++)
            {
                if (g.Practice(TitleElements[i]) < 2500f) continue;
                if (w.titles.TryGetValue(i, out Pawn holder) && holder != null && !holder.Dead && !holder.Destroyed) continue;
                w.titles[i] = p;
                var h = p.health.hediffSet.GetFirstHediffOfDef(RZ_LugDefOf.RZ_ColorTitle) as Hediff_ColorTitle ?? (Hediff_ColorTitle)p.health.AddHediff(RZ_LugDefOf.RZ_ColorTitle);
                if (!h.colors.Contains(i)) h.colors.Add(i);
                Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, 8, false, false);
                Find.LetterStack.ReceiveLetter("RZ_ColorTitleLabel".Translate(TitleKeys[i].Translate()), "RZ_ColorTitleText".Translate(p.Named("PAWN"), TitleKeys[i].Translate(), ManaUtility.Label(TitleElements[i])),
                    LetterDefOf.PositiveEvent, p);
            }
        }

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            RoyalSelectionWorld w = RoyalSelectionWorld.I;
            if (w == null || w.candidate == null || w.done || victim == null) return;
            if (!(dinfo?.Instigator is Pawn by) || by.Faction != Faction.OfPlayer) return;
            // Deeds the Kingdom hears about.
            if (victim.kindDef == WitchCultDefs.Archbishop) w.deeds += 0.15f;
            else if (Witchbeasts.IsBeast(victim) && victim.BodySize >= 4f) w.deeds += 0.08f;
            else if (victim.Faction == WitchCultDefs.Get()) w.deeds += 0.005f;
            w.deeds = Mathf.Min(w.deeds, 0.5f);
        }

        /// <summary>The Kingdom's people: knights in red and black capes, the Royal Guard in white, and its commander.</summary>
        public static void NationFlavor(Pawn p, string role, bool fighter)
        {
            if (!On || !fighter || p?.health == null) return;
            if (role == "elite" || role == "noble")
            {
                p.health.AddHediff(RZ_LugDefOf.RZ_RoyalGuard);
                if (Rand.Chance(0.04f) && !PawnsFinder.AllMapsWorldAndTemporary_Alive.Any(o => o.Name is NameTriple n && n.Last == "Gildark"))
                {
                    p.Name = new NameTriple("Marcos", "Marcos", "Gildark");
                    SideStories.Skill(p, SkillDefOf.Melee, 0, 18);
                    SideStories.Trait(p, RZ_TraitDefOf90.RZ_T_Knightly);
                }
            }
            else if (Rand.Chance(0.3f)) p.health.AddHediff(RZ_LugDefOf.RZ_KnightRank);
        }

        /// <summary>A Replacement Doll is found out: it drops the act.</summary>
        public static bool Expose(Pawn doll, Pawn by)
        {
            if (doll?.health?.hediffSet?.GetFirstHediffOfDef(RZ_LugDefOf.RZ_ReplacementDoll) is not Hediff_ReplacementDoll h || h.exposed) return false;
            h.exposed = true;
            Faction cult = WitchCultDefs.Get() ?? Find.FactionManager.RandomEnemyFaction(false, false, true);
            Lord lord = doll.GetLord();
            lord?.RemovePawn(doll);
            if (cult != null) doll.SetFaction(cult);
            if (doll.Spawned && cult != null) LordMaker.MakeNewLord(cult, new LordJob_AssaultColony(cult, false, false, false, false, false), doll.Map, new[] { doll });
            Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, 15, false, false);
            Find.LetterStack.ReceiveLetter("RZ_DollExposedLabel".Translate(), "RZ_DollExposed".Translate(doll.Named("PAWN"), by != null ? by.LabelShort : "?"), LetterDefOf.ThreatSmall, doll);
            return true;
        }
    }

    // ───────────────────────── The Royal Selection ─────────────────────────

    public class RoyalSelectionWorld : WorldComponent
    {
        public Pawn candidate, knight;
        public Thing insignia;
        public int start = -1, ceremony = -1, nextBacking = -1, nextAttempt = -1;
        public float deeds;
        public bool done, crowned;
        public int nextTribute = -1;
        public Dictionary<int, Pawn> titles = new Dictionary<int, Pawn>();
        private List<int> tk; private List<Pawn> tv;

        // The realm's own selection: the camps the Council recognised, which go on with or without the colony.
        public List<Contender> rivals = new List<Contender>();
        public string backing, monarch;
        public bool announced, over, favored;
        public int nextNews = -1;
        public Contender Backed => backing == null ? null : rivals.FirstOrDefault(r => r.key == backing);
        public CourtState court = new CourtState();

        private static readonly (string key, float standing)[] Camps =
        {
            ("Crusch", 0.52f), ("Anastasia", 0.46f), ("Priscilla", 0.42f), ("Felt", 0.3f), ("Emilia", 0.26f),
        };

        public RoyalSelectionWorld(World world) : base(world) { }
        public static RoyalSelectionWorld I => Find.World?.GetComponent<RoyalSelectionWorld>();

        public bool Active => candidate != null && !done;

        public float Support
        {
            get
            {
                Faction k = Lugunica.Kingdom;
                float gw = k == null ? 0f : Mathf.Clamp01((k.PlayerGoodwill + 100f) / 200f);
                RequestsWorld r = RequestsWorld.I;
                float ren = r == null ? 0f : Mathf.Clamp01(r.renown / 60f);
                float bish = r == null ? 0f : Mathf.Clamp01(r.bishopsSlain / 3f);
                float great = r == null ? 0f : Mathf.Clamp01(r.greatSlain / 2f);
                // Royal blood: the legitimacy every other candidate has to earn.
                float blood = Bloodlines.On && Bloodlines.Royal(candidate) ? 0.15f : 0f;
                return Mathf.Clamp01(0.3f * gw + 0.25f * ren + 0.1f * bish + 0.1f * great + deeds + blood);
            }
        }

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 777) return;
            if ((crowned || favored) && nextTribute > 0 && now >= nextTribute)
            {
                nextTribute = now + 15 * GenDate.TicksPerDay;
                Map m = Find.AnyPlayerHomeMap;
                if (m != null && Lugunica.Friendly)
                {
                    Lugunica.Drop(m, new List<Thing> { Lugunica.Silver(crowned ? 600 : 250) });
                    Messages.Message("RZ_TributeArrives".Translate(), MessageTypeDefOf.PositiveEvent, false);
                }
            }
            if (!over && Lugunica.On && Lugunica.Kingdom != null) Realm(now);
            if (!Active) return;
            if (candidate.Dead || candidate.Destroyed || candidate.Faction != Faction.OfPlayer) { End("RZ_CandidacyEndedDeath"); return; }
            if (insignia != null && insignia.Destroyed) { End("RZ_CandidacyEndedInsignia"); return; }
            Map map = Lugunica.HomeOf(candidate);
            if (now >= nextBacking)
            {
                nextBacking = now + 15 * GenDate.TicksPerDay;
                float s = Support;
                if (s >= 0.4f && map != null)
                {
                    int silver = Mathf.RoundToInt(200 + 900 * s);
                    Lugunica.Drop(map, new List<Thing> { Lugunica.Silver(silver) });
                    Find.LetterStack.ReceiveLetter("RZ_BackingLabel".Translate(), "RZ_Backing".Translate(candidate.Named("PAWN"), silver, s.ToStringPercent()), LetterDefOf.PositiveEvent);
                }
                else Messages.Message("RZ_BackingCold".Translate(candidate.Named("PAWN"), s.ToStringPercent()), MessageTypeDefOf.NeutralEvent, false);
            }
            if (now >= nextAttempt)
            {
                nextAttempt = now + Rand.Range(18, 30) * GenDate.TicksPerDay;
                if (map != null && map.IsPlayerHome && Rand.Chance(0.45f)) Attempt(map);
            }
        }

        // ───── the realm's selection ─────

        private void Realm(int now)
        {
            if (!announced)
            {
                if (now >= 8 * GenDate.TicksPerDay || Active) Announce();
                return;
            }
            if (now >= nextNews) News(now);
            if (ceremony > 0 && now >= ceremony) Decide();
        }

        public void Announce()
        {
            announced = true;
            if (rivals.Count == 0) foreach (var (k, s) in Camps) rivals.Add(new Contender { key = k, standing = s });
            int now = Find.TickManager.TicksGame;
            if (ceremony < 0) ceremony = now + 3 * GenDate.TicksPerYear;
            nextNews = now + 12 * GenDate.TicksPerDay;
            Thrones.Letter("RZ_RS_AnnounceLabel".Translate(), "RZ_RS_Announce".Translate(string.Join("\n", rivals.Select(r => "  - " + r.Name + ": " + ("RZ_Cand_" + r.key + "_Desc").Translate()))), 0);
        }

        private void News(int now)
        {
            nextNews = now + Rand.Range(14, 22) * GenDate.TicksPerDay;
            // A year in, the Divine Dragon Church's Saintess is revealed as a sixth candidate.
            if (Seat("Filore") == null && ceremony > 0 && ceremony - now < 2 * GenDate.TicksPerYear)
            {
                rivals.Add(new Contender { key = "Filore", standing = 0.3f });
                Thrones.Letter("RZ_RS_FiloreLabel".Translate(), "RZ_RS_Filore".Translate(), 0);
                return;
            }
            RequestsWorld r = RequestsWorld.I;
            foreach (Contender c in rivals.Where(x => !x.fallen))
            {
                float drift = Rand.Range(-0.04f, 0.045f);
                // Emilia's camp gains as the Witch Cult loses: someone has been beating it, and everyone knows whose knight it was.
                if (c.key == "Emilia" && r != null) drift += 0.005f * Mathf.Min(4, r.bishopsSlain);
                if (c.key == backing) drift += 0.01f;
                c.standing = Mathf.Clamp(c.standing + drift, 0.05f, 0.95f);
            }
            Contender up = rivals.Where(x => !x.fallen).RandomElementWithFallback();
            if (up != null) Messages.Message(("RZ_RS_News" + Rand.RangeInclusive(1, 4)).Translate(up.Name), MessageTypeDefOf.NeutralEvent, false);
        }

        private Contender Seat(string key) => rivals.FirstOrDefault(r => r.key == key);

        public void Back(Contender c, int silver)
        {
            if (!Thrones.Pay(silver)) return;
            backing = c.key;
            c.funds += silver;
            c.standing = Mathf.Min(0.95f, c.standing + 0.035f * silver / 500f * (1f - c.standing * 0.5f));
            Lugunica.Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, Mathf.Max(1, silver / 300), false, false);
            Messages.Message("RZ_RS_Backed".Translate(c.Name, silver), MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>The Dragon History Stone's day: the Council names a ruler from every camp still standing, the colony's included.</summary>
        private void Decide()
        {
            over = true;
            Map map = Lugunica.HomeOf(candidate);
            Contender best = rivals.Where(x => !x.fallen).OrderByDescending(x => x.standing + Rand.Range(0f, 0.08f)).FirstOrDefault();
            float bestScore = best?.standing ?? 0f;
            if (Active)
            {
                float s = Support;
                if (s >= Mathf.Max(0.45f, bestScore) || s >= 0.8f) { monarch = candidate.LabelShort; Ceremony(map); return; }
                Ceremony(map, false);
            }
            if (best == null) return;
            monarch = best.Name;
            if (best.key == backing)
            {
                Lugunica.Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, 60, false, false);
                int silver = best.funds * 2 + 1500;
                var gifts = new List<Thing> { Thrones.Make(ThingDefOf.Silver, silver) };
                gifts.AddRange(CampGift(best.key));
                Thrones.Gift(gifts.ToArray());
                favored = true;
                nextTribute = Find.TickManager.TicksGame + 15 * GenDate.TicksPerDay;
                Thrones.Letter("RZ_RS_BackedWonLabel".Translate(), "RZ_RS_BackedWon".Translate(best.Name, silver, ("RZ_Cand_" + best.key + "_Gift").Translate()), 0);
                if (best.key == "Felt" && map != null) FeltsPeople(map);
            }
            else Thrones.Letter("RZ_RS_RivalWonLabel".Translate(), "RZ_RS_RivalWon".Translate(best.Name), 0);
        }

        private static IEnumerable<Thing> CampGift(string key)
        {
            Thing D(string n, int c = 1) { ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n); return d == null ? null : Thrones.Make(d, c); }
            switch (key)
            {
                case "Crusch": yield return D("RZ_DragonsBlood"); yield return D("MedicineIndustrial", 12); break;
                case "Anastasia": yield return D("Gold", 80); break;
                case "Priscilla": yield return D("Gold", 70); yield return D("RZ_MagicStone", 15); break;
                case "Emilia": yield return D("RZ_MagicCrystal", 6); yield return D("RZ_Grimoire_Water"); break;
                case "Felt": yield return D("Silver", 500); break;
                case "Filore": yield return D("MedicineIndustrial", 20); yield return D("RZ_DragonsBlood"); break;
            }
        }

        /// <summary>Felt crowned remembers the slums. A couple of them come to work for the people who backed her.</summary>
        private static void FeltsPeople(Map map)
        {
            PawnKindDef k = NationDefs.KindsOf(Nation.Lugunica, "commoner").RandomElementWithFallback() ?? PawnKindDefOf.Villager;
            for (int i = 0; i < 2; i++)
            {
                Pawn p = SideStories.Generate(k, Faction.OfPlayer, Rand.Bool ? Gender.Male : Gender.Female, Rand.Range(16f, 30f));
                if (p == null) continue;
                Thrones.Join(p, map);
            }
        }

        private void Attempt(Map map)
        {
            IncidentDef children = DefDatabase<IncidentDef>.GetNamedSilentFail("RZ_BelovedChildrenRaid");
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
            parms.forced = true;
            Faction cult = WitchCultDefs.Get();
            if (children != null && SideStories.On && Rand.Chance(0.4f)) Find.Storyteller.incidentQueue.Add(children, Find.TickManager.TicksGame + GenDate.TicksPerHour * 6, parms, GenDate.TicksPerDay);
            else
            {
                if (cult != null && cult.HostileTo(Faction.OfPlayer)) parms.faction = cult;
                Find.Storyteller.incidentQueue.Add(IncidentDefOf.RaidEnemy, Find.TickManager.TicksGame + GenDate.TicksPerHour * 6, parms, GenDate.TicksPerDay);
            }
            Find.LetterStack.ReceiveLetter("RZ_AssassinationLabel".Translate(), "RZ_Assassination".Translate(candidate.Named("PAWN")), LetterDefOf.ThreatBig, candidate);
        }

        private void Ceremony(Map map, bool won = true)
        {
            done = true;
            float s = Support;
            Remove(knight, RZ_LugDefOf.RZ_CandidateKnight);
            if (won)
            {
                crowned = true;
                nextTribute = Find.TickManager.TicksGame + 15 * GenDate.TicksPerDay;
                Remove(candidate, RZ_LugDefOf.RZ_DragonMaiden);
                candidate.health.AddHediff(RZ_LugDefOf.RZ_Monarch);
                Lugunica.Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, 200, false, false);
                var gifts = new List<Thing> { Lugunica.Silver(3000) };
                ThingDef blood = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_DragonsBlood");
                if (blood != null) gifts.Add(ThingMaker.MakeThing(blood));
                Lugunica.Drop(map, gifts);
                Find.LetterStack.ReceiveLetter("RZ_CrownedLabel".Translate(), "RZ_Crowned".Translate(candidate.Named("PAWN"), s.ToStringPercent()), LetterDefOf.PositiveEvent, candidate);
            }
            else
            {
                Remove(candidate, RZ_LugDefOf.RZ_DragonMaiden);
                Lugunica.Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, 15, false, false);
                Find.LetterStack.ReceiveLetter("RZ_NotCrownedLabel".Translate(), "RZ_NotCrowned".Translate(candidate.Named("PAWN"), s.ToStringPercent()), LetterDefOf.NeutralEvent, candidate);
            }
        }

        private static void Remove(Pawn p, HediffDef d)
        {
            Hediff h = p?.health?.hediffSet?.GetFirstHediffOfDef(d);
            if (h != null) p.health.RemoveHediff(h);
        }

        public void End(string key)
        {
            done = true;
            Remove(candidate, RZ_LugDefOf.RZ_DragonMaiden);
            Remove(knight, RZ_LugDefOf.RZ_CandidateKnight);
            Find.LetterStack.ReceiveLetter("RZ_CandidacyEndedLabel".Translate(), key.Translate(candidate?.LabelShort ?? "?"), LetterDefOf.NegativeEvent);
        }

        public void Begin(Pawn c, Thing ins)
        {
            candidate = c; insignia = ins; done = false; deeds = 0f;
            int now = Find.TickManager.TicksGame;
            start = now;
            if (ceremony < 0 || ceremony < now) ceremony = now + 3 * GenDate.TicksPerYear;
            backing = null;
            if (!announced) Announce();
            nextBacking = now + 15 * GenDate.TicksPerDay;
            nextAttempt = now + Rand.Range(10, 20) * GenDate.TicksPerDay;
            c.health.AddHediff(RZ_LugDefOf.RZ_DragonMaiden);
        }

        public void SetKnight(Pawn k)
        {
            Remove(knight, RZ_LugDefOf.RZ_CandidateKnight);
            knight = k;
            if (k != null) k.health.AddHediff(RZ_LugDefOf.RZ_CandidateKnight);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref court, "court");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) court ??= new CourtState();
            Scribe_References.Look(ref candidate, "candidate");
            Scribe_References.Look(ref knight, "knight");
            Scribe_References.Look(ref insignia, "insignia");
            Scribe_Values.Look(ref start, "start", -1);
            Scribe_Values.Look(ref ceremony, "ceremony", -1);
            Scribe_Values.Look(ref nextBacking, "nextBacking", -1);
            Scribe_Values.Look(ref nextAttempt, "nextAttempt", -1);
            Scribe_Values.Look(ref nextTribute, "nextTribute", -1);
            Scribe_Values.Look(ref deeds, "deeds");
            Scribe_Values.Look(ref done, "done");
            Scribe_Values.Look(ref crowned, "crowned");
            Scribe_Collections.Look(ref titles, "titles", LookMode.Value, LookMode.Reference, ref tk, ref tv);
            Scribe_Collections.Look(ref rivals, "rivals", LookMode.Deep);
            Scribe_Values.Look(ref backing, "backing");
            Scribe_Values.Look(ref monarch, "monarch");
            Scribe_Values.Look(ref announced, "announced");
            Scribe_Values.Look(ref over, "over");
            Scribe_Values.Look(ref favored, "favored");
            Scribe_Values.Look(ref nextNews, "nextNews", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                titles ??= new Dictionary<int, Pawn>();
                rivals ??= new List<Contender>();
                if (crowned) over = true;   // saves from before the realm had its own selection
            }
        }
    }

    public class Hediff_DragonMaiden : HediffWithComps
    {
        public override string LabelInBrackets
        {
            get
            {
                RoyalSelectionWorld w = RoyalSelectionWorld.I;
                if (w == null || !w.Active || w.candidate != pawn) return null;
                return "RZ_MaidenBrackets".Translate(w.Support.ToStringPercent(), (w.ceremony - Find.TickManager.TicksGame).ToStringTicksToPeriod());
            }
        }
    }

    /// <summary>Near their candidate, a knight fights like one; with them down and enemies about, nothing holds them back.</summary>
    public class Hediff_CandidateKnight : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            Pawn c = RoyalSelectionWorld.I?.candidate;
            if (c == null || !c.Spawned || c.Map != pawn.Map || !c.Position.InHorDistOf(pawn.Position, 14.9f)) return;
            SideStories.Refresh(pawn, RZ_LugDefOf.RZ_KnightsVow, 400);
            if (c.Downed && Meteors.HostilesNear(pawn, 25f) && RZ_PersonaDefOf.RZ_ProtectiveFury != null) SideStories.Refresh(pawn, RZ_PersonaDefOf.RZ_ProtectiveFury, 2500);
        }
    }

    public class Hediff_ColorTitle : HediffWithComps
    {
        public List<int> colors = new List<int>();
        public override string LabelInBrackets => string.Join(", ", colors.Select(c => Lugunica.TitleKeys[Mathf.Clamp(c, 0, 5)].Translate().ToString()));
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref colors, "colors", LookMode.Value);
            colors ??= new List<int>();
        }
    }

    public class IncidentWorker_DragonInsignia : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            Lugunica.On && Lugunica.Friendly && parms.target is Map m && m.mapPawns.FreeColonistsSpawned.Any() && RoyalSelectionWorld.I is RoyalSelectionWorld w && w.candidate == null && !w.over;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            RoyalSelectionWorld w = RoyalSelectionWorld.I;
            var cols = map.mapPawns.FreeColonistsSpawned.Where(p => p.DevelopmentalStage.Adult()).ToList();
            if (cols.Count == 0 || w == null) return false;
            // Every candidate so far has been a woman: the stone calls them dragon maidens.
            // Royal blood first: the stone knows its own.
            Pawn chosen = cols.Where(Bloodlines.Royal).RandomElementWithFallback() ?? cols.Where(p => p.gender == Gender.Female).RandomElementWithFallback() ?? cols.RandomElement();
            var node = new DiaNode("RZ_InsigniaText".Translate(chosen.Named("PAWN"), Lugunica.Kingdom?.Name ?? "Lugunica"));
            node.options.Add(new DiaOption("RZ_InsigniaAccept".Translate(chosen.Named("PAWN")))
            {
                action = () =>
                {
                    Thing ins = Lugunica.GiveInsignia(chosen);
                    w.Begin(chosen, ins);
                    Find.WindowStack.Add(new Dialog_NodeTree(KnightNode(chosen, map), true, false, "RZ_ChooseKnightTitle".Translate()));
                },
                resolveTree = true
            });
            node.options.Add(new DiaOption("RZ_InsigniaDecline".Translate()) { action = () => { w.done = true; w.candidate = chosen; }, resolveTree = true });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_InsigniaTitle".Translate()));
            return true;
        }

        public static DiaNode KnightNode(Pawn candidate, Map map)
        {
            var node = new DiaNode("RZ_ChooseKnight".Translate(candidate.Named("PAWN")));
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.Where(p => p != candidate && p.DevelopmentalStage.Adult()).OrderByDescending(p => p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0).Take(8))
            {
                Pawn k = p;
                node.options.Add(new DiaOption(k.LabelShortCap + " (" + SkillDefOf.Melee.LabelCap + " " + (k.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) + ")")
                {
                    action = () =>
                    {
                        RoyalSelectionWorld.I?.SetKnight(k);
                        Find.LetterStack.ReceiveLetter("RZ_KnightSwornLabel".Translate(), "RZ_KnightSworn".Translate(k.Named("KNIGHT"), candidate.Named("PAWN")), LetterDefOf.PositiveEvent, k);
                    },
                    resolveTree = true
                });
            }
            node.options.Add(new DiaOption("RZ_NoKnightYet".Translate()) { resolveTree = true });
            return node;
        }
    }

    /// <summary>The Dragon History Stone has foretold something about you, and the Council passes it on.</summary>
    public class IncidentWorker_DragonProphecy : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            Lugunica.On && Lugunica.Kingdom is Faction k && k.PlayerGoodwill >= 25 && parms.target is Map m && m.IsPlayerHome;

        protected override bool TryExecuteWorker(IncidentParms parms) => Forewarn((Map)parms.target, "RZ_ProphecyLabel", "RZ_Prophecy");

        public static bool Forewarn(Map map, string label, string text)
        {
            Faction f = Find.FactionManager.AllFactionsVisible.Where(x => x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction && !x.def.hidden).RandomElementWithFallback();
            if (f == null) return false;
            int hours = Rand.Range(20, 40);
            IncidentParms rp = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
            rp.faction = f;
            rp.forced = true;
            Find.Storyteller.incidentQueue.Add(IncidentDefOf.RaidEnemy, Find.TickManager.TicksGame + hours * GenDate.TicksPerHour, rp, GenDate.TicksPerDay);
            Find.LetterStack.ReceiveLetter(label.Translate(), text.Translate(f.Name, hours), LetterDefOf.ThreatSmall);
            return true;
        }
    }

    /// <summary>The Divine Dragon Church's Saintess comes with her sacraments.</summary>
    public class IncidentWorker_Sacrament : IncidentWorker
    {
        private static IEnumerable<Pawn> NeedsIt(Map map) => map.mapPawns.FreeColonistsSpawned.Where(p => p.health.hediffSet.hediffs.Any(h =>
            h is Hediff_Injury i && i.IsPermanent() || h is Hediff_MissingPart || h.def.chronic || h is Hediff_Curse || h is Hediff_NameEaten));

        protected override bool CanFireNowSub(IncidentParms parms) =>
            Lugunica.On && Lugunica.Friendly && parms.target is Map m && NeedsIt(m).Any();

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Lugunica.Kingdom;
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return false;
            PawnKindDef kind = f.def.basicMemberKind ?? PawnKindDefOf.Villager;
            Pawn saint = SideStories.Generate(kind, f, Gender.Female, 15f, false);
            saint.Name = new NameSingle("Filore");
            SideStories.Hair(saint, new Color(0.95f, 0.85f, 0.45f));
            SideStories.Trait(saint, DefDatabase<TraitDef>.GetNamedSilentFail("RZ_P_Saintess"));
            GenSpawn.Spawn(saint, entry, map);
            var party = new List<Pawn> { saint };
            for (int i = 0; i < 2; i++)
            {
                Pawn g = SideStories.Generate(kind, f, Gender.Male, 30f);
                GenSpawn.Spawn(g, CellFinder.RandomClosewalkCellNear(entry, map, 3), map);
                party.Add(g);
            }
            if (!RCellFinder.TryFindRandomSpotJustOutsideColony(saint, out IntVec3 chill)) chill = map.Center;
            LordMaker.MakeNewLord(f, new LordJob_VisitColony(f, chill, GenDate.TicksPerDay / 2), map, party);
            var healed = new List<string>();
            foreach (Pawn p in NeedsIt(map).Take(3).ToList())
            {
                foreach (Hediff_Curse c in p.health.hediffSet.hediffs.OfType<Hediff_Curse>().ToList()) p.health.RemoveHediff(c);
                foreach (Hediff_NameEaten n in p.health.hediffSet.hediffs.OfType<Hediff_NameEaten>().ToList()) p.health.RemoveHediff(n);
                TaggedString what = HealthUtility.FixWorstHealthCondition(p);
                if (!p.health.hediffSet.HasHediff(RZ_LugDefOf.RZ_DragonTouched)) p.health.AddHediff(RZ_LugDefOf.RZ_DragonTouched);
                healed.Add("  - " + p.LabelShortCap + (what.NullOrEmpty() ? "" : ": " + what.Resolve()));
            }
            Find.LetterStack.ReceiveLetter("RZ_SacramentLabel".Translate(), "RZ_Sacrament".Translate(string.Join("\n", healed)), LetterDefOf.PositiveEvent, new LookTargets(party));
            return true;
        }
    }

    /// <summary>A Kingdom envoy visits. One of them is not who they claim to be.</summary>
    public class IncidentWorker_ReplacementDoll : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => Lugunica.On && Lugunica.Friendly && parms.target is Map m && m.IsPlayerHome;

        public static bool Detector(Pawn p)
        {
            if (p.Dead || p.Downed || !p.Spawned) return false;
            if (SideStories.Warded(p)) return true;
            foreach (string dp in new[] { "RZ_DP_WindReading", "RZ_DP_Evaluation", "RZ_DP_FirstSight" })
                if (DivineProtections.HasTrait(p, DefDatabase<TraitDef>.GetNamedSilentFail(dp))) return true;
            if (p.abilities?.GetAbility(RZ_DemiDefOf.RZ_EvilEye_Insight, true) != null) return true;
            string n = p.Name?.ToStringShort;
            return n == "White Sheep" || n == "Black Dog" || n == "Melty";
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Lugunica.Kingdom;
            if (f == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly, false, null)) return false;
            PawnKindDef kind = f.def.basicMemberKind ?? PawnKindDefOf.Villager;
            var party = new List<Pawn>();
            int n = Rand.Range(2, 4);
            for (int i = 0; i < n; i++)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 3), map);
                party.Add(p);
            }
            Pawn doll = party.RandomElement();
            var h = (Hediff_ReplacementDoll)HediffMaker.MakeHediff(RZ_LugDefOf.RZ_ReplacementDoll, doll);
            h.actAt = Find.TickManager.TicksGame + GenDate.TicksPerDay * 3 / 4;
            doll.health.AddHediff(h);
            if (!RCellFinder.TryFindRandomSpotJustOutsideColony(doll, out IntVec3 chill)) chill = map.Center;
            LordMaker.MakeNewLord(f, new LordJob_VisitColony(f, chill, GenDate.TicksPerDay), map, party);
            Find.LetterStack.ReceiveLetter("RZ_EnvoyVisitLabel".Translate(), "RZ_EnvoyVisit".Translate(f.Name), LetterDefOf.NeutralEvent, new LookTargets(party));
            // Someone who sees through faces, or a sharp enough talker, notices right away.
            Pawn seer = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(Detector);
            Pawn talker = map.mapPawns.FreeColonistsSpawned.Where(p => p.skills?.GetSkill(SkillDefOf.Social) is SkillRecord s && !s.TotallyDisabled && s.Level >= 12).FirstOrDefault();
            if (seer != null) Lugunica.Expose(doll, seer);
            else if (talker != null && Rand.Chance(0.5f)) Lugunica.Expose(doll, talker);
            return true;
        }
    }

    public class Hediff_ReplacementDoll : HediffWithComps
    {
        public bool exposed;
        public int actAt = -1;
        public override bool Visible => exposed;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (exposed || !pawn.Spawned || !pawn.IsHashIntervalTick(250, delta) || actAt < 0 || Find.TickManager.TicksGame < actAt) return;
            exposed = true;
            // Nobody noticed. It leaves with what it came for, and Mama now knows where you are.
            Map map = pawn.Map;
            int took = 0;
            foreach (Thing t in map.listerThings.ThingsOfDef(ThingDefOf.Silver).Where(t => t.Spawned).ToList())
            {
                if (took >= 300) break;
                int k = Mathf.Min(t.stackCount, 300 - took);
                took += k;
                if (k >= t.stackCount) t.Destroy(); else t.stackCount -= k;
            }
            IncidentDef children = DefDatabase<IncidentDef>.GetNamedSilentFail("RZ_BelovedChildrenRaid");
            if (children != null && SideStories.On)
            {
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
                parms.forced = true;
                Find.Storyteller.incidentQueue.Add(children, Find.TickManager.TicksGame + Rand.Range(4, 8) * GenDate.TicksPerDay, parms, GenDate.TicksPerDay * 2);
            }
            Find.LetterStack.ReceiveLetter("RZ_DollUnnoticedLabel".Translate(), "RZ_DollUnnoticed".Translate(took), LetterDefOf.NegativeEvent);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref exposed, "exposed");
            Scribe_Values.Look(ref actAt, "actAt", -1);
        }
    }

    /// <summary>A Six Tongues avian carrier lands with a letter. Only someone bearing the Six Tongues' curse mark can open it safely.</summary>
    public class IncidentWorker_SixTonguesBird : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            SideStories.On && parms.target is Map m && m.mapPawns.FreeColonistsSpawned.Any(p => p.health.hediffSet.HasHediff(HediffDef.Named("RZ_CurseMark")));

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            IntVec3 at = DropCellFinder.TradeDropSpot(map);
            Thing letter = ThingMaker.MakeThing(RZ_LugDefOf.RZ_SixTonguesLetter);
            GenPlace.TryPlaceThing(letter, at, map, ThingPlaceMode.Near);
            Find.LetterStack.ReceiveLetter("RZ_BirdLabel".Translate(), "RZ_Bird".Translate(), LetterDefOf.NeutralEvent, letter);
            return true;
        }
    }

    public class CompUseEffect_SixTonguesLetter : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Map map = usedBy.MapHeld;
            if (!usedBy.health.hediffSet.HasHediff(HediffDef.Named("RZ_CurseMark")))
            {
                // The seal answers to a curse mark, and this hand hasn't one.
                BodyPartRecord hand = usedBy.health.hediffSet.GetNotMissingParts().FirstOrDefault(b => b.def == BodyPartDefOf.Hand);
                usedBy.TakeDamage(new DamageInfo(DamageDefOf.Burn, 4f, 0f, -1f, null, hand));
                Messages.Message("RZ_LetterBurned".Translate(usedBy.Named("PAWN")), usedBy, MessageTypeDefOf.NegativeEvent, false);
                return;
            }
            if (map != null && Rand.Bool && IncidentWorker_DragonProphecy.Forewarn(map, "RZ_IntelLabel", "RZ_IntelRaid")) return;
            var pay = new List<Thing> { Lugunica.Silver(Rand.Range(300, 700)) };
            Thing meds = ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial); meds.stackCount = Rand.Range(4, 9); pay.Add(meds);
            if (map != null) Lugunica.Drop(map, pay);
            Find.LetterStack.ReceiveLetter("RZ_IntelLabel".Translate(), "RZ_IntelPay".Translate(usedBy.Named("PAWN")), LetterDefOf.PositiveEvent);
        }
    }

    // ───────────────────────── Valga ─────────────────────────

    /// <summary>A giant's bone, a magic circle and the Sacrament: whoever uses it stands ten metres tall for a while.</summary>
    public class CompUseEffect_AncestralBone : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            bool giant = RZ_DemiDefOf.RZ_Giant != null && usedBy.genes?.HasActiveGene(RZ_DemiDefOf.RZ_Giant) == true;
            Hediff h = usedBy.health.AddHediff(RZ_LugDefOf.RZ_AncestralGiant);
            if (h.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears d) d.ticksToDisappear = giant ? 60000 : 30000;
            h.Severity = giant ? 1f : 0.6f;
            if (usedBy.Spawned)
            {
                if (FxManager.On) FxManager.Add(usedBy.Map, new FxSigil { at = usedBy.DrawPos, col = new Color(0.9f, 0.3f, 0.25f), radius = 3f, life = 2f });
                FxManager.Shake(2.5f);
            }
            Messages.Message("RZ_BoneGrow".Translate(usedBy.Named("PAWN")), usedBy, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    public class Hediff_AncestralGiant : HediffWithComps
    {
        public override void PostRemoved()
        {
            base.PostRemoved();
            if (!pawn.Dead && RZ_LugDefOf.RZ_GiantAche != null) pawn.health.AddHediff(RZ_LugDefOf.RZ_GiantAche);
        }
    }

    public static class GiantRender
    {
        public static float Factor(Pawn p)
        {
            HediffSet s = p?.health?.hediffSet;
            if (s == null || s.hediffs.Count == 0 || RZ_LugDefOf.RZ_AncestralGiant == null) return 1f;
            Hediff h = s.GetFirstHediffOfDef(RZ_LugDefOf.RZ_AncestralGiant);
            return h == null ? 1f : 1.6f + 0.6f * h.Severity;
        }
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.ScaleFor))]
    public static class Patch_GiantScale
    {
        public static void Postfix(PawnDrawParms parms, ref Vector3 __result)
        {
            float f = GiantRender.Factor(parms.pawn);
            if (f != 1f) { __result.x *= f; __result.z *= f; }
        }
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.OffsetFor))]
    public static class Patch_GiantOffset
    {
        public static void Postfix(PawnDrawParms parms, ref Vector3 __result)
        {
            float f = GiantRender.Factor(parms.pawn);
            if (f == 1f) return;
            __result.x *= f;
            __result.z = __result.z * f + (f - 1f) * 0.35f;
        }
    }

    /// <summary>The Night-Banishing stone: for six hours, night over the map is overwritten with day.</summary>
    public class CompUseEffect_NightBanisher : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Map map = usedBy.MapHeld;
            if (map == null || RZ_LugDefOf.RZ_NightBanished == null) return;
            map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(RZ_LugDefOf.RZ_NightBanished, GenDate.TicksPerHour * 6));
            if (FxManager.On && usedBy.Spawned) FxManager.Add(map, new FxBurst { at = usedBy.DrawPos, col = new Color(1f, 0.97f, 0.8f), radius = 4f, sparks = 40 });
        }
    }

    public class GameCondition_NightBanished : GameCondition
    {
        private static readonly SkyColorSet Day = new SkyColorSet(new Color(1f, 1f, 1f), new Color(0.72f, 0.75f, 0.8f), new Color(0.65f, 0.65f, 0.65f), 1f);
        public override float SkyTargetLerpFactor(Map map) => GameConditionUtility.LerpInOutValue(this, 600f, 1f);
        public override SkyTarget? SkyTarget(Map map) => new SkyTarget(1f, Day, 1f, 1f);
    }
}
