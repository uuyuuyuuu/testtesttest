using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    [StaticConstructorOnStartup]
    public static class DeadBookArt
    {
        public static readonly Texture2D Cover = ContentFinder<Texture2D>.Get("ReZero/UI/DeadBook/Cover");
        public static readonly Texture2D CoverInside = ContentFinder<Texture2D>.Get("ReZero/UI/DeadBook/CoverInside");
        public static readonly Texture2D Page = ContentFinder<Texture2D>.Get("ReZero/UI/DeadBook/Page");
        public static readonly Texture2D Letters = ContentFinder<Texture2D>.Get("ReZero/UI/DeadBook/Letters");
        public static readonly Texture2D Drips = ContentFinder<Texture2D>.Get("ReZero/UI/DeadBook/Drips");
        public static readonly Texture2D Glow = ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Glow");
        public static readonly SoundDef Sound = DefDatabase<SoundDef>.GetNamedSilentFail("RZ_Sfx_BookOfTheDead");

        public static readonly Color Ink = new Color(0.93f, 0.94f, 1f), Faint = new Color(0.7f, 0.72f, 0.82f), Violet = new Color(0.62f, 0.55f, 1f);
    }

    /// <summary>Living a Book of the Dead, on screen: the book opens, the world goes black, the letters on its pages
    /// glow white, the view falls into the page, and the reader, small and violet, falls in after it. Then the dead
    /// person's life opens as a page to read. Timed to the sound: it swells, and hits as the reader goes in.</summary>
    public class Window_DeadBookCinematic : Window
    {
        private const float Hit = 6.3f, Done = 7.1f;

        private readonly Pawn reader;
        private readonly CompBookOfDead book;
        private float opened = -1f;
        private bool lifeOpened, camSet;
        private Vector3 camFrom, camTo;
        private float sizeFrom, sizeTo;

        public static void Begin(Pawn reader, CompBookOfDead book)
        {
            if (reader == null || book == null) return;
            if (!RZMod.Settings.bookCinematic || reader.MapHeld == null || reader.MapHeld != Find.CurrentMap)
            {
                Find.WindowStack.Add(new Window_LifeOfTheDead(book, reader));
                return;
            }
            Find.WindowStack.Add(new Window_DeadBookCinematic(reader, book));
        }

        public Window_DeadBookCinematic(Pawn reader, CompBookOfDead book)
        {
            this.reader = reader;
            this.book = book;
            layer = WindowLayer.Super;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnCancel = false;
            closeOnClickedOutside = false;
            doCloseX = false;
            preventCameraMotion = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;
        private float T => opened < 0f ? 0f : Time.realtimeSinceStartup - opened;
        private static float S(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        public override void PostOpen()
        {
            base.PostOpen();
            opened = Time.realtimeSinceStartup;
            DeadBookArt.Sound?.PlayOneShotOnCamera();
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            float t = T;
            // A moment on the reader first, as the world starts to go.
            if (!camSet)
            {
                camSet = true;
                CameraDriver cam = Find.CameraDriver;
                if (cam != null && reader.Spawned)
                {
                    camFrom = Traverse.Create(cam).Field("rootPos").GetValue<Vector3>();
                    sizeFrom = cam.RootSize;
                    camTo = reader.DrawPos; camTo.y = camFrom.y;
                    sizeTo = Mathf.Max(cam.config?.sizeRange.min ?? 11f, Mathf.Min(sizeFrom, 14f) * 0.75f);
                }
            }
            if (t < 1.2f && sizeFrom > 0f) Find.CameraDriver?.SetRootPosAndSize(Vector3.Lerp(camFrom, camTo, S(t / 1.1f)), Mathf.Lerp(sizeFrom, sizeTo, S(t / 1.1f)));
            if (t >= Hit + 0.15f && !lifeOpened) { lifeOpened = true; Find.WindowStack.Add(new Window_LifeOfTheDead(book, reader)); }
            if (t >= Done) Close(false);
        }

        public override void DoWindowContents(Rect inRect)
        {
            float t = T;
            // Skip: straight to the life.
            if (Event.current.type == EventType.MouseDown || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape))
            {
                Event.current.Use();
                if (opened > 0f && t < Hit) opened = Time.realtimeSinceStartup - Hit;
            }
            float sw = inRect.width, sh = inRect.height;
            // The world goes black.
            Widgets.DrawBoxSolid(inRect, new Color(0f, 0f, 0f, S((t - 0.45f) / 0.9f)));

            // The book: an open spread, the view falling into its right-hand page.
            float zoom = 1f + 4.2f * Mathf.Pow(S((t - 3.2f) / 1.9f), 2f);
            float bh = sh * 0.5f * zoom, bw = bh * 1.5f;
            Vector2 focus = new Vector2(sw * 0.5f, sh * 0.52f);
            // Zoom toward a point on the right page.
            Vector2 aim = new Vector2(bw * 0.25f, -bh * 0.02f) * S((t - 3.2f) / 1.9f);
            // Closed, the book sits in the middle; it slides over as the cover opens.
            float shut = 1f - S((t - 1.1f) / 0.9f);
            Rect spread = new Rect(focus.x - bw / 2f - aim.x - bw * 0.25f * shut, focus.y - bh / 2f - aim.y, bw, bh);
            float bookA = S((t - 0.7f) / 0.5f) * (1f - S((t - 5.4f) / 0.8f));
            if (bookA > 0.01f)
            {
                float spine = spread.center.x;
                Rect right = new Rect(spine, spread.y, bw / 2f, bh), left = new Rect(spread.x, spread.y, bw / 2f, bh);
                GUI.color = new Color(1f, 1f, 1f, bookA);
                // Pages underneath.
                float open = S((t - 1.1f) / 0.9f);
                GUI.DrawTexture(right, DeadBookArt.Page);
                if (open > 0.5f) { GUI.color = new Color(1f, 1f, 1f, bookA * S((open - 0.5f) * 2f)); GUI.DrawTextureWithTexCoords(left, DeadBookArt.Page, new Rect(1f, 0f, -1f, 1f)); }
                // The cover swings over on its spine, then a few pages flutter after it.
                Leaf(spine, right, DeadBookArt.Cover, DeadBookArt.CoverInside, open, bookA);
                for (int i = 0; i < 3; i++)
                {
                    float k = S((t - 2.0f - i * 0.16f) / 0.42f);
                    if (k > 0f && k < 1f) Leaf(spine, right, DeadBookArt.Page, DeadBookArt.Page, k, bookA);
                }
                // The letters light, line by line, top to bottom.
                float glow = S((t - 2.3f) / 1.0f);
                if (glow > 0f)
                {
                    foreach (Rect page in new[] { left, right })
                    {
                        Rect p = page.ContractedBy(page.width * 0.11f, page.height * 0.09f);
                        Rect lit = new Rect(p.x, p.y, p.width, p.height * glow);
                        GUI.color = new Color(1f, 1f, 1f, bookA);
                        GUI.DrawTextureWithTexCoords(lit, DeadBookArt.Letters, new Rect(page == left ? 0f : 0.5f, 1f - glow, 0.5f, glow));
                        GUI.color = new Color(0.85f, 0.9f, 1f, bookA * 0.25f * glow);
                        GUI.DrawTexture(p.ExpandedBy(p.width * 0.15f), DeadBookArt.Glow);
                    }
                }
            }
            // Deep in the page: the letters stand up round you like white columns, dripping light.
            float deep = S((t - 4.4f) / 0.9f) * (1f - S((t - Hit) / 0.25f));
            if (deep > 0f)
            {
                // Two copies side by side, slid along, so the columns drift past as you sink.
                float drift = Mathf.Repeat((t - 4.4f) * sw * 0.06f, sw * 1.2f);
                GUI.color = new Color(1f, 1f, 1f, deep * 0.9f);
                for (int k = -1; k <= 0; k++)
                {
                    GUI.DrawTexture(new Rect(drift + k * sw * 1.2f, -sh * 0.05f, sw * 1.2f, sh * 0.6f), DeadBookArt.Drips);
                    GUI.DrawTextureWithTexCoords(new Rect(-drift * 0.7f - k * sw * 1.2f - sw * 0.1f, sh * 0.48f, sw * 1.2f, sh * 0.56f), DeadBookArt.Drips, new Rect(0f, 1f, 1f, -1f));
                }
            }
            // The reader, gone small and violet, falling into the letters.
            float fall = Mathf.Clamp01((t - 3.7f) / (Hit - 3.7f));
            if (t > 3.7f && t < Hit + 0.1f)
            {
                float size = Mathf.Lerp(sh * 0.5f, sh * 0.07f, Mathf.Pow(fall, 0.8f));
                Vector2 at = new Vector2(Mathf.Lerp(sw * 0.5f, sw * 0.52f, fall), Mathf.Lerp(sh * 0.34f, sh * 0.62f, fall * fall));
                float a = S((t - 3.7f) / 0.4f);
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Lerp(-8f, 160f, fall * fall), at);
                Rect r = new Rect(at.x - size / 2f, at.y - size / 2f, size, size);
                GUI.color = new Color(0.9f, 0.92f, 1f, a * 0.55f);
                GUI.DrawTexture(r.ExpandedBy(size * 0.25f), DeadBookArt.Glow);
                Texture portrait = null;
                try { portrait = PortraitsCache.Get(reader, new Vector2(256f, 256f), Rot4.South, Vector3.zero, 1f, true, true, true, true, null, null, false, null); } catch { }
                if (portrait != null)
                {
                    GUI.color = new Color(DeadBookArt.Violet.r, DeadBookArt.Violet.g, DeadBookArt.Violet.b, a);
                    GUI.DrawTexture(r, portrait);
                }
                GUI.matrix = m;
            }
            // The hit: white, then the life.
            float flash = t < Hit ? S((t - (Hit - 0.12f)) / 0.12f) : 1f - S((t - Hit) / (Done - Hit));
            if (flash > 0f) Widgets.DrawBoxSolid(inRect, new Color(1f, 1f, 1f, flash));
            GUI.color = Color.white;
        }

        /// <summary>One leaf of the book turning over on the spine: front face while it's on the right, back face once
        /// it's past the spine.</summary>
        private static void Leaf(float spine, Rect right, Texture2D front, Texture2D back, float k, float alpha)
        {
            float c = Mathf.Cos(k * Mathf.PI);
            float w = right.width * Mathf.Abs(c);
            if (w < 1f) return;
            // Lift: the turning leaf darkens as it stands up.
            float shade = 0.55f + 0.45f * Mathf.Abs(c);
            GUI.color = new Color(shade, shade, shade, alpha);
            if (c > 0f) GUI.DrawTexture(new Rect(spine, right.y, w, right.height), front);
            else GUI.DrawTextureWithTexCoords(new Rect(spine - w, right.y, w, right.height), back, new Rect(1f, 0f, -1f, 1f));
        }
    }

    /// <summary>The life in the book, laid out as its own open spread: who they were, what they could do, who they
    /// loved and hated, how they ended, and the last of what happened to them.</summary>
    public class Window_LifeOfTheDead : Window
    {
        private readonly CompBookOfDead book;
        private readonly Pawn reader;
        private Vector2 scroll;
        private float opened = -1f;
        private readonly List<string> chronicle;

        public Window_LifeOfTheDead(CompBookOfDead book, Pawn reader)
        {
            this.book = book;
            this.reader = reader;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
            closeOnCancel = true;
            doCloseX = false;
            forcePause = true;
            chronicle = Chronicle(book?.dead);
        }

        public override Vector2 InitialSize => new Vector2(1000f, 660f);
        protected override float Margin => 0f;
        public override void PostOpen() { base.PostOpen(); opened = Time.realtimeSinceStartup; }

        private static List<string> Chronicle(Pawn d)
        {
            var lines = new List<(int age, string text)>();
            if (d == null) return new List<string>();
            try
            {
                foreach (LogEntry e in Find.PlayLog.AllEntries)
                    if (e.Concerns(d)) lines.Add((e.Age, e.ToGameStringFromPOV(d, false)));
                foreach (Battle b in Find.BattleLog.Battles)
                    foreach (LogEntry e in b.Entries)
                        if (e.Concerns(d)) lines.Add((e.Age, e.ToGameStringFromPOV(d, false)));
            }
            catch { }
            return lines.OrderBy(x => x.age).Take(14).Select(x => x.text.StripTags() + "  (" + x.age.ToStringTicksToPeriod() + " ago)").ToList();
        }

        public override void DoWindowContents(Rect inRect)
        {
            float a = Mathf.Clamp01((Time.realtimeSinceStartup - opened) / 0.5f);
            // The book itself: two black pages, a glow round the edge, the spine down the middle.
            GUI.color = new Color(0.8f, 0.85f, 1f, 0.18f * a);
            GUI.DrawTexture(inRect.ExpandedBy(40f), DeadBookArt.Glow);
            GUI.color = new Color(1f, 1f, 1f, a);
            // The page art has its spine on the left: the right-hand page as is, the left-hand page mirrored.
            GUI.DrawTextureWithTexCoords(new Rect(inRect.x, inRect.y, inRect.width / 2f, inRect.height), DeadBookArt.Page, new Rect(1f, 0f, -1f, 1f));
            GUI.DrawTexture(new Rect(inRect.center.x, inRect.y, inRect.width / 2f, inRect.height), DeadBookArt.Page, ScaleMode.StretchToFill);
            GUI.color = new Color(1f, 1f, 1f, 0.06f * a);
            GUI.DrawTexture(inRect.ContractedBy(30f), DeadBookArt.Letters);
            Widgets.DrawBoxSolid(new Rect(inRect.center.x - 1f, inRect.y + 14f, 2f, inRect.height - 74f), new Color(0f, 0f, 0f, 0.6f * a));
            Rule(new Rect(inRect.x + 26f, inRect.y + 20f, inRect.width - 52f, 1f), a);
            Rule(new Rect(inRect.x + 26f, inRect.yMax - 21f, inRect.width - 52f, 1f), a);

            Rect leftPage = new Rect(inRect.x + 44f, inRect.y + 36f, inRect.width / 2f - 70f, inRect.height - 90f);
            Rect rightPage = new Rect(inRect.center.x + 26f, inRect.y + 36f, inRect.width / 2f - 70f, inRect.height - 90f);
            GUI.color = new Color(1f, 1f, 1f, a);
            Left(leftPage, a);
            Right(rightPage, a);

            // Close the book: words at the foot of the spread, not a button.
            Rect close = new Rect(inRect.center.x - 110f, inRect.yMax - 50f, 220f, 26f);
            bool over = Mouse.IsOver(close);
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Small;
            if (over) { GUI.color = new Color(1f, 1f, 1f, 0.35f * a); GUI.DrawTexture(close.ExpandedBy(20f, 6f), DeadBookArt.Glow); }
            GUI.color = new Color(DeadBookArt.Ink.r, DeadBookArt.Ink.g, DeadBookArt.Ink.b, (over ? 1f : 0.7f) * a);
            Widgets.Label(close, "RZ_LifeClose".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonInvisible(close)) Close();
            GUI.color = Color.white;
        }

        private static void Rule(Rect r, float a)
        {
            Widgets.DrawBoxSolid(r, new Color(0.85f, 0.88f, 1f, 0.35f * a));
        }

        private static void Heading(ref float y, Rect page, string text, float a)
        {
            Text.Font = GameFont.Small;
            Rect r = new Rect(page.x, y, page.width, 24f);
            GUI.color = new Color(0.8f, 0.85f, 1f, 0.22f * a);
            GUI.DrawTexture(new Rect(r.x - 10f, r.y - 4f, Text.CalcSize(text).x + 20f, 32f), DeadBookArt.Glow);
            GUI.color = new Color(1f, 1f, 1f, a);
            Widgets.Label(r, text.ToUpperInvariant());
            y += 22f;
            Rule(new Rect(page.x, y, page.width, 1f), a);
            y += 6f;
        }

        private static void Line(ref float y, Rect page, string text, float a, bool faint = false)
        {
            if (text.NullOrEmpty()) return;
            Text.Font = GameFont.Small;
            float h = Text.CalcHeight(text, page.width);
            Color c = faint ? DeadBookArt.Faint : DeadBookArt.Ink;
            GUI.color = new Color(c.r, c.g, c.b, a);
            Widgets.Label(new Rect(page.x, y, page.width, h), text);
            y += h + 2f;
        }

        private void Left(Rect page, float a)
        {
            Pawn d = book?.dead;
            float y = page.y;
            Text.Font = GameFont.Medium;
            GUI.color = new Color(0.85f, 0.9f, 1f, 0.25f * a);
            GUI.DrawTexture(new Rect(page.x - 16f, y - 8f, page.width + 32f, 52f), DeadBookArt.Glow);
            GUI.color = new Color(1f, 1f, 1f, a);
            Widgets.Label(new Rect(page.x, y, page.width, 36f), "RZ_LifeTitle".Translate(book?.who ?? "?"));
            y += 36f;
            Line(ref y, page, ("RZ_BookKind_" + (book?.kind ?? DeadKind.Stranger)).Translate(), a, true);
            y += 6f;
            // The face, in a plain white frame.
            Rect frame = new Rect(page.x, y, 150f, 170f);
            Rule(new Rect(frame.x, frame.y, frame.width, 1f), a); Rule(new Rect(frame.x, frame.yMax, frame.width, 1f), a);
            Rule(new Rect(frame.x, frame.y, 1f, frame.height), a); Rule(new Rect(frame.xMax, frame.y, 1f, frame.height + 1f), a);
            Texture portrait = null;
            if (d != null) { try { portrait = PortraitsCache.Get(d, new Vector2(150f, 170f), Rot4.South, new Vector3(0f, 0f, 0.1f), 1.25f, true, true, true, true, null, null, false, null); } catch { } }
            if (portrait != null) { GUI.color = new Color(0.92f, 0.93f, 1f, a); GUI.DrawTexture(frame.ContractedBy(2f), portrait); }
            else { GUI.color = new Color(0.9f, 0.92f, 1f, 0.5f * a); GUI.DrawTexture(frame.ContractedBy(20f), DeadBookArt.Glow); }
            // Beside it: who they were.
            Rect id = new Rect(frame.xMax + 14f, frame.y, page.width - frame.width - 14f, frame.height);
            float iy = id.y;
            if (d != null)
            {
                Line(ref iy, id, "RZ_LifeYears".Translate(d.ageTracker?.AgeBiologicalYears ?? 0), a);
                if (d.gender != Gender.None) Line(ref iy, id, d.gender.GetLabel().CapitalizeFirst(), a, true);
                if (d.genes?.Xenotype != null) Line(ref iy, id, d.genes.XenotypeLabelCap, a, true);
                if (d.Faction != null) Line(ref iy, id, d.Faction.Name, a, true);
                if (d.story?.Childhood != null) Line(ref iy, id, "RZ_LifeChildhood".Translate(d.story.Childhood.TitleCapFor(d.gender)), a, true);
                if (d.story?.Adulthood != null) Line(ref iy, id, "RZ_LifeAdulthood".Translate(d.story.Adulthood.TitleCapFor(d.gender)), a, true);
            }
            else Line(ref iy, id, "RZ_LifeLongAgo".Translate(), a, true);
            y = Mathf.Max(frame.yMax, iy) + 14f;
            if (d?.story?.traits != null && d.story.traits.allTraits.Count > 0)
            {
                Heading(ref y, page, "RZ_LifeTraits".Translate(), a);
                Line(ref y, page, string.Join(",  ", d.story.traits.allTraits.Select(x => x.LabelCap)), a);
                y += 8f;
            }
            if (d?.health?.hediffSet != null)
            {
                var visible = d.health.hediffSet.hediffs.Where(h => h.Visible).Select(h => h.LabelCap).Distinct().Take(7).ToList();
                if (visible.Count > 0)
                {
                    Heading(ref y, page, "RZ_LifeEnd".Translate(), a);
                    Line(ref y, page, string.Join(",  ", visible), a, true);
                }
            }
            else if (book != null && (book.kind == DeadKind.OldWitch || book.kind == DeadKind.Famous))
            {
                Heading(ref y, page, "RZ_LifeStory".Translate(), a);
                string story = book.kind == DeadKind.OldWitch ? TaygetaHall.WitchStory(book.who, reader) : "RZ_LifeFamous".Translate(book.who.Named("WHO")).ToString();
                Line(ref y, page, story, a, true);
            }
        }

        private void Right(Rect page, float a)
        {
            Pawn d = book?.dead;
            Rect view = new Rect(0f, 0f, page.width - 16f, 900f);
            Widgets.BeginScrollView(page, ref scroll, view);
            float y = 0f;
            Rect inner = new Rect(0f, 0f, view.width, view.height);
            Heading(ref y, inner, "RZ_LifeSkills".Translate(), a);
            IEnumerable<(string label, int level)> skills = d?.skills != null
                ? d.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Select(s => (s.def.skillLabel.CapitalizeFirst(), s.Level))
                : Enumerable.Range(0, book?.skills?.Count ?? 0).Where(i => book.skills[i] != null).Select(i => (book.skills[i].skillLabel.CapitalizeFirst(), book.levels[i]));
            foreach (var (label, level) in skills)
            {
                Text.Font = GameFont.Small;
                GUI.color = new Color(DeadBookArt.Ink.r, DeadBookArt.Ink.g, DeadBookArt.Ink.b, a);
                Widgets.Label(new Rect(0f, y, 110f, 22f), label);
                Widgets.Label(new Rect(112f, y, 26f, 22f), level.ToString());
                // A thread of light for the level.
                float w = (inner.width - 150f) * Mathf.Clamp01(level / 20f);
                Rect bar = new Rect(144f, y + 10f, w, 2f);
                GUI.color = new Color(0.85f, 0.9f, 1f, 0.3f * a);
                GUI.DrawTexture(bar.ExpandedBy(4f, 6f), DeadBookArt.Glow);
                Widgets.DrawBoxSolid(bar, new Color(1f, 1f, 1f, a));
                y += 22f;
            }
            y += 10f;
            // Someone they barely knew: the book shows only a rough outline.
            if (d != null && book != null && !book.full)
            {
                Heading(ref y, inner, "RZ_LifeChronicle".Translate(), a);
                Line(ref y, inner, "RZ_LifeOutlineOnly".Translate(), a, true);
                Widgets.EndScrollView();
                return;
            }
            if (d?.relations != null)
            {
                var rel = d.relations.DirectRelations.Where(r => r.otherPawn != null).Take(10).ToList();
                if (rel.Count > 0)
                {
                    Heading(ref y, inner, "RZ_LifeRelations".Translate(), a);
                    foreach (DirectPawnRelation r in rel)
                        Line(ref y, inner, r.def.GetGenderSpecificLabelCap(r.otherPawn) + ": " + r.otherPawn.LabelShort + (r.otherPawn.Dead ? "  †" : ""), a);
                    y += 8f;
                }
            }
            if (chronicle.Count > 0)
            {
                Heading(ref y, inner, "RZ_LifeChronicle".Translate(), a);
                foreach (string s in chronicle) Line(ref y, inner, s, a, true);
            }
            else if (d != null)
            {
                Heading(ref y, inner, "RZ_LifeChronicle".Translate(), a);
                Line(ref y, inner, "RZ_LifeChronicleEmpty".Translate(), a, true);
            }
            Widgets.EndScrollView();
        }
    }
}
