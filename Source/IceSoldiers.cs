using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Ice Soldiers: soldiers made entirely of ice, every one shaped like the same young man (Emilia models them on
    // Subaru). As hard as steel at full density, weaker if less mana went into them. They follow their maker and do as
    // they're told: follow, hold a place, or go after one enemy. Broken, they mend for as long as the maker has mana.
    // Up to seven whole soldiers, and past that, up to ten half-formed ones (head, torso and arms on a stump of ice).

    public enum IceOrder { Follow, Hold, Attack }

    public static class IceSoldiers
    {
        public static bool IsSoldier(Pawn p) => p?.kindDef != null && (p.kindDef == RZ_IceDefOf.RZ_IceSoldier || p.kindDef == RZ_IceDefOf.RZ_IceBust);

        public static Hediff_IceBody BodyOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_IceBody>();

        public static List<Pawn> Of(Pawn caster)
        {
            var list = new List<Pawn>();
            if (caster?.Map == null) return list;
            IReadOnlyList<Pawn> all = caster.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
                if (IsSoldier(all[i]) && BodyOf(all[i])?.caster == caster) list.Add(all[i]);
            return list;
        }

        /// <summary>How many the maker can hold together: Emilia's depth of mana gives seven whole and ten half-formed.</summary>
        public static void Limits(Pawn caster, out int full, out int busts)
        {
            float cap = ManaUtility.GateOf(caster)?.Capacity ?? 0f;
            full = Mathf.Clamp(Mathf.RoundToInt(cap * 1.9f), 1, RZMod.Settings.iceSoldierMax);
            busts = Mathf.Clamp(Mathf.RoundToInt(cap * 2.7f), 0, 10);
        }

        public static bool AtLimit(Pawn caster)
        {
            Limits(caster, out int full, out int busts);
            List<Pawn> mine = Of(caster);
            return mine.Count(p => p.kindDef == RZ_IceDefOf.RZ_IceSoldier) >= full && mine.Count(p => p.kindDef == RZ_IceDefOf.RZ_IceBust) >= busts;
        }

        public static void Summon(Pawn caster, IntVec3 at)
        {
            Map map = caster.Map;
            Limits(caster, out int full, out int busts);
            List<Pawn> mine = Of(caster);
            PawnKindDef kind = mine.Count(p => p.kindDef == RZ_IceDefOf.RZ_IceSoldier) < full ? RZ_IceDefOf.RZ_IceSoldier
                             : mine.Count(p => p.kindDef == RZ_IceDefOf.RZ_IceBust) < busts ? RZ_IceDefOf.RZ_IceBust : null;
            if (kind == null) return;
            Pawn s = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, caster.Faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            s.Name = new NameSingle(s.kindDef.label, true);   // a numbered name, not none: other mods read it
            GenSpawn.Spawn(s, at, map, Rot4.South);
            Hediff_IceBody body = BodyOf(s) ?? (Hediff_IceBody)s.health.AddHediff(RZ_IceDefOf.RZ_IceBody);
            body.caster = caster;
            // The more mana in them, the harder the ice.
            Hediff_Gate g = ManaUtility.GateOf(caster);
            body.Severity = Mathf.Clamp((g?.Capacity ?? 1f) / 3.5f, 0.3f, 1f) * (kind == RZ_IceDefOf.RZ_IceBust ? 0.75f : 1f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxIcePillar { at = at.ToVector3Shifted(), height = 1.8f, width = 0.9f, life = 0.9f });
                FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = IceMagic.Ice, radius = 0.9f, sparks = 14, smoke = new Color(0.85f, 0.95f, 1f, 0.4f) });
            }
        }

        public static void Shatter(Pawn s)
        {
            if (s == null || s.Destroyed) return;
            if (s.Spawned && FxManager.On)
            {
                FxManager.Add(s.Map, new FxBurst { at = s.DrawPos, col = IceMagic.Ice, radius = 0.9f, sparks = 16, smoke = new Color(0.9f, 0.95f, 1f, 0.45f) });
                for (int k = 0; k < 4; k++)
                    FxManager.Add(s.Map, new FxIceStab { at = s.DrawPos, dir = FxMath.Dir(k * 90f + Rand.Range(-30f, 30f)) });
            }
            s.Destroy();
        }

        public static void Order(Pawn caster, IceOrder order, LocalTargetInfo target)
        {
            foreach (Pawn s in Of(caster))
            {
                Hediff_IceBody b = BodyOf(s);
                b.order = order;
                b.hold = order == IceOrder.Hold ? target.Cell : IntVec3.Invalid;
                b.target = order == IceOrder.Attack ? target.Pawn : null;
                s.jobs?.EndCurrentJob(JobCondition.InterruptForced);
            }
        }

        private static Texture2D iconAttack, iconFollow, iconRelease;

        public static IEnumerable<Gizmo> Gizmos(Pawn caster)
        {
            if (caster?.Map == null || RZ_IceDefOf.RZ_IceSoldier == null || !IceBrand.Knows(caster)) yield break;
            List<Pawn> mine = Of(caster);
            if (mine.Count == 0) yield break;
            iconAttack ??= ContentFinder<Texture2D>.Get("ReZero/Spells/IceOrderAttack");
            iconFollow ??= ContentFinder<Texture2D>.Get("ReZero/Spells/IceOrderFollow");
            iconRelease ??= ContentFinder<Texture2D>.Get("ReZero/Spells/IceOrderRelease");
            yield return new Command_Target
            {
                defaultLabel = "RZ_IceOrderAttack".Translate(mine.Count),
                defaultDesc = "RZ_IceOrderAttackDesc".Translate(),
                icon = iconAttack,
                targetingParams = new TargetingParameters { canTargetLocations = true, canTargetPawns = true, canTargetBuildings = false },
                action = t => Order(caster, t.Pawn != null && t.Pawn.HostileTo(caster) ? IceOrder.Attack : IceOrder.Hold, t),
            };
            yield return new Command_Action
            {
                defaultLabel = "RZ_IceOrderFollow".Translate(),
                defaultDesc = "RZ_IceOrderFollowDesc".Translate(),
                icon = iconFollow,
                action = () => Order(caster, IceOrder.Follow, LocalTargetInfo.Invalid),
            };
            yield return new Command_Action
            {
                defaultLabel = "RZ_IceOrderRelease".Translate(),
                defaultDesc = "RZ_IceOrderReleaseDesc".Translate(),
                icon = iconRelease,
                action = () => { foreach (Pawn s in Of(caster)) Shatter(s); },
            };
        }
    }

    /// <summary>
    /// What an ice soldier is made of. Holds its maker and its orders; mends it from the maker's mana; melts it in the
    /// heat; and breaks it apart if it falls, or if its maker is gone.
    /// </summary>
    public class Hediff_IceBody : Hediff_Summoned
    {

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(60, delta)) return;
            if (pawn.Downed || caster == null || caster.Dead || !caster.Spawned || caster.Map != pawn.Map) { IceSoldiers.Shatter(pawn); return; }
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            // Mending, out of the maker's mana.
            Hediff_Gate g = ManaUtility.GateOf(caster);
            List<Hediff_Injury> hurt = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList();
            if (hurt.Count > 0 && g?.Need != null && g.Need.CurLevel > 0.01f && !g.broken)
            {
                float heal = 5f;
                foreach (Hediff_Injury i in hurt) { if (heal <= 0f) break; float h = Mathf.Min(heal, i.Severity); i.Heal(h); heal -= h; }
                g.Need.CurLevel = Mathf.Max(0f, g.Need.CurLevel - 0.004f);
            }
            // Ice melts.
            float t = pawn.AmbientTemperature;
            if (t > 25f) pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, (t - 25f) / 10f, 1f));
        }

        public override string LabelInBrackets => ("RZ_IceOrder_" + order).Translate();

        public override void ExposeData()
        {
            base.ExposeData();
        }
    }

    /// <summary>
    /// Anything summoned to fight for someone (ice soldiers, a manifested spirit): who called it, and what it was told
    /// to do. They all think with JobGiver_IceSoldier.
    /// </summary>
    public abstract class Hediff_Summoned : HediffWithComps
    {
        public Pawn caster;
        public IceOrder order;
        public IntVec3 hold = IntVec3.Invalid;
        public Pawn target;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref order, "order");
            Scribe_Values.Look(ref hold, "hold", IntVec3.Invalid);
            Scribe_References.Look(ref target, "target");
        }
    }

    /// <summary>An ice soldier's whole mind: the order it was given, and any enemy that comes close.</summary>
    public class JobGiver_IceSoldier : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            Hediff_Summoned b = pawn.health.hediffSet.GetFirstHediff<Hediff_Summoned>();
            Pawn c = b?.caster;
            if (c == null || !c.Spawned || c.Map != pawn.Map) return Wait(60);
            Pawn foe = null;
            if (b.order == IceOrder.Attack)
            {
                if (b.target != null && !b.target.Dead && !b.target.Downed && b.target.Spawned && b.target.Map == pawn.Map) foe = b.target;
                else { b.order = IceOrder.Follow; b.target = null; }
            }
            IntVec3 anchor = b.order == IceOrder.Hold && b.hold.IsValid ? b.hold : c.Position;
            if (foe == null)
            {
                float best = float.MaxValue;
                IReadOnlyList<Pawn> all = pawn.Map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn p = all[i];
                    if (p.Dead || p.Downed || !p.HostileTo(pawn) || !p.Position.InHorDistOf(anchor, 9.9f)) continue;
                    if (p.health.hediffSet.HasHediff(RZ_IceDefOf.RZ_FrozenSolid)) continue;
                    float d = p.Position.DistanceToSquared(pawn.Position);
                    if (d < best && pawn.CanReach(p, PathEndMode.Touch, Danger.Deadly)) { best = d; foe = p; }
                }
            }
            if (foe != null)
            {
                Job j = JobMaker.MakeJob(JobDefOf.AttackMelee, foe);
                j.expiryInterval = 240;
                j.checkOverrideOnExpire = true;
                j.killIncappedTarget = false;
                return j;
            }
            float slack = b.order == IceOrder.Hold ? 1.5f : 3.9f;
            if (!pawn.Position.InHorDistOf(anchor, slack))
            {
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(anchor, pawn.Map, b.order == IceOrder.Hold ? 1 : 3);
                Job go = JobMaker.MakeJob(JobDefOf.Goto, cell);
                go.locomotionUrgency = LocomotionUrgency.Jog;
                go.expiryInterval = 180;
                return go;
            }
            return Wait(90);
        }

        private static Job Wait(int ticks)
        {
            Job w = JobMaker.MakeJob(JobDefOf.Wait_Combat);
            w.expiryInterval = ticks;
            return w;
        }
    }
}
