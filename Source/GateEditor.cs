using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// Dev mode: set a pawn's Gate by hand. Strength, elements, practice, quirks, damage and spirits, each on its own,
    /// without the all-or-nothing of "make prodigy".
    /// </summary>
    public class Dialog_GateEditor : Window
    {
        private readonly Pawn pawn;
        private Vector2 scroll;
        private float viewHeight = 900f;

        public override Vector2 InitialSize => new Vector2(560f, 720f);

        public Dialog_GateEditor(Pawn p)
        {
            pawn = p;
            doCloseX = true;
            doCloseButton = true;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            draggable = true;
        }

        private Hediff_Gate Gate => ManaUtility.GateOf(pawn);

        private void Refresh(Hediff_Gate g)
        {
            Progression.Dev(() => g.RefreshSpells(false));
            QuasiSpiritRenderer.Dirty();
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 32f), "Gate: " + pawn.LabelShortCap);
            Text.Font = GameFont.Small;
            Rect outR = new Rect(inRect.x, inRect.y + 38f, inRect.width, inRect.height - 38f - CloseButSize.y - 10f);
            Rect view = new Rect(0f, 0f, outR.width - 18f, viewHeight);
            Widgets.BeginScrollView(outR, ref scroll, view);
            var l = new Listing_Standard();
            l.Begin(view);
            try { Contents(l); }
            finally
            {
                viewHeight = Mathf.Max(200f, l.CurHeight + 20f);
                l.End();
                Widgets.EndScrollView();
            }
        }

        private void Contents(Listing_Standard l)
        {
            Hediff_Gate g = Gate;

            // ── strength ──
            l.Label("<b>Strength</b>");
            Rect row = l.GetRect(30f);
            float w = row.width / 5f;
            for (int apt = 0; apt <= 4; apt++)
            {
                int a = apt;
                bool cur = apt == 0 ? g == null : g != null && g.aptitude == apt;
                Rect b = new Rect(row.x + w * apt, row.y, w - 4f, row.height);
                if (cur) Widgets.DrawHighlightSelected(b);
                if (Widgets.ButtonText(b, ManaUtility.AptitudeKeys[apt].Translate()))
                    SetAptitude(a);
            }
            if (g == null)
            {
                l.Gap();
                l.Label("No Gate. Pick a strength above to give one.");
                return;
            }
            l.Label($"Capacity {g.Capacity:0.#}, regen {g.RegenPerDay:0.#}/day, spirit slots {g.SpiritSlots}");
            l.GapLine();

            // ── elements and practice ──
            l.Label("<b>Elements (affinities)</b>  and practice (300 unlocks El, 1200 Ul, if the strength allows that tier)");
            foreach (ManaElement e in MagicArts.Six)
            {
                Rect r = l.GetRect(26f);
                bool has = g.elements.Contains(e), was = has;
                GUI.color = ManaUtility.ColorOf(e);
                Widgets.CheckboxLabeled(new Rect(r.x, r.y, 150f, r.height), ManaUtility.Label(e), ref has);
                GUI.color = Color.white;
                if (has != was)
                {
                    if (has) g.elements.Add(e); else g.elements.Remove(e);
                    Refresh(g);
                }
                if (has)
                {
                    float p = g.Practice(e);
                    float np = Widgets.HorizontalSlider(new Rect(r.x + 160f, r.y + 6f, r.width - 230f, r.height), p, 0f, 2000f, true, null, null, null, 50f);
                    Widgets.Label(new Rect(r.xMax - 64f, r.y, 64f, r.height), np.ToString("0"));
                    if (Mathf.Abs(np - p) > 0.5f) { g.practice[e] = np; Refresh(g); }
                }
            }
            l.GapLine();

            // ── quirks ──
            l.Label("<b>Quirks</b>");
            foreach (GateQuirk q in System.Enum.GetValues(typeof(GateQuirk)))
            {
                bool has = g.Has(q), was = has;
                l.CheckboxLabeled(q.ToString(), ref has);
                if (has != was) { if (has) g.quirks.Add(q); else g.quirks.Remove(q); Refresh(g); }
            }
            l.GapLine();

            // ── damage ──
            l.Label($"<b>Damage</b>: {g.damage.ToStringPercent()}");
            g.damage = l.Slider(g.damage, 0f, 0.99f);
            bool broken = g.broken;
            l.CheckboxLabeled("Broken", ref broken);
            if (broken != g.broken) { if (broken) g.Break(); else { g.broken = false; } Refresh(g); }
            l.GapLine();

            // ── spirits ──
            l.Label("<b>Spirits</b>  (quasi-spirit / full contract)");
            foreach (ManaElement e in MagicArts.Six)
            {
                Rect r = l.GetRect(26f);
                bool quasi = g.spirits.Contains(e), full = g.fullSpirits.Contains(e);
                bool q0 = quasi, f0 = full;
                GUI.color = ManaUtility.ColorOf(e);
                Widgets.Label(new Rect(r.x, r.y, 120f, r.height), ManaUtility.Label(e));
                GUI.color = Color.white;
                Widgets.CheckboxLabeled(new Rect(r.x + 130f, r.y, 140f, r.height), "quasi", ref quasi);
                Widgets.CheckboxLabeled(new Rect(r.x + 290f, r.y, 140f, r.height), "full", ref full);
                if (full && !quasi) quasi = true;
                if (quasi != q0) { if (quasi) g.spirits.Add(e); else { g.spirits.Remove(e); g.fullSpirits.Remove(e); } }
                if (full != f0) { if (full) { if (!g.fullSpirits.Contains(e)) g.fullSpirits.Add(e); } else g.fullSpirits.Remove(e); }
                if (quasi != q0 || full != f0) { Spirits.Sync(pawn); Refresh(g); }
            }
            l.GapLine();

            // ── quick actions ──
            Rect qa = l.GetRect(30f);
            float bw = qa.width / 3f;
            if (Widgets.ButtonText(new Rect(qa.x, qa.y, bw - 4f, qa.height), "Fill mana") && g.Need != null) g.Need.CurLevel = g.Need.MaxLevel;
            if (Widgets.ButtonText(new Rect(qa.x + bw, qa.y, bw - 4f, qa.height), "Clear quirks")) { g.quirks.Clear(); Refresh(g); }
            if (Widgets.ButtonText(new Rect(qa.x + bw * 2, qa.y, bw - 4f, qa.height), "Remove Gate")) SetAptitude(0);
        }

        private void SetAptitude(int apt)
        {
            Hediff_Gate g = Gate;
            if (apt == 0)
            {
                if (g != null) { pawn.health.RemoveHediff(g); pawn.needs?.AddOrRemoveNeedsAsAppropriate(); }
                foreach (AbilityDef d in DefDatabase<AbilityDef>.AllDefsListForReading.Where(d => d.HasModExtension<SpellInfo>()))
                    if (pawn.abilities?.GetAbility(d, true) != null) pawn.abilities.RemoveAbility(d);
                QuasiSpiritRenderer.Dirty();
                return;
            }
            if (g == null)
            {
                // A fresh Gate keeps the random element it rolls; strength, quirks and the rest are then set here.
                Progression.Dev(() => ManaUtility.MakeCaster(pawn, apt));
                g = Gate;
                if (g == null) { Messages.Message("This pawn can't have a Gate.", MessageTypeDefOf.RejectInput, false); return; }
                g.quirks.Clear();
            }
            g.aptitude = apt;
            if (g.Need != null) g.Need.CurLevel = Mathf.Min(g.Need.CurLevel, g.Need.MaxLevel);
            Refresh(g);
        }
    }
}
