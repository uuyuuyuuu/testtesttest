using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // What a colonist carries: which of their abilities are on the gizmo bar ("carried") and which are set aside, which
    // self-buffs they raise on their own when a fight starts, and whether they cast their attack spells on their own.
    // Set from the grimoire's first ribbon. Set-aside abilities aren't lost, just off the bar and out of the auto-casting.

    public class Loadout : IExposable
    {
        public List<AbilityDef> hidden = new List<AbilityDef>();
        public List<AbilityDef> noAuto = new List<AbilityDef>();
        public bool autoBuff = true;
        public bool autocast;

        public void ExposeData()
        {
            Scribe_Collections.Look(ref hidden, "hidden", LookMode.Def);
            Scribe_Collections.Look(ref noAuto, "noAuto", LookMode.Def);
            Scribe_Values.Look(ref autoBuff, "autoBuff", true);
            Scribe_Values.Look(ref autocast, "autocast");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                hidden ??= new List<AbilityDef>(); hidden.RemoveAll(d => d == null);
                noAuto ??= new List<AbilityDef>(); noAuto.RemoveAll(d => d == null);
            }
        }
    }

    public class LoadoutComponent : GameComponent
    {
        private Dictionary<Pawn, Loadout> loadouts = new Dictionary<Pawn, Loadout>();
        private List<Pawn> tmpK;
        private List<Loadout> tmpV;

        public LoadoutComponent(Game game) { }
        public static LoadoutComponent Instance => Current.Game?.GetComponent<LoadoutComponent>();

        public Loadout Of(Pawn p, bool create)
        {
            if (p == null) return null;
            if (loadouts.TryGetValue(p, out Loadout l)) return l;
            if (!create) return null;
            l = new Loadout();
            loadouts[p] = l;
            return l;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving) loadouts.RemoveAll(kv => kv.Key == null || kv.Key.Destroyed && kv.Key.Corpse == null);
            Scribe_Collections.Look(ref loadouts, "loadouts", LookMode.Reference, LookMode.Deep, ref tmpK, ref tmpV);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                loadouts ??= new Dictionary<Pawn, Loadout>();
                loadouts.RemoveAll(kv => kv.Key == null || kv.Value == null);
            }
        }
    }

    public enum AbilityKind { Spell, Authority, DivineProtection, Art }

    public static class Loadouts
    {
        public static Loadout Of(Pawn p, bool create = false) => LoadoutComponent.Instance?.Of(p, create);

        /// <summary>Whether the satchel manages this ability at all: always this mod's own; other mods' only if the setting allows.</summary>
        public static bool InSatchel(AbilityDef d) => d != null && (RZMod.Settings.satchelOtherMods || d.defName.StartsWith("RZ_"));

        public static bool Hidden(Pawn p, AbilityDef d)
        {
            if (!InSatchel(d)) return false;
            Loadout l = Of(p);
            return l != null && l.hidden.Contains(d);
        }

        public static bool AutoOn(Pawn p, AbilityDef d)
        {
            Loadout l = Of(p);
            return (l == null || l.autoBuff && !l.noAuto.Contains(d)) && !Hidden(p, d);
        }

        public static void SetHidden(Pawn p, AbilityDef d, bool hide)
        {
            Loadout l = Of(p, true);
            if (hide) { if (!l.hidden.Contains(d)) l.hidden.Add(d); }
            else l.hidden.Remove(d);
        }

        public static AbilityKind KindOf(Pawn p, AbilityDef d)
        {
            if (d.HasModExtension<SpellInfo>()) return AbilityKind.Spell;
            if (Compatibility.SourceOf(p, d) != null) return AbilityKind.Authority;
            if (DPAbilities.Contains(d)) return AbilityKind.DivineProtection;
            return AbilityKind.Art;
        }

        private static HashSet<AbilityDef> dpAbilities;
        private static HashSet<AbilityDef> DPAbilities => dpAbilities ??= new HashSet<AbilityDef>(DivineProtections.All
            .SelectMany(t => t.GetModExtension<DivineProtectionExt>()?.abilities ?? new List<AbilityDef>()).Where(a => a != null));

        // ───── Buffs ─────

        private static readonly Dictionary<AbilityDef, HediffDef> buffHediff = new Dictionary<AbilityDef, HediffDef>();
        private static readonly Dictionary<AbilityDef, bool> isBuff = new Dictionary<AbilityDef, bool>();

        /// <summary>A self-cast that leaves the caster stronger for a while: the kind worth raising as a fight starts.</summary>
        public static bool IsBuff(AbilityDef d)
        {
            if (isBuff.TryGetValue(d, out bool b)) return b;
            b = AICasting.Profiles.TryGetValue(d, out AIUse use) && use == AIUse.SelfInFight;
            if (!b && !d.hostile && SelfOnly(d) && BuffHediff(d) != null) b = true;
            isBuff[d] = b;
            return b;
        }

        private static bool SelfOnly(AbilityDef d)
        {
            TargetingParameters tp = d.verbProperties?.targetParams;
            return !d.targetRequired || tp != null && tp.canTargetSelf && !tp.canTargetPawns && !tp.canTargetLocations;
        }

        /// <summary>The hediff a buff leaves on its caster, when it can be told: so it isn't cast again while it's still up.</summary>
        public static HediffDef BuffHediff(AbilityDef d)
        {
            if (buffHediff.TryGetValue(d, out HediffDef h)) return h;
            if (d == RZ_MagicDefOf.RZ_FlowMethod) h = RZ_MagicDefOf.RZ_Flow;
            if (h == null && d.comps != null)
                foreach (AbilityCompProperties c in d.comps)
                {
                    if (c is CompProperties_AbilityGiveHediff g && g.hediffDef != null) { h = g.hediffDef; break; }
                    foreach (var f in c.GetType().GetFields())
                        if (f.FieldType == typeof(HediffDef) && f.GetValue(c) is HediffDef hd) { h = hd; break; }
                    if (h != null) break;
                }
            buffHediff[d] = h;
            return h;
        }
    }

    /// <summary>Set-aside abilities stay off the gizmo bar.</summary>
    [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.GetGizmos))]
    public static class Patch_AbilityGizmos_Loadout
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn_AbilityTracker __instance)
        {
            Loadout l = Loadouts.Of(__instance.pawn);
            foreach (Gizmo g in __result)
            {
                if (l != null && l.hidden.Count > 0 && g is Command_Ability ca && ca.Ability != null && l.hidden.Contains(ca.Ability.def) && Loadouts.InSatchel(ca.Ability.def)) continue;
                yield return g;
            }
        }
    }

    /// <summary>
    /// Colonists using their own judgement in a fight: raising their buffs as it starts (on by default), and, if
    /// told to, throwing their attack spells at whoever's nearest. Never while being walked somewhere.
    /// </summary>
    public class ColonyCasting : MapComponent
    {
        private readonly Dictionary<int, int> next = new Dictionary<int, int>();
        private readonly Dictionary<int, int> lastFight = new Dictionary<int, int>();
        private readonly Dictionary<long, int> castThisFight = new Dictionary<long, int>();
        private readonly List<Pawn> foes = new List<Pawn>();

        public ColonyCasting(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 30 != 19 || !RZMod.Settings.colonyAutoCast) return;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn p = colonists[i];
                if (p.abilities == null || p.abilities.abilities.Count == 0 || p.Downed || p.InMentalState || p.WorkTagIsDisabled(WorkTags.Violent)) continue;
                if (next.TryGetValue(p.thingIDNumber, out int t) && now < t) continue;
                if (p.CurJob?.ability != null || p.stances?.stunner?.Stunned == true || p.pather.Moving) continue;
                Loadout l = Loadouts.Of(p);
                bool buffs = l == null || l.autoBuff, attacks = l != null && l.autocast && p.Drafted;
                if (!buffs && !attacks) { next[p.thingIDNumber] = now + 300; continue; }
                foes.Clear();
                foreach (Thing th in GenRadial.RadialDistinctThingsAround(p.Position, map, 30f, true))
                    if (th is Pawn f && !f.Dead && !f.Downed && f.HostileTo(p) && (f.RaceProps.Humanlike || f.RaceProps.Animal && f.InAggroMentalState || f.RaceProps.IsMechanoid || f.Faction != null)) foes.Add(f);
                if (foes.Count == 0) { next[p.thingIDNumber] = now + 120; continue; }
                // A new fight if it has been quiet for half a minute: buffs that can't be told apart are raised once per fight.
                if (!lastFight.TryGetValue(p.thingIDNumber, out int lf) || now - lf > 1800) ForgetFight(p);
                lastFight[p.thingIDNumber] = now;
                bool cast = false;
                try
                {
                    if (buffs) cast = TryBuff(p, now);
                    if (!cast && attacks) cast = TryAttack(p);
                }
                catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Colonist auto-casting failed for {p}: {e}", 0x52B10 ^ p.thingIDNumber); }
                next[p.thingIDNumber] = now + (cast ? Rand.RangeInclusive(240, 420) : 90);
            }
        }

        private void ForgetFight(Pawn p)
        {
            foreach (long k in castThisFight.Keys.Where(k => (k >> 20) == p.thingIDNumber).ToList()) castThisFight.Remove(k);
        }

        private bool TryBuff(Pawn p, int now)
        {
            if (!foes.Any(f => f.Position.InHorDistOf(p.Position, 18f))) return false;
            foreach (Ability a in p.abilities.abilities)
            {
                if (!Loadouts.InSatchel(a.def) || !Loadouts.IsBuff(a.def) || !Loadouts.AutoOn(p, a.def) || a.OnCooldown || !a.CanCast || a.GizmoDisabled(out _)) continue;
                HediffDef h = Loadouts.BuffHediff(a.def);
                long key = ((long)p.thingIDNumber << 20) | (uint)(a.def.shortHash & 0xFFFFF);
                if (h != null ? p.health.hediffSet.HasHediff(h) : castThisFight.ContainsKey(key)) continue;
                if (!Affordable(p, a)) continue;
                Job job = a.GetJob(p, p);
                if (job == null) continue;
                p.jobs.StartJob(job, JobCondition.InterruptOptional, null, true);
                castThisFight[key] = now;
                return true;
            }
            return false;
        }

        private bool TryAttack(Pawn p)
        {
            foreach (Ability a in p.abilities.abilities.InRandomOrder())
            {
                if (!AICasting.Profiles.TryGetValue(a.def, out AIUse use) || use != AIUse.Attack && use != AIUse.Heal) continue;
                if (!Loadouts.InSatchel(a.def) || Loadouts.Hidden(p, a.def) || a.OnCooldown || !a.CanCast || a.GizmoDisabled(out _) || !Affordable(p, a)) continue;
                LocalTargetInfo target = LocalTargetInfo.Invalid;
                float range = a.verb?.verbProps?.range ?? 1.9f;
                bool los = a.verb?.verbProps?.requireLineOfSight ?? true;
                if (use == AIUse.Attack)
                {
                    Pawn best = foes.Where(f => f.Position.InHorDistOf(p.Position, range) && (!los || GenSight.LineOfSight(p.Position, f.Position, map)))
                                    .OrderBy(f => f.Position.DistanceToSquared(p.Position)).FirstOrDefault();
                    if (best != null) target = best;
                }
                else
                {
                    Pawn hurt = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).Where(o => !o.Dead && o.Position.InHorDistOf(p.Position, range) && Witchbeasts.Health(o) < 0.55f)
                                   .OrderBy(o => Witchbeasts.Health(o)).FirstOrDefault();
                    if (hurt != null) target = hurt;
                }
                if (!target.IsValid || !a.verb.ValidateTarget(target, false)) continue;
                Job job = a.GetJob(target, target);
                if (job == null) continue;
                p.jobs.StartJob(job, JobCondition.InterruptOptional, null, true);
                return true;
            }
            return false;
        }

        /// <summary>A sensible caster doesn't tear their own Gate or snap under their Authority's strain.</summary>
        private static bool Affordable(Pawn p, Ability a)
        {
            CompAbilityEffect_Spell spell = a.CompOfType<CompAbilityEffect_Spell>();
            if (spell != null) { Hediff_Gate g = ManaUtility.GateOf(p); return g != null && spell.Cost(g) <= g.Mana * 0.85f; }
            if (Compatibility.SourceOf(p, a.def) != null && WitchFactorUtility.GetStrain(p) > 0.7f) return false;
            return true;
        }
    }
}
