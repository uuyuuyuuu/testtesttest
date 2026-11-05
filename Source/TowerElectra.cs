using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Electra, Reid's floor, as the anime shows it: the stair from Taygeta comes up out of the ground into an open
    // meadow under the sky, ringed by distant trees, cloud shadows drifting over the grass. In the middle, wrapped in
    // white mist, the dragon sword Reid stands in its stone. Draw it, and the examiner comes.

    [DefOf]
    public static class RZ_ElectraDefOf
    {
        public static TerrainDef RZ_Meadow;
        public static ThingDef RZ_TreeLine;
        public static ThingDef RZ_FieldStairs;
        public static ThingDef RZ_FieldStone;
        public static ThingDef RZ_DiningCupboard;
        public static ThingDef RZ_DiningBarrel;
        public static ThingDef RZ_DiningSack;
        public static ThingDef RZ_CrystalNiche;
        public static ThingDef RZ_DiningDoor;
        public static HediffDef RZ_PhantomBurns;
        public static HediffDef RZ_PhantomWounds;
        public static HediffDef RZ_PhantomFading;
        public static ThoughtDef RZ_FeltTheirDeath;
        public static ThoughtDef RZ_BookTrauma;
        static RZ_ElectraDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ElectraDefOf));
    }

    public static class ElectraHall
    {
        /// <summary>Electra as you first find it: a white room with nothing in it but the sword.</summary>
        public static void Build(Map map)
        {
            IntVec3 c = TowerLayout.Center(TowerFloor.Electra);
            int r = TowerLayout.Radius(TowerFloor.Electra);
            TowerInterior t = TowerInterior.Of(map);
            if (t != null) t.electra2 = true;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                map.terrainGrid.SetTerrain(cell, RZ_TowerInDefOf.RZ_ExamWhite);
                map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                if (cell.DistanceTo(c) > r + 0.3f) TowerBuilder.Spawn(RZ_TaygetaDefOf.RZ_WhiteWall ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map);
            }
            if (RZ_TaygetaDefOf.RZ_WhiteLight != null)
            {
                GenSpawn.Spawn(RZ_TaygetaDefOf.RZ_WhiteLight, c, map);
                for (int i = 0; i < 5; i++) GenSpawn.Spawn(RZ_TaygetaDefOf.RZ_WhiteLight, TowerHalls.At(c, i * 72f, 9f), map);
            }
            TowerBuilder.Stairs(map, c + new IntVec3(0, 0, -12), false, TowerFloor.Alcyone);
            TowerBuilder.Spawn(RZ_TowerInDefOf.RZ_ElectraSword, c, map);
        }

        /// <summary>The sword is drawn and the exam begins: the white is replaced by a grassland under an open sky,
        /// ringed by trees that never come closer.</summary>
        public static void Bloom(TowerInterior t, Map map)
        {
            if (t.electraBloom) return;
            t.electraBloom = true;
            IntVec3 c = TowerLayout.Center(TowerFloor.Electra);
            int r = TowerLayout.Radius(TowerFloor.Electra);
            TerrainDef grass = RZ_ElectraDefOf.RZ_Meadow ?? TerrainDefOf.Soil;
            foreach (Thing old in map.listerThings.AllThings.Where(x => (x.def == RZ_TaygetaDefOf.RZ_WhiteLight) && TowerLayout.On(x.Position, TowerFloor.Electra)).ToList()) old.Destroy();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r + 1.5f, true))
            {
                if (!cell.InBounds(map)) continue;
                map.terrainGrid.SetTerrain(cell, grass);
                map.roofGrid.SetRoof(cell, null);
                Building e = cell.GetEdifice(map);
                if (e != null && e.def == RZ_TaygetaDefOf.RZ_WhiteWall) { e.Destroy(); TowerBuilder.Spawn(RZ_ElectraDefOf.RZ_TreeLine ?? RZ_TowerInDefOf.RZ_TowerWall, cell, map); }
            }
            // The stair down becomes a stone stairwell in the grass.
            foreach (Thing s in map.listerThings.AllThings.Where(x => x is Building_TowerStairs st && st.to == TowerFloor.Alcyone && TowerLayout.On(x.Position, TowerFloor.Electra)).ToList())
            {
                IntVec3 at = s.Position;
                s.Destroy();
                if (TowerBuilder.Spawn(RZ_ElectraDefOf.RZ_FieldStairs ?? RZ_TowerInDefOf.RZ_TowerStairsDown, at, map) is Building_TowerStairs ns) ns.to = TowerFloor.Alcyone;
            }
            ThingDef tuft = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Grass");
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(c, r - 0.5f, true))
            {
                if (!cell.InBounds(map) || cell.InHorDistOf(c, 3.5f) || cell.GetEdifice(map) != null || cell.GetFirstPawn(map) != null) continue;
                if (tuft != null && Rand.Chance(0.22f))
                {
                    var p = (Plant)ThingMaker.MakeThing(tuft);
                    p.Growth = Rand.Range(0.6f, 1f);
                    GenSpawn.Spawn(p, cell, map);
                }
                else if (RZ_ElectraDefOf.RZ_FieldStone != null && Rand.Chance(0.012f)) TowerBuilder.Spawn(RZ_ElectraDefOf.RZ_FieldStone, cell, map);
            }
            if (FxManager.On)
                for (int i = 0; i < 12; i++)
                    FxManager.Add(map, new FxMist { at = TowerHalls.At(c, i * 30f, Rand.Range(2f, 12f)).ToVector3Shifted(), radius = 4f, col = new Color(1f, 1f, 1f, 0.75f), puffs = 8, life = 2.4f, delay = i * 0.05f });
        }

        /// <summary>Cloud shadows over the meadow, and the mist round the sword, while anyone's looking.</summary>
        public static void Ambient(TowerInterior t, Map map, int now)
        {
            if (!t.electra2 || !t.electraBloom || !FxManager.On || Find.CurrentMap != map) return;
            IntVec3 c = TowerLayout.Center(TowerFloor.Electra);
            if (!Find.CameraDriver.CurrentViewRect.ExpandedBy(8).Contains(c)) return;
            if (now >= t.nextCloud)
            {
                t.nextCloud = now + 1500;
                FxManager.Add(map, new FxCloudShadows { centre = c.ToVector3Shifted(), radius = TowerLayout.Radius(TowerFloor.Electra), seed = Rand.Int, life = 26f });
            }
            if (now % 180 == 17 && !t.electraPassed)
                FxManager.Add(map, new FxMist { at = (c + IntVec3.FromVector3(FxMath.Dir(Rand.Range(0f, 360f)) * Rand.Range(1.5f, 3.5f))).ToVector3Shifted(), radius = 3f, col = new Color(1f, 1f, 1f, 0.32f), puffs = 6, life = 5f });
        }

        // ───── Feeling how they died ─────

        public enum Death { None, Burns, Wounds, Fading }

        /// <summary>How the dead person died, as near as their body tells it.</summary>
        public static Death HowTheyDied(CompBookOfDead book)
        {
            Pawn d = book?.dead;
            if (d?.health?.hediffSet != null)
            {
                List<Hediff> hs = d.health.hediffSet.hediffs;
                if (hs.Any(h => h.def.defName == "Burn" || h.def.defName == "ChemicalBurn")) return Death.Burns;
                if (hs.Any(h => h is Hediff_Injury || h is Hediff_MissingPart)) return Death.Wounds;
                return Death.Fading;
            }
            switch (book?.who)
            {
                case null: return Death.None;
                case "Fourier Lugunica": case "Flugel": return Death.Fading;
                case "Reid Astrea": return Death.None;
                default: return book.kind == DeadKind.Stranger ? Death.None : Death.Wounds;
            }
        }

        /// <summary>For an hour after, the reader feels the death they lived; a bad one can stay with them.</summary>
        public static string FeelTheirDeath(Pawn r, CompBookOfDead book)
        {
            Death how = HowTheyDied(book);
            HediffDef pain = how == Death.Burns ? RZ_ElectraDefOf.RZ_PhantomBurns : how == Death.Wounds ? RZ_ElectraDefOf.RZ_PhantomWounds : how == Death.Fading ? RZ_ElectraDefOf.RZ_PhantomFading : null;
            if (pain == null) return null;
            r.health.AddHediff(pain);
            if (RZ_ElectraDefOf.RZ_FeltTheirDeath != null) r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ElectraDefOf.RZ_FeltTheirDeath);
            float chance = how == Death.Burns ? 0.4f : how == Death.Wounds ? 0.28f : 0.1f;
            if ((r.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) >= 12) chance *= 0.5f;
            if (r.story?.traits?.HasTrait(TraitDefOf.Psychopath) == true) chance = 0f;
            bool scarred = Rand.Chance(chance);
            if (scarred && RZ_ElectraDefOf.RZ_BookTrauma != null)
            {
                r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ElectraDefOf.RZ_BookTrauma);
                if (Rand.Chance(0.5f)) r.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Wander_Sad, "RZ_BookTraumaReason".Translate(), false);
            }
            string key = "RZ_FeltDeath_" + how;
            string text = key.Translate(r.Named("PAWN"), (book.who ?? "?").Named("WHO")).ToString();
            if (scarred) text += "\n\n" + "RZ_FeltDeathScarred".Translate(r.Named("PAWN")).ToString();
            return text;
        }

        // ───── The dining room on Shaula's floor ─────

        public static void DiningRoom(Map map, IntVec3 c)
        {
            ThingDef wood = ThingDefOf.WoodLog;
            ThingDef table = DefDatabase<ThingDef>.GetNamedSilentFail("Table2x4c"), chair = DefDatabase<ThingDef>.GetNamedSilentFail("DiningChair");
            bool Free(IntVec3 x) => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && TowerHalls.Angle(c, x) > 124f && TowerHalls.Angle(c, x) < 176f
                                    && x.DistanceTo(c) > TowerHalls.HallWallR + 0.8f && x.DistanceTo(c) < TowerLayout.Radius(TowerFloor.Alcyone) + 0.3f;
            // The long table, east to west, with chairs down both sides.
            if (table != null)
            {
                foreach (IntVec3 at in GenRadial.RadialCellsAround(TowerHalls.At(c, 152f, 14.4f), 3f, true))
                {
                    CellRect rect = GenAdj.OccupiedRect(at, Rot4.East, table.size);
                    if (!rect.Cells.All(Free) || rect.ExpandedBy(1).Cells.Count(Free) < rect.ExpandedBy(1).Area * 0.75f) continue;
                    Thing tb = GenSpawn.Spawn(ThingMaker.MakeThing(table, wood), at, map, Rot4.East);
                    if (Faction.OfPlayerSilentFail != null) tb.SetFaction(Faction.OfPlayer);
                    if (chair != null)
                        foreach (IntVec3 x in rect.Cells)
                        {
                            foreach (var (o, rot) in new[] { (IntVec3.North, Rot4.South), (IntVec3.South, Rot4.North) })
                            {
                                IntVec3 seat = x + o;
                                if (rect.Contains(seat) || !Free(seat)) continue;
                                Thing ch = GenSpawn.Spawn(ThingMaker.MakeThing(chair, wood), seat, map, rot);
                                if (Faction.OfPlayerSilentFail != null) ch.SetFaction(Faction.OfPlayer);
                            }
                        }
                    break;
                }
            }
            // Against the walls: cupboards of plates, barrels, sacks, blue crystal lights in niches, the great door.
            // Each goes in the free cell nearest its angle that's up against the room's back wall.
            int r = TowerLayout.Radius(TowerFloor.Alcyone);
            bool Backed(IntVec3 x) => GenAdj.CardinalDirections.Any(o =>
            {
                IntVec3 n = x + o;
                Building e = n.InBounds(map) ? n.GetEdifice(map) : null;
                return e != null && e.def == RZ_TowerInDefOf.RZ_TowerWall && n.DistanceTo(c) > TowerHalls.HallWallR + 2.5f;
            });
            List<IntVec3> room = GenRadial.RadialCellsAround(c, r + 0.3f, true).Where(x => x.DistanceTo(c) > r - 3.5f).ToList();
            void Put(ThingDef def, float a, float rr)
            {
                if (def == null) return;
                IntVec3 best = room.Where(x => Free(x) && Backed(x)).OrderBy(x => Mathf.Abs(TowerHalls.Angle(c, x) - a)).FirstOrDefault();
                if (best.IsValid && best != default) TowerBuilder.Spawn(def, best, map);
            }
            Put(RZ_ElectraDefOf.RZ_DiningDoor, 172f, 17.2f);
            Put(RZ_ElectraDefOf.RZ_DiningCupboard, 131f, 17f);
            Put(RZ_ElectraDefOf.RZ_DiningCupboard, 138f, 17.2f);
            Put(RZ_ElectraDefOf.RZ_CrystalNiche, 146f, 17.3f);
            Put(RZ_ElectraDefOf.RZ_CrystalNiche, 162f, 17.3f);
            Put(RZ_ElectraDefOf.RZ_DiningBarrel, 166f, 17f);
            Put(RZ_ElectraDefOf.RZ_DiningBarrel, 176f, 15.6f);
            Put(RZ_ElectraDefOf.RZ_DiningSack, 127f, 14f);
        }
    }

    /// <summary>Clouds passing over the meadow: big soft shadows sliding slowly across the grass.</summary>
    public class FxCloudShadows : FxEffect
    {
        public Vector3 centre;
        public float radius = 15f;

        public override void Draw(FxDraw d, float age)
        {
            for (int k = 0; k < 3; k++)
            {
                float span = radius * 2.6f, speed = FxMath.Range(seed, k, 0.5f, 0.9f);
                float x = Mathf.Repeat(FxMath.Range(seed, k + 10, 0f, span) + age * speed, span) - span / 2f;
                float z = FxMath.Range(seed, k + 20, -radius * 0.6f, radius * 0.6f);
                float edge = Mathf.Clamp01((radius * 1.1f - Mathf.Abs(x)) / 3f);
                float fade = Mathf.Clamp01(age / 3f) * Mathf.Clamp01((life - age) / 3f);
                float s = FxMath.Range(seed, k + 30, 6f, 10f);
                d.Sprite(FxMats.Puff, new Color(0.08f, 0.14f, 0.06f, 0.22f * edge * fade), centre + new Vector3(x, 0f, z), s, k * 50f, d.Ground + 0.0015f);
                d.Sprite(FxMats.Puff, new Color(0.08f, 0.14f, 0.06f, 0.16f * edge * fade), centre + new Vector3(x + s * 0.35f, 0f, z + s * 0.2f), s * 0.8f, k * 50f + 90f, d.Ground + 0.0016f);
            }
        }
    }
}
