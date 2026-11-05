using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The common witchbeasts: they live wild in the right biomes and turn up in manhunter packs.
    // Wolgarms curse what they bite, the Guiltylowe hunts unseen and kills with one blow to the vitals,
    // Snow Blights hurl snow, Orthrus is simply mad, and black-winged mice come in swarms.

    [DefOf]
    public static class RZ_LesserBeastDefOf
    {
        public static PawnKindDef RZ_Wolgarm;
        public static PawnKindDef RZ_WolgarmLeader;
        public static PawnKindDef RZ_Guiltylowe;
        public static PawnKindDef RZ_SnowBlight;
        public static PawnKindDef RZ_Orthrus;
        public static HediffDef RZ_WolgarmCurse;
        public static HediffDef RZ_ShadowLion;
        public static HediffDef RZ_MurderousIntent;
        public static ThingDef RZ_Snowball;
        static RZ_LesserBeastDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_LesserBeastDefOf));
    }

    public static class LesserBeastDamage
    {
        public static bool IsWolgarm(Pawn p) => p?.def == RZ_LesserBeastDefOf.RZ_Wolgarm.race;

        public static void OnDamage(Pawn victim, ref DamageInfo dinfo)
        {
            Pawn attacker = dinfo.Instigator as Pawn;
            bool melee = dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive;

            // A Wolgarm's bite leaves its curse.
            if (attacker != null && IsWolgarm(attacker) && dinfo.Def == DamageDefOf.Bite && Witchbeasts.Victim(victim))
            {
                Pawn v = victim, w = attacker;
                WitchFactorComponent.Instance?.Defer(() => Hediff_WolgarmCurse.Curse(v, w));
            }

            // The Guiltylowe: one silent blow to the vitals, and it shows itself only when it strikes.
            if (attacker?.kindDef == RZ_LesserBeastDefOf.RZ_Guiltylowe && melee)
            {
                attacker.GetComp<CompGuiltylowe>()?.Reveal();
                if (Rand.Chance(0.35f) && !DivineProtections.Has(victim, RZ_DP2DefOf.RZ_DP_Initiative))
                {
                    BodyPartRecord vital = victim.health.hediffSet.GetNotMissingParts()
                        .Where(b => b.def == BodyPartDefOf.Heart || b.def == BodyPartDefOf.Neck || b.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource) || b.def.tags.Contains(BodyPartTagDefOf.BreathingSource))
                        .RandomElementWithFallback();
                    if (vital != null) { dinfo.SetHitPart(vital); dinfo.SetAmount(dinfo.Amount * 1.4f); }
                }
            }
            if (victim.kindDef == RZ_LesserBeastDefOf.RZ_Guiltylowe)
            {
                victim.GetComp<CompGuiltylowe>()?.Reveal();
                // Otto and Petra set one on fire: it burns badly.
                if (dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn) dinfo.SetAmount(dinfo.Amount * 2f);
            }
        }
    }

    // ───────────────────────── Wolgarm ─────────────────────────

    /// <summary>
    /// The Wolgarm's curse drains the bitten person's mana into the Wolgarm that bit them. It only ends when every
    /// Wolgarm responsible is dead, or a talented mage (psylink 3+) standing beside them dispels it.
    /// </summary>
    /// <summary>
    /// The Wolgarm curse: the bitten person's mana drains into the Wolgarm that bit them. Each bite is another layer.
    /// Once it has activated (taken hold), nothing can remove it; if every Wolgarm responsible dies it goes dormant
    /// and harmless, but stays in the body. A dormant or not-yet-active curse can be removed by someone who removes
    /// curses, unless too many layers have piled up.
    /// </summary>
    public class Hediff_WolgarmCurse : Hediff_Curse
    {
        public List<Pawn> sources = new List<Pawn>();
        public int layers;

        public static void Curse(Pawn victim, Pawn wolgarm)
        {
            if (victim.Dead || victim.health == null) return;
            var h = victim.health.hediffSet.GetFirstHediffOfDef(RZ_LesserBeastDefOf.RZ_WolgarmCurse) as Hediff_WolgarmCurse;
            if (h == null)
            {
                h = (Hediff_WolgarmCurse)HediffMaker.MakeHediff(RZ_LesserBeastDefOf.RZ_WolgarmCurse, victim);
                h.Severity = 0.05f;
                victim.health.AddHediff(h);
                if (!victim.health.hediffSet.hediffs.Contains(h)) return;   // refused (Anti-Malignance)
            }
            if (!h.sources.Contains(wolgarm)) h.sources.Add(wolgarm);
            h.layers++;
            h.Severity += 0.08f;
        }

        public bool Dormant => sources.Count == 0;
        public override int Layers => Mathf.Max(1, layers);
        public override bool Activated => !Dormant && Severity >= 0.3f;

        public override string LabelInBrackets => Dormant ? "RZ_CurseDormant".Translate().ToString() : (Layers > 1 ? "x" + Layers : null);

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            bool wasActive = !Dormant;
            sources.RemoveAll(s => s == null || s.Dead || s.Destroyed);
            if (Dormant)
            {
                if (wasActive && PawnUtility.ShouldSendNotificationAbout(pawn))
                    Messages.Message("RZ_CurseBroken".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }
            // Mana drains a little faster for every Wolgarm feeding on it, and feeds them. A caster's pool goes first.
            float drain = 0.08f * sources.Count * 250f / GenDate.TicksPerDay;
            Need_Mana mana = pawn.needs?.TryGetNeed<Need_Mana>();
            if (mana != null && mana.CurLevel > 0.01f) mana.CurLevel -= drain * 4f;
            else Severity += drain;
            foreach (Pawn s in sources)
            {
                Hediff_Injury hurt = s.health?.hediffSet?.hediffs.OfType<Hediff_Injury>().FirstOrDefault();
                hurt?.Heal(0.4f);
            }
        }

        // A dormant curse does nothing; it's no longer life-threatening.
        public override HediffStage CurStage => Dormant ? DormantStage : base.CurStage;
        private static readonly HediffStage DormantStage = new HediffStage { label = "dormant" };

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref sources, "sources", LookMode.Reference);
            Scribe_Values.Look(ref layers, "layers");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { sources ??= new List<Pawn>(); sources.RemoveAll(s => s == null); if (layers < 1) layers = 1; }
        }
    }

    public class CompProperties_WolgarmLeader : CompProperties
    {
        public int interval = 900;
        public float range = 12f;
        public CompProperties_WolgarmLeader() => compClass = typeof(CompWolgarmLeader);
    }

    /// <summary>The pack's leader knows earth magic: spikes of stone burst up under its prey.</summary>
    public class CompWolgarmLeader : ThingComp
    {
        public CompProperties_WolgarmLeader Props => (CompProperties_WolgarmLeader)props;
        private int next;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn w) || w.kindDef != RZ_LesserBeastDefOf.RZ_WolgarmLeader || !w.Spawned || w.Dead || w.Downed) return;
            if (!w.IsHashIntervalTick(30, delta) || Find.TickManager.TicksGame < next) return;
            if (!w.InAggroMentalState && w.mindState?.enemyTarget == null) return;
            Pawn t = Witchbeasts.NearestTarget(w, Props.range);
            if (t == null) return;
            next = Find.TickManager.TicksGame + Props.interval;
            for (int i = 0; i < 6; i++)
                FleckMaker.ThrowDustPuffThick(t.DrawPos + new Vector3(Rand.Range(-0.6f, 0.6f), 0f, Rand.Range(-0.6f, 0.6f)), t.Map, 1.4f, new Color(0.45f, 0.36f, 0.25f));
            t.stances?.stunner?.StunFor(90, w, true, true, false);
            t.TakeDamage(new DamageInfo(DamageDefOf.Stab, Rand.Range(8f, 13f), 0.3f, -1f, w));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref next, "next");
        }
    }

    // ───────────────────────── Guiltylowe ─────────────────────────

    public class CompProperties_Guiltylowe : CompProperties
    {
        public CompProperties_Guiltylowe() => compClass = typeof(CompGuiltylowe);
    }

    /// <summary>The Shadow Lion: unseen while it stalks, seen only for a while after it strikes or is struck.</summary>
    public class CompGuiltylowe : ThingComp
    {
        private int lastFight = -99999;

        public void Reveal()
        {
            lastFight = Find.TickManager.TicksGame;
            if (!(parent is Pawn p)) return;
            Hediff h = p.health?.hediffSet?.GetFirstHediffOfDef(RZ_LesserBeastDefOf.RZ_ShadowLion);
            if (h != null) p.health.RemoveHediff(h);
        }

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn p) || !p.Spawned || p.Dead || p.Downed || !p.IsHashIntervalTick(120, delta)) return;
            if (Find.TickManager.TicksGame - lastFight < 1200) return;
            if (DivineProtections.WindReaderNear(p.Map, p.Position, 15f)) { Reveal(); return; }   // Wind Reading can't be hidden from
            if (!p.health.hediffSet.HasHediff(RZ_LesserBeastDefOf.RZ_ShadowLion)) p.health.AddHediff(RZ_LesserBeastDefOf.RZ_ShadowLion);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastFight, "lastFight", -99999);
        }
    }

    // ───────────────────────── Snow Blight ─────────────────────────

    public class CompProperties_SnowBlight : CompProperties
    {
        public int interval = 480;
        public FloatRange range = new FloatRange(4f, 20f);
        public CompProperties_SnowBlight() => compClass = typeof(CompSnowBlight);
    }

    /// <summary>Rolls huge snowballs in moments and hurls them, wherever there's snow or frost. Bare skin reddens with murderous intent.</summary>
    public class CompSnowBlight : ThingComp
    {
        public CompProperties_SnowBlight Props => (CompProperties_SnowBlight)props;
        private int next;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn b) || !b.Spawned || b.Dead || b.Downed || !b.IsHashIntervalTick(30, delta)) return;
            bool hostile = b.InAggroMentalState || b.mindState?.enemyTarget != null;
            Hediff rage = b.health.hediffSet.GetFirstHediffOfDef(RZ_LesserBeastDefOf.RZ_MurderousIntent);
            if (hostile && rage == null) b.health.AddHediff(RZ_LesserBeastDefOf.RZ_MurderousIntent);
            else if (!hostile && rage != null) b.health.RemoveHediff(rage);
            if (!hostile || Find.TickManager.TicksGame < next) return;
            Map map = b.Map;
            bool snowy = map.snowGrid.GetDepth(b.Position) > 0.05f || map.mapTemperature.OutdoorTemp <= 0f;
            if (!snowy) return;
            Pawn t = Witchbeasts.NearestTarget(b, Props.range.max);
            if (t == null || t.Position.DistanceTo(b.Position) < Props.range.min) return;
            next = Find.TickManager.TicksGame + Props.interval;
            var ball = (Projectile)GenSpawn.Spawn(RZ_LesserBeastDefOf.RZ_Snowball, b.Position, map);
            ball.Launch(b, b.DrawPos, t, t, ProjectileHitFlags.IntendedTarget, false, null, null);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref next, "next");
        }
    }

    // ───────────────────────── Orthrus ─────────────────────────

    public class CompProperties_Orthrus : CompProperties
    {
        public float range = 8f;
        public CompProperties_Orthrus() => compClass = typeof(CompOrthrus);
    }

    /// <summary>Its eyes have no sanity in them: anyone who wanders close is attacked.</summary>
    public class CompOrthrus : ThingComp
    {
        public CompProperties_Orthrus Props => (CompProperties_Orthrus)props;

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            if (!(parent is Pawn o) || !o.Spawned || o.Dead || o.Downed || o.Faction != null || o.InMentalState || !o.IsHashIntervalTick(250, delta)) return;
            if (GenRadial.RadialDistinctThingsAround(o.Position, o.Map, Props.range, true).OfType<Pawn>().Any(p => p != o && Witchbeasts.Victim(p) && !p.Downed))
                o.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, "RZ_OrthrusMad".Translate(), true);
        }
    }

    // ───────────────────────── Settings: wild witchbeasts ─────────────────────────

    [StaticConstructorOnStartup]
    public static class WildWitchbeasts
    {
        static WildWitchbeasts()
        {
            if (RZMod.Settings.wildWitchbeasts) return;
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.HasModExtension<WitchbeastExtension>() && d.race != null))
                d.race.wildBiomes = null;
        }
    }
}
