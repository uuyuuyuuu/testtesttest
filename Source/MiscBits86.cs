using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Odds and ends from the history of the story:
    //  - A Dragon Insignia: its jewel glows only in the hand of someone fit to be a Dragon Maiden. A light-fingered girl
    //    from the slums may come for it (and in her hand it might glow too).
    //  - The covenant: when a Blight Dragon comes, someone the Insignia has chosen can call on the Divine Dragon, the way
    //    the Kingdom did at Picoutatte. Volcanica descends, burns the Blight Dragon out of the sky, and heals what it did.
    //  - Valgren, the black three-headed Blight Dragon that Stride Vollachia called up from the dark.
    //  - Flugel's Tree: bring a great tree down on something too big to fight, the way the White Whale was pinned.
    //  - Otto's fire stones, buried like mines.

    [DefOf]
    public static class RZ_BitsDefOf
    {
        public static ThingDef RZ_DragonInsignia;
        public static ThingDef RZ_Valgren;
        public static HediffDef RZ_DragonMaiden;
        public static JobDef RZ_ToppleTree;
        static RZ_BitsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_BitsDefOf));
    }

    public static class Insignia
    {
        private static readonly HashSet<int> announced = new HashSet<int>();

        /// <summary>Who the jewel answers to: a silver-haired half-elf, a girl from the slums with royal blood, the
        /// candidates' kind of people, and now and then someone nobody expected.</summary>
        public static bool Worthy(Pawn p)
        {
            if (p?.story == null || !p.RaceProps.Humanlike) return false;
            if (Bloodlines.Royal(p) || RoyalSelectionWorld.I?.candidate == p) return true;   // the jewel knows the royal line, and a recognised candidate
            if (HalfElf.Is(p) && HalfElf.SilverHaired(p)) return true;
            foreach (TraitDef t in new[] { RZ_PersonaDefOf.RZ_P_SlumSurvivor, RZ_PersonaDefOf.RZ_P_Upright, RZ_PersonaDefOf.RZ_P_MerchantsGreed, RZ_PersonaDefOf.RZ_P_SunProud })
                if (Personalities.Has(p, t)) return true;
            return Rand.ValueSeeded(p.thingIDNumber ^ 0x1D5A7) < 0.08f;
        }

        public static bool Carries(Pawn p) => RZ_BitsDefOf.RZ_DragonInsignia != null && p.inventory?.innerContainer.Any(t => t.def == RZ_BitsDefOf.RZ_DragonInsignia) == true;
        public static bool Chosen(Pawn p) => RZ_BitsDefOf.RZ_DragonMaiden != null && p?.health?.hediffSet?.HasHediff(RZ_BitsDefOf.RZ_DragonMaiden) == true;

        /// <summary>Every ten seconds, for each colonist.</summary>
        public static void Sync(Pawn p)
        {
            if (RZ_BitsDefOf.RZ_DragonMaiden == null) return;
            // The colony's Royal Selection candidate stays a candidate while the insignia exists, wherever it is.
            RoyalSelectionWorld rs = RoyalSelectionWorld.I;
            bool carry = Carries(p), worthy = carry && Worthy(p) || rs != null && rs.Active && rs.candidate == p;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_BitsDefOf.RZ_DragonMaiden);
            if (worthy && h == null)
            {
                p.health.AddHediff(RZ_BitsDefOf.RZ_DragonMaiden);
                if (announced.Add(p.thingIDNumber))
                    Verse.Find.LetterStack.ReceiveLetter("RZ_InsigniaGlowsLabel".Translate(), "RZ_InsigniaGlows".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
            }
            else if (!worthy && h != null) p.health.RemoveHediff(h);
            if (worthy && p.Spawned && FxManager.On && Rand.Chance(0.3f))
                FxManager.Add(p.Map, new FxBurst { at = p.DrawPos + new Vector3(0.2f, 0f, 0.1f), col = new Color(1f, 0.9f, 0.55f), radius = 0.35f, sparks = 5 });
        }

        public static Thing Find(Map map, out Pawn holder)
        {
            holder = map.mapPawns.AllPawnsSpawned.FirstOrDefault(Carries);
            if (holder != null) return holder.inventory.innerContainer.First(t => t.def == RZ_BitsDefOf.RZ_DragonInsignia);
            return RZ_BitsDefOf.RZ_DragonInsignia == null ? null : map.listerThings.ThingsOfDef(RZ_BitsDefOf.RZ_DragonInsignia).FirstOrDefault(t => t.Spawned);
        }

        // ───────── The covenant ─────────

        public static bool Blight(Pawn p) => Dragons.Ext(p?.def)?.blight == true;

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!Chosen(p) || !p.Spawned || p.Downed) yield break;
            Pawn blight = p.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(x => Blight(x) && !x.Dead && x.HostileTo(Faction.OfPlayer));
            if (blight == null) yield break;
            ThingDef volc = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Volcanica");
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_CallCovenant".Translate(),
                defaultDesc = "RZ_CallCovenantDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/ReZero/Items/DragonInsignia"),
                action = () => CallCovenant(p, blight),
            };
            if (volc == null || Dragons.Slain(volc)) cmd.Disable("RZ_CovenantBroken".Translate());
            else if (covenantCalled.Contains(blight.thingIDNumber)) cmd.Disable("RZ_CovenantCalled".Translate());
            yield return cmd;
        }

        private static readonly HashSet<int> covenantCalled = new HashSet<int>();

        /// <summary>
        /// The covenant answered: the Divine Dragon comes down, burns the Blight Dragon out of existence, and the dragonfire
        /// and the wounds it left are healed, as at Picoutatte.
        /// </summary>
        public static void CallCovenant(Pawn caller, Pawn blight)
        {
            Map map = caller.Map;
            ThingDef volc = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Volcanica");
            Pawn v = Dragons.Husk(volc, true);
            if (v == null) return;
            covenantCalled.Add(blight.thingIDNumber);
            if (!v.Spawned)
            {
                IntVec3 at = CellFinder.RandomClosewalkCellNear(blight.Position + IntVec3.FromVector3(FxMath.Dir(Rand.Range(0f, 360f)) * 14f), map, 6);
                Dragons.Arrive(v, map, at);
            }
            if (v.TryGetComp<CompDragon>() is CompDragon cd) cd.leaveAt = Verse.Find.TickManager.TicksGame + GenDate.TicksPerDay;
            Color col = Dragons.Ext(volc)?.breath ?? Color.white;
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                WitchFactorComponent.Instance?.After(40 + 50 * i, () =>
                {
                    if (!v.Spawned || blight.Dead || !blight.Spawned) return;
                    DragonArts.Breath(v, blight.Position, col, 90f, 1.6f, 40f);
                    if (k == 2 && !blight.Dead) blight.Kill(new DamageInfo(RZ_DragonDefOf.RZ_DragonBreath, 9999f, 9f, -1f, v));
                });
            }
            WitchFactorComponent.Instance?.After(220, () => Heal(map));
            Verse.Find.LetterStack.ReceiveLetter("RZ_CovenantLabel".Translate(), "RZ_Covenant".Translate(caller.Named("PAWN"), blight.LabelShort.Named("BLIGHT")), LetterDefOf.PositiveEvent, new LookTargets(v, blight));
        }

        /// <summary>The Divine Dragon's mana runs over everything the Blight Dragon touched: fires out, wounds closing.</summary>
        private static void Heal(Map map)
        {
            if (map == null) return;
            foreach (Thing f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList()) f.Destroy();
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(x => x.Faction == Faction.OfPlayer || (x.Faction != null && !x.HostileTo(Faction.OfPlayer))).ToList())
            {
                float budget = 60f;
                foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(x => !x.IsPermanent()).ToList())
                {
                    if (budget <= 0f) break;
                    float d = Mathf.Min(inj.Severity, budget);
                    inj.Heal(d);
                    budget -= d;
                }
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = p.DrawPos, col = new Color(0.75f, 0.9f, 1f), radius = 0.6f, sparks = 8 });
            }
            Messages.Message("RZ_CovenantHeals".Translate(), MessageTypeDefOf.PositiveEvent, false);
        }
    }

    /// <summary>A Blight Dragon comes: hostile from the first moment, and it doesn't leave.</summary>
    public class IncidentWorker_BlightDragon : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (!RZMod.Settings.dragons || !(parms.target is Map map) || RZ_BitsDefOf.RZ_Valgren == null || Dragons.Slain(RZ_BitsDefOf.RZ_Valgren)) return false;
            Pawn h = Dragons.Husk(RZ_BitsDefOf.RZ_Valgren, false);
            return (h == null || !h.Spawned) && RCellFinder.TryFindRandomPawnEntryCell(out _, map, 0f, true, null);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0f, true, null)) return false;
            Pawn d = Dragons.Husk(RZ_BitsDefOf.RZ_Valgren, true);
            if (d == null) return false;
            Dragons.Arrive(d, map, CellFinder.RandomClosewalkCellNear(edge, map, 8));
            d.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            string text = "RZ_Valgren".Translate();
            if (map.mapPawns.FreeColonistsSpawned.Any(Insignia.Chosen)) text += "\n\n" + "RZ_ValgrenCovenant".Translate();
            SendStandardLetter("RZ_ValgrenLabel".Translate(), text, LetterDefOf.ThreatBig, parms, d);
            return true;
        }
    }

    /// <summary>The Loot House: a girl from the slums, very quick, after the Insignia. Catch her, and maybe the jewel glows for her too.</summary>
    public class IncidentWorker_InsigniaThief : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            parms.target is Map map && Insignia.Find(map, out _) != null && Faction.OfAncientsHostile != null && RCellFinder.TryFindRandomPawnEntryCell(out _, map, 0f, false, null);

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0f, false, null)) return false;
            Pawn t = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Villager, Faction.OfAncientsHostile, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, fixedGender: Gender.Female, fixedBiologicalAge: 15f, fixedChronologicalAge: 15f, canGeneratePawnRelations: false));
            if (t.story != null) t.story.HairColor = new Color(0.98f, 0.85f, 0.4f);
            if (t.story?.traits != null && RZ_PersonaDefOf.RZ_P_SlumSurvivor != null && !t.story.traits.HasTrait(RZ_PersonaDefOf.RZ_P_SlumSurvivor))
                t.story.traits.GainTrait(new Trait(RZ_PersonaDefOf.RZ_P_SlumSurvivor));
            GenSpawn.Spawn(t, edge, map);
            var thief = (Hediff_InsigniaThief)t.health.AddHediff(DefDatabase<HediffDef>.GetNamed("RZ_InsigniaThief"));
            thief.exit = edge;
            Find.LetterStack.ReceiveLetter("RZ_InsigniaThiefLabel".Translate(), "RZ_InsigniaThief".Translate(t.Named("PAWN")), LetterDefOf.ThreatSmall, t);
            return true;
        }
    }

    /// <summary>She goes for the Insignia, snatches it, and runs for the edge of the map.</summary>
    public class Hediff_InsigniaThief : HediffWithComps
    {
        public IntVec3 exit;
        public bool got;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || !pawn.IsHashIntervalTick(60, delta)) return;
            Map map = pawn.Map;
            if (!got)
            {
                Thing ins = Insignia.Find(map, out Pawn holder);
                if (ins == null) { Flee(map); return; }
                LocalTargetInfo target = holder != null ? (LocalTargetInfo)holder : ins;
                if (pawn.Position.InHorDistOf(target.Cell, 1.5f))
                {
                    if (holder != null) holder.inventory.innerContainer.TryTransferToContainer(ins, pawn.inventory.innerContainer);
                    else { ins.DeSpawn(); pawn.inventory.innerContainer.TryAdd(ins); }
                    got = true;
                    MoteMaker.ThrowText(pawn.DrawPos, map, "RZ_ThiefGotIt".Translate(), new Color(1f, 0.85f, 0.4f), 2.6f);
                    Messages.Message("RZ_ThiefSnatched".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeEvent, false);
                    Flee(map);
                    return;
                }
                if (pawn.CurJob == null || pawn.CurJob.targetA.Cell != target.Cell)
                {
                    Job j = JobMaker.MakeJob(JobDefOf.Goto, target.Cell);
                    j.locomotionUrgency = LocomotionUrgency.Sprint;
                    j.expiryInterval = 300;
                    pawn.jobs.StartJob(j, JobCondition.InterruptForced);
                }
            }
            else if (pawn.CurJobDef != JobDefOf.Goto) Flee(map);
        }

        private void Flee(Map map)
        {
            if (!RCellFinder.TryFindBestExitSpot(pawn, out IntVec3 spot, TraverseMode.ByPawn)) spot = exit;
            Job j = JobMaker.MakeJob(JobDefOf.Goto, spot);
            j.exitMapOnArrival = true;
            j.locomotionUrgency = LocomotionUrgency.Sprint;
            pawn.jobs.StartJob(j, JobCondition.InterruptForced);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref exit, "exit");
            Scribe_Values.Look(ref got, "got");
        }
    }

    // ───────── Flugel's Tree ─────────

    public static class TreeFall
    {
        public static bool Fellable(Thing t) => t is Plant pl && pl.def.plant != null && pl.def.plant.IsTree && pl.Growth >= 0.75f && pl.Spawned;

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!p.Drafted || !p.Spawned || p.Downed || !p.RaceProps.Humanlike || p.WorkTypeIsDisabled(WorkTypeDefOf.PlantCutting)) yield break;
            // Only where there's a grown tree close at hand to bring down.
            if (!GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 7.9f, true).Any(Fellable)) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_ToppleTree".Translate(),
                defaultDesc = "RZ_ToppleTreeDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/UI/ToppleTree"),
                action = () => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = false, canTargetBuildings = false, canTargetPlants = true, canTargetItems = false, validator = ti => ti.Thing != null && Fellable(ti.Thing) },
                    tree => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetLocations = true, canTargetPawns = true, canTargetBuildings = true },
                        dir =>
                        {
                            Job j = JobMaker.MakeJob(RZ_BitsDefOf.RZ_ToppleTree, tree, dir);
                            p.jobs.TryTakeOrderedJob(j, JobTag.Misc);
                        }), null, null, p),
            };
        }

        /// <summary>The tree comes down along the line toward the target: crushing what's under it, pinning whatever's too big to be crushed.</summary>
        public static void Fall(Pawn by, Plant tree, IntVec3 toward)
        {
            Map map = tree.Map;
            Vector3 from = tree.DrawPos, dir = FxMath.Flat(toward.ToVector3Shifted() - from);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();
            float len = 6f + 8f * tree.Growth * Mathf.Clamp(tree.def.plant.visualSizeRange.max, 1f, 2f);
            var hit = new HashSet<Thing>();
            for (float s = 0.8f; s <= len; s += 0.5f)
            {
                Vector3 pt = from + dir * s;
                foreach (IntVec3 c in GenRadial.RadialCellsAround(pt.ToIntVec3(), 1.2f, true))
                {
                    if (!c.InBounds(map)) continue;
                    foreach (Thing t in c.GetThingList(map)) if (t != tree && (t is Pawn || t is Building)) hit.Add(t);
                }
            }
            int yield = Mathf.RoundToInt(tree.def.plant.harvestYield * tree.Growth);
            ThingDef wood = tree.def.plant.harvestedThingDef;
            tree.Destroy(DestroyMode.KillFinalize);
            foreach (Thing t in hit)
            {
                if (t.Destroyed) continue;
                if (t is Pawn p)
                {
                    bool huge = p.BodySize >= 4f;
                    p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, huge ? 35f : 28f, 0.4f, -1f, by));
                    if (p.Dead) continue;
                    p.stances?.stunner?.StunFor(huge ? 1200 : 300, by, false, true);
                    // Pinned under the trunk, the White Whale's mist has nothing to hide behind.
                    if (huge && RZ_BeastDefOf.RZ_WhaleMist != null && p.health.hediffSet.GetFirstHediffOfDef(RZ_BeastDefOf.RZ_WhaleMist) is Hediff mist) p.health.RemoveHediff(mist);
                    if (huge) Messages.Message("RZ_TreePinned".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent, false);
                }
                else t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 60f, 0.4f, -1f, by));
            }
            if (wood != null && yield > 0)
            {
                Thing logs = ThingMaker.MakeThing(wood);
                logs.stackCount = yield;
                GenPlace.TryPlaceThing(logs, (from + dir * (len * 0.5f)).ToIntVec3(), map, ThingPlaceMode.Near);
            }
            if (FxManager.On)
                for (float s = 1f; s <= len; s += 2f)
                    FxManager.Add(map, new FxBurst { at = from + dir * s, col = new Color(0.55f, 0.45f, 0.3f), radius = 1.2f, sparks = 8, smoke = new Color(0.5f, 0.45f, 0.35f, 0.5f) });
            FxManager.Shake(2.5f);
        }
    }

    public class JobDriver_ToppleTree : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil work = Toils_General.Wait(240);
            work.WithProgressBarToilDelay(TargetIndex.A);
            work.FailOnDespawnedOrNull(TargetIndex.A);
            yield return work;
            yield return new Toil
            {
                initAction = () =>
                {
                    if (job.targetA.Thing is Plant tree && TreeFall.Fellable(tree)) TreeFall.Fall(pawn, tree, job.targetB.Cell);
                },
                defaultCompleteMode = ToilCompleteMode.Instant,
            };
        }
    }
}
