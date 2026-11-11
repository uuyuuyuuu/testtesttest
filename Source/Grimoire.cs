using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    /// <summary>
    /// The progression screen, made to look like a page from a grimoire rather than a menu: aged parchment, ink
    /// lines, bookmark ribbons for each tree (an element's colour, a sin's colour), and wax seals for what's learned.
    /// An open seal is an inked ring; a sealed one is pressed wax; a faint pencil ring is out of reach.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class GrimoireTex
    {
        public static readonly Texture2D Parchment = ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/Parchment");
        public static readonly Texture2D Seal = ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/Seal");
        public static readonly Texture2D Ring = ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/Ring");
        public static readonly Texture2D Ribbon = ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/Ribbon");
        public static readonly Texture2D Flourish = ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/Flourish");
        public static readonly Texture2D White = SolidColorMaterials.NewSolidColorTexture(Color.white);
        public static readonly Color Ink = new Color(0.22f, 0.15f, 0.09f);
        public static readonly Color FadedInk = new Color(0.22f, 0.15f, 0.09f, 0.35f);
        public static readonly Color Leather = new Color(0.24f, 0.13f, 0.09f);
    }

    public class Window_Grimoire : Window
    {
        private readonly Pawn pawn;
        private int tab;
        private bool loadoutPage;
        private Vector2 loadoutScroll;
        private List<ProgTree> trees;
        private int builtFrame = -999;

        private const float RibbonW = 176f;
        private const float HeaderH = 104f;

        public Window_Grimoire(Pawn p)
        {
            pawn = p;
            doCloseX = true;
            draggable = true;
            forcePause = false;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            preventCameraMotion = false;
            onlyOneOfTypeAllowed = true;
        }

        public override Vector2 InitialSize => new Vector2(1080f, 730f);

        private void Rebuild()
        {
            trees = Progression.TreesFor(pawn);
            builtFrame = Time.frameCount;
            if (tab >= trees.Count) tab = 0;
            if (trees.Count == 0) loadoutPage = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (pawn == null || pawn.Destroyed) { Close(); return; }
            if (trees == null || Time.frameCount - builtFrame > 90) Rebuild();
            Text.Anchor = TextAnchor.UpperLeft;
            Rect page = new Rect(inRect.x + RibbonW - 14f, inRect.y, inRect.width - RibbonW + 14f, inRect.height);
            DrawPage(page);
            DrawRibbons(new Rect(inRect.x, inRect.y + 18f, RibbonW, inRect.height - 18f), page);
            if (loadoutPage || !RZMod.Settings.progression)
            {
                DrawLoadout(new Rect(page.x + 34f, page.y + 18f, page.width - 68f, page.height - 36f));
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
                return;
            }
            if (trees.Count == 0)
            {
                InkLabel(new Rect(page.x + 40f, page.y + 140f, page.width - 80f, 60f), "RZ_GrimoireEmpty".Translate(), GameFont.Medium, TextAnchor.MiddleCenter, GrimoireTex.Ink);
                return;
            }
            ProgTree tree = trees[tab];
            DrawHeader(new Rect(page.x + 34f, page.y + 18f, page.width - 68f, HeaderH), tree);
            DrawTree(new Rect(page.x + 30f, page.y + HeaderH + 34f, page.width - 60f, page.height - HeaderH - 70f), tree);
            InkLabel(new Rect(page.x + 34f, page.yMax - 30f, page.width - 68f, 22f), "RZ_GrimoireHint".Translate(), GameFont.Tiny, TextAnchor.MiddleCenter, GrimoireTex.FadedInk);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
        }

        // ───── The page ─────

        private static void DrawPage(Rect page)
        {
            GUI.color = GrimoireTex.Leather;
            GUI.DrawTexture(page.ExpandedBy(4f), GrimoireTex.White);
            GUI.color = Color.white;
            GUI.DrawTexture(page, GrimoireTex.Parchment, ScaleMode.StretchToFill);
            // A ruled margin, as in a ledger.
            GUI.color = new Color(0.55f, 0.22f, 0.18f, 0.35f);
            GUI.DrawTexture(new Rect(page.x + 22f, page.y, 1.5f, page.height), GrimoireTex.White);
            GUI.color = Color.white;
        }

        private void DrawRibbons(Rect r, Rect page)
        {
            float y = r.y;
            // The first ribbon: what this person carries.
            y = Group(r, y, "RZ_GrimoireSatchel".Translate());
            {
                bool sel = loadoutPage || !RZMod.Settings.progression;
                Color lc = new Color(0.36f, 0.3f, 0.22f);
                float w = sel ? r.width + 6f : r.width - 18f;
                Rect rib = new Rect(r.x + (sel ? 0f : 18f), y, w, 34f);
                GUI.color = sel ? lc : Color.Lerp(lc, new Color(0.18f, 0.14f, 0.12f), 0.45f);
                GUI.DrawTexture(rib, GrimoireTex.Ribbon, ScaleMode.StretchToFill);
                GUI.color = new Color(0.98f, 0.95f, 0.88f);
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(rib.x + 12f, rib.y, rib.width - 30f, rib.height), "RZ_GrimoireCarried".Translate().Truncate(rib.width - 34f));
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                if (Widgets.ButtonInvisible(rib) && !loadoutPage) { loadoutPage = true; SoundDefOf.PageChange.PlayOneShotOnCamera(); }
                y += 46f;
            }
            if (!RZMod.Settings.progression) return;
            bool authHeader = false, magicHeader = false, martialHeader = false;
            for (int i = 0; i < trees.Count; i++)
            {
                ProgTree t = trees[i];
                bool auth = t.kind == TreeKind.Authority, martial = t.kind == TreeKind.Martial;
                if (martial && !martialHeader) { martialHeader = true; y += 8f; y = Group(r, y, "RZ_GrimoireMartial".Translate()); }
                else if (!auth && !martial && !magicHeader) { magicHeader = true; y = Group(r, y, "RZ_GrimoireMagic".Translate()); }
                if (auth && !authHeader) { authHeader = true; y += 8f; y = Group(r, y, "RZ_GrimoireAuthorities".Translate()); }
                bool sel = i == tab && !loadoutPage;
                float w = sel ? r.width + 6f : r.width - 18f;
                Rect rib = new Rect(r.x + (sel ? 0f : 18f), y, w, 34f);
                GUI.color = sel ? t.color : Color.Lerp(t.color, new Color(0.18f, 0.14f, 0.12f), 0.45f);
                GUI.DrawTexture(rib, GrimoireTex.Ribbon, ScaleMode.StretchToFill);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = Luminance(t.color) > 0.6f && sel ? new Color(0.12f, 0.08f, 0.05f) : new Color(0.98f, 0.95f, 0.88f);
                Widgets.Label(new Rect(rib.x + 12f, rib.y, rib.width - 30f, rib.height), t.label.Truncate(rib.width - 34f));
                GUI.color = Color.white;
                int pts = PointsOn(t);
                if (pts > 0)
                {
                    Rect dot = new Rect(rib.xMax - 30f, rib.y + 7f, 20f, 20f);
                    GUI.color = new Color(0.75f, 0.12f, 0.1f);
                    GUI.DrawTexture(dot, GrimoireTex.Seal);
                    GUI.color = Color.white;
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(dot, pts.ToString());
                }
                Text.Anchor = TextAnchor.UpperLeft;
                if (Widgets.ButtonInvisible(rib) && (!sel || loadoutPage)) { tab = i; loadoutPage = false; SoundDefOf.PageChange.PlayOneShotOnCamera(); }
                y += 38f;
            }
        }

        private static float Group(Rect r, float y, string label)
        {
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.LowerLeft;
            GUI.color = new Color(0.85f, 0.8f, 0.7f, 0.85f);
            Widgets.Label(new Rect(r.x + 6f, y, r.width, 20f), label.ToUpperInvariant());
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return y + 22f;
        }

        private int PointsOn(ProgTree t)
        {
            Hediff_Progress h = Progression.Of(pawn, false);
            if (h == null) return 0;
            if (t.kind == TreeKind.Authority) return h.AuthPoints(t.factor.def);
            if (t.kind == TreeKind.Martial) return t.nodes.Any(n => !Progression.MartialKnown(pawn, n.ability)) ? h.MartialPoints : 0;
            return t.kind == TreeKind.Gate ? h.ManaPoints : 0;
        }

        // ───── Header: whose book, how deep the Gate, what's left to spend ─────

        private void DrawHeader(Rect r, ProgTree tree)
        {
            Hediff_Progress h = Progression.Of(pawn, true);
            InkLabel(new Rect(r.x, r.y, r.width * 0.55f, 34f), pawn.LabelShortCap + " — " + tree.label, GameFont.Medium, TextAnchor.UpperLeft, GrimoireTex.Ink);
            string sub;
            Hediff_Gate g = ManaUtility.GateOf(pawn);
            if (tree.kind == TreeKind.Authority) sub = tree.factor.def.LabelCap + " · " + (tree.factor.Sin?.LabelCap ?? "");
            else if (tree.kind == TreeKind.Martial) sub = "RZ_MartialLine".Translate();
            else sub = g == null ? "" : "RZ_GrimoireGateLine".Translate(ManaUtility.AptitudeKeys[Mathf.Clamp(g.aptitude, 0, 4)].Translate(), string.Join(" · ", g.elements.Select(ManaUtility.Label)), g.Capacity.ToString("0.00"), g.RegenPerDay.ToString("0.0"));
            InkLabel(new Rect(r.x, r.y + 34f, r.width * 0.6f, 40f), sub, GameFont.Small, TextAnchor.UpperLeft, new Color(0.3f, 0.22f, 0.15f));
            // Level, as a vial of ink filling up.
            Rect right = new Rect(r.x + r.width * 0.6f, r.y, r.width * 0.4f, r.height);
            int lvl, pts; float xp, need; string what;
            if (tree.kind == TreeKind.Martial)
            {
                SkillRecord sk = pawn.skills?.GetSkill(SkillDefOf.Melee);
                lvl = sk?.Level ?? 0; xp = sk?.xpSinceLastLevel ?? 0f; need = sk?.XpRequiredForLevelUp ?? 1f; pts = h.MartialPoints;
                what = "RZ_MeleeLevelLabel".Translate(lvl);
            }
            else if (tree.kind == TreeKind.Authority)
            {
                GeneDef gd = tree.factor.def;
                lvl = h.AuthLevel(gd); xp = h.AuthXp(gd); need = Hediff_Progress.AuthXpFor(lvl); pts = h.AuthPoints(gd);
                what = "RZ_AuthLevelLabel".Translate(lvl);
            }
            else
            {
                lvl = h.manaLevel; xp = h.manaXp; need = Hediff_Progress.ManaXpFor(lvl); pts = h.ManaPoints;
                what = "RZ_ManaLevelLabel".Translate(lvl);
            }
            InkLabel(new Rect(right.x, right.y + 2f, right.width, 26f), what, GameFont.Medium, TextAnchor.UpperRight, GrimoireTex.Ink);
            Rect bar = new Rect(right.x + 20f, right.y + 34f, right.width - 20f, 14f);
            GUI.color = new Color(0.22f, 0.15f, 0.09f, 0.18f);
            GUI.DrawTexture(bar, GrimoireTex.White);
            GUI.color = tree.color * new Color(0.75f, 0.75f, 0.75f, 1f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(xp / need), bar.height), GrimoireTex.White);
            GUI.color = GrimoireTex.Ink;
            Widgets.DrawBox(bar, 1);
            for (int k = 1; k < 7; k++) GUI.DrawTexture(new Rect(bar.x + bar.width * k / 7f, bar.yMax - 4f, 1f, 4f), GrimoireTex.White);
            GUI.color = Color.white;
            InkLabel(new Rect(right.x, bar.yMax + 2f, right.width, 20f), $"{Mathf.FloorToInt(xp)} / {Mathf.FloorToInt(need)}", GameFont.Tiny, TextAnchor.UpperRight, new Color(0.3f, 0.22f, 0.15f));
            string ptsKey = tree.kind == TreeKind.Authority ? "RZ_AuthPointsLeft" : tree.kind == TreeKind.Martial ? "RZ_MartialPointsLeft" : "RZ_ManaPointsLeft";
            InkLabel(new Rect(right.x, bar.yMax + 20f, right.width, 26f), ptsKey.Translate(pts), GameFont.Small, TextAnchor.UpperRight, pts > 0 ? new Color(0.55f, 0.1f, 0.08f) : GrimoireTex.Ink);
            // A flourish under the header.
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(r.x + r.width * 0.25f, r.yMax + 2f, r.width * 0.5f, 22f), GrimoireTex.Flourish, ScaleMode.StretchToFill);
            GUI.color = Color.white;
        }

        // ───── The tree ─────

        private void DrawTree(Rect r, ProgTree tree)
        {
            var tiers = tree.nodes.Select(n => n.tier).Distinct().OrderBy(t => t).ToList();
            if (tiers.Count == 0) return;
            float colW = r.width / tiers.Count;
            int maxRows = tiers.Max(t => tree.nodes.Count(n => n.tier == t));
            int subCols = maxRows > 6 ? 2 : 1;
            int rows = Mathf.CeilToInt(maxRows / (float)subCols);
            float size = Mathf.Clamp(Mathf.Min((r.height - 36f) / rows - 30f, colW / subCols - 34f), 40f, 64f);
            var pos = new Dictionary<ProgNode, Vector2>();
            for (int ci = 0; ci < tiers.Count; ci++)
            {
                int t = tiers[ci];
                float cx = r.x + colW * (ci + 0.5f);
                string lab = t < tree.tierLabels.Count ? tree.tierLabels[t] : (t + 1).ToString();
                InkLabel(new Rect(cx - colW / 2f, r.y, colW, 22f), lab, GameFont.Small, TextAnchor.MiddleCenter, new Color(0.45f, 0.18f, 0.12f));
                var col = tree.nodes.Where(n => n.tier == t).ToList();
                int perSub = Mathf.CeilToInt(col.Count / (float)subCols);
                for (int i = 0; i < col.Count; i++)
                {
                    int sc = subCols == 1 ? 0 : i / perSub, row = subCols == 1 ? i : i % perSub;
                    int inThis = subCols == 1 ? col.Count : Mathf.Min(perSub, col.Count - sc * perSub);
                    float x = subCols == 1 ? cx : cx + (sc - 0.5f) * (colW / 2f);
                    float span = (r.height - 30f) / Mathf.Max(1, inThis);
                    float y = r.y + 30f + span * (row + 0.5f);
                    pos[col[i]] = new Vector2(x, y);
                }
            }
            // Ink lines: each rank hangs from a knot after the rank before it.
            for (int ci = 1; ci < tiers.Count; ci++)
            {
                var prev = tree.nodes.Where(n => n.tier == tiers[ci - 1]).ToList();
                var cur = tree.nodes.Where(n => n.tier == tiers[ci]).ToList();
                float knotX = r.x + colW * ci;
                float knotY = prev.Average(n => pos[n].y);
                bool reached = prev.Any(n => Progression.StateOf(pawn, tree, n, out _) == Progression.NodeState.Learned);
                Color lc = reached ? new Color(0.22f, 0.15f, 0.09f, 0.75f) : GrimoireTex.FadedInk;
                foreach (ProgNode n in prev) Widgets.DrawLine(pos[n] + new Vector2(size / 2f, 0f), new Vector2(knotX, knotY), lc, reached ? 2f : 1f);
                foreach (ProgNode n in cur) Widgets.DrawLine(new Vector2(knotX, knotY), pos[n] - new Vector2(size / 2f, 0f), lc, reached ? 2f : 1f);
                GUI.color = lc;
                GUI.DrawTexture(new Rect(knotX - 4f, knotY - 4f, 8f, 8f), GrimoireTex.Seal);
                GUI.color = Color.white;
            }
            foreach (ProgNode n in tree.nodes) DrawNode(tree, n, pos[n], size);
        }

        private void DrawNode(ProgTree tree, ProgNode n, Vector2 c, float size)
        {
            Rect seal = new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
            var st = Progression.StateOf(pawn, tree, n, out string reason);
            bool over = Mouse.IsOver(seal);
            Rect icon = seal.ContractedBy(size * 0.2f);
            switch (st)
            {
                case Progression.NodeState.Learned:
                    GUI.color = tree.color * new Color(0.85f, 0.85f, 0.85f, 1f);
                    GUI.DrawTexture(seal, GrimoireTex.Seal);
                    GUI.color = Color.white;
                    if (n.Icon != null) GUI.DrawTexture(icon, n.Icon);
                    break;
                case Progression.NodeState.Open:
                    float pulse = 0.6f + 0.4f * Mathf.Sin(Time.realtimeSinceStartup * 3f);
                    GUI.color = new Color(tree.color.r, tree.color.g, tree.color.b, 0.25f * pulse);
                    GUI.DrawTexture(seal.ExpandedBy(6f), GrimoireTex.Seal);
                    GUI.color = GrimoireTex.Ink;
                    GUI.DrawTexture(seal, GrimoireTex.Ring);
                    GUI.color = Color.white;
                    if (n.Icon != null) GUI.DrawTexture(icon, n.Icon);
                    break;
                default:
                    GUI.color = GrimoireTex.FadedInk;
                    GUI.DrawTexture(seal, GrimoireTex.Ring);
                    GUI.color = new Color(1f, 1f, 1f, 0.28f);
                    if (n.Icon != null) GUI.DrawTexture(icon, n.Icon);
                    break;
            }
            GUI.color = Color.white;
            // Cost, as a small wax drop.
            if (st != Progression.NodeState.Learned && n.cost > 0)
            {
                Rect drop = new Rect(seal.xMax - 14f, seal.y - 4f, 18f, 18f);
                GUI.color = st == Progression.NodeState.Open ? new Color(0.7f, 0.12f, 0.1f) : new Color(0.5f, 0.42f, 0.36f, 0.7f);
                GUI.DrawTexture(drop, GrimoireTex.Seal);
                GUI.color = Color.white;
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(drop, n.cost.ToString());
                Text.Anchor = TextAnchor.UpperLeft;
            }
            if (over) { GUI.color = new Color(1f, 1f, 1f, 0.15f); GUI.DrawTexture(seal, GrimoireTex.Seal); GUI.color = Color.white; }
            InkLabel(new Rect(c.x - 62f, seal.yMax + 1f, 124f, 30f), n.Label, GameFont.Tiny, TextAnchor.UpperCenter, st == Progression.NodeState.Locked ? GrimoireTex.FadedInk : GrimoireTex.Ink);
            string tip = n.Label.Colorize(tree.color) + "\n\n" + n.Desc;
            if (st == Progression.NodeState.Learned) tip += "\n\n" + (n.starter ? "RZ_NodeInnate" : "RZ_NodeLearned").Translate();
            else if (st == Progression.NodeState.Open) tip += "\n\n" + "RZ_NodeOpen".Translate(n.cost).Colorize(ColoredText.SubtleGrayColor);
            else if (!reason.NullOrEmpty()) tip += "\n\n" + reason.Colorize(ColorLibrary.RedReadable);
            TooltipHandler.TipRegion(seal, tip);
            if (st == Progression.NodeState.Open && Widgets.ButtonInvisible(seal))
            {
                if (Progression.Learn(pawn, tree, n)) { SoundDefOf.Tick_High.PlayOneShotOnCamera(); builtFrame = -999; }
            }
        }

        // ───── The satchel: what's carried, what's set aside, what's raised on its own ─────

        private void DrawLoadout(Rect r)
        {
            Loadout l = Loadouts.Of(pawn, true);
            InkLabel(new Rect(r.x, r.y, r.width, 34f), "RZ_LoadoutTitle".Translate(pawn.LabelShortCap), GameFont.Medium, TextAnchor.UpperLeft, GrimoireTex.Ink);
            InkLabel(new Rect(r.x, r.y + 34f, r.width, 40f), "RZ_LoadoutSub".Translate(), GameFont.Small, TextAnchor.UpperLeft, new Color(0.3f, 0.22f, 0.15f));
            List<Ability> all = (pawn.abilities?.AllAbilitiesForReading ?? new List<Ability>()).Where(a => Loadouts.InSatchel(a.def)).ToList();
            float y = r.y + 78f;
            // Whole-book choices, as inked links.
            float x = r.x;
            if (InkLink(ref x, y, "RZ_LoadoutCarryAll".Translate())) { l.hidden.Clear(); SoundDefOf.Tick_High.PlayOneShotOnCamera(); }
            if (InkLink(ref x, y, "RZ_LoadoutSetAllAside".Translate())) { foreach (Ability a in all) if (!l.hidden.Contains(a.def)) l.hidden.Add(a.def); SoundDefOf.Tick_Low.PlayOneShotOnCamera(); }
            if (InkLink(ref x, y, "RZ_LoadoutHideDP".Translate()))
            {
                foreach (Ability a in all) if (Loadouts.KindOf(pawn, a.def) == AbilityKind.DivineProtection && !l.hidden.Contains(a.def)) l.hidden.Add(a.def);
                SoundDefOf.Tick_Low.PlayOneShotOnCamera();
            }
            if (InkLink(ref x, y, "RZ_LoadoutShowDP".Translate()))
            {
                l.hidden.RemoveAll(d => Loadouts.KindOf(pawn, d) == AbilityKind.DivineProtection);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
            y += 30f;
            InkTick(new Rect(r.x, y, r.width * 0.5f, 26f), "RZ_LoadoutAutoBuff".Translate(), ref l.autoBuff, "RZ_LoadoutAutoBuffDesc".Translate());
            InkTick(new Rect(r.x + r.width * 0.5f, y, r.width * 0.5f, 26f), "RZ_LoadoutAutocast".Translate(), ref l.autocast, "RZ_LoadoutAutocastDesc".Translate());
            y += 34f;
            GUI.color = GrimoireTex.FadedInk;
            GUI.DrawTexture(new Rect(r.x, y, r.width, 1f), GrimoireTex.White);
            GUI.color = Color.white;
            y += 8f;
            Rect outer = new Rect(r.x, y, r.width, r.yMax - y);
            if (all.Count == 0)
            {
                InkLabel(outer, "RZ_LoadoutNone".Translate(), GameFont.Small, TextAnchor.UpperCenter, GrimoireTex.FadedInk);
                return;
            }
            var groups = all.GroupBy(a => Loadouts.KindOf(pawn, a.def)).OrderBy(g => (int)g.Key).ToList();
            const float rowH = 34f;
            float colW = (outer.width - 20f) / 2f;
            float viewH = 0f;
            foreach (var g in groups) viewH += 30f + Mathf.Ceil(g.Count() / 2f) * rowH + 8f;
            Rect view = new Rect(0f, 0f, outer.width - 16f, viewH);
            Widgets.BeginScrollView(outer, ref loadoutScroll, view);
            float vy = 0f;
            foreach (var g in groups)
            {
                InkLabel(new Rect(0f, vy, view.width, 26f), ("RZ_AbilityKind_" + g.Key).Translate().ToString().ToUpperInvariant(), GameFont.Small, TextAnchor.LowerLeft, new Color(0.45f, 0.18f, 0.12f));
                vy += 30f;
                int k = 0;
                foreach (Ability a in g.OrderBy(a => a.def.label))
                {
                    Rect row = new Rect((k % 2) * (colW + 10f), vy + (k / 2) * rowH, colW, rowH - 4f);
                    DrawLoadoutRow(row, a, l);
                    k++;
                }
                vy += Mathf.Ceil(k / 2f) * rowH + 8f;
            }
            Widgets.EndScrollView();
        }

        private void DrawLoadoutRow(Rect row, Ability a, Loadout l)
        {
            bool carried = !l.hidden.Contains(a.def);
            Rect box = new Rect(row.x, row.y + 7f, 16f, 16f);
            InkBox(box, carried);
            Rect icon = new Rect(box.xMax + 6f, row.y + 1f, 28f, 28f);
            GUI.color = carried ? Color.white : new Color(1f, 1f, 1f, 0.3f);
            if (a.def.uiIcon != null) GUI.DrawTexture(icon, a.def.uiIcon);
            GUI.color = Color.white;
            bool buff = Loadouts.IsBuff(a.def);
            float labelW = row.width - (icon.xMax - row.x) - (buff ? 52f : 6f);
            InkLabel(new Rect(icon.xMax + 6f, row.y + 6f, labelW, 22f), a.def.LabelCap.ToString().Truncate(labelW), GameFont.Small, TextAnchor.UpperLeft, carried ? GrimoireTex.Ink : GrimoireTex.FadedInk);
            Rect hit = new Rect(row.x, row.y, row.width - (buff ? 52f : 0f), row.height);
            TooltipHandler.TipRegion(hit, a.def.LabelCap.Colorize(ColoredText.TipSectionTitleColor) + "\n\n" + a.def.description + "\n\n" + (carried ? "RZ_LoadoutClickAside" : "RZ_LoadoutClickCarry").Translate().Colorize(ColoredText.SubtleGrayColor));
            if (Widgets.ButtonInvisible(hit))
            {
                Loadouts.SetHidden(pawn, a.def, carried);
                (carried ? SoundDefOf.Tick_Low : SoundDefOf.Tick_High).PlayOneShotOnCamera();
            }
            if (!buff) return;
            // The little wax drop on the right: raised on its own in a fight, or not.
            bool auto = !l.noAuto.Contains(a.def);
            Rect drop = new Rect(row.xMax - 46f, row.y + 4f, 22f, 22f);
            GUI.color = auto && l.autoBuff ? new Color(0.75f, 0.16f, 0.1f) : new Color(0.5f, 0.42f, 0.36f, 0.45f);
            GUI.DrawTexture(drop, GrimoireTex.Seal);
            GUI.color = Color.white;
            InkLabel(new Rect(drop.xMax + 2f, row.y + 6f, 26f, 22f), "RZ_LoadoutAutoShort".Translate(), GameFont.Tiny, TextAnchor.UpperLeft, auto ? GrimoireTex.Ink : GrimoireTex.FadedInk);
            Rect dropHit = new Rect(drop.x, row.y, 48f, row.height);
            TooltipHandler.TipRegion(dropHit, (auto ? "RZ_LoadoutAutoOn" : "RZ_LoadoutAutoOff").Translate());
            if (Widgets.ButtonInvisible(dropHit))
            {
                if (auto) l.noAuto.Add(a.def); else l.noAuto.Remove(a.def);
                SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
            }
        }

        /// <summary>An inked square, crossed through when ticked: the way a reader marks a page.</summary>
        private static void InkBox(Rect box, bool on)
        {
            GUI.color = GrimoireTex.Ink;
            Widgets.DrawBox(box, 1);
            GUI.color = Color.white;
            if (!on) return;
            Widgets.DrawLine(new Vector2(box.x + 3f, box.y + 8f), new Vector2(box.x + 7f, box.yMax - 3f), GrimoireTex.Ink, 2f);
            Widgets.DrawLine(new Vector2(box.x + 7f, box.yMax - 3f), new Vector2(box.xMax + 2f, box.y - 2f), GrimoireTex.Ink, 2f);
        }

        private static void InkTick(Rect r, string label, ref bool value, string tip)
        {
            InkBox(new Rect(r.x, r.y + 5f, 16f, 16f), value);
            InkLabel(new Rect(r.x + 24f, r.y + 2f, r.width - 28f, r.height), label, GameFont.Small, TextAnchor.UpperLeft, GrimoireTex.Ink);
            TooltipHandler.TipRegion(r, tip);
            if (Widgets.ButtonInvisible(r)) { value = !value; SoundDefOf.Tick_Tiny.PlayOneShotOnCamera(); }
        }

        /// <summary>A margin note you can click: underlined ink, reddening under the cursor.</summary>
        private static bool InkLink(ref float x, float y, string label)
        {
            Text.Font = GameFont.Small;
            float w = Text.CalcSize(label).x;
            Rect r = new Rect(x, y, w, 24f);
            bool over = Mouse.IsOver(r);
            Color c = over ? new Color(0.6f, 0.12f, 0.08f) : GrimoireTex.Ink;
            InkLabel(r, label, GameFont.Small, TextAnchor.UpperLeft, c);
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y + 20f, w, 1f), GrimoireTex.White);
            GUI.color = Color.white;
            x += w + 22f;
            return Widgets.ButtonInvisible(r);
        }

        // ───── Helpers ─────

        private static void InkLabel(Rect r, string text, GameFont font, TextAnchor anchor, Color col)
        {
            Text.Font = font;
            Text.Anchor = anchor;
            GUI.color = col;
            Widgets.Label(r, text);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static float Luminance(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
    }
}
