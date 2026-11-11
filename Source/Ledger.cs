using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    [StaticConstructorOnStartup]
    public static class LedgerTex
    {
        public static readonly Texture2D Spread = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Spread");
        public static readonly Texture2D Seal = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Seal");
        public static readonly Texture2D SealEmpty = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/SealEmpty");
        public static readonly Texture2D Stamp = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Stamp");
        public static readonly Texture2D StampHover = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/StampHover");
        public static readonly Texture2D Blot = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Blot");
        public static readonly Texture2D Flourish = ContentFinder<Texture2D>.Get("UI/ReZero/Ledger/Flourish");
    }

    public static class Ledger
    {
        public static void ApplyVisibility()
        {
            MainButtonDef b = DefDatabase<MainButtonDef>.GetNamedSilentFail("RZ_Ledger");
            if (b != null) b.buttonVisible = RZMod.Settings.ledgerButton;
        }
    }

    [StaticConstructorOnStartup]
    public static class LedgerInit
    {
        static LedgerInit() => Ledger.ApplyVisibility();
    }

    /// <summary>
    /// The colony's page in the Royal Registry of Lugunica: a leather-bound book, iron-gall ink on vellum, crimson wax for
    /// standing. The left page is who the realm thinks the colony is; the right is what it has been asked to do, and who among
    /// its people carries something the registry has to write down (or can't).
    /// </summary>
    public class MainTabWindow_RZLedger : MainTabWindow
    {
        internal static readonly Color Ink = new Color(0.17f, 0.11f, 0.07f);
        internal static readonly Color Faded = new Color(0.36f, 0.27f, 0.19f, 0.85f);
        internal static readonly Color Crimson = new Color(0.55f, 0.1f, 0.08f);

        private Vector2 scroll;

        public override Vector2 RequestedTabSize => new Vector2(1010f, 694f);
        protected override float Margin => 0f;

        public MainTabWindow_RZLedger()
        {
            doWindowBackground = false;
            drawShadow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            GUI.DrawTexture(inRect, LedgerTex.Spread);
            float pad = inRect.width * 30f / 1600f;
            Rect pages = inRect.ContractedBy(pad);
            Rect left = new Rect(pages.x + 48f, pages.y + 22f, pages.width / 2f - 76f, pages.height - 40f);
            Rect right = new Rect(pages.center.x + 46f, pages.y + 22f, pages.width / 2f - 76f, pages.height - 40f);
            TextAnchor a = Text.Anchor;
            try
            {
                LeftPage(left);
                RightPage(right);
                // A ribbon marks the other book on the desk: the Register of Thrones.
                if (Dialog_Register.Ribbon(new Rect(left.x - 34f, inRect.y + 2f, 66f, 58f), "RZ_Reg_Ribbon".Translate(), Dialog_Register.RibbonColors[0], false))
                    Find.WindowStack.Add(new Dialog_Register(0));
            }
            finally
            {
                Text.Anchor = a;
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }
        }

        // ── helpers ──

        internal static float Line(Rect r, float y, string s, GameFont f, Color c, TextAnchor anchor = TextAnchor.UpperLeft, string tip = null)
        {
            Text.Font = f;
            Text.Anchor = anchor;
            GUI.color = c;
            float h = Text.CalcHeight(s, r.width);
            Rect lr = new Rect(r.x, y, r.width, h);
            Widgets.Label(lr, s);
            if (tip != null) TooltipHandler.TipRegion(lr, tip);
            return y + h;
        }

        internal static float Heading(Rect r, float y, string s)
        {
            y = Line(r, y, s.ToUpperInvariant(), GameFont.Small, Crimson, TextAnchor.UpperCenter);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(r.center.x - r.width * 0.4f, y + 1f, r.width * 0.8f, r.width * 0.8f * 60f / 900f), LedgerTex.Flourish);
            return y + r.width * 0.8f * 60f / 900f + 6f;
        }

        internal static float Leader(Rect r, float y, string label, string value)
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Ink;
            float lw = Text.CalcSize(label).x, vw = Text.CalcSize(value).x;
            Widgets.Label(new Rect(r.x, y, lw + 4f, 24f), label);
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(r.xMax - vw - 4f, y, vw + 4f, 24f), value);
            // dotted leader, as a clerk would rule it
            GUI.color = Faded;
            for (float x = r.x + lw + 8f; x < r.xMax - vw - 10f; x += 7f)
                Widgets.DrawBoxSolid(new Rect(x, y + 15f, 2f, 2f), Faded);
            return y + 24f;
        }

        internal static bool Stamp(Rect r, string label)
        {
            bool over = Mouse.IsOver(r);
            GUI.color = Color.white;
            GUI.DrawTexture(r, over ? LedgerTex.StampHover : LedgerTex.Stamp);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Crimson;
            Widgets.Label(r, label.ToUpperInvariant());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            return Widgets.ButtonInvisible(r);
        }

        // ── left page: standing ──

        private void LeftPage(Rect r)
        {
            RequestsWorld w = RequestsWorld.I;
            float y = r.y;
            y = Line(r, y, "RZ_Ledger_Title".Translate(), GameFont.Medium, Ink, TextAnchor.UpperCenter);
            y = Line(r, y, "RZ_Ledger_Entry".Translate(Faction.OfPlayer.Name), GameFont.Tiny, Faded, TextAnchor.UpperCenter);
            y += 10f;
            if (w == null) return;

            int tier = w.Tier;
            float sealSize = 92f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(r.center.x - sealSize / 2f, y, sealSize, sealSize), tier > 0 ? LedgerTex.Seal : LedgerTex.SealEmpty);
            y += sealSize + 2f;
            y = Line(r, y, ("RZ_Renown_Tier" + tier).Translate(), GameFont.Medium, tier > 0 ? Crimson : Ink, TextAnchor.UpperCenter);
            int next = tier + 1 < RequestsWorld.Tiers.Length ? RequestsWorld.Tiers[tier + 1] : -1;
            y = Line(r, y, next > 0 ? "RZ_Ledger_RenownNext".Translate(w.renown, next).ToString() : "RZ_Ledger_RenownMax".Translate(w.renown).ToString(),
                GameFont.Tiny, Faded, TextAnchor.UpperCenter);
            y += 4f;
            // five pips: one wax drop per tier reached
            float pip = 26f, gap = 10f, total = RequestsWorld.Tiers.Length * pip + (RequestsWorld.Tiers.Length - 1) * gap;
            for (int i = 0; i < RequestsWorld.Tiers.Length; i++)
            {
                Rect pr = new Rect(r.center.x - total / 2f + i * (pip + gap), y, pip, pip);
                GUI.color = Color.white;
                GUI.DrawTexture(pr, i <= tier && i > 0 ? LedgerTex.Seal : LedgerTex.SealEmpty);
                TooltipHandler.TipRegion(pr, ("RZ_Renown_Tier" + i).Translate() + " (" + RequestsWorld.Tiers[i] + ")\n\n" + ("RZ_Renown_Perk" + i).Translate());
            }
            y += pip + 14f;

            y = Heading(r, y, "RZ_Ledger_Deeds".Translate());
            y = Leader(r, y, "RZ_Ledger_Kept".Translate(), w.kept.ToString());
            y = Leader(r, y, "RZ_Ledger_Broken".Translate(), w.broken.ToString());
            y = Leader(r, y, "RZ_Ledger_Beasts".Translate(), w.beastsSlain.ToString());
            y = Leader(r, y, "RZ_Ledger_Great".Translate(), w.greatSlain.ToString());
            y = Leader(r, y, "RZ_Ledger_Bishops".Translate(), w.bishopsSlain.ToString());
            y = Leader(r, y, "RZ_Ledger_Dragons".Translate(), w.dragonsSlain.ToString());
            y += 10f;

            y = Heading(r, y, "RZ_Ledger_Perks".Translate());
            for (int i = 1; i < RequestsWorld.Tiers.Length && y < r.yMax - 20f; i++)
            {
                bool got = tier >= i;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(r.x, y + 1f, 14f, 14f), got ? LedgerTex.Seal : LedgerTex.SealEmpty);
                y = Line(new Rect(r.x + 20f, r.y, r.width - 20f, r.height), y, ("RZ_Renown_Perk" + i).Translate(), GameFont.Tiny, got ? Ink : Faded) + 3f;
            }
        }

        // ── right page: requests and bearers ──

        private void RightPage(Rect r)
        {
            float y = r.y;
            y = Heading(r, y, "RZ_Ledger_Requests".Translate());
            var open = RequestsWorld.Open().ToList();
            if (open.Count == 0)
                y = Line(r, y, (RZMod.Settings.requests ? "RZ_Ledger_NoRequests" : "RZ_Ledger_RequestsOff").Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter) + 8f;
            foreach (var (q, req) in open.Take(3))
            {
                y = Line(r, y, q.name, GameFont.Small, Ink);
                string who = req.giver != null ? req.giver.Name + " · " + ("RZ_Patron_" + req.patron).Translate() : ("RZ_Patron_" + req.patron).Translate().ToString();
                y = Line(r, y, who, GameFont.Tiny, Faded);
                bool waiting = q.State == QuestState.NotYetAccepted;
                string status = waiting ? "RZ_Ledger_Awaiting".Translate().ToString() : req.Progress() + (req.TimeLeft().NullOrEmpty() ? "" : " · " + req.TimeLeft());
                y = Line(r, y, status, GameFont.Tiny, Ink);
                y = Line(r, y, "RZ_Ledger_Pays".Translate(req.RewardText()), GameFont.Tiny, Faded);
                Rect sr = new Rect(r.xMax - 132f, y + 2f, 128f, 34f);
                if (waiting)
                {
                    if (Stamp(sr, "RZ_Ledger_OpenQuest".Translate())) OpenQuest(q);
                }
                else if (req.kind == RequestKind.Delivery)
                {
                    if (RequestsWorld.Stocked(req) >= req.need)
                    {
                        if (Stamp(sr, "RZ_Ledger_HandOver".Translate()))
                        {
                            if (RequestsWorld.HandOver(q, req)) SoundDefOf.ExecuteTrade.PlayOneShotOnCamera();
                        }
                    }
                    else Line(new Rect(r.x, y + 8f, r.width - 6f, 20f), y + 8f, "RZ_Ledger_NotEnough".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperRight);
                }
                else if (Stamp(sr, "RZ_Ledger_OpenQuest".Translate())) OpenQuest(q);
                y += 42f;
            }

            y = Heading(r, y + 4f, "RZ_Ledger_Bearers".Translate());
            var people = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Where(p => Marks(p).Any()).ToList();
            Rect outR = new Rect(r.x, y, r.width, r.yMax - y);
            if (people.Count == 0) { Line(outR, y, "RZ_Ledger_NoBearers".Translate(), GameFont.Tiny, Faded, TextAnchor.UpperCenter); return; }
            float viewH = 0f;
            Text.Font = GameFont.Tiny;
            foreach (Pawn p in people) viewH += 24f + Text.CalcHeight(string.Join(" · ", Marks(p).Select(m => m.text)), r.width - 20f) + 8f;
            Rect view = new Rect(0f, 0f, outR.width - 16f, viewH);
            Widgets.BeginScrollView(outR, ref scroll, view);
            float vy = 0f;
            foreach (Pawn p in people)
            {
                vy = Line(view, vy, p.LabelShortCap, GameFont.Small, Ink);
                float x = view.x + 10f;
                Text.Font = GameFont.Tiny;
                var marks = Marks(p).ToList();
                // Written out as running prose; the one Authority the registry cannot hold is a blot.
                foreach (var m in marks)
                {
                    float wdt = Text.CalcSize(m.text).x + 10f;
                    if (x + wdt > view.xMax) { x = view.x + 10f; vy += 18f; }
                    Rect mr = new Rect(x, vy, wdt, 18f);
                    if (m.blot)
                    {
                        GUI.color = Color.white;
                        GUI.DrawTexture(mr.ExpandedBy(2f, 1f), LedgerTex.Blot);
                        TooltipHandler.TipRegion(mr, "RZ_Ledger_Smudged".Translate());
                    }
                    else
                    {
                        GUI.color = m.crimson ? Crimson : Ink;
                        Text.Anchor = TextAnchor.UpperLeft;
                        Widgets.Label(mr, m.text);
                        if (m.tip != null) TooltipHandler.TipRegion(mr, m.tip);
                    }
                    x += wdt;
                }
                vy += 26f;
            }
            Widgets.EndScrollView();
        }

        private static void OpenQuest(Quest q)
        {
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
            (MainButtonDefOf.Quests.TabWindow as MainTabWindow_Quests)?.Select(q);
        }

        private struct Mark
        {
            public string text, tip;
            public bool crimson, blot;
        }

        private static IEnumerable<Mark> Marks(Pawn p)
        {
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p))
            {
                if (f.Ext?.returnByDeath == true) { yield return new Mark { text = "████████████", blot = true }; continue; }
                yield return new Mark { text = "RZ_Ledger_Factor".Translate(f.Sin?.label ?? "?", f.def.label), crimson = true, tip = f.def.description };
            }
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g != null && g.elements.Count > 0)
                yield return new Mark { text = "RZ_Ledger_Gate".Translate(string.Join(", ", g.elements.Select(ManaUtility.Label)), g.aptitude) };
            if (g != null && g.fullSpirits.Count > 0)
                yield return new Mark { text = "RZ_Ledger_Spirits".Translate(g.fullSpirits.Count) };
            foreach (Trait t in DivineProtections.Held(p))
                yield return new Mark { text = t.LabelCap, tip = t.TipString(p) };
            if (HalfElf.Is(p)) yield return new Mark { text = "RZ_Ledger_HalfElf".Translate() };
            if (Insignia.Chosen(p)) yield return new Mark { text = "RZ_Ledger_Insignia".Translate(), crimson = true };
            if (Bloodlines.Royal(p)) yield return new Mark { text = "RZ_Ledger_RoyalBlood".Translate(), crimson = true };
            if (Bloodlines.Imperial(p)) yield return new Mark { text = (Bloodlines.Chosen(p) ? "RZ_Ledger_YangChosen" : "RZ_Ledger_ImperialBlood").Translate(), crimson = Bloodlines.Chosen(p) };
            foreach (string s in AnimeCompat.Marks(p)) yield return new Mark { text = s };
        }
    }
}
