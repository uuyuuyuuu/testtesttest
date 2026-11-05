using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Puck, the great spirit of fire who prefers to make ice. He lives in his crystal, contracted to whoever carries it
    // and has a Gate; awake (nine to five), he floats at their shoulder and lends his arts: icicles, Shamak, a little
    // healing (he's no good at it: it only eases pain), lifting curses that haven't gone off yet, drinking mana from a
    // touch. He can grow to the size of a real cat and fight on his own, and, at a terrible cost, take his true form:
    // the Beast of the End. If his contractor dies, he takes it anyway, and the world around them freezes.

    [DefOf]
    public static class RZ_PuckDefOf
    {
        public static AbilityDef RZ_PuckIcicles, RZ_PuckShamak, RZ_PuckSoothe, RZ_PuckLiftCurse, RZ_PuckDrawMana, RZ_PuckCatForm, RZ_PuckStarBeast;
        public static HediffDef RZ_PuckSoothed, RZ_PuckCatBody, RZ_BeastBody, RZ_PuckSpent;
        public static PawnKindDef RZ_PuckCat, RZ_BeastOfTheEnd;
        static RZ_PuckDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_PuckDefOf));
    }

    public static class PuckArts
    {
        public static IEnumerable<AbilityDef> All => new[] { RZ_PuckDefOf.RZ_PuckIcicles, RZ_PuckDefOf.RZ_PuckShamak, RZ_PuckDefOf.RZ_PuckSoothe, RZ_PuckDefOf.RZ_PuckLiftCurse,
            RZ_PuckDefOf.RZ_PuckDrawMana, RZ_PuckDefOf.RZ_PuckCatForm, RZ_PuckDefOf.RZ_PuckStarBeast }.Where(a => a != null);

        public static void Sync(Pawn p, bool contracted)
        {
            if (p.abilities == null) return;
            foreach (AbilityDef a in All)
            {
                bool has = p.abilities.GetAbility(a, true) != null;
                if (contracted && !has) p.abilities.GainAbility(a);
                else if (!contracted && has) p.abilities.RemoveAbility(a);
            }
        }

        /// <summary>Puck out on his own (cat-sized, or the Beast) for this contractor.</summary>
        public static Pawn Out(Pawn contractor)
        {
            if (contractor?.Map == null) return null;
            foreach (Pawn p in contractor.Map.mapPawns.AllPawnsSpawned)
            {
                Hediff_Summoned s = p.health?.hediffSet?.GetFirstHediff<Hediff_Summoned>();
                if (s != null && s.caster == contractor && (s is Hediff_PuckCatBody || s is Hediff_BeastBody)) return p;
            }
            return null;
        }

        /// <summary>Where the little one floats: at the shoulder, bobbing.</summary>
        public static Vector3 Shoulder(Pawn p, float clock) => p.DrawPos + new Vector3(0.42f, 0f, 0.62f + 0.05f * Mathf.Sin(clock * 2.2f));

        /// <summary>Make the Beast of the End. With a contractor, it follows them and fights their enemies; without, it rampages.</summary>
        public static Pawn MakeBeast(Map map, IntVec3 at, Pawn contractor, Faction spare, int ticks)
        {
            if (RZ_PuckDefOf.RZ_BeastOfTheEnd == null) return null;
            Faction f = contractor?.Faction;
            Pawn b = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_PuckDefOf.RZ_BeastOfTheEnd, f, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            b.Name = new NameSingle("Puck");
            GenSpawn.Spawn(b, CellFinder.RandomClosewalkCellNear(at, map, 3), map);
            var body = (Hediff_BeastBody)HediffMaker.MakeHediff(RZ_PuckDefOf.RZ_BeastBody, b);
            body.caster = contractor;
            body.spare = spare;
            body.until = Find.TickManager.TicksGame + ticks;
            b.health.AddHediff(body);
            FxManager.Shake(5f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxAbsoluteZero { at = b.DrawPos, radius = 12f, life = 4f });
                FxManager.Add(map, new FxWaves { at = b.DrawPos, col = IceMagic.Ice, radius = 14f, count = 4 });
            }
            IceMagic.Snow(map, b.Position, 16f, 1f, 0.8f);
            return b;
        }
    }

    public enum PuckArt { Icicles, Shamak, Soothe, LiftCurse, DrawMana, CatForm, StarBeast }

    public class CompProperties_PuckArt : CompProperties_AbilityEffect
    {
        public PuckArt art;
        public int count = 5;
        public float radius = 3.4f;
        public float amount = 0.6f;
        public int durationTicks = 5000;
        public CompProperties_PuckArt() => compClass = typeof(CompAbilityEffect_PuckArt);
    }

    public class CompAbilityEffect_PuckArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_PuckArt Props => (CompProperties_PuckArt)props;
        public bool AISkip => Props.art != PuckArt.Icicles && Props.art != PuckArt.Shamak;

        public override bool GizmoDisabled(out string reason)
        {
            Pawn c = parent.pawn;
            Hediff_Puck h = Puck.Of(c);
            if (h == null) { reason = "RZ_PuckNoContract".Translate(); return true; }
            if (RZ_PuckDefOf.RZ_PuckSpent != null && c.health.hediffSet.HasHediff(RZ_PuckDefOf.RZ_PuckSpent)) { reason = "RZ_PuckSpentReason".Translate(); return true; }
            if (!h.Awake) { reason = (Find.TickManager.TicksGame < h.sulkUntil ? "RZ_PuckSulking" : "RZ_PuckAsleep").Translate(); return true; }
            if (PuckArts.Out(c) != null) { reason = "RZ_PuckAway".Translate(); return true; }
            if (Props.art == PuckArt.StarBeast)
            {
                Hediff_Gate g = ManaUtility.GateOf(c);
                if (g?.Need == null || g.Need.CurLevelPercentage < 0.9f) { reason = "RZ_PuckBeastMana".Translate(); return true; }
            }
            return base.GizmoDisabled(out reason);
        }

        public override Window ConfirmationDialog(LocalTargetInfo target, System.Action confirmAction) =>
            Props.art == PuckArt.StarBeast ? Dialog_MessageBox.CreateConfirmation("RZ_PuckBeastConfirm".Translate(), confirmAction, true) : null;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == PuckArt.Shamak) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            switch (Props.art)
            {
                case PuckArt.Soothe:
                case PuckArt.LiftCurse:
                    if (t == null || t.Dead || t.HostileTo(c)) return false;
                    if (Props.art == PuckArt.LiftCurse && !t.health.hediffSet.hediffs.OfType<Hediff_Curse>().Any(x => !x.Activated && x.Removable))
                    {
                        if (throwMessages) Messages.Message("RZ_PuckNoCurse".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    break;
                case PuckArt.DrawMana:
                    if (t == null || t == c || t.Dead || ManaUtility.GateOf(t)?.Need == null)
                    {
                        if (throwMessages) Messages.Message("RZ_PuckNoMana".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Pawn t = target.Pawn;
            float clock = FxManager.Of(map)?.clock ?? 0f;
            switch (Props.art)
            {
                case PuckArt.Icicles:
                {
                    // A handful of icicles, thrown one after another from the shoulder.
                    ThingDef bolt = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Bolt_ElHuma");
                    if (bolt == null) break;
                    for (int i = 0; i < Props.count; i++)
                    {
                        int k = i;
                        WitchFactorComponent.Instance?.After(k * 7, () =>
                        {
                            if (!c.Spawned || c.Map != map || !target.IsValid) return;
                            Vector3 from = PuckArts.Shoulder(c, clock);
                            var pr = (Projectile)GenSpawn.Spawn(bolt, c.Position, map);
                            LocalTargetInfo aim = target.Thing != null && target.Thing.Spawned ? target : (LocalTargetInfo)(target.Cell + GenRadial.RadialPattern[Rand.Range(0, 9)]);
                            pr.Launch(c, from, aim, aim, ProjectileHitFlags.All, false, null, null);
                        });
                    }
                    break;
                }
                case PuckArt.Shamak:
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().ToList())
                    {
                        if (p.Dead || !p.HostileTo(c) || !p.RaceProps.IsFlesh) continue;
                        HediffDef sh = DefDatabase<HediffDef>.GetNamedSilentFail("RZ_Shamak");
                        if (sh == null) break;
                        Hediff h = p.health.hediffSet.GetFirstHediffOfDef(sh) ?? p.health.AddHediff(sh);
                        h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    }
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = target.CenterVector3, radius = Props.radius, col = new Color(0.3f, 0.15f, 0.45f, 0.55f), puffs = 16 });
                    break;
                case PuckArt.Soothe:
                    if (RZ_PuckDefOf.RZ_PuckSoothed != null)
                    {
                        Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_PuckDefOf.RZ_PuckSoothed) ?? t.health.AddHediff(RZ_PuckDefOf.RZ_PuckSoothed);
                        h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    }
                    if (FxManager.On) FxManager.Add(map, new FxAura { pawn = t, col = new Color(0.7f, 0.95f, 0.8f), size = 0.9f, life = 1.4f });
                    break;
                case PuckArt.LiftCurse:
                {
                    Hediff_Curse curse = t.health.hediffSet.hediffs.OfType<Hediff_Curse>().FirstOrDefault(x => !x.Activated && x.Removable);
                    if (curse == null) break;
                    string label = curse.def.label;
                    t.health.RemoveHediff(curse);
                    FleckMaker.ThrowDustPuffThick(t.DrawPos, map, 1.6f, new Color(0.1f, 0.05f, 0.12f));
                    Messages.Message("RZ_PuckCurseLifted".Translate(t.Named("PAWN"), label), t, MessageTypeDefOf.PositiveEvent, false);
                    break;
                }
                case PuckArt.DrawMana:
                {
                    Need_Mana from = ManaUtility.GateOf(t)?.Need, to = ManaUtility.GateOf(c)?.Need;
                    if (from == null) break;
                    float take = Mathf.Min(Props.amount, from.CurLevel);
                    from.CurLevel -= take;
                    if (to != null) to.CurLevel = Mathf.Min(to.MaxLevel, to.CurLevel + take);
                    if (t.needs?.rest != null) t.needs.rest.CurLevel -= 0.15f;
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = t.DrawPos, to = PuckArts.Shoulder(c, clock), col = new Color(0.6f, 0.95f, 0.8f), width = 0.12f, life = 0.6f, impact = false });
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_PuckDrank".Translate(take.ToString("0.00")), new Color(0.6f, 0.95f, 0.8f), 2f);
                    break;
                }
                case PuckArt.CatForm:
                {
                    if (RZ_PuckDefOf.RZ_PuckCat == null) break;
                    Pawn cat = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_PuckDefOf.RZ_PuckCat, c.Faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                    cat.Name = new NameSingle("Puck");
                    GenSpawn.Spawn(cat, CellFinder.RandomClosewalkCellNear(c.Position, map, 2), map);
                    var body = (Hediff_PuckCatBody)HediffMaker.MakeHediff(RZ_PuckDefOf.RZ_PuckCatBody, cat);
                    body.caster = c;
                    body.until = Find.TickManager.TicksGame + Props.durationTicks;
                    cat.health.AddHediff(body);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = cat.DrawPos, col = IceMagic.Ice, radius = 0.9f, sparks = 14 });
                    break;
                }
                case PuckArt.StarBeast:
                {
                    // His true form needs more mana than anything alive should hold: hers, all of it, and then the land's.
                    Need_Mana n = ManaUtility.GateOf(c)?.Need;
                    if (n != null) n.CurLevel = 0f;
                    PuckArts.MakeBeast(map, c.Position, c, c.Faction, Props.durationTicks);
                    if (RZ_PuckDefOf.RZ_PuckSpent != null) c.health.AddHediff(RZ_PuckDefOf.RZ_PuckSpent);
                    Find.LetterStack.ReceiveLetter("RZ_PuckBeastLabel".Translate(), "RZ_PuckBeast".Translate(c.Named("PAWN")), LetterDefOf.NeutralEvent, c);
                    break;
                }
            }
        }
    }

    /// <summary>Puck at the size of a real cat, fighting on his own: claws, and icicles thrown at whoever's near. Back in the crystal after a while.</summary>
    public class Hediff_PuckCatBody : Hediff_Summoned
    {
        public int until = -1;
        private int nextThrow;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(30, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (caster == null || caster.Dead || !caster.Spawned || caster.Map != pawn.Map || (until > 0 && now >= until) || Puck.Of(caster) == null)
            {
                if (FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = IceMagic.Ice, radius = 0.7f, sparks = 10 });
                pawn.Destroy();
                return;
            }
            if (now < nextThrow) return;
            Pawn foe = GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 13.9f, true).OfType<Pawn>()
                .Where(p => !p.Dead && !p.Downed && p.HostileTo(pawn) && GenSight.LineOfSight(pawn.Position, p.Position, pawn.Map))
                .OrderBy(p => p.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
            ThingDef bolt = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Bolt_ElHuma");
            if (foe == null || bolt == null) return;
            nextThrow = now + 150;
            var pr = (Projectile)GenSpawn.Spawn(bolt, pawn.Position, pawn.Map);
            pr.Launch(pawn, pawn.DrawPos, foe, foe, ProjectileHitFlags.IntendedTarget, false, null, null);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref until, "until", -1);
            Scribe_Values.Look(ref nextThrow, "nextThrow");
        }
    }

    /// <summary>
    /// The Beast of the End: twenty metres of cat, drawing mana out of everything around it, which freezes. Called up
    /// by a contractor, it fights for them for an hour. Loosed by a contractor's death, it turns on everyone (or, if
    /// the settings say so, everyone but their people) and leaves only when its rage is spent.
    /// </summary>
    public class Hediff_BeastBody : Hediff_Summoned
    {
        public Faction spare;
        public int until = -1;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(120, delta)) return;
            Map map = pawn.Map;
            if (until > 0 && Find.TickManager.TicksGame >= until)
            {
                IceMagic.Snow(map, pawn.Position, 14f, 1f, 0.8f);
                if (FxManager.On) FxManager.Add(map, new FxWaves { at = pawn.DrawPos, col = IceMagic.Ice, radius = 10f, count = 3 });
                Messages.Message("RZ_BeastGone".Translate(), new TargetInfo(pawn.Position, map), MessageTypeDefOf.NeutralEvent, false);
                pawn.Destroy();
                return;
            }
            // Everything around it gives up its warmth.
            IceFields.Field f = IceFields.Of(map)?.Add(IceFieldKind.Beast, null, pawn.Position, 9.9f, 150, 1f);
            if (f != null) f.faction = spare;
            if (Rand.Chance(0.3f)) IceMagic.Snow(map, pawn.Position, 9f, 0.5f, 0.6f);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref spare, "spare");
            Scribe_Values.Look(ref until, "until", -1);
        }
    }

    /// <summary>The Beast's mind: its contractor's enemies while they live and stand near; everyone in reach once they don't.</summary>
    public class JobGiver_BeastOfTheEnd : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            Hediff_BeastBody b = pawn.health.hediffSet.GetFirstHediff<Hediff_BeastBody>();
            Pawn c = b?.caster;
            bool bound = c != null && !c.Dead && c.Spawned && c.Map == pawn.Map;
            Pawn foe = null;
            float best = float.MaxValue;
            IntVec3 anchor = bound ? c.Position : pawn.Position;
            float reach = bound ? 14.9f : 45f;
            foreach (Pawn p in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (p == pawn || p.Dead || p.Downed || !p.Position.InHorDistOf(anchor, reach)) continue;
                if (bound ? !p.HostileTo(c) : (b?.spare != null && p.Faction == b.spare)) continue;
                if (p.health.hediffSet.HasHediff(RZ_IceDefOf.RZ_FrozenSolid)) continue;
                float d = p.Position.DistanceToSquared(pawn.Position);
                if (d < best && pawn.CanReach(p, PathEndMode.Touch, Danger.Deadly)) { best = d; foe = p; }
            }
            if (foe != null)
            {
                Job j = JobMaker.MakeJob(JobDefOf.AttackMelee, foe);
                j.expiryInterval = 300;
                j.checkOverrideOnExpire = true;
                j.killIncappedTarget = false;
                return j;
            }
            if (bound && !pawn.Position.InHorDistOf(c.Position, 5.9f))
            {
                Job go = JobMaker.MakeJob(JobDefOf.Goto, CellFinder.RandomClosewalkCellNear(c.Position, pawn.Map, 4));
                go.locomotionUrgency = LocomotionUrgency.Jog;
                go.expiryInterval = 200;
                return go;
            }
            if (!bound && Rand.Chance(0.5f))
            {
                Job w = JobMaker.MakeJob(JobDefOf.GotoWander, CellFinder.RandomClosewalkCellNear(pawn.Position, pawn.Map, 12));
                w.expiryInterval = 400;
                return w;
            }
            Job wait = JobMaker.MakeJob(JobDefOf.Wait_Combat);
            wait.expiryInterval = 90;
            return wait;
        }
    }
}
