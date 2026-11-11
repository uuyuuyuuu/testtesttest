using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Inside the Witch Cult.
    //  - A Gospel finds someone in the colony. Take it and the colony is the cult's: its raids stop, and its Gospel starts
    //    writing instructions. Follow them and devotion rises; ignore them and it falls, and an apostate gets the Fingers.
    //  - The cult is not one thing. Each Sin Archbishop holds a seat and has opinions of the colony; they quarrel, and the
    //    colony is asked to take sides. Pandora, the Witch of Vainglory, sits above all of them.
    //  - A colonist carrying a Witch Factor can take an empty seat and become a Sin Archbishop.
    //  - And a bearer can go further and become a Witch: the factor made truly theirs, at the price Echidna paid (love),
    //    miasma leaking from them, and the whole world afraid.

    [DefOf]
    public static class RZ_GospelDefOf
    {
        public static ThingDef RZ_Gospel;
        public static HediffDef RZ_GospelBearer, RZ_SinArchbishopTitle, RZ_Witch;
        public static ThoughtDef RZ_GaveUpLove;
        static RZ_GospelDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_GospelDefOf));
    }

    public enum InstructionKind { Tithe, Slay, Sacrifice, HuntBlessed, Capture, BearFactor, OfferGate }

    public class Instruction : IExposable
    {
        public InstructionKind kind;
        public string faction;     // FactionDef for Slay / Capture
        public int need = 1, have, deadline, silver;
        public string seat;        // which archbishop wrote it

        public FactionDef FactionDef => faction == null ? null : DefDatabase<FactionDef>.GetNamedSilentFail(faction);
        public string FactionLabel => Find.FactionManager.FirstFactionOfDef(FactionDef)?.Name ?? FactionDef?.label ?? "?";

        public string Text => ("RZ_Gospel_Inst_" + kind).Translate(need, FactionLabel, silver).ToString();

        public void ExposeData()
        {
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref faction, "faction");
            Scribe_Values.Look(ref need, "need", 1);
            Scribe_Values.Look(ref have, "have");
            Scribe_Values.Look(ref deadline, "deadline");
            Scribe_Values.Look(ref silver, "silver");
            Scribe_Values.Look(ref seat, "seat");
        }
    }

    /// <summary>One of the cult's seats: the Archbishop who holds it, and what they think of the colony.</summary>
    public class CultSeat : IExposable
    {
        public string sin;          // SinDef defName
        public string holder;       // a name, or null when empty
        public Pawn colonyHolder;   // set when one of the colony's own holds it
        public float favor;
        public int fillAt = -1;     // an empty seat is filled again around then

        public SinDef Sin => DefDatabase<SinDef>.GetNamedSilentFail(sin);
        public bool Vacant => holder.NullOrEmpty() && colonyHolder == null;
        public string HolderLabel => colonyHolder != null ? colonyHolder.LabelShortCap.ToString() : holder.NullOrEmpty() ? "RZ_Gospel_Vacant".Translate().ToString() : holder;

        public void ExposeData()
        {
            Scribe_Values.Look(ref sin, "sin");
            Scribe_Values.Look(ref holder, "holder");
            Scribe_References.Look(ref colonyHolder, "colonyHolder");
            Scribe_Values.Look(ref favor, "favor");
            Scribe_Values.Look(ref fillAt, "fillAt", -1);
        }
    }

    public class CultWorld : WorldComponent
    {
        public bool member, apostate, offered;
        public float devotion;
        public string patron;
        public List<CultSeat> seats = new List<CultSeat>();
        public Instruction current;
        public int nextInstruction = -1, nextOffer = -1, nextPolitics = -1, nextFollowers = -1, kept, failed;

        public CultWorld(World world) : base(world) { }
        public static CultWorld I => Find.World?.GetComponent<CultWorld>();
        public static bool On => RZMod.Settings.cultMembership && RZMod.Settings.witchCult;
        public static Faction Cult => WitchCultDefs.Get();

        /// <summary>Whether the cult leaves this colony alone: a member in good standing, or a colony with a Witch in it.</summary>
        public static bool Protected => I is CultWorld w && On && (w.member && !w.apostate || Witches.ColonyHasWitch());

        public CultSeat Seat(string sin) => seats.FirstOrDefault(s => s.sin == sin);
        public CultSeat Patron => patron == null ? null : Seat(patron);

        private static readonly (string sin, string holder)[] Founders =
        {
            ("RZ_Greed", "Regulus Corneas"), ("RZ_Gluttony", "Lye, Roy and Ley Batenkaitos"), ("RZ_Lust", "Capella Emerada Lugunica"),
            ("RZ_Wrath", "Sirius Romanée-Conti"), ("RZ_Sloth", "Petelgeuse Romanée-Conti"), ("RZ_Pride", null),
        };

        public void EnsureSeats()
        {
            foreach (var (sin, holder) in Founders)
                if (Seat(sin) == null && DefDatabase<SinDef>.GetNamedSilentFail(sin) != null)
                    seats.Add(new CultSeat { sin = sin, holder = holder, favor = Rand.Range(-10f, 10f) });
        }

        public override void FinalizeInit(bool fromLoad)
        {
            base.FinalizeInit(fromLoad);
            EnsureSeats();
            ApplyStanding();
        }

        /// <summary>The cult is everyone's enemy, except a colony it counts as its own.</summary>
        public void ApplyStanding()
        {
            if (WitchCultDefs.Faction == null) return;
            WitchCultDefs.Faction.permanentEnemy = !(On && (member && !apostate || Witches.ColonyHasWitch()));
        }

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 444 || !On || Cult == null) return;
            try { Tick(now); }
            catch (Exception e) { Log.ErrorOnce("[Re:Zero] Witch Cult membership: " + e, 0x52CB1); }
        }

        private void Tick(int now)
        {
            ApplyStanding();
            if (Protected && Cult.PlayerGoodwill < 20) Cult.TryAffectGoodwillWith(Faction.OfPlayer, 20 - Cult.PlayerGoodwill, false, false);
            if (!member)
            {
                if (nextOffer < 0) nextOffer = now + Rand.Range(40, 90) * Thrones.Day;
                // A Witch Factor in the colony draws a Gospel much sooner.
                bool bearer = PawnsFinder.AllMaps_FreeColonistsSpawned.Any(p => WitchFactorUtility.FactorsOf(p).Any());
                if (now >= nextOffer || bearer && now >= nextOffer - 30 * Thrones.Day)
                {
                    nextOffer = now + Rand.Range(90, 160) * Thrones.Day;
                    Offer();
                }
                return;
            }
            if (apostate) return;
            foreach (CultSeat s in seats.Where(s => s.Vacant && s.fillAt > 0 && now >= s.fillAt && s.sin != "RZ_Pride").ToList())
            {
                s.holder = NewArchbishopName();
                s.fillAt = -1;
                s.favor = 0f;
                Messages.Message("RZ_Gospel_SeatFilled".Translate(s.holder, s.Sin?.label ?? s.sin), MessageTypeDefOf.NeutralEvent, false);
            }
            if (current == null && now >= nextInstruction) Instruct(now);
            if (current != null)
            {
                Check(current);
                if (current.have >= current.need) Complete();
                else if (now >= current.deadline) Fail();
            }
            if (now >= nextPolitics) { nextPolitics = now + Rand.Range(22, 34) * Thrones.Day; Politics(); }
            // An Archbishop of the colony's own keeps a following.
            if (seats.Any(s => s.colonyHolder != null && !s.colonyHolder.Dead) && now >= nextFollowers)
            {
                nextFollowers = now + 20 * Thrones.Day;
                Followers(seats.First(s => s.colonyHolder != null && !s.colonyHolder.Dead).colonyHolder, 1);
            }
        }

        private static string NewArchbishopName() => new[] { "Kenneth", "Elmira", "Dorvin", "Saphiria", "Gessel", "Narva", "Ulrich", "Moira" }.RandomElement()
            + " " + new[] { "Romanée", "Corvel", "Ashgrave", "Venterre", "Malvoise" }.RandomElement();

        // ───── joining and leaving ─────

        public void Offer()
        {
            if (member || !On) return;
            Pawn chosen = PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => p.DevelopmentalStage.Adult())
                .OrderByDescending(p => WitchFactorUtility.FactorsOf(p).Count()).ThenBy(_ => Rand.Value).FirstOrDefault();
            if (chosen == null) return;
            offered = true;
            var node = new DiaNode("RZ_Gospel_OfferText".Translate(chosen.Named("PAWN")));
            node.options.Add(new DiaOption("RZ_Gospel_Accept".Translate()) { action = () => Join(chosen), resolveTree = true });
            node.options.Add(new DiaOption("RZ_Gospel_Burn".Translate())
            {
                action = () =>
                {
                    NationDefs.Get(Nation.Lugunica)?.TryAffectGoodwillWith(Faction.OfPlayer, 3, false, false);
                    NationDefs.Get(Nation.Gusteko)?.TryAffectGoodwillWith(Faction.OfPlayer, 5, false, false);
                    Messages.Message("RZ_Gospel_Burned".Translate(chosen.Named("PAWN")), chosen, MessageTypeDefOf.NeutralEvent, false);
                },
                resolveTree = true
            });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_Gospel_OfferTitle".Translate()));
        }

        public void Join(Pawn bearer)
        {
            member = true; apostate = false;
            devotion = 30f;
            EnsureSeats();
            patron = seats.Where(s => !s.Vacant).RandomElementWithFallback()?.sin;
            nextInstruction = Find.TickManager.TicksGame + 3 * Thrones.Day;
            nextPolitics = Find.TickManager.TicksGame + 20 * Thrones.Day;
            ApplyStanding();
            Faction cult = Cult;
            if (cult != null && cult.PlayerGoodwill < 30) cult.TryAffectGoodwillWith(Faction.OfPlayer, 30 - cult.PlayerGoodwill, false, false);
            Thing g = ThingMaker.MakeThing(RZ_GospelDefOf.RZ_Gospel);
            if (bearer?.inventory?.innerContainer.TryAdd(g) != true && bearer?.MapHeld != null) GenPlace.TryPlaceThing(g, bearer.PositionHeld, bearer.MapHeld, ThingPlaceMode.Near);
            Find.LetterStack.ReceiveLetter("RZ_Gospel_JoinedLabel".Translate(), "RZ_Gospel_Joined".Translate(bearer.Named("PAWN"), Patron?.HolderLabel ?? "?"), LetterDefOf.NeutralEvent, bearer);
        }

        public void Leave(bool castOut)
        {
            apostate = true;
            current = null;
            ApplyStanding();
            Cult?.TryAffectGoodwillWith(Faction.OfPlayer, -200, false, false);
            Find.LetterStack.ReceiveLetter("RZ_Gospel_ApostateLabel".Translate(), (castOut ? "RZ_Gospel_CastOut" : "RZ_Gospel_Left").Translate(), LetterDefOf.ThreatBig);
            // The Fingers come for an apostate.
            Map m = Thrones.Home;
            IncidentDef raid = DefDatabase<IncidentDef>.GetNamedSilentFail("RZ_WitchCultRaid");
            if (m != null && raid != null)
            {
                IncidentParms p = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, m);
                p.forced = true;
                Find.Storyteller.incidentQueue.Add(raid, Find.TickManager.TicksGame + 2 * Thrones.Day, p, Thrones.Day);
            }
        }

        // ───── the Gospel's instructions ─────

        private static readonly Dictionary<string, InstructionKind[]> Tastes = new Dictionary<string, InstructionKind[]>
        {
            { "RZ_Greed", new[] { InstructionKind.Tithe, InstructionKind.Tithe, InstructionKind.Capture } },
            { "RZ_Gluttony", new[] { InstructionKind.HuntBlessed, InstructionKind.Slay, InstructionKind.OfferGate } },
            { "RZ_Lust", new[] { InstructionKind.Sacrifice, InstructionKind.Capture, InstructionKind.OfferGate } },
            { "RZ_Wrath", new[] { InstructionKind.Slay, InstructionKind.Slay, InstructionKind.Sacrifice } },
            { "RZ_Sloth", new[] { InstructionKind.Slay, InstructionKind.Capture, InstructionKind.BearFactor } },
            { "RZ_Pride", new[] { InstructionKind.HuntBlessed, InstructionKind.BearFactor, InstructionKind.Slay } },
        };

        private void Instruct(int now)
        {
            CultSeat by = Patron != null && !Patron.Vacant ? Patron : seats.Where(s => !s.Vacant).RandomElementWithFallback();
            InstructionKind kind = by != null && Tastes.TryGetValue(by.sin, out var ks) ? ks.RandomElement() : InstructionKind.Tithe;
            var inst = new Instruction { kind = kind, seat = by?.sin, deadline = now + 20 * Thrones.Day };
            // Only ever someone the colony is actually fighting: nobody can be told to kill a nation it's at peace with.
            FactionDef enemy = Find.FactionManager.AllFactionsVisible.Where(f => f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction && f != Cult && !f.def.hidden)
                .OrderByDescending(f => NationDefs.Of(f) != Nation.None).ThenBy(_ => Rand.Value).Select(f => f.def).FirstOrDefault();
            switch (kind)
            {
                case InstructionKind.Tithe: inst.silver = Rand.Range(3, 9) * 100; break;
                case InstructionKind.Slay: inst.need = Rand.RangeInclusive(3, 7); inst.faction = enemy?.defName; if (enemy == null) { inst.kind = InstructionKind.Tithe; inst.silver = Rand.Range(3, 9) * 100; } break;
                case InstructionKind.Capture: inst.faction = enemy?.defName; if (enemy == null) { inst.kind = InstructionKind.Tithe; inst.silver = Rand.Range(3, 9) * 100; } break;
            }
            current = inst;
            nextInstruction = now + 5 * Thrones.Day;
            Thrones.Letter("RZ_Gospel_NewInstLabel".Translate(), "RZ_Gospel_NewInst".Translate(by?.HolderLabel ?? "?", inst.Text), 4);
        }

        private void Check(Instruction i)
        {
            switch (i.kind)
            {
                case InstructionKind.BearFactor:
                    if (PawnsFinder.AllMaps_FreeColonistsSpawned.Any(p => WitchFactorUtility.FactorsOf(p).Any())) i.have = i.need;
                    break;
                case InstructionKind.Capture:
                    if (Find.Maps.Where(m => m.IsPlayerHome).SelectMany(m => m.mapPawns.PrisonersOfColonySpawned).Any(p => p.Faction?.def == i.FactionDef)) i.have = i.need;
                    break;
            }
        }

        public bool OfferGate()
        {
            if (current?.kind != InstructionKind.OfferGate || RZ_OrganDefOf.RZ_GateOrgan == null || !Thrones.Pay(1, RZ_OrganDefOf.RZ_GateOrgan)) return false;
            current.have = current.need;
            Complete();
            return true;
        }

        public bool PayTithe()
        {
            if (current?.kind != InstructionKind.Tithe || !Thrones.Pay(current.silver)) return false;
            current.have = current.need;
            Complete();
            return true;
        }

        private void Complete()
        {
            Instruction i = current;
            current = null;
            kept++;
            devotion = Mathf.Min(100f, devotion + 15f);
            if (i.seat != null && Seat(i.seat) is CultSeat s) s.favor = Mathf.Min(100f, s.favor + 12f);
            Thing reward = Rand.Bool ? ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamedSilentFail("RZ_ConversationMirror") ?? ThingDefOf.Silver)
                : Thrones.Make(DefDatabase<ThingDef>.GetNamedSilentFail("RZ_MagicStone") ?? ThingDefOf.Silver, 15);
            Thrones.Gift(reward);
            Messages.Message("RZ_Gospel_Kept".Translate(devotion.ToString("0")), MessageTypeDefOf.PositiveEvent, false);
            // Every deed for the cult is a chance someone hears of it.
            if (Rand.Chance(0.15f)) Exposed();
        }

        private void Fail()
        {
            Instruction i = current;
            current = null;
            failed++;
            devotion -= 20f;
            if (i.seat != null && Seat(i.seat) is CultSeat s) s.favor -= 15f;
            if (devotion < 0f) { Leave(true); return; }
            Messages.Message("RZ_Gospel_Failed".Translate(devotion.ToString("0")), MessageTypeDefOf.NegativeEvent, false);
        }

        private static void Exposed()
        {
            NationDefs.Get(Nation.Lugunica)?.TryAffectGoodwillWith(Faction.OfPlayer, -15, false, false);
            NationDefs.Get(Nation.Gusteko)?.TryAffectGoodwillWith(Faction.OfPlayer, -20, false, false);
            NationDefs.Get(Nation.Kararagi)?.TryAffectGoodwillWith(Faction.OfPlayer, -5, false, false);
            Find.LetterStack.ReceiveLetter("RZ_Gospel_ExposedLabel".Translate(), "RZ_Gospel_Exposed".Translate(), LetterDefOf.NegativeEvent);
        }

        /// <summary>Kills that count toward the current instruction, and Archbishops slain (by anyone of the colony).</summary>
        public void Notify_Killed(Pawn victim, DamageInfo? dinfo)
        {
            if (!(dinfo?.Instigator is Pawn k) || k.Faction != Faction.OfPlayer) return;
            // Kill an Archbishop and their seat is empty, whether or not the colony belongs to the cult.
            if (WitchCultDefs.Archbishop != null && victim.kindDef == WitchCultDefs.Archbishop && WitchFactorUtility.FactorsOf(victim).FirstOrDefault()?.Sin is SinDef sin)
            {
                CultSeat s = Seat(sin.defName);
                if (s != null && s.colonyHolder == null)
                {
                    s.holder = null;
                    s.fillAt = Find.TickManager.TicksGame + Rand.Range(40, 80) * Thrones.Day;
                    if (member && !apostate)
                    {
                        // A member killing an Archbishop: their rivals are pleased, everyone else is not.
                        foreach (CultSeat o in seats.Where(o => o != s && !o.Vacant)) o.favor += o.favor < 0 ? 8f : -8f;
                        devotion -= 10f;
                    }
                }
            }
            if (!member || apostate || current == null) return;
            switch (current.kind)
            {
                case InstructionKind.Slay:
                    if (victim.Faction?.def == current.FactionDef && victim.RaceProps.Humanlike) current.have++;
                    break;
                case InstructionKind.Sacrifice:
                    if (victim.IsPrisonerOfColony || victim.guest?.IsPrisoner == true) current.have++;
                    break;
                case InstructionKind.HuntBlessed:
                    if (Lugunica.HasDP(victim)) current.have++;
                    break;
            }
        }

        // ───── the cult's politics ─────

        private void Politics()
        {
            var held = seats.Where(s => !s.Vacant && s.colonyHolder == null).ToList();
            float roll = Rand.Value;
            // An empty seat, and someone in the colony who could fill it.
            CultSeat empty = seats.FirstOrDefault(s => s.Vacant && Claimant(s) != null);
            if (empty != null && roll < 0.35f)
            {
                Pawn c = Claimant(empty);
                Thrones.Letter("RZ_Gospel_SeatOpenLabel".Translate(), "RZ_Gospel_SeatOpen".Translate(empty.Sin?.label ?? empty.sin, c.Named("PAWN")), 4, c);
                return;
            }
            if (held.Count >= 2 && roll < 0.8f)
            {
                CultSeat a = held.RandomElement(), b = held.Where(x => x != a).RandomElement();
                var node = new DiaNode("RZ_Gospel_Quarrel".Translate(a.HolderLabel, a.Sin?.label ?? a.sin, b.HolderLabel, b.Sin?.label ?? b.sin));
                void Side(CultSeat win, CultSeat lose)
                {
                    win.favor = Mathf.Min(100f, win.favor + 20f);
                    lose.favor -= 20f;
                    if (lose.favor < -40f) SendTrial(lose);
                }
                node.options.Add(new DiaOption("RZ_Gospel_Side".Translate(a.HolderLabel)) { action = () => Side(a, b), resolveTree = true });
                node.options.Add(new DiaOption("RZ_Gospel_Side".Translate(b.HolderLabel)) { action = () => Side(b, a), resolveTree = true });
                node.options.Add(new DiaOption("RZ_Gospel_Neither".Translate()) { action = () => { a.favor -= 6f; b.favor -= 6f; devotion -= 3f; }, resolveTree = true });
                Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_Gospel_QuarrelTitle".Translate()));
                return;
            }
            // Pandora, who answers to nobody.
            var pn = new DiaNode("RZ_Gospel_Pandora".Translate());
            pn.options.Add(new DiaOption("RZ_Gospel_PandoraYes".Translate())
            {
                action = () => { devotion = Mathf.Min(100f, devotion + 20f); foreach (CultSeat s in seats) s.favor += 5f; Exposed(); },
                resolveTree = true
            });
            pn.options.Add(new DiaOption("RZ_Gospel_PandoraNo".Translate()) { action = () => devotion -= 8f, resolveTree = true });
            Find.WindowStack.Add(new Dialog_NodeTree(pn, true, false, "RZ_Gospel_PandoraTitle".Translate()));
        }

        /// <summary>A slighted Archbishop sends their people to remind the colony who it serves.</summary>
        private void SendTrial(CultSeat by)
        {
            Map m = Thrones.Home;
            if (m == null) return;
            Faction hostile = Thrones.HostileFor(null);
            if (hostile == null) return;
            List<Pawn> came = Thrones.Band(m, null, hostile, 0.6f);
            if (came != null) Thrones.Letter("RZ_Gospel_TrialLabel".Translate(), "RZ_Gospel_Trial".Translate(by.HolderLabel), 4, new LookTargets(came));
        }

        public void Followers(Pawn archbishop, int n)
        {
            Map m = archbishop.MapHeld ?? Thrones.Home;
            if (m == null || WitchCultDefs.Cultist == null) return;
            for (int i = 0; i < n; i++)
            {
                Pawn f = SideStories.Generate(WitchCultDefs.Cultist, Faction.OfPlayer, Rand.Bool ? Gender.Male : Gender.Female, Rand.Range(18f, 45f));
                if (f == null) continue;
                if (RZ_CultDefOf.RZ_CultFervour != null) f.health.AddHediff(RZ_CultDefOf.RZ_CultFervour);
                Thrones.Join(f, m);
            }
            Messages.Message("RZ_Gospel_Followers".Translate(archbishop.Named("PAWN")), archbishop, MessageTypeDefOf.PositiveEvent, false);
        }

        // ───── seats of the colony's own ─────

        public static Pawn Claimant(CultSeat s) =>
            PawnsFinder.AllMaps_FreeColonistsSpawned.FirstOrDefault(p => WitchFactorUtility.FactorsOf(p).Any(f => f.Sin?.defName == s.sin));

        public bool CanClaim(CultSeat s, out string why)
        {
            why = null;
            if (!member || apostate) why = "RZ_Gospel_NotMember";
            else if (!s.Vacant) why = "RZ_Gospel_SeatTaken";
            else if (Claimant(s) == null) why = "RZ_Gospel_NoBearer";
            else if (devotion < 50f) why = "RZ_Gospel_NotDevoted";
            return why == null;
        }

        public void Claim(CultSeat s)
        {
            Pawn p = Claimant(s);
            if (p == null) return;
            s.colonyHolder = p;
            s.holder = null;
            s.favor = 50f;
            var h = (Hediff_SinArchbishop)HediffMaker.MakeHediff(RZ_GospelDefOf.RZ_SinArchbishopTitle, p);
            h.sin = s.sin;
            p.health.AddHediff(h);
            nextFollowers = Find.TickManager.TicksGame + 10 * Thrones.Day;
            NationDefs.Get(Nation.Lugunica)?.TryAffectGoodwillWith(Faction.OfPlayer, -40, false, false);
            NationDefs.Get(Nation.Gusteko)?.TryAffectGoodwillWith(Faction.OfPlayer, -40, false, false);
            Find.LetterStack.ReceiveLetter("RZ_Gospel_ClaimedLabel".Translate(), "RZ_Gospel_Claimed".Translate(p.Named("PAWN"), s.Sin?.label ?? s.sin), LetterDefOf.PositiveEvent, p);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref member, "member");
            Scribe_Values.Look(ref apostate, "apostate");
            Scribe_Values.Look(ref offered, "offered");
            Scribe_Values.Look(ref devotion, "devotion");
            Scribe_Values.Look(ref patron, "patron");
            Scribe_Collections.Look(ref seats, "seats", LookMode.Deep);
            Scribe_Deep.Look(ref current, "current");
            Scribe_Values.Look(ref nextInstruction, "nextInstruction", -1);
            Scribe_Values.Look(ref nextOffer, "nextOffer", -1);
            Scribe_Values.Look(ref nextPolitics, "nextPolitics", -1);
            Scribe_Values.Look(ref nextFollowers, "nextFollowers", -1);
            Scribe_Values.Look(ref kept, "kept");
            Scribe_Values.Look(ref failed, "failed");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) seats ??= new List<CultSeat>();
        }
    }

    public class Hediff_SinArchbishop : HediffWithComps
    {
        public string sin;
        public override string LabelInBrackets => DefDatabase<SinDef>.GetNamedSilentFail(sin ?? "")?.label;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sin, "sin");
        }
    }

    /// <summary>Whoever carries the colony's Gospel can open it.</summary>
    public class Hediff_GospelBearer : HediffWithComps
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos() ?? Enumerable.Empty<Gizmo>()) yield return g;
            if (!pawn.IsColonistPlayerControlled) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_Gospel_Open".Translate(),
                defaultDesc = "RZ_Gospel_OpenDesc".Translate(),
                icon = RZ_GospelDefOf.RZ_Gospel.uiIcon,
                action = () => Find.WindowStack.Add(new Dialog_Gospel()),
            };
        }
    }

    // ───────────────────────── Witches ─────────────────────────

    public static class Witches
    {
        public static bool Is(Pawn p) => RZ_GospelDefOf.RZ_Witch != null && p?.health?.hediffSet?.HasHediff(RZ_GospelDefOf.RZ_Witch) == true;

        private static int cacheAt = -9999;
        private static bool cache;

        public static bool ColonyHasWitch()
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - cacheAt > 600 || now < cacheAt)
            {
                cacheAt = now;
                cache = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Any(Is);
            }
            return cache;
        }

        public static bool CanAscend(Pawn p, out string why)
        {
            why = null;
            if (Is(p)) why = "RZ_Witch_Already";
            else if (!WitchFactorUtility.FactorsOf(p).Any(f => f.Ext?.returnByDeath != true)) why = "RZ_Witch_NoFactor";
            return why == null;
        }

        /// <summary>
        /// The factor made one's own, as Echidna made Greed hers: in exchange for love. Every romance they had ends and
        /// they never feel it again; the Authority stops fighting them; miasma seeps out of them; and the world, which has
        /// feared Witches for four hundred years, knows.
        /// </summary>
        public static void Ascend(Pawn p)
        {
            Gene_WitchFactor g = WitchFactorUtility.FactorsOf(p).FirstOrDefault(f => f.Ext?.returnByDeath != true);
            if (g == null) return;
            g.compatible = true;
            if (p.relations != null)
                foreach (DirectPawnRelation r in p.relations.DirectRelations.Where(r => r.def == PawnRelationDefOf.Lover || r.def == PawnRelationDefOf.Fiance || r.def == PawnRelationDefOf.Spouse).ToList())
                    p.relations.RemoveDirectRelation(r);
            var h = (Hediff_Witch)HediffMaker.MakeHediff(RZ_GospelDefOf.RZ_Witch, p);
            h.sin = g.Sin?.defName;
            p.health.AddHediff(h);
            if (RZ_GospelDefOf.RZ_GaveUpLove != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GospelDefOf.RZ_GaveUpLove);
            foreach (Nation n in new[] { Nation.Lugunica, Nation.Gusteko, Nation.Kararagi })
                NationDefs.Get(n)?.TryAffectGoodwillWith(Faction.OfPlayer, -30, false, false);
            cacheAt = -9999;
            CultWorld.I?.ApplyStanding();
            if (CultWorld.I is CultWorld w && w.member) w.devotion = 100f;
            if (p.Spawned && FxManager.On) FxManager.Add(p.Map, new FxBurst { at = p.DrawPos, col = g.Sin?.color ?? new Color(0.4f, 0.2f, 0.5f), radius = 3f, smoke = new Color(0.05f, 0f, 0.08f, 0.85f) });
            Find.LetterStack.ReceiveLetter("RZ_Witch_AscendedLabel".Translate(), "RZ_Witch_Ascended".Translate(p.Named("PAWN"), h.Title), LetterDefOf.ThreatBig, p);
        }
    }

    /// <summary>A Witch: the factor wholly theirs, miasma leaking out, and a title the world fears.</summary>
    public class Hediff_Witch : HediffWithComps
    {
        public string sin;
        public bool suppress;

        public SinDef Sin => DefDatabase<SinDef>.GetNamedSilentFail(sin ?? "");
        public string Title => (pawn.gender == Gender.Male ? "RZ_Witch_TitleMale" : "RZ_Witch_TitleFemale").Translate(Sin?.label ?? "?").ToString();
        public override string LabelInBrackets => Title;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (suppress || !pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            // Miasma, as every Witch has: madness for anyone who isn't hardened to it, nearby.
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 5.9f, true).OfType<Pawn>())
                if (o != pawn && o.RaceProps.Humanlike) MiasmaUtility.Expose(o, 0.012f);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos() ?? Enumerable.Empty<Gizmo>()) yield return g;
            if (!pawn.IsColonistPlayerControlled) yield break;
            yield return new Command_Toggle
            {
                defaultLabel = "RZ_Witch_Suppress".Translate(),
                defaultDesc = "RZ_Witch_SuppressDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Spells/Miasma", false) ?? BaseContent.BadTex,
                isActive = () => suppress,
                toggleAction = () => suppress = !suppress,
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sin, "sin");
            Scribe_Values.Look(ref suppress, "suppress");
        }
    }

    public static class GospelSync
    {
        /// <summary>Whoever carries the Gospel gets the means to read it.</summary>
        public static void Sync(Pawn p)
        {
            if (RZ_GospelDefOf.RZ_GospelBearer == null || p?.health == null) return;
            bool carries = p.IsColonist && p.inventory?.innerContainer.Any(t => t.def == RZ_GospelDefOf.RZ_Gospel) == true;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_GospelDefOf.RZ_GospelBearer);
            if (carries && h == null) p.health.AddHediff(RZ_GospelDefOf.RZ_GospelBearer);
            else if (!carries && h != null) p.health.RemoveHediff(h);
        }
    }
}
