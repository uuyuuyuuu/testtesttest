using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Inside the Pleiades Watchtower. The tower is bigger on the inside: one pocket of space, its floors laid out
    // side by side and joined by stairs.
    //
    //   Maia (summit, open sky, the pillar and its monolith; Volcanica)
    //   Alcyone (Shaula's floor)   Taygeta (the star exam / library)   Electra (Reid)
    //   Asterope (basement)        Celaeno (the sand hall, way out)    the Sand Palace (seven doors)
    //
    // Taygeta → reveals the hidden stairs in Alcyone → Electra → stairs to Maia → climb the pillar → administrator.

    public enum TowerFloor { Celaeno, Asterope, SandPalace, Alcyone, Taygeta, Electra, Maia, Pit, Shaft, GreenRoom, Balcony, Corridor, WhiteRoom }

    [DefOf]
    public static class RZ_TowerInDefOf
    {
        public static ThingDef RZ_TowerWall;
        public static ThingDef RZ_TowerColumn;
        public static ThingDef RZ_TowerLamp;
        public static ThingDef RZ_TowerStairsUp;
        public static ThingDef RZ_TowerStairsDown;
        public static ThingDef RZ_TowerExit;
        public static ThingDef RZ_TowerRules;
        public static ThingDef RZ_TowerCache;
        public static ThingDef RZ_TowerChest;
        public static ThingDef RZ_TowerWell;
        public static ThingDef RZ_TaygetaMonolith;
        public static ThingDef RZ_ExamStar;
        public static ThingDef RZ_ExamStarBright;
        public static ThingDef RZ_ExamStarRed;
        public static ThingDef RZ_ExamStarDim;
        public static ThingDef RZ_DeadShelf;
        public static ThingDef RZ_BookOfTheDead;
        public static ThingDef RZ_ElectraSword;
        public static ThingDef RZ_MaiaPillar;
        public static ThingDef RZ_PalaceDoor;
        public static ThingDef RZ_PalaceDoorOpen;
        public static TerrainDef RZ_TowerVoid;
        public static TerrainDef RZ_TowerFloor;
        public static TerrainDef RZ_ExamWhite;
        public static TerrainDef RZ_StarFloor;
        public static TerrainDef RZ_GreenMoss;
        public static TerrainDef RZ_PalaceSand;
        public static JobDef RZ_TowerUse;
        public static HediffDef RZ_ReidSpecter;
        public static HediffDef RZ_DeadPresence;
        public static HediffDef RZ_TowerAdministrator;
        public static AbilityDef RZ_CallVolcanica;
        public static ThoughtDef RZ_ReadTheDead;
        public static ThoughtDef RZ_ReidLesson;
        public static SoundDef RZ_Sfx_TowerStep;
        static RZ_TowerInDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_TowerInDefOf));
    }

    // ───────────────────────── Layout ─────────────────────────

    public static class TowerLayout
    {
        // The whole thing lives on the dunes map: the desert on the west, and, east of a band of folded space that
        // nothing can cross, the inside of the tower. The gate and the stairs carry people between them.
        public const int MapSize = 260;
        public const int InteriorX = 134;                       // everything from here east is the tower's inside
        // The tower stands in the north of the outside, in its flower field; the dunes are to the south (DunesZones).
        public static readonly IntVec3 DunesCenter = new IntVec3(66, 0, 184);

        public static bool Inside(IntVec3 c) => c.x >= InteriorX;

        public static IntVec3 Center(TowerFloor f)
        {
            switch (f)
            {
                case TowerFloor.Asterope: return new IntVec3(160, 0, 90);
                case TowerFloor.Celaeno: return new IntVec3(200, 0, 90);
                case TowerFloor.SandPalace: return PalaceGeo.Entrance;
                case TowerFloor.Pit: return PalaceGeo.PitCenter;
                case TowerFloor.Shaft: return new IntVec3(160, 0, 174);
                case TowerFloor.GreenRoom: return new IntVec3(240, 0, 174);
                case TowerFloor.Balcony: return new IntVec3(160, 0, 218);
                case TowerFloor.Corridor: return new IntVec3(TowerHalls.CorX0 + 2, 0, TowerHalls.CorZ);
                case TowerFloor.WhiteRoom: return WhiteRoom.Center;
                case TowerFloor.Alcyone: return new IntVec3(160, 0, 132);
                case TowerFloor.Taygeta: return new IntVec3(200, 0, 132);
                case TowerFloor.Electra: return new IntVec3(240, 0, 132);
                default: return new IntVec3(200, 0, 174);
            }
        }

        public static int Radius(TowerFloor f)
        {
            switch (f)
            {
                case TowerFloor.Asterope: return 14;
                case TowerFloor.Pit: return 17;
                case TowerFloor.Shaft: return 16;
                case TowerFloor.GreenRoom: return 17;
                case TowerFloor.Balcony: return 10;
                case TowerFloor.Corridor: return 4;
                case TowerFloor.WhiteRoom: return 7;
                case TowerFloor.Electra:
                case TowerFloor.Maia: return 15;
                case TowerFloor.Alcyone:
                case TowerFloor.Taygeta: return 18;
                default: return 16;
            }
        }

        public static readonly TowerFloor[] All = { TowerFloor.Celaeno, TowerFloor.Asterope, TowerFloor.SandPalace, TowerFloor.Alcyone, TowerFloor.Taygeta, TowerFloor.Electra, TowerFloor.Maia, TowerFloor.Pit, TowerFloor.Shaft, TowerFloor.GreenRoom, TowerFloor.Balcony, TowerFloor.Corridor, TowerFloor.WhiteRoom };

        // Where the Sand Palace was before 0.67: one round hall of seven doors. Old saves still have it.
        private static readonly IntVec3 OldPalace = new IntVec3(240, 0, 90);

        public static bool On(IntVec3 c, TowerFloor f)
        {
            if (f == TowerFloor.SandPalace) return PalaceGeo.InPalace(c) || c.InHorDistOf(OldPalace, 16.5f);
            if (f == TowerFloor.Pit) return PalaceGeo.InPit(c);
            if (f == TowerFloor.Corridor) return TowerHalls.InCorridor(c);
            if (f == TowerFloor.WhiteRoom) return WhiteRoom.In(c);
            return c.InHorDistOf(Center(f), Radius(f) + 0.5f);
        }

        public static TowerFloor? FloorAt(IntVec3 c)
        {
            if (!Inside(c)) return null;
            foreach (TowerFloor f in All) if (On(c, f)) return f;
            return null;
        }

        public static string Label(TowerFloor f) => ("RZ_Floor_" + f).Translate();

        // Orion, as the stars stand in the sky: the shoulders, the belt, the sword, the feet, the club and the shield.
        public static readonly IntVec2[] Orion =
        {
            new IntVec2(-6, 8),   // 0 Betelgeuse, the red shoulder
            new IntVec2(6, 7),    // 1 Bellatrix
            new IntVec2(0, 11),   // 2 Meissa, the head
            new IntVec2(-3, -1),  // 3 Alnitak
            new IntVec2(0, 0),    // 4 Alnilam
            new IntVec2(3, 1),    // 5 Mintaka
            new IntVec2(0, -4),   // 6 the sword
            new IntVec2(-1, -6),  // 7 the sword
            new IntVec2(-6, -8),  // 8 Saiph
            new IntVec2(7, -7),   // 9 Rigel, the left foot: the answer
            new IntVec2(-9, 10),  // 10 the club
            new IntVec2(-8, 13),  // 11 the club
            new IntVec2(10, 6),   // 12 the shield
            new IntVec2(11, 3),   // 13 the shield
            new IntVec2(11, 0),   // 14 the shield
            new IntVec2(10, -3),  // 15 the shield
        };
        public const int Rigel = 9;
        public static readonly IntVec3 OrionOffset = new IntVec3(0, 0, 1);
    }

    /// <summary>Builds the inside of the tower in the east of the dunes map (called from the dunes gen step).</summary>
    public static class TowerBuilder
    {
        public static void Build(Map map)
        {
            var D = RZ_TowerInDefOf.RZ_TowerVoid;
            foreach (IntVec3 c in map.AllCells) if (TowerLayout.Inside(c)) map.terrainGrid.SetTerrain(c, D);
            foreach (TowerFloor f in TowerLayout.All) if (f != TowerFloor.SandPalace && f != TowerFloor.Pit) Floor(map, f);
            PalaceBuilder.Build(map);
            TowerInterior t = TowerInterior.Of(map);
            if (t == null) return;
            t.active = true;
            // Been here before? The tower remembers what was passed, and its administrator.
            WorldObject_Watchtower w = Watchtower.TowerOf(map);
            if (w == null) return;
            if (w.conquered) { t.RestoreConquered(); return; }
            if (w.taygeta) { t.booksMade = true; t.PassTaygeta(null); }
            if (w.electra) t.PassElectra(null);
        }

        /// <summary>Hide the inside until someone walks in.</summary>
        public static void Fog(Map map)
        {
            try { map.fogGrid.Refog(new CellRect(TowerLayout.InteriorX, 0, map.Size.x - TowerLayout.InteriorX, map.Size.z)); }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Couldn't fog the tower interior: " + e.Message); }
        }

        private static void Floor(Map map, TowerFloor f)
        {
            // The halls the anime shows have their own builders.
            switch (f)
            {
                case TowerFloor.Celaeno: TowerHalls.EntranceHall(map); return;
                case TowerFloor.Alcyone: TowerHalls.ShaulasFloor(map); return;
                case TowerFloor.Shaft: TowerHalls.Shaft(map); return;
                case TowerFloor.GreenRoom: TowerHalls.GreenRoom(map); return;
                case TowerFloor.Taygeta: TaygetaHall.Exam(map); return;
                case TowerFloor.Electra: ElectraHall.Build(map); return;
                case TowerFloor.Balcony: TowerHalls.Balcony(map); return;
                case TowerFloor.Corridor: TowerHalls.Corridor(map); return;
                case TowerFloor.WhiteRoom: WhiteRoom.Build(map); return;
                // Asterope, the basement, is the foot of the great stair now (TowerFloor.Shaft).
                case TowerFloor.Asterope: return;
            }
            IntVec3 c = TowerLayout.Center(f);
            int r = TowerLayout.Radius(f);
            TerrainDef floor = f == TowerFloor.Celaeno || f == TowerFloor.SandPalace ? RZ_TowerInDefOf.RZ_PalaceSand
                : f == TowerFloor.Taygeta ? RZ_TowerInDefOf.RZ_StarFloor : f == TowerFloor.Electra ? RZ_TowerInDefOf.RZ_ExamWhite : RZ_TowerInDefOf.RZ_TowerFloor;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                float d = cell.DistanceTo(c);
                map.terrainGrid.SetTerrain(cell, floor);
                if (f != TowerFloor.Maia) map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                if (d > r + 0.3f)
                {
                    // The summit has no walls, no ceiling: past the edge is only sky.
                    if (f == TowerFloor.Maia && RZ_TowerHallDefOf2.RZ_SkyEdge != null) map.terrainGrid.SetTerrain(cell, RZ_TowerHallDefOf2.RZ_SkyEdge);
                    else Spawn(RZ_TowerInDefOf.RZ_TowerWall, cell, map);
                }
            }
            // Lamps: Od-lit sconces round the walls. (Not on the open summit.)
            int lamps = f == TowerFloor.Maia ? 0 : 8;
            for (int i = 0; i < lamps; i++)
            {
                IntVec3 at = c + IntVec3.FromVector3(FxMath.Dir(i * 360f / lamps + 22.5f) * (r - 1.5f));
                if (f == TowerFloor.Alcyone && (at.x == c.x || at.z == c.z)) at += IntVec3.East;
                Spawn(RZ_TowerInDefOf.RZ_TowerLamp, at, map);
            }
            switch (f)
            {
                case TowerFloor.Asterope:
                    Stairs(map, c + new IntVec3(9, 0, 0), true, TowerFloor.Shaft);
                    Stairs(map, c + new IntVec3(0, 0, -10), false, TowerFloor.SandPalace);
                    Spawn(RZ_TowerInDefOf.RZ_TowerChest, c + new IntVec3(-7, 0, 5), map);
                    Spawn(RZ_TowerInDefOf.RZ_TowerChest, c + new IntVec3(-8, 0, -4), map);
                    Spawn(RZ_TowerInDefOf.RZ_TowerChest, c + new IntVec3(3, 0, 8), map);
                    break;
                case TowerFloor.Taygeta:
                    Stairs(map, c + new IntVec3(0, 0, -16), false, TowerFloor.Alcyone);
                    Spawn(RZ_TowerInDefOf.RZ_TaygetaMonolith, c + new IntVec3(0, 0, -12), map);
                    for (int i = 0; i < TowerLayout.Orion.Length; i++)
                    {
                        ThingDef def = i == 0 ? RZ_TowerInDefOf.RZ_ExamStarRed : i == TowerLayout.Rigel ? RZ_TowerInDefOf.RZ_ExamStarBright
                            : i == 1 || i == 3 || i == 4 || i == 5 || i == 8 ? RZ_TowerInDefOf.RZ_ExamStar : RZ_TowerInDefOf.RZ_ExamStarDim;
                        IntVec2 o = TowerLayout.Orion[i];
                        if (Spawn(def, c + TowerLayout.OrionOffset + new IntVec3(o.x, 0, o.z), map) is Building_ExamStar s) s.index = i;
                    }
                    break;
                case TowerFloor.Electra:
                    Stairs(map, c + new IntVec3(0, 0, -13), false, TowerFloor.Taygeta);
                    Spawn(RZ_TowerInDefOf.RZ_ElectraSword, c, map);
                    break;
                case TowerFloor.Maia:
                    Stairs(map, c + new IntVec3(0, 0, -13), false, TowerFloor.Electra);
                    Spawn(RZ_TowerInDefOf.RZ_MaiaPillar, c, map);
                    for (int i = 0; i < 6; i++) Spawn(RZ_TowerInDefOf.RZ_TowerColumn, c + IntVec3.FromVector3(FxMath.Dir(i * 60f + 30f) * 9f), map);
                    break;
            }
        }

        public static Thing Spawn(ThingDef def, IntVec3 at, Map map)
        {
            if (def == null || !at.InBounds(map)) return null;
            foreach (Thing old in at.GetThingList(map).Where(t => t.def.category == ThingCategory.Building || t.def.category == ThingCategory.Plant).ToList()) old.Destroy();
            Thing t = ThingMaker.MakeThing(def);
            // North: these graphics are drawn rotated by their facing, and south would turn them upside down.
            return GenSpawn.Spawn(t, at, map, Rot4.North);
        }

        public static Building_TowerStairs Stairs(Map map, IntVec3 at, bool up, TowerFloor to)
        {
            var s = Spawn(up ? RZ_TowerInDefOf.RZ_TowerStairsUp : RZ_TowerInDefOf.RZ_TowerStairsDown, at, map) as Building_TowerStairs;
            if (s != null) s.to = to;
            return s;
        }
    }

    // ───────────────────────── The gate and the way out ─────────────────────────

    /// <summary>The tower's gate, at the foot of the tower in the dunes: step through and you're in the hall of Celaeno.</summary>
    public class Building_TowerGate : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 60;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            yield return Opt(p, "RZ_EnterTower".Translate());
        }

        public override void Use(Pawn p, int mode)
        {
            TowerInterior t = Tower;
            if (t == null || !t.active) return;
            bool first = !t.entered;
            t.entered = true;
            TowerInterior.MoveParty(p, TowerInterior.Arrival(Map, TowerFloor.Celaeno, null));
            Sfx.Play(RZ_TowerInDefOf.RZ_Sfx_TowerStep, p);
            if (first) Find.LetterStack.ReceiveLetter("RZ_EnteredLabel".Translate(), "RZ_Entered".Translate(), LetterDefOf.NeutralEvent, p);
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string add = Tower?.Progress();
            return add.NullOrEmpty() ? s : (s.NullOrEmpty() ? add : s + "\n" + add);
        }
    }

    /// <summary>The way back out to the dunes. Walking out on an exam breaks the tower's rules.</summary>
    public class Building_TowerExit : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 60;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            yield return Opt(p, "RZ_LeaveTower".Translate());
        }

        public override void Use(Pawn p, int mode)
        {
            TowerInterior t = Tower;
            Thing gate = Map.listerThings.ThingsOfDef(RZ_TowerDefOf.RZ_TowerGate).FirstOrDefault();
            IntVec3 dest = gate != null ? gate.Position + IntVec3.South * 2 : TowerLayout.DunesCenter + IntVec3.South * 15;
            List<Pawn> moved = TowerInterior.MoveParty(p, dest);
            Sfx.Play(RZ_TowerInDefOf.RZ_Sfx_TowerStep, p);
            AugriaMap a = AugriaMap.Of(Map);
            foreach (Pawn m in moved) a?.AllowThrough(m);
            if (t == null) return;
            foreach (Pawn m in moved)
            {
                if (!t.Abandons(m)) continue;
                // Rule: do not abandon the trial. The tower's keeper sees to it.
                t.FailElectra(true);
                if (a != null && RZMod.Settings.towerShaula) a.punish.Add(m);
                Messages.Message("RZ_RuleAbandon".Translate(m.Named("PAWN")), m, MessageTypeDefOf.ThreatSmall, false);
            }
        }
    }

    // ───────────────────────── Things you use ─────────────────────────

    /// <summary>A part of the tower someone can walk up to and use: stairs, stars, doors, the pillar.</summary>
    public abstract class Building_TowerFeature : Building, ITowerUsable
    {
        public virtual int UseTicks(int mode) => 60;
        public virtual void Use(Pawn p, int mode) { }
        protected virtual IEnumerable<FloatMenuOption> Options(Pawn p) { yield break; }

        protected TowerInterior Tower => TowerInterior.Of(Map);

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(selPawn)) yield return o;
            if (selPawn?.Map != Map || selPawn.Downed) yield break;
            foreach (FloatMenuOption o in Options(selPawn)) yield return o;
        }

        protected FloatMenuOption Opt(Pawn p, string label, int mode = 0) => TowerUse.Option(p, this, label, mode);

        /// <summary>Several pawns selected: offer the same uses, and send every one of them who can.</summary>
        public override IEnumerable<FloatMenuOption> GetMultiSelectFloatMenuOptions(IEnumerable<Pawn> selPawns)
        {
            foreach (FloatMenuOption o in base.GetMultiSelectFloatMenuOptions(selPawns)) yield return o;
            List<Pawn> pawns = selPawns.Where(p => p != null && p.Map == Map && !p.Downed && p.IsColonistPlayerControlled).ToList();
            if (pawns.Count < 2) yield break;
            var byLabel = new Dictionary<string, List<System.Action>>();
            var order = new List<string>();
            foreach (Pawn p in pawns)
                foreach (FloatMenuOption o in Options(p))
                {
                    if (o?.action == null || o.Disabled) continue;
                    if (!byLabel.TryGetValue(o.Label, out var acts)) { byLabel[o.Label] = acts = new List<System.Action>(); order.Add(o.Label); }
                    acts.Add(o.action);
                }
            foreach (string label in order)
            {
                List<System.Action> acts = byLabel[label];
                yield return new FloatMenuOption(label + " (" + acts.Count + ")", () => { foreach (System.Action a in acts) a(); });
            }
        }
    }

    public class JobDriver_TowerUse : JobDriver
    {
        private ITowerUsable F => job.targetA.Thing as ITowerUsable;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil wait = Toils_General.Wait(Mathf.Max(1, F?.UseTicks(job.count) ?? 60), TargetIndex.A);
            wait.WithProgressBarToilDelay(TargetIndex.A);
            yield return wait;
            yield return Toils_General.Do(() => F?.Use(pawn, job.count));
        }
    }

    public class Building_TowerStairs : Building_TowerFeature
    {
        public TowerFloor to;

        public override string Label => "RZ_StairsTo".Translate(TowerLayout.Label(to));
        public override int UseTicks(int mode) => 45;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            if (!MayClimb(p)) { yield return new FloatMenuOption("RZ_StairsNotPassed".Translate(TowerLayout.Label(to)), null); yield break; }
            yield return Opt(p, "RZ_TakeStairs".Translate(TowerLayout.Label(to)));
        }

        /// <summary>The stair to Maia lets up only those who overcame Reid themselves.</summary>
        private bool MayClimb(Pawn p)
        {
            if (to != TowerFloor.Maia || p == null || !p.RaceProps.Humanlike) return true;
            TowerInterior t = Tower;
            // Once someone has passed Reid, the sky stair stays down for everyone who came with them.
            return t == null || t.conquered || t.electraPassed || t.electraPassers.Contains(p);
        }

        public override void Use(Pawn p, int mode)
        {
            if (!MayClimb(p)) { Messages.Message("RZ_StairsNotPassed".Translate(TowerLayout.Label(to)), p, MessageTypeDefOf.RejectInput, false); return; }
            TowerFloor? from = TowerLayout.FloorAt(Position);
            IntVec3 dest = TowerInterior.Arrival(Map, to, from);
            TowerInterior.Move(p, dest);
            if (FxManager.On) FxManager.Add(Map, new FxMist { at = p.DrawPos, radius = 1.2f, col = new Color(0.9f, 0.8f, 0.6f, 0.4f), puffs = 6, life = 1.2f });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref to, "to");
        }
    }

    public class Building_TowerRules : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 120;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_ReadRules".Translate()); }
        public override void Use(Pawn p, int mode) =>
            Find.LetterStack.ReceiveLetter("RZ_TowerRulesLabel".Translate(), "RZ_TowerRules".Translate(), LetterDefOf.NeutralEvent, this);
    }

    public class Building_TowerCache : Building_TowerFeature
    {
        public bool looted;

        private bool Buried => def == RZ_TowerInDefOf.RZ_TowerCache;
        public override int UseTicks(int mode) => Buried ? 300 : 150;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            if (!looted) yield return Opt(p, (Buried ? "RZ_SearchCache" : "RZ_OpenChest").Translate());
        }

        public override void Use(Pawn p, int mode)
        {
            if (looted) return;
            looted = true;
            var loot = new List<Thing>();
            Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = Rand.Range(120, 420);
            loot.Add(silver);
            string[] pool = { "RZ_MagicCrystal", "RZ_TimeCrystal", "RZ_DragonJewel", "MedicineUltratech", "Gold" };
            for (int i = 0; i < 2; i++)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(pool.RandomElement());
                if (d == null) continue;
                Thing t = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                t.stackCount = Mathf.Min(d.stackLimit, d == ThingDefOf.Gold ? Rand.Range(20, 60) : Rand.Range(1, 5));
                loot.Add(t);
            }
            if (Rand.Chance(0.35f) && Grimoires.All.Count > 0) loot.Add(ThingMaker.MakeThing(Grimoires.All.Where(g => !Grimoires.Forbidden(g)).RandomElementWithFallback(Grimoires.All[0])));
            // There's only one great spirit's pendant in the world: a rare find, and never a second.
            if (RZ_IceDefOf.RZ_PuckCrystal != null && Rand.Chance(0.08f) && !PuckPendantWarden.Exists()) loot.Add(ThingMaker.MakeThing(RZ_IceDefOf.RZ_PuckCrystal));
            foreach (Thing t in loot) GenPlace.TryPlaceThing(t, p.Position, Map, ThingPlaceMode.Near);
            Messages.Message((Buried ? "RZ_CacheFound" : "RZ_ChestFound").Translate(p.Named("PAWN"), string.Join(", ", loot.Select(t => t.LabelCap))), new LookTargets(loot), MessageTypeDefOf.PositiveEvent, false);
        }

        public override string GetInspectString() => looted ? "RZ_CacheEmpty".Translate().ToString() : base.GetInspectString();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref looted, "looted");
        }
    }

    /// <summary>The well on Shaula's floor. The water's clean, and clears the head of miasma.</summary>
    public class Building_TowerWell : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 180;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_DrinkWell".Translate()); }

        public override void Use(Pawn p, int mode) => Drink(p, Map);

        public static void Drink(Pawn p, Map map)
        {
            HediffDef sick = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MiasmaSickness");
            Hediff h = sick == null ? null : p.health.hediffSet.GetFirstHediffOfDef(sick);
            if (h != null) h.Severity -= 0.35f;
            if (p.needs?.food != null) p.needs.food.CurLevel += p.needs.food.MaxLevel * 0.25f;
            if (p.needs?.rest != null) p.needs.rest.CurLevel += 0.15f;
            MoteMaker.ThrowText(p.DrawPos, map, "RZ_WellDrunk".Translate(), new Color(0.6f, 0.85f, 1f), 2.5f);
        }
    }

    // ───── Taygeta ─────

    public class Building_TaygetaMonolith : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 150;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, (Tower?.taygeta2 == true && Tower?.taygetaPassed != true ? "RZ_TouchMonolith" : "RZ_ReadMonolith").Translate()); }

        public override void Use(Pawn p, int mode)
        {
            TowerInterior t = Tower;
            if (t == null) return;
            if (t.taygeta2 && !t.taygetaPassed) { TaygetaHall.Split(t, p, this); return; }
            if (t.taygetaPassed) Find.LetterStack.ReceiveLetter("RZ_TaygetaLabel".Translate(), "RZ_TaygetaDone".Translate(), LetterDefOf.NeutralEvent, this);
            else Find.LetterStack.ReceiveLetter("RZ_TaygetaLabel".Translate(), "RZ_TaygetaRiddle".Translate(), LetterDefOf.NeutralEvent, this);
        }
    }

    public class Building_ExamStar : Building_TowerFeature
    {
        public int index;

        public override string Label => "RZ_StarLabel".Translate(("RZ_StarKind_" + def.defName).Translate());
        public override int UseTicks(int mode) => 120;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            if (Tower != null && !Tower.taygetaPassed) yield return Opt(p, (Tower.taygeta2 ? "RZ_TouchMonolith" : "RZ_TouchStar").Translate());
        }

        public override void Use(Pawn p, int mode) => Tower?.TouchStar(p, this);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref index, "index");
        }
    }

    // ───── Electra ─────

    public class Building_ElectraSword : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 90;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            TowerInterior t = Tower;
            if (t == null) yield break;
            if (t.electraPassed && t.electraPassers.Contains(p)) { yield return new FloatMenuOption("RZ_ElectraDone".Translate(), null); yield break; }
            if (t.ElectraActive) yield break;
            if (Find.TickManager.TicksGame < t.nextElectra) { yield return new FloatMenuOption("RZ_ElectraRest".Translate((t.nextElectra - Find.TickManager.TicksGame).ToStringTicksToPeriod()), null); yield break; }
            if (!p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) || p.WorkTagIsDisabled(WorkTags.Violent)) { yield return new FloatMenuOption("RZ_ElectraCannot".Translate(), null); yield break; }
            yield return Opt(p, "RZ_ElectraRuleStep".Translate(), 1);
            yield return Opt(p, "RZ_ElectraRuleEndure".Translate(), 2);
        }

        public override void Use(Pawn p, int mode) => Tower?.StartElectra(p, mode, this);
    }

    // ───── Maia ─────

    public class Building_MaiaPillar : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 900;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            TowerInterior t = Tower;
            if (t == null) yield break;
            if (t.conquered) yield break;
            yield return Opt(p, "RZ_ClimbPillar".Translate());
            yield return new FloatMenuOption("RZ_PillarHandprints".Translate(), null);
        }

        public override void Use(Pawn p, int mode) => Tower?.Conquer(p);
    }

    // ───── The Sand Palace ─────

    public class Building_PalaceDoor : Building_TowerFeature
    {
        public int index = 1;

        public override string Label => (Tower?.palace2 == true ? "RZ_PalaceIronDoorLabel" : "RZ_PalaceDoorLabel").Translate(index);
        public override int UseTicks(int mode) => 240;

        protected override IEnumerable<FloatMenuOption> Options(Pawn p)
        {
            yield return Opt(p, (Tower?.palace2 == true ? "RZ_TouchIronDoor" : "RZ_OpenDoor").Translate(index, TowerInterior.Keys(Map)));
        }

        public override string GetInspectString() => "RZ_DoorNeeds".Translate(index, TowerInterior.Keys(Map));

        public override void Use(Pawn p, int mode)
        {
            int keys = TowerInterior.Keys(Map);
            if (keys < index)
            {
                // The palace has no use for those without keys: they find themselves back in the hall.
                TowerInterior.Move(p, TowerInterior.Arrival(Map, TowerFloor.Celaeno, null));
                Messages.Message("RZ_PalaceRejects".Translate(p.Named("PAWN"), index, keys), p, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Map map = Map;
            IntVec3 at = Position;
            int i = index;
            TowerInterior t = Tower;
            Destroy();
            // The brick either side was drawn joined to it: redraw it with an open end.
            map.mapDrawer.MapMeshDirty(at, MapMeshFlagDefOf.Buildings, true, false);
            if (t?.palace2 == true)
            {
                // It doesn't swing open: it fades, like a wall that was never there.
                t.palaceDoorsOpen++;
                if (FxManager.On) FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = 1.6f, col = new Color(0.72f, 0.75f, 0.8f, 0.6f), puffs = 8, life = 1.6f });
            }
            else GenSpawn.Spawn(RZ_TowerInDefOf.RZ_PalaceDoorOpen, at, map);
            TowerInterior.PalaceReward(p, i, at, map);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref index, "index", 1);
        }
    }

    // ───────────────────────── Books of the Dead ─────────────────────────

    public enum DeadKind { Colonist, Relative, Famous, Stranger, Reid, Witch, OldWitch }

    /// <summary>"Read the Book of Emilia", not "Read the Book of the Dead": with several books in one cell the game
    /// shows only one of any options that read the same, so each book's needs its own name in it.</summary>
    public class CompUsable_BookOfDead : CompUsable
    {
        protected override string FloatMenuOptionLabel(Pawn pawn)
        {
            string who = parent.TryGetComp<CompBookOfDead>()?.who;
            return who.NullOrEmpty() ? base.FloatMenuOptionLabel(pawn) : "RZ_ReadBookOf".Translate(who).ToString();
        }
    }

    public class CompBookOfDead : CompUseEffect
    {
        public string who;
        public DeadKind kind;
        public Pawn dead;
        public List<SkillDef> skills = new List<SkillDef>();
        public List<int> levels = new List<int>();
        public List<int> readers = new List<int>();
        public bool full;
        public int ownIndex;   // a holder's own book: which death it is (they're found in order)

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            // Rule three: do not disrespect the library.
            if (mode != DestroyMode.Vanish && previousMap != null) TaygetaHall.Disrespected(previousMap, who);
        }

        public override string TransformLabel(string label) => who.NullOrEmpty() ? label : "RZ_BookOf".Translate(who);

        public override string CompInspectStringExtra()
        {
            if (who.NullOrEmpty()) return null;
            return ("RZ_BookKind_" + kind).Translate();
        }

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (readers.Contains(p.thingIDNumber)) return "RZ_BookReadAlready".Translate();
            switch (kind)
            {
                case DeadKind.Stranger: return "RZ_DeadBookBlank".Translate();
                case DeadKind.Relative:
                case DeadKind.Colonist:
                    if (!TaygetaHall.Knew(p, dead, kind == DeadKind.Colonist) && !Patchwork.Readable(p, dead)) return "RZ_DeadBookBlank".Translate();
                    break;
                case DeadKind.Famous:
                    if (!TaygetaHall.Entangled(p)) return "RZ_DeadBookBlank".Translate();
                    break;
                case DeadKind.OldWitch:
                    // Only someone who sat at the Witches' tea party ever met them.
                    if (!RBDComponent.IsHolder(p)) return "RZ_DeadBookBlank".Translate();
                    break;
                case DeadKind.Witch:
                    string notYet = CorridorEvents.NotYet(p, this);
                    if (notYet != null) return notYet;
                    break;
            }
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn r)
        {
            base.DoEffect(r);
            readers.Add(r.thingIDNumber);
            Map map = r.MapHeld;
            switch (kind)
            {
                case DeadKind.Reid:
                    // While his soul is held for the Electra exam, his book is empty. Someone who has met him there,
                    // opening it, falls through the empty pages into the Corridor of Memories itself.
                    if (!TaygetaHall.ReidFreed())
                    {
                        readers.Remove(r.thingIDNumber);
                        if (TaygetaHall.MetReid(r)) { TaygetaHall.Corridor(r); return; }
                        Messages.Message("RZ_ReidBookEmpty".Translate(), r, MessageTypeDefOf.NeutralEvent, false);
                        return;
                    }
                    r.skills?.Learn(SkillDefOf.Melee, 30000f, true);
                    if (RZ_TowerInDefOf.RZ_ReidLesson != null) r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_TowerInDefOf.RZ_ReidLesson);
                    Find.LetterStack.ReceiveLetter("RZ_ReidBookLabel".Translate(), "RZ_ReidBook".Translate(r.Named("PAWN")), LetterDefOf.PositiveEvent, r);
                    if (r.Faction == Faction.OfPlayer) Window_DeadBookCinematic.Begin(r, this);
                    return;
                case DeadKind.Witch:
                    // Their own deaths, one book each: the holder lives through them again, in order.
                    if (RBDComponent.IsHolder(r)) { CorridorEvents.OwnBookRead(r, this); parent.Destroy(); return; }
                    Witch(r);
                    return;
            }
            // A soul destroyed outright (by the Yang Sword or Zeam) never reached Od Lagna: nothing was written.
            if (dead != null && DeadBookMemory.SoulGone(dead))
            {
                readers.Remove(r.thingIDNumber);
                Messages.Message("RZ_BookSoulGone".Translate(who), r, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            // The closer they were, the more of the life the book shows (and the more it takes).
            full = (kind == DeadKind.Colonist || kind == DeadKind.Relative) && (TaygetaHall.Strong(r, dead) || Patchwork.Killed(r, dead));
            bool again = RZ_TaygetaDefOf.RZ_SoulTorn != null && r.health.hediffSet.HasHediff(RZ_TaygetaDefOf.RZ_SoulTorn);
            TaygetaHall.Encounter(r, dead);
            float total = 0f;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i] == null || r.skills?.GetSkill(skills[i]) == null || r.skills.GetSkill(skills[i]).TotallyDisabled) continue;
                float xp = (full ? 1200f : 500f) * levels[i];
                r.skills.Learn(skills[i], xp, true);
                total += xp;
            }
            if (RZ_TowerInDefOf.RZ_ReadTheDead != null) r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_TowerInDefOf.RZ_ReadTheDead);
            TaygetaHall.TornOut(r);
            CorridorEvents.Bleed(r, who, full, again);
            // Living another's whole life does things to a person. Ezzo's trick: read it as a scholar, not as yourself.
            float risk = full ? 0.45f : 0.15f;
            if ((r.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) >= 12) risk *= 0.35f;
            bool lost = RZ_TowerInDefOf.RZ_DeadPresence != null && Rand.Chance(risk);
            if (lost) r.health.AddHediff(RZ_TowerInDefOf.RZ_DeadPresence);
            string text = (lost ? "RZ_BookReadLost" : "RZ_BookRead").Translate(r.Named("PAWN"), who.Named("WHO"), Skills().Named("SKILLS"));
            text += "\n\n" + (full ? "RZ_BookDepthFull" : "RZ_BookDepthOutline").Translate(r.Named("PAWN"), who.Named("WHO"));
            string met = TaygetaHall.EncounterText(r, dead);
            if (!met.NullOrEmpty()) text += "\n\n" + met;
            // Read one too soon after another, and they black out (as Ezzo did, more than once).
            if (again && Rand.Chance(0.5f)) { r.health.AddHediff(HediffDefOf.Anesthetic); text += "\n\n" + "RZ_BookPassOut".Translate(r.Named("PAWN")); }
            string felt = ElectraHall.FeelTheirDeath(r, this);
            if (!felt.NullOrEmpty()) text += "\n\n" + felt;
            if (kind == DeadKind.OldWitch) text = TaygetaHall.WitchStory(who, r) + "\n\n" + text;
            string piece = Patchwork.OnRead(r, this);
            if (!piece.NullOrEmpty()) text += "\n\n" + piece;
            Find.LetterStack.ReceiveLetter("RZ_BookReadLabel".Translate(who), text,
                lost ? LetterDefOf.NegativeEvent : LetterDefOf.PositiveEvent, r);
            if (r.Faction == Faction.OfPlayer) Window_DeadBookCinematic.Begin(r, this);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;
            if (readers.Count == 0 || who.NullOrEmpty()) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_LifeOpen".Translate(),
                defaultDesc = "RZ_LifeOpenDesc".Translate(who),
                icon = parent.def.uiIcon,
                action = () => Find.WindowStack.Add(new Window_LifeOfTheDead(this, null)),
            };
        }

        private string Skills() => string.Join(", ", skills.Where(s => s != null).Select(s => s.skillLabel));

        /// <summary>Her book. It should not be here. It is full of one sentence.</summary>
        private void Witch(Pawn r)
        {
            Map map = r.MapHeld;
            HediffDef sick = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MiasmaSickness");
            if (map != null)
            {
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(r.PositionHeld, map, 12f, true).OfType<Pawn>().Where(x => x.RaceProps.IsFlesh))
                    if (sick != null) { Hediff h = p.health.hediffSet.GetFirstHediffOfDef(sick) ?? p.health.AddHediff(sick); h.Severity += p == r ? 0.5f : 0.2f; }
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxMist { at = r.DrawPos, radius = 7f, col = new Color(0.08f, 0.02f, 0.1f, 0.8f), puffs = 30, life = 4f });
                    FxManager.Add(map, new FxWaves { at = r.DrawPos, radius = 9f, col = new Color(0.3f, 0.1f, 0.4f), count = 4, shade = true });
                }
                FxManager.Shake(2.5f);
            }
            if (!RBDComponent.IsHolder(r))
            {
                // The Witch of Envy comes for whoever read his deaths. Her hands close on them.
                for (int i = 0; i < 3; i++) r.TakeDamage(new DamageInfo(DamageDefOf.Crush, Rand.Range(8f, 14f), 0.5f, -1f, null));
                if (!r.Dead) r.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, "RZ_WitchBookReason".Translate(), true);
            }
            Find.LetterStack.ReceiveLetter("RZ_WitchBookLabel".Translate(), "RZ_WitchBook".Translate(r.Named("PAWN")), LetterDefOf.ThreatBig, r);
            parent.Destroy();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref who, "who");
            Scribe_Values.Look(ref kind, "kind");
            Scribe_References.Look(ref dead, "dead", true);
            Scribe_Collections.Look(ref skills, "skills", LookMode.Def);
            Scribe_Collections.Look(ref levels, "levels", LookMode.Value);
            Scribe_Collections.Look(ref readers, "readers", LookMode.Value);
            Scribe_Values.Look(ref full, "full");
            Scribe_Values.Look(ref ownIndex, "ownIndex");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                skills ??= new List<SkillDef>();
                levels ??= new List<int>();
                readers ??= new List<int>();
                while (levels.Count < skills.Count) levels.Add(5);
            }
        }
    }

    // ───────────────────────── The tower's state ─────────────────────────

    public partial class TowerInterior : MapComponent
    {
        public bool active, entered, taygetaPassed, electraPassed, conquered, maiaWoken, booksMade, doors78, fogged, fix79;
        public bool palace2, pitFallen, pitHorse, greenRoom, taygeta2, taygetaSplit, electra2, smelled;
        public int palaceDoorsOpen;
        public int nextCloud;
        public int pitSince = -1;
        public int taygetaFails, nextElectra = -1;
        public Pawn examinee, reid, examiner;
        public int rule, examEnds = -1, hits;
        public List<Pawn> electraPassers = new List<Pawn>();
        public List<Pawn> reidMet = new List<Pawn>();
        public bool electraBloom;

        public TowerInterior(Map map) : base(map) { }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if (!active) return;
            // Saves from before 0.66 placed the tower's fixtures facing south, which drew them upside down.
            foreach (Thing t in map.listerThings.AllThings.ToList())
                if (t.def.category == ThingCategory.Building && !t.def.rotatable && t.Rotation != Rot4.North && t.def.defName.StartsWith("RZ_") && t.def.size == IntVec2.One)
                    t.Rotation = Rot4.North;
            // 0.66-0.72 moved the way up to Electra into the library. It belongs on Shaula's floor, hidden until
            // Taygeta is passed, and Electra's stair leads back down there.
            foreach (Thing t in map.listerThings.AllThings)
                if (t is Building_TowerStairs s && s.to == TowerFloor.Taygeta && TowerLayout.On(s.Position, TowerFloor.Electra)) s.to = TowerFloor.Alcyone;
            // (0.79: and if the hall still only shows "something odd" after Taygeta was passed, show the stair now.)
            if (taygetaPassed && (!map.listerThings.AllThings.Any(t => t is Building_TowerStairs s && s.to == TowerFloor.Electra && TowerLayout.On(s.Position, TowerFloor.Alcyone))
                                  || (RZ_TowerHallDefOf2.RZ_HiddenStairs != null && map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_HiddenStairs).Any())))
                RevealElectraStairs();
            // 0.78: real doors in the hall on Shaula's floor, and fog over everything inside not yet seen.
            if (!doors78)
            {
                doors78 = true;
                if (RZ_HallDefOf.RZ_ShaftHole != null && map.listerThings.ThingsOfDef(RZ_HallDefOf.RZ_ShaftHole).Any())
                    try { TowerHalls.ShaulaHallDoors(map); } catch (System.Exception e) { Log.Warning("[Re:Zero] Tower doors: " + e.Message); }
            }
            // 0.79: lamps, beds, windows in the walls, the crawl-through gap and the balcony's hole put right, solid
            // walls between the rooms, low bookcases in the library.
            if (!fix79)
            {
                fix79 = true;
                TowerFurnish.All(map);
            }
            // 0.80 took away the stair back down from Maia by mistake: put one back wherever it's missing.
            if (RZ_TowerInDefOf.RZ_MaiaPillar != null && map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_MaiaPillar).Any()
                && !map.listerThings.AllThings.Any(t => t is Building_TowerStairs s && s.to == TowerFloor.Electra && TowerLayout.On(t.Position, TowerFloor.Maia)))
            {
                IntVec3 at = TowerLayout.Center(TowerFloor.Maia) + new IntVec3(0, 0, -13);
                if (at.GetEdifice(map) != null || !at.Standable(map))
                    at = GenRadial.RadialCellsAround(at, 3f, true).FirstOrDefault(x => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null);
                if (at.IsValid) TowerBuilder.Stairs(map, at, false, TowerFloor.Electra);
            }
            if (!fogged)
            {
                fogged = true;
                try { TowerFog.FogInterior(map); } catch (System.Exception e) { Log.Warning("[Re:Zero] Tower fog: " + e.Message); }
            }
        }
        public static TowerInterior Of(Map map) => map?.GetComponent<TowerInterior>();
        public bool ElectraActive => examinee != null && reid != null;

        public static bool AnyElectra() => Find.Maps.Any(m => Of(m)?.electraPassed == true);

        public static void Move(Pawn p, IntVec3 dest)
        {
            if (p?.Map == null) return;
            if (!dest.Standable(p.Map)) dest = CellFinder.RandomClosewalkCellNear(dest, p.Map, 3);
            bool drafted = p.Drafted;
            p.jobs?.StopAll();
            p.Position = dest;
            p.Notify_Teleported(true, false);
            if (drafted && p.drafter != null) p.drafter.Drafted = true;
            try
            {
                if (TowerFog.Interior(dest)) TowerFog.Reveal(p.Map, dest);
                else if (dest.Fogged(p.Map)) FloodFillerFog.FloodUnfog(dest, p.Map);
            }
            catch { }
        }

        /// <summary>Move a pawn, and bring along the drafted colonists and the colony's animals standing near them.</summary>
        public static List<Pawn> MoveParty(Pawn p, IntVec3 dest)
        {
            var party = new List<Pawn> { p };
            if (p?.Map == null) return party;
            foreach (Pawn o in p.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
                if (o != p && !o.Downed && o.Position.InHorDistOf(p.Position, 6f) && (o.Drafted || (o.RaceProps.Animal && o.Faction == Faction.OfPlayer)))
                    party.Add(o);
            Map map = p.Map;
            foreach (Pawn m in party)
            {
                IntVec3 at = m == p ? dest : CellFinder.RandomClosewalkCellNear(dest, map, 3, c => TowerLayout.Inside(c) == TowerLayout.Inside(dest));
                Move(m, at);
            }
            return party;
        }

        /// <summary>Where you come out on a floor: by the stairs that lead back where you came from, or the middle.</summary>
        public static IntVec3 Arrival(Map map, TowerFloor to, TowerFloor? from)
        {
            if (from != null)
                foreach (Thing t in map.listerThings.AllThings)
                    if (t is Building_TowerStairs s && s.to == from.Value && TowerLayout.On(s.Position, to))
                    {
                        foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(s).InRandomOrder())
                            if (c.InBounds(map) && c.Standable(map)) return c;
                    }
            if (to == TowerFloor.Celaeno)
            {
                // In front of the great door, on whichever side of it the hall is (it moved to the north wall in 0.68).
                Thing ex = map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_TowerExit).FirstOrDefault();
                if (ex != null)
                {
                    IntVec3 c0 = TowerLayout.Center(TowerFloor.Celaeno);
                    IntVec3 n = ex.Position + IntVec3.North * 2, s = ex.Position + IntVec3.South * 2;
                    return n.DistanceToSquared(c0) < s.DistanceToSquared(c0) ? n : s;
                }
            }
            // Shaula's floor has the stairwell open in the middle of it.
            int back = to == TowerFloor.Alcyone ? 7 : 3;
            return CellFinder.RandomClosewalkCellNear(TowerLayout.Center(to) + IntVec3.South * back, map, 4);
        }

        public static int Keys(Map map)
        {
            int n = 0;
            if (map == null) return 0;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
            {
                n += WitchFactorUtility.FactorsOf(p).Count();
                if (RBDComponent.IsHolder(p) && !WitchFactorUtility.FactorsOf(p).Any(f => f.Sin?.defName == "RZ_Envy")) n++;
                if (RZ_ArsenalDefOf.RZ_Domain != null && p.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_Domain) == true) n++;
            }
            return n;
        }

        public string Progress()
        {
            if (conquered) return "RZ_TowerProgressDone".Translate();
            string Mark(bool b) => b ? "✓" : "·";
            return "RZ_TowerProgress".Translate(Mark(taygetaPassed), Mark(electraPassed), Mark(conquered));
        }

        public bool Abandons(Pawn p) => !conquered && (p == examinee || (maiaWoken && examiner != null && examiner.Spawned && !examiner.Downed));

        public override void MapComponentTick()
        {
            if (!active) return;
            int now = Find.TickManager.TicksGame;
            // Room by room: step into somewhere still hidden and it shows, up to its walls and doors.
            if (now % 20 == 3) TowerFog.Explore(map);
            if (now % 60 != 17) return;
            if (now % 240 == 17) GreenRoom();
            if (palace2) PalaceEvents.Tick(this, map, now);
            if (electra2) ElectraHall.Ambient(this, map, now);
            BalconyEvents.Tick(map, now);
            if (palace2) PalaceEvents.Miasma(this, map, now);
            if (ElectraActive) ElectraTick(now);
            if (!maiaWoken && !conquered && map.mapPawns.FreeColonistsSpawned.Any(p => TowerLayout.On(p.Position, TowerFloor.Maia))) WakeMaia();
            if (!conquered && examiner != null && examiner.Spawned && !examiner.Dead) MaiaTick(now);
            if (!taygetaPassed && taygetaFails >= 3 && now % 600 == 17 && FxManager.On && Find.CurrentMap == map)
            {
                Thing rigel = map.listerThings.AllThings.FirstOrDefault(t => t is Building_ExamStar s && s.index == TowerLayout.Rigel);
                if (rigel != null) FxManager.Add(map, new FxWaves { at = rigel.DrawPos, col = new Color(0.7f, 0.85f, 1f), radius = 1.6f, count = 2 });
            }
        }

        /// <summary>The Green Room: lie on its moss and wounds close. Rem slept here for a year in another life.</summary>
        private void GreenRoom()
        {
            int healed = 0;
            HediffDef sick = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MiasmaSickness");
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (healed >= 4) break;
                TerrainDef under = map.terrainGrid.TerrainAt(p.Position);
                if (p.Faction != Faction.OfPlayer || (under != RZ_TowerInDefOf.RZ_GreenMoss && under != RZ_HallDefOf.RZ_GreenPlaza)) continue;
                bool any = false;
                foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Take(3).ToList()) { inj.Heal(0.8f); any = true; }
                if (sick != null) { Hediff h = p.health.hediffSet.GetFirstHediffOfDef(sick); if (h != null) { h.Severity -= 0.02f; any = true; } }
                if (!any) continue;
                healed++;
                if (FxManager.On && Rand.Chance(0.3f)) FleckMaker.ThrowMetaIcon(p.Position, map, FleckDefOf.HealingCross);
            }
        }

        // ───── Taygeta ─────

        public void TouchStar(Pawn p, Building_ExamStar star)
        {
            if (taygetaPassed) return;
            if (star.index == TowerLayout.Rigel) { PassTaygeta(p); return; }
            taygetaFails++;
            if (taygeta2) { TaygetaHall.Reset(this, p); return; }
            p.stances?.stunner?.StunFor(240, null, false);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = star.DrawPos, col = taygeta2 ? new Color(0.15f, 0.15f, 0.18f) : new Color(1f, 0.3f, 0.25f), radius = 3f, count = 2, shade = taygeta2 });
            string key = taygeta2 ? (taygetaFails >= 3 ? "RZ_MonolithWrongHint" : "RZ_MonolithWrong") : (taygetaFails >= 3 ? "RZ_TaygetaWrongHint" : "RZ_TaygetaWrong");
            Messages.Message(key.Translate(p.Named("PAWN")), star, MessageTypeDefOf.RejectInput, false);
        }

        public void PassTaygeta(Pawn p)
        {
            taygetaPassed = true;
            WorldObject_Watchtower w = Watchtower.TowerOf(map);
            if (w != null) w.taygeta = true;
            IntVec3 c = TowerLayout.Center(TowerFloor.Taygeta);
            foreach (Thing t in map.listerThings.AllThings.Where(t => t is Building_ExamStar).ToList())
            {
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = t.DrawPos, col = new Color(0.8f, 0.9f, 1f), radius = 0.8f, sparks = 8 });
                t.Destroy();
            }
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.ToVector3Shifted(), col = new Color(0.85f, 0.92f, 1f), radius = 18f, count = 4 });
            // The way up first: whatever happens rebuilding the library, the stair must show.
            RevealElectraStairs();
            try
            {
                if (taygeta2) TaygetaHall.Library(this, map);
                else Library();
            }
            catch (System.Exception e) { Log.Error("[Re:Zero] Building the Taygeta library failed: " + e); }
            if (p != null)
            {
                p.skills?.Learn(SkillDefOf.Intellectual, 4000f, true);
                Find.LetterStack.ReceiveLetter("RZ_TaygetaPassLabel".Translate(), (taygeta2 ? "RZ_TaygetaPass2" : "RZ_TaygetaPass").Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, new TargetInfo(c, map));
            }
        }

        public void RevealElectraStairs()
        {
            // On Shaula's floor, where the magic hid it: until Taygeta is passed, no one, not even the tower's keeper,
            // notices the stair is there at all.
            IntVec3 a = TowerHalls.HiddenStairCell(map);
            if (RZ_TowerHallDefOf2.RZ_HiddenStairs != null)
                foreach (Thing hint in map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_HiddenStairs).ToList()) { a = hint.Position; hint.Destroy(); }
            if (map.listerThings.AllThings.Any(t => t is Building_TowerStairs s && s.to == TowerFloor.Electra && TowerLayout.On(s.Position, TowerFloor.Alcyone))) return;
            // In the library (where saves from 0.66-0.72 put it): it doesn't belong there. (Not Maia's stair back down:
            // that one leads to Electra too, and must stay.)
            foreach (Thing old in map.listerThings.AllThings.Where(t => t is Building_TowerStairs s && s.to == TowerFloor.Electra && TowerLayout.On(t.Position, TowerFloor.Taygeta)).ToList()) old.Destroy();
            if (a.GetEdifice(map) != null || !a.Standable(map))
                a = GenRadial.RadialCellsAround(a, 4f, true).FirstOrDefault(x => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && TowerLayout.On(x, TowerFloor.Alcyone));
            if (!a.IsValid) return;
            TowerBuilder.Stairs(map, a, true, TowerFloor.Electra);
            if (FxManager.On) FxManager.Add(map, new FxMist { at = a.ToVector3Shifted(), radius = 2f, col = new Color(0.9f, 0.8f, 0.6f, 0.5f) });
        }

        /// <summary>The library opens: shelves of the Books of the Dead.</summary>
        private void Library()
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Taygeta);
            var shelves = new List<Thing>();
            foreach (int side in new[] { -1, 1 })
                for (int col = 0; col < 2; col++)
                    for (int z = -7; z <= 7; z++)
                    {
                        IntVec3 at = c + new IntVec3(side * (13 + col * 2), 0, z);
                        if (!at.InBounds(map) || at.GetEdifice(map) != null || !at.InHorDistOf(c, TowerLayout.Radius(TowerFloor.Taygeta) - 1)) continue;
                        Thing s = TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_DeadShelf, at, map);
                        if (s != null) shelves.Add(s);
                    }
            if (booksMade) return;
            booksMade = true;
            List<Thing> books = MakeBooks();
            var cells = shelves.Select(s => s.Position).InRandomOrder().ToList();
            for (int i = 0; i < books.Count; i++)
            {
                IntVec3 at = i < cells.Count ? cells[i] : c;
                GenPlace.TryPlaceThing(books[i], at, map, ThingPlaceMode.Near);
            }
        }

        public static readonly (string who, string skill, int lv, string skill2, int lv2)[] Famous =
        {
            ("Theresia van Astrea", "Melee", 20, "Social", 9),
            ("Fourier Lugunica", "Social", 13, "Melee", 8),
            ("Petelgeuse Romanée-Conti", "Intellectual", 12, "Social", 11),
            ("Regulus Corneas", "Social", 6, "Melee", 5),
            ("Ryuzu Meyer", "Plants", 15, "Intellectual", 10),
            ("Hector of Melancholy", "Intellectual", 16, "Shooting", 7),
            ("Flugel", "Plants", 18, "Construction", 15),
        };

        public List<Thing> MakeBooks()
        {
            var books = new List<Thing>();
            var seen = new HashSet<Pawn>();
            var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.ToList();
            foreach (Pawn d in Find.WorldPawns.AllPawnsDead.Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>().Select(x => x.InnerPawn)))
            {
                if (d == null || !d.RaceProps.Humanlike || d.skills == null || !seen.Add(d) || DeadBookMemory.SoulGone(d)) continue;
                bool colonist = d.Faction == Faction.OfPlayer || d.HostFaction == Faction.OfPlayer;
                bool relative = !colonist && colonists.Any(c => c.relations != null && c.relations.RelatedPawns.Contains(d));
                if (!colonist && !relative) continue;
                books.Add(Book(d.LabelShort, colonist ? DeadKind.Colonist : DeadKind.Relative, d,
                    d.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Take(3).Select(s => (s.def, s.Level))));
                if (books.Count >= 30) break;
            }
            foreach (var f in Famous.InRandomOrder().Take(5))
            {
                var list = new List<(SkillDef, int)>();
                SkillDef a = DefDatabase<SkillDef>.GetNamedSilentFail(f.skill), b = DefDatabase<SkillDef>.GetNamedSilentFail(f.skill2);
                if (a != null) list.Add((a, f.lv));
                if (b != null) list.Add((b, f.lv2));
                books.Add(Book(f.who, DeadKind.Famous, null, list));
            }
            foreach (var f in TaygetaHall.OldWitches.InRandomOrder().Take(2))
                books.Add(Book(f.who, DeadKind.OldWitch, null, TaygetaHall.SkillsOf(f)));
            // Everyone who ever died has a book here. Nearly all of them are strangers.
            for (int i = 0, n = taygeta2 ? Rand.RangeInclusive(70, 90) : Rand.RangeInclusive(8, 14); i < n; i++)
                books.Add(Book(StrangerName(), DeadKind.Stranger, null, new List<(SkillDef, int)>()));
            books.Add(Book("Reid Astrea", DeadKind.Reid, null, new List<(SkillDef, int)>()));
            if (PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Any(RBDComponent.IsHolder))
            {
                Pawn holder = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.First(RBDComponent.IsHolder);
                int deaths = Mathf.Clamp(RBDComponent.Instance?.loops ?? 0, 1, 5);
                for (int i = 0; i < deaths; i++)
                {
                    Thing own = Book("RZ_HolderBook".Translate(holder.LabelShort, i + 1), DeadKind.Witch, null, new List<(SkillDef, int)>());
                    CompBookOfDead oc = own.TryGetComp<CompBookOfDead>();
                    if (oc != null) oc.ownIndex = i + 1;
                    books.Add(own);
                }
            }
            return books;
        }

        private static readonly string[] First = { "Aldo", "Bertha", "Corin", "Delia", "Edmond", "Fiora", "Gustav", "Hilde", "Ivo", "Juna", "Kasper", "Liesl", "Mathias", "Nadja", "Oskar", "Petra", "Quill", "Rosalind", "Sebald", "Tilda", "Ulrich", "Vera", "Wendel", "Ysolde" };
        private static readonly string[] Last = { "Hearthstone", "of Kararagi", "Vollachia", "of Gusteko", "Lugner", "Pristella", "Costuul", "of the dunes", "Morgenstern", "Ashdown", "Feltmark", "Greywater" };
        public static string StrangerName() => First.RandomElement() + " " + Last.RandomElement();

        public static Thing Book(string who, DeadKind kind, Pawn dead, IEnumerable<(SkillDef, int)> skills)
        {
            Thing t = ThingMaker.MakeThing(RZ_TowerInDefOf.RZ_BookOfTheDead);
            CompBookOfDead c = t.TryGetComp<CompBookOfDead>();
            if (c != null)
            {
                c.who = who;
                c.kind = kind;
                c.dead = dead;
                foreach (var (sk, lv) in skills) { c.skills.Add(sk); c.levels.Add(Mathf.Max(1, lv)); }
            }
            return t;
        }

        // ───── Electra ─────

        public void StartElectra(Pawn p, int chosenRule, Thing sword)
        {
            if (ElectraActive || p == null || electraPassers.Contains(p)) return;
            // One examinee at a time: everyone else is put out on the stairs.
            foreach (Pawn o in map.mapPawns.AllPawnsSpawned.Where(x => x != p && x.Faction == Faction.OfPlayer && TowerLayout.On(x.Position, TowerFloor.Electra)).ToList())
                Move(o, Arrival(map, TowerFloor.Alcyone, TowerFloor.Electra));
            if (electra2) ElectraHall.Bloom(this, map);
            reidMet.AddDistinct(p);
            reid = MakeReid();
            if (reid == null) { PassElectra(p); return; }
            IntVec3 at = CellFinder.RandomClosewalkCellNear(sword.Position + IntVec3.North * 4, map, 2);
            GenSpawn.Spawn(reid, at, map, Rot4.South);
            ReidOut = true;
            reid.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, null, forced: true, forceWake: true);
            examinee = p;
            rule = chosenRule;
            hits = 0;
            examEnds = Find.TickManager.TicksGame + (rule == 2 ? 3600 : GenDate.TicksPerHour * 3);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = reid.DrawPos, col = new Color(0.95f, 0.35f, 0.3f), radius = 4f, count = 3 });
                FxManager.Add(map, new FxSlash { at = reid.DrawPos, col = new Color(1f, 0.9f, 0.85f) });
            }
            Find.LetterStack.ReceiveLetter("RZ_ElectraStartLabel".Translate(), ("RZ_ElectraStart" + rule).Translate(p.Named("PAWN")), LetterDefOf.ThreatBig, reid);
        }

        internal static Pawn MakeReid()
        {
            Faction f = Faction.OfAncientsHostile ?? Find.FactionManager.RandomEnemyFaction(false, false, true);
            var req = new PawnGenerationRequest(PawnKindDefOf.Villager, f, fixedGender: Gender.Male, fixedBiologicalAge: 27f, fixedChronologicalAge: 427f,
                canGeneratePawnRelations: false, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null);
            Pawn r = PawnGenerator.GeneratePawn(req);
            r.Name = new NameTriple("Reid", "Reid", "Astrea");
            if (r.story != null) r.story.HairColor = new Color(0.75f, 0.12f, 0.1f);
            r.skills?.GetSkill(SkillDefOf.Melee)?.Let(s => s.Level = 20);
            if (r.equipment != null)
            {
                r.equipment.DestroyAllEquipment();
                ThingDef sword = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_LongSword");
                if (sword != null) r.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(sword, sword.MadeFromStuff ? ThingDefOf.Steel : null));
            }
            if (RZ_TowerInDefOf.RZ_ReidSpecter != null) r.health.AddHediff(RZ_TowerInDefOf.RZ_ReidSpecter);
            return r;
        }

        private void ElectraTick(int now)
        {
            if (examinee == null || examinee.Dead || examinee.Downed || !examinee.Spawned || examinee.Map != map || !TowerLayout.On(examinee.Position, TowerFloor.Electra)) { FailElectra(false); return; }
            // He can't be worn down: if something takes him off the field anyway, the exam simply ends.
            if (reid.Dead || reid.Downed || !reid.Spawned) { FailElectra(false); return; }
            if (rule == 2 && now >= examEnds) { PassElectra(examinee); return; }
            if (rule == 1 && now >= examEnds) { FailElectra(false); return; }
            if (!reid.InMentalState) reid.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, null, forced: true, forceWake: true);
            foreach (Pawn o in map.mapPawns.AllPawnsSpawned.Where(x => x != examinee && x != reid && x.Faction == Faction.OfPlayer && TowerLayout.On(x.Position, TowerFloor.Electra)).ToList())
            {
                Move(o, Arrival(map, TowerFloor.Alcyone, TowerFloor.Electra));
                Messages.Message("RZ_ElectraOneAtATime".Translate(), o, MessageTypeDefOf.RejectInput, false);
            }
        }

        private void VanishReid()
        {
            if (reid == null) return;
            if (reid.Spawned && FxManager.On) FxManager.Add(map, new FxMist { at = reid.DrawPos, radius = 2f, col = new Color(0.95f, 0.9f, 0.85f, 0.5f), puffs = 10 });
            if (!reid.Destroyed) reid.Destroy();
            reid = null;
        }

        public void PassElectra(Pawn p)
        {
            VanishReid();
            examinee = null;
            bool again = electraPassed;
            electraPassed = true;
            WorldObject_Watchtower w = Watchtower.TowerOf(map);
            if (w != null) w.electra = true;
            if (p != null) electraPassers.AddDistinct(p);
            p?.skills?.Learn(SkillDefOf.Melee, 8000f, true);
            if (p != null && RZ_TowerInDefOf.RZ_ReidLesson != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_TowerInDefOf.RZ_ReidLesson);
            if (again)
            {
                // The stair is already down; this one only wanted Reid's lesson.
                if (p != null) Messages.Message("RZ_ElectraPassAgain".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent, false);
                return;
            }
            IntVec3 up = TowerLayout.Center(TowerFloor.Electra) + new IntVec3(0, 0, 9);
            // A great spiral stair comes down out of the sky and touches the grass.
            if (electra2 && RZ_TowerHallDefOf2.RZ_SkyStairs != null && TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_SkyStairs, up, map) is Building_TowerStairs sky) sky.to = TowerFloor.Maia;
            else TowerBuilder.Stairs(map, up, true, TowerFloor.Maia);
            if (FxManager.On) FxManager.Add(map, new FxLightPillar { at = up.ToVector3Shifted(), radius = 1.6f, height = 9f, life = 2.4f });
            if (p != null) Find.LetterStack.ReceiveLetter("RZ_ElectraPassLabel".Translate(), "RZ_ElectraPass".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, new TargetInfo(up, map));
        }

        public void FailElectra(bool silent)
        {
            if (!ElectraActive) return;
            Pawn p = examinee;
            VanishReid();
            examinee = null;
            nextElectra = Find.TickManager.TicksGame + GenDate.TicksPerDay / 2;
            if (!silent) Find.LetterStack.ReceiveLetter("RZ_ElectraFailLabel".Translate(), "RZ_ElectraFail".Translate((p?.LabelShort ?? "?").Named("PAWN")), LetterDefOf.NegativeEvent, p);
        }

        /// <summary>Reid fights for the fun of it, not to kill: his cuts land as bruises. Counting the examinee's hits.</summary>
        public static bool ReidOut;

        private int lastClean = -9999;

        /// <summary>How tough someone is, relative to an ordinary person: Reid's bruises scale to it.</summary>
        public static float Toughness(Pawn p) =>
            Mathf.Clamp(p.HealthScale / Mathf.Max(0.08f, p.GetStatValue(StatDefOf.IncomingDamageFactor)), 1f, 30f);

        /// <summary>The chance a blow lands clean on Reid: it depends on the examinee's own skill, and nothing else.</summary>
        public static float LandChance(Pawn p) => 0.15f + 0.025f * (p?.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0);

        public static bool IsReidExam(Pawn reid, Pawn examinee)
        {
            if (!ReidOut || reid == null || examinee == null) return false;
            TowerInterior t = Of(reid.Map);
            return t != null && t.reid == reid && t.examinee == examinee;
        }

        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (!ReidOut || RZ_TowerInDefOf.RZ_ReidSpecter == null || dinfo.Amount <= 0f) return;
            if (dinfo.Instigator is Pawn a && a.health?.hediffSet?.HasHediff(RZ_TowerInDefOf.RZ_ReidSpecter) == true)
            {
                // Bruises, sized to whoever takes them: however tough a pawn is, Reid hits as hard as they can stand.
                var bruise = new DamageInfo(DamageDefOf.Blunt, Mathf.Min(dinfo.Amount, 5f) * Toughness(victim), 0f, dinfo.Angle, dinfo.Instigator, dinfo.HitPart, dinfo.Weapon);
                bruise.SetIgnoreArmor(true);
                dinfo = bruise;
                return;
            }
            if (!victim.health.hediffSet.HasHediff(RZ_TowerInDefOf.RZ_ReidSpecter)) return;
            TowerInterior t = Of(victim.Map);
            if (t == null || t.reid != victim) return;
            // Nothing wounds him. A blow that lands is a point, nothing more.
            dinfo.SetAmount(0.01f);
            if (dinfo.Instigator != t.examinee) return;
            int now = Find.TickManager.TicksGame;
            if (now - t.lastClean < 90 && now >= t.lastClean) return;
            t.lastClean = now;
            t.hits++;
            MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_ReidHit".Translate(t.hits), new Color(1f, 0.85f, 0.5f), 2f);
            if (t.rule == 1 && t.hits >= 3) t.PassElectra(t.examinee);
        }

        // ───── Maia ─────

        private void WakeMaia()
        {
            maiaWoken = true;
            IntVec3 c = TowerLayout.Center(TowerFloor.Maia);
            Pawn d = Dragons.Husk(RZ_DragonDefOf.RZ_Volcanica, true);
            if (d == null || d.Spawned || !Find.WorldPawns.Contains(d) || Dragons.InUse(d))
            {
                Find.LetterStack.ReceiveLetter("RZ_MaiaSilentLabel".Translate(), "RZ_MaiaSilent".Translate(), LetterDefOf.NeutralEvent, new TargetInfo(c, map));
                return;
            }
            if (RZ_TowerDefOf.RZ_MaiaExaminer != null) d.health.AddHediff(RZ_TowerDefOf.RZ_MaiaExaminer);
            Dragons.Arrive(d, map, CellFinder.RandomClosewalkCellNear(c + IntVec3.North * 7, map, 3));
            // Not hunting anyone: four hundred years old and senile, it only guards the pillar.
            d.mindState.mentalStateHandler.Reset();
            examiner = d;
            Find.LetterStack.ReceiveLetter("RZ_MaiaWakeLabel".Translate(), "RZ_MaiaWake".Translate(d.Named("PAWN")), LetterDefOf.ThreatBig, d);
        }

        // ── The examiner of Maia: it repeats the same words, it guards the central pillar with its tail, and it
        //    won't hear anything else. Touch the white reverse scale on its body and it howls and soars off for a while.
        private int tailAt, lineAt;
        public int maiaAgonyUntil = -1;

        private void MaiaTick(int now)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Maia);
            Pawn d = examiner;
            if (now >= lineAt)
            {
                lineAt = now + 600;
                MoteMaker.ThrowText(d.DrawPos + new Vector3(0f, 0f, 2.5f), map, "RZ_VolcanicaLine".Translate(), new Color(0.75f, 0.88f, 1f), 5f);
            }
            if (now < maiaAgonyUntil || d.Downed || d.stances?.stunner?.Stunned == true) return;
            // It keeps to the pillar.
            if (d.mindState.mentalStateHandler.InMentalState) d.mindState.mentalStateHandler.Reset();
            if ((!d.Position.InHorDistOf(c, 10f) || d.Position.InHorDistOf(c, 5f)) && d.CurJobDef != JobDefOf.Goto)
                d.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Goto, CellFinder.RandomClosewalkCellNear(c + IntVec3.North * 7, map, 1)), JobCondition.InterruptForced);
            else if (d.CurJobDef != JobDefOf.Goto && d.CurJobDef != JobDefOf.Wait)
                d.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 600), JobCondition.InterruptForced);
            // Anyone at the pillar gets the tail.
            if (now < tailAt) return;
            // Only whoever is climbing (or standing right at its foot): walking past to reach the dragon is fine.
            // And never Farsale's blood.
            List<Pawn> near = map.mapPawns.AllPawnsSpawned.Where(p => p != d && !p.Downed && !p.Dead
                && (p.CurJob?.targetA.Thing is Building_MaiaPillar || p.Position.InHorDistOf(c, 1.9f))
                && !(Bloodlines.On && Bloodlines.Royal(p))).ToList();
            if (near.Count == 0) return;
            tailAt = now + 240;
            Pawn hit = near.RandomElement();
            Vector3 away = (hit.Position - c).ToVector3();
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            IntVec3 land = c + IntVec3.FromVector3(away.normalized * 9f);
            land = CellFinder.RandomClosewalkCellNear(land, map, 2, x => TowerLayout.On(x, TowerFloor.Maia) && x.DistanceTo(c) < TowerLayout.Radius(TowerFloor.Maia) - 1);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = hit.DrawPos, col = new Color(0.55f, 0.75f, 1f), radius = 2.5f, count = 2 });
            hit.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 14f, 0.3f, -1f, d));
            if (!hit.Dead && land.IsValid) Move(hit, land);
            MoteMaker.ThrowText(hit.DrawPos, map, "RZ_VolcanicaTail".Translate(), new Color(0.75f, 0.88f, 1f), 2f);
        }

        /// <summary>"Touch the white scale": standing right by the examiner, reach the one inverted scale on it.</summary>
        public static IEnumerable<Gizmo> MaiaGizmos(Pawn p)
        {
            TowerInterior t = Of(p?.Map);
            if (t == null || t.conquered || t.examiner == null || !t.examiner.Spawned || p.Downed || !TowerLayout.On(p.Position, TowerFloor.Maia)) yield break;
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_TouchReverseScale".Translate(),
                defaultDesc = "RZ_ReverseScaleDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/UI/ReverseScale", false) ?? BaseContent.BadTex,
                action = () => t.TouchReverseScale(p),
            };
            if (!p.Position.InHorDistOf(t.examiner.Position, 7.9f)) cmd.Disable("RZ_ReverseScaleFar".Translate());
            else if (Find.TickManager.TicksGame < t.maiaAgonyUntil) cmd.Disable("RZ_ReverseScaleAgain".Translate());
            yield return cmd;
        }

        private void TouchReverseScale(Pawn p)
        {
            Pawn d = examiner;
            if (d == null) return;
            maiaAgonyUntil = Find.TickManager.TicksGame + GenDate.TicksPerHour * 2;
            d.stances?.stunner?.StunFor(GenDate.TicksPerHour * 2, p, false, false);
            p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 10f, 0f, -1f, d));
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = d.DrawPos, col = new Color(0.6f, 0.8f, 1f), radius = 12f, count = 4 });
            FxManager.Shake(2.5f);
            Find.LetterStack.ReceiveLetter("RZ_ReverseScaleLabel".Translate(), "RZ_ReverseScaleLetter".Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, d);
        }

        public void Conquer(Pawn p)
        {
            if (p == null) p = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (conquered || p == null) return;
            conquered = true;
            WorldObject_Watchtower w = Watchtower.TowerOf(map);
            if (w != null) { w.conquered = true; w.vanishAt = -1; w.administrator = p.LabelShort; }
            IntVec3 c = TowerLayout.Center(TowerFloor.Maia);
            if (RZ_TowerInDefOf.RZ_TowerAdministrator != null && !p.health.hediffSet.HasHediff(RZ_TowerInDefOf.RZ_TowerAdministrator)) p.health.AddHediff(RZ_TowerInDefOf.RZ_TowerAdministrator);
            if (RZ_TowerInDefOf.RZ_CallVolcanica != null && p.abilities != null && p.abilities.GetAbility(RZ_TowerInDefOf.RZ_CallVolcanica) == null) p.abilities.GainAbility(RZ_TowerInDefOf.RZ_CallVolcanica);
            // The examiner stands down, and leaves its old charge with the new administrator.
            if (examiner != null && examiner.Spawned && !examiner.Dead)
            {
                Hediff h = examiner.health.hediffSet.GetFirstHediffOfDef(RZ_TowerDefOf.RZ_MaiaExaminer);
                if (h != null) examiner.health.RemoveHediff(h);
                examiner.mindState.mentalStateHandler.Reset();
                Dragons.FlyAway(examiner);
            }
            examiner = null;
            var rewards = new List<Thing>();
            void Add(string defName, int n)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (d == null) return;
                Thing t = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                t.stackCount = Mathf.Clamp(n, 1, d.stackLimit);
                rewards.Add(t);
            }
            Add("RZ_DragonsBlood", 1);
            Add("RZ_BookOfWisdom", 1);
            Add("RZ_TimeCrystal", 4);
            var grim = Grimoires.All.Where(g => !Grimoires.Forbidden(g)).ToList();
            if (grim.Count > 0) rewards.Add(ThingMaker.MakeThing(grim.RandomElement()));
            foreach (Thing t in rewards) GenPlace.TryPlaceThing(t, p.Position, map, ThingPlaceMode.Near);
            Map dunes = w?.Map;
            AugriaMap a = AugriaMap.Of(dunes);
            if (a != null) a.barrierBroken = true;
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = c.ToVector3Shifted(), col = new Color(1f, 0.9f, 0.6f), radius = 20f, count = 5 });
                FxManager.Add(map, new FxSigil { at = c.ToVector3Shifted(), radius = 4f, col = new Color(1f, 0.85f, 0.5f), life = 3f });
            }
            FxManager.Shake(3f);
            string conquer = "RZ_TowerConquer".Translate(p.Named("PAWN"));
            // Six handprints on the black monolith: Flügel's, Reid's, Farsale's, three others; one of them fits a half-elf's hand.
            GeneDef halfElf = DefDatabase<GeneDef>.GetNamedSilentFail("RZ_HalfElf");
            if (halfElf != null && p.genes?.HasActiveGene(halfElf) == true) conquer += "\n\n" + "RZ_TowerConquerSatella".Translate(p.Named("PAWN"));
            Find.LetterStack.ReceiveLetter("RZ_TowerConquerLabel".Translate(), conquer, LetterDefOf.PositiveEvent, p);
            ShaulaJoins(p);
        }

        /// <summary>Four hundred years she waited for her master to come home. She'll take whoever looks most like him.</summary>
        private void ShaulaJoins(Pawn admin)
        {
            if (!RZMod.Settings.shaula || !RZMod.Settings.towerShaula || ShaulaUtility.Exists()) return;
            Pawn master = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.FirstOrDefault(RBDComponent.IsHolder) ?? admin;
            Pawn s = ShaulaUtility.Make(master);
            IntVec3 at = CellFinder.RandomClosewalkCellNear(admin.Position, map, 4);
            GenSpawn.Spawn(s, at, map);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = s.DrawPos, col = new Color(0.9f, 0.2f, 0.2f), radius = 1.4f, sparks = 18 });
            Find.LetterStack.ReceiveLetter("RZ_ShaulaTowerLabel".Translate(), "RZ_ShaulaTower".Translate(master.Named("MASTER")), LetterDefOf.PositiveEvent, s);
        }

        /// <summary>The tower was conquered before (and the map rebuilt since): open it all again.</summary>
        public void RestoreConquered()
        {
            conquered = true;
            maiaWoken = true;
            booksMade = true;     // the books were taken already, or left; they don't come back
            PassTaygeta(null);
            PassElectra(null);
        }

        /// <summary>Left the tower with the examiner still up there: it goes back above the clouds, not into the void.</summary>
        public override void MapRemoved()
        {
            base.MapRemoved();
            ReidOut = false;
            Pawn d = examiner;
            examiner = null;
            if (d == null || d.Dead || d.Destroyed) return;
            try
            {
                Hediff h = RZ_TowerDefOf.RZ_MaiaExaminer == null ? null : d.health.hediffSet.GetFirstHediffOfDef(RZ_TowerDefOf.RZ_MaiaExaminer);
                if (h != null) d.health.RemoveHediff(h);
                d.mindState?.mentalStateHandler?.Reset();
                if (d.Spawned) d.DeSpawn();
                if (Find.WorldPawns.Contains(d)) Find.WorldPawns.RemovePawn(d);
                Find.WorldPawns.PassToWorld(d, PawnDiscardDecideMode.KeepForever);
            }
            catch (System.Exception e) { Log.Warning($"[Re:Zero] Couldn't return the examiner to the world: {e.Message}"); }
        }

        // ───── The Sand Palace ─────

        public static void PalaceReward(Pawn p, int i, IntVec3 at, Map map)
        {
            var loot = new List<Thing>();
            void Add(string n, int count)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d == null) return;
                Thing t = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                t.stackCount = Mathf.Clamp(count, 1, d.stackLimit);
                loot.Add(t);
            }
            switch (i)
            {
                case 1: Add("RZ_MagicCrystal", 12); break;
                case 2:
                    var grim = Grimoires.All.Where(g => !Grimoires.Forbidden(g)).ToList();
                    if (grim.Count > 0) loot.Add(ThingMaker.MakeThing(grim.RandomElement()));
                    break;
                case 3: Add("RZ_DragonsBlood", 1); break;
                case 4: Add("RZ_BookOfWisdom", 1); break;
                case 5:
                    ThingDef box = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.defName.StartsWith("RZ_FactorBox_")).RandomElementWithFallback();
                    if (box != null) loot.Add(ThingMaker.MakeThing(box));
                    break;
                case 6: Add("RZ_DragonJewel", 1); Add("RZ_TimeCrystal", 5); break;
                case 7:
                    // Behind the last door: a stair down to nothing, and Merope's whisper.
                    TraitDef dp = DivineProtections.Pick(p);
                    if (dp != null && p.story != null) DivineProtections.Give(p, dp);
                    Find.LetterStack.ReceiveLetter("RZ_MeropeLabel".Translate(), "RZ_Merope".Translate(p.Named("PAWN"), (dp?.degreeDatas?[0]?.label ?? "?").Named("DP")), LetterDefOf.PositiveEvent, p);
                    break;
            }
            foreach (Thing t in loot) GenPlace.TryPlaceThing(t, at, map, ThingPlaceMode.Near);
            // Each door stirs the palace's miasma, and from the fourth on, its guardians.
            HediffDef sick = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MiasmaSickness");
            foreach (Pawn o in map.mapPawns.FreeColonistsSpawned.Where(x => TowerLayout.On(x.Position, TowerFloor.SandPalace)))
                if (sick != null) { Hediff h = o.health.hediffSet.GetFirstHediffOfDef(sick) ?? o.health.AddHediff(sick); h.Severity += 0.12f; }
            PawnKindDef horse = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_HungryHorseKing");
            if (i >= 4 && horse != null)
            {
                Pawn h = PawnGenerator.GeneratePawn(horse, null);
                IntVec3 from = Of(map)?.palace2 == true ? PalaceGeo.Fork : new IntVec3(240, 0, 90);
                GenSpawn.Spawn(h, CellFinder.RandomClosewalkCellNear(from, map, 3), map);
                h.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            }
            if (FxManager.On) FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = 4f, col = new Color(0.86f, 0.72f, 0.48f, 0.55f), puffs = 16 });
            if (i < 7 && loot.Count > 0) Messages.Message("RZ_DoorOpened".Translate(i, string.Join(", ", loot.Select(t => t.LabelCap))), new LookTargets(loot), MessageTypeDefOf.PositiveEvent, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref active, "active");
            Scribe_Values.Look(ref entered, "entered");
            Scribe_Values.Look(ref taygetaPassed, "taygetaPassed");
            Scribe_Values.Look(ref electraPassed, "electraPassed");
            Scribe_Values.Look(ref conquered, "conquered");
            Scribe_Values.Look(ref maiaWoken, "maiaWoken");
            Scribe_Values.Look(ref booksMade, "booksMade");
            Scribe_Values.Look(ref doors78, "doors78");
            Scribe_Values.Look(ref fogged, "fogged");
            Scribe_Values.Look(ref fix79, "fix79");
            Scribe_Values.Look(ref palace2, "palace2");
            Scribe_Values.Look(ref greenRoom, "greenRoom");
            Scribe_Values.Look(ref taygeta2, "taygeta2");
            Scribe_Values.Look(ref taygetaSplit, "taygetaSplit");
            Scribe_Values.Look(ref electra2, "electra2");
            Scribe_Values.Look(ref smelled, "smelled");
            Scribe_Values.Look(ref palaceDoorsOpen, "palaceDoorsOpen");
            Scribe_Values.Look(ref pitFallen, "pitFallen");
            Scribe_Values.Look(ref pitHorse, "pitHorse");
            Scribe_Values.Look(ref pitSince, "pitSince", -1);
            Scribe_Values.Look(ref taygetaFails, "taygetaFails");
            Scribe_Values.Look(ref nextElectra, "nextElectra", -1);
            Scribe_Values.Look(ref rule, "rule");
            Scribe_Values.Look(ref examEnds, "examEnds", -1);
            Scribe_Values.Look(ref hits, "hits");
            Scribe_References.Look(ref examinee, "examinee");
            Scribe_References.Look(ref reid, "reid");
            Scribe_References.Look(ref examiner, "examiner");
            Scribe_Collections.Look(ref electraPassers, "electraPassers", LookMode.Reference);
            Scribe_Collections.Look(ref reidMet, "reidMet", LookMode.Reference);
            Scribe_Values.Look(ref electraBloom, "electraBloom");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { reidMet ??= new List<Pawn>(); reidMet.RemoveAll(x => x == null); }
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { electraPassers ??= new List<Pawn>(); electraPassers.RemoveAll(x => x == null); if (reid != null) ReidOut = true; }
        }
    }

    // ───────────────────────── The administrator's covenant ─────────────────────────

    public class CompProperties_CallVolcanica : CompProperties_AbilityEffect
    {
        public CompProperties_CallVolcanica() => compClass = typeof(CompAbilityEffect_CallVolcanica);
    }

    public class CompAbilityEffect_CallVolcanica : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Pawn d = Dragons.Husk(RZ_DragonDefOf.RZ_Volcanica, false);
            if (d == null) { reason = "RZ_VolcanicaGone".Translate(); return true; }
            if (d.Spawned || !Find.WorldPawns.Contains(d)) { reason = "RZ_VolcanicaBusy".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Pawn d = Dragons.Husk(RZ_DragonDefOf.RZ_Volcanica, false);
            if (d == null || d.Spawned || !Find.WorldPawns.Contains(d) || c.Map == null) return;
            IntVec3 at = target.IsValid ? target.Cell : c.Position;
            at = CellFinder.RandomClosewalkCellNear(at, c.Map, 3);
            Dragons.Arrive(d, c.Map, at);
            d.SetFaction(Faction.OfPlayer);
            if (RZ_TowerDefOf.RZ_CovenantSummon != null) d.health.AddHediff(RZ_TowerDefOf.RZ_CovenantSummon);
            Messages.Message("RZ_VolcanicaAnswers".Translate(c.Named("PAWN"), d.Named("DRAGON")), d, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    internal static class LetExt
    {
        public static void Let<T>(this T v, System.Action<T> a) { if (v != null) a(v); }
    }
}
