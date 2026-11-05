using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Halibel, the strongest in Kararagi: a wolf-human shinobi past every rank. He splits into four, each one as strong
    // as he is; walks leaving afterimages that fade like mist; drags people into the earth up to their necks; catches a
    // blow on a finger and lets it run off into the ground; swaps places with a log at the last moment; strikes the
    // "dead spot" in a technique so it comes apart. His nose finds anyone hiding, and he's at his best at night. His
    // killing curse (already in the curse arts) now rides on his thrown kunai as well as his claws.

    [DefOf]
    public static class RZ_HalibelDefOf
    {
        public static TraitDef RZ_ShinobiMaster;
        public static HediffDef RZ_Clone;
        public static HediffDef RZ_Afterimages;
        public static HediffDef RZ_DraggedUnder;
        public static HediffDef RZ_HalfBuried;
        public static HediffDef RZ_NightHunt;
        static RZ_HalibelDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_HalibelDefOf));
    }

    public static class Halibel
    {
        private static readonly Dictionary<int, int> lastSwap = new Dictionary<int, int>();

        public static bool Is(Pawn p) => RZMod.Settings.halibel && p?.story?.traits?.HasTrait(RZ_HalibelDefOf.RZ_ShinobiMaster) == true;
        public static bool IsClone(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Clone>() != null;

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool on = Is(p) && !IsClone(p);
            foreach (string n in new[] { "RZ_Cloning", "RZ_HalibelDeadSpot" }) Set(p, n, on);
            bool art = Is(p) || (RZMod.Settings.halibel && Shinobi.Rank(p) >= 3);
            foreach (string n in new[] { "RZ_Afterimage", "RZ_EarthDrag" }) Set(p, n, art);
            // The night is when he's at his best.
            if (RZ_HalibelDefOf.RZ_NightHunt != null)
            {
                bool night = Is(p) && p.MapHeld != null && (GenLocalDate.HourInteger(p.MapHeld) >= 20 || GenLocalDate.HourInteger(p.MapHeld) < 5);
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_HalibelDefOf.RZ_NightHunt);
                if (night && h == null) p.health.AddHediff(RZ_HalibelDefOf.RZ_NightHunt);
                else if (!night && h != null) p.health.RemoveHediff(h);
            }
            if (Is(p) && p.Spawned && !p.Downed) Crusch.Unveil(p, 9.9f);   // the wolf's nose
            MaybeMaster(p);
        }

        private static void Set(Pawn p, string n, bool want)
        {
            AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>A jonin with a hundred kills and peerless hands, very rarely, goes past the ranks altogether.</summary>
        private static void MaybeMaster(Pawn p)
        {
            if (!RZMod.Settings.halibel || !RZMod.Settings.shinobiPromotion || Is(p) || IsClone(p) || Shinobi.Rank(p) < 3 || p.skills == null || p.records == null) return;
            if ((p.skills.GetSkill(SkillDefOf.Melee)?.Level ?? 0) < 19 || p.records.GetAsInt(RecordDefOf.KillsHumanlikes) < 100 || !Rand.Chance(0.01f / 144f)) return;
            p.story.traits.GainTrait(new Trait(RZ_HalibelDefOf.RZ_ShinobiMaster));
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_ShinobiMasterLabel".Translate(), "RZ_ShinobiMaster".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        /// <summary>
        /// Incoming damage on Halibel (and anyone walking with afterimages): the blow hits an afterimage; he catches it on
        /// a finger and lets it out into the ground; or a log takes it in his place.
        /// </summary>
        public static bool OnDamage(Pawn victim, DamageInfo dinfo)
        {
            if (dinfo.Def == null || victim.Downed || !victim.Spawned || MagicArts.PiercingAuthority) return false;
            bool fromSomeone = dinfo.Instigator != null && dinfo.Instigator != victim;
            if (!fromSomeone) return false;
            if (RZ_HalibelDefOf.RZ_Afterimages != null && victim.health.hediffSet.HasHediff(RZ_HalibelDefOf.RZ_Afterimages) && !dinfo.Def.isExplosive && Rand.Chance(0.5f))
            {
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_JustAnAfterimage".Translate(), new Color(0.75f, 0.75f, 0.8f), 1.6f);
                return true;
            }
            if (!Is(victim)) return false;
            if (!dinfo.Def.isExplosive && Rand.Chance(0.2f))
            {
                MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Dissipated".Translate(), new Color(0.75f, 0.65f, 0.5f), 1.6f);
                if (FxManager.On) FxManager.Add(victim.Map, new FxWaves { at = victim.DrawPos, col = new Color(0.6f, 0.5f, 0.38f), radius = 2.4f, count = 3 });
                return true;
            }
            int now = Find.TickManager.TicksGame;
            if (dinfo.Amount >= 15f && (!lastSwap.TryGetValue(victim.thingIDNumber, out int t) || now - t > GenDate.TicksPerHour) && Rand.Chance(0.5f))
            {
                lastSwap[victim.thingIDNumber] = now;
                Pawn v = victim;
                WitchFactorComponent.Instance?.Defer(() => Swap(v));
                return true;
            }
            return false;
        }

        private static void Swap(Pawn p)
        {
            if (!p.Spawned) return;
            Map map = p.Map;
            IntVec3 from = p.Position;
            if (!CellFinder.TryFindRandomCellNear(from, map, 5, c => c.Standable(map) && !c.Fogged(map) && c.DistanceTo(from) >= 3f, out IntVec3 to)) return;
            Thing log = ThingMaker.MakeThing(ThingDefOf.WoodLog);
            log.stackCount = 4;
            GenPlace.TryPlaceThing(log, from, map, ThingPlaceMode.Near);
            if (FxManager.On) FxManager.Add(map, new FxMist { at = from.ToVector3Shifted(), radius = 0.9f, col = new Color(0.85f, 0.85f, 0.85f, 0.6f), life = 1f });
            p.Position = to;
            p.Notify_Teleported(true, false);
            MoteMaker.ThrowText(from.ToVector3Shifted(), map, "RZ_SwappedWithLog".Translate(), new Color(0.8f, 0.7f, 0.5f), 2f);
        }

        /// <summary>His killing curse rides his thrown blades too.</summary>
        public static bool CarriesCurse(Pawn attacker, DamageInfo dinfo) => dinfo.Def != null && dinfo.Def.isRanged && Shinobi.Rank(attacker) > 0;

        // ───────────────────────── Clones ─────────────────────────

        public static void MakeClones(Pawn c, int n, HediffDef body = null)
        {
            Map map = c.Map;
            if (map == null) return;
            for (int i = 0; i < n; i++)
            {
                if (!CellFinder.TryFindRandomCellNear(c.Position, map, 3, x => x.Standable(map) && x.GetFirstPawn(map) == null, out IntVec3 at)) continue;
                Pawn k = Clone(c, body ?? RZ_HalibelDefOf.RZ_Clone);
                if (k == null) continue;
                GenSpawn.Spawn(k, at, map, c.Rotation);
                if (c.Faction != Faction.OfPlayer) c.GetLord()?.AddPawn(k);
                else if (c.Drafted && k.drafter != null) k.drafter.Drafted = true;
                if (FxManager.On) FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = 0.8f, col = new Color(0.7f, 0.68f, 0.72f, 0.6f), life = 0.9f });
            }
        }

        private static Pawn Clone(Pawn c, HediffDef bodyDef)
        {
            var made = new List<Thing>();
            Pawn k = PawnCopy.Make(c, c.Faction, made, t => t != RZ_HalibelDefOf.RZ_ShinobiMaster);
            if (k == null) return null;
            var body = (Hediff_Clone)HediffMaker.MakeHediff(bodyDef, k);
            body.original = c;
            body.made.AddRange(made);
            // He's as strong as the original, his wolf-human body and all.
            k.health.AddHediff(body);
            return k;
        }

        /// <summary>A clone that's beaten, killed or out of time comes apart like fur on the wind, and everything it had with it.</summary>
        public static void Vanish(Pawn k)
        {
            if (k == null || k.Destroyed) return;
            Hediff_Clone b = k.health.hediffSet.GetFirstHediff<Hediff_Clone>();
            if (k.Spawned && FxManager.On) FxManager.Add(k.Map, new FxMist { at = k.DrawPos, radius = 0.9f, col = new Color(0.7f, 0.68f, 0.72f, 0.6f), life = 1f });
            if (b != null) foreach (Thing t in b.made) if (t != null && !t.Destroyed) t.Destroy();
            k.equipment?.DestroyAllEquipment();
            k.apparel?.DestroyAll();
            k.inventory?.DestroyAll();
            k.Destroy(DestroyMode.Vanish);
            if (Find.WorldPawns.Contains(k)) Find.WorldPawns.RemoveAndDiscardPawnViaGC(k);
        }
    }

    public class Hediff_Clone : HediffWithComps
    {
        public Pawn original;
        public List<Thing> made = new List<Thing>();
        private bool going;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!going && pawn.Spawned && (pawn.Downed || ageTicks > 2500 || original == null || original.Dead))
            {
                going = true;
                Pawn k = pawn;
                WitchFactorComponent.Instance?.Defer(() => Halibel.Vanish(k));
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref original, "original");
            Scribe_Collections.Look(ref made, "made", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) made ??= new List<Thing>();
        }
    }

    public enum HalibelArt { Cloning, Afterimage, EarthDrag, DeadSpot }

    public class CompProperties_HalibelArt : CompProperties_AbilityEffect
    {
        public HalibelArt art;
        public CompProperties_HalibelArt() => compClass = typeof(CompAbilityEffect_HalibelArt);
    }

    public class CompAbilityEffect_HalibelArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_HalibelArt Props => (CompProperties_HalibelArt)props;
        public bool AISkip => Props.art == HalibelArt.DeadSpot;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.art == HalibelArt.EarthDrag && (target.Pawn == null || target.Pawn == parent.pawn)) return false;
            return base.Valid(target, throwMessages);
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.art == HalibelArt.Cloning && Halibel.IsClone(parent.pawn)) { reason = "RZ_CloneCantClone".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            switch (Props.art)
            {
                case HalibelArt.Cloning: Halibel.MakeClones(c, 3); break;
                case HalibelArt.Afterimage:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_HalibelDefOf.RZ_Afterimages) ?? c.health.AddHediff(RZ_HalibelDefOf.RZ_Afterimages);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    break;
                }
                case HalibelArt.EarthDrag:
                {
                    Pawn t = target.Pawn;
                    if (t == null) break;
                    // Someone strong enough only goes in to the waist.
                    bool strong = t.BodySize > 1.6f || (t.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 15 || ReinhardArts.SwordSaint(t) || t.health.hediffSet.HasHediff(RZ_MagicDefOf.RZ_Flow);
                    HediffDef d = strong ? RZ_HalibelDefOf.RZ_HalfBuried : RZ_HalibelDefOf.RZ_DraggedUnder;
                    Hediff h = t.health.hediffSet.GetFirstHediffOfDef(d) ?? t.health.AddHediff(d);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    t.pather?.StopDead();
                    if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxWaves { at = t.DrawPos, col = new Color(0.5f, 0.4f, 0.3f), radius = 1.6f, count = 2, shade = true });
                    break;
                }
                case HalibelArt.DeadSpot: CompAbilityEffect_CruschArt.DeadSpot(c, target); break;
            }
        }
    }

    public static class HalibelFx
    {
        /// <summary>Afterimages: faint copies of his outline trailing behind wherever he goes, fading like mist.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (d.Light) return;
            bool after = RZ_HalibelDefOf.RZ_Afterimages != null && p.health.hediffSet.HasHediff(RZ_HalibelDefOf.RZ_Afterimages);
            bool fast = Cecilus.Serious(p);
            if (!after && !fast) return;
            Vector3 back = -p.Rotation.FacingCell.ToVector3();
            Color col = fast ? new Color(0.55f, 0.7f, 1f) : new Color(0.75f, 0.73f, 0.78f);
            for (int k = 1; k <= 3; k++)
            {
                float wob = Mathf.Sin(clock * 3f + k) * 0.15f;
                Vector3 at = p.DrawPos + back * (0.45f * k) + FxMath.Perp(back) * wob;
                d.Sprite(FxMats.Puff, FxMath.A(col, 0.35f - k * 0.08f), at, 1.1f - k * 0.12f, 0f, -0.01f);
            }
        }
    }
}
