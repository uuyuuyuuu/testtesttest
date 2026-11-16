using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Court affairs: more ways for the colony to take part in the Royal Selection than paying a camp.
    //  - A banquet: the capital's nobles at the colony's table. Goodwill, and a little standing.
    //  - A public debate: send your best speaker to argue your camp's case in the capital.
    //  - A knights' tourney: send a fighter to cross swords with a rival camp's knight. Lose, and they come home hurt.
    //  - A scandal: dig into a rival camp. Find something, and they fall; get caught, and the Kingdom won't forget.
    //  - An alliance: with a candidate of your own, convince a weaker camp to withdraw and stand behind yours.
    // Each has its own cooldown. What it helps is your own candidate if you have one, else the camp you back.

    public class CourtState : IExposable
    {
        public int nextBanquet = -1, nextDebate = -1, nextTourney = -1, nextScandal = -1;
        public void ExposeData()
        {
            Scribe_Values.Look(ref nextBanquet, "nextBanquet", -1);
            Scribe_Values.Look(ref nextDebate, "nextDebate", -1);
            Scribe_Values.Look(ref nextTourney, "nextTourney", -1);
            Scribe_Values.Look(ref nextScandal, "nextScandal", -1);
        }
    }

    public static class RoyalCourt
    {
        public const int BanquetCost = 600, ScandalCost = 400, AllianceCost = 1500;

        private static int Now => Find.TickManager.TicksGame;

        public static bool Open(RoyalSelectionWorld w) => w != null && w.announced && !w.over && (w.Active || w.backing != null);

        /// <summary>Raise whichever side the colony is on.</summary>
        private static void Raise(RoyalSelectionWorld w, float amount)
        {
            if (w.Active) w.deeds = Mathf.Clamp(w.deeds + amount, -0.2f, 0.5f);
            else if (w.Backed is Contender c) c.standing = Mathf.Clamp(c.standing + amount, 0.05f, 0.95f);
        }

        private static string Side(RoyalSelectionWorld w) => w.Active ? w.candidate.LabelShort : w.Backed?.Name ?? "?";

        private static IEnumerable<Pawn> Colonists => PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => p.DevelopmentalStage.Adult() && !p.Downed);

        public static List<FloatMenuOption> Options(RoyalSelectionWorld w)
        {
            CourtState s = w.court ??= new CourtState();
            var o = new List<FloatMenuOption>();
            string Wait(int at) => at > Now ? " (" + (at - Now).ToStringTicksToPeriod() + ")" : null;

            string wb = Wait(s.nextBanquet);
            o.Add(new FloatMenuOption("RZ_Court_Banquet".Translate(BanquetCost) + wb, wb != null || Thrones.Have() < BanquetCost ? null : (System.Action)(() => Banquet(w, s))));
            string wd = Wait(s.nextDebate);
            o.Add(new FloatMenuOption("RZ_Court_Debate".Translate() + wd, wd != null ? null : (System.Action)(() => Pick(p => Debate(w, s, p), SkillDefOf.Social))));
            string wt = Wait(s.nextTourney);
            o.Add(new FloatMenuOption("RZ_Court_Tourney".Translate() + wt, wt != null ? null : (System.Action)(() => Pick(p => Tourney(w, s, p), SkillDefOf.Melee))));
            string ws = Wait(s.nextScandal);
            o.Add(new FloatMenuOption("RZ_Court_Scandal".Translate(ScandalCost) + ws, ws != null || Thrones.Have() < ScandalCost ? null : (System.Action)(() => Rivals(w, c => Pick(p => Scandal(w, s, p, c), SkillDefOf.Intellectual)))));
            if (w.Active)
                o.Add(new FloatMenuOption("RZ_Court_Alliance".Translate(AllianceCost), Thrones.Have() < AllianceCost ? null : (System.Action)(() => Rivals(w, c => Alliance(w, c), true))));
            return o;
        }

        private static void Pick(System.Action<Pawn> act, SkillDef skill)
        {
            var opts = Colonists.OrderByDescending(p => p.skills?.GetSkill(skill)?.Level ?? 0)
                .Select(p => new FloatMenuOption(p.LabelShortCap + " (" + skill.LabelCap + " " + (p.skills?.GetSkill(skill)?.Level ?? 0) + ")", () => act(p))).ToList();
            if (opts.Count == 0) opts.Add(new FloatMenuOption("RZ_Reg_NoOne".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private static void Rivals(RoyalSelectionWorld w, System.Action<Contender> act, bool weakerOnly = false)
        {
            var opts = w.rivals.Where(c => !c.fallen && c.key != w.backing).Select(c =>
            {
                bool ok = !weakerOnly || c.standing < w.Support;
                return new FloatMenuOption(c.Name + " (" + c.standing.ToStringPercent() + ")" + (ok ? "" : ": " + "RZ_Court_TooStrong".Translate()), ok ? () => act(c) : (System.Action)null);
            }).ToList();
            if (opts.Count == 0) opts.Add(new FloatMenuOption("RZ_Reg_NoOne".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private static void Banquet(RoyalSelectionWorld w, CourtState s)
        {
            if (!Thrones.Pay(BanquetCost)) return;
            s.nextBanquet = Now + 15 * GenDate.TicksPerDay;
            Lugunica.Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, 8, false, false);
            Raise(w, 0.02f);
            Thrones.Letter("RZ_Court_BanquetLabel".Translate(), "RZ_Court_BanquetDone".Translate(Side(w)), 0);
        }

        private static void Debate(RoyalSelectionWorld w, CourtState s, Pawn p)
        {
            s.nextDebate = Now + 10 * GenDate.TicksPerDay;
            int lvl = p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
            bool won = Rand.Chance(Mathf.Clamp(0.2f + lvl * 0.035f, 0.1f, 0.9f));
            Raise(w, won ? 0.04f : -0.02f);
            p.skills?.Learn(SkillDefOf.Social, 2000f, true);
            Thrones.Letter("RZ_Court_DebateLabel".Translate(), (won ? "RZ_Court_DebateWon" : "RZ_Court_DebateLost").Translate(p.Named("PAWN"), Side(w)), 0, p);
        }

        private static void Tourney(RoyalSelectionWorld w, CourtState s, Pawn p)
        {
            s.nextTourney = Now + 12 * GenDate.TicksPerDay;
            int lvl = p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
            bool won = Rand.Chance(Mathf.Clamp(0.15f + lvl * 0.035f + Thrones.Prowess(p) * 0.004f, 0.1f, 0.92f));
            if (won)
            {
                Raise(w, 0.03f);
                RequestsWorld.I?.Gain(2, "RZ_Court_TourneyWhy".Translate());
            }
            else
            {
                Raise(w, -0.01f);
                for (int i = 0; i < 2; i++) p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 9f, 0f, -1f, null));
            }
            p.skills?.Learn(SkillDefOf.Melee, 2000f, true);
            Thrones.Letter("RZ_Court_TourneyLabel".Translate(), (won ? "RZ_Court_TourneyWon" : "RZ_Court_TourneyLost").Translate(p.Named("PAWN"), Side(w)), 0, p);
        }

        private static void Scandal(RoyalSelectionWorld w, CourtState s, Pawn p, Contender c)
        {
            if (!Thrones.Pay(ScandalCost)) return;
            s.nextScandal = Now + 20 * GenDate.TicksPerDay;
            int lvl = (p.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) + (p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0);
            bool found = Rand.Chance(Mathf.Clamp(0.25f + lvl * 0.018f, 0.1f, 0.85f));
            if (found)
            {
                c.standing = Mathf.Max(0.05f, c.standing - 0.07f);
                Thrones.Letter("RZ_Court_ScandalLabel".Translate(), ("RZ_Court_ScandalFound").Translate(p.Named("PAWN"), c.Name), 0, p);
            }
            else
            {
                Lugunica.Kingdom?.TryAffectGoodwillWith(Faction.OfPlayer, -10, false, false);
                Raise(w, -0.03f);
                Thrones.Letter("RZ_Court_ScandalLabel".Translate(), ("RZ_Court_ScandalCaught").Translate(p.Named("PAWN"), c.Name), 0, p);
            }
        }

        private static void Alliance(RoyalSelectionWorld w, Contender c)
        {
            if (!Thrones.Pay(AllianceCost)) return;
            c.fallen = true;
            c.fallenTo = w.candidate.LabelShort;
            w.deeds = Mathf.Clamp(w.deeds + c.standing * 0.25f, -0.2f, 0.5f);
            Thrones.Letter("RZ_Court_AllianceLabel".Translate(), "RZ_Court_AllianceDone".Translate(c.Name, w.candidate.Named("PAWN")), 0, w.candidate);
        }
    }
}
