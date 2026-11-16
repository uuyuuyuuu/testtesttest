using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Two worlds folded out of this one, each a pocket map.
    //
    // The Castle of Dreams: Echidna's dream. A green hill under a blue sky with a table set for tea (or, as she likes,
    // nothing but darkness). She goes in and out at will, draws anyone she can see in, and only she lets them wake.
    // Inside, people are only souls: they don't hunger or tire. It goes wherever she goes.
    //
    // Sphinx's pocket dimension: she takes a piece of the world (everything standing in it: walls, floors, furniture,
    // people) and puts it somewhere else, where nothing outside can touch it, leaving a hole of bent space behind.
    // She can step in and out; anyone else caught inside stays there until she puts the piece back.

    [DefOf]
    public static class RZ_PocketDefOf
    {
        public static MapGeneratorDef RZ_DreamMap, RZ_SphinxPocketMap;
        public static GameConditionDef RZ_DreamSky;
        public static HediffDef RZ_Dreaming;
        public static ThingDef RZ_DreamTeaTable, RZ_DreamChair;
        public static TerrainDef RZ_DreamDark, RZ_SeveredSpace;
        public static ThoughtDef RZ_TeaParty;
        static RZ_PocketDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_PocketDefOf));
    }

    public static class PocketTransfer
    {
        /// <summary>Lift a pawn out of one map and set them down in another.</summary>
        public static bool Move(Pawn p, Map to, IntVec3 near)
        {
            if (p == null || to == null || p.Dead) return false;
            IntVec3 cell = CellFinder.StandableCellNear(near, to, 6f);
            if (!cell.IsValid) cell = CellFinder.RandomCell(to);
            Map from = p.MapHeld;
            Vector3 was = p.DrawPos;
            if (p.Spawned)
            {
                p.jobs?.StopAll();
                p.pather?.StopDead();
                p.carryTracker?.TryDropCarriedThing(p.Position, ThingPlaceMode.Near, out _);
                p.DeSpawn(DestroyMode.Vanish);
            }
            else if (p.ParentHolder != null) return false;   // in a pod, a bed-cryptosleep casket, a caravan: leave it be
            GenSpawn.Spawn(p, cell, to);
            if (FxManager.On)
            {
                if (from != null) FxManager.Add(from, new FxMist { at = was, radius = 1.2f, col = new Color(0.85f, 0.9f, 1f, 0.5f), puffs = 8, life = 1.4f });
                FxManager.Add(to, new FxMist { at = p.DrawPos, radius = 1.2f, col = new Color(0.85f, 0.9f, 1f, 0.5f), puffs = 8, life = 1.4f });
            }
            return true;
        }

        public static void KeepParent(Map pocket, Map source)
        {
            if (pocket?.Parent is PocketMapParent pp && source != null && Find.Maps.Contains(source) && !(source.Parent is PocketMapParent)) pp.sourceMap = source;
        }
    }

    /// <summary>Daylight that doesn't follow the clock: always noon in a happy dream, always dark in the other kind.</summary>
    public class GameCondition_DreamSky : GameCondition
    {
        public int mode;   // 0 bright day, 1 darkness, 2 grey stillness
        private static readonly SkyColorSet Day = new SkyColorSet(new Color(1f, 1f, 1f), new Color(0.75f, 0.8f, 0.9f), new Color(0.7f, 0.75f, 0.85f), 1f);
        private static readonly SkyColorSet Dark = new SkyColorSet(new Color(0.25f, 0.22f, 0.32f), new Color(0.1f, 0.1f, 0.15f), new Color(0.2f, 0.18f, 0.28f), 0.3f);
        private static readonly SkyColorSet Grey = new SkyColorSet(new Color(0.8f, 0.8f, 0.85f), new Color(0.5f, 0.5f, 0.55f), new Color(0.6f, 0.6f, 0.66f), 0.8f);
        public override float SkyTargetLerpFactor(Map map) => 1f;
        public override SkyTarget? SkyTarget(Map map) => mode == 1 ? new SkyTarget(0.25f, Dark, 1f, 0f) : mode == 2 ? new SkyTarget(0.8f, Grey, 1f, 0.6f) : new SkyTarget(1f, Day, 1f, 1f);
        public override void ExposeData() { base.ExposeData(); Scribe_Values.Look(ref mode, "mode"); }

        public static void Set(Map m, int mode)
        {
            if (RZ_PocketDefOf.RZ_DreamSky == null || m == null) return;
            var c = m.gameConditionManager.GetActiveCondition(RZ_PocketDefOf.RZ_DreamSky) as GameCondition_DreamSky;
            if (c == null)
            {
                c = (GameCondition_DreamSky)GameConditionMaker.MakeConditionPermanent(RZ_PocketDefOf.RZ_DreamSky);
                m.gameConditionManager.RegisterCondition(c);
            }
            c.mode = mode;
        }
    }

    // ───────────────────────── the Castle of Dreams ─────────────────────────

    public class GenStep_CastleOfDreams : GenStep
    {
        public override int SeedPart => 0x52D01;
        public override void Generate(Map map, GenStepParams parms) => DreamWorld.Shape(map, 0);
    }

    public class GenStep_SphinxPocket : GenStep
    {
        public override int SeedPart => 0x52D02;
        public override void Generate(Map map, GenStepParams parms)
        {
            TerrainDef v = DefDatabase<TerrainDef>.GetNamedSilentFail("RZ_TowerVoid");
            if (v != null) foreach (IntVec3 c in map.AllCells) map.terrainGrid.SetTerrain(c, v);
        }
    }

    public class SealedArea : IExposable
    {
        public Map source, pocket;
        public IntVec3 center;
        public float radius;
        public Pawn sealer;
        public List<IntVec3> cells = new List<IntVec3>();

        public IntVec3 ToPocket(IntVec3 c) => pocket.Center + (c - center);
        public IntVec3 ToSource(IntVec3 c) => center + (c - pocket.Center);

        public void ExposeData()
        {
            Scribe_References.Look(ref source, "source");
            Scribe_References.Look(ref pocket, "pocket");
            Scribe_References.Look(ref sealer, "sealer");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Collections.Look(ref cells, "cells", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) cells ??= new List<IntVec3>();
        }
    }

    public class DreamWorld : GameComponent
    {
        public Map castle;
        public Pawn owner;
        public int form;
        public List<Pawn> dreamers = new List<Pawn>();
        public List<Map> fromMaps = new List<Map>();
        public List<IntVec3> fromCells = new List<IntVec3>();
        public Dictionary<Pawn, int> invited = new Dictionary<Pawn, int>();
        public List<SealedArea> sealedAreas = new List<SealedArea>();
        private List<Pawn> tmpKeys; private List<int> tmpVals;

        public DreamWorld(Game game) { }
        public static DreamWorld I => Current.Game?.GetComponent<DreamWorld>();

        public static bool InDream(Pawn p) => I?.castle != null && p?.MapHeld == I.castle;
        public static bool IsCastle(Map m) => m != null && I?.castle == m;

        // ───── the dream's shape ─────

        public static void Shape(Map map, int form)
        {
            IntVec3 c = map.Center;
            float hill = Mathf.Min(map.Size.x, map.Size.z) * 0.32f;
            TerrainDef ground = form == 1 ? RZ_PocketDefOf.RZ_DreamDark : DefDatabase<TerrainDef>.GetNamedSilentFail("RZ_Meadow");
            TerrainDef beyond = DefDatabase<TerrainDef>.GetNamedSilentFail(form == 1 ? "RZ_TowerVoid" : "RZ_SkyVoid");
            foreach (IntVec3 x in map.AllCells)
            {
                TerrainDef t = x.DistanceTo(c) <= hill ? ground : beyond;
                if (t != null && map.terrainGrid.TerrainAt(x) != t) map.terrainGrid.SetTerrain(x, t);
            }
            // The tea table and its chairs: only on the hill, only in a kind dream.
            foreach (Thing t in map.listerThings.AllThings.Where(t => t.def == RZ_PocketDefOf.RZ_DreamTeaTable || t.def == RZ_PocketDefOf.RZ_DreamChair).ToList()) t.Destroy();
            if (form == 0 && RZ_PocketDefOf.RZ_DreamTeaTable != null)
            {
                GenSpawn.Spawn(RZ_PocketDefOf.RZ_DreamTeaTable, c, map, WipeMode.VanishOrMoveAside);
                if (RZ_PocketDefOf.RZ_DreamChair != null)
                    foreach (IntVec3 o in new[] { IntVec3.East, IntVec3.West, IntVec3.North, IntVec3.South, new IntVec3(1, 0, 1), new IntVec3(-1, 0, -1) })
                        GenSpawn.Spawn(RZ_PocketDefOf.RZ_DreamChair, c + o, map, WipeMode.VanishOrMoveAside);
            }
            GameCondition_DreamSky.Set(map, form == 1 ? 1 : 0);
        }

        public Map Castle(Map near)
        {
            if (castle != null && Find.Maps.Contains(castle)) { PocketTransfer.KeepParent(castle, near); return castle; }
            if (RZ_PocketDefOf.RZ_DreamMap == null || near == null) return null;
            castle = PocketMapUtility.GeneratePocketMap(new IntVec3(61, 1, 61), RZ_PocketDefOf.RZ_DreamMap, null, near);
            form = 0;
            return castle;
        }

        // ───── coming and going ─────

        /// <summary>Draw someone into the dream (Echidna herself included).</summary>
        public bool Draw(Pawn p, Pawn host)
        {
            if (p == null || p.Dead || InDream(p) || host?.MapHeld == null) return false;
            Map from = p.MapHeld;
            Map c = Castle(DreamWorldSource(host));
            if (c == null) return false;
            IntVec3 was = p.PositionHeld;
            if (!PocketTransfer.Move(p, c, c.Center + new IntVec3(Rand.RangeInclusive(-3, 3), 0, Rand.RangeInclusive(-4, -2)))) return false;
            owner ??= host;
            dreamers.Add(p); fromMaps.Add(from); fromCells.Add(was);
            if (RZ_PocketDefOf.RZ_Dreaming != null && p != host && !p.health.hediffSet.HasHediff(RZ_PocketDefOf.RZ_Dreaming)) p.health.AddHediff(RZ_PocketDefOf.RZ_Dreaming);
            if (p != host) { invited.TryGetValue(p, out int n); invited[p] = n + 1; }
            RZSfx.Play("Spirit", c, p.DrawPos);
            return true;
        }

        /// <summary>The real world the dream hangs off: wherever its owner is (or was).</summary>
        private Map DreamWorldSource(Pawn host)
        {
            Map m = host?.MapHeld;
            if (m == castle || m?.Parent is PocketMapParent) m = (castle?.Parent as PocketMapParent)?.sourceMap ?? Find.AnyPlayerHomeMap;
            return m ?? Find.AnyPlayerHomeMap;
        }

        public void Wake(Pawn p)
        {
            int i = dreamers.IndexOf(p);
            Map back = i >= 0 ? fromMaps[i] : null;
            IntVec3 cell = i >= 0 ? fromCells[i] : IntVec3.Invalid;
            if (back == null || !Find.Maps.Contains(back) || back == castle) { back = DreamWorldSource(owner); cell = back?.Center ?? IntVec3.Invalid; }
            if (back == null) return;
            if (!cell.IsValid || !cell.InBounds(back)) cell = back.Center;
            if (i >= 0) { dreamers.RemoveAt(i); fromMaps.RemoveAt(i); fromCells.RemoveAt(i); }
            Hediff h = RZ_PocketDefOf.RZ_Dreaming == null ? null : p.health.hediffSet.GetFirstHediffOfDef(RZ_PocketDefOf.RZ_Dreaming);
            if (h != null) p.health.RemoveHediff(h);
            if (p.MapHeld == castle) PocketTransfer.Move(p, back, cell);
        }

        public void WakeAll()
        {
            foreach (Pawn p in dreamers.ToList()) Wake(p);
            if (castle != null) foreach (Pawn p in castle.mapPawns.AllPawnsSpawned.ToList()) Wake(p);
        }

        public void Reshape(int to)
        {
            if (castle == null) return;
            form = to;
            Shape(castle, to);
            if (FxManager.On) FxManager.Add(castle, new FxWaves { at = castle.Center.ToVector3Shifted(), col = to == 1 ? new Color(0.3f, 0.2f, 0.4f) : new Color(0.8f, 0.95f, 1f), radius = 18f, count = 4 });
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 250 != 0) return;
            if (castle != null)
            {
                if (!Find.Maps.Contains(castle)) { castle = null; dreamers.Clear(); fromMaps.Clear(); fromCells.Clear(); }
                else
                {
                    for (int i = dreamers.Count - 1; i >= 0; i--)
                        if (dreamers[i] == null || dreamers[i].Dead || dreamers[i].Destroyed || dreamers[i].MapHeld != castle) { dreamers.RemoveAt(i); fromMaps.RemoveAt(i); fromCells.RemoveAt(i); }
                    // Without the Witch, nothing holds the dream together: everyone wakes.
                    if (owner == null || owner.Dead || !Echidna.Is(owner)) { if (castle.mapPawns.AllPawnsSpawnedCount > 0) WakeAll(); }
                    else
                    {
                        PocketTransfer.KeepParent(castle, DreamWorldSource(owner));
                        TeaParty();
                    }
                }
            }
            for (int i = sealedAreas.Count - 1; i >= 0; i--)
            {
                SealedArea a = sealedAreas[i];
                if (a.pocket == null || !Find.Maps.Contains(a.pocket) || a.source == null || !Find.Maps.Contains(a.source)) { sealedAreas.RemoveAt(i); continue; }
                // With whoever made it gone, the fold comes undone and the piece of the world drops back into place.
                if (a.sealer == null || a.sealer.Dead || a.sealer.Destroyed) { Unseal(a); continue; }
                PocketTransfer.KeepParent(a.pocket, a.source);
            }
        }

        /// <summary>Anyone at the table while the Witch is here takes tea with her, and comes away knowing a little more.</summary>
        private void TeaParty()
        {
            if (form != 0 || owner.MapHeld != castle) return;
            Thing table = castle.listerThings.ThingsOfDef(RZ_PocketDefOf.RZ_DreamTeaTable).FirstOrDefault();
            if (table == null) return;
            foreach (Pawn p in castle.mapPawns.AllPawnsSpawned)
            {
                if (p == owner || !p.RaceProps.Humanlike || !p.Position.InHorDistOf(table.Position, 2.5f)) continue;
                var mem = p.needs?.mood?.thoughts?.memories;
                if (mem == null || RZ_PocketDefOf.RZ_TeaParty == null || mem.GetFirstMemoryOfDef(RZ_PocketDefOf.RZ_TeaParty) != null) continue;
                mem.TryGainMemory(RZ_PocketDefOf.RZ_TeaParty, owner);
                p.skills?.Learn(SkillDefOf.Intellectual, 1500f, true);
                p.needs?.joy?.GainJoy(0.4f, JoyKindDefOf.Social);
                MoteMaker.ThrowText(p.DrawPos, castle, "RZ_DreamTea".Translate(), new Color(0.9f, 0.85f, 1f), 2.5f);
            }
        }

        // ───── Sphinx: a piece of the world, put away ─────

        private static bool sealing;
        private static readonly Dictionary<Pawn, int> lastSeal = new Dictionary<Pawn, int>();

        /// <summary>
        /// Seal an area away, once. The pocket map is made inside a loading event, the way the game makes any new map,
        /// and a second request for the same sealer in the same moment is ignored. (If anything inside went wrong and
        /// the cast was retried, it used to make a new pocket map every tick.)
        /// </summary>
        public void SealLater(Pawn sealer, Map map, IntVec3 center, float radius)
        {
            int now = Find.TickManager.TicksGame;
            if (sealing || (sealer != null && lastSeal.TryGetValue(sealer, out int t) && now - t < 120 && now >= t)) return;
            if (sealer != null) lastSeal[sealer] = now;
            sealing = true;
            LongEventHandler.QueueLongEvent(() =>
            {
                try { Seal(sealer, map, center, radius); }
                catch (System.Exception e) { Log.Error("[Re:Zero] Dimensional seal failed: " + e); }
                finally { sealing = false; }
            }, "RZ_Sealing", false, null);
        }

        public SealedArea Seal(Pawn sealer, Map map, IntVec3 center, float radius)
        {
            if (map == null || RZ_PocketDefOf.RZ_SphinxPocketMap == null || map.Parent is PocketMapParent || !Find.Maps.Contains(map)) return null;
            if (sealedAreas.Any(x => x.source == map && x.center.DistanceTo(center) < x.radius + radius + 1f)) return null;
            var a = new SealedArea { source = map, center = center, radius = radius, sealer = sealer };
            a.cells = GenRadial.RadialCellsAround(center, radius, true).Where(c => c.InBounds(map)).ToList();
            var set = new HashSet<IntVec3>(a.cells);
            int size = Mathf.Max(30, Mathf.CeilToInt(radius * 2f) + 14);
            a.pocket = PocketMapUtility.GeneratePocketMap(new IntVec3(size, 1, size), RZ_PocketDefOf.RZ_SphinxPocketMap, null, map);
            if (a.pocket == null) return null;
            // Registered straight away, so whatever happens next the pocket is never left orphaned: Unseal can always put it back.
            sealedAreas.Add(a);
            try { GameCondition_DreamSky.Set(a.pocket, 2); } catch (System.Exception e) { Log.Warning("[Re:Zero] Pocket sky: " + e.Message); }
            // the ground and the roof go first, then everything standing on it
            foreach (IntVec3 c in a.cells)
            {
                IntVec3 d = a.ToPocket(c);
                if (!d.InBounds(a.pocket)) continue;
                a.pocket.terrainGrid.SetTerrain(d, map.terrainGrid.TerrainAt(c));
                RoofDef roof = map.roofGrid.RoofAt(c);
                if (roof != null) a.pocket.roofGrid.SetRoof(d, roof);
            }
            foreach (Thing t in Movable(map, set, sealer).ToList())
            {
                try { Shift(t, map, a.pocket, a.ToPocket(t.Position)); }
                catch (System.Exception e) { Log.Warning("[Re:Zero] Couldn't move " + t + " into the pocket: " + e.Message); }
            }
            foreach (IntVec3 c in a.cells)
            {
                map.roofGrid.SetRoof(c, null);
                if (RZ_PocketDefOf.RZ_SeveredSpace != null && c.GetFirstPawn(map) == null) map.terrainGrid.SetTerrain(c, RZ_PocketDefOf.RZ_SeveredSpace);
            }
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = center.ToVector3Shifted(), col = new Color(0.95f, 0.95f, 1f), radius = radius + 1f, count = 3 });
            RZSfx.Play("TimeStop", map, center.ToVector3Shifted());
            return a;
        }

        public void Unseal(SealedArea a)
        {
            if (a == null) return;
            sealedAreas.Remove(a);
            if (a.source == null || !Find.Maps.Contains(a.source) || a.pocket == null || !Find.Maps.Contains(a.pocket)) return;
            Map map = a.source;
            foreach (IntVec3 c in a.cells)
            {
                IntVec3 d = a.ToPocket(c);
                if (!d.InBounds(a.pocket)) continue;
                map.terrainGrid.SetTerrain(c, a.pocket.terrainGrid.TerrainAt(d));
                map.roofGrid.SetRoof(c, a.pocket.roofGrid.RoofAt(d));
            }
            var inside = new HashSet<IntVec3>(a.cells.Select(a.ToPocket));
            foreach (Thing t in a.pocket.listerThings.AllThings.Where(t => t.Spawned && !(t is Pawn) && inside.Contains(t.Position)).ToList())
                Shift(t, a.pocket, map, a.ToSource(t.Position));
            // Everyone in there comes back too, wherever they'd wandered to.
            foreach (Pawn p in a.pocket.mapPawns.AllPawnsSpawned.ToList())
            {
                IntVec3 back = inside.Contains(p.Position) ? a.ToSource(p.Position) : a.center;
                PocketTransfer.Move(p, map, back);
            }
            PocketMapUtility.DestroyPocketMap(a.pocket);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = a.center.ToVector3Shifted(), col = new Color(0.95f, 0.95f, 1f), radius = a.radius + 1f, count = 3 });
            RZSfx.Play("Shockwave", map, a.center.ToVector3Shifted());
        }

        private static IEnumerable<Thing> Movable(Map map, HashSet<IntVec3> cells, Pawn sealer)
        {
            var seen = new HashSet<Thing>();
            foreach (IntVec3 c in cells)
                foreach (Thing t in c.GetThingList(map))
                {
                    if (t == sealer || !seen.Add(t) || !t.Spawned) continue;
                    if (t is MapPortal || t is Skyfaller || t.def.category == ThingCategory.Mote || t.def.category == ThingCategory.Ethereal && !(t is Blueprint)) continue;
                    if (t.def.size.x * t.def.size.z > 1 && !GenAdj.OccupiedRect(t).Cells.All(cells.Contains)) continue;   // only whole things
                    yield return t;
                }
        }

        private static void Shift(Thing t, Map from, Map to, IntVec3 at)
        {
            if (!at.InBounds(to)) return;
            if (t is Pawn p) { PocketTransfer.Move(p, to, at); return; }
            Rot4 rot = t.Rotation;
            t.DeSpawn(DestroyMode.Vanish);
            GenSpawn.Spawn(t, at, to, rot, WipeMode.VanishOrMoveAside);
        }

        public SealedArea AreaWith(Map m) => sealedAreas.FirstOrDefault(a => a.pocket == m || a.source == m);

        // ───── buttons ─────

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            DreamWorld w = I;
            if (w == null || p?.Map == null) yield break;
            if (IsCastle(p.Map))
            {
                if (p == w.owner)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = "RZ_DreamReshape".Translate(),
                        defaultDesc = "RZ_DreamReshapeDesc".Translate(),
                        icon = ContentFinder<Texture2D>.Get("ReZero/Spells/EnterDream", false) ?? BaseContent.BadTex,
                        action = () => Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                        {
                            new FloatMenuOption("RZ_DreamFormTea".Translate(), () => w.Reshape(0)),
                            new FloatMenuOption("RZ_DreamFormVoid".Translate(), () => w.Reshape(1)),
                        })),
                    };
                    var others = w.castle.mapPawns.AllPawnsSpawned.Where(x => x != p).ToList();
                    if (others.Count > 0)
                        yield return new Command_Action
                        {
                            defaultLabel = "RZ_DreamWakeOthers".Translate(),
                            defaultDesc = "RZ_DreamWakeOthersDesc".Translate(),
                            icon = ContentFinder<Texture2D>.Get("ReZero/Spells/EnterDream", false) ?? BaseContent.BadTex,
                            action = () =>
                            {
                                var opts = others.Select(x => new FloatMenuOption(x.LabelShortCap, () => w.Wake(x))).ToList();
                                opts.Insert(0, new FloatMenuOption("RZ_DreamWakeEveryone".Translate(), () => { foreach (Pawn x in others) w.Wake(x); }));
                                Find.WindowStack.Add(new FloatMenu(opts));
                            },
                        };
                }
                else if (w.owner != null && w.owner.Faction == Faction.OfPlayer && !w.owner.Dead)
                    yield return new Command_Action
                    {
                        defaultLabel = "RZ_DreamAskWake".Translate(),
                        defaultDesc = "RZ_DreamAskWakeDesc".Translate(w.owner.Named("PAWN")),
                        icon = ContentFinder<Texture2D>.Get("ReZero/Spells/EnterDream", false) ?? BaseContent.BadTex,
                        action = () => w.Wake(p),
                    };
            }
        }

        public override void ExposeData()
        {
            Scribe_References.Look(ref castle, "castle");
            Scribe_References.Look(ref owner, "owner");
            Scribe_Values.Look(ref form, "form");
            Scribe_Collections.Look(ref dreamers, "dreamers", LookMode.Reference);
            Scribe_Collections.Look(ref fromMaps, "fromMaps", LookMode.Reference);
            Scribe_Collections.Look(ref fromCells, "fromCells", LookMode.Value);
            Scribe_Collections.Look(ref invited, "invited", LookMode.Reference, LookMode.Value, ref tmpKeys, ref tmpVals);
            Scribe_Collections.Look(ref sealedAreas, "sealedAreas", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                dreamers ??= new List<Pawn>(); fromMaps ??= new List<Map>(); fromCells ??= new List<IntVec3>();
                invited ??= new Dictionary<Pawn, int>(); sealedAreas ??= new List<SealedArea>();
                invited.RemoveAll(kv => kv.Key == null);
                int n = Mathf.Min(dreamers.Count, Mathf.Min(fromMaps.Count, fromCells.Count));
                while (dreamers.Count > n) dreamers.RemoveAt(dreamers.Count - 1);
                while (fromMaps.Count > n) fromMaps.RemoveAt(fromMaps.Count - 1);
                while (fromCells.Count > n) fromCells.RemoveAt(fromCells.Count - 1);
            }
        }
    }

    // ───────────────────────── abilities ─────────────────────────

    public class CompProperties_EnterDream : CompProperties_AbilityEffect
    {
        public CompProperties_EnterDream() => compClass = typeof(CompAbilityEffect_EnterDream);
    }

    /// <summary>Echidna into her own dream, or out of it.</summary>
    public class CompAbilityEffect_EnterDream : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            DreamWorld w = DreamWorld.I;
            if (w == null) return;
            if (DreamWorld.IsCastle(c.MapHeld)) { w.Wake(c); return; }
            w.owner = c;
            if (w.Draw(c, c) && c.Faction == Faction.OfPlayer) CameraJumper.TryJump(c);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    public class CompProperties_DimensionalSeal : CompProperties_AbilityEffect
    {
        public float radius = 5.9f;
        public CompProperties_DimensionalSeal() => compClass = typeof(CompAbilityEffect_DimensionalSeal);
    }

    /// <summary>Sphinx puts a piece of the world in her pocket.</summary>
    public class CompAbilityEffect_DimensionalSeal : CompAbilityEffect
    {
        public new CompProperties_DimensionalSeal Props => (CompProperties_DimensionalSeal)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Map m = parent.pawn.Map;
            if (m == null || m.Parent is PocketMapParent) { if (throwMessages) Messages.Message("RZ_SealNotHere".Translate(), MessageTypeDefOf.RejectInput, false); return false; }
            if (DreamWorld.I?.sealedAreas.Any(a => a.source == m && a.center.DistanceTo(target.Cell) < a.radius + Props.radius + 1f) == true)
            { if (throwMessages) Messages.Message("RZ_SealOverlap".Translate(), MessageTypeDefOf.RejectInput, false); return false; }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            if (target.Cell.InHorDistOf(c.Position, Props.radius + 0.5f))
            {
                // She doesn't seal herself in by accident: she steps aside first.
                IntVec3 out_ = CellFinder.StandableCellNear(target.Cell + (c.Position - target.Cell) * 2, c.Map, 4f);
                if (out_.IsValid && !out_.InHorDistOf(target.Cell, Props.radius + 0.5f)) { c.Position = out_; c.Notify_Teleported(true, false); }
            }
            DreamWorld.I?.SealLater(c, c.Map, target.Cell, Props.radius);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    public class CompProperties_SphinxPocket : CompProperties_AbilityEffect
    {
        public CompProperties_SphinxPocket() => compClass = typeof(CompAbilityEffect_SphinxPocket);
    }

    /// <summary>Into a sealed-away piece of the world, out of it, or putting it back.</summary>
    public class CompAbilityEffect_SphinxPocket : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            if (DreamWorld.I?.sealedAreas.Any(a => a.sealer == parent.pawn) != true) { reason = "RZ_PocketNone".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            DreamWorld w = DreamWorld.I;
            if (w == null) return;
            var opts = new List<FloatMenuOption>();
            foreach (SealedArea a in w.sealedAreas.Where(x => x.sealer == c).ToList())
            {
                SealedArea aa = a;
                string where = a.source?.Parent?.LabelCap ?? "?";
                if (c.MapHeld == a.pocket)
                    opts.Add(new FloatMenuOption("RZ_PocketLeave".Translate(), () =>
                    {
                        IntVec3 outside = CellFinder.StandableCellNear(aa.center + new IntVec3(Mathf.CeilToInt(aa.radius) + 2, 0, 0), aa.source, 6f);
                        PocketTransfer.Move(c, aa.source, outside.IsValid ? outside : aa.center);
                    }));
                else
                    opts.Add(new FloatMenuOption("RZ_PocketEnter".Translate(where), () => PocketTransfer.Move(c, aa.pocket, aa.pocket.Center)));
                opts.Add(new FloatMenuOption("RZ_PocketRelease".Translate(where), () => w.Unseal(aa)));
            }
            if (opts.Count == 1) opts[0].action();
            else if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }
}
