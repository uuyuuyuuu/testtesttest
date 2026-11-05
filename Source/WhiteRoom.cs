using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Arc 6, inside Od Lagna. Past the end of the Corridor of Memories is the white world: nothing in it at all,
    // the place Louis Arneb was born in and could never leave. A Return by Death holder's own Books of the Dead
    // lead there one death at a time, and at the end of them the self who lived those deaths is waiting. Louis is
    // there too, and she wants to talk; answer her wrongly and part of her stays with you. Beat her, and what is
    // left of her comes out of the Corridor as an infant who can only say "Uau", and then the shadow comes.

    [DefOf]
    public static class RZ_CorridorDefOf
    {
        public static ThingDef RZ_WhiteRoomExit;
        public static ThingDef RZ_LouisPresence;
        public static HediffDef RZ_LouisClone;
        public static HediffDef RZ_IdentityBleed;
        public static HediffDef RZ_LouisMind;
        public static HediffDef RZ_TeleportNausea;
        public static ThoughtDef RZ_PastSelfMet;
        public static ThoughtDef RZ_RelivedDeath;
        public static AbilityDef RZ_LouisTeleport;
        static RZ_CorridorDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CorridorDefOf));
    }

    /// <summary>What has happened in the white world, across the game.</summary>
    public class CorridorState : GameComponent
    {
        public int ownRead;
        public bool louisBroken;
        public int louisAppearAt = -1, shadowAt = -1, towerMap = -1;
        public Pawn louis;

        public CorridorState(Game game) { }
        public static CorridorState I => Current.Game?.GetComponent<CorridorState>();

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 250 != 113) return;
            Map map = Find.Maps.FirstOrDefault(m => m.uniqueID == towerMap) ?? Find.Maps.FirstOrDefault(m => TowerInterior.Of(m)?.active == true);
            if (map == null) return;
            // The five obstacles first: whatever's due to come out of the white world waits until they're over.
            if (TowerCrisis.Of(map)?.Active == true) return;
            if (louisAppearAt >= 0 && now >= louisAppearAt)
            {
                louisAppearAt = -1;
                louis = LouisPawn.Spawn(map);
                shadowAt = now + 20000;
            }
            if (shadowAt >= 0 && now >= shadowAt)
            {
                Pawn holder = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(RBDComponent.IsHolder);
                if (holder == null) { shadowAt = now + 2500; return; }
                shadowAt = -1;
                Shadow.SwallowAfterTower(holder, louis);
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref ownRead, "ownRead");
            Scribe_Values.Look(ref louisBroken, "louisBroken");
            Scribe_Values.Look(ref louisAppearAt, "louisAppearAt", -1);
            Scribe_Values.Look(ref shadowAt, "shadowAt", -1);
            Scribe_Values.Look(ref towerMap, "towerMap", -1);
            Scribe_References.Look(ref louis, "louis");
        }
    }

    public static class WhiteRoom
    {
        public const int X0 = 178, X1 = 222, Z0 = 242, Z1 = 254;
        public static IntVec3 Center => new IntVec3((X0 + X1) / 2, 0, (Z0 + Z1) / 2);
        public static bool In(IntVec3 c) => c.x >= X0 - 1 && c.x <= X1 + 1 && c.z >= Z0 - 1 && c.z <= Z1 + 1;
        public static bool Built(Map map) => RZ_CorridorDefOf.RZ_WhiteRoomExit != null && map.listerThings.ThingsOfDef(RZ_CorridorDefOf.RZ_WhiteRoomExit).Any();

        /// <summary>A white, white world. Floor, walls and light all the same white; nothing else in it.</summary>
        public static void Build(Map map)
        {
            if (Built(map)) return;
            TerrainDef floor = RZ_TowerInDefOf.RZ_ExamWhite ?? RZ_TowerInDefOf.RZ_TowerFloor;
            ThingDef wall = RZ_TaygetaDefOf.RZ_WhiteWall ?? RZ_TowerInDefOf.RZ_TowerWall;
            for (int x = X0 - 1; x <= X1 + 1; x++)
                for (int z = Z0 - 1; z <= Z1 + 1; z++)
                {
                    var c = new IntVec3(x, 0, z);
                    if (!c.InBounds(map)) continue;
                    foreach (Thing old in c.GetThingList(map).Where(t => t.def.category == ThingCategory.Building).ToList()) old.Destroy();
                    map.terrainGrid.SetTerrain(c, floor);
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
                    if (x < X0 || x > X1 || z < Z0 || z > Z1) TowerBuilder.Spawn(wall, c, map);
                }
            if (RZ_TaygetaDefOf.RZ_WhiteLight != null)
                for (int x = X0 + 4; x <= X1 - 2; x += 10)
                    for (int z = Z0 + 2; z <= Z1 - 1; z += 8)
                        GenSpawn.Spawn(RZ_TaygetaDefOf.RZ_WhiteLight, new IntVec3(x, 0, z), map);
            if (RZ_CorridorDefOf.RZ_WhiteRoomExit != null && TowerBuilder.Spawn(RZ_CorridorDefOf.RZ_WhiteRoomExit, new IntVec3(X0, 0, Center.z), map) is Building_TowerStairs exit)
                exit.to = TowerFloor.Taygeta;
            if (CorridorState.I?.louisBroken != true && RZ_CorridorDefOf.RZ_LouisPresence != null)
                TowerBuilder.Spawn(RZ_CorridorDefOf.RZ_LouisPresence, Center + new IntVec3(10, 0, 0), map);
        }

        public static void Enter(Pawn p)
        {
            Map map = p.MapHeld;
            if (map == null || !p.Spawned) return;
            Build(map);
            if (CorridorState.I != null) CorridorState.I.towerMap = map.uniqueID;
            TowerInterior.Move(p, CellFinder.RandomClosewalkCellNear(new IntVec3(X0 + 3, 0, Center.z), map, 2));
            if (FxManager.On) FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 2.2f, col = new Color(1f, 1f, 1f, 0.7f), puffs = 10, life = 1.8f });
        }

        public static void WakeInLibrary(Pawn p)
        {
            Map map = p.MapHeld;
            if (map == null) return;
            TowerInterior.Move(p, TowerInterior.Arrival(map, TowerFloor.Taygeta, null));
        }
    }

    public static class CorridorEvents
    {
        public static bool OwnBook(CompBookOfDead b) => b != null && b.kind == DeadKind.Witch;

        /// <summary>A holder's own Books of the Dead are found one at a time: the next one only shows itself once the
        /// one before it has been read.</summary>
        public static string NotYet(Pawn p, CompBookOfDead b)
        {
            if (!OwnBook(b) || !RBDComponent.IsHolder(p) || b.ownIndex <= 0) return null;
            int next = (CorridorState.I?.ownRead ?? 0) + 1;
            return b.ownIndex > next ? "RZ_OwnBookNotYet".Translate(b.ownIndex - 1).ToString() : null;
        }

        /// <summary>One of their own deaths, lived through again from the outside, and then from the inside.</summary>
        public static void OwnBookRead(Pawn r, CompBookOfDead book)
        {
            CorridorState s = CorridorState.I;
            if (s == null) return;
            s.ownRead++;
            int i = s.ownRead;
            List<LoopEntry> j = RBDComponent.Instance?.journal;
            string cause = j != null && i - 1 < j.Count && !j[i - 1].cause.NullOrEmpty() ? j[i - 1].cause : "RZ_OwnDeathUnknown".Translate().ToString();
            if (RZ_RBDDefOf.RZ_PhantomPain != null)
            {
                Hediff old = r.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_PhantomPain);
                if (old != null) r.health.RemoveHediff(old);
                var pain = (Hediff_PhantomPain)HediffMaker.MakeHediff(RZ_RBDDefOf.RZ_PhantomPain, r);
                pain.cause = cause;
                r.health.AddHediff(pain);
            }
            if (RZ_RBDDefOf.RZ_LoopTrauma != null)
            {
                Hediff t = r.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_LoopTrauma) ?? r.health.AddHediff(RZ_RBDDefOf.RZ_LoopTrauma);
                t.Severity += 0.04f;
            }
            if (RZ_CorridorDefOf.RZ_RelivedDeath != null) r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_CorridorDefOf.RZ_RelivedDeath);
            Map map = r.MapHeld;
            bool last = map == null || !map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_BookOfTheDead)
                .Any(b => b != book.parent && OwnBook(b.TryGetComp<CompBookOfDead>()));
            Find.LetterStack.ReceiveLetter("RZ_OwnBookReadLabel".Translate(i), (last ? "RZ_OwnBookReadLast" : "RZ_OwnBookRead").Translate(r.Named("PAWN"), i.Named("N"), cause.Named("CAUSE")),
                LetterDefOf.NegativeEvent, r);
            if (!last) return;
            WhiteRoom.Enter(r);
            if (r.Faction == Faction.OfPlayer) Find.WindowStack.Add(new Window_WhiteWorld(PastSelf(r)));
            else ResolvePastSelf(r);
        }

        private static Window_WhiteWorld.Node PastSelf(Pawn r)
        {
            string me = r.LabelShort;
            var end = new Window_WhiteWorld.Choice { label = "RZ_PastSelf_C3".Translate(), act = () => ResolvePastSelf(r) };
            var p2 = new Window_WhiteWorld.Node { speaker = me, text = "RZ_PastSelf_2".Translate(r.Named("PAWN")) };
            p2.choices.Add(end);
            var p2b = new Window_WhiteWorld.Node { speaker = me, text = "RZ_PastSelf_2b".Translate(r.Named("PAWN")) };
            p2b.choices.Add(end);
            var p1 = new Window_WhiteWorld.Node { speaker = me, text = "RZ_PastSelf_1".Translate(r.Named("PAWN")) };
            p1.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_PastSelf_C1".Translate(), next = p2 });
            p1.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_PastSelf_C2".Translate(), next = p2b });
            return p1;
        }

        /// <summary>Both of them, the one who lived it and the one standing here, the same person again.</summary>
        public static void ResolvePastSelf(Pawn r)
        {
            bool eaten = RZ_GluttonyDefOf.RZ_MemoryEaten != null && r.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_MemoryEaten);
            if (eaten) Patchwork.OwnBook(r);
            Hediff clone = RZ_CorridorDefOf.RZ_LouisClone != null ? r.health.hediffSet.GetFirstHediffOfDef(RZ_CorridorDefOf.RZ_LouisClone) : null;
            if (clone != null) r.health.RemoveHediff(clone);
            Hediff t = RZ_RBDDefOf.RZ_LoopTrauma != null ? r.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_LoopTrauma) : null;
            if (t != null) t.Severity = Mathf.Max(0.01f, t.Severity - 0.15f);
            if (RZ_CorridorDefOf.RZ_PastSelfMet != null) r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_CorridorDefOf.RZ_PastSelfMet);
            if (!eaten) Find.LetterStack.ReceiveLetter("RZ_PastSelfLabel".Translate(), "RZ_PastSelfDone".Translate(r.Named("PAWN")), LetterDefOf.PositiveEvent, r);
        }

        // ── Louis ──

        /// <summary>Someone who'd come into the Corridor after them: a spouse or lover lying senseless, or anyone
        /// whose name Gluttony ate (as Rem was), close enough to kick them back out.</summary>
        public static Pawn Protector(Pawn r)
        {
            if (r.relations != null)
                foreach (DirectPawnRelation rel in r.relations.DirectRelations)
                {
                    if (rel.def != PawnRelationDefOf.Spouse && rel.def != PawnRelationDefOf.Lover && rel.def != PawnRelationDefOf.Fiance) continue;
                    Pawn o = rel.otherPawn;
                    if (o != null && !o.Dead && (o.Downed || (RZ_GluttonyDefOf.RZ_NameEaten != null && o.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten)))) return o;
                }
            if (RZ_GluttonyDefOf.RZ_NameEaten == null) return null;
            return PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists
                .FirstOrDefault(o => o != r && o.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten));
        }

        public static void TalkToLouis(Pawn r, Thing presence)
        {
            if (r.Faction != Faction.OfPlayer) return;
            const string L = "Louis";
            // She only wants the one who dies and comes back. Anyone else, she has no use for.
            if (!RBDComponent.IsHolder(r))
            {
                var bored = new Window_WhiteWorld.Node { speaker = L, text = "RZ_Louis_NotHolder".Translate(r.Named("PAWN")) };
                bored.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_Louis_Wake".Translate(), act = () => WhiteRoom.WakeInLibrary(r) });
                Find.WindowStack.Add(new Window_WhiteWorld(bored));
                return;
            }
            // The holder she's met: Gluttony has seen them now, and starts moving on the tower.
            TowerCrisis.Of(r.MapHeld)?.Schedule(Find.TickManager.TicksGame + RZMod.Settings.obstaclesDelayHours * GenDate.TicksPerHour);
            var win = new Window_WhiteWorld.Node { speaker = L, text = "RZ_Louis_Win".Translate(r.Named("PAWN")) };
            win.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_Louis_End".Translate(), act = () => LouisWin(r, presence) });
            Pawn guard = Protector(r);
            var lose = new Window_WhiteWorld.Node
            {
                speaker = guard != null ? guard.LabelShort : L,
                text = guard != null ? "RZ_Louis_Kicked".Translate(r.Named("PAWN"), guard.Named("GUARD")) : "RZ_Louis_Lose".Translate(r.Named("PAWN")),
            };
            lose.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_Louis_Wake".Translate(), act = () => LouisLose(r, guard) });
            var l2 = new Window_WhiteWorld.Node { speaker = L, text = "RZ_Louis_2".Translate(r.Named("PAWN")) };
            l2.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_Louis_A1".Translate(), next = win });
            l2.choices.Add(new Window_WhiteWorld.Choice { label = "RZ_Louis_A2".Translate(), next = lose });
            var l1 = new Window_WhiteWorld.Node { speaker = L, text = "RZ_Louis_1".Translate(r.Named("PAWN")) };
            var l1c = new Window_WhiteWorld.Node { speaker = L, text = "RZ_Louis_1c".Translate(r.Named("PAWN")) };
            var a = new Window_WhiteWorld.Choice { label = "RZ_Louis_A".Translate(), next = l2 };
            var b = new Window_WhiteWorld.Choice { label = "RZ_Louis_B".Translate(), next = lose };
            var c = new Window_WhiteWorld.Choice { label = "RZ_Louis_C".Translate(), next = l1c };
            l1.choices.Add(a); l1.choices.Add(b); l1.choices.Add(c);
            l1c.choices.Add(a); l1c.choices.Add(b);
            Find.WindowStack.Add(new Window_WhiteWorld(l1));
        }

        private static void LouisWin(Pawn r, Thing presence)
        {
            CorridorState s = CorridorState.I;
            Map map = r.MapHeld;
            if (s != null)
            {
                s.louisBroken = true;
                s.louisAppearAt = Find.TickManager.TicksGame + 7500;
                if (map != null) s.towerMap = map.uniqueID;
            }
            Hediff clone = RZ_CorridorDefOf.RZ_LouisClone != null ? r.health.hediffSet.GetFirstHediffOfDef(RZ_CorridorDefOf.RZ_LouisClone) : null;
            if (clone != null) r.health.RemoveHediff(clone);
            if (presence != null && presence.Spawned) presence.Destroy();
            // The girl at the end of the Corridor was her all along: she's gone from there too.
            if (map != null && RZ_TowerHallDefOf2.RZ_CorridorGirl != null)
                foreach (Thing g in map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_CorridorGirl).ToList()) g.Destroy();
            Find.LetterStack.ReceiveLetter("RZ_LouisBrokenLabel".Translate(), "RZ_LouisBroken".Translate(r.Named("PAWN")), LetterDefOf.PositiveEvent, r);
            WhiteRoom.WakeInLibrary(r);
        }

        private static void LouisLose(Pawn r, Pawn guard)
        {
            if (guard == null && RZ_CorridorDefOf.RZ_LouisClone != null && !r.health.hediffSet.HasHediff(RZ_CorridorDefOf.RZ_LouisClone))
                r.health.AddHediff(RZ_CorridorDefOf.RZ_LouisClone);
            Find.LetterStack.ReceiveLetter("RZ_LouisLoseLabel".Translate(), (guard != null ? "RZ_LouisKickedLetter" : "RZ_LouisCloneLetter").Translate(r.Named("PAWN"), (guard?.LabelShort ?? "").Named("GUARD")),
                guard != null ? LetterDefOf.NeutralEvent : LetterDefOf.NegativeEvent, r);
            WhiteRoom.WakeInLibrary(r);
        }

        // ── Identity bleed ──

        /// <summary>Living someone else's life, the edges of your own blur; the more books close together, the worse.</summary>
        public static void Bleed(Pawn r, string who, bool full, bool again)
        {
            if (RZ_CorridorDefOf.RZ_IdentityBleed == null || r?.health == null) return;
            float add = (full ? 0.22f : 0.08f) * (again ? 1.6f : 1f);
            var h = r.health.hediffSet.GetFirstHediffOfDef(RZ_CorridorDefOf.RZ_IdentityBleed) as Hediff_IdentityBleed;
            if (h == null) { h = (Hediff_IdentityBleed)HediffMaker.MakeHediff(RZ_CorridorDefOf.RZ_IdentityBleed, r); h.Severity = add; h.who = who; r.health.AddHediff(h); }
            else { h.Severity += add; h.who = who; }
        }
    }

    /// <summary>The white world's way of talking: no panel, no frame. The world goes white, the words come up in ink
    /// one letter at a time, and the answers are just lines under them.</summary>
    public class Window_WhiteWorld : Window
    {
        public class Node { public string speaker, text; public List<Choice> choices = new List<Choice>(); }
        public class Choice { public string label; public Node next; public Action act; }

        private Node node;
        private float opened, shownAt;
        private readonly Color Ink = new Color(0.12f, 0.11f, 0.14f), Faint = new Color(0.55f, 0.53f, 0.58f), Paper = new Color(0.975f, 0.975f, 0.985f);

        /// <summary>The same way of talking in another light: the tomb's trials use the colours of what they show.</summary>
        public Window_WhiteWorld(Node start, Color paper, Color ink, Color faint) : this(start)
        {
            Paper = paper; Ink = ink; Faint = faint;
        }

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;

        public Window_WhiteWorld(Node start)
        {
            node = start;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnCancel = false;
            closeOnClickedOutside = false;
            forcePause = true;
            preventCameraMotion = true;
            opened = shownAt = Time.realtimeSinceStartup;
        }

        protected override void SetInitialSizeAndPosition() => windowRect = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);

        public override void DoWindowContents(Rect inRect)
        {
            float now = Time.realtimeSinceStartup;
            float a = Mathf.Clamp01((now - opened) / 0.9f);
            Widgets.DrawBoxSolid(inRect, new Color(Paper.r, Paper.g, Paper.b, a));
            if (a < 0.6f || node == null) return;
            float col = Mathf.Min(680f, inRect.width - 80f);
            float x = (inRect.width - col) / 2f, y = inRect.height * 0.28f;
            Text.Anchor = TextAnchor.UpperLeft;
            if (!node.speaker.NullOrEmpty())
            {
                Text.Font = GameFont.Small;
                GUI.color = Faint;
                Widgets.Label(new Rect(x, y - 30f, col, 24f), node.speaker);
                Widgets.DrawLineHorizontal(x, y - 6f, 46f);
            }
            int shown = Mathf.Min(node.text.Length, (int)((now - shownAt) * 55f));
            bool done = shown >= node.text.Length;
            Text.Font = GameFont.Medium;
            GUI.color = Ink;
            float h = Text.CalcHeight(node.text, col);
            Widgets.Label(new Rect(x, y, col, h + 10f), node.text.Substring(0, shown));
            if (!done)
            {
                if (Event.current.type == EventType.MouseDown) { shownAt = -999f; Event.current.Use(); }
                GUI.color = Color.white; Text.Font = GameFont.Small;
                return;
            }
            float cy = y + h + 36f;
            Text.Font = GameFont.Small;
            foreach (Choice c in node.choices)
            {
                string label = "―  " + c.label;
                float ch = Text.CalcHeight(label, col) + 6f;
                Rect r = new Rect(x, cy, col, ch);
                bool over = Mouse.IsOver(r);
                GUI.color = over ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.62f);
                Widgets.Label(r, label);
                if (over) Widgets.DrawLineHorizontal(x + 22f, r.yMax - 4f, Mathf.Min(col - 22f, Text.CalcSize(c.label).x));
                if (Widgets.ButtonInvisible(r))
                {
                    c.act?.Invoke();
                    if (c.next == null) Close();
                    else { node = c.next; shownAt = Time.realtimeSinceStartup; }
                    break;
                }
                cy += ch + 8f;
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }
    }

    /// <summary>Louis, in the white world. She has never been anywhere else.</summary>
    public class Building_LouisPresence : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 120;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_LouisTalk".Translate()); }
        public override void Use(Pawn p, int mode) => CorridorEvents.TalkToLouis(p, this);
    }

    /// <summary>Part of Louis, attached to them like a second Witch Factor. It took some of what they knew, and now
    /// and then it takes the rest of them out for a walk.</summary>
    public class Hediff_LouisClone : HediffWithComps
    {
        private List<SkillDef> skills = new List<SkillDef>();
        private List<int> taken = new List<int>();

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (pawn.skills == null) return;
            foreach (SkillRecord s in pawn.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Take(3))
            {
                int n = Mathf.Min(3, s.levelInt);
                s.levelInt -= n;
                skills.Add(s.def); taken.Add(n);
            }
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.skills == null) return;
            for (int i = 0; i < skills.Count && i < taken.Count; i++)
            {
                SkillRecord s = skills[i] != null ? pawn.skills.GetSkill(skills[i]) : null;
                if (s != null) s.levelInt = Mathf.Min(20, s.levelInt + taken[i]);
            }
        }

        public override bool ShouldRemove => false;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || pawn.InMentalState || !pawn.IsHashIntervalTick(2500, delta)) return;
            if (!Rand.MTBEventOccurs(4f, GenDate.TicksPerDay, 2500f)) return;
            MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.75f), pawn.Map, ("RZ_LouisTakeover_" + Rand.Range(0, 3)).Translate(), new Color(1f, 0.9f, 0.6f), 4f);
            pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, "RZ_LouisTakeoverReason".Translate(), false, true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref skills, "skills", LookMode.Def);
            Scribe_Collections.Look(ref taken, "taken", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { skills ??= new List<SkillDef>(); taken ??= new List<int>(); }
        }
    }

    public class Hediff_IdentityBleed : HediffWithComps
    {
        public string who;
        private int lastLine;

        public override string LabelInBrackets => who;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || who.NullOrEmpty() || Severity < 0.45f || !pawn.IsHashIntervalTick(2000, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (now - lastLine < 9000 || !Rand.Chance(0.3f)) return;
            lastLine = now;
            MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.75f), pawn.Map, ("RZ_BleedLine_" + Rand.Range(0, 3)).Translate(who.Named("WHO")), new Color(0.85f, 0.85f, 0.9f), 3.5f);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref who, "who");
            Scribe_Values.Look(ref lastLine, "lastLine");
        }
    }

    /// <summary>What came out of the white world after the two of her fought: a girl with Louis's face and a mind
    /// like a baby's. She says "Uau". She can move you through space by holding your hand.</summary>
    public static class LouisPawn
    {
        public static Pawn Spawn(Map map)
        {
            var req = new PawnGenerationRequest(PawnKindDefOf.Villager, Faction.OfPlayer, fixedGender: Gender.Female,
                fixedBiologicalAge: 14f, fixedChronologicalAge: 14f, canGeneratePawnRelations: false, forceGenerateNewPawn: true,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null);
            Pawn p = PawnGenerator.GeneratePawn(req);
            p.Name = new NameTriple("Louis", "Louis", "Arneb");
            if (p.story != null)
            {
                HairDef hair = DefDatabase<HairDef>.AllDefsListForReading.FirstOrDefault(h => h.defName.Contains("Long"))
                               ?? DefDatabase<HairDef>.AllDefsListForReading.FirstOrDefault();
                if (hair != null) p.story.hairDef = hair;
                p.story.HairColor = new Color(0.96f, 0.86f, 0.52f);
            }
            if (p.skills != null)
                foreach (SkillRecord s in p.skills.skills) { s.levelInt = 0; s.xpSinceLastLevel = 0f; }
            if (RZ_CorridorDefOf.RZ_LouisMind != null) p.health.AddHediff(RZ_CorridorDefOf.RZ_LouisMind);
            if (RZ_CorridorDefOf.RZ_LouisTeleport != null) p.abilities?.GainAbility(RZ_CorridorDefOf.RZ_LouisTeleport);
            TowerInterior t = TowerInterior.Of(map);
            IntVec3 at = t != null && t.greenRoom ? TowerInterior.Arrival(map, TowerFloor.GreenRoom, null)
                : CellFinder.RandomClosewalkCellNear(map.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? map.Center, map, 4);
            GenSpawn.Spawn(p, at, map);
            if (TowerFog.Interior(at)) TowerFog.Reveal(map, at);
            if (FxManager.On) FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 1.6f, col = new Color(1f, 0.95f, 0.8f, 0.7f), glow = true, puffs = 10, life = 2f });
            Find.LetterStack.ReceiveLetter("RZ_LouisAppearsLabel".Translate(), "RZ_LouisAppears".Translate(p.Named("LOUIS")), LetterDefOf.NeutralEvent, p);
            return p;
        }
    }

    public class CompProperties_LouisTeleport : CompProperties_AbilityEffect
    {
        public CompProperties_LouisTeleport() { compClass = typeof(CompAbilityEffect_LouisTeleport); }
    }

    /// <summary>"Uau!" Point, squeeze her hand, and the two of you are there. Whoever she was holding feels sick.</summary>
    public class CompAbilityEffect_LouisTeleport : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Map map = parent.pawn.Map;
            return map != null && target.Cell.InBounds(map) && target.Cell.Standable(map) && !target.Cell.Fogged(map) && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn me = parent.pawn;
            Map map = me.Map;
            if (map == null) return;
            Pawn hand = map.mapPawns.AllPawnsSpawned
                .Where(o => o != me && o.RaceProps.Humanlike && !o.Downed && o.Faction == me.Faction && o.Position.InHorDistOf(me.Position, 1.6f))
                .OrderByDescending(RBDComponent.IsHolder).FirstOrDefault();
            IntVec3 to = target.Cell;
            if (FxManager.On) FxManager.Add(map, new FxMist { at = me.DrawPos, radius = 1.2f, col = new Color(1f, 0.95f, 0.8f, 0.6f), puffs = 6, life = 1f });
            Leap(me, to);
            MoteMaker.ThrowText(me.DrawPos + new Vector3(0f, 0f, 0.7f), map, "RZ_Uau".Translate(), new Color(1f, 0.92f, 0.65f), 2f);
            if (hand == null) return;
            IntVec3 beside = GenAdj.CellsAdjacent8Way(new TargetInfo(to, map)).Where(c => c.InBounds(map) && c.Standable(map)).RandomElementWithFallback(to);
            Leap(hand, beside);
            if (RZ_CorridorDefOf.RZ_TeleportNausea != null) hand.health.AddHediff(RZ_CorridorDefOf.RZ_TeleportNausea);
        }

        private static void Leap(Pawn p, IntVec3 to)
        {
            bool drafted = p.Drafted;
            p.jobs?.StopAll();
            p.Position = to;
            p.Notify_Teleported(true, false);
            if (drafted && p.drafter != null) p.drafter.Drafted = true;
            if (TowerFog.Interior(to)) TowerFog.Reveal(p.Map, to);
        }
    }
}
