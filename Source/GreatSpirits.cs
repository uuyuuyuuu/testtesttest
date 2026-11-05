using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // The rest of the Four Great Spirits (Puck, who could stand with them, is elsewhere).
    //  - The Stone, Muspel: no will, no words. Wherever it rests the land is a Sanctum: crops grow faster and people mend
    //    faster. It drifts on unless someone anchors it, and Vollachia's way is a convict made its contractor, whose
    //    mind is crushed by the nothing that pours into them. It goes where its anchor goes. Kill it, or lose it, and the
    //    land it had rooted into is barren for a while. A spirit eater could swallow it, if they don't burst.
    //  - The Sacred Beast, Odglass: a great white bear, the Benevolent Mother of Gusteko. Snow falls wherever she is,
    //    and she knows everything under it. She chooses Holy Kings from anyone at all who can talk to spirits (she
    //    doesn't really listen, but she does choose), and shares her sight with them while snow falls on them.
    //    A benevolent monster: strike her and find out.
    //  - The Arbitrator, Melakuera: a winged horse of fire who hunts silver-haired half-elves as the Witch's spawn.
    //    He sends his little eyes first, then comes as seven bodies that are all one being. Puck's ice bites him.
    //  - The Slasher, Zarestia: keep her Light Sphere and she comes for it, tearing the town apart and holding everyone
    //    else up in the wind so they don't get hurt. You can't beat her, but you can sit down and take it, the way
    //    Ricardo did, until she's willing to talk. And she can't bear alcohol.

    [DefOf]
    public static class RZ_GreatSpiritDefOf
    {
        public static PawnKindDef RZ_Muspel;
        public static PawnKindDef RZ_Odglass;
        public static PawnKindDef RZ_Melakuera;
        public static PawnKindDef RZ_Zarestia;
        public static HediffDef RZ_StoneBody;
        public static HediffDef RZ_MotherBody;
        public static HediffDef RZ_ArbitratorBody;
        public static HediffDef RZ_SlasherBody;
        public static HediffDef RZ_StoneAnchor;
        public static HediffDef RZ_StoneWithin;
        public static HediffDef RZ_Sanctum;
        public static HediffDef RZ_HolyKing;
        public static HediffDef RZ_MotherSees;
        public static HediffDef RZ_HeldAloft;
        public static HediffDef RZ_Enduring;
        public static HediffDef RZ_AlcoholShock;
        public static HediffDef RZ_SlasherFavour;
        public static GameConditionDef RZ_OdglassSnow;
        public static GameConditionDef RZ_Uprooted;
        public static ThoughtDef RZ_MadeAnAnchor;
        public static ThoughtDef RZ_ArbitratorGrave;
        static RZ_GreatSpiritDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_GreatSpiritDefOf));
    }

    public class GreatSpiritWorld : WorldComponent
    {
        public Pawn anchor, holyKing, arbitratorTarget;
        public int nextSnowGift = -1, eyesUntil = -1, zarestiaReturnAt = -1;
        public bool melakueraGone, zarestiaCalm;
        public List<Pawn> grudges = new List<Pawn>();

        public GreatSpiritWorld(World world) : base(world) { }
        public static GreatSpiritWorld Of => Find.World?.GetComponent<GreatSpiritWorld>();

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 250 == 113 && eyesUntil > 0) GreatSpirits.Eyes(this, now);
            if (now % 2500 != 1311) return;
            foreach (Map m in Find.Maps) GreatSpirits.SanctumHour(m);
            GreatSpirits.FollowAnchor(this);
            if (holyKing != null && (holyKing.Dead || holyKing.Destroyed)) holyKing = null;
            if (holyKing != null && holyKing.MapHeld != null && holyKing.MapHeld.IsPlayerHome)
            {
                if (nextSnowGift < 0) nextSnowGift = now + 15 * GenDate.TicksPerDay;
                else if (now >= nextSnowGift)
                {
                    nextSnowGift = now + 15 * GenDate.TicksPerDay;
                    GreatSpirits.Snow(holyKing.MapHeld, GenDate.TicksPerDay);
                    Messages.Message("RZ_MotherSnowGift".Translate(holyKing.Named("PAWN")), holyKing, MessageTypeDefOf.NeutralEvent, false);
                }
            }
            if (zarestiaReturnAt > 0 && now >= zarestiaReturnAt && RZMod.Settings.greatSpirits)
            {
                Map m = GreatSpirits.SphereMap();
                if (m != null && GreatSpirits.Zarestia(m)) zarestiaReturnAt = -1;
                else zarestiaReturnAt = now + GenDate.TicksPerDay;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref anchor, "anchor", true);
            Scribe_References.Look(ref holyKing, "holyKing", true);
            Scribe_References.Look(ref arbitratorTarget, "arbitratorTarget");
            Scribe_Values.Look(ref nextSnowGift, "nextSnowGift", -1);
            Scribe_Values.Look(ref eyesUntil, "eyesUntil", -1);
            Scribe_Values.Look(ref zarestiaReturnAt, "zarestiaReturnAt", -1);
            Scribe_Values.Look(ref melakueraGone, "melakueraGone");
            Scribe_Values.Look(ref zarestiaCalm, "zarestiaCalm");
            Scribe_Collections.Look(ref grudges, "grudges", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { grudges ??= new List<Pawn>(); grudges.RemoveAll(g => g == null); }
        }
    }

    public static class GreatSpirits
    {
        public static readonly Color StoneCol = new Color(0.6f, 0.55f, 0.45f), SnowCol = new Color(0.85f, 0.92f, 1f),
            FireCol = new Color(1f, 0.55f, 0.15f), WindCol = new Color(0.7f, 1f, 0.55f);

        private static T Body<T>(Pawn p) where T : Hediff => p?.health?.hediffSet?.GetFirstHediff<T>();
        public static bool IsStone(Pawn p) => Body<Hediff_StoneBody>(p) != null;
        public static bool IsMother(Pawn p) => Body<Hediff_MotherBody>(p) != null;
        public static bool IsArbitrator(Pawn p) => Body<Hediff_ArbitratorBody>(p) != null;
        public static bool IsSlasher(Pawn p) => Body<Hediff_SlasherBody>(p) != null;

        public static Pawn Find(Map map, System.Func<Pawn, bool> what) => map?.mapPawns.AllPawnsSpawned.FirstOrDefault(what);

        public static Pawn Spawn(PawnKindDef kind, Map map, IntVec3 at, Faction f = null)
        {
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, f, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            GenSpawn.Spawn(p, at, map, Rot4.South);
            HediffDef body = kind == RZ_GreatSpiritDefOf.RZ_Muspel ? RZ_GreatSpiritDefOf.RZ_StoneBody : kind == RZ_GreatSpiritDefOf.RZ_Odglass ? RZ_GreatSpiritDefOf.RZ_MotherBody
                : kind == RZ_GreatSpiritDefOf.RZ_Melakuera ? RZ_GreatSpiritDefOf.RZ_ArbitratorBody : null;
            if (body != null && !p.health.hediffSet.HasHediff(body)) p.health.AddHediff(body);
            return p;
        }

        // ───────── The Stone ─────────

        public static bool SanctumOn(Map map)
        {
            if (map == null) return false;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
                if (IsStone(all[i]) || (RZ_GreatSpiritDefOf.RZ_StoneWithin != null && all[i].health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_StoneWithin))) return true;
            return false;
        }

        /// <summary>Once an hour on a Sanctum: crops grow by day a third faster, and the people and animals on it mend.</summary>
        public static void SanctumHour(Map map)
        {
            if (!SanctumOn(map)) return;
            int h = GenLocalDate.HourOfDay(map);
            if (h >= 6 && h < 20)
                foreach (Thing t in map.listerThings.ThingsInGroup(ThingRequestGroup.Plant))
                {
                    if (!(t is Plant pl) || pl.LifeStage != PlantLifeStage.Growing || pl.def.plant == null || pl.def.plant.growDays <= 0f) continue;
                    float rate = pl.GrowthRate;
                    if (rate <= 0f) continue;
                    pl.Growth = Mathf.Min(1f, pl.Growth + rate * 2500f / (60000f * pl.def.plant.growDays) * 0.35f);
                }
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p.Faction != Faction.OfPlayer || p.Dead || RZ_GreatSpiritDefOf.RZ_Sanctum == null) continue;
                Hediff s = p.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_Sanctum) ?? p.health.AddHediff(RZ_GreatSpiritDefOf.RZ_Sanctum);
                HediffComp_Disappears d = s.TryGetComp<HediffComp_Disappears>();
                if (d != null) d.ticksToDisappear = 3000;
            }
        }

        /// <summary>The Stone stays with whoever is contracted to it: the anchor goes somewhere, it turns up there.</summary>
        public static void FollowAnchor(GreatSpiritWorld w)
        {
            Pawn a = w.anchor;
            if (a == null) return;
            if (a.Dead || a.Destroyed || !a.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_StoneAnchor))
            {
                w.anchor = null;
                foreach (Map m in Verse.Find.Maps.ToList())
                {
                    Pawn s = Find(m, IsStone);
                    if (s != null) Leave(s, "RZ_StoneAnchorDied");
                }
                return;
            }
            Map am = a.Spawned ? a.Map : null;
            foreach (Map m in Verse.Find.Maps.ToList())
            {
                Pawn s = Find(m, IsStone);
                if (s != null && m != am) { if (FxManager.On) Dust(m, s.DrawPos); s.DeSpawn(); Verse.Find.WorldPawns.PassToWorld(s, PawnDiscardDecideMode.Discard); }
            }
            if (am != null && Find(am, IsStone) == null && RZ_GreatSpiritDefOf.RZ_Muspel != null)
            {
                IntVec3 at = CellFinder.RandomClosewalkCellNear(a.Position, am, 6);
                Pawn s = Spawn(RZ_GreatSpiritDefOf.RZ_Muspel, am, at);
                if (Body<Hediff_StoneBody>(s) is Hediff_StoneBody b) b.leaveAt = -1;
                Dust(am, s.DrawPos);
                Messages.Message("RZ_StoneFollows".Translate(a.Named("PAWN")), s, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        public static void Dust(Map map, Vector3 at)
        {
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = at, col = StoneCol, radius = 3f, sparks = 30, smoke = new Color(0.55f, 0.5f, 0.42f, 0.5f) });
        }

        /// <summary>The ground heaves as the Stone pulls its roots out: walls crack, things fall.</summary>
        public static void Quake(Map map, float strength)
        {
            Verse.Find.CameraDriver?.shaker?.DoShake(3f * strength);
            List<Thing> b = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial).Where(t => t.def.useHitPoints && t.Spawned).InRandomOrder().Take(Mathf.RoundToInt(10 * strength)).ToList();
            foreach (Thing t in b) t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(10f, 40f) * strength));
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Downed).InRandomOrder().Take(6).ToList())
                p.stances?.stunner?.StunFor(90, null, false, false);
        }

        public static void Leave(Pawn stone, string why)
        {
            Map map = stone.Map;
            if (map == null) return;
            Dust(map, stone.DrawPos);
            Quake(map, 0.6f);
            Verse.Find.LetterStack.ReceiveLetter("RZ_StoneLeavesLabel".Translate(), why.Translate(), LetterDefOf.NeutralEvent, new TargetInfo(stone.Position, map));
            stone.Destroy();
        }

        public static IEnumerable<Pawn> Prisoners(Map map) => map.mapPawns.PrisonersOfColonySpawned.Where(p => p.RaceProps.Humanlike && !p.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_StoneAnchor));

        /// <summary>Vollachia's way: a prisoner forced into the contract. The Stone stays with them. They aren't there any more.</summary>
        public static void Bind(Pawn binder, Pawn prisoner)
        {
            Map map = prisoner.MapHeld;
            prisoner.health.AddHediff(RZ_GreatSpiritDefOf.RZ_StoneAnchor);
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w != null)
            {
                if (w.anchor != null && w.anchor != prisoner && !w.anchor.Dead) w.anchor.health.RemoveHediff(w.anchor.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_StoneAnchor));
                w.anchor = prisoner;
            }
            Pawn stone = Find(map, IsStone);
            if (stone != null && Body<Hediff_StoneBody>(stone) is Hediff_StoneBody b) b.leaveAt = -1;
            if (prisoner.Spawned && FxManager.On) FxManager.Add(map, new FxWaves { at = prisoner.DrawPos, col = StoneCol, radius = 2f, count = 3 });
            foreach (Pawn c in map.mapPawns.FreeColonistsSpawned)
                if (RZ_GreatSpiritDefOf.RZ_MadeAnAnchor != null) c.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GreatSpiritDefOf.RZ_MadeAnAnchor);
            Verse.Find.LetterStack.ReceiveLetter("RZ_StoneBoundLabel".Translate(), "RZ_StoneBound".Translate(binder.Named("PAWN"), prisoner.Named("ANCHOR")), LetterDefOf.NeutralEvent, prisoner);
        }

        /// <summary>A spirit eater swallows the Stone whole, as Arakiya did. It should make them burst.</summary>
        public static void Devour(Pawn eater, Pawn stone)
        {
            Map map = eater.Map;
            float burst = SpiritEaters.PillarOf(eater) != null ? 0.15f : 0.45f;
            Dust(map, stone.DrawPos);
            stone.Destroy();
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w?.anchor != null) { w.anchor.health.RemoveHediff(w.anchor.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_StoneAnchor)); w.anchor = null; }
            if (Rand.Chance(burst))
            {
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = eater.DrawPos, col = StoneCol, radius = 4f, sparks = 50 });
                Verse.Find.LetterStack.ReceiveLetter("RZ_StoneBurstLabel".Translate(), "RZ_StoneBurst".Translate(eater.Named("PAWN")), LetterDefOf.Death, new TargetInfo(eater.Position, map));
                eater.Kill(null);
                Uproot(map);
                return;
            }
            SpiritEaters.Eat(eater, ManaElement.Earth, 3f, 0.6f);
            eater.health.AddHediff(RZ_GreatSpiritDefOf.RZ_StoneWithin);
            Verse.Find.LetterStack.ReceiveLetter("RZ_StoneEatenLabel".Translate(), "RZ_StoneEaten".Translate(eater.Named("PAWN")), LetterDefOf.PositiveEvent, eater);
        }

        public static void Uproot(Map map)
        {
            Quake(map, 1.5f);
            if (RZ_GreatSpiritDefOf.RZ_Uprooted != null)
                map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(RZ_GreatSpiritDefOf.RZ_Uprooted, 20 * GenDate.TicksPerDay));
        }

        // ───────── The Mother ─────────

        public static void Snow(Map map, int ticks)
        {
            if (map == null || RZ_GreatSpiritDefOf.RZ_OdglassSnow == null) return;
            GameCondition c = map.gameConditionManager.GetActiveCondition(RZ_GreatSpiritDefOf.RZ_OdglassSnow);
            if (c != null) { c.TicksLeft = Mathf.Max(c.TicksLeft, ticks); return; }
            map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(RZ_GreatSpiritDefOf.RZ_OdglassSnow, ticks));
        }

        public static bool Snowing(Map map) => map != null && (map.weatherManager.SnowRate > 0.05f || (RZ_GreatSpiritDefOf.RZ_OdglassSnow != null && map.gameConditionManager.ConditionIsActive(RZ_GreatSpiritDefOf.RZ_OdglassSnow)));

        /// <summary>Under the snow, the Mother knows everything, and so does whoever she shares it with: nothing hidden, and the hostile are seen.</summary>
        public static void UnderTheSnow(Map map)
        {
            map.fogGrid.ClearAllFog();
            if (RZ_GreatSpiritDefOf.RZ_MotherSees == null) return;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (!p.HostileTo(Faction.OfPlayer) || p.Dead) continue;
                Hediff s = p.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_MotherSees) ?? p.health.AddHediff(RZ_GreatSpiritDefOf.RZ_MotherSees);
                HediffComp_Disappears d = s.TryGetComp<HediffComp_Disappears>();
                if (d != null) d.ticksToDisappear = 600;
            }
        }

        public static bool SpiritUser(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            return (g != null && g.spirits.Count > 0) || Puck.Crystal(p) != null;
        }

        /// <summary>Ask the Benevolent Mother to choose you. She chooses whom she likes; it isn't about birth, and she doesn't really listen.</summary>
        public static void AskMother(Pawn p, Pawn mother)
        {
            Hediff_MotherBody m = Body<Hediff_MotherBody>(mother);
            if (m == null) return;
            m.asked.Add(p.thingIDNumber);
            float chance = 0.3f + 0.01f * (p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0);
            if (!Rand.Chance(chance)) { Messages.Message("RZ_MotherIgnores".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false); return; }
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w?.holyKing != null && w.holyKing != p && !w.holyKing.Dead)
            {
                Hediff old = w.holyKing.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_HolyKing);
                if (old != null) w.holyKing.health.RemoveHediff(old);
            }
            if (!p.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_HolyKing)) p.health.AddHediff(RZ_GreatSpiritDefOf.RZ_HolyKing);
            if (w != null) { w.holyKing = p; w.nextSnowGift = Verse.Find.TickManager.TicksGame + 15 * GenDate.TicksPerDay; }
            if (FxManager.On) FxManager.Add(p.Map, new FxWaves { at = p.DrawPos, col = SnowCol, radius = 3f, count = 3 });
            Verse.Find.LetterStack.ReceiveLetter("RZ_HolyKingLabel".Translate(), "RZ_HolyKing".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        // ───────── The Arbitrator ─────────

        public static Pawn ArbitratorQuarry(Map map) =>
            map?.mapPawns.FreeColonistsSpawned.Where(p => HalfElf.Is(p) && HalfElf.SilverHaired(p) && !p.Dead).RandomElementWithFallback();

        /// <summary>His little eyes first: red lights in the dark around her, for a day or two. Then he comes.</summary>
        public static void Eyes(GreatSpiritWorld w, int now)
        {
            Pawn t = w.arbitratorTarget;
            if (t == null || t.Dead || w.melakueraGone) { w.eyesUntil = -1; return; }
            if (t.Spawned && FxManager.On && Rand.Chance(0.5f))
            {
                Vector3 at = t.DrawPos + Quaternion.AngleAxis(Rand.Range(0f, 360f), Vector3.up) * Vector3.forward * Rand.Range(5f, 10f);
                FxManager.Add(t.Map, new FxBurst { at = at, col = FireCol, radius = 0.4f, sparks = 5 });
            }
            if (now < w.eyesUntil) return;
            w.eyesUntil = -1;
            if (t.Spawned && t.Map.IsPlayerHome) Arbitrator(t.Map, t);
        }

        /// <summary>Seven bodies, each a match for Puck, all of them the one Arbitrator.</summary>
        public static bool Arbitrator(Map map, Pawn quarry)
        {
            if (RZ_GreatSpiritDefOf.RZ_Melakuera == null || quarry == null) return false;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, CellFinder.EdgeRoadChance_Hostile)) return false;
            var bodies = new List<Pawn>();
            for (int i = 0; i < 7; i++)
            {
                Pawn b = Spawn(RZ_GreatSpiritDefOf.RZ_Melakuera, map, CellFinder.RandomClosewalkCellNear(edge, map, 6));
                if (Body<Hediff_ArbitratorBody>(b) is Hediff_ArbitratorBody h) h.quarry = quarry;
                b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = b.DrawPos, col = FireCol, radius = 1.6f, sparks = 20 });
                bodies.Add(b);
            }
            Verse.Find.LetterStack.ReceiveLetter("RZ_ArbitratorLabel".Translate(), "RZ_Arbitrator".Translate(quarry.Named("PAWN")), LetterDefOf.ThreatBig, new LookTargets(bodies));
            return true;
        }

        public static void ArbitratorBodyFell(Pawn body)
        {
            Map map = body.MapHeld;
            if (map != null && FxManager.On) FxManager.Add(map, new FxBurst { at = body.DrawPos, col = FireCol, radius = 2.5f, sparks = 35, smoke = new Color(0.3f, 0.2f, 0.15f, 0.5f) });
            if (map == null || map.mapPawns.AllPawnsSpawned.Any(p => p != body && IsArbitrator(p) && !p.Dead)) return;
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w != null) { w.melakueraGone = true; w.grudges.Clear(); }
            Pawn q = Body<Hediff_ArbitratorBody>(body)?.quarry;
            if (q != null && !q.Dead && RZ_GreatSpiritDefOf.RZ_ArbitratorGrave != null) q.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GreatSpiritDefOf.RZ_ArbitratorGrave);
            Verse.Find.LetterStack.ReceiveLetter("RZ_ArbitratorGoneLabel".Translate(), "RZ_ArbitratorGone".Translate(q?.LabelShort ?? "-"), LetterDefOf.PositiveEvent, new TargetInfo(body.PositionHeld, map));
        }

        /// <summary>Hits on the great spirits: Puck's kind of ice bites the Arbitrator; the Mother doesn't forgive; hostages in the wind aren't hurt.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (RZ_GreatSpiritDefOf.RZ_HeldAloft != null && victim.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_HeldAloft)) { absorbed = true; return; }
            Pawn by = dinfo.Instigator as Pawn;
            if (IsArbitrator(victim))
            {
                if (dinfo.Def == RZ_MagicDefOf.RZ_MagicIce || dinfo.Def == DamageDefOf.Frostbite) dinfo.SetAmount(dinfo.Amount * 1.6f);
                GreatSpiritWorld w = GreatSpiritWorld.Of;
                if (by != null && w != null && !w.grudges.Contains(by) && !IsArbitrator(by)) w.grudges.Add(by);
                return;
            }
            if (IsMother(victim) && by != null && by.Faction == Faction.OfPlayer)
            {
                if (!victim.InMentalState) victim.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                GreatSpiritWorld w = GreatSpiritWorld.Of;
                if (w?.holyKing == by)
                {
                    Hediff hk = by.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_HolyKing);
                    if (hk != null) by.health.RemoveHediff(hk);
                    w.holyKing = null;
                    Messages.Message("RZ_HolyKingLost".Translate(by.Named("PAWN")), by, MessageTypeDefOf.NegativeEvent, false);
                }
                return;
            }
            if (IsSlasher(victim))
            {
                Hediff_SlasherBody z = Body<Hediff_SlasherBody>(victim);
                if (by != null && by.Faction == Faction.OfPlayer) z.endured = 0;   // she can't hear anyone while she's being hit
                if (RZ_GreatSpiritDefOf.RZ_AlcoholShock != null && victim.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_AlcoholShock)) dinfo.SetAmount(dinfo.Amount * 1.5f);
                return;
            }
            // Someone sitting there taking it, the way Ricardo did: she won't kill them, and each blow counts.
            if (by != null && IsSlasher(by) && RZ_GreatSpiritDefOf.RZ_Enduring != null && victim.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_Enduring))
            {
                dinfo.SetAmount(Mathf.Min(dinfo.Amount, 6f));
                Hediff_SlasherBody z = Body<Hediff_SlasherBody>(by);
                if (z != null && ++z.endured >= 8) WitchFactorComponent.Instance?.Defer(() => z.Calm(victim));
            }
        }

        // ───────── The Slasher ─────────

        public static Thing SphereItem(Map map) => RZ_SpiritsDefOf.RZ_LightSphereItem == null ? null : map.listerThings.ThingsOfDef(RZ_SpiritsDefOf.RZ_LightSphereItem).FirstOrDefault();

        public static Pawn SphereHolder(Map map) => map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => !IsSlasher(p) && Spirits.HoldsSphere(p));

        public static Map SphereMap() => Verse.Find.Maps.FirstOrDefault(m => m.IsPlayerHome && (SphereItem(m) != null || SphereHolder(m) != null));

        public static bool Zarestia(Map map)
        {
            if (RZ_GreatSpiritDefOf.RZ_Zarestia == null || Find(map, IsSlasher) != null) return false;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, CellFinder.EdgeRoadChance_Hostile)) return false;
            Pawn z = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_GreatSpiritDefOf.RZ_Zarestia, Faction.OfAncientsHostile, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, fixedGender: Gender.Female, fixedBiologicalAge: 22f, fixedChronologicalAge: 2000f, canGeneratePawnRelations: false));
            z.Name = new NameSingle("Zarestia");
            if (z.story != null) z.story.HairColor = new Color(0.95f, 0.96f, 0.93f);
            GenSpawn.Spawn(z, edge, map);
            if (!z.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_SlasherBody)) z.health.AddHediff(RZ_GreatSpiritDefOf.RZ_SlasherBody);
            if (Faction.OfAncientsHostile != null) LordMaker.MakeNewLord(Faction.OfAncientsHostile, new LordJob_AssaultColony(Faction.OfAncientsHostile, false, false, false, false, false), map, new[] { z });
            // Everyone not fighting is lifted into the sky, out of harm's way, as hostages.
            Pawn holder = SphereHolder(map);
            var lifted = new List<Pawn>();
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
            {
                if (p == holder || p.Drafted || p.Downed || RZ_GreatSpiritDefOf.RZ_HeldAloft == null) continue;
                p.health.AddHediff(RZ_GreatSpiritDefOf.RZ_HeldAloft);
                lifted.Add(p);
            }
            Verse.Find.CameraDriver?.shaker?.DoShake(2f);
            string text = "RZ_Shinigami".Translate(holder != null ? holder.LabelShort : "RZ_ShinigamiNoHolder".Translate().ToString(), lifted.Count);
            Verse.Find.LetterStack.ReceiveLetter("RZ_ShinigamiLabel".Translate(), text, LetterDefOf.ThreatBig, z);
            return true;
        }

        public static void ReleaseHostages(Map map)
        {
            if (RZ_GreatSpiritDefOf.RZ_HeldAloft == null) return;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_HeldAloft);
                if (h != null) p.health.RemoveHediff(h);
            }
        }

        public static bool CarriesAlcohol(Pawn p, out Thing drink)
        {
            drink = p.inventory?.innerContainer.FirstOrDefault(t => t.def.GetCompProperties<CompProperties_Drug>()?.chemical?.defName == "Alcohol");
            return drink != null;
        }

        // ───────── Gizmos on colonists ─────────

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!RZMod.Settings.greatSpirits || !p.Spawned || !p.IsColonistPlayerControlled || p.Downed) yield break;
            Map map = p.Map;
            Pawn stone = Find(map, IsStone);
            if (stone != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "RZ_BindStone".Translate(),
                    defaultDesc = "RZ_BindStoneDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("Things/ReZero/GreatSpirits/Muspel_south"),
                    action = () =>
                    {
                        var opts = Prisoners(map).Select(pr => new FloatMenuOption(pr.LabelShortCap, () => Bind(p, pr))).ToList();
                        if (opts.Count == 0) opts.Add(new FloatMenuOption("RZ_BindStoneNone".Translate(), null));
                        Verse.Find.WindowStack.Add(new FloatMenu(opts));
                    },
                };
                if (SpiritEaters.Is(p))
                    yield return new Command_Action
                    {
                        defaultLabel = "RZ_DevourStone".Translate(),
                        defaultDesc = "RZ_DevourStoneDesc".Translate(),
                        icon = ContentFinder<Texture2D>.Get("Things/ReZero/GreatSpirits/Muspel_south"),
                        action = () => Verse.Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_DevourStoneConfirm".Translate(p.Named("PAWN")), () => Devour(p, stone), true)),
                    };
            }
            Pawn mother = Find(map, IsMother);
            if (mother != null && !mother.InMentalState && SpiritUser(p) && Body<Hediff_MotherBody>(mother) is Hediff_MotherBody mb && !mb.asked.Contains(p.thingIDNumber)
                && !p.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_HolyKing))
                yield return new Command_Action
                {
                    defaultLabel = "RZ_AskMother".Translate(),
                    defaultDesc = "RZ_AskMotherDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("Things/ReZero/GreatSpirits/Odglass_south"),
                    action = () => AskMother(p, mother),
                };
            Pawn z = Find(map, IsSlasher);
            if (z != null && z.HostileTo(Faction.OfPlayer))
            {
                bool enduring = RZ_GreatSpiritDefOf.RZ_Enduring != null && p.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_Enduring);
                yield return new Command_Action
                {
                    defaultLabel = (enduring ? "RZ_StopEnduring" : "RZ_Endure").Translate(),
                    defaultDesc = "RZ_EndureDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("Things/ReZero/Apparel/ZarestiaKimono/ZarestiaKimono"),
                    action = () =>
                    {
                        if (enduring) { p.health.RemoveHediff(p.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_Enduring)); return; }
                        if (p.drafter != null) p.drafter.Drafted = false;
                        p.health.AddHediff(RZ_GreatSpiritDefOf.RZ_Enduring);
                        p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 6000), JobCondition.InterruptForced);
                    },
                };
                if (CarriesAlcohol(p, out Thing drink))
                {
                    var cmd = new Command_Action
                    {
                        defaultLabel = "RZ_ThrowAlcohol".Translate(),
                        defaultDesc = "RZ_ThrowAlcoholDesc".Translate(),
                        icon = drink.def.uiIcon,
                        action = () => ThrowAlcohol(p, z, drink),
                    };
                    if (!p.Position.InHorDistOf(z.Position, 8.9f)) cmd.Disable("RZ_ThrowAlcoholFar".Translate());
                    yield return cmd;
                }
            }
        }

        public static void ThrowAlcohol(Pawn p, Pawn z, Thing drink)
        {
            if (drink.stackCount > 1) drink.SplitOff(1).Destroy(); else drink.Destroy();
            if (FxManager.On) FxManager.Add(z.Map, new FxBurst { at = z.DrawPos, col = new Color(0.9f, 0.75f, 0.35f), radius = 1.2f, sparks = 14 });
            z.stances?.stunner?.StunFor(600, p, false, true);
            if (RZ_GreatSpiritDefOf.RZ_AlcoholShock != null && !z.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_AlcoholShock)) z.health.AddHediff(RZ_GreatSpiritDefOf.RZ_AlcoholShock);
            if (Body<Hediff_SlasherBody>(z) is Hediff_SlasherBody b) b.endured = 0;
            Messages.Message("RZ_AlcoholThrown".Translate(p.Named("PAWN")), z, MessageTypeDefOf.NeutralEvent, false);
        }

        public static Projectile Shoot(Pawn from, LocalTargetInfo at, string bolt)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(bolt);
            if (d == null || from.Map == null) return null;
            var pr = (Projectile)GenSpawn.Spawn(d, from.Position, from.Map);
            pr.Launch(from, from.DrawPos, at, at, ProjectileHitFlags.IntendedTarget, false, null, null);
            return pr;
        }
    }

    // ───────── Bodies ─────────

    public class Hediff_StoneBody : HediffWithComps
    {
        public int leaveAt = -1;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (GreatSpiritWorld.Of?.anchor == null) leaveAt = Find.TickManager.TicksGame + Rand.RangeInclusive(6, 10) * GenDate.TicksPerDay;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || !pawn.Spawned) return;
            pawn.jobs?.StopAll();
            if (leaveAt > 0 && Find.TickManager.TicksGame >= leaveAt && GreatSpiritWorld.Of?.anchor == null)
                WitchFactorComponent.Instance?.Defer(() => { if (pawn.Spawned) GreatSpirits.Leave(pawn, "RZ_StoneLeaves"); });
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Map map = pawn.MapHeld;
            if (map == null) return;
            GreatSpirits.Uproot(map);
            Find.LetterStack.ReceiveLetter("RZ_StoneKilledLabel".Translate(), "RZ_StoneKilled".Translate(), LetterDefOf.NegativeEvent, new TargetInfo(pawn.PositionHeld, map));
        }

        public override void ExposeData() { base.ExposeData(); Scribe_Values.Look(ref leaveAt, "leaveAt", -1); }
    }

    public class Hediff_MotherBody : HediffWithComps
    {
        public int leaveAt = -1;
        public HashSet<int> asked = new HashSet<int>();

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            leaveAt = Find.TickManager.TicksGame + Rand.RangeInclusive(3, 5) * GenDate.TicksPerDay;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || !pawn.Spawned) return;
            Map map = pawn.Map;
            if (!pawn.InMentalState) GreatSpirits.Snow(map, 2500);
            if (pawn.IsHashIntervalTick(1250, delta)) GreatSpirits.UnderTheSnow(map);
            if (Find.TickManager.TicksGame >= leaveAt && !pawn.InMentalState)
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    if (!pawn.Spawned) return;
                    if (FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = GreatSpirits.SnowCol, radius = 3f, sparks = 40, smoke = new Color(1f, 1f, 1f, 0.4f) });
                    Messages.Message("RZ_MotherLeaves".Translate(), new TargetInfo(pawn.Position, pawn.Map), MessageTypeDefOf.NeutralEvent, false);
                    pawn.Destroy();
                });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref leaveAt, "leaveAt", -1);
            Scribe_Collections.Look(ref asked, "asked", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) asked ??= new HashSet<int>();
        }
    }

    public class Hediff_HolyKing : HediffWithComps
    {
        private bool sawThisSnow;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(600, delta) || !pawn.Spawned) return;
            bool snow = GreatSpirits.Snowing(pawn.Map);
            if (snow)
            {
                if (!sawThisSnow) Messages.Message("RZ_HolyKingSees".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, false);
                GreatSpirits.UnderTheSnow(pawn.Map);
            }
            sawThisSnow = snow;
        }

        public override void ExposeData() { base.ExposeData(); Scribe_Values.Look(ref sawThisSnow, "sawThisSnow"); }
    }

    public class Hediff_ArbitratorBody : HediffWithComps
    {
        public Pawn quarry;
        private int nextBolt, nextWings;

        public Pawn Target()
        {
            if (quarry != null && !quarry.Dead && quarry.Spawned && quarry.Map == pawn.Map) return quarry;
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            return w?.grudges.Where(g => g != null && !g.Dead && !g.Downed && g.Spawned && g.Map == pawn.Map).OrderBy(g => g.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || !pawn.IsHashIntervalTick(30, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (quarry == null || quarry.Dead)
            {
                // The Witch's spawn is gone: he has no further business here.
                if (pawn.IsHashIntervalTick(600, delta))
                    WitchFactorComponent.Instance?.Defer(() =>
                    {
                        if (!pawn.Spawned) return;
                        if (FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = GreatSpirits.FireCol, radius = 2f, sparks = 20 });
                        pawn.Destroy();
                    });
                return;
            }
            Pawn t = Target();
            if (t == null) return;
            if (now >= nextBolt && t.Position.InHorDistOf(pawn.Position, 24f) && GenSight.LineOfSight(pawn.Position, t.Position, pawn.Map))
            {
                nextBolt = now + Rand.RangeInclusive(240, 420);
                GreatSpirits.Shoot(pawn, t, "RZ_Bolt_ElGoa");
            }
            // Wings hot enough to burn the soul: a wave of heat around him.
            if (now >= nextWings && t.Position.InHorDistOf(pawn.Position, 4f))
            {
                nextWings = now + 900;
                if (FxManager.On) FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = GreatSpirits.FireCol, radius = 3f, count = 2 });
                foreach (IntVec3 c in GenRadial.RadialCellsAround(pawn.Position, 3f, true))
                {
                    if (!c.InBounds(pawn.Map)) continue;
                    foreach (Thing th in c.GetThingList(pawn.Map).ToList())
                        if (th is Pawn v && v != pawn && !GreatSpirits.IsArbitrator(v)) v.TakeDamage(new DamageInfo(DamageDefOf.Flame, 7f, 0.3f, -1f, pawn));
                    if (Rand.Chance(0.2f)) FireUtility.TryStartFireIn(c, pawn.Map, 0.3f, pawn);
                }
            }
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            GreatSpirits.ArbitratorBodyFell(pawn);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref quarry, "quarry");
            Scribe_Values.Look(ref nextBolt, "nextBolt");
            Scribe_Values.Look(ref nextWings, "nextWings");
        }
    }

    /// <summary>He goes straight for the Witch's spawn, and for anyone who has hurt him. Nobody else matters to him.</summary>
    public class JobGiver_Arbitrator : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            var b = pawn.health.hediffSet.GetFirstHediff<Hediff_ArbitratorBody>();
            Pawn t = b?.Target();
            if (t != null && pawn.CanReach(t, PathEndMode.Touch, Danger.Deadly))
            {
                Job j = JobMaker.MakeJob(JobDefOf.AttackMelee, t);
                j.expiryInterval = 300;
                j.checkOverrideOnExpire = true;
                j.killIncappedTarget = t == b.quarry;
                return j;
            }
            IntVec3 near = CellFinder.RandomClosewalkCellNear(t?.Position ?? pawn.Position, pawn.Map, 8);
            Job go = JobMaker.MakeJob(JobDefOf.Goto, near);
            go.expiryInterval = 400;
            return go;
        }
    }

    public class Hediff_SlasherBody : HediffWithComps
    {
        public int endured, nextBolt, nextStorm;
        private bool calmed;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || calmed || !pawn.IsHashIntervalTick(60, delta)) return;
            Map map = pawn.Map;
            int now = Find.TickManager.TicksGame;
            // A great spirit doesn't die of this: brought low, she scatters into the wind, and will be back.
            if (pawn.Downed || pawn.health.summaryHealth.SummaryHealthPercent < 0.3f) { WitchFactorComponent.Instance?.Defer(Scatter); calmed = true; return; }
            foreach (Pawn h in map.mapPawns.AllPawnsSpawned)
                if (RZ_GreatSpiritDefOf.RZ_HeldAloft != null && h.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_HeldAloft))
                {
                    h.stances?.stunner?.StunFor(120, pawn, false, false);
                    if (FxManager.On && Rand.Chance(0.15f)) FxManager.Add(map, new FxWaves { at = h.DrawPos, col = GreatSpirits.WindCol, radius = 0.8f, count = 1 });
                }
            if (pawn.stances?.stunner?.Stunned == true || (RZ_GreatSpiritDefOf.RZ_AlcoholShock != null && pawn.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_AlcoholShock))) return;
            // She smells the thief on whoever has her sphere; someone just sitting there taking it gets her attention first.
            Pawn endurer = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => RZ_GreatSpiritDefOf.RZ_Enduring != null && p.health.hediffSet.HasHediff(RZ_GreatSpiritDefOf.RZ_Enduring));
            Pawn holder = GreatSpirits.SphereHolder(map);
            LocalTargetInfo target = endurer ?? holder ?? (LocalTargetInfo)GreatSpirits.SphereItem(map);
            if (!target.IsValid)
            {
                if (pawn.IsHashIntervalTick(600, delta)) WitchFactorComponent.Instance?.Defer(() => Leave("RZ_ZarestiaNoSphere"));
                return;
            }
            if (target.Thing is Thing item && !(item is Pawn) && pawn.Position.InHorDistOf(item.Position, 1.5f))
            {
                WitchFactorComponent.Instance?.Defer(() => { if (!item.Destroyed) item.Destroy(); Leave("RZ_ZarestiaTookIt"); });
                return;
            }
            if (pawn.CurJob == null || pawn.CurJob.targetA != target)
            {
                Job j = target.Thing is Pawn
                    ? JobMaker.MakeJob(JobDefOf.AttackMelee, target)
                    : JobMaker.MakeJob(JobDefOf.Goto, target.Cell);
                j.expiryInterval = 600;
                j.killIncappedTarget = false;
                pawn.jobs.StartJob(j, JobCondition.InterruptForced);
            }
            if (target.Thing is Pawn tp && tp != endurer && now >= nextBolt && tp.Position.InHorDistOf(pawn.Position, 25f) && GenSight.LineOfSight(pawn.Position, tp.Position, map))
            {
                nextBolt = now + Rand.RangeInclusive(150, 260);
                GreatSpirits.Shoot(pawn, tp, "RZ_Bolt_ElFura");
            }
            // The town comes apart around her.
            if (now >= nextStorm)
            {
                nextStorm = now + 1200;
                if (FxManager.On) FxManager.Add(map, new FxWaves { at = pawn.DrawPos, col = GreatSpirits.WindCol, radius = 6f, count = 3 });
                foreach (Thing b in map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial).Where(x => x.def.useHitPoints && x.Position.InHorDistOf(pawn.Position, 16f)).InRandomOrder().Take(3).ToList())
                    b.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicWind ?? DamageDefOf.Blunt, 30f, 0.5f, -1f, pawn));
            }
        }

        private void Scatter()
        {
            if (!pawn.Spawned) return;
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w != null) w.zarestiaReturnAt = Find.TickManager.TicksGame + 15 * GenDate.TicksPerDay;
            Leave("RZ_ZarestiaScatters");
        }

        private void Leave(string why)
        {
            if (!pawn.Spawned) return;
            Map map = pawn.Map;
            GreatSpirits.ReleaseHostages(map);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = pawn.DrawPos, col = GreatSpirits.WindCol, radius = 5f, count = 4 });
            Find.LetterStack.ReceiveLetter("RZ_ZarestiaGoneLabel".Translate(), why.Translate(), LetterDefOf.NeutralEvent, new TargetInfo(pawn.Position, map));
            pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.Vanished);
            pawn.Destroy();
        }

        /// <summary>She stops. Whoever just sat there and took it gets to talk to her.</summary>
        public void Calm(Pawn endurer)
        {
            if (calmed || !pawn.Spawned) return;
            calmed = true;
            Map map = pawn.Map;
            pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.ChangedFaction);
            pawn.jobs?.StopAll();
            if (Faction.OfAncients != null) pawn.SetFaction(Faction.OfAncients);
            GreatSpirits.ReleaseHostages(map);
            Hediff e = endurer.health.hediffSet.GetFirstHediffOfDef(RZ_GreatSpiritDefOf.RZ_Enduring);
            if (e != null) endurer.health.RemoveHediff(e);
            Thing item = GreatSpirits.SphereItem(map);
            Pawn holder = GreatSpirits.SphereHolder(map);
            Thing carried = holder?.inventory?.innerContainer.FirstOrDefault(t => t.def == RZ_SpiritsDefOf.RZ_LightSphereItem) ?? (holder?.equipment?.Primary?.def == RZ_SpiritsDefOf.RZ_LightSphereItem ? holder.equipment.Primary : null);
            Thing sphere = item ?? carried;
            var give = new DiaOption("RZ_ZarestiaGive".Translate())
            {
                action = () =>
                {
                    if (sphere != null && !sphere.Destroyed) sphere.Destroy();
                    GreatSpiritWorld w = GreatSpiritWorld.Of;
                    if (w != null) { w.zarestiaCalm = true; w.zarestiaReturnAt = -1; }
                    if (RZ_GreatSpiritDefOf.RZ_SlasherFavour != null) endurer.health.AddHediff(RZ_GreatSpiritDefOf.RZ_SlasherFavour);
                    Leave("RZ_ZarestiaThanks");
                },
                resolveTree = true,
            };
            var keep = new DiaOption("RZ_ZarestiaKeep".Translate())
            {
                action = () =>
                {
                    GreatSpiritWorld w = GreatSpiritWorld.Of;
                    if (w != null) w.zarestiaReturnAt = Find.TickManager.TicksGame + 20 * GenDate.TicksPerDay;
                    Leave("RZ_ZarestiaWillReturn");
                },
                resolveTree = true,
            };
            var node = new DiaNode("RZ_ZarestiaTalk".Translate(endurer.Named("PAWN")));
            if (sphere != null) node.options.Add(give); else node.options.Add(new DiaOption("RZ_ZarestiaNoSphereHere".Translate()) { action = () => Leave("RZ_ZarestiaNoSphere"), resolveTree = true });
            node.options.Add(keep);
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_ZarestiaTalkTitle".Translate()));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref endured, "endured");
            Scribe_Values.Look(ref nextBolt, "nextBolt");
            Scribe_Values.Look(ref nextStorm, "nextStorm");
            Scribe_Values.Look(ref calmed, "calmed");
        }
    }

    /// <summary>A Stone anchor's contract: the nothing pours in and the person goes. Every so often, the one who ate the Stone fights for its life.</summary>
    public class Hediff_StoneWithin : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(GenDate.TicksPerDay, delta) || !pawn.Spawned || pawn.Downed || pawn.InMentalState) return;
            if (Rand.Chance(0.12f))
                pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_StoneRampage".Translate(), true, true);
        }
    }

    // ───────── Conditions ─────────

    public class GameCondition_OdglassSnow : GameCondition
    {
        public override WeatherDef ForcedWeather() => DefDatabase<WeatherDef>.GetNamedSilentFail("SnowHard") ?? DefDatabase<WeatherDef>.GetNamedSilentFail("SnowGentle");
        public override float TemperatureOffset() => -6f;
    }

    /// <summary>The Stone's roots torn out of the ground: for a while, nothing grows half as well.</summary>
    public class GameCondition_Uprooted : GameCondition
    {
        public override void GameConditionTick()
        {
            base.GameConditionTick();
            if (Find.TickManager.TicksGame % 2500 != 77) return;
            foreach (Map map in AffectedMaps)
                foreach (Thing t in map.listerThings.ThingsInGroup(ThingRequestGroup.Plant))
                {
                    if (!(t is Plant pl) || pl.LifeStage != PlantLifeStage.Growing || pl.def.plant == null || pl.def.plant.growDays <= 0f) continue;
                    pl.Growth = Mathf.Max(0.01f, pl.Growth - pl.GrowthRate * 2500f / (60000f * pl.def.plant.growDays) * 0.5f);
                }
        }
    }

    // ───────── Incidents ─────────

    public class IncidentWorker_GreatSpirit : IncidentWorker
    {
        private string Which => def.defName;

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (!RZMod.Settings.greatSpirits || !(parms.target is Map map)) return false;
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            switch (Which)
            {
                case "RZ_StoneArrives": return GreatSpirits.Find(map, GreatSpirits.IsStone) == null && w?.anchor == null;
                case "RZ_MotherVisits": return GreatSpirits.Find(map, GreatSpirits.IsMother) == null;
                case "RZ_ArbitratorEyes": return w != null && !w.melakueraGone && w.eyesUntil < 0 && GreatSpirits.Find(map, GreatSpirits.IsArbitrator) == null && GreatSpirits.ArbitratorQuarry(map) != null;
                case "RZ_ShinigamiDisaster": return w != null && !w.zarestiaCalm && w.zarestiaReturnAt < 0 && (GreatSpirits.SphereItem(map) != null || GreatSpirits.SphereHolder(map) != null);
            }
            return false;
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            switch (Which)
            {
                case "RZ_StoneArrives":
                {
                    if (!CellFinderLoose.TryGetRandomCellWith(c => c.Standable(map) && !c.Roofed(map) && c.GetRoom(map)?.PsychologicallyOutdoors != false && !map.areaManager.Home[c], map, 500, out IntVec3 at)) return false;
                    Pawn s = GreatSpirits.Spawn(RZ_GreatSpiritDefOf.RZ_Muspel, map, at);
                    GreatSpirits.Dust(map, s.DrawPos);
                    GreatSpirits.Quake(map, 0.4f);
                    SendStandardLetter("RZ_StoneArrivesLabel".Translate(), "RZ_StoneArrives".Translate(), LetterDefOf.PositiveEvent, parms, s);
                    return true;
                }
                case "RZ_MotherVisits":
                {
                    if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0.2f)) return false;
                    Pawn m = GreatSpirits.Spawn(RZ_GreatSpiritDefOf.RZ_Odglass, map, edge);
                    GreatSpirits.Snow(map, 2500);
                    SendStandardLetter("RZ_MotherVisitsLabel".Translate(), "RZ_MotherVisits".Translate(), LetterDefOf.PositiveEvent, parms, m);
                    return true;
                }
                case "RZ_ArbitratorEyes":
                {
                    Pawn q = GreatSpirits.ArbitratorQuarry(map);
                    if (q == null || w == null) return false;
                    w.arbitratorTarget = q;
                    w.eyesUntil = Find.TickManager.TicksGame + Rand.RangeInclusive(GenDate.TicksPerDay, 2 * GenDate.TicksPerDay);
                    SendStandardLetter("RZ_ArbitratorEyesLabel".Translate(), "RZ_ArbitratorEyes".Translate(q.Named("PAWN")), LetterDefOf.ThreatSmall, parms, q);
                    return true;
                }
                case "RZ_ShinigamiDisaster":
                    return GreatSpirits.Zarestia(map);
            }
            return false;
        }
    }
}
