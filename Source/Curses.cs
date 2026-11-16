using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Curse arts (Gusteko). A curse needs physical contact (a touch or a carved curse mark) except from a curse tool.
    // Most keep working on the target's own Od whatever happens to the caster. Once a curse activates nothing stops
    // it; before that, someone who can remove curses (a powerful mage, a spirit contractor, a strong psycaster or a
    // curse arts user) can take it out, unless so many have piled up that the layers can't be untangled.

    [DefOf]
    public static class RZ_CurseDefOf
    {
        public static TraitDef RZ_CurseArtist;
        public static HediffDef RZ_CurseArtistMarker;
        public static HediffDef RZ_CurseMark;
        public static HediffDef RZ_CursePain;
        public static HediffDef RZ_OrbBound;
        public static HediffDef RZ_OathMark;
        public static HediffDef RZ_OathSworn;
        public static HediffDef RZ_SoulTainted;
        public static HediffDef RZ_CurseDoll;
        public static HediffDef RZ_CurseOfThorns;
        public static HediffDef RZ_SoulMarried;
        public static HediffDef RZ_KillingWeave;
        public static HediffDef RZ_KillingCurse;
        public static DamageDef RZ_Thorns;
        public static ThingDef RZ_CurseOrb;
        static RZ_CurseDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CurseDefOf));
    }

    public static class Curses
    {
        public const int MaxLayers = 5;

        public static readonly string[] ArtistAbilities =
        {
            "RZ_Curse_Mark", "RZ_Curse_Bind", "RZ_Curse_Oath", "RZ_Curse_Doll", "RZ_Curse_Thorns",
            "RZ_Curse_SoulMarriage", "RZ_Curse_KillingWeave", "RZ_Curse_Siphon",
        };

        public static bool IsArtist(Pawn p) => p?.story?.traits?.HasTrait(RZ_CurseDefOf.RZ_CurseArtist) == true;

        /// <summary>Who can take an unactivated curse out: a powerful mage, a spirit contractor, a strong psycaster, a curse arts user.</summary>
        public static bool IsRemover(Pawn p)
        {
            if (p == null || p.Dead || p.Downed) return false;
            Hediff_Gate g = ManaUtility.GateOf(p);
            return IsArtist(p) || (g != null && !g.broken && (g.aptitude >= 3 || g.spirits.Count >= 2)) || p.GetPsylinkLevel() >= 3;
        }

        public static int Layers(Pawn p) => p?.health?.hediffSet?.hediffs.OfType<Hediff_Curse>().Sum(c => c.Layers) ?? 0;

        public static float FactionFactor(Faction f)
        {
            if (f == null) return 1f;
            string n = f.def.defName;
            if (n.Contains("Tribe") || n.Contains("Pirate")) return 1.5f;   // Gusteko's arts travel with tribes and killers for hire
            if (n.Contains("Empire")) return 0.5f;
            return 1f;
        }

        public static void Roll(Pawn p)
        {
            if (!RZMod.Settings.mana || p?.story?.traits == null || !ManaUtility.Eligible(p) || IsArtist(p)) return;
            if (!Rand.Chance(RZMod.Settings.curseChance * FactionFactor(p.Faction))) return;
            p.story.traits.GainTrait(new Trait(RZ_CurseDefOf.RZ_CurseArtist, 0, true), true);
            EnsureExtras(p);
        }

        public static void EnsureExtras(Pawn p)
        {
            if (!IsArtist(p) || p.health == null) return;
            if (!p.health.hediffSet.HasHediff(RZ_CurseDefOf.RZ_CurseArtistMarker)) p.health.AddHediff(RZ_CurseDefOf.RZ_CurseArtistMarker);
            if (p.abilities == null) return;
            foreach (string n in ArtistAbilities)
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a != null && p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
            }
        }

        /// <summary>A broken oath: a purifying flame burns the body, and the soul never returns to Od Lagna.</summary>
        public static void Purify(Pawn p)
        {
            if (p == null || p.Dead) return;
            p.health.AddHediff(RZ_CurseDefOf.RZ_SoulTainted);
            if (p.Spawned)
                foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(p).Concat(new[] { p.Position }))
                    if (c.InBounds(p.Map)) FireUtility.TryStartFireIn(c, p.Map, 0.6f, null);
            Find.LetterStack.ReceiveLetter("RZ_OathBrokenLabel".Translate(p.LabelShortCap), "RZ_OathBroken".Translate(p.Named("PAWN")), LetterDefOf.Death, p.Spawned ? new LookTargets(p) : LookTargets.Invalid);
            p.Kill(new DamageInfo(DamageDefOf.Flame, 999f, 999f), p.health.hediffSet.GetFirstHediffOfDef(RZ_CurseDefOf.RZ_OathMark));
        }

        /// <summary>Every death on a map feeds the Soul Marriage curses of anyone there.</summary>
        public static void NotifyDeath(Pawn dead)
        {
            if (dead?.RaceProps?.Humanlike != true || dead.MapHeld == null) return;
            foreach (Pawn p in dead.MapHeld.mapPawns.AllPawns)
                if (p.health?.hediffSet?.GetFirstHediff<Hediff_SoulMarried>() is Hediff_SoulMarried sm) sm.lastLife = Find.TickManager.TicksGame;
        }

        /// <summary>Called from the shared damage hook.</summary>
        public static void OnDamage(Pawn victim, ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn attacker) || attacker == victim || attacker.health?.hediffSet == null) return;
            HediffSet set = attacker.health.hediffSet;
            bool melee = dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive;

            // An oath never to harm someone's people.
            if (set.GetFirstHediff<Hediff_OathMark>() is Hediff_OathMark oath && oath.condition == OathCondition.NoHarm && oath.faction != null && victim.Faction == oath.faction)
            {
                Pawn a = attacker;
                WitchFactorComponent.Instance?.Defer(() => Purify(a));
            }
            // A curse doll hits its target harder.
            if (set.GetFirstHediff<Hediff_CurseDoll>() is Hediff_CurseDoll doll && doll.target == victim) dinfo.SetAmount(dinfo.Amount * 1.5f);
            // Halibel's killing curse, woven into claws and blades.
            if ((melee || Halibel.CarriesCurse(attacker, dinfo)) && set.GetFirstHediff<Hediff_KillingWeave>() is Hediff_KillingWeave weave && victim.RaceProps.IsFlesh && !victim.IsMutant && !victim.Dead)
            {
                Pawn v = victim, c = attacker;
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    if (v.Dead || v.health.hediffSet.HasHediff(RZ_CurseDefOf.RZ_KillingCurse)) return;
                    var k = (Hediff_Curse)HediffMaker.MakeHediff(RZ_CurseDefOf.RZ_KillingCurse, v);
                    k.caster = c;
                    v.health.AddHediff(k);
                });
                if (--weave.charges <= 0) attacker.health.RemoveHediff(weave);
            }
        }
    }

    // ───────────────────────── Base ─────────────────────────

    public class Hediff_Curse : HediffWithComps
    {
        public Pawn caster;

        public virtual bool Activated => false;
        public virtual int Layers => 1;
        public virtual bool Removable => true;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (!Removable || !pawn.Spawned || !(pawn.Faction == Faction.OfPlayerSilentFail || pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony)) yield break;
            Pawn remover = pawn.Map.mapPawns.FreeColonistsSpawned.Where(p => p != pawn && Curses.IsRemover(p) && p.Position.InHorDistOf(pawn.Position, 3f)).FirstOrDefault();
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_RemoveCurse".Translate(def.label),
                defaultDesc = "RZ_RemoveCurseDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Spells/Curse_Remove"),
                action = () =>
                {
                    DivineProtections.Burden(remover, 0.15f, DPBurden.Mind);
                    FleckMaker.ThrowDustPuffThick(pawn.DrawPos, pawn.Map, 1.6f, new Color(0.1f, 0.05f, 0.12f));   // it leaves as a black mist
                    Messages.Message("RZ_CurseRemoved".Translate(remover.Named("REMOVER"), pawn.Named("PAWN"), def.label), pawn, MessageTypeDefOf.PositiveEvent);
                    pawn.health.RemoveHediff(this);
                },
            };
            if (Activated) cmd.Disable("RZ_CurseActivated".Translate());
            else if (Curses.Layers(pawn) >= Curses.MaxLayers) cmd.Disable("RZ_CurseLayers".Translate(Curses.Layers(pawn)));
            else if (remover == null) cmd.Disable("RZ_CurseNeedsRemover".Translate());
            yield return cmd;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
        }
    }

    // ───────────────────────── Curse mark (Six Tongues) ─────────────────────────

    /// <summary>A carved curse mark. Its maker can wake it from any distance: crippling pain, or death. A slave's suppression holds better.</summary>
    public class Hediff_CurseMark : Hediff_Curse
    {
        public int lastPain = -99999;
        public override string LabelInBrackets => caster?.LabelShort;
    }

    /// <summary>The curse arts user's own hidden marker: carries the button that wakes their curse marks.</summary>
    public class Hediff_CurseArtist : HediffWithComps
    {
        public override bool Visible => false;

        private IEnumerable<Hediff_CurseMark> Marks() =>
            PawnCache.WorldAlive.Select(p => p.health?.hediffSet?.GetFirstHediff<Hediff_CurseMark>()).Where(m => m != null && m.caster == pawn);

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (pawn.Faction != Faction.OfPlayerSilentFail || !Curses.IsArtist(pawn)) yield break;
            List<Hediff_CurseMark> marks = Marks().ToList();
            if (marks.Count == 0) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_CurseMarks".Translate(marks.Count),
                defaultDesc = "RZ_CurseMarksDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Spells/Curse_Mark"),
                action = () => Find.WindowStack.Add(new FloatMenu(Options(marks).ToList())),
            };
        }

        private IEnumerable<FloatMenuOption> Options(List<Hediff_CurseMark> marks)
        {
            int now = Find.TickManager.TicksGame;
            foreach (Hediff_CurseMark m in marks)
            {
                Pawn t = m.pawn;
                bool rested = now - m.lastPain > GenDate.TicksPerDay;
                string painLabel = "RZ_MarkPain".Translate(t.LabelShortCap).ToString() + (rested ? "" : " " + "RZ_MarkTired".Translate().ToString());
                yield return new FloatMenuOption(painLabel, rested ? () =>
                {
                    m.lastPain = now;
                    t.health.AddHediff(RZ_CurseDefOf.RZ_CursePain);
                    t.stances?.stunner?.StunFor(240, pawn, false, true, false);
                    if (t.Spawned) FleckMaker.ThrowDustPuffThick(t.DrawPos, t.Map, 1.2f, new Color(0.3f, 0.05f, 0.1f));
                } : (System.Action)null);
                yield return new FloatMenuOption("RZ_MarkKill".Translate(t.LabelShortCap), () =>
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_MarkKillConfirm".Translate(t.Named("PAWN")), () => t.Kill(null, m), true)));
                yield return new FloatMenuOption("RZ_MarkRelease".Translate(t.LabelShortCap), () => t.health.RemoveHediff(m));
            }
        }
    }

    // ───────────────────────── Distance-surpassing killing curse ─────────────────────────

    /// <summary>Bound to a curse orb: stray too far from it, or leave the map, and the curse kills. Destroy the orb and it's dispelled.</summary>
    public class Hediff_OrbBound : Hediff_Curse
    {
        public Thing orb;
        public const float Range = 60f;

        public override bool Removable => false;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            if (orb == null || orb.Destroyed)
            {
                Messages.Message("RZ_OrbDispelled".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.PositiveEvent, false);
                pawn.health.RemoveHediff(this);
                return;
            }
            if (pawn.MapHeld != orb.MapHeld || (pawn.Spawned && !pawn.Position.InHorDistOf(orb.PositionHeld, Range)))
                pawn.Kill(null, this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref orb, "orb");
        }
    }

    // ───────────────────────── Oath-bound curse mark ─────────────────────────

    public enum OathCondition { NoHarm, NoEscape, NoAuthority, NoKill, Protect, NoMagic, Loyalty }

    /// <summary>
    /// The newer oaths: never take a life; never let the one who carved the oath die while you stand by; never cast a
    /// spell; never turn on your own people.
    /// </summary>
    public static class Oaths
    {
        public static Hediff_OathMark Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_OathMark>();

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (victim == null) return;
            // Never kill.
            if (dinfo?.Instigator is Pawn killer && killer != victim && victim.RaceProps.Humanlike && Of(killer) is Hediff_OathMark k && k.condition == OathCondition.NoKill)
                WitchFactorComponent.Instance?.Defer(() => Curses.Purify(killer));
            // Never let them die: whoever was sworn to protect the dead, and stood by on their feet, burns.
            Map map = victim.MapHeld;
            if (map == null) return;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
                if (p != victim && Of(p) is Hediff_OathMark o && o.condition == OathCondition.Protect && o.caster == victim && !p.Downed && !p.Dead)
                {
                    Pawn pp = p;
                    WitchFactorComponent.Instance?.Defer(() => Curses.Purify(pp));
                }
        }

        public static bool IsSpell(AbilityDef d) => d?.comps != null && d.comps.Any(c => c is CompProperties_Spell);
    }

    /// <summary>
    /// An oath bound into the soul. Break it and a purifying flame burns the body, and the soul never returns to Od
    /// Lagna (no coming back). The one who carved it can loosen its terms, at a cost to their own Od.
    /// </summary>
    public class Hediff_OathMark : Hediff_Curse
    {
        public OathCondition condition;
        public Faction faction;
        public bool exceptEnemies;

        public override bool Removable => false;

        public override string LabelInBrackets => ("RZ_Oath_" + condition).Translate().ToString() + (exceptEnemies ? ", " + "RZ_OathExceptEnemies".Translate().ToString() : "");

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (condition == OathCondition.Loyalty && pawn.IsHashIntervalTick(120, delta) && faction != null && !pawn.Dead)
            {
                // Never turn on your own: leaving them, or turning your hand against them in a rage.
                bool turned = pawn.Faction != faction && !pawn.IsPrisoner && !pawn.IsSlave;
                bool raging = pawn.InMentalState && (pawn.InAggroMentalState || pawn.MentalStateDef?.defName == "GiveUpExit");
                if (turned || raging) { Curses.Purify(pawn); return; }
            }
            if (condition != OathCondition.NoEscape || !pawn.IsHashIntervalTick(120, delta) || !pawn.Spawned) return;
            if ((pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony) && (pawn.jobs?.curJob?.exitMapOnArrival == true || pawn.InAggroMentalState))
                Curses.Purify(pawn);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if ((condition != OathCondition.NoAuthority && condition != OathCondition.NoMagic) || caster == null || caster.Dead || caster.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = exceptEnemies ? "RZ_OathTighten".Translate() : "RZ_OathLoosen".Translate(),
                defaultDesc = "RZ_OathAlterDesc".Translate(caster.Named("CASTER")),
                icon = ContentFinder<Texture2D>.Get("ReZero/Spells/Curse_Oath"),
                action = () =>
                {
                    exceptEnemies = !exceptEnemies;
                    // Every change to an oath's terms wears at the caster's soul and Od.
                    Hediff od = caster.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? caster.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
                    od.Severity += 0.3f;
                },
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref condition, "condition");
            Scribe_References.Look(ref faction, "faction");
            Scribe_Values.Look(ref exceptEnemies, "exceptEnemies");
        }
    }

    /// <summary>Using an Authority under an oath against it burns the oath-breaker.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityActivate_Oath
    {
        public static void Postfix(Ability __instance, LocalTargetInfo target, bool __result)
        {
            Pawn p = __instance?.pawn;
            if (!__result || p?.health?.hediffSet == null) return;
            if (!(p.health.hediffSet.GetFirstHediff<Hediff_OathMark>() is Hediff_OathMark oath)) return;
            if (oath.condition == OathCondition.NoMagic)
            {
                if (Oaths.IsSpell(__instance.def) && !(oath.exceptEnemies && (target.Pawn == null || target.Pawn.HostileTo(p)))) WitchFactorComponent.Instance?.Defer(() => Curses.Purify(p));
                return;
            }
            if (oath.condition != OathCondition.NoAuthority) return;
            if (Compatibility.SourceOf(p, __instance.def) == null) return;
            if (oath.exceptEnemies && (target.Pawn == null || target.Pawn.HostileTo(p))) return;
            WitchFactorComponent.Instance?.Defer(() => Curses.Purify(p));
        }
    }

    // ───────────────────────── Curse doll ─────────────────────────

    /// <summary>
    /// Immortal until its target dies: it regenerates and comes back from death. Most dolls lose themselves
    /// (a fractured heart) and perish the moment the target does; a few keep their self, regenerate less, and can die.
    /// </summary>
    public class Hediff_CurseDoll : Hediff_Curse
    {
        public Pawn target;
        public bool Stable => Severity >= 0.9f;

        public override bool Removable => false;
        public override string LabelInBrackets => target?.LabelShort;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || target == null) return;
            if (!target.Dead && !target.Destroyed) return;
            if (Stable)
            {
                Messages.Message("RZ_DollFreed".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent);
                pawn.health.RemoveHediff(this);
            }
            else
            {
                Messages.Message("RZ_DollPerished".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeEvent);
                pawn.Kill(null, this);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref target, "target");
        }
    }

    // ───────────────────────── Curse of Thorns ─────────────────────────

    /// <summary>
    /// Thorns with no form pierce the hearts of everyone near the carrier who they love (and who doesn't scorn them),
    /// worse the closer they stand; dulled by poison, weaker against a strong Od. The carrier struggles to breathe,
    /// until, over a season, the body grows used to it and turns unthinkably strong. It can't be removed, only passed on.
    /// </summary>
    public class Hediff_CurseOfThorns : Hediff_Curse
    {
        private const float Radius = 7f;

        public override bool Removable => false;
        public override bool Activated => true;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            Severity = Mathf.Min(1f, Severity + 250f / (45f * GenDate.TicksPerDay));
            if (!pawn.Spawned || pawn.relations == null) return;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, Radius, true).OfType<Pawn>().ToList())
            {
                if (p == pawn || p.Dead || !p.RaceProps.Humanlike || p.relations == null) continue;
                if (Shinobi.Hidden(p)) continue;   // someone whose presence is erased isn't there for the curse to find
                if (pawn.relations.OpinionOf(p) < 20 || p.relations.OpinionOf(pawn) <= -20) continue;
                float closeness = 1f - Mathf.Clamp01(p.Position.DistanceTo(pawn.Position) / Radius);
                float dmg = 0.5f + 2.5f * closeness;
                if (p.health.hediffSet.HasHediff(HediffDefOf.ToxicBuildup) || p.health.hediffSet.hediffs.Any(h => h.def.defName.EndsWith("High"))) dmg *= 0.5f;
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g != null) dmg /= 1f + 0.3f * g.Capacity;
                p.TakeDamage(new DamageInfo(RZ_CurseDefOf.RZ_Thorns, dmg, 999f, -1f, pawn, GreedUtility.Heart(p)));
            }
        }
    }

    // ───────────────────────── Soul Marriage ─────────────────────────

    /// <summary>A soul dragged back into another body. It must be fed lives: if a month passes with no one dying near them, the curse subsides and they go.</summary>
    public class Hediff_SoulMarried : Hediff_Curse
    {
        public int lastLife;
        private const int Starve = 30 * GenDate.TicksPerDay;

        public override bool Removable => false;

        public override string LabelInBrackets => "RZ_SoulMarriedDays".Translate(((Starve - (Find.TickManager.TicksGame - lastLife)) / (float)GenDate.TicksPerDay).ToString("0"));

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            lastLife = Find.TickManager.TicksGame;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || Find.TickManager.TicksGame - lastLife < Starve) return;
            Find.LetterStack.ReceiveLetter("RZ_SoulReleasedLabel".Translate(pawn.LabelShortCap), "RZ_SoulReleased".Translate(pawn.Named("PAWN")), LetterDefOf.Death, pawn);
            pawn.Kill(null, this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastLife, "lastLife");
        }
    }

    // ───────────────────────── Killing curse ─────────────────────────

    public class Hediff_KillingWeave : HediffWithComps
    {
        public int charges = 3;
        public override string LabelInBrackets => charges.ToString();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref charges, "charges", 3);
        }
    }

    /// <summary>Halibel's killing curse: certain death in two days. It can be taken out only in its first six hours.</summary>
    public class Hediff_KillingCurse : Hediff_Curse
    {
        public override bool Activated => ageTicks > GenDate.TicksPerHour * 6;
    }

    // ───────────────────────── Curse arts abilities ─────────────────────────

    public class CompProperties_CurseArt : CompProperties_AbilityEffect
    {
        public string art;
        public CompProperties_CurseArt() => compClass = typeof(CompAbilityEffect_CurseArt);
    }

    public class CompAbilityEffect_CurseArt : CompAbilityEffect
    {
        public new CompProperties_CurseArt Props => (CompProperties_CurseArt)props;
        private Pawn Caster => parent.pawn;

        /// <summary>Contact curses need someone who can't push the hand away: downed, captive, or one of your own.</summary>
        private bool Reachable(Pawn t) => t != null && !t.Dead && t != Caster && t.RaceProps.Humanlike &&
            (t.Downed || t.IsPrisonerOfColony || t.IsSlaveOfColony || t.Faction == Caster.Faction || !t.HostileTo(Caster));

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.art == "Oath" && Caster.health.hediffSet.HasHediff(RZ_CurseDefOf.RZ_OathSworn)) { reason = "RZ_OathOnce".Translate(); return true; }
            if (Props.art == "Bind" && (Caster.Map == null || !Caster.Map.listerThings.ThingsOfDef(RZ_CurseDefOf.RZ_CurseOrb).Any())) { reason = "RZ_NeedsOrb".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            string why = null;
            Pawn t = target.Pawn;
            switch (Props.art)
            {
                case "SoulMarriage":
                    if (!(target.Thing is Corpse c) || c.InnerPawn?.RaceProps.Humanlike != true || c.GetRotStage() == RotStage.Dessicated) why = "RZ_SoulNeedsCorpse";
                    else if (Sacrifice(c) == null) why = "RZ_SoulNeedsVessel";
                    break;
                case "Siphon":
                    if (t == null || Siphonable(t) == null) why = "RZ_SiphonNothing";
                    break;
                case "KillingWeave":
                    break;
                default:
                    if (!Reachable(t)) why = "RZ_CurseUnreachable";
                    break;
            }
            if (why != null)
            {
                if (throwMessages) Messages.Message(why.Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        private Pawn Sacrifice(Corpse c) =>
            GenRadial.RadialDistinctThingsAround(c.PositionHeld, c.MapHeld, 4f, true).OfType<Pawn>()
                .FirstOrDefault(p => p != Caster && !p.Dead && p.RaceProps.Humanlike && (p.Downed || p.IsPrisonerOfColony) && p.Faction != Faction.OfPlayerSilentFail);

        private static Hediff Siphonable(Pawn t) => t.health.hediffSet.hediffs.FirstOrDefault(h =>
            h.def == RZ_LustDefOf.RZ_DragonBloodCurse || h is Hediff_WolgarmCurse || h is Hediff_CurseOfThorns || h is Hediff_KillingCurse);

        private T Add<T>(Pawn t, HediffDef def) where T : Hediff_Curse
        {
            var h = (T)HediffMaker.MakeHediff(def, t);
            h.caster = Caster;
            t.health.AddHediff(h);
            if (t.Spawned) FleckMaker.ThrowDustPuffThick(t.DrawPos, t.Map, 1.2f, new Color(0.25f, 0.05f, 0.12f));
            return h;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn;
            switch (Props.art)
            {
                case "Mark":
                    Remove<Hediff_CurseMark>(t);
                    Add<Hediff_CurseMark>(t, RZ_CurseDefOf.RZ_CurseMark);
                    break;
                case "Bind":
                    Thing orb = Caster.Map.listerThings.ThingsOfDef(RZ_CurseDefOf.RZ_CurseOrb).OrderBy(o => o.Position.DistanceToSquared(t.Position)).FirstOrDefault();
                    if (orb == null) return;
                    Remove<Hediff_OrbBound>(t);
                    Add<Hediff_OrbBound>(t, RZ_CurseDefOf.RZ_OrbBound).orb = orb;
                    break;
                case "Oath":
                    var opts = new List<FloatMenuOption>();
                    foreach (OathCondition cond in System.Enum.GetValues(typeof(OathCondition)))
                    {
                        if (cond == OathCondition.NoAuthority && !WitchFactorUtility.FactorsOf(t).Any()) continue;
                        if (cond == OathCondition.NoMagic && ManaUtility.GateOf(t) == null) continue;
                        if (cond == OathCondition.Loyalty && t.Faction != Caster.Faction) continue;
                        OathCondition chosen = cond;
                        opts.Add(new FloatMenuOption(("RZ_Oath_" + cond + "Long").Translate(Caster.Faction?.Name ?? ""), () =>
                        {
                            Remove<Hediff_OathMark>(t);
                            var o = Add<Hediff_OathMark>(t, RZ_CurseDefOf.RZ_OathMark);
                            o.condition = chosen;
                            o.faction = Caster.Faction;
                            Caster.health.AddHediff(RZ_CurseDefOf.RZ_OathSworn);   // once in a lifetime, and it costs the caster too
                            Caster.TakeDamage(new DamageInfo(DamageDefOf.Burn, 6f, 999f, -1f, null, Caster.health.hediffSet.GetNotMissingParts().FirstOrDefault(b => b.def == BodyPartDefOf.Torso)));
                        }));
                    }
                    Find.WindowStack.Add(new FloatMenu(opts));
                    break;
                case "Doll":
                    var targets = new List<FloatMenuOption>();
                    foreach (Pawn victim in Caster.Map.mapPawns.AllPawnsSpawned.Where(p => p != t && p.RaceProps.Humanlike && !p.Dead).Take(40))
                    {
                        Pawn v = victim;
                        targets.Add(new FloatMenuOption("RZ_DollTarget".Translate(v.LabelShortCap), () =>
                        {
                            Remove<Hediff_CurseDoll>(t);
                            var d = Add<Hediff_CurseDoll>(t, RZ_CurseDefOf.RZ_CurseDoll);
                            d.target = v;
                            d.Severity = Rand.Chance(0.2f) ? 1f : 0.5f;   // like Holosseo's few successes, some keep their self
                            Messages.Message((d.Stable ? "RZ_DollStable" : "RZ_DollMade").Translate(t.Named("PAWN"), v.Named("TARGET")), t, MessageTypeDefOf.NeutralEvent);
                        }));
                    }
                    if (targets.Count > 0) Find.WindowStack.Add(new FloatMenu(targets));
                    break;
                case "Thorns":
                    if (!t.health.hediffSet.HasHediff(RZ_CurseDefOf.RZ_CurseOfThorns))
                    {
                        Hediff th = Add<Hediff_CurseOfThorns>(t, RZ_CurseDefOf.RZ_CurseOfThorns);
                        th.Severity = 0.01f;
                    }
                    break;
                case "SoulMarriage":
                    SoulMarry((Corpse)target.Thing);
                    break;
                case "KillingWeave":
                    // Halibel fuses his own fur and nails into the curse.
                    Caster.TakeDamage(new DamageInfo(DamageDefOf.Cut, 3f, 999f, -1f, null));
                    Hediff old = Caster.health.hediffSet.GetFirstHediffOfDef(RZ_CurseDefOf.RZ_KillingWeave);
                    if (old != null) Caster.health.RemoveHediff(old);
                    Caster.health.AddHediff(RZ_CurseDefOf.RZ_KillingWeave);
                    break;
                case "Siphon":
                    Siphon(t);
                    break;
            }
        }

        private static void Remove<T>(Pawn t) where T : Hediff
        {
            Hediff h = t.health.hediffSet.GetFirstHediff<T>();
            if (h != null) t.health.RemoveHediff(h);
        }

        /// <summary>Draw a curse out of someone into yourself: a tenth of it comes with you (the Curse of Thorns all of it).</summary>
        private void Siphon(Pawn t)
        {
            Hediff h = Siphonable(t);
            if (h == null) return;
            float sev = h.Severity;
            t.health.RemoveHediff(h);
            Hediff mine = HediffMaker.MakeHediff(h.def, Caster);
            mine.Severity = h is Hediff_CurseOfThorns ? sev : Mathf.Max(0.01f, sev * 0.1f);
            if (mine is Hediff_Curse c) c.caster = (h as Hediff_Curse)?.caster;
            if (mine is Hediff_WolgarmCurse w && h is Hediff_WolgarmCurse old) w.sources.AddRange(old.sources);
            Caster.health.AddHediff(mine);
            Messages.Message("RZ_Siphoned".Translate(Caster.Named("PAWN"), h.def.label, t.Named("TARGET")), Caster, MessageTypeDefOf.NeutralEvent);
        }

        /// <summary>
        /// The Soul Marriage curse: drag a dead person's soul back into a living vessel (a downed or captive outsider
        /// nearby). The vessel becomes them: name, face, nature, skills and relationships. The vessel's own self is lost.
        /// </summary>
        private void SoulMarry(Corpse corpse)
        {
            Pawn dead = corpse.InnerPawn, vessel = Sacrifice(corpse);
            if (dead == null || vessel == null) return;
            string vesselName = vessel.LabelShortCap;
            if (vessel.story?.traits != null && dead.story?.traits != null)
            {
                foreach (Trait tr in vessel.story.traits.allTraits.Where(x => x.sourceGene == null).ToList()) vessel.story.traits.RemoveTrait(tr, true);
                foreach (Trait tr in dead.story.traits.allTraits.Where(x => x.sourceGene == null)) if (!vessel.story.traits.HasTrait(tr.def)) vessel.story.traits.GainTrait(new Trait(tr.def, tr.Degree), true);
            }
            SlothUtility.CopySkills(dead, vessel);
            if (dead.Name != null) vessel.Name = SlothUtility.CopyName(dead.Name);
            LustUtility.CopyLook(vessel, dead);
            if (dead.relations != null && vessel.relations != null)
                foreach (DirectPawnRelation r in dead.relations.DirectRelations.ToList())
                    if (r.otherPawn != vessel && !vessel.relations.DirectRelationExists(r.def, r.otherPawn)) vessel.relations.AddDirectRelation(r.def, r.otherPawn);
            if (vessel.IsPrisonerOfColony) InteractionWorker_RecruitAttempt.DoRecruit(Caster, vessel, false);
            else if (vessel.Faction != Caster.Faction) vessel.SetFaction(Caster.Faction);
            dead.relations?.ClearAllRelations();
            corpse.Destroy(DestroyMode.Vanish);
            Add<Hediff_SoulMarried>(vessel, RZ_CurseDefOf.RZ_SoulMarried);
            Hediff od = Caster.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? Caster.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
            od.Severity += 0.3f;
            Find.LetterStack.ReceiveLetter("RZ_SoulMarriedLabel".Translate(vessel.LabelShortCap), "RZ_SoulMarriedText".Translate(vessel.Named("PAWN"), vesselName), LetterDefOf.NeutralEvent, vessel);
        }
    }
}
