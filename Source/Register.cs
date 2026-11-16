using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    [StaticConstructorOnStartup]
    public static class RegisterTex
    {
        public static readonly Texture2D Ribbon = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Ribbon");
        public static readonly Texture2D Strike = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Strike");
        public static readonly Texture2D[] Crests =
        {
            ContentFinder<Texture2D>.Get("World/ReZero/Nations/Lugunica", false),
            ContentFinder<Texture2D>.Get("World/ReZero/Nations/Vollachia", false),
            ContentFinder<Texture2D>.Get("World/ReZero/Nations/Kararagi", false),
            ContentFinder<Texture2D>.Get("World/ReZero/Nations/Gusteko", false),
        };
    }

    /// <summary>
    /// The Register of Thrones: the same clerk's hand as the Royal Registry, kept in a second book. Four silk ribbons mark the
    /// four realms; each spread is who is in the running there (tallied in ink strokes, struck through when they fall) and what
    /// the colony can do about it.
    /// </summary>
    public class Dialog_Register : Window
    {
        private int page;
        private Vector2 scrollL;
        private string swordAt;
        private int swordAtFrame = -9999;

        public static readonly Color[] RibbonColors =
        {
            new Color(0.62f, 0.12f, 0.12f),   // Lugunica: dragon crimson
            new Color(0.16f, 0.15f, 0.16f),   // Vollachia: the Sword Wolf's black
            new Color(0.78f, 0.55f, 0.18f),   // Kararagi: merchant ochre
            new Color(0.78f, 0.84f, 0.9f),    // Gusteko: snow
        };
        private static readonly string[] Realms = { "RZ_Reg_Lugunica", "RZ_Reg_Vollachia", "RZ_Reg_Kararagi", "RZ_Reg_Gusteko" };

        private static Color Ink => MainTabWindow_RZLedger.Ink;
        private static Color Faded => MainTabWindow_RZLedger.Faded;
        private static Color Crimson => MainTabWindow_RZLedger.Crimson;

        public Dialog_Register(int page)
        {
            this.page = Mathf.Clamp(page, 0, 3);
            doWindowBackground = false;
            drawShadow = true;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            forcePause = false;
        }

        public override Vector2 InitialSize => new Vector2(1010f, 720f);
        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            Rect book = new Rect(inRect.x, inRect.y, inRect.width, inRect.height - 50f);
            // Ribbons first, so the pages cover their tops: silk bookmarks hanging out of the bottom of the book.
            for (int i = 0; i < 4; i++)
            {
                float w = 112f;
                Rect r = new Rect(book.x + 150f + i * (w + 22f), book.yMax - 16f, w, i == page ? 64f : 52f);
                Rect hit = new Rect(r.x, book.yMax, r.width, r.yMax - book.yMax);
                if (Ribbon(r, Realms[i].Translate(), RibbonColors[i], i == page, hit) && i != page) { page = i; scrollL = Vector2.zero; SoundDefOf.PageChange.PlayOneShotOnCamera(); }
            }
            GUI.color = Color.white;
            GUI.DrawTexture(book, LedgerTex.Spread);
            float pad = book.width * 30f / 1600f;
            Rect pages = book.ContractedBy(pad);
            Rect left = new Rect(pages.x + 48f, pages.y + 22f, pages.width / 2f - 76f, pages.height - 40f);
            Rect right = new Rect(pages.center.x + 46f, pages.y + 22f, pages.width / 2f - 76f, pages.height - 40f);
            TextAnchor a = Text.Anchor;
            try
            {
                switch (page)
                {
                    case 0: LugunicaLeft(left); LugunicaRight(right); break;
                    case 1: VollachiaLeft(left); VollachiaRight(right); break;
                    case 2: KararagiLeft(left); KararagiRight(right); break;
                    case 3: GustekoLeft(left); GustekoRight(right); break;
                }
            }
            finally
            {
                Text.Anchor = a;
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }
        }

        // ───────── drawing ─────────

        /// <summary>A silk ribbon hanging from the book, forked at the end; returns true when clicked.</summary>
        public static bool Ribbon(Rect r, string label, Color c, bool selected, Rect? hitRect = null)
        {
            Rect hit = hitRect ?? r;
            bool over = Mouse.IsOver(hit);
            GUI.color = over && !selected ? Color.Lerp(c, Color.white, 0.15f) : c;
            GUI.DrawTexture(r, RegisterTex.Ribbon);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            GUI.color = lum > 0.6f ? new Color(0.15f, 0.12f, 0.1f) : new Color(0.96f, 0.92f, 0.82f);
            Widgets.Label(new Rect(r.x + 4f, r.yMax - 40f, r.width - 8f, 22f), label.ToUpperInvariant());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            return Widgets.ButtonInvisible(hit);
        }

        private static float Line(Rect r, float y, string s, GameFont f, Color c, TextAnchor anchor = TextAnchor.UpperLeft, string tip = null) =>
            MainTabWindow_RZLedger.Line(r, y, s, f, c, anchor, tip);

        private static float Heading(Rect r, float y, string s) => MainTabWindow_RZLedger.Heading(r, y, s);
        private static float Leader(Rect r, float y, string l, string v) => MainTabWindow_RZLedger.Leader(r, y, l, v);
        private static bool Stamp(Rect r, string label) => MainTabWindow_RZLedger.Stamp(r, label);

        private static float Crest(Rect r, float y, int realm)
        {
            Texture2D t = RegisterTex.Crests[realm];
            if (t == null) return y;
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(r.center.x - 26f, y, 52f, 52f), t);
            GUI.color = Color.white;
            return y + 56f;
        }

        /// <summary>Standing as the clerk tallies it: twenty strokes of the pen, inked as far as the support goes.</summary>
        private static void Tally(Rect r, float v)
        {
            int n = 20, filled = Mathf.RoundToInt(Mathf.Clamp01(v) * n);
            float step = r.width / n;
            for (int i = 0; i < n; i++)
            {
                Color c = i < filled ? Ink : new Color(Faded.r, Faded.g, Faded.b, 0.3f);
                // every fifth stroke crosses the four before it, as tallies do
                if (i % 5 == 4) Widgets.DrawBoxSolid(new Rect(r.x + (i - 4) * step - 1f, r.y + r.height * 0.45f, step * 4.6f, 2f), c);
                else Widgets.DrawBoxSolid(new Rect(r.x + i * step + step * 0.3f, r.y, 2f, r.height), c);
            }
        }

        private static float Days(int ticks) => Mathf.Max(0f, (ticks - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay);

        private static void StrikeThrough(Rect r)
        {
            GUI.color = Crimson;
            GUI.DrawTexture(new Rect(r.x - 2f, r.center.y - 3f, r.width + 4f, 6f), RegisterTex.Strike);
            GUI.color = Color.white;
        }

        /// <summary>One contender's entry: name, a line about them, the tally, and (if the colony can) a stamp to fund them.</summary>
        private float Entry(Rect r, float y, string name, string sub, float standing, bool fallen, string fallNote, bool backed, int funds, Action fund, string fundLabel, string tip = null)
        {
            Text.Font = GameFont.Small;
            float nw = Text.CalcSize(name).x;
            Rect nr = new Rect(r.x, y, nw + 4f, 24f);
            Line(r, y, name, GameFont.Small, fallen ? Faded : backed ? Crimson : Ink, TextAnchor.UpperLeft, tip);
            if (fallen) StrikeThrough(nr);
            if (backed && !fallen) Line(new Rect(r.x + nw + 10f, y + 3f, r.width - nw - 10f, 20f), y + 3f, "RZ_Reg_YourBacking".Translate(funds), GameFont.Tiny, Crimson);
            y += 22f;
            if (!sub.NullOrEmpty()) y = Line(r, y, sub, GameFont.Tiny, Faded);
            if (fallen)
            {
                y = Line(r, y, fallNote, GameFont.Tiny, Crimson);
                return y + 6f;
            }
            Tally(new Rect(r.x, y + 3f, r.width - 140f, 14f), standing);
            if (fund != null && Stamp(new Rect(r.xMax - 128f, y - 6f, 124f, 30f), fundLabel)) { fund(); SoundDefOf.ExecuteTrade.PlayOneShotOnCamera(); }
            return y + 30f;
        }

        private static float Coffers(Rect r, float y) =>
            Leader(r, y, "RZ_Reg_Coffers".Translate(), Thrones.Have().ToString());

        private static void ChooseColonist(IEnumerable<Pawn> pawns, Func<Pawn, string> why, Func<Pawn, string> extra, Action<Pawn> act)
        {
            var opts = new List<FloatMenuOption>();
            foreach (Pawn p in pawns)
            {
                Pawn pp = p;
                string w = why(p);
                string label = p.LabelShortCap + (extra?.Invoke(p) is string e && !e.NullOrEmpty() ? " (" + e + ")" : "");
                opts.Add(w == null ? new FloatMenuOption(label, () => act(pp)) : new FloatMenuOption(label + ": " + w.Translate(), null));
            }
            if (opts.Count == 0) opts.Add(new FloatMenuOption("RZ_Reg_NoOne".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private static IEnumerable<Pawn> Colonists => PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => p.DevelopmentalStage.Adult());

        // ───────── Lugunica ─────────

        private void LugunicaLeft(Rect r)
        {
            RoyalSelectionWorld w = RoyalSelectionWorld.I;
            float y = r.y;
            y = Line(r, y, "RZ_Reg_RSTitle".Translate(), GameFont.Medium, Ink, TextAnchor.UpperCenter);
            y = Crest(r, y + 2f, 0);
            if (w == null || !Lugunica.On || Lugunica.Kingdom == null) { Line(r, y, "RZ_Reg_RealmAbsent".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter); return; }
            string status = !w.announced ? "RZ_Reg_RSNotYet".Translate().ToString()
                : w.over ? "RZ_Reg_RSOver".Translate(w.monarch ?? "?").ToString()
                : "RZ_Reg_RSDays".Translate(Days(w.ceremony).ToString("0")).ToString();
            y = Line(r, y, status, GameFont.Tiny, w.over ? Crimson : Faded, TextAnchor.UpperCenter) + 8f;
            y = Heading(r, y, "RZ_Reg_Camps".Translate());
            Rect outR = new Rect(r.x, y, r.width, r.yMax - y);
            Rect view = new Rect(0f, 0f, outR.width - 16f, (w.rivals.Count + 1) * 66f);
            Widgets.BeginScrollView(outR, ref scrollL, view);
            float vy = 0f;
            bool canBack = w.announced && !w.over && !w.Active;
            if (w.Active)
            {
                string sub = "RZ_Reg_YourCandidate".Translate().ToString() + (Bloodlines.Royal(w.candidate) ? " · " + "RZ_Reg_RoyalBloodNote".Translate().ToString() : "");
                vy = Entry(view, vy, w.candidate.LabelShortCap, sub, w.Support, false, null, true, 0, null, null);
            }
            foreach (Contender c in w.rivals)
            {
                Contender cc = c;
                vy = Entry(view, vy, c.Name, ("RZ_Cand_" + c.key + "_Desc").Translate(), c.standing, c.fallen, "RZ_Reg_Withdrew".Translate(), c.key == w.backing, c.funds,
                    canBack && Thrones.Have() >= 500 ? (Action)(() => w.Back(cc, 500)) : null, "RZ_Reg_Fund".Translate(500));
            }
            Widgets.EndScrollView();
        }

        private void LugunicaRight(Rect r)
        {
            RoyalSelectionWorld w = RoyalSelectionWorld.I;
            float y = r.y;
            y = Heading(r, y, "RZ_Reg_ColonyPart".Translate());
            if (w == null || !Lugunica.On || Lugunica.Kingdom == null) return;
            y = Coffers(r, y) + 6f;
            if (w.Active)
            {
                y = Leader(r, y, "RZ_Reg_Candidate".Translate(), w.candidate.LabelShortCap);
                y = Leader(r, y, "RZ_Reg_Knight".Translate(), w.knight?.LabelShortCap ?? "RZ_Reg_None".Translate().ToString());
                y = Leader(r, y, "RZ_Reg_Support".Translate(), w.Support.ToStringPercent());
                y = Line(r, y + 4f, "RZ_Reg_SupportHow".Translate(), GameFont.Tiny, Faded) + 8f;
            }
            else if (!w.over)
            {
                y = Line(r, y, "RZ_Reg_EnterHow".Translate(), GameFont.Tiny, Ink) + 6f;
                if (Stamp(new Rect(r.center.x - 90f, y, 180f, 36f), "RZ_Reg_PutForward".Translate()))
                {
                    ChooseColonist(Colonists, p => p.MapHeld?.IsPlayerHome == true ? null : "RZ_Reg_NotHome", p => Bloodlines.Royal(p) ? "RZ_Reg_RoyalBloodNote".Translate().ToString() : null, p =>
                    {
                        Thing ins = Lugunica.GiveInsignia(p);
                        w.Begin(p, ins);
                        Find.WindowStack.Add(new Dialog_NodeTree(IncidentWorker_DragonInsignia.KnightNode(p, p.Map), true, false, "RZ_ChooseKnightTitle".Translate()));
                    });
                }
                y += 44f;
            }
            if (RoyalCourt.Open(w))
            {
                y = Line(r, y, "RZ_Court_How".Translate(), GameFont.Tiny, Faded) + 4f;
                if (Stamp(new Rect(r.center.x - 90f, y, 180f, 36f), "RZ_Court_Button".Translate()))
                    Find.WindowStack.Add(new FloatMenu(RoyalCourt.Options(w)));
                y += 44f;
            }
            y = Heading(r, y + 4f, "RZ_Reg_RoyalBlood".Translate());
            var royals = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Where(Bloodlines.Royal).ToList();
            if (royals.Count == 0) y = Line(r, y, "RZ_Reg_NoRoyals".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter);
            foreach (Pawn p in royals.Take(5)) y = Line(r, y, "  " + p.LabelShortCap, GameFont.Small, Ink);
            y = Line(r, y + 6f, "RZ_Reg_RoyalBloodHow".Translate(), GameFont.Tiny, Faded);
        }

        // ───────── Vollachia ─────────

        private void VollachiaLeft(Rect r)
        {
            ImperialSelectionWorld w = ImperialSelectionWorld.I;
            float y = r.y;
            y = Line(r, y, "RZ_Reg_ISTitle".Translate(), GameFont.Medium, Ink, TextAnchor.UpperCenter);
            y = Crest(r, y + 2f, 1);
            if (w == null || !ImperialSelectionWorld.On || ImperialSelectionWorld.Empire == null) { Line(r, y, "RZ_Reg_RealmAbsent".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter); return; }
            string status = !w.started ? "RZ_Reg_ISNotYet".Translate().ToString()
                : w.over ? (w.emperorName != null ? "RZ_Reg_ISOver".Translate(w.emperorName).ToString() : "RZ_Reg_ISEmpty".Translate().ToString())
                : "RZ_Reg_ISRunning".Translate(w.Living.Count() + (w.entrant != null ? 1 : 0)).ToString();
            y = Line(r, y, status, GameFont.Tiny, w.over ? Crimson : Faded, TextAnchor.UpperCenter) + 8f;
            y = Heading(r, y, "RZ_Reg_Heirs".Translate());
            Rect outR = new Rect(r.x, y, r.width, r.yMax - y);
            Rect view = new Rect(0f, 0f, outR.width - 16f, (w.heirs.Count + 1) * 66f);
            Widgets.BeginScrollView(outR, ref scrollL, view);
            float vy = 0f;
            if (w.entrant != null) vy = Entry(view, vy, w.entrant.LabelShortCap, "RZ_Reg_YourHeir".Translate(), Mathf.Clamp01(Thrones.Prowess(w.entrant) / 40f), false, null, true, 0, null, null);
            bool canBack = w.Active && w.entrant == null;
            foreach (Contender c in w.heirs)
            {
                Contender cc = c;
                string sub = c.pawn != null ? (c.pawn.gender == Gender.Female ? "RZ_Reg_Princess" : "RZ_Reg_Prince").Translate().ToString() : null;
                vy = Entry(view, vy, c.Name, sub, c.standing, c.fallen, "RZ_Reg_FellTo".Translate(c.fallenTo ?? "?"), c.key == w.backing, c.funds,
                    canBack && Thrones.Have() >= 500 ? (Action)(() => w.Back(cc, 500)) : null, "RZ_Reg_Fund".Translate(500));
            }
            if (w.heirs.Count == 0) Line(view, vy, "RZ_Reg_NoHeirsYet".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter);
            Widgets.EndScrollView();
        }

        private void VollachiaRight(Rect r)
        {
            ImperialSelectionWorld w = ImperialSelectionWorld.I;
            float y = r.y;
            y = Heading(r, y, "RZ_Reg_YangTitle".Translate());
            if (w == null) return;
            int n = Bloodlines.Manifesters;
            y = Leader(r, y, "RZ_Reg_Manifesters".Translate(), n.ToString());
            y = Leader(r, y, "RZ_Reg_Might".Translate(), Bloodlines.Might.ToStringPercent());
            // Looking for the sword means looking through everyone in the world: do it now and then, not every frame.
            if (Time.frameCount - swordAtFrame > 120)
            {
                swordAtFrame = Time.frameCount;
                Thing s = Bloodlines.FindYang(out Pawn holder);
                swordAt = holder != null ? holder.LabelShortCap.ToString() : s != null && s.Spawned ? s.LabelShortCap.ToString() : "RZ_Reg_SwordSky".Translate().ToString();
            }
            y = Leader(r, y, "RZ_Reg_SwordWith".Translate(), swordAt);
            y = Line(r, y + 2f, "RZ_Reg_YangHow".Translate(), GameFont.Tiny, Faded) + 6f;
            var blood = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Where(Bloodlines.Imperial).ToList();
            foreach (Pawn p in blood.Take(4))
                y = Line(r, y, "  " + p.LabelShortCap + " · " + (Bloodlines.Chosen(p) ? "RZ_Reg_Chosen" : "RZ_Reg_NotYetChosen").Translate(), GameFont.Small, Bloodlines.Chosen(p) ? Crimson : Ink);
            if (blood.Count == 0) y = Line(r, y, "RZ_Reg_NoImperials".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter);
            y += 6f;
            if (w.Active && w.entrant == null)
            {
                if (Stamp(new Rect(r.center.x - 90f, y, 180f, 36f), "RZ_Reg_EnterHeir".Translate()))
                    ChooseColonist(Colonists, p => w.CanEnter(p, out string why) ? null : why, null, p => w.Enter(p));
                y += 44f;
            }
            y = Heading(r, y + 4f, "RZ_Reg_Ginunhive".Translate());
            y = Coffers(r, y);
            y = Line(r, y + 2f, "RZ_Reg_SparkaHow".Translate(), GameFont.Tiny, Faded) + 4f;
            bool can = w.CanSparka(out string swhy);
            if (can)
            {
                if (Stamp(new Rect(r.center.x - 90f, y, 180f, 36f), "RZ_Reg_SendFighter".Translate()))
                    ChooseColonist(Colonists, p => p.WorkTagIsDisabled(WorkTags.Violent) ? "RZ_Reg_NoViolence" : p.Downed ? "RZ_Reg_Downed" : null, p => Thrones.Prowess(p).ToString("0"), p => w.Sparka(p));
            }
            else Line(r, y + 8f, swhy == "RZ_Sparka_Soon" ? "RZ_Sparka_Soon".Translate(Days(w.nextSparka).ToString("0")).ToString() : swhy.Translate().ToString(), GameFont.Tiny, Faded, TextAnchor.UpperCenter);
        }

        // ───────── Kararagi ─────────

        private void KararagiLeft(Rect r)
        {
            LeagueWorld w = LeagueWorld.I;
            float y = r.y;
            y = Line(r, y, "RZ_Reg_LeagueTitle".Translate(), GameFont.Medium, Ink, TextAnchor.UpperCenter);
            y = Crest(r, y + 2f, 2);
            if (w == null || !LeagueWorld.On || LeagueWorld.League == null) { Line(r, y, "RZ_Reg_RealmAbsent".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter); return; }
            if (!w.chief.NullOrEmpty()) y = Line(r, y, "RZ_Reg_Chief".Translate(w.chief), GameFont.Tiny, Crimson, TextAnchor.UpperCenter);
            y = Line(r, y, w.election < 0 ? "RZ_Reg_LeagueNotYet".Translate().ToString() : "RZ_Reg_LeagueDays".Translate(Days(w.election).ToString("0")).ToString(), GameFont.Tiny, Faded, TextAnchor.UpperCenter) + 8f;
            y = Heading(r, y, "RZ_Reg_Mayors".Translate());
            foreach (Contender c in w.mayors)
            {
                Contender cc = c;
                y = Entry(r, y, c.Name, "RZ_Reg_MayorOf".Translate(c.seat), c.standing, false, null, c.key == w.backing, c.funds,
                    Thrones.Have() >= 300 ? (Action)(() => w.Bribe(cc, 300)) : null, "RZ_Reg_Bribe".Translate(300));
            }
            Line(r, y + 4f, "RZ_Reg_LeagueHow".Translate(), GameFont.Tiny, Faded);
        }

        private void KararagiRight(Rect r)
        {
            LeagueWorld w = LeagueWorld.I;
            float y = r.y;
            y = Heading(r, y, "RZ_Reg_IronFang".Translate());
            if (w == null || LeagueWorld.League == null) return;
            y = Coffers(r, y);
            y = Line(r, y + 2f, "RZ_Reg_IronFangHow".Translate(LeagueWorld.HireCost, LeagueWorld.HireDays), GameFont.Tiny, Faded) + 6f;
            if (w.CanHire(out string why))
            {
                if (Stamp(new Rect(r.center.x - 90f, y, 180f, 36f), "RZ_Reg_Hire".Translate())) { w.Hire(); SoundDefOf.ExecuteTrade.PlayOneShotOnCamera(); }
                y += 44f;
            }
            else y = Line(r, y + 6f, why == "RZ_Hire_Busy" ? "RZ_Hire_Busy".Translate(Days(w.contractEnds).ToString("0")).ToString() : why.Translate().ToString(), GameFont.Tiny, Faded, TextAnchor.UpperCenter) + 10f;
            y = Heading(r, y + 4f, "RZ_Reg_KararagiNotes".Translate());
            y = Line(r, y, "RZ_Reg_KararagiLore".Translate(), GameFont.Tiny, Ink);
        }

        // ───────── Gusteko ─────────

        private void GustekoLeft(Rect r)
        {
            HolyKingdomWorld w = HolyKingdomWorld.I;
            float y = r.y;
            y = Line(r, y, "RZ_Reg_HKTitle".Translate(), GameFont.Medium, Ink, TextAnchor.UpperCenter);
            y = Crest(r, y + 2f, 3);
            if (w == null || !HolyKingdomWorld.On || HolyKingdomWorld.Church == null) { Line(r, y, "RZ_Reg_RealmAbsent".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter); return; }
            y = Leader(r, y, "RZ_Reg_HolyKing".Translate(), w.holyKingPawn != null ? w.holyKingPawn.LabelShortCap : w.holyKing ?? "?");
            y = Leader(r, y, "RZ_Reg_ChurchRegard".Translate(), HolyKingdomWorld.Church.PlayerGoodwill.ToStringWithSign());
            y = Line(r, y + 4f, "RZ_Reg_HKHow".Translate(), GameFont.Tiny, Faded) + 8f;
            y = Heading(r, y, "RZ_Reg_Heretics".Translate());
            var heretics = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Where(Gusteko.Heretic).ToList();
            if (heretics.Count == 0) y = Line(r, y, "RZ_Reg_NoHeretics".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter);
            foreach (Pawn p in heretics.Take(6))
            {
                Text.Font = GameFont.Small;
                Rect nr = new Rect(r.x + 8f, y, Text.CalcSize(p.LabelShortCap).x + 4f, 24f);
                Line(r, y, "  " + p.LabelShortCap, GameFont.Small, Ink);
                StrikeThrough(nr);   // the Church's clerk crosses their names out, as heretics
                y += 24f;
            }
            Line(r, y + 4f, "RZ_Reg_HereticHow".Translate(), GameFont.Tiny, Faded);
        }

        private void GustekoRight(Rect r)
        {
            float y = r.y;
            y = Heading(r, y, "RZ_Reg_Services".Translate());
            if (HolyKingdomWorld.Church == null) return;
            y = Coffers(r, y) + 4f;
            y = Service(r, y, "RZ_Reg_BindSpirit", HolyKingdomWorld.SpiritCost, p =>
                ManaUtility.GateOf(p) is Hediff_Gate g ? !g.SpiritUser ? "RZ_Church_NoAffinity" : g.elements.Any(e => !g.spirits.Contains(e)) ? null : "RZ_Church_NoRoom" : "RZ_Church_NoGate", HolyKingdomWorld.BindSpirit);
            y = Service(r, y, "RZ_Reg_LearnCurses", HolyKingdomWorld.CurseCost, p => Curses.IsArtist(p) ? "RZ_Church_Already" : null, HolyKingdomWorld.TeachCurses);
            y = Service(r, y, "RZ_Reg_ChurchSeal", HolyKingdomWorld.SealCost, p => p.health.hediffSet.HasHediff(RZ_SideDefOf.RZ_PreacherSeal) ? "RZ_Church_Already" : null, HolyKingdomWorld.Seal);
            if (!HolyKingdomWorld.Welcome) Line(r, y + 4f, "RZ_Church_Closed".Translate(), GameFont.Tiny, Crimson, TextAnchor.UpperCenter);
        }

        private float Service(Rect r, float y, string key, int cost, Func<Pawn, string> extraWhy, Action<Pawn> act)
        {
            y = Line(r, y, (key + "Label").Translate() + " · " + "RZ_Reg_Cost".Translate(cost), GameFont.Small, Ink);
            y = Line(r, y, (key + "Desc").Translate(), GameFont.Tiny, Faded);
            if (HolyKingdomWorld.Welcome && Stamp(new Rect(r.xMax - 150f, y + 2f, 146f, 32f), "RZ_Reg_Ask".Translate()))
                ChooseColonist(Colonists, p => HolyKingdomWorld.CanServe(p, cost, out string why) ? extraWhy(p) : why, null, p => { act(p); SoundDefOf.ExecuteTrade.PlayOneShotOnCamera(); });
            return y + 42f;
        }
    }
}
