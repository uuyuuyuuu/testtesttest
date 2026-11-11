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
    // Pandora (Vainglory) and Capella (Lust: Transmutation), reworked.
    //  - Pandora narrates, and it comes to pass. Someone never came here at all (and every wound they dealt never
    //    happened); her enemies see her where she isn't and strike their own; one sees his friends as her; the fire
    //    was never lit, the sky was always clear, the walls never fell; witchbeasts go where she points. Kill her and
    //    she simply wasn't killed, again and again.
    //  - Capella reshapes flesh down to the core: a battle form nobody has seen, demi-beasts made from corpses and
    //    weapons, a person turned into a senseless lump, the face of whoever her enemy loves most worn to goad them,
    //    a pocket in her own flesh to carry things in, her beloved children, and a body that grows back from the head.

    [DefOf]
    public static class RZ_VainLustDefOf
    {
        public static HediffDef RZ_Misperceived;
        public static HediffDef RZ_BattleForm;
        public static HediffDef RZ_FleshLump;
        public static HediffDef RZ_Agitated;
        public static HediffDef RZ_FleshPocket;
        public static HediffDef RZ_DemiBeastBody;
        public static PawnKindDef RZ_DemiBeast;
        static RZ_VainLustDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_VainLustDefOf));
    }

    public static class Pandora
    {
        public static bool Is(Pawn p) => VaingloryUtility.Gene(p) != null;

        // Who struck whom here, and since when: what "they never came" takes back.
        private static readonly Dictionary<int, int> firstStrike = new Dictionary<int, int>();
        private static readonly Dictionary<int, HashSet<Pawn>> struck = new Dictionary<int, HashSet<Pawn>>();

        public static void NoteHit(Pawn victim, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn a) || a == victim) return;
            int id = a.thingIDNumber, now = Find.TickManager.TicksGame;
            if (!firstStrike.TryGetValue(id, out int t) || now - t > GenDate.TicksPerDay) { firstStrike[id] = now; struck[id] = new HashSet<Pawn>(); }
            struck[id].Add(victim);
            if (firstStrike.Count > 400)
                foreach (int k in firstStrike.Where(kv => now - kv.Value > GenDate.TicksPerDay).Select(kv => kv.Key).ToList()) { firstStrike.Remove(k); struck.Remove(k); }
        }

        /// <summary>They never came. Everyone they hurt here was never hurt (anything since their first blow), and they're elsewhere.</summary>
        public static int NeverCame(Pawn p)
        {
            int undone = 0;
            int id = p.thingIDNumber;
            if (firstStrike.TryGetValue(id, out int since) && struck.TryGetValue(id, out HashSet<Pawn> hurt))
            {
                int window = Find.TickManager.TicksGame - since + 60;
                foreach (Pawn v in hurt.Where(v => v != null && !v.Dead))
                {
                    foreach (Hediff h in v.health.hediffSet.hediffs.Where(h => (h is Hediff_Injury || h is Hediff_MissingPart || h.def == HediffDefOf.BloodLoss) && h.ageTicks <= window)
                                 .OrderBy(h => h is Hediff_MissingPart ? 1 : 0).ToList())
                        if (v.health.hediffSet.hediffs.Contains(h)) v.health.RemoveHediff(h);
                    undone++;
                    if (v.Spawned && FxManager.On) FxManager.Add(v.Map, new FxRewrite { at = FxAnchor.Of(v), size = 0.8f });
                }
                firstStrike.Remove(id); struck.Remove(id);
            }
            if (p.Spawned && FxManager.On) FxManager.Add(p.Map, new FxRewrite { at = p.DrawPos, size = 1.4f });
            p.GetLord()?.RemovePawn(p);
            if (p.Spawned) p.DeSpawn(DestroyMode.Vanish);
            if (!Find.WorldPawns.Contains(p)) Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
            return undone;
        }

        /// <summary>Behind her misperception, a blow meant for her lands on one of the attacker's own.</summary>
        public static bool Misdirect(Pawn victim, DamageInfo dinfo)
        {
            if (RZ_VainLustDefOf.RZ_Misperceived == null || !victim.health.hediffSet.HasHediff(RZ_VainLustDefOf.RZ_Misperceived)) return false;
            if (!(dinfo.Instigator is Pawn a) || a == victim || !a.RaceProps.Humanlike || !a.Spawned || MagicArts.PiercingAuthority || !Rand.Chance(0.5f)) return false;
            Pawn other = GenRadial.RadialDistinctThingsAround(a.Position, a.Map, 6.9f, true).OfType<Pawn>()
                .FirstOrDefault(p => p != a && p != victim && !p.Dead && p.Faction == a.Faction);
            if (other != null)
            {
                Pawn o = other;
                DamageInfo copy = new DamageInfo(dinfo.Def, dinfo.Amount, dinfo.ArmorPenetrationInt, -1f, a);
                WitchFactorComponent.Instance?.Defer(() => { if (!o.Dead) o.TakeDamage(copy); });
                MoteMaker.ThrowText(o.DrawPos, o.Map, "RZ_StruckOwn".Translate(), VaingloryUtility.Pale, 1.8f);
            }
            else MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_WasntThere".Translate(), VaingloryUtility.Pale, 1.6f);
            return true;
        }

        public static void Narrate(Pawn c, string key) =>
            MoteMaker.ThrowText(c.DrawPos + new Vector3(0f, 0f, 0.6f), c.Map, key.Translate(), VaingloryUtility.Pale, 3.5f);
    }

    public enum PandoraArt { NeverCame, Misperceive, Deceive, Narrate, CallBeasts }

    public class CompProperties_PandoraArt : CompProperties_AbilityEffect
    {
        public PandoraArt art;
        public float strain = 0.1f;
        public CompProperties_PandoraArt() => compClass = typeof(CompAbilityEffect_PandoraArt);
    }

    public class CompAbilityEffect_PandoraArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_PandoraArt Props => (CompProperties_PandoraArt)props;
        public bool AISkip => Props.art == PandoraArt.Narrate || Props.art == PandoraArt.Misperceive && parent.pawn.health.hediffSet.HasHediff(RZ_VainLustDefOf.RZ_Misperceived);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            switch (Props.art)
            {
                case PandoraArt.NeverCame:
                    if (t == null || t == c || t.Dead || t.Faction == c.Faction || t.Faction == Faction.OfPlayerSilentFail || t.IsPrisonerOfColony) return false;
                    if (QuestUtility.IsReservedByQuestOrQuestBeingGenerated(t)) { if (throwMessages) Messages.Message("RZ_NeverWas_Fated".Translate(t.Named("PAWN")), MessageTypeDefOf.RejectInput, false); return false; }
                    break;
                case PandoraArt.Deceive:
                    if (t == null || t == c || t.Dead || !t.RaceProps.Humanlike) return false;
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case PandoraArt.NeverCame:
                {
                    Pandora.Narrate(c, "RZ_Narr_NeverCame");
                    string name = t.LabelShortCap;
                    int n = Pandora.NeverCame(t);
                    Messages.Message("RZ_NeverCameMsg".Translate(name, n), MessageTypeDefOf.NeutralEvent, false);
                    break;
                }
                case PandoraArt.Misperceive:
                {
                    Pandora.Narrate(c, "RZ_Narr_Misperceive");
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_VainLustDefOf.RZ_Misperceived) ?? c.health.AddHediff(RZ_VainLustDefOf.RZ_Misperceived);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    break;
                }
                case PandoraArt.Deceive:
                    Pandora.Narrate(c, "RZ_Narr_Deceive");
                    // Their friends look like her now.
                    t.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_DeceivedReason".Translate(), true, true);
                    if (FxManager.On) FxManager.Add(map, new FxRewrite { at = FxAnchor.Of(t), size = 0.9f });
                    break;
                case PandoraArt.Narrate:
                    if (!c.IsColonistPlayerControlled) { Fires(c, map); break; }
                    Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                    {
                        new FloatMenuOption("RZ_Narr_FireOpt".Translate(), () => Fires(c, map)),
                        new FloatMenuOption("RZ_Narr_ClearOpt".Translate(), () => { map.weatherManager.TransitionTo(WeatherDefOf.Clear); Pandora.Narrate(c, "RZ_Narr_Clear"); }),
                        new FloatMenuOption("RZ_Narr_WallsOpt".Translate(), () => Walls(c, map)),
                    }));
                    break;
                case PandoraArt.CallBeasts:
                {
                    Pandora.Narrate(c, "RZ_Narr_Beasts");
                    PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_Wolgarm");
                    if (kind == null) break;
                    if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0f, false, x => x.Standable(map))) break;
                    for (int i = 0; i < Rand.RangeInclusive(3, 5); i++)
                    {
                        Pawn b = PawnGenerator.GeneratePawn(kind, null);
                        IntVec3 at = CellFinder.RandomClosewalkCellNear(edge, map, 4);
                        GenSpawn.Spawn(b, at, map);
                        b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                        // Sent toward where she pointed.
                        if (target.Cell.IsValid) b.jobs?.StartJob(JobMaker.MakeJob(JobDefOf.Goto, target.Cell), JobCondition.InterruptForced);
                        if (FxManager.On) FxManager.Add(map, new FxMist { at = b.DrawPos, radius = 1f, col = new Color(0.15f, 0.05f, 0.08f, 0.6f), life = 1.6f });
                    }
                    if (FxManager.On) FxManager.Add(map, new FxRewrite { at = target.Cell.ToVector3Shifted(), size = 1.2f });
                    break;
                }
            }
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, VaingloryUtility.Gene(c));
        }

        private static void Fires(Pawn c, Map map)
        {
            int n = 0;
            foreach (Thing f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList())
                if (f.Position.InHorDistOf(c.Position, 24.9f)) { f.Destroy(); n++; }
            Pandora.Narrate(c, "RZ_Narr_Fire");
            if (FxManager.On) FxManager.Add(map, new FxRewrite { at = c.DrawPos, size = 2f });
        }

        private static void Walls(Pawn c, Map map)
        {
            foreach (Building b in GenRadial.RadialDistinctThingsAround(c.Position, map, 14.9f, true).OfType<Building>())
                if (b.def.useHitPoints && b.Faction == c.Faction && b.HitPoints < b.MaxHitPoints)
                {
                    b.HitPoints = b.MaxHitPoints;
                    if (FxManager.On) FxManager.Add(map, new FxRewrite { at = b.DrawPos, size = 0.7f });
                }
            Pandora.Narrate(c, "RZ_Narr_Walls");
        }
    }

    // ───────────────────────── Capella ─────────────────────────

    public static class Capella
    {
        public static bool Is(Pawn p) => LustUtility.LustGene(p)?.defName == "RZ_WF_Lust_Transmutation";

        /// <summary>Whoever someone loves most, alive or not: the face that will get to them.</summary>
        public static Pawn Beloved(Pawn t)
        {
            if (t.relations == null) return null;
            return t.relations.RelatedPawns.Where(r => r != t && r.RaceProps.Humanlike && r.story != null)
                .OrderByDescending(r => t.relations.OpinionOf(r) + (LovePartnerRelationUtility.LovePartnerRelationExists(t, r) ? 100 : 0)).FirstOrDefault();
        }
    }

    public enum CapellaArt { BattleForm, DemiBeast, FleshLump, BelovedFace, FleshPocket, BelovedChild }

    public class CompProperties_CapellaArt : CompProperties_AbilityEffect
    {
        public CapellaArt art;
        public float strain = 0.1f;
        public CompProperties_CapellaArt() => compClass = typeof(CompAbilityEffect_CapellaArt);
    }

    public class CompAbilityEffect_CapellaArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_CapellaArt Props => (CompProperties_CapellaArt)props;
        public bool AISkip => Props.art == CapellaArt.FleshPocket || Props.art == CapellaArt.FleshLump || Props.art == CapellaArt.BelovedChild
                              || Props.art == CapellaArt.BattleForm && parent.pawn.health.hediffSet.HasHediff(RZ_VainLustDefOf.RZ_BattleForm);

        private Hediff_FleshPocket Pocket => parent.pawn.health.hediffSet.GetFirstHediff<Hediff_FleshPocket>();

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            switch (Props.art)
            {
                case CapellaArt.DemiBeast:
                    if (!(target.Thing is Corpse corpse) || corpse.InnerPawn == null || !corpse.InnerPawn.RaceProps.IsFlesh) return false;
                    break;
                case CapellaArt.FleshLump:
                    if (t == null || t == c || t.Dead || !t.RaceProps.Humanlike || (!t.Downed && !t.IsPrisoner)) return false;
                    break;
                case CapellaArt.BelovedFace:
                    if (t == null || t == c || t.Dead || !t.RaceProps.Humanlike) return false;
                    break;
                case CapellaArt.FleshPocket:
                    if (Pocket?.Held == null && (target.Thing == null || target.Thing is Pawn || target.Thing.def.category != ThingCategory.Item)) return false;
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case CapellaArt.BattleForm:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_VainLustDefOf.RZ_BattleForm) ?? c.health.AddHediff(RZ_VainLustDefOf.RZ_BattleForm);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxFleshRipple { at = FxAnchor.Of(c), size = 1.5f });
                    FxManager.Shake(1f);
                    break;
                }
                case CapellaArt.DemiBeast:
                {
                    Corpse corpse = (Corpse)target.Thing;
                    IntVec3 at = corpse.PositionHeld;
                    corpse.Destroy();
                    PawnKindDef kind = DemiBeasts.Random();
                    if (kind == null) break;
                    Pawn b = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, c.Faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                    b.Name = new NameSingle(b.kindDef.label, true);   // a numbered name, not none: other mods read it
                    GenSpawn.Spawn(b, at, map);
                    var body = (Hediff_DemiBeast)(b.health.hediffSet.GetFirstHediffOfDef(RZ_VainLustDefOf.RZ_DemiBeastBody) ?? b.health.AddHediff(RZ_VainLustDefOf.RZ_DemiBeastBody));
                    body.caster = c;
                    if (FxManager.On) FxManager.Add(map, new FxFleshRipple { at = FxAnchor.Of(b), size = 1.2f });
                    break;
                }
                case CapellaArt.FleshLump:
                    // Touch them, and they're a lump of flesh with no senses and no self.
                    t.health.AddHediff(RZ_VainLustDefOf.RZ_FleshLump);
                    if (FxManager.On) FxManager.Add(map, new FxFleshRipple { at = FxAnchor.Of(t), size = 1f });
                    Messages.Message("RZ_FleshLumpMsg".Translate(c.Named("PAWN"), t.Named("TARGET")), t, MessageTypeDefOf.NeutralEvent, false);
                    break;
                case CapellaArt.BelovedFace:
                {
                    Pawn love = Capella.Beloved(t);
                    if (love != null && RZ_LustDefOf.RZ_Mimicry != null)
                    {
                        Hediff old = c.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_Mimicry);
                        if (old != null) c.health.RemoveHediff(old);
                        var m = (Hediff_Mimicry)HediffMaker.MakeHediff(RZ_LustDefOf.RZ_Mimicry, c);
                        m.source = love;
                        m.copied = love.LabelShort;
                        c.health.AddHediff(m);
                    }
                    // Seeing that face, there: it eats at them.
                    if (t.HostileTo(c))
                    {
                        Hediff a = t.health.hediffSet.GetFirstHediffOfDef(RZ_VainLustDefOf.RZ_Agitated) ?? t.health.AddHediff(RZ_VainLustDefOf.RZ_Agitated);
                        a.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                        if (Rand.Chance(0.3f)) t.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_AgitatedReason".Translate(), true, true);
                    }
                    MoteMaker.ThrowText(c.DrawPos, map, love != null ? "RZ_WearsBeloved".Translate(love.LabelShort) : "RZ_NoBeloved".Translate(), new Color(1f, 0.55f, 0.65f), 2.5f);
                    if (FxManager.On) FxManager.Add(map, new FxFleshRipple { at = FxAnchor.Of(c), size = 0.9f });
                    break;
                }
                case CapellaArt.FleshPocket:
                {
                    Hediff_FleshPocket pocket = Pocket ?? (Hediff_FleshPocket)c.health.AddHediff(RZ_VainLustDefOf.RZ_FleshPocket);
                    if (pocket.Held != null) pocket.Spit(c.Position, map);
                    else if (target.Thing != null) pocket.Swallow(target.Thing);
                    if (FxManager.On) FxManager.Add(map, new FxFleshRipple { at = FxAnchor.Of(c), size = 0.6f });
                    break;
                }
                case CapellaArt.BelovedChild:
                {
                    PawnKindDef kind = WitchCultDefs.Cultist ?? PawnKindDefOf.Villager;
                    Pawn child;
                    try { child = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, c.Faction, PawnGenerationContext.NonPlayer, canGeneratePawnRelations: false, mustBeCapableOfViolence: true, forceGenerateNewPawn: true)); }
                    catch { break; }
                    if (RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0f, true, x => x.Standable(map)))
                    {
                        PawnCopy.Spawn(child, edge, map, c);
                        Find.LetterStack.ReceiveLetter("RZ_BelovedChildLabel".Translate(), "RZ_BelovedChild".Translate(c.Named("PAWN"), child.Named("CHILD")), LetterDefOf.PositiveEvent, child);
                    }
                    break;
                }
            }
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, LustUtility.LustGene(c));
        }
    }

    /// <summary>A demi-beast: a corpse remade into flesh and weapons. It follows its maker and attacks whatever's near.</summary>
    public class Hediff_DemiBeast : Hediff_Summoned
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            if (caster == null || caster.Dead) { pawn.Kill(null); }
        }
    }

    /// <summary>A pocket in the flesh: something carried inside the body, taken out by reshaping it.</summary>
    public class Hediff_FleshPocket : HediffWithComps, IThingHolder
    {
        private ThingOwner<Thing> inner;

        public Hediff_FleshPocket() { inner = new ThingOwner<Thing>(this, true); }

        public Thing Held => inner.Count > 0 ? inner[0] : null;
        public override string LabelInBrackets => Held?.LabelShort;
        public IThingHolder ParentHolder => pawn;
        public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        public ThingOwner GetDirectlyHeldThings() => inner;

        public void Swallow(Thing t)
        {
            if (t.Spawned) t.DeSpawn();
            inner.TryAdd(t, true);
        }

        public void Spit(IntVec3 at, Map map)
        {
            Thing t = Held;
            if (t != null) inner.TryDrop(t, at, map, ThingPlaceMode.Near, out _);
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            if (pawn.MapHeld != null) Spit(pawn.PositionHeld, pawn.MapHeld);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref inner, "inner", this);
            if (inner == null) inner = new ThingOwner<Thing>(this, true);
        }
    }

    public static class VainLustFx
    {
        /// <summary>Standing effects: Pandora's doubled outline while she's misperceived; Capella's flesh heaving in battle form; black veins of dragon's blood.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            HediffSet set = p.health.hediffSet;
            if (RZ_VainLustDefOf.RZ_Misperceived != null && set.HasHediff(RZ_VainLustDefOf.RZ_Misperceived))
            {
                float s = Mathf.Sin(clock * 1.7f);
                d.Sprite(FxMats.Puff, FxMath.A(VaingloryUtility.Pale, 0.25f), p.DrawPos + new Vector3(0.35f * s, 0f, 0.05f), 1.1f, 0f, -0.01f);
                d.Sprite(FxMats.Puff, FxMath.A(VaingloryUtility.Pale, 0.18f), p.DrawPos - new Vector3(0.35f * s, 0f, -0.05f), 1.1f, 0f, -0.01f);
            }
            if (RZ_VainLustDefOf.RZ_BattleForm != null && set.HasHediff(RZ_VainLustDefOf.RZ_BattleForm) && !d.Light)
                for (int k = 0; k < 4; k++)
                {
                    float ph = Mathf.Repeat(clock * 0.8f + k * 0.25f, 1f);
                    Vector3 at = p.DrawPos + FxMath.Dir(k * 90f + clock * 20f) * 0.45f;
                    d.Sprite(FxMats.Glow, new Color(0.6f, 0.05f, 0.1f, 0.35f * Mathf.Sin(Mathf.PI * ph)), at, 0.4f + 0.3f * ph, 0f, 0.004f);
                }
            if (RZ_LustDefOf.RZ_DragonBloodCurse != null && set.HasHediff(RZ_LustDefOf.RZ_DragonBloodCurse) && !d.Light)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 2.5f + p.thingIDNumber);
                for (int k = 0; k < 5; k++)
                {
                    float ang = k * 72f + p.thingIDNumber % 50;
                    Vector3 dir = FxMath.Dir(ang);
                    d.Quad(FxMats.GlowStrip, new Color(0.05f, 0.02f, 0.04f, 0.45f + 0.25f * pulse), p.DrawPos + dir * 0.3f, 0.05f, 0.55f, ang, 0.0042f);
                }
            }
        }
    }
}
