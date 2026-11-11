using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // The three Great Witchbeasts. Each arrives as a rare, very large threat and behaves like it did in the story:
    // the White Whale hides in its mist and erases people; the Great Rabbit is one hunger split into a horde;
    // the Black Serpent curses everything it touches.

    [DefOf]
    public static class RZ_BeastDefOf
    {
        public static PawnKindDef RZ_WhiteWhale;
        public static PawnKindDef RZ_WhiteWhaleClone;
        public static PawnKindDef RZ_GreatRabbit;
        public static PawnKindDef RZ_BlackSerpent;
        public static HediffDef RZ_WhaleMist;
        public static HediffDef RZ_HighInSky;
        public static HediffDef RZ_MistClone;
        public static HediffDef RZ_HundredPlagues;
        public static HediffDef RZ_EldersBlight;
        public static HediffDef RZ_InShadow;
        public static DamageDef RZ_Annihilation;
        public static ThingDef RZ_Filth_CursedGround;
        static RZ_BeastDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_BeastDefOf));
    }

    /// <summary>Marks a race as a witchbeast: immune to the whale's mist and the serpent's plague.</summary>
    public class WitchbeastExtension : DefModExtension { }

    public static class Witchbeasts
    {
        private static readonly Dictionary<int, (int tick, int count)> rabbitCount = new Dictionary<int, (int, int)>();

        public static bool IsBeast(Pawn p) => p?.def?.HasModExtension<WitchbeastExtension>() == true;

        /// <summary>Fair game for mist, plague and blight: flesh, alive, and not a witchbeast.</summary>
        public static bool Victim(Pawn p) => p != null && !p.Dead && p.RaceProps.IsFlesh && !IsBeast(p) && !ShaulaUtility.IsShaula(p);

        public static int RabbitsOn(Map map)
        {
            int now = Find.TickManager.TicksGame;
            if (rabbitCount.TryGetValue(map.uniqueID, out var c) && now - c.tick < 60) return c.count;
            int n = map.mapPawns.AllPawnsSpawned.Count(p => p.kindDef == RZ_BeastDefOf.RZ_GreatRabbit && !p.Dead);
            rabbitCount[map.uniqueID] = (now, n);
            return n;
        }

        public static void ResetCounts() => rabbitCount.Clear();

        public static void Bump(Map map) { if (map != null && rabbitCount.TryGetValue(map.uniqueID, out var c)) rabbitCount[map.uniqueID] = (c.tick, c.count + 1); }

        /// <summary>The Black Serpent's hundred plagues. Only dragon's blood (Lust's symbiosis) keeps someone safe.</summary>
        public static void Plague(Pawn p, float severity)
        {
            if (!Victim(p) || severity <= 0f) return;
            if (RZ_LustDefOf.RZ_DragonBlooded != null && p.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonBlooded)) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_BeastDefOf.RZ_HundredPlagues);
            if (h == null) { h = HediffMaker.MakeHediff(RZ_BeastDefOf.RZ_HundredPlagues, p); h.Severity = severity; p.health.AddHediff(h); }
            else h.Severity += severity;
        }

        /// <summary>Struck by the Mist of Annihilation and killed: not just the body but the name goes too.</summary>
        public static void Erase(Pawn victim)
        {
            string name = victim.LabelShortCap;
            victim.relations?.ClearAllRelations();
            Corpse c = victim.Corpse;
            if (c != null && !c.Destroyed) c.Destroy(DestroyMode.Vanish);
            Messages.Message("RZ_Annihilated".Translate(name), MessageTypeDefOf.NegativeEvent);
        }

        public static void Mist(Vector3 at, Map map, int n, float spread, float size)
        {
            if (map == null) return;
            for (int i = 0; i < n; i++)
                FleckMaker.ThrowDustPuffThick(at + new Vector3(Rand.Range(-spread, spread), 0f, Rand.Range(-spread, spread)), map, size * Rand.Range(0.7f, 1.3f), new Color(0.9f, 0.92f, 0.96f));
        }

        public static Pawn NearestTarget(Pawn beast, float range, bool hostileOnly = true) =>
            GenRadial.RadialDistinctThingsAround(beast.Position, beast.Map, range, true).OfType<Pawn>()
                .Where(p => Victim(p) && p != beast && !p.Downed && (!hostileOnly || p.HostileTo(beast) || (beast.Faction == null && p.Faction == Faction.OfPlayerSilentFail)))
                .OrderBy(p => p.Position.DistanceToSquared(beast.Position)).FirstOrDefault();

        public static float Health(Pawn p) => p.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
    }

    // ───────────────────────── Damage hooks (called from the shared PreApplyDamage patch) ─────────────────────────

    public static class WitchbeastDamage
    {
        public static void OnDamage(Pawn victim, ref DamageInfo dinfo)
        {
            Pawn attacker = dinfo.Instigator as Pawn;
            bool melee = dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive;
            // The serpent's body: blunt force barely registers, and touching it is catching its plague.
            // The White Whale's hairs scatter magic.
            if ((victim.kindDef == RZ_BeastDefOf.RZ_WhiteWhale || victim.kindDef == RZ_BeastDefOf.RZ_WhiteWhaleClone) && dinfo.Def?.HasModExtension<MagicDamage>() == true)
                dinfo.SetAmount(dinfo.Amount * 0.5f);
            if (victim.kindDef == RZ_BeastDefOf.RZ_BlackSerpent)
            {
                if (dinfo.Def?.armorCategory?.defName == "Blunt") dinfo.SetAmount(dinfo.Amount * 0.1f);
                if (melee && attacker != null && attacker != victim) Witchbeasts.Plague(attacker, 0.06f);
            }
            if (attacker?.kindDef == RZ_BeastDefOf.RZ_BlackSerpent && melee) Witchbeasts.Plague(victim, 0.12f);
        }
    }

    // ───────────────────────── The White Whale ─────────────────────────

    public class CompProperties_WhiteWhale : CompProperties
    {
        public float mistRadius = 14f;
        public int annihilationInterval = 900;
        public float annihilationRange = 24f;
        public FloatRange annihilationDamage = new FloatRange(22f, 34f);
        public CompProperties_WhiteWhale() => compClass = typeof(CompWhiteWhale);
    }

    /// <summary>
    /// Mist that poisons minds, bursts of annihilating mist, and when badly hurt, two mist clones while the real
    /// whale climbs out of reach (taking very little damage until the clones are gone).
    /// </summary>
    public class CompWhiteWhale : ThingComp
    {
        public CompProperties_WhiteWhale Props => (CompProperties_WhiteWhale)props;
        private Pawn Whale => parent as Pawn;

        public bool isClone;
        public Pawn original;
        private bool clonesMade, fogged;
        private List<Pawn> clones = new List<Pawn>();
        private int nextBurst;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            Pawn w = Whale;
            if (w == null || !w.Spawned || w.Dead) return;
            Map map = w.Map;
            int now = Find.TickManager.TicksGame;

            if (!isClone && !fogged)
            {
                fogged = true;
                if (map.weatherManager.curWeather != WeatherDefOf.Fog) map.weatherManager.TransitionTo(WeatherDefOf.Fog);
            }
            if (w.IsHashIntervalTick(60, delta)) Witchbeasts.Mist(w.DrawPos, map, isClone ? 1 : 3, 3f, 3f);
            if (!isClone && w.IsHashIntervalTick(250, delta)) MistOfDiffusion(w);

            if (now >= nextBurst && w.IsHashIntervalTick(30, delta))
            {
                Pawn target = Witchbeasts.NearestTarget(w, Props.annihilationRange);
                if (target != null)
                {
                    nextBurst = now + (isClone ? Props.annihilationInterval * 2 : Props.annihilationInterval);
                    Annihilate(w, target.Position, isClone ? 0.5f : 1f);
                }
            }

            if (!isClone && w.IsHashIntervalTick(120, delta))
            {
                clones.RemoveAll(c => c == null || c.Dead || c.Destroyed);
                if (!clonesMade && Witchbeasts.Health(w) < 0.5f) MakeClones(w);
                Hediff sky = w.health.hediffSet.GetFirstHediffOfDef(RZ_BeastDefOf.RZ_HighInSky);
                if (sky != null && clones.Count == 0) w.health.RemoveHediff(sky);
            }
            if (isClone && (original == null || original.Dead || original.Destroyed) && w.IsHashIntervalTick(60, delta))
                Dissipate(w);
        }

        private void MistOfDiffusion(Pawn w)
        {
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(w.Position, w.Map, Props.mistRadius, true).OfType<Pawn>().ToList())
            {
                if (!Witchbeasts.Victim(p) || (w.Faction != null && p.Faction == w.Faction)) continue;
                float sens = p.GetStatValue(StatDefOf.PsychicSensitivity);
                if (sens <= 0.01f) continue;
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_BeastDefOf.RZ_WhaleMist) ?? p.health.AddHediff(RZ_BeastDefOf.RZ_WhaleMist);
                Need_Mana mana = p.needs?.TryGetNeed<Need_Mana>();
                if (mana != null) mana.CurLevel -= 0.05f * sens;   // its mist is modified mana: it fouls a Gate
                h.Severity = Mathf.Min(1f, h.Severity + 0.06f * sens);
                // Some can't bear the screeching and tear at their own faces.
                if (h.Severity > 0.6f && Rand.Chance(0.02f * sens) && !p.Downed)
                {
                    BodyPartRecord head = p.health.hediffSet.GetNotMissingParts().FirstOrDefault(b => b.def == BodyPartDefOf.Head);
                    p.TakeDamage(new DamageInfo(DamageDefOf.Scratch, Rand.Range(3f, 6f), 0f, -1f, p, head));
                    if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_TearsFace".Translate(), new Color(0.85f, 0.5f, 0.5f), 2f);
                }
            }
        }

        /// <summary>Mist of Annihilation: a burst that tears the ground and erases whoever it kills.</summary>
        public void Annihilate(Pawn w, IntVec3 cell, float power)
        {
            Map map = w.Map;
            Witchbeasts.Mist(cell.ToVector3Shifted(), map, 10, 1.2f, 2.2f);
            var killed = new List<Pawn>();
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(cell, map, 1.9f, true).ToList())
            {
                if (t is Pawn p && Witchbeasts.Victim(p) && (w.Faction == null || p.Faction != w.Faction))
                {
                    p.TakeDamage(new DamageInfo(RZ_BeastDefOf.RZ_Annihilation, Props.annihilationDamage.RandomInRange * power, 1f, -1f, w));
                    if (p.Dead) killed.Add(p);
                }
                else if (t is Plant plant) plant.Destroy(DestroyMode.Vanish);
            }
            foreach (Pawn p in killed) Witchbeasts.Erase(p);
        }

        private void MakeClones(Pawn w)
        {
            clonesMade = true;
            for (int i = 0; i < 2; i++)
            {
                Pawn c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_BeastDefOf.RZ_WhiteWhaleClone, w.Faction));
                IntVec3 at = CellFinder.RandomClosewalkCellNear(w.Position, w.Map, 6);
                GenSpawn.Spawn(c, at, w.Map);
                CompWhiteWhale cc = c.GetComp<CompWhiteWhale>();
                if (cc != null) { cc.isClone = true; cc.original = w; cc.clonesMade = true; cc.fogged = true; }
                c.health.AddHediff(RZ_BeastDefOf.RZ_MistClone);
                if (w.MentalStateDef != null) c.mindState.mentalStateHandler.TryStartMentalState(w.MentalStateDef, null, true);
                clones.Add(c);
                Witchbeasts.Mist(c.DrawPos, w.Map, 12, 2f, 3f);
            }
            w.health.AddHediff(RZ_BeastDefOf.RZ_HighInSky);
            Find.LetterStack.ReceiveLetter("RZ_AttackHueLabel".Translate(), "RZ_AttackHue".Translate(), LetterDefOf.ThreatBig, new LookTargets(clones));
        }

        private static void Dissipate(Pawn c)
        {
            Witchbeasts.Mist(c.DrawPos, c.Map, 12, 2f, 3f);
            c.Destroy(DestroyMode.Vanish);
        }

        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            base.Notify_Killed(prevMap, dinfo);
            Pawn w = Whale;
            if (isClone)
            {
                // Mist leaves no body.
                WitchFactorComponent.Instance?.Defer(() => { Corpse c = w?.Corpse; if (c != null && !c.Destroyed) c.Destroy(DestroyMode.Vanish); });
                return;
            }
            foreach (Pawn c in clones.ToList()) if (c != null && !c.Destroyed && c.Spawned) Dissipate(c);
            clones.Clear();
            Find.LetterStack.ReceiveLetter("RZ_WhaleSlainLabel".Translate(), "RZ_WhaleSlain".Translate(), LetterDefOf.PositiveEvent, new TargetInfo(w.PositionHeld, prevMap));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref isClone, "isClone");
            Scribe_References.Look(ref original, "original");
            Scribe_Values.Look(ref clonesMade, "clonesMade");
            Scribe_Values.Look(ref fogged, "fogged");
            Scribe_Values.Look(ref nextBurst, "nextBurst");
            Scribe_Collections.Look(ref clones, "clones", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) clones ??= new List<Pawn>();
        }
    }

    // ───────────────────────── The Great Rabbit ─────────────────────────

    public class CompProperties_GreatRabbit : CompProperties
    {
        public IntRange splitTicks = new IntRange(900, 1500);
        public CompProperties_GreatRabbit() => compClass = typeof(CompGreatRabbit);
    }

    /// <summary>
    /// One hunger split into a horde. Each rabbit splits again and again up to a limit; they strip corpses to nothing
    /// and multiply on what they eat; with nothing to eat they eat each other. A Gluttony bearer can sometimes calm them.
    /// </summary>
    public class CompGreatRabbit : ThingComp
    {
        public CompProperties_GreatRabbit Props => (CompProperties_GreatRabbit)props;
        private int nextSplit = -1;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn r) || !r.Spawned || r.Dead || r.Downed) return;
            Map map = r.Map;
            int now = Find.TickManager.TicksGame;
            int cap = RZMod.Settings.rabbitCap;
            if (nextSplit < 0) nextSplit = now + Props.splitTicks.RandomInRange;
            if (now >= nextSplit)
            {
                nextSplit = now + Props.splitTicks.RandomInRange;
                if (Witchbeasts.RabbitsOn(map) < cap) Split(r);
            }
            if (!r.IsHashIntervalTick(120, delta)) return;

            // Hunger: anything dead nearby is stripped to nothing, and feeds more of them.
            Corpse food = GenRadial.RadialDistinctThingsAround(r.Position, map, 1.5f, true).OfType<Corpse>().FirstOrDefault();
            if (food != null)
            {
                food.HitPoints -= 30;
                FilthMaker.TryMakeFilth(food.Position, map, ThingDefOf.Filth_Blood);
                if (food.HitPoints <= 0)
                {
                    food.Destroy(DestroyMode.Vanish);
                    if (Witchbeasts.RabbitsOn(map) < cap * 3 / 2) Split(r);
                }
            }
            // Too many and too little: they eat each other.
            else if (Witchbeasts.RabbitsOn(map) > cap && Rand.Chance(0.03f))
            {
                Pawn other = GenRadial.RadialDistinctThingsAround(r.Position, map, 1.5f, true).OfType<Pawn>()
                    .FirstOrDefault(p => p != r && p.kindDef == RZ_BeastDefOf.RZ_GreatRabbit && !p.Dead);
                other?.Kill(new DamageInfo(DamageDefOf.Bite, 50f, 1f, -1f, r));
            }
            // The Witch Factor of Gluttony holds some sway over Daphne's hunger.
            if (r.InMentalState && Rand.Chance(0.08f))
            {
                Pawn glutton = GenRadial.RadialDistinctThingsAround(r.Position, map, 5f, true).OfType<Pawn>()
                    .FirstOrDefault(p => !p.Dead && WitchFactorUtility.FactorsOf(p).Any(f => f.Sin?.defName == "RZ_Gluttony"));
                if (glutton != null) r.MentalState.RecoverFromState();
            }
        }

        private static void Split(Pawn r)
        {
            Pawn c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_BeastDefOf.RZ_GreatRabbit, r.Faction));
            GenSpawn.Spawn(c, CellFinder.RandomClosewalkCellNear(r.Position, r.Map, 2), r.Map);
            if (r.MentalStateDef != null) c.mindState.mentalStateHandler.TryStartMentalState(r.MentalStateDef, null, true);
            Witchbeasts.Bump(r.Map);
        }

        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            base.Notify_Killed(prevMap, dinfo);
            if (prevMap == null) return;
            // One consciousness: it only dies when the last of it does.
            Map m = prevMap;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (m.mapPawns.AllPawnsSpawned.Any(p => p.kindDef == RZ_BeastDefOf.RZ_GreatRabbit && !p.Dead)) return;
                if (!RabbitLetterSent.Contains(m.uniqueID))
                {
                    RabbitLetterSent.Add(m.uniqueID);
                    Find.LetterStack.ReceiveLetter("RZ_RabbitGoneLabel".Translate(), "RZ_RabbitGone".Translate(), LetterDefOf.PositiveEvent);
                }
            });
        }

        public static readonly HashSet<int> RabbitLetterSent = new HashSet<int>();

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextSplit, "nextSplit", -1);
        }
    }

    // ───────────────────────── The Black Serpent ─────────────────────────

    public class CompProperties_BlackSerpent : CompProperties
    {
        public int blightInterval = 1500;
        public int rainInterval = 1800;
        public float range = 15f;
        public CompProperties_BlackSerpent() => compClass = typeof(CompBlackSerpent);
    }

    /// <summary>
    /// Curses every cell it crosses, rains plague-pus over an area, strikes people into Elder's Blight, and slips
    /// into the shadows when hurt. Pandora's Authority (Vainglory) can direct it a little: it falters near a bearer.
    /// </summary>
    public class CompBlackSerpent : ThingComp
    {
        public CompProperties_BlackSerpent Props => (CompProperties_BlackSerpent)props;
        private int nextBlight, nextRain, nextHide;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn s) || !s.Spawned || s.Dead) return;
            Map map = s.Map;
            int now = Find.TickManager.TicksGame;
            bool hidden = s.health.hediffSet.HasHediff(RZ_BeastDefOf.RZ_InShadow);
            // Hiding in the shadows, the land is spared.
            if (!hidden && s.IsHashIntervalTick(60, delta))
            {
                CursedGround.Of(map)?.Curse(s.Position);
                if (Rand.Chance(0.5f)) CursedGround.Of(map)?.Curse(s.Position + GenAdj.AdjacentCells.RandomElement());
            }
            if (!s.IsHashIntervalTick(30, delta) || s.Downed) return;
            if (now >= nextBlight)
            {
                Pawn t = Witchbeasts.NearestTarget(s, Props.range);
                if (t != null)
                {
                    nextBlight = now + Props.blightInterval;
                    t.health.AddHediff(RZ_BeastDefOf.RZ_EldersBlight);
                    FleckMaker.ThrowDustPuffThick(t.DrawPos, map, 2f, new Color(0.1f, 0.05f, 0.08f));
                    Messages.Message("RZ_EldersBlightHit".Translate(t.Named("PAWN")), t, MessageTypeDefOf.NegativeHealthEvent);
                }
            }
            if (now >= nextRain)
            {
                Pawn t = Witchbeasts.NearestTarget(s, Props.range);
                if (t != null)
                {
                    nextRain = now + Props.rainInterval;
                    foreach (IntVec3 c in GenRadial.RadialCellsAround(t.Position, 3.9f, true))
                    {
                        if (!c.InBounds(map)) continue;
                        if (Rand.Chance(0.6f)) CursedGround.Of(map)?.Curse(c);
                        foreach (Pawn p in c.GetThingList(map).OfType<Pawn>().ToList()) Witchbeasts.Plague(p, 0.08f);
                    }
                }
            }
            // Pandora could direct it: near a Vainglory bearer it falters.
            if (s.IsHashIntervalTick(250, delta) && Rand.Chance(0.25f)
                && GenRadial.RadialDistinctThingsAround(s.Position, map, 12f, true).OfType<Pawn>().Any(p => !p.Dead && VaingloryUtility.Gene(p) != null))
                s.stances?.stunner?.StunFor(120, null, false, true, false);
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);
            if (!(parent is Pawn s) || s.Dead || !s.Spawned) return;
            int now = Find.TickManager.TicksGame;
            if (now < nextHide || Witchbeasts.Health(s) > 0.9f) return;
            if (DivineProtections.WindReaderNear(s.Map, s.Position, 15f)) return;   // nothing hides from Wind Reading
            nextHide = now + 3000;
            s.health.AddHediff(RZ_BeastDefOf.RZ_InShadow);
            FleckMaker.ThrowDustPuffThick(s.DrawPos, s.Map, 4f, new Color(0.03f, 0.02f, 0.04f));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextBlight, "nextBlight");
            Scribe_Values.Look(ref nextRain, "nextRain");
            Scribe_Values.Look(ref nextHide, "nextHide");
        }
    }

    /// <summary>Ground the Black Serpent has touched: plants die on it and anyone standing on it catches its plague.</summary>
    public class CursedGround : MapComponent
    {
        private Dictionary<IntVec3, int> until = new Dictionary<IntVec3, int>();
        private List<IntVec3> tmpKeys;
        private List<int> tmpVals;

        public CursedGround(Map map) : base(map) { }

        public static CursedGround Of(Map map) => map?.GetComponent<CursedGround>();

        public void Curse(IntVec3 c)
        {
            if (!c.InBounds(map)) return;
            until[c] = Find.TickManager.TicksGame + 6 * GenDate.TicksPerDay;
            FilthMaker.TryMakeFilth(c, map, RZ_BeastDefOf.RZ_Filth_CursedGround);
        }

        private readonly List<IntVec3> scan = new List<IntVec3>();

        public override void MapComponentTick()
        {
            if (until.Count == 0 || Find.TickManager.TicksGame % 250 != 0) return;
            int now = Find.TickManager.TicksGame;
            scan.Clear();
            scan.AddRange(until.Keys);
            for (int i = 0; i < scan.Count; i++)
            {
                IntVec3 c = scan[i];
                if (until[c] < now) { until.Remove(c); continue; }
                List<Thing> things = c.GetThingList(map);
                for (int k = things.Count - 1; k >= 0; k--)
                {
                    if (k >= things.Count) continue;
                    Thing t = things[k];
                    if (t is Plant p && !p.Destroyed) p.Kill(null, null);
                    else if (t is Pawn pawn) Witchbeasts.Plague(pawn, 0.01f);
                }
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref until, "until", LookMode.Value, LookMode.Value, ref tmpKeys, ref tmpVals);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) until ??= new Dictionary<IntVec3, int>();
        }
    }

    // ───────────────────────── Arrival ─────────────────────────

    public class WitchbeastIncident : DefModExtension
    {
        public PawnKindDef kind;
        public int count = 1;
        public IntRange countRange = IntRange.Zero;   // overrides count when set (packs)
        public PawnKindDef leader;                    // one extra pawn of this kind (a pack's leader)
        public bool nearSensitive;   // the Great Rabbit smells mana: it arrives on the side of the most sensitive colonist
    }

    public class IncidentWorker_GreatWitchbeast : IncidentWorker
    {
        private WitchbeastIncident Ext => def.GetModExtension<WitchbeastIncident>();

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (Ext?.kind == null || !(parms.target is Map map)) return false;
            bool pack = Ext.leader != null;
            if (!(pack ? RZMod.Settings.wildWitchbeasts : RZMod.Settings.witchbeasts)) return false;
            // A Great Witchbeast never comes twice at once.
            if (!pack && map.mapPawns.AllPawnsSpawned.Any(p => p.kindDef == Ext.kind && !p.Dead)) return false;
            return RCellFinder.TryFindRandomPawnEntryCell(out _, map, CellFinder.EdgeRoadChance_Animal, false, null);
        }

        /// <summary>The Witch's scent draws witchbeasts: every Return by Death holder's miasma makes them likelier.</summary>
        public override float ChanceFactorNow(IIncidentTarget target)
        {
            float f = base.ChanceFactorNow(target);
            if (target is Map map)
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    f += 2f * (p.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_Miasma)?.Severity ?? 0f);
                    // Every Authority bearer carries a trace of the Witch's scent.
                    if (WitchFactorUtility.FactorsOf(p).Any()) f += 0.3f;
                }
            // Burning horns tell the beasts something stronger already holds this ground.
            if (target is Map m && BeastWard.On(m)) f *= 0.5f;
            return f * RZMod.Settings.witchbeastFrequency;
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            WitchbeastIncident e = Ext;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Animal, false, null)) return false;
            if (e.nearSensitive)
            {
                Pawn lure = map.mapPawns.FreeColonistsSpawned.OrderByDescending(ManaUtility.ManaPresence).FirstOrDefault();
                if (lure != null)
                    for (int i = 0; i < 20; i++)
                        if (RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 c, map, 0f, false, null) && c.DistanceToSquared(lure.Position) < entry.DistanceToSquared(lure.Position))
                            entry = c;
            }
            var spawned = new List<Pawn>();
            int count = e.countRange.max > 0 ? e.countRange.RandomInRange : e.count;
            if (count > 1) count = Mathf.Max(1, Mathf.RoundToInt(count * RZMod.Settings.difficulty));
            for (int i = 0; i < count + (e.leader != null ? 1 : 0); i++)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(i == count ? e.leader : e.kind, null));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 6), map);
                p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                spawned.Add(p);
            }
            CompGreatRabbit.RabbitLetterSent.Remove(map.uniqueID);
            RZSfx.Play("Miasma", map, entry.ToVector3Shifted());
            RZSfx.Play("Roar", map, entry.ToVector3Shifted(), 0.5f, 0.8f);
            SendStandardLetter(parms, new LookTargets(spawned));
            return true;
        }
    }
}
