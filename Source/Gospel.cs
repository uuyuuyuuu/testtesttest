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
    public static class GospelTex
    {
        public static readonly Texture2D Spread = ContentFinder<Texture2D>.Get("UI/ReZero/Gospel/Spread");
        public static readonly Texture2D Seal = ContentFinder<Texture2D>.Get("UI/ReZero/Gospel/Seal");
        public static readonly Texture2D Stamp = ContentFinder<Texture2D>.Get("UI/ReZero/Gospel/Stamp");
        public static readonly Texture2D StampHover = ContentFinder<Texture2D>.Get("UI/ReZero/Gospel/StampHover");
        public static readonly Texture2D Drip = ContentFinder<Texture2D>.Get("UI/ReZero/Gospel/Drip");
    }

    /// <summary>
    /// The colony's Gospel: a black book whose pages write themselves. Ash-grey vellum, ink so dark it's almost violet,
    /// the Archbishops' seats pressed into the page as wax seals in their sins' colours, and devotion counted in drops of ink.
    /// </summary>
    public class Dialog_Gospel : Window
    {
        private static readonly Color Ink = new Color(0.1f, 0.07f, 0.12f);
        private static readonly Color Faint = new Color(0.32f, 0.26f, 0.36f, 0.85f);
        private static readonly Color Violet = new Color(0.36f, 0.14f, 0.45f);
        private static readonly Color Blood = new Color(0.45f, 0.06f, 0.08f);

        public Dialog_Gospel()
        {
            doWindowBackground = false;
            drawShadow = true;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            forcePause = false;
        }

        public override Vector2 InitialSize => new Vector2(1010f, 694f);
        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            GUI.DrawTexture(inRect, GospelTex.Spread);
            float pad = inRect.width * 30f / 1600f;
            Rect pages = inRect.ContractedBy(pad);
            Rect left = new Rect(pages.x + 48f, pages.y + 26f, pages.width / 2f - 76f, pages.height - 44f);
            Rect right = new Rect(pages.center.x + 46f, pages.y + 26f, pages.width / 2f - 76f, pages.height - 44f);
            TextAnchor a = Text.Anchor;
            try
            {
                CultWorld w = CultWorld.I;
                if (w == null) return;
                LeftPage(left, w);
                RightPage(right, w);
            }
            finally
            {
                Text.Anchor = a;
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }
        }

        // ───── helpers ─────

        private static float Line(Rect r, float y, string s, GameFont f, Color c, TextAnchor anchor = TextAnchor.UpperLeft, string tip = null)
        {
            Text.Font = f;
            Text.Anchor = anchor;
            GUI.color = c;
            float h = Text.CalcHeight(s, r.width);
            Rect lr = new Rect(r.x, y, r.width, h);
            Widgets.Label(lr, s);
            if (tip != null) TooltipHandler.TipRegion(lr, tip);
            GUI.color = Color.white;
            return y + h;
        }

        /// <summary>A heading underlined by a thin rule that runs off into a drip.</summary>
        private static float Heading(Rect r, float y, string s)
        {
            y = Line(r, y, s, GameFont.Medium, Violet, TextAnchor.UpperCenter);
            Widgets.DrawBoxSolid(new Rect(r.x + r.width * 0.15f, y + 2f, r.width * 0.7f, 1.5f), Faint);
            GUI.color = Violet;
            GUI.DrawTexture(new Rect(r.x + r.width * 0.85f - 6f, y + 1f, 10f, 16f), GospelTex.Drip);
            GUI.color = Color.white;
            return y + 14f;
        }

        private static bool Stamp(Rect r, string label, bool enabled = true, string tip = null)
        {
            bool over = enabled && Mouse.IsOver(r);
            GUI.color = enabled ? Violet : new Color(Faint.r, Faint.g, Faint.b, 0.5f);
            GUI.DrawTexture(r, over ? GospelTex.StampHover : GospelTex.Stamp);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = enabled ? Ink : Faint;
            Widgets.Label(r, label.ToUpperInvariant());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (tip != null) TooltipHandler.TipRegion(r, tip);
            return enabled && Widgets.ButtonInvisible(r);
        }

        private static void Wax(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, GospelTex.Seal);
            GUI.color = Color.white;
        }

        private static float Days(int ticks) => Mathf.Max(0f, (ticks - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay);

        // ───── left page: the colony's place in the cult ─────

        private void LeftPage(Rect r, CultWorld w)
        {
            float y = r.y;
            y = Line(r, y, "RZ_Gospel_Title".Translate(), GameFont.Medium, Ink, TextAnchor.UpperCenter);
            y = Line(r, y, "RZ_Gospel_Of".Translate(Faction.OfPlayer.Name), GameFont.Tiny, Faint, TextAnchor.UpperCenter) + 10f;
            if (!w.member || w.apostate)
            {
                Line(r, y + 40f, (w.apostate ? "RZ_Gospel_PagesBlack" : "RZ_Gospel_NotYours").Translate(), GameFont.Small, Blood, TextAnchor.UpperCenter);
                return;
            }

            // Devotion: drops of ink, ten of them.
            y = Line(r, y, "RZ_Gospel_Devotion".Translate(w.devotion.ToString("0")), GameFont.Small, Ink, TextAnchor.UpperCenter, "RZ_Gospel_DevotionTip".Translate());
            float dw = 18f, gap = 8f, total = 10 * dw + 9 * gap;
            for (int i = 0; i < 10; i++)
            {
                bool full = w.devotion >= (i + 1) * 10f - 5f;
                GUI.color = full ? Violet : new Color(Faint.r, Faint.g, Faint.b, 0.25f);
                GUI.DrawTexture(new Rect(r.center.x - total / 2f + i * (dw + gap), y + 4f, dw, dw * 1.6f), GospelTex.Drip);
            }
            GUI.color = Color.white;
            y += dw * 1.6f + 14f;
            CultSeat patron = w.Patron;
            y = Line(r, y, "RZ_Gospel_PatronIs".Translate(patron?.HolderLabel ?? "?", patron?.Sin?.label ?? "?"), GameFont.Tiny, Faint, TextAnchor.UpperCenter) + 10f;

            y = Heading(r, y, "RZ_Gospel_Written".Translate());
            Instruction i0 = w.current;
            if (i0 == null)
                y = Line(r, y, "RZ_Gospel_Blank".Translate(Days(w.nextInstruction).ToString("0")), GameFont.Small, Faint, TextAnchor.UpperCenter) + 8f;
            else
            {
                CultSeat by = i0.seat == null ? null : w.Seat(i0.seat);
                y = Line(r, y, i0.Text, GameFont.Small, Ink) + 4f;
                y = Line(r, y, "RZ_Gospel_InstBy".Translate(by?.HolderLabel ?? "?", Days(i0.deadline).ToString("0")), GameFont.Tiny, Faint);
                if (i0.need > 1) y = Line(r, y, "RZ_Gospel_Progress".Translate(i0.have, i0.need), GameFont.Tiny, Violet);
                if (i0.kind == InstructionKind.OfferGate)
                {
                    bool can = RZ_OrganDefOf.RZ_GateOrgan != null && Thrones.Have(RZ_OrganDefOf.RZ_GateOrgan) >= 1;
                    if (Stamp(new Rect(r.center.x - 100f, y + 8f, 200f, 36f), "RZ_Gospel_GiveGate".Translate(), can, can ? null : "RZ_Gospel_NoGate".Translate().ToString()))
                        if (w.OfferGate()) SoundDefOf.ExecuteTrade.PlayOneShotOnCamera();
                    y += 48f;
                }
                if (i0.kind == InstructionKind.Tithe)
                {
                    bool can = Thrones.Have() >= i0.silver;
                    if (Stamp(new Rect(r.center.x - 100f, y + 8f, 200f, 36f), "RZ_Gospel_PayTithe".Translate(i0.silver), can, can ? null : "RZ_Reg_NoSilver".Translate().ToString()))
                        if (w.PayTithe()) SoundDefOf.ExecuteTrade.PlayOneShotOnCamera();
                    y += 48f;
                }
            }
            y += 10f;
            y = Line(r, y, "RZ_Gospel_Record".Translate(w.kept, w.failed), GameFont.Tiny, Faint, TextAnchor.UpperCenter);

            // Leaving: the last thing on the page, small, and it asks twice.
            if (Stamp(new Rect(r.center.x - 80f, r.yMax - 40f, 160f, 30f), "RZ_Gospel_Leave".Translate()))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_Gospel_LeaveConfirm".Translate(), () => w.Leave(false), true));
        }

        // ───── right page: the seats, and the Witches ─────

        private void RightPage(Rect r, CultWorld w)
        {
            float y = r.y;
            y = Heading(r, y, "RZ_Gospel_Seats".Translate());
            if (w.member && !w.apostate)
                foreach (CultSeat s in w.seats)
                {
                    Color c = s.Sin?.color ?? Violet;
                    Wax(new Rect(r.x, y, 30f, 30f), s.Vacant ? new Color(c.r, c.g, c.b, 0.3f) : c);
                    Rect tr = new Rect(r.x + 38f, y, r.width - 38f, 34f);
                    Line(tr, y, (s.Sin?.LabelCap.ToString() ?? s.sin) + " · " + s.HolderLabel, GameFont.Small, s.Vacant ? Faint : Ink);
                    string sub = s.colonyHolder != null ? "RZ_Gospel_YourSeat".Translate().ToString()
                        : s.Vacant ? "RZ_Gospel_Empty".Translate().ToString()
                        : "RZ_Gospel_Favor".Translate(s.favor.ToString("+0;-0")).ToString() + (s.sin == w.patron ? " · " + "RZ_Gospel_Patron".Translate().ToString() : "");
                    Line(tr, y + 18f, sub, GameFont.Tiny, s.favor < -30f ? Blood : Faint);
                    // Claim an empty seat, or switch patron to another Archbishop.
                    Rect sr = new Rect(r.xMax - 118f, y, 116f, 28f);
                    if (s.Vacant)
                    {
                        bool can = w.CanClaim(s, out string why);
                        if (s.sin != "RZ_Pride" || CultWorld.Claimant(s) != null)
                            if (Stamp(sr, "RZ_Gospel_Claim".Translate(), can, can ? null : why.Translate().ToString())) w.Claim(s);
                    }
                    else if (s.colonyHolder == null && s.sin != w.patron)
                    {
                        if (Stamp(sr, "RZ_Gospel_MakePatron".Translate(), w.devotion >= 10f, "RZ_Gospel_MakePatronTip".Translate()))
                        { w.patron = s.sin; w.devotion -= 10f; }
                    }
                    y += 40f;
                }
            else y = Line(r, y, "RZ_Gospel_SeatsHidden".Translate(), GameFont.Tiny, Faint, TextAnchor.UpperCenter) + 10f;

            y = Heading(r, y + 6f, "RZ_Gospel_Witches".Translate());
            var bearers = PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => WitchFactorUtility.FactorsOf(p).Any() || Witches.Is(p)).ToList();
            if (bearers.Count == 0) y = Line(r, y, "RZ_Gospel_NoBearers".Translate(), GameFont.Tiny, Faint, TextAnchor.UpperCenter);
            foreach (Pawn p in bearers.Take(4))
            {
                Hediff_Witch hw = p.health.hediffSet.GetFirstHediff<Hediff_Witch>();
                Line(r, y, p.LabelShortCap + (hw != null ? " · " + hw.Title : ""), GameFont.Small, hw != null ? Violet : Ink);
                if (hw == null && Witches.CanAscend(p, out _))
                {
                    Pawn pp = p;
                    if (Stamp(new Rect(r.xMax - 140f, y - 2f, 138f, 28f), "RZ_Witch_Become".Translate()))
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_Witch_Confirm".Translate(pp.Named("PAWN")), () => Witches.Ascend(pp), true));
                }
                y += 32f;
            }
        }
    }

    /// <summary>The colony's own copy: carried, it gives its bearer a way to open it.</summary>
    public class CompGospel : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;
            yield return new Command_Action
            {
                defaultLabel = "RZ_Gospel_Open".Translate(),
                defaultDesc = "RZ_Gospel_OpenDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () => Find.WindowStack.Add(new Dialog_Gospel()),
            };
        }
    }
}
