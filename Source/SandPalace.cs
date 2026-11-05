using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_PalaceDefOf
    {
        public static ThingDef RZ_PalaceWall;
        public static ThingDef RZ_PalaceIronWall;
        public static ThingDef RZ_LightCrack;
        public static ThingDef RZ_PalaceTorch;
        public static ThingDef RZ_PalaceColumn;
        public static ThingDef RZ_PitClimb;
        public static ThingDef RZ_Filth_Bones;
        public static TerrainDef RZ_PitSlope;
        public static TerrainDef RZ_PalaceStone;
        static RZ_PalaceDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_PalaceDefOf));
    }

    public static partial class PalaceGeo
    {
        public static IntVec3 Fork => new IntVec3(ForkX, 0, ForkZ);
        public static IntVec3 PitCenter => new IntVec3(PitX, 0, PitZ);
        public static IntVec3 Entrance => new IntVec3(NodeX(EntranceCol), 0, NodeZ(EntranceRow));
        /// <summary>Where someone who climbs out of the pit ends up: back on the left path, short of the crack.</summary>
        public static IntVec3 ClimbOut => new IntVec3(ForkX, 0, FallZ0 - 8);

        public static bool InPit(IntVec3 c) => PitDist(c.x, c.z) <= PitLedge + 1.2f;
        public static bool InPalace(IntVec3 c) => c.x >= X0 && c.x <= X1 && c.z >= Z0 && c.z <= Z1 && !InPit(c);
        /// <summary>Where the sinkhole into the Sand Palace opens, out in the dunes (beyond Sand Time's fold).</summary>
        public static IntVec3 Sinkhole => TowerLayout.DunesCenter + new IntVec3(-30, 0, -48);
        public static bool InFallZone(IntVec3 c) => c.x >= ForkX - 1 && c.x <= ForkX + 1 && c.z >= FallZ0 && c.z < CrackZ;
    }

    public static class PalaceBuilder
    {
        public static void Build(Map map)
        {
            TowerInterior t = TowerInterior.Of(map);
            if (t != null) t.palace2 = true;
            PalacePlan plan = PalaceGeo.Plan(Rand.Range(0, int.MaxValue));
            TerrainDef sand = RZ_TowerInDefOf.RZ_PalaceSand, stone = RZ_PalaceDefOf.RZ_PalaceStone ?? RZ_TowerInDefOf.RZ_TowerFloor;
            for (int x = PalaceGeo.X0; x <= PalaceGeo.X1; x++)
                for (int z = PalaceGeo.Z0; z <= PalaceGeo.Z1; z++)
                {
                    var c = new IntVec3(x, 0, z);
                    if (!c.InBounds(map)) continue;
                    PCell k = plan.At(x, z);
                    if (k == PCell.Void) continue;
                    // Underground: all of it is roofed, the pit's dome included.
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
                    switch (k)
                    {
                        case PCell.Floor: map.terrainGrid.SetTerrain(c, sand); break;
                        case PCell.Wall: map.terrainGrid.SetTerrain(c, sand); TowerBuilder.Spawn(RZ_PalaceDefOf.RZ_PalaceWall, c, map); break;
                        case PCell.Slope: map.terrainGrid.SetTerrain(c, RZ_PalaceDefOf.RZ_PitSlope ?? sand); break;
                        case PCell.Ledge: map.terrainGrid.SetTerrain(c, stone); break;
                    }
                }
            var dead = new List<IntVec3>();
            foreach (PFeature f in plan.features)
            {
                var at = new IntVec3(f.x, 0, f.z);
                if (!at.InBounds(map)) continue;
                switch (f.kind)
                {
                    case "door":
                        if (TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_PalaceDoor, at, map) is Building_PalaceDoor door) door.index = f.index;
                        break;
                    case "iron": TowerBuilder.Spawn(RZ_PalaceDefOf.RZ_PalaceIronWall, at, map); break;
                    case "crack": TowerBuilder.Spawn(RZ_PalaceDefOf.RZ_LightCrack, at, map); break;
                    case "stairsUp": TowerBuilder.Stairs(map, at, true, TowerFloor.Shaft); break;
                    case "miasmaDoor": TowerBuilder.Spawn(RZ_TowerHallDefOf2.RZ_MiasmaDoor, at, map); break;
                    case "burnPile": TowerBuilder.Spawn(RZ_DunesDefOf.RZ_BurningPile, at, map); break;
                    case "horse":
                        PawnKindDef hk = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_HungryHorseKing");
                        if (hk != null && at.Standable(map))
                        {
                            Pawn h = PawnGenerator.GeneratePawn(hk, null);
                            GenSpawn.Spawn(h, at, map);
                            h.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                        }
                        break;
                    case "pitStairs": TowerBuilder.Stairs(map, at, true, TowerFloor.Shaft); break;
                    // The palace itself is unlit: the only torches are down in the pit.
                    case "torch":
                    case "ledgeTorch": if (PalaceGeo.InPit(at)) TowerBuilder.Spawn(RZ_PalaceDefOf.RZ_PalaceTorch, at, map); break;
                    case "pillar": TowerBuilder.Spawn(RZ_PalaceDefOf.RZ_PalaceColumn, at, map); break;
                    case "climb": TowerBuilder.Spawn(RZ_PalaceDefOf.RZ_PitClimb, at, map); break;
                    case "chest": TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_TowerCache, at, map); break;
                    case "bones":
                        if (RZ_PalaceDefOf.RZ_Filth_Bones != null && at.Standable(map)) FilthMaker.TryMakeFilth(at, map, RZ_PalaceDefOf.RZ_Filth_Bones, 1);
                        break;
                    case "hoard": Hoard(map, at); break;
                    case "deadBear": dead.Add(at); break;
                }
            }
            DeadBears(map, dead);
        }

        /// <summary>Behind the seventh door: what the palace was keeping.</summary>
        private static void Hoard(Map map, IntVec3 at)
        {
            void Put(string name, int count)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                if (d == null) return;
                Thing t = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                t.stackCount = Mathf.Clamp(count, 1, d.stackLimit);
                GenPlace.TryPlaceThing(t, at, map, ThingPlaceMode.Near);
            }
            Put("Gold", 250);
            Put("RZ_DragonJewel", 3);
            Put("RZ_TimeCrystal", 10);
            Put("RZ_MagicCrystal", 30);
            Put("RZ_DragonsBlood", 2);
            var grim = Grimoires.All.Where(g => !Grimoires.Forbidden(g)).ToList();
            for (int i = 0; i < 2 && grim.Count > 0; i++)
            {
                ThingDef g = grim.RandomElement();
                grim.Remove(g);
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(g), at, map, ThingPlaceMode.Near);
            }
        }

        /// <summary>Courtesan Bears that fell in long ago and never got out.</summary>
        private static void DeadBears(Map map, List<IntVec3> cells)
        {
            PawnKindDef bear = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_CourtesanBear");
            if (bear == null) return;
            foreach (IntVec3 c in cells)
            {
                try
                {
                    Pawn b = PawnGenerator.GeneratePawn(bear, null);
                    GenSpawn.Spawn(b, c, map);
                    b.Kill(null);
                    Corpse corpse = b.Corpse;
                    if (corpse == null) continue;
                    CompRottable rot = corpse.GetComp<CompRottable>();
                    if (rot != null) rot.RotProgress = 9999999f;
                    corpse.SetForbidden(true, false);
                }
                catch (System.Exception e) { Log.Warning("[Re:Zero] Couldn't lay a dead bear in the pit: " + e.Message); }
            }
        }
    }

    /// <summary>A sinkhole in the dunes, the sand pouring away into the dark: the way down into the Sand Palace.</summary>
    public class Building_DuneSinkhole : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 120;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_SinkholeDown".Translate()); }

        public override void Use(Pawn p, int mode)
        {
            TowerInterior t = Tower;
            if (t == null || !t.palace2) return;
            TowerInterior.MoveParty(p, TowerInterior.Arrival(Map, TowerFloor.SandPalace, null));
            Messages.Message("RZ_SinkholeEntered".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    /// <summary>The rope hanging down the sand from the sinkhole, back up to the dunes.</summary>
    public class Building_SinkholeRope : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 240;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_SinkholeUp".Translate()); }

        public override void Use(Pawn p, int mode)
        {
            Thing hole = RZ_TowerHallDefOf2.RZ_DuneSinkhole == null ? null : Map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_DuneSinkhole).FirstOrDefault();
            if (hole == null) return;
            TowerInterior.MoveParty(p, hole.Position + IntVec3.South * 2);
        }
    }

    /// <summary>A plain iron wall across the corridor. Touch it, and it fades away.</summary>
    public class Building_PalaceIronWall : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 90;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_TouchIronWall".Translate()); }

        public override void Use(Pawn p, int mode)
        {
            Map map = Map;
            foreach (Thing w in map.listerThings.ThingsOfDef(def).Where(w => w.Position.InHorDistOf(Position, 4f)).ToList())
            {
                if (FxManager.On) FxManager.Add(map, new FxMist { at = w.DrawPos, radius = 1.4f, col = new Color(0.75f, 0.78f, 0.82f, 0.55f), puffs = 6, life = 1.6f });
                w.Destroy();
            }
            Messages.Message("RZ_IronWallFades".Translate(p.Named("PAWN")), new TargetInfo(Position, map), MessageTypeDefOf.NeutralEvent, false);
        }
    }

    /// <summary>The bottom of the pit, at the foot of the sand: you can try to climb out. It's very hard.</summary>
    public class Building_PitClimb : Building_TowerFeature
    {
        public override int UseTicks(int mode) => 600;
        protected override IEnumerable<FloatMenuOption> Options(Pawn p) { yield return Opt(p, "RZ_ClimbPit".Translate(Chance(p).ToStringPercent())); }

        public static float Chance(Pawn p)
        {
            float move = p.health.capacities.GetLevel(PawnCapacityDefOf.Moving);
            float hands = p.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation);
            int melee = p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
            return Mathf.Clamp(0.03f + 0.08f * move * hands + 0.006f * melee, 0.01f, 0.25f);
        }

        public override void Use(Pawn p, int mode)
        {
            if (Rand.Chance(Chance(p)))
            {
                TowerInterior.Move(p, PalaceGeo.ClimbOut);
                Messages.Message("RZ_ClimbedOut".Translate(p.Named("PAWN")), p, MessageTypeDefOf.PositiveEvent, false);
                return;
            }
            // The sand pours away under their hands and they slide back down.
            if (p.needs?.rest != null) p.needs.rest.CurLevel -= 0.08f;
            if (Rand.Chance(0.25f))
            {
                BodyPartRecord part = p.health.hediffSet.GetNotMissingParts().Where(x => x.def == BodyPartDefOf.Arm || x.def == BodyPartDefOf.Leg).RandomElementWithFallback();
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(1f, 3f), 0f, -1f, null, part));
            }
            if (FxManager.On) FxManager.Add(Map, new FxMist { at = p.DrawPos, radius = 1.6f, col = new Color(0.86f, 0.72f, 0.48f, 0.5f), puffs = 8, life = 1.4f });
            Messages.Message("RZ_SlidBack".Translate(p.Named("PAWN")), p, MessageTypeDefOf.RejectInput, false);
        }
    }

    /// <summary>What happens on the left path, and in the pit.</summary>
    public static class PalaceEvents
    {
        public static bool OnRightPath(IntVec3 c) => c.x >= PalaceGeo.ForkX - 2 && c.z < PalaceGeo.ForkZ - 1 && PalaceGeo.InPalace(c);

        /// <summary>The right path is thick with miasma, and thicker for every door opened. It comes from the door that
        /// stands alone in the middle of the upper layer.</summary>
        public static void Miasma(TowerInterior t, Map map, int now)
        {
            if (now % 250 != 17 || !RZMod.Settings.miasma || t.conquered) return;
            HediffDef sick = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_MiasmaSickness");
            if (sick == null) return;
            int opened = t.palaceDoorsOpen;
            Thing source = RZ_TowerHallDefOf2.RZ_MiasmaDoor == null ? null : map.listerThings.ThingsOfDef(RZ_TowerHallDefOf2.RZ_MiasmaDoor).FirstOrDefault();
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
            {
                float add = 0f;
                if (OnRightPath(p.Position)) add += 0.006f * (1f + opened * 0.5f);
                if (source != null && p.Position.InHorDistOf(source.Position, 6f)) add += 0.012f;
                if (add <= 0f || !p.RaceProps.IsFlesh) continue;
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(sick) ?? p.health.AddHediff(sick);
                h.Severity += add * RZMod.Settings.towerMiasma;
                // Too thick to take in, it drives them mad: friends turn on each other.
                if (h.Severity > 0.45f && !p.InMentalState && Rand.Chance(0.05f))
                    p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_PalaceMadness".Translate(), true);
            }
            if (source != null && FxManager.On && Find.CurrentMap == map && now % 500 == 267)
                FxManager.Add(map, new FxMist { at = source.DrawPos, radius = 2.5f, col = new Color(0.16f, 0.06f, 0.22f, 0.5f), puffs = 8, life = 4f });
        }

        public static void Tick(TowerInterior t, Map map, int now)
        {
            // The left path smells of burning (the pile in the pit below).
            if (!t.smelled && map.mapPawns.FreeColonistsSpawned.Any(p => p.Position.x >= PalaceGeo.ForkX - 1 && p.Position.x <= PalaceGeo.ForkX + 1 && p.Position.z > PalaceGeo.ForkZ + 2 && p.Position.z < PalaceGeo.FallZ0))
            {
                t.smelled = true;
                Messages.Message("RZ_PalaceSmell".Translate(), new TargetInfo(PalaceGeo.Fork, map), MessageTypeDefOf.NeutralEvent, false);
            }
            List<Pawn> falling = null;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
                if (!p.Dead && PalaceGeo.InFallZone(p.Position)) (falling ??= new List<Pawn>()).Add(p);
            if (falling != null) Fall(t, map, falling, now);

            List<Pawn> inPit = map.mapPawns.FreeColonistsSpawned.Where(p => PalaceGeo.InPit(p.Position)).ToList();
            if (inPit.Count == 0) { t.pitSince = -1; return; }
            if (t.pitSince < 0) t.pitSince = now;
            // When the Hungry Horse King comes for her master, Shaula's white lights come down and take it apart.
            Pawn holder = inPit.FirstOrDefault(RBDComponent.IsHolder);
            if (holder != null && RZMod.Settings.towerShaula && !t.conquered && !PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(ShaulaUtility.IsShaula))
            {
                var horses = map.mapPawns.AllPawnsSpawned.Where(h => h.kindDef?.defName == "RZ_HungryHorseKing" && !h.Dead && PalaceGeo.InPit(h.Position) && h.Position.InHorDistOf(holder.Position, 8f)).ToList();
                if (horses.Count > 0)
                {
                    foreach (Pawn h in horses)
                    {
                        if (FxManager.On)
                            for (int i = 0; i < 5; i++) FxManager.Add(map, new FxLightPillar { at = h.DrawPos + new Vector3(Rand.Range(-0.6f, 0.6f), 0f, Rand.Range(-0.6f, 0.6f)), radius = 0.5f, height = 8f, life = 0.9f, delay = i * 0.12f });
                        h.Kill(null);
                    }
                    Find.LetterStack.ReceiveLetter("RZ_FoundYouLabel".Translate(), "RZ_FoundYou".Translate(holder.Named("PAWN")), LetterDefOf.PositiveEvent, holder);
                }
            }
            // Shaula hauls out her "master" and whoever is with him, as she did for Subaru and Ram.
            if (now - t.pitSince > 5000 && RZMod.Settings.towerShaula && !t.conquered && inPit.Any(RBDComponent.IsHolder)
                && !PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(ShaulaUtility.IsShaula))
            {
                Pawn master = inPit.First(RBDComponent.IsHolder);
                foreach (Pawn p in inPit) TowerInterior.Move(p, TowerInterior.Arrival(map, TowerFloor.Alcyone, null));
                t.pitSince = -1;
                Find.LetterStack.ReceiveLetter("RZ_ShaulaRescueLabel".Translate(), "RZ_ShaulaRescue".Translate(master.Named("PAWN")), LetterDefOf.PositiveEvent, master);
            }
        }

        private static void Fall(TowerInterior t, Map map, List<Pawn> who, int now)
        {
            bool first = !t.pitFallen;
            t.pitFallen = true;
            IntVec3 c = PalaceGeo.PitCenter;
            foreach (Pawn p in who)
            {
                if (FxManager.On) FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 2.2f, col = new Color(0.86f, 0.72f, 0.48f, 0.6f), puffs = 12, life = 1.8f });
                IntVec3 dest = CellFinder.RandomClosewalkCellNear(c + IntVec3.FromVector3(FxMath.Dir(Rand.Range(0f, 360f)) * Rand.Range(1f, 6f)), map, 3);
                TowerInterior.Move(p, dest);
                // A long fall, but onto sand.
                BodyPartRecord part = p.health.hediffSet.GetNotMissingParts().Where(x => x.def == BodyPartDefOf.Leg).RandomElementWithFallback();
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(2f, 6f), 0f, -1f, null, part));
                p.stances?.stunner?.StunFor(150, null, false);
                if (FxManager.On) FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 2f, col = new Color(0.86f, 0.72f, 0.48f, 0.6f), puffs = 10, life = 2f });
            }
            try
            {
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, PalaceGeo.PitLedge + 1.5f, true))
                    if (cell.InBounds(map) && cell.Fogged(map)) map.fogGrid.Unfog(cell);
            }
            catch { }
            if (!t.pitHorse)
            {
                t.pitHorse = true;
                PawnKindDef horse = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_HungryHorseKing");
                if (horse != null)
                {
                    Pawn h = PawnGenerator.GeneratePawn(horse, null);
                    GenSpawn.Spawn(h, CellFinder.RandomClosewalkCellNear(c + new IntVec3(0, 0, -6), map, 2), map);
                    h.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                }
            }
            Pawn lead = who.FirstOrDefault(p => p.IsColonist) ?? who[0];
            if (first && lead.Faction == Faction.OfPlayer)
                Find.LetterStack.ReceiveLetter("RZ_PitFallLabel".Translate(), "RZ_PitFall".Translate(lead.Named("PAWN")), LetterDefOf.ThreatBig, lead);
            else if (lead.Faction == Faction.OfPlayer)
                Messages.Message("RZ_PitFallAgain".Translate(lead.Named("PAWN")), lead, MessageTypeDefOf.NegativeEvent, false);
        }
    }
}
