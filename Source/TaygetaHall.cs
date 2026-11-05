using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Taygeta, the third floor, as the light novel has it (Arc 6, chapter 22):
    //   The exam: a room of seamless white with a single black monolith. Touch it and it splits into a field of
    //   monoliths, standing like stars. "Seek the origin of Shaula." Shaula is a star of the scorpion that killed
    //   Orion, and Orion is in the field, if you know the sky of another world. Touch his foot, where the scorpion
    //   struck.
    //   The library: the white evaporates, leaving a round room carved of stone and uncountable shelves. Every book
    //   is a dead person's whole life, but only someone who knew them can live it, and it tears at the soul coming
    //   back. Finding one particular book among them all takes hours, if it can be done at all.

    [DefOf]
    public static class RZ_TaygetaDefOf
    {
        public static ThingDef RZ_WhiteWall;
        public static ThingDef RZ_WhiteLight;
        public static ThingDef RZ_ExamMonolithGreat;
        public static ThingDef RZ_ExamMonolith;
        public static ThingDef RZ_ExamMonolithSmall;
        public static ThingDef RZ_LibraryWall;
        public static ThingDef RZ_LibraryDais;
        public static ThingDef RZ_LibraryDesk;
        public static ThingDef RZ_LibraryShelf;
        public static ThingDef RZ_LibraryCases;
        public static TerrainDef RZ_LibraryFloor;
        public static TerrainDef RZ_LibraryTier;
        public static HediffDef RZ_SoulTorn;
        static RZ_TaygetaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_TaygetaDefOf));
    }

    public static class TaygetaHall
    {
        public const float Spread = 1.15f;

        // ───── The exam ─────

        public static void Exam(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Taygeta);
            int r = TowerLayout.Radius(TowerFloor.Taygeta);
            TowerInterior t = TowerInterior.Of(map);
            if (t != null) t.taygeta2 = true;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                map.terrainGrid.SetTerrain(cell, RZ_TowerInDefOf.RZ_ExamWhite);
                map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                if (cell.DistanceTo(c) > r + 0.3f) TowerBuilder.Spawn(RZ_TaygetaDefOf.RZ_WhiteWall ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map);
            }
            // White, everywhere, and lit so it stays white.
            if (RZ_TaygetaDefOf.RZ_WhiteLight != null)
            {
                GenSpawn.Spawn(RZ_TaygetaDefOf.RZ_WhiteLight, c, map);
                for (int i = 0; i < 6; i++) GenSpawn.Spawn(RZ_TaygetaDefOf.RZ_WhiteLight, TowerHalls.At(c, i * 60f, 11f), map);
            }
            TowerBuilder.Stairs(map, c + new IntVec3(0, 0, -16), false, TowerFloor.Alcyone);
            // The one monolith stands right after the stairs.
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TaygetaMonolith, StartCell, map);
        }

        public static IntVec3 StartCell => TowerLayout.Center(TowerFloor.Taygeta) + new IntVec3(0, 0, -12);

        /// <summary>A wrong touch has no penalty: the monoliths go, and the room is white again with one monolith by
        /// the stairs. (So the answer can't be found by touching them all in a row.)</summary>
        public static void Reset(TowerInterior t, Pawn p)
        {
            Map map = t.map;
            foreach (Thing s in map.listerThings.AllThings.Where(x => x is Building_ExamStar && TowerLayout.On(x.Position, TowerFloor.Taygeta)).ToList())
            {
                if (FxManager.On) FxManager.Add(map, new FxMist { at = s.DrawPos, radius = 1f, col = new Color(1f, 1f, 1f, 0.6f), puffs = 4, life = 1f });
                s.Destroy();
            }
            t.taygetaSplit = false;
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TaygetaMonolith, StartCell, map);
            Messages.Message((t.taygetaFails >= 3 ? "RZ_MonolithWrongHint" : "RZ_MonolithWrong").Translate(p.Named("PAWN")), new TargetInfo(StartCell, map), MessageTypeDefOf.RejectInput, false);
        }

        /// <summary>The monolith, touched, splits into a sky of monoliths.</summary>
        public static void Split(TowerInterior t, Pawn p, Thing monolith)
        {
            Map map = monolith.Map;
            IntVec3 c = TowerLayout.Center(TowerFloor.Taygeta);
            if (!t.taygetaSplit)
            {
                t.taygetaSplit = true;
                monolith.Destroy();
                if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.ToVector3Shifted(), col = new Color(0.1f, 0.1f, 0.12f), radius = 16f, count = 3, shade = true });
                var placed = new List<IntVec3>();
                // Orion, as the stars stand in the sky of another world.
                for (int i = 0; i < TowerLayout.Orion.Length; i++)
                {
                    IntVec2 o = TowerLayout.Orion[i];
                    IntVec3 at = c + TowerLayout.OrionOffset + new IntVec3(Mathf.RoundToInt(o.x * Spread), 0, Mathf.RoundToInt(o.z * Spread));
                    ThingDef def = i == 0 || i == TowerLayout.Rigel ? RZ_TaygetaDefOf.RZ_ExamMonolithGreat
                        : i == 1 || i == 3 || i == 4 || i == 5 || i == 8 ? RZ_TaygetaDefOf.RZ_ExamMonolith : RZ_TaygetaDefOf.RZ_ExamMonolithSmall;
                    if (Place(map, def, at, i) != null) placed.Add(at);
                }
                // And everything else in the sky, which isn't him.
                int r = TowerLayout.Radius(TowerFloor.Taygeta);
                for (int k = 0, made = 0; k < 300 && made < 22; k++)
                {
                    IntVec3 at = TowerHalls.At(c, Rand.Range(0f, 360f), Rand.Range(4f, r - 1.8f));
                    if (!at.InBounds(map) || !at.Standable(map) || placed.Any(x => x.InHorDistOf(at, 2.6f)) || at.InHorDistOf(c + new IntVec3(0, 0, -16), 2.5f) || at.InHorDistOf(StartCell, 2f)) continue;
                    ThingDef def = Rand.Chance(0.15f) ? RZ_TaygetaDefOf.RZ_ExamMonolith : RZ_TaygetaDefOf.RZ_ExamMonolithSmall;
                    if (Place(map, def, at, -1) != null) { placed.Add(at); made++; }
                }
            }
            // The words on the stone. Someone from Subaru's world knows the sky at a glance.
            string riddle = "RZ_MonolithRiddle".Translate(p.Named("PAWN"));
            if (p != null && RBDComponent.IsHolder(p)) riddle += "\n\n" + "RZ_MonolithRiddleOtherworld".Translate(p.Named("PAWN"));
            Find.LetterStack.ReceiveLetter("RZ_TaygetaLabel".Translate(), riddle, LetterDefOf.NeutralEvent, new TargetInfo(c, map));
        }

        private static Thing Place(Map map, ThingDef def, IntVec3 at, int index)
        {
            if (def == null || !at.InBounds(map)) return null;
            Thing s = TowerBuilder.Spawn(def, at, map);
            if (s is Building_ExamStar star) star.index = index;
            if (FxManager.On && s != null) FxManager.Add(map, new FxMist { at = s.DrawPos, radius = 1f, col = new Color(0.12f, 0.12f, 0.14f, 0.45f), puffs = 4, life = 1.2f });
            return s;
        }

        // ───── The library ─────

        /// <summary>The white evaporates, and leaves a round room of stone and uncountable shelves.</summary>
        public static void Library(TowerInterior t, Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Taygeta);
            int r = TowerLayout.Radius(TowerFloor.Taygeta);
            foreach (Thing old in map.listerThings.AllThings.Where(x => (x is Building_TaygetaMonolith || x.def == RZ_TaygetaDefOf.RZ_WhiteLight) && TowerLayout.On(x.Position, TowerFloor.Taygeta)).ToList())
                old.Destroy();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                float d = cell.DistanceTo(c);
                TerrainDef floor = d > r - 3.2f ? RZ_TaygetaDefOf.RZ_LibraryTier : RZ_TaygetaDefOf.RZ_LibraryFloor;
                if (floor != null) map.terrainGrid.SetTerrain(cell, floor);
                Building e = cell.GetEdifice(map);
                if (e != null && e.def == RZ_TaygetaDefOf.RZ_WhiteWall) { e.Destroy(); TowerBuilder.Spawn(RZ_TaygetaDefOf.RZ_LibraryWall ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map); }
            }
            if (FxManager.On)
                for (int i = 0; i < 10; i++)
                    FxManager.Add(map, new FxMist { at = TowerHalls.At(c, i * 36f, Rand.Range(3f, 14f)).ToVector3Shifted(), radius = 4f, col = new Color(1f, 1f, 1f, 0.7f), puffs = 8, life = 2.6f, delay = i * 0.06f });
            // The white dais in the middle, the four curved desks round it.
            TowerBuilder.Spawn(RZ_TaygetaDefOf.RZ_LibraryDais, c, map);
            Rot4[] facing = { Rot4.North, Rot4.East, Rot4.South, Rot4.West };
            for (int i = 0; i < 4; i++)
            {
                IntVec3 at = TowerHalls.At(c, i * 90f, 7f);
                if (RZ_TaygetaDefOf.RZ_LibraryDesk == null || !at.InBounds(map)) continue;
                foreach (Thing old in GenAdj.OccupiedRect(at, facing[i], RZ_TaygetaDefOf.RZ_LibraryDesk.size).Cells.SelectMany(x => x.GetThingList(map)).Where(x => x.def.category == ThingCategory.Building).ToList()) old.Destroy();
                GenSpawn.Spawn(ThingMaker.MakeThing(RZ_TaygetaDefOf.RZ_LibraryDesk), at, map, facing[i]);
            }
            // Pairs of tall bookcases all round, and the books of the dead in them.
            // Each pair is drawn as one piece, turned to face the dais; under it, the cells that hold the books.
            var shelves = new List<Thing>();
            ThingDef shelf = RZ_TaygetaDefOf.RZ_LibraryShelf ?? RZ_TowerInDefOf.RZ_DeadShelf;
            for (int g = 0; g < 8; g++)
            {
                float a = 22.5f + g * 45f;
                Vector3 mid = c.ToVector3Shifted() + FxMath.Dir(a) * 12f;
                Vector3 along = FxMath.Dir(a), across = FxMath.Perp(along);
                foreach (IntVec3 at in GenRadial.RadialCellsAround(IntVec3.FromVector3(mid), 3.5f, true))
                {
                    Vector3 o = at.ToVector3Shifted() - mid;
                    if (Mathf.Abs(Vector3.Dot(o, along)) > 1.9f || Mathf.Abs(Vector3.Dot(o, across)) > 1.25f) continue;
                    if (!at.InBounds(map) || at.GetEdifice(map) != null) continue;
                    Thing s = TowerBuilder.Spawn(shelf, at, map);
                    if (s != null) shelves.Add(s);
                }
                if (RZ_TaygetaDefOf.RZ_LibraryCases != null)
                {
                    IntVec3 at = IntVec3.FromVector3(mid);
                    Thing art = GenSpawn.Spawn(ThingMaker.MakeThing(RZ_TaygetaDefOf.RZ_LibraryCases), at, map, WipeMode.VanishOrMoveAside);
                    if (art is Building_TurnedArt turned) { turned.angle = a; turned.offset = mid - at.ToVector3Shifted(); }
                }
            }
            try { TowerFurnish.Library(map); } catch (System.Exception e) { Log.Warning("[Re:Zero] Library shelves: " + e.Message); }
            if (t.booksMade) return;
            t.booksMade = true;
            List<Thing> books = t.MakeBooks();
            var cells = shelves.Select(s => s.Position).InRandomOrder().ToList();
            for (int i = 0; i < books.Count; i++)
            {
                IntVec3 at = cells.Count > 0 ? cells[i % cells.Count] : c;
                GenPlace.TryPlaceThing(books[i], at, map, ThingPlaceMode.Near);
            }
        }

        // ───── The Books of the Dead ─────

        /// <summary>Witches who are gone, whom only someone who sat at their tea party ever met.</summary>
        public static readonly (string who, string skill, int lv, string skill2, int lv2)[] OldWitches =
        {
            ("Typhon", "Melee", 12, "Social", 3),
            ("Minerva", "Medicine", 18, "Melee", 10),
            ("Daphne", "Animals", 16, "Plants", 12),
            ("Camilla", "Artistic", 14, "Social", 12),
            ("Sekhmet", "Melee", 20, "Intellectual", 8),
        };

        public static IEnumerable<(SkillDef, int)> SkillsOf((string who, string skill, int lv, string skill2, int lv2) f)
        {
            SkillDef a = DefDatabase<SkillDef>.GetNamedSilentFail(f.skill), b = DefDatabase<SkillDef>.GetNamedSilentFail(f.skill2);
            if (a != null) yield return (a, f.lv);
            if (b != null) yield return (b, f.lv2);
        }

        /// <summary>Did they know the dead (well or badly, friend or foe)? Only then can they live the book. Someone met
        /// inside another book counts too: Ezzo read his way from one book to the next like that.</summary>
        public static bool Knew(Pawn r, Pawn dead, bool deadWasColonist)
        {
            if (r == null || dead == null) return deadWasColonist && r != null && r.IsColonist;
            if (DeadBookMemory.Met(r, dead)) return true;
            if (r.relations != null)
            {
                if (r.relations.RelatedPawns.Contains(dead)) return true;
                if (r.relations.DirectRelations.Any(x => x.otherPawn == dead)) return true;
            }
            if (r.needs?.mood?.thoughts?.memories?.Memories?.Any(m => m.otherPawn == dead) == true) return true;
            // Colonists who shared the colony with them.
            return deadWasColonist && r.IsColonist;
        }

        /// <summary>A strong bond: family, a lover, or someone they felt strongly about either way. The book shows such a
        /// life in full, and the risk of the dead staying with the reader is higher.</summary>
        public static bool Strong(Pawn r, Pawn dead)
        {
            if (r?.relations == null || dead == null) return false;
            if (r.relations.FamilyByBlood.Contains(dead)) return true;
            if (r.relations.DirectRelations.Any(x => x.otherPawn == dead && (x.def == PawnRelationDefOf.Lover || x.def == PawnRelationDefOf.Spouse || x.def == PawnRelationDefOf.Fiance || x.def == PawnRelationDefOf.Bond))) return true;
            try { return Mathf.Abs(r.relations.OpinionOf(dead)) >= 40; } catch { return false; }
        }

        /// <summary>Everyone dead the book's subject knew, the reader now has "met": their books can be read too.</summary>
        public static void Encounter(Pawn r, Pawn dead)
        {
            if (r == null || dead?.relations == null) return;
            foreach (Pawn o in dead.relations.RelatedPawns.Concat(dead.relations.DirectRelations.Select(x => x.otherPawn)).Distinct())
                if (o != null && o != r && o.Dead && o.RaceProps.Humanlike) DeadBookMemory.Add(r, o);
        }

        public static string EncounterText(Pawn r, Pawn dead)
        {
            if (r == null || dead?.relations == null) return null;
            var names = dead.relations.RelatedPawns.Concat(dead.relations.DirectRelations.Select(x => x.otherPawn)).Distinct()
                .Where(o => o != null && o != r && o.Dead && o.RaceProps.Humanlike).Select(o => o.LabelShort).Take(6).ToList();
            return names.Count == 0 ? null : "RZ_BookEncounter".Translate(r.Named("PAWN"), string.Join(", ", names)).ToString();
        }

        /// <summary>Reid's soul is held for the Electra exam until the tower is conquered and the exams end.</summary>
        public static bool ReidFreed() => Find.Maps.Any(m => TowerInterior.Of(m)?.conquered == true) || Find.WorldObjects.AllWorldObjects.OfType<WorldObject_Watchtower>().Any(w => w.conquered);

        public static bool MetReid(Pawn r) => Find.Maps.Any(m => { TowerInterior t = TowerInterior.Of(m); return t != null && (t.reidMet.Contains(r) || t.electraPassers.Contains(r)); });

        /// <summary>Through Reid's empty book, into the Corridor of Memories: Od Lagna's own halls, where someone is
        /// waiting who was never born.</summary>
        public static void Corridor(Pawn r)
        {
            // Reid's empty book, read by the holder: Louis has seen them, and Gluttony starts for the tower.
            if (RBDComponent.IsHolder(r)) TowerCrisis.Of(r.MapHeld)?.Schedule(Find.TickManager.TicksGame + RZMod.Settings.obstaclesDelayHours * GenDate.TicksPerHour);
            r.skills?.Learn(SkillDefOf.Intellectual, 3000f, true);
            Map map = r.MapHeld;
            bool there = map != null && RZ_TowerHallDefOf2.RZ_CorridorWake != null && map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_CorridorWake).Any();
            if (there)
            {
                TowerInterior.Move(r, TowerInterior.Arrival(map, TowerFloor.Corridor, TowerFloor.Taygeta));
                if (FxManager.On) FxManager.Add(map, new FxMist { at = r.DrawPos, radius = 2f, col = new Color(0.9f, 0.85f, 1f, 0.6f), puffs = 8, life = 1.6f });
            }
            else
            {
                // A tower built before the Corridor existed: the mind goes there, the body stays behind.
                r.health.AddHediff(HediffDefOf.Anesthetic);
                if (RZ_TaygetaDefOf.RZ_SoulTorn != null) r.health.AddHediff(RZ_TaygetaDefOf.RZ_SoulTorn);
            }
            Find.LetterStack.ReceiveLetter("RZ_CorridorLabel".Translate(), (there ? "RZ_CorridorWalk" : "RZ_Corridor").Translate(r.Named("PAWN")), LetterDefOf.NeutralEvent, r);
        }

        /// <summary>Rule three: a Book of the Dead destroyed in the tower is disrespect to the library, and the tower's
        /// keeper doesn't let it pass.</summary>
        public static void Disrespected(Map map, string who)
        {
            TowerInterior t = TowerInterior.Of(map);
            if (t == null || !t.active || t.conquered) return;
            AugriaMap a = AugriaMap.Of(map);
            if (a != null && RZMod.Settings.towerShaula) foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) a.punish.Add(p);
            Messages.Message("RZ_RuleLibrary".Translate(who ?? "?"), MessageTypeDefOf.ThreatSmall, false);
        }

        /// <summary>The great names of history can only be lived by someone tangled up in that history.</summary>
        public static bool Entangled(Pawn r) => r != null && (RBDComponent.IsHolder(r) || WitchFactorUtility.FactorsOf(r).Any() || DivineProtections.HasAny(r));

        /// <summary>Coming back out of someone else's life hurts: not the head or the body but the soul.</summary>
        public static void TornOut(Pawn r)
        {
            if (RZ_TaygetaDefOf.RZ_SoulTorn != null) r.health.AddHediff(RZ_TaygetaDefOf.RZ_SoulTorn);
            r.stances?.stunner?.StunFor(240, null, false);
        }

        public static string WitchStory(string who, Pawn r)
        {
            string key = "RZ_WitchLife_" + who;
            return key.CanTranslate() ? key.Translate(r.Named("PAWN")).ToString() : "RZ_WitchLife".Translate(r.Named("PAWN"), who.Named("WHO")).ToString();
        }

        /// <summary>Everyone dead the searcher knew, who might have a book here: candidates for a search.</summary>
        public static List<(int id, string label)> Searchable(Pawn r, Map map)
        {
            var have = new HashSet<string>(map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_BookOfTheDead).Select(b => b.TryGetComp<CompBookOfDead>()?.who).Where(w => w != null));
            var list = new List<(int, string)>();
            foreach (Pawn d in Find.WorldPawns.AllPawnsDead)
            {
                if (d == null || !d.RaceProps.Humanlike || d.skills == null) continue;
                bool colonist = d.Faction == Faction.OfPlayer || d.HostFaction == Faction.OfPlayer;
                if ((!Knew(r, d, colonist) && !Patchwork.Readable(r, d)) || have.Contains(d.LabelShort) || DeadBookMemory.SoulGone(d)) continue;
                list.Add((d.thingIDNumber, d.LabelShort));
            }
            if (Entangled(r))
                for (int i = 0; i < TowerInterior.Famous.Length; i++)
                    if (!have.Contains(TowerInterior.Famous[i].who)) list.Add((-1 - i, TowerInterior.Famous[i].who));
            if (RBDComponent.IsHolder(r))
                for (int i = 0; i < OldWitches.Length; i++)
                    if (!have.Contains(OldWitches[i].who)) list.Add((-100 - i, OldWitches[i].who));
            // Reid Astrea's book is always somewhere in here (empty, while his soul serves Electra).
            if (!map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_BookOfTheDead).Any(b => b.TryGetComp<CompBookOfDead>()?.kind == DeadKind.Reid))
                list.Add((ReidId, "Reid Astrea"));
            return list.OrderBy(x => x.Item2).Take(40).ToList();
        }

        public const int ReidId = -900;

        public static Thing BookFor(int id)
        {
            if (id == ReidId) return TowerInterior.Book("Reid Astrea", DeadKind.Reid, null, new List<(SkillDef, int)>());
            if (id <= -100)
            {
                var w = OldWitches[Mathf.Clamp(-100 - id, 0, OldWitches.Length - 1)];
                return TowerInterior.Book(w.who, DeadKind.OldWitch, null, SkillsOf(w));
            }
            if (id < 0)
            {
                var f = TowerInterior.Famous[Mathf.Clamp(-1 - id, 0, TowerInterior.Famous.Length - 1)];
                return TowerInterior.Book(f.who, DeadKind.Famous, null, SkillsOf(f));
            }
            Pawn d = Find.WorldPawns.AllPawnsDead.FirstOrDefault(x => x.thingIDNumber == id);
            if (d?.skills == null) return null;
            bool colonist = d.Faction == Faction.OfPlayer || d.HostFaction == Faction.OfPlayer;
            return TowerInterior.Book(d.LabelShort, colonist ? DeadKind.Colonist : DeadKind.Relative, d,
                d.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Take(3).Select(s => (s.def, s.Level)));
        }
    }

    /// <summary>Who has met whom inside the books: reader → the dead they encountered there.</summary>
    public class DeadBookMemory : GameComponent
    {
        private List<string> pairs = new List<string>();
        private HashSet<string> set;

        public DeadBookMemory(Game game) { }

        private static DeadBookMemory I => Current.Game?.GetComponent<DeadBookMemory>();
        private HashSet<string> Set => set ??= new HashSet<string>(pairs);
        private static string Key(Pawn r, Pawn d) => r.thingIDNumber + ":" + d.thingIDNumber;

        public static bool Met(Pawn r, Pawn d) => I != null && I.Set.Contains(Key(r, d));

        private List<int> gone = new List<int>();
        public static void SoulDestroyed(Pawn d) { if (I != null && d != null) I.gone.AddDistinct(d.thingIDNumber); }
        public static bool SoulGone(Pawn d) => I != null && d != null && I.gone.Contains(d.thingIDNumber);
        public static void Add(Pawn r, Pawn d)
        {
            DeadBookMemory m = I;
            if (m != null && m.Set.Add(Key(r, d))) m.pairs.Add(Key(r, d));
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref pairs, "pairs", LookMode.Value);
            Scribe_Collections.Look(ref gone, "gone", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { pairs ??= new List<string>(); gone ??= new List<int>(); set = null; }
        }
    }

    /// <summary>A picture laid at an angle: the library's bookcases, turned to face the dais.</summary>
    public class Building_TurnedArt : Building
    {
        public float angle;
        public Vector3 offset;

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            Graphic.Draw(drawLoc + new Vector3(offset.x, 0f, offset.z), Rot4.North, this, angle);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref angle, "angle");
            Scribe_Values.Look(ref offset, "offset");
        }
    }

    /// <summary>One of the curved desks round the dais. Sit at it and search the shelves for someone's book: hours of
    /// work among more books than anyone could count, and no promise of finding it.</summary>
    public class Building_LibraryDesk : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 5000;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            if (Tower?.taygetaPassed != true) yield break;
            List<(int id, string label)> who = TaygetaHall.Searchable(p, Map);
            if (who.Count == 0) { yield return new FloatMenuOption("RZ_SearchNoOne".Translate(), null); yield break; }
            yield return new FloatMenuOption("RZ_SearchLibrary".Translate(), () =>
                Find.WindowStack.Add(new FloatMenu(who.Select(x => Opt(p, "RZ_SearchFor".Translate(x.label), x.id)).ToList())));
        }

        public static float Chance(Pawn p) => Mathf.Clamp01(0.2f + 0.035f * (p.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0));

        public override void Use(Pawn p, int mode)
        {
            string label = TaygetaHall.Searchable(p, Map).FirstOrDefault(x => x.id == mode).label ?? "?";
            if (p.needs?.rest != null) p.needs.rest.CurLevel -= 0.12f;
            if (!Rand.Chance(Chance(p)))
            {
                Messages.Message("RZ_SearchFailed".Translate(p.Named("PAWN"), label.Named("WHO")), p, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            Thing book = TaygetaHall.BookFor(mode);
            if (book == null) return;
            GenPlace.TryPlaceThing(book, p.Position, Map, ThingPlaceMode.Near);
            Messages.Message("RZ_SearchFound".Translate(p.Named("PAWN"), label.Named("WHO")), book, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
