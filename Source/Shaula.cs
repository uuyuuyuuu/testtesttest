using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Shaula: a unique witchbeast made by the Witch of Gluttony, in the shape of a girl. She turns up once in a game
    // looking for her "Master" and joins the colony. Hell's Snipe (her needles) makes her one of the deadliest shots
    // alive at range, though she's weak up close. Her true form is the Crimson Scorpion: she can let it out, but she
    // loses herself in it and attacks anyone near. If the scorpion is killed, what's left is a tiny scorpion.

    [DefOf]
    public static class RZ_ShaulaDefOf
    {
        public static HediffDef RZ_ShaulaNature;
        public static HediffDef RZ_ScorpionForm;
        public static HediffDef RZ_AttackHueScorpion;
        public static HediffDef RZ_TinyShaula;
        public static PawnKindDef RZ_CrimsonScorpion;
        public static PawnKindDef RZ_TinyScorpion;
        public static ThingDef RZ_HellsSnipe;
        public static ThingDef RZ_HellNeedle;
        public static ThingDef RZ_TinyNeedle;
        public static AbilityDef RZ_InfiniteHellsSnipe;
        public static AbilityDef RZ_ShaulaTransform;
        public static AbilityDef RZ_HeadSnipe;
        public static AbilityDef RZ_HellsSnipeArt;
        public static DamageDef RZ_HellNeedleDmg;
        public static ThoughtDef RZ_ShaulaMaster;
        static RZ_ShaulaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ShaulaDefOf));
    }

    public static class ShaulaUtility
    {
        // Called for every candidate target a witchbeast looks at, so it checks the cheap things first.
        public static bool IsShaula(Pawn p)
        {
            if (p?.health?.hediffSet == null) return false;
            if (p.kindDef == RZ_ShaulaDefOf.RZ_CrimsonScorpion || p.kindDef == RZ_ShaulaDefOf.RZ_TinyScorpion) return true;
            return p.RaceProps.Humanlike && p.health.hediffSet.HasHediff(RZ_ShaulaDefOf.RZ_ShaulaNature);
        }

        public static bool Exists() =>
            PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Any(IsShaula);

        public static Pawn Make(Pawn master)
        {
            var req = new PawnGenerationRequest(PawnKindDefOf.Villager, Faction.OfPlayer, fixedGender: Gender.Female,
                fixedBiologicalAge: 18f, fixedChronologicalAge: 400f, canGeneratePawnRelations: false, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null);
            Pawn p = PawnGenerator.GeneratePawn(req);
            p.Name = new NameSingle("Shaula");
            if (p.story != null)
            {
                HairDef hair = DefDatabase<HairDef>.AllDefsListForReading.FirstOrDefault(h => h.defName.Contains("Ponytail"))
                               ?? DefDatabase<HairDef>.AllDefsListForReading.FirstOrDefault(h => h.defName.Contains("Long"));
                if (hair != null) p.story.hairDef = hair;
                p.story.HairColor = new Color(0.1f, 0.08f, 0.08f);
                p.story.skinColorOverride = new Color(0.74f, 0.55f, 0.4f);
            }
            var nature = (Hediff_ShaulaNature)HediffMaker.MakeHediff(RZ_ShaulaDefOf.RZ_ShaulaNature, p);
            nature.master = master;
            p.health.AddHediff(nature);
            p.equipment?.DestroyAllEquipment();
            if (master != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ShaulaDefOf.RZ_ShaulaMaster, master);
            p.Drawer?.renderer?.SetAllGraphicsDirty();
            return p;
        }

        public static Pawn PickMaster(Map map) =>
            map.mapPawns.FreeColonistsSpawned.FirstOrDefault(RBDComponent.IsHolder) ?? map.mapPawns.FreeColonistsSpawned.RandomElementWithFallback();

        public static void Arrive(Map map)
        {
            if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Neutral, out IntVec3 at)) return;
            Pawn master = PickMaster(map);
            Pawn s = Make(master);
            GenSpawn.Spawn(s, at, map);
            Find.LetterStack.ReceiveLetter("RZ_ShaulaArrivesLabel".Translate(), "RZ_ShaulaArrives".Translate((master?.LabelShort ?? "?").Named("MASTER")), LetterDefOf.PositiveEvent, s);
        }

        /// <summary>Let out the Crimson Scorpion. She loses herself in it for a couple of hours.</summary>
        public static void Transform(Pawn shaula)
        {
            Map map = shaula.Map;
            IntVec3 pos = shaula.Position;
            Pawn scorpion = PawnGenerator.GeneratePawn(RZ_ShaulaDefOf.RZ_CrimsonScorpion, shaula.Faction, null);
            scorpion.Name = new NameSingle("Crimson Scorpion");
            scorpion.gender = Gender.Female;   // it's still her
            bool selected = Find.Selector.IsSelected(shaula);
            shaula.DeSpawn();
            Find.WorldPawns.PassToWorld(shaula, PawnDiscardDecideMode.KeepForever);
            GenSpawn.Spawn(scorpion, pos, map);
            var form = (Hediff_ScorpionForm)HediffMaker.MakeHediff(RZ_ShaulaDefOf.RZ_ScorpionForm, scorpion);
            form.original = shaula;
            form.revertAt = Find.TickManager.TicksGame + 5000;
            scorpion.health.AddHediff(form);
            if (selected) Find.Selector.Select(scorpion);
            FleckMaker.ThrowDustPuffThick(scorpion.DrawPos, map, 4f, new Color(0.5f, 0.08f, 0.1f));
            Messages.Message("RZ_ShaulaTransformed".Translate(), scorpion, MessageTypeDefOf.ThreatBig);
        }
    }

    public class Hediff_ShaulaNature : HediffWithComps
    {
        public Pawn master;

        public override string LabelInBrackets => master != null ? "RZ_ShaulaMasterLabel".Translate(master.LabelShort).ToString() : null;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (pawn.abilities == null) return;
            Abilities();
        }

        private void Abilities()
        {
            if (pawn.abilities == null) return;
            foreach (AbilityDef a in new[] { RZ_ShaulaDefOf.RZ_HellsSnipeArt, RZ_ShaulaDefOf.RZ_InfiniteHellsSnipe, RZ_ShaulaDefOf.RZ_HeadSnipe, RZ_ShaulaDefOf.RZ_ShaulaTransform })
                if (a != null && pawn.abilities.GetAbility(a, true) == null) pawn.abilities.GainAbility(a);
            // Hell's Snipe is an art now, not something held: the old needle-weapon fades from her hand.
            if (pawn.equipment?.Primary != null && pawn.equipment.Primary.def == RZ_ShaulaDefOf.RZ_HellsSnipe) pawn.equipment.DestroyEquipment(pawn.equipment.Primary);
            // She casts it on her own when drafted, unless told otherwise.
            Loadout l = Loadouts.Of(pawn, true);
            if (l != null && !shaulaLoadoutSet) { l.autocast = true; shaulaLoadoutSet = true; }
        }

        private bool shaulaLoadoutSet;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(600, delta)) Abilities();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref master, "master");
            Scribe_Values.Look(ref shaulaLoadoutSet, "shaulaLoadoutSet");
        }
    }

    /// <summary>The Crimson Scorpion: Shaula, lost in her true form. It reverts after a while; if it dies, she shrinks to a tiny scorpion.</summary>
    public class Hediff_ScorpionForm : HediffWithComps
    {
        public Pawn original;
        public int revertAt;

        private bool ending;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (ending || !pawn.IsHashIntervalTick(60, delta) || !pawn.Spawned) return;
            // Brought down: what's left of her shrinks to a tiny scorpion.
            if (pawn.Downed) { ending = true; Pawn me = pawn; Map m = pawn.Map; IntVec3 at = pawn.Position; WitchFactorComponent.Instance?.Defer(() => Shrink(m, at, me)); return; }
            if (Find.TickManager.TicksGame >= revertAt) { ending = true; WitchFactorComponent.Instance?.Defer(Revert); return; }
            // She doesn't know friend from foe in this form.
            if (!pawn.InMentalState) pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, "RZ_LostHerself".Translate(), true);
            // The pincers: whoever's right beside her can be snipped in half.
            if (pawn.IsHashIntervalTick(180, delta) && Rand.Chance(0.35f))
            {
                Pawn foe = GenAdj.CellsAdjacent8Way(pawn).Where(c => c.InBounds(pawn.Map)).Select(c => c.GetFirstPawn(pawn.Map)).FirstOrDefault(p => p != null && p != pawn && !p.Dead && !p.Downed);
                if (foe != null)
                {
                    foe.TakeDamage(new DamageInfo(DamageDefOf.Cut, foe.BodySize <= 1.5f ? 70f : 45f, 1f, -1f, pawn));
                    MoteMaker.ThrowText(foe.DrawPos, pawn.Map, "RZ_Snipped".Translate(), new Color(1f, 0.35f, 0.35f), 2f);
                }
            }
            // The carapace knits, and lost parts (even the tail) grow back.
            if (pawn.IsHashIntervalTick(1200, delta))
            {
                Hediff_MissingPart lost = pawn.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().FirstOrDefault(m => m.Part?.parent != null && !pawn.health.hediffSet.PartIsMissing(m.Part.parent));
                if (lost != null) { Pawn me = pawn; BodyPartRecord part = lost.Part; WitchFactorComponent.Instance?.Defer(() => { if (!me.Dead) me.health.RestorePart(part); }); }
            }
        }

        private void Revert()
        {
            if (original == null) return;
            if (!pawn.Spawned) { ending = false; return; }   // try again once it's back on a map
            Map map = pawn.Map;
            IntVec3 pos = pawn.Position;
            Pawn o = original;
            original = null;
            if (Find.WorldPawns.Contains(o)) Find.WorldPawns.RemovePawn(o);
            GenSpawn.Spawn(o, pos, map);
            pawn.Destroy(DestroyMode.Vanish);
            FleckMaker.ThrowDustPuffThick(o.DrawPos, map, 3f, new Color(0.5f, 0.08f, 0.1f));
            Messages.Message("RZ_ShaulaReverted".Translate(), o, MessageTypeDefOf.PositiveEvent);
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Pawn me = pawn;
            Map map = pawn.MapHeld;
            IntVec3 pos = pawn.PositionHeld;
            if (original == null || map == null || ending) return;
            ending = true;
            WitchFactorComponent.Instance?.Defer(() => Shrink(map, pos, me));
        }

        private void Shrink(Map map, IntVec3 pos, Pawn me)
        {
            Pawn o = original;
            if (o == null || map == null) return;
            original = null;
            Pawn tiny = PawnGenerator.GeneratePawn(RZ_ShaulaDefOf.RZ_TinyScorpion, Faction.OfPlayer, null);
            tiny.Name = new NameSingle("Shaula");
            var h = (Hediff_TinyShaula)HediffMaker.MakeHediff(RZ_ShaulaDefOf.RZ_TinyShaula, tiny);
            h.original = o;
            tiny.health.AddHediff(h);
            if (me.Dead) me.Corpse?.Destroy(DestroyMode.Vanish);
            else if (!me.Destroyed) me.Destroy(DestroyMode.Vanish);
            GenSpawn.Spawn(tiny, pos, map);
            Find.LetterStack.ReceiveLetter("RZ_ShaulaTinyLabel".Translate(), "RZ_ShaulaTiny".Translate(), LetterDefOf.NegativeEvent, tiny);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref original, "original", true);
            Scribe_Values.Look(ref revertAt, "revertAt");
            Scribe_Values.Look(ref ending, "ending");
        }
    }

    /// <summary>All that's left of Shaula: a tiny red scorpion acting on instinct alone, still with a lethal sting.</summary>
    public class Hediff_TinyShaula : HediffWithComps
    {
        public Pawn original;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref original, "original", true);
        }
    }

    // ───────────────────────── The scorpion's own abilities ─────────────────────────

    public class CompProperties_ScorpionStinger : CompProperties
    {
        public ThingDef projectile;
        public int interval = 90;
        public float range = 40f;
        public int shots = 2;
        public bool explosiveParts;
        public CompProperties_ScorpionStinger() => compClass = typeof(CompScorpionStinger);
    }

    /// <summary>
    /// The stinger fires like Hell's Snipe, rapidly, at long range. When badly hurt it enters its Attack Hue. A part torn
    /// off swells and bursts into a hail of light that hits everyone nearby.
    /// </summary>
    public class CompScorpionStinger : ThingComp
    {
        public CompProperties_ScorpionStinger Props => (CompProperties_ScorpionStinger)props;
        private int next, missing;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn s) || !s.Spawned || s.Dead || s.Downed || !s.IsHashIntervalTick(15, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (Props.explosiveParts && Witchbeasts.Health(s) < 0.5f && !s.health.hediffSet.HasHediff(RZ_ShaulaDefOf.RZ_AttackHueScorpion))
            {
                s.health.AddHediff(RZ_ShaulaDefOf.RZ_AttackHueScorpion);
                MoteMaker.ThrowText(s.DrawPos, s.Map, "RZ_AttackHueText".Translate(), new Color(1f, 0.3f, 0.3f), 2.5f);
            }
            if (now < next) return;
            // Lost in her true form, she shoots at anything, though enemies of her old side draw her eye first.
            bool lost = s.InAggroMentalState;
            Faction side = s.Faction;
            // Nearest first, cheapest checks first, and line of sight only for the ones close enough to matter.
            float r2 = Props.range * Props.range;
            Pawn target = null;
            float best = float.MaxValue;
            IReadOnlyList<Pawn> all = s.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p == s || p.Dead || p.Downed) continue;
                float d2 = p.Position.DistanceToSquared(s.Position);
                if (d2 > r2) continue;
                if (!lost && !p.HostileTo(s)) continue;
                float score = (lost && side != null && !p.HostileTo(side) ? 400 : 0) + d2;
                if (score >= best || ShaulaUtility.IsShaula(p) || !GenSight.LineOfSight(s.Position, p.Position, s.Map)) continue;
                best = score; target = p;
            }
            // Nothing to shoot: don't look again for a couple of seconds.
            if (target == null) { next = now + 120; return; }
            next = now + Props.interval;
            if (Props.projectile == RZ_ShaulaDefOf.RZ_HellNeedle)
            {
                Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, s);
                if (FxManager.On) FxManager.Add(s.Map, new FxCrosshair { at = FxAnchor.Of(s), life = 0.4f, size = 1.6f });
            }
            for (int i = 0; i < Props.shots; i++)
            {
                var proj = (Projectile)GenSpawn.Spawn(Props.projectile, s.Position, s.Map);
                proj.Launch(s, s.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, null, null);
            }
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);
            if (!Props.explosiveParts || !(parent is Pawn s) || !s.Spawned) return;
            int now = s.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().Count();
            if (now <= missing) { missing = now; return; }
            missing = now;
            // The lost part swells and bursts into a hail of light.
            Map map = s.Map;
            IntVec3 at = s.Position + GenAdj.AdjacentCells.RandomElement();
            for (int i = 0; i < 8; i++) FleckMaker.ThrowFireGlow(at.ToVector3Shifted(), map, 1.5f);
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, 4f, true).OfType<Pawn>().ToList())
                if (p != s && !p.Dead)
                    for (int k = 0; k < 3; k++) p.TakeDamage(new DamageInfo(RZ_ShaulaDefOf.RZ_HellNeedle.projectile.damageDef, 12f, 0.6f, -1f, s));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref next, "next");
            Scribe_Values.Look(ref missing, "missing");
        }
    }

    // ───────────────────────── Shaula's abilities ─────────────────────────

    public class CompProperties_InfiniteSnipe : CompProperties_AbilityEffect
    {
        public int needles = 16;
        public float radius = 5.9f;
        public CompProperties_InfiniteSnipe() => compClass = typeof(CompAbilityEffect_InfiniteSnipe);
    }

    /// <summary>Infinite Hell's Snipe: countless white magic circles, a needle from each, at everything hostile in an area.</summary>
    public class CompAbilityEffect_InfiniteSnipe : CompAbilityEffect
    {
        public new CompProperties_InfiniteSnipe Props => (CompProperties_InfiniteSnipe)props;

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            List<Pawn> foes = GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().Where(p => !p.Dead && p.HostileTo(c)).ToList();
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, c);
            for (int i = 0; i < Props.needles; i++)
            {
                LocalTargetInfo t = foes.Count > 0 ? (LocalTargetInfo)foes[i % foes.Count] : (LocalTargetInfo)CellFinder.RandomClosewalkCellNear(target.Cell, map, Mathf.CeilToInt(Props.radius));
                Vector3 circle = c.DrawPos + new Vector3(Rand.Range(-1.5f, 1.5f), 0f, Rand.Range(-1f, 1.5f));
                FleckMaker.Static(circle, map, FleckDefOf.PsycastAreaEffect, 0.6f);
                var p = (Projectile)GenSpawn.Spawn(RZ_ShaulaDefOf.RZ_HellNeedle, c.Position, map);
                p.Launch(c, circle, t, t, ProjectileHitFlags.All, false, null, null);
            }
        }
    }

    public class CompProperties_HeadSnipe : CompProperties_AbilityEffect
    {
        public float damage = 55f;
        public CompProperties_HeadSnipe() => compClass = typeof(CompAbilityEffect_HeadSnipe);
    }

    /// <summary>One needle, aimed at the face: it takes the head clean off.</summary>
    public class CompAbilityEffect_HeadSnipe : CompAbilityEffect
    {
        public new CompProperties_HeadSnipe Props => (CompProperties_HeadSnipe)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && target.Pawn != parent.pawn && !target.Pawn.Dead && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Map map = c.Map;
            if (map == null || t == null) return;
            BodyPartRecord head = t.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Head);
            Vector3 from = c.DrawPos, to = t.DrawPos;
            t.TakeDamage(new DamageInfo(RZ_ShaulaDefOf.RZ_HellNeedleDmg ?? DamageDefOf.Bullet, Props.damage, 1.5f, -1f, c, head));
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, c);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBeam { from = from, to = to, col = new Color(0.85f, 0.92f, 1f), width = 0.16f, life = 0.35f, impact = false });
                FxManager.Add(map, new FxNeedleStuck { at = to, dir = to - from, length = 0.75f });
            }
        }
    }

    public class CompProperties_HellsSnipeArt : CompProperties_AbilityEffect
    {
        public float damage = 30f;
        public float armorPenetration = 0.9f;
        public CompProperties_HellsSnipeArt() => compClass = typeof(CompAbilityEffect_HellsSnipeArt);
    }

    /// <summary>
    /// Hell's Snipe: three red dots settle on the target, and a needle of light falls on them like a stone. Cover can
    /// make it miss. Its rest between shots is a setting.
    /// </summary>
    public class CompAbilityEffect_HellsSnipeArt : CompAbilityEffect
    {
        public new CompProperties_HellsSnipeArt Props => (CompProperties_HellsSnipeArt)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Thing != null && target.Thing != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Thing t = target.Thing;
            Map map = c.Map;
            if (map == null || t == null || !t.Spawned) return;
            parent.StartCooldown(Mathf.Max(60, RZMod.Settings.shaulaSnipeSeconds * 60));
            float block = t is Pawn ? CoverUtility.CalculateOverallBlockChance(t, c.Position, map) : 0f;
            bool hit = !Rand.Chance(block);
            Vector3 from = c.DrawPos, to = hit ? t.DrawPos : t.DrawPos + new Vector3(Rand.Range(-1f, 1f), 0f, Rand.Range(-1f, 1f));
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, c);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBeam { from = from, to = to, col = new Color(0.85f, 0.92f, 1f), width = 0.14f, life = 0.3f, impact = false });
                FxManager.Add(map, new FxNeedleStuck { at = to, dir = to - from, length = 0.75f });
            }
            if (!hit) { MoteMaker.ThrowText(t.DrawPos, map, "RZ_SnipeCover".Translate(), new Color(0.85f, 0.92f, 1f), 2f); return; }
            float angle = (to - from).AngleFlat();
            t.TakeDamage(new DamageInfo(RZ_ShaulaDefOf.RZ_HellNeedleDmg ?? DamageDefOf.Bullet, Props.damage, Props.armorPenetration, angle, c));
        }
    }

    public class CompProperties_ShaulaTransform : CompProperties_AbilityEffect
    {
        public CompProperties_ShaulaTransform() => compClass = typeof(CompAbilityEffect_ShaulaTransform);
    }

    public class CompAbilityEffect_ShaulaTransform : CompAbilityEffect
    {
        public override Window ConfirmationDialog(LocalTargetInfo target, System.Action confirmAction) =>
            Dialog_MessageBox.CreateConfirmation("RZ_ShaulaTransformConfirm".Translate(), confirmAction, true);

        // Next tick: the cast hasn't finished with its caster yet.
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            WitchFactorComponent.Instance?.Defer(() => { if (p.Spawned && !p.Dead) ShaulaUtility.Transform(p); });
        }
    }

    public class IncidentWorker_ShaulaArrives : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.shaula && parms.target is Map m && m.mapPawns.FreeColonistsSpawned.Any() && !ShaulaUtility.Exists();

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            ShaulaUtility.Arrive((Map)parms.target);
            return true;
        }
    }
}
