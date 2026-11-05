using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Meteors: magic tools anyone can use, most of them made long ago by the Witch of Greed. They're scarce. Exotic
    // traders sometimes have one, ancient sites and stashes occasionally hold one, and Witch Cultists carry
    // Conversation Mirrors. Magic stones (their batteries) are more common.
    //
    // Small meteors (mirror, bracelet, ring, tube) are carried rather than worn: using one puts it on the pawn as a
    // health entry with its own buttons, and "Take off" gives the item back, along with its charges and its registered owner.

    [DefOf]
    public static class RZ_MeteorDefOf
    {
        public static ThingDef RZ_ConversationMirror;
        public static ThingDef RZ_MagicStone;
        public static ThingDef RZ_ProtectiveMeteor;
        public static ThingDef RZ_SubservienceCollar;
        public static HediffDef RZ_Collared;
        public static HediffDef RZ_ShadowRecoil;
        public static HediffDef RZ_ShadowFigure;
        public static HediffDef RZ_BeastForm;
        public static HediffDef RZ_BeastSpent;
        public static HediffDef RZ_CloakConcealed;
        public static HediffDef RZ_TubePrimed;
        public static HediffDef RZ_CupDraught;
        public static HediffDef RZ_Scalded;
        public static HediffDef RZ_Rallied;
        public static PawnKindDef RZ_ShadowFigure_Kind;
        static RZ_MeteorDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_MeteorDefOf));
    }

    public static class Meteors
    {
        private static List<ThingDef> all;
        /// <summary>Every meteor (not the magic stone), from the CompProperties_Meteor marker.</summary>
        public static List<ThingDef> All => all ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.HasComp(typeof(CompMeteor))).ToList();

        public static Thing Make(ThingDef d)
        {
            Thing t = ThingMaker.MakeThing(d);
            return d.Minifiable ? MinifyUtility.MakeMinified(t, DestroyMode.Vanish) : t;
        }

        public static Thing Random() => All.Count == 0 ? null : Make(All.RandomElementByWeight(d => d.GetCompProperties<CompProperties_Meteor>()?.commonality ?? 1f));

        public static Thing Stones(int n)
        {
            Thing t = ThingMaker.MakeThing(RZ_MeteorDefOf.RZ_MagicStone);
            t.stackCount = n;
            return t;
        }

        /// <summary>The nearest hostile, or follows the leader. Keeps a pawn that has no reason left (a beast form, a shadow) acting on its own.</summary>
        public static bool Puppet(Pawn p, Pawn leader, float range)
        {
            if (!p.Spawned || p.Downed || p.Dead || p.jobs == null) return false;
            if (p.drafter != null && p.drafter.Drafted) p.drafter.Drafted = false;
            Pawn foe = GenRadial.RadialDistinctThingsAround(p.Position, p.Map, range, true).OfType<Pawn>()
                .Where(x => x != p && !x.Dead && !x.Downed && x.HostileTo(p))
                .OrderBy(x => x.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            Job cur = p.CurJob;
            if (foe != null)
            {
                if (cur?.def != JobDefOf.AttackMelee || cur.targetA.Thing != foe)
                    p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.AttackMelee, foe), JobCondition.InterruptForced);
                return true;
            }
            if (leader != null && leader != p && leader.Spawned && leader.Map == p.Map && p.Position.DistanceToSquared(leader.Position) > 25 && cur?.def != JobDefOf.FollowClose)
            {
                Job j = JobMaker.MakeJob(JobDefOf.FollowClose, leader);
                j.followRadius = 3f;
                j.expiryInterval = 400;
                p.jobs.StartJob(j, JobCondition.InterruptForced);
            }
            return false;
        }

        public static bool HostilesNear(Pawn p, float range) =>
            p.Spawned && GenRadial.RadialDistinctThingsAround(p.Position, p.Map, range, true).OfType<Pawn>().Any(x => !x.Dead && !x.Downed && x.HostileTo(p));

        /// <summary>Power a meteor with mana. A caster pays from their pool (and tears their Gate if short); anyone else pays in Od.</summary>
        public static void PayMana(Pawn p, float cost)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            Need_Mana need = g?.Need;
            if (g != null && !g.broken && need != null)
            {
                if (need.CurLevel >= cost) { need.CurLevel -= cost; return; }
                float deficit = cost - need.CurLevel;
                need.CurLevel = 0f;
                g.Overdraw(deficit);
                return;
            }
            Hediff od = p.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? p.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
            od.Severity += cost * 0.6f;
        }

        public static void OnRaidSpawned(IEnumerable<Pawn> raiders)
        {
            foreach (Pawn p in raiders)
            {
                if (p.inventory == null) continue;
                bool bishop = p.kindDef == WitchCultDefs.Archbishop;
                if (bishop || Rand.Chance(0.3f)) p.inventory.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_MeteorDefOf.RZ_ConversationMirror));
                if (bishop || Rand.Chance(0.15f)) p.inventory.innerContainer.TryAdd(Stones(Rand.RangeInclusive(2, 5)));
                if (bishop && Rand.Chance(0.35f)) { Thing m = Random(); if (m != null && !(m is MinifiedThing)) p.inventory.innerContainer.TryAdd(m); }
                // Cultists carry miasma stones without a second thought (it barely touches them). They drop when they fall.
                if (RZMod.Settings.miasma && RZMod.Settings.cultCarriesMiasma && p.Faction == WitchCultDefs.Get() && Rand.Chance(bishop ? 0.5f : 0.12f))
                    p.inventory.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_MiasmaDefOf.RZ_MiasmaStone));
                // Some carry fire lagmite to throw.
                if (RZMod.Settings.cultThrowsLagmite && Rand.Chance(bishop ? 0.3f : 0.12f))
                {
                    Thing f = ThingMaker.MakeThing(RZ_LagmiteDefOf.RZ_FireLagmite);
                    f.stackCount = Rand.RangeInclusive(2, 4);
                    p.inventory.innerContainer.TryAdd(f);
                }
            }
        }

        public static void AddLoot(List<Thing> result)
        {
            if (Rand.Chance(RZMod.Settings.swordLootChance)) { Thing s = EnchantedSwords.MakeUnseen(); if (s != null) result.Add(s); }
            if (Rand.Chance(RZMod.Settings.meteorLootChance)) { Thing m = Random(); if (m != null) result.Add(m); }
            if (Rand.Chance(RZMod.Settings.meteorLootChance * 4f)) result.Add(Stones(Rand.RangeInclusive(3, 8)));
            if (Rand.Chance(RZMod.Settings.meteorLootChance * 2f)) { Thing g = ThingMaker.MakeThing(RZ_ManaDepthDefOf.RZ_Glintstone); g.stackCount = Rand.RangeInclusive(1, 2); result.Add(g); }
        }
    }

    // ───────────────────────── The item side ─────────────────────────

    public class CompProperties_Meteor : CompProperties
    {
        public int charges = -1;          // a sealed supply of magic (the fire ring)
        public bool registers;            // binds to its first owner (the beast bracelet)
        public float commonality = 1f;    // how often it turns up
        public CompProperties_Meteor() => compClass = typeof(CompMeteor);
    }

    public class CompMeteor : ThingComp
    {
        public Pawn owner;
        public int charges = -1;
        public CompProperties_Meteor Props => (CompProperties_Meteor)props;

        public override void Initialize(CompProperties p)
        {
            base.Initialize(p);
            charges = Props.charges;
        }

        public override string CompInspectStringExtra()
        {
            var lines = new List<string>();
            if (Props.registers) lines.Add(owner != null ? "RZ_Meteor_Registered".Translate(owner.LabelShort).ToString() : "RZ_Meteor_Unregistered".Translate().ToString());
            if (charges >= 0) lines.Add("RZ_Meteor_Charges".Translate(charges).ToString());
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref owner, "owner");
            Scribe_Values.Look(ref charges, "charges", Props.charges);
        }
    }

    public class CompProperties_WearMeteor : CompProperties_UseEffect
    {
        public HediffDef hediff;
        public CompProperties_WearMeteor() => compClass = typeof(CompUseEffect_WearMeteor);
    }

    /// <summary>Take up a small meteor: it becomes a health entry with its own buttons until it's taken off.</summary>
    public class CompUseEffect_WearMeteor : CompUseEffect
    {
        public CompProperties_WearMeteor Props => (CompProperties_WearMeteor)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!p.RaceProps.Humanlike) return false;
            if (p.health.hediffSet.HasHediff(Props.hediff)) return "RZ_Meteor_AlreadyHas".Translate();
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            CompMeteor c = parent.GetComp<CompMeteor>();
            if (c != null && c.Props.registers && c.owner != null && c.owner != usedBy)
            {
                // Its mana was tuned to someone else's Gate. It floods this one.
                Thing copy = ThingMaker.MakeThing(parent.def);
                copy.TryGetComp<CompMeteor>().owner = c.owner;
                GenPlace.TryPlaceThing(copy, usedBy.PositionHeld, usedBy.MapHeld, ThingPlaceMode.Near);
                Hediff_Gate g = ManaUtility.GateOf(usedBy);
                if (g != null && !g.broken) g.Overdraw(2.2f);
                else Meteors.PayMana(usedBy, 1.2f);
                if (usedBy.Spawned) usedBy.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Vomit), JobCondition.InterruptForced, null, true);
                Messages.Message("RZ_Bracelet_Wrong".Translate(usedBy.Named("PAWN"), c.owner.LabelShort), usedBy, MessageTypeDefOf.NegativeHealthEvent);
                return;
            }
            var h = (Hediff_WornMeteor)HediffMaker.MakeHediff(Props.hediff, usedBy);
            h.item = parent.def;
            h.charges = c?.charges ?? -1;
            h.owner = c?.owner ?? (c != null && c.Props.registers ? usedBy : null);
            usedBy.health.AddHediff(h);
        }
    }

    /// <summary>A small meteor someone is carrying or wearing.</summary>
    public class Hediff_WornMeteor : HediffWithComps
    {
        public ThingDef item;
        public Pawn owner;
        public int charges = -1;

        public override string LabelInBrackets => charges >= 0 ? "RZ_Meteor_Charges".Translate(charges).ToString() : base.LabelInBrackets;

        protected Command_Action Command(string key, Texture2D icon, System.Action act) => new Command_Action
        {
            defaultLabel = (key + "").Translate(),
            defaultDesc = (key + "Desc").Translate(),
            icon = icon ?? item?.uiIcon ?? BaseContent.BadTex,
            action = act,
        };

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos() ?? Enumerable.Empty<Gizmo>()) yield return g;
            if (!pawn.IsColonistPlayerControlled || item == null) yield break;
            yield return Command("RZ_Meteor_TakeOff", null, Drop);
        }

        public void Drop()
        {
            if (item != null)
            {
                Thing t = ThingMaker.MakeThing(item);
                CompMeteor c = t.TryGetComp<CompMeteor>();
                if (c != null) { c.owner = owner; c.charges = charges; }
                if (pawn.MapHeld != null) GenPlace.TryPlaceThing(t, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near);
                else pawn.inventory?.innerContainer.TryAdd(t);
            }
            item = null;
            pawn.health.RemoveHediff(this);
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            WitchFactorComponent.Instance?.Defer(() => { if (pawn.health.hediffSet.hediffs.Contains(this)) Drop(); });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref item, "item");
            Scribe_References.Look(ref owner, "owner");
            Scribe_Values.Look(ref charges, "charges", -1);
        }
    }

    // ───────────────────────── Conversation Mirror ─────────────────────────

    /// <summary>Talk to anyone holding the other mirror: every faction you know how to reach, from wherever you are.</summary>
    public class Hediff_Mirror : Hediff_WornMeteor
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (!pawn.IsColonistPlayerControlled) yield break;
            Command_Action call = Command("RZ_Mirror_Call", null, () =>
            {
                var opts = new List<FloatMenuOption>();
                foreach (Faction f in Find.FactionManager.AllFactionsVisibleInViewOrder.Where(f => !f.IsPlayer && !f.Hidden && !f.defeated && !f.temporary && f.def.humanlikeFaction))
                {
                    Faction fac = f;
                    opts.Add(new FloatMenuOption(fac.Name + " (" + fac.PlayerRelationKind.GetLabelCap() + ")", () => fac.TryOpenComms(pawn), fac.def.FactionIcon, fac.Color));
                }
                if (opts.Count == 0) opts.Add(new FloatMenuOption("RZ_Mirror_NoOne".Translate(), null));
                Find.WindowStack.Add(new FloatMenu(opts));
            });
            if (pawn.WorkTagIsDisabled(WorkTags.Social)) call.Disable("RZ_Mirror_CantTalk".Translate(pawn.Named("PAWN")));
            yield return call;
        }
    }

    // ───────────────────────── Beast Protection Bracelet ─────────────────────────

    /// <summary>
    /// Made long ago, out of pity, to protect people who couldn't protect themselves. When its owner is in danger it
    /// turns them into a beast: a flood of mana, far stronger, and no reason left. It's tuned to its first owner's Gate.
    /// </summary>
    public class Hediff_BeastBracelet : Hediff_WornMeteor
    {
        public int nextAllowed;

        public override void Notify_PawnPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.Notify_PawnPostApplyDamage(dinfo, totalDamageDealt);
            if (dinfo.Instigator is Pawn foe && foe.HostileTo(pawn) && (pawn.Downed || Witchbeasts.Health(pawn) < 0.65f)) TryTransform();
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            // Even unconscious, it senses the danger.
            if (pawn.IsHashIntervalTick(120, delta) && pawn.Downed && Meteors.HostilesNear(pawn, 12f)) TryTransform();
        }

        private void TryTransform()
        {
            if (Find.TickManager.TicksGame < nextAllowed || pawn.Dead || pawn.health.hediffSet.HasHediff(RZ_MeteorDefOf.RZ_BeastForm)) return;
            nextAllowed = Find.TickManager.TicksGame + 30000;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p.Dead) return;
                foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList()) inj.Heal(inj.Severity * 0.5f);
                Need_Mana need = ManaUtility.GateOf(p)?.Need;
                if (need != null) need.CurLevel = need.MaxLevel;
                p.health.AddHediff(RZ_MeteorDefOf.RZ_BeastForm);
                if (p.Spawned) SpellFx.Burst(p.DrawPos, p.Map, new Color(0.7f, 0.45f, 0.2f), 6, 0.6f, 1.6f);
                Messages.Message("RZ_Bracelet_Transform".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextAllowed, "nextAllowed");
        }
    }

    /// <summary>The beast form: strong and fast, and no longer anyone you can give orders to.</summary>
    public class Hediff_BeastForm : HediffWithComps
    {
        private int calmSince = -1;
        private bool over;

        public override bool ShouldRemove => over || base.ShouldRemove;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (over || !pawn.IsHashIntervalTick(30, delta) || !pawn.Spawned) return;
            bool fighting = Meteors.Puppet(pawn, null, 45f);
            int now = Find.TickManager.TicksGame;
            if (fighting) { calmSince = -1; return; }
            if (calmSince < 0) calmSince = now;
            if (now - calmSince > 900 || ageTicks > 60000)
            {
                over = true;
                Pawn p = pawn;
                WitchFactorComponent.Instance?.Defer(() => { if (!p.Dead) p.health.AddHediff(RZ_MeteorDefOf.RZ_BeastSpent); });
                Messages.Message("RZ_Bracelet_Calm".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref calmSince, "calmSince", -1);
        }
    }

    // ───────────────────────── Fireball-spewing ring ─────────────────────────

    public class CompProperties_RingFire : CompProperties_AbilityEffect
    {
        public ThingDef projectile;
        public CompProperties_RingFire() => compClass = typeof(CompAbilityEffect_RingFire);
    }

    /// <summary>The ring holds a limited store of fire. Each shot spends one; when it's empty the jewel goes dark for good.</summary>
    public class CompAbilityEffect_RingFire : CompAbilityEffect
    {
        public new CompProperties_RingFire Props => (CompProperties_RingFire)props;
        private Hediff_WornMeteor Ring => parent.pawn.health.hediffSet.hediffs.OfType<Hediff_WornMeteor>().FirstOrDefault(h => h.item?.defName == "RZ_FireRing");

        public override bool GizmoDisabled(out string reason)
        {
            Hediff_WornMeteor r = Ring;
            if (r == null || r.charges == 0) { reason = "RZ_Ring_Empty".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Hediff_WornMeteor r = Ring;
            if (!c.Spawned || r == null || r.charges == 0) return;
            var p = (Projectile)GenSpawn.Spawn(Props.projectile, c.Position, c.Map);
            p.Launch(c, c.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, null, null);
            if (r.charges > 0 && --r.charges == 0)
            {
                Messages.Message("RZ_Ring_Spent".Translate(c.Named("PAWN")), c, MessageTypeDefOf.NeutralEvent);
                WitchFactorComponent.Instance?.Defer(() => { if (c.health.hediffSet.hediffs.Contains(r)) c.health.RemoveHediff(r); });
            }
        }
    }

    // ───────────────────────── Amplifying tube ─────────────────────────

    public class Hediff_Tube : Hediff_WornMeteor
    {
        public int nextUse;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (!pawn.IsColonistPlayerControlled) yield break;
            Command_Action amp = Command("RZ_Tube_Prime", null, () =>
            {
                pawn.health.AddHediff(RZ_MeteorDefOf.RZ_TubePrimed);
                nextUse = Find.TickManager.TicksGame + 60000;
            });
            if (ManaUtility.GateOf(pawn) == null) amp.Disable("RZ_NoGate".Translate());
            else if (pawn.health.hediffSet.HasHediff(RZ_MeteorDefOf.RZ_TubePrimed)) amp.Disable("RZ_Tube_Already".Translate());
            else if (Find.TickManager.TicksGame < nextUse) amp.Disable("RZ_Meteor_Recharging".Translate((nextUse - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
            yield return amp;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextUse, "nextUse");
        }
    }

    /// <summary>The spell being cast right now is going through the tube.</summary>
    public static class SpellAmp
    {
        private static Pawn caster;
        private static int tick = -1;
        public const float Factor = 5f;

        public static bool TryConsume(Pawn p)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_MeteorDefOf.RZ_TubePrimed);
            if (h == null) return false;
            p.health.RemoveHediff(h);
            caster = p;
            tick = Find.TickManager.TicksGame;
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Tube_Amplified".Translate(), new Color(1f, 0.85f, 0.5f), 2f);
            return true;
        }

        public static float For(Pawn p) => p == caster && Find.TickManager.TicksGame == tick ? Factor : 1f;
    }

    // ───────────────────────── Collar of Subservience ─────────────────────────

    public class CompTargetable_Collar : CompTargetable_SinglePawn
    {
        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
        {
            Pawn p = target.Pawn;
            if (p == null || !p.RaceProps.Humanlike || p.health.hediffSet.HasHediff(RZ_MeteorDefOf.RZ_Collared)) return false;
            if (!p.IsPrisonerOfColony && !p.IsSlaveOfColony && !p.Downed)
            {
                if (showMessages) Messages.Message("RZ_Collar_Invalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.ValidateTarget(target, showMessages);
        }
    }

    public class CompTargetEffect_Collar : CompTargetEffect
    {
        public override void DoEffectOn(Pawn user, Thing target)
        {
            if (!(target is Pawn p)) return;
            var h = (Hediff_Collared)HediffMaker.MakeHediff(RZ_MeteorDefOf.RZ_Collared, p);
            h.controller = user;
            p.health.AddHediff(h);
            Messages.Message("RZ_Collar_On".Translate(p.Named("PAWN"), user.Named("USER")), p, MessageTypeDefOf.NeutralEvent);
        }
    }

    /// <summary>
    /// The collar is bound to its controller's Gate. It keeps the wearer sluggish, dulls their powers (no Divine
    /// Protections, and spells cost half again as much), stops prisoners joining a break and keeps slaves cowed.
    /// The controller can shock and scald them with it.
    /// </summary>
    public class Hediff_Collared : HediffWithComps
    {
        public Pawn controller;
        private int nextShock;

        public override string LabelInBrackets => controller?.LabelShort;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            Need n = pawn.needs?.AllNeeds?.FirstOrDefault(x => x.def.defName == "Suppression");
            if (n != null && n.CurLevel < 0.6f) n.CurLevel = 0.6f;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos() ?? Enumerable.Empty<Gizmo>()) yield return g;
            if (!(pawn.IsColonist || pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony || (controller != null && controller.Faction == Faction.OfPlayer))) yield break;
            var shock = new Command_Action
            {
                defaultLabel = "RZ_Collar_Shock".Translate(),
                defaultDesc = "RZ_Collar_ShockDesc".Translate(),
                icon = RZ_MeteorDefOf.RZ_SubservienceCollar.uiIcon,
                action = Shock,
            };
            if (controller == null || controller.Dead) shock.Disable("RZ_Collar_NoController".Translate());
            else if (Find.TickManager.TicksGame < nextShock) shock.Disable("RZ_Meteor_Recharging".Translate((nextShock - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
            yield return shock;
            yield return new Command_Action
            {
                defaultLabel = "RZ_Collar_Remove".Translate(),
                defaultDesc = "RZ_Collar_RemoveDesc".Translate(),
                icon = RZ_MeteorDefOf.RZ_SubservienceCollar.uiIcon,
                action = () =>
                {
                    Thing t = ThingMaker.MakeThing(RZ_MeteorDefOf.RZ_SubservienceCollar);
                    if (pawn.MapHeld != null) GenPlace.TryPlaceThing(t, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near);
                    pawn.health.RemoveHediff(this);
                },
            };
        }

        private void Shock()
        {
            nextShock = Find.TickManager.TicksGame + 2500;
            pawn.MentalState?.RecoverFromState();
            pawn.stances?.stunner?.StunFor(240, controller, true, true, false);
            pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 3f, 0f, -1f, controller, pawn.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def.defName == "Neck")));
            Need n = pawn.needs?.AllNeeds?.FirstOrDefault(x => x.def.defName == "Suppression");
            if (n != null) n.CurLevel = Mathf.Min(1f, n.CurLevel + 0.3f);
            if (pawn.Spawned) FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref controller, "controller");
            Scribe_Values.Look(ref nextShock, "nextShock");
        }
    }

    /// <summary>Prisoners don't always get their health entries' buttons; make sure a collared one shows the collar's.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_CollarGizmos
    {
        private static string ShockLabel;

        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            bool seen = false;
            string shock = ShockLabel ??= "RZ_Collar_Shock".Translate();
            foreach (Gizmo g in __result)
            {
                if (g is Command c && c.defaultLabel == shock) seen = true;
                yield return g;
            }
            if (seen || !__instance.IsPrisonerOfColony) yield break;
            Hediff_Collared h = __instance.health?.hediffSet?.GetFirstHediff<Hediff_Collared>();
            if (h == null) yield break;
            foreach (Gizmo g in h.GetGizmos()) yield return g;
        }
    }

    [HarmonyPatch(typeof(PrisonBreakUtility), nameof(PrisonBreakUtility.CanParticipateInPrisonBreak))]
    public static class Patch_CollarPrisonBreak
    {
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result && pawn?.health?.hediffSet?.HasHediff(RZ_MeteorDefOf.RZ_Collared) == true) __result = false;
        }
    }

    // ───────────────────────── Worn meteors (apparel) ─────────────────────────

    public class CompProperties_VoidGarb : CompProperties
    {
        public int shadows = 3;
        public int durationTicks = 30000;
        public int cooldownTicks = 60000;
        public CompProperties_VoidGarb() => compClass = typeof(CompVoidGarb);
    }

    /// <summary>
    /// The Void Garb draws shadowy figures out of the wearer's hair. They fight for the wearer, and the wearer feels
    /// everything they feel: every wound is a little of their own, and a shadow dying hits hard. Enough of that
    /// recoil kills. Tearing the garb ends it all at once.
    /// </summary>
    public class CompVoidGarb : ThingComp
    {
        public CompProperties_VoidGarb Props => (CompProperties_VoidGarb)props;
        private int nextUse;
        private Pawn Wearer => (parent as Apparel)?.Wearer;

        public List<Pawn> Shadows(Pawn owner) => owner.Map?.mapPawns.AllPawnsSpawned
            .Where(p => p.health.hediffSet.GetFirstHediff<Hediff_ShadowFigure>()?.owner == owner).ToList() ?? new List<Pawn>();

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetWornGizmosExtra()) yield return g;
            Pawn w = Wearer;
            if (w == null || !w.IsColonistPlayerControlled) yield break;
            List<Pawn> mine = Shadows(w);
            var weave = new Command_Action
            {
                defaultLabel = "RZ_Garb_Weave".Translate(),
                defaultDesc = "RZ_Garb_WeaveDesc".Translate(Props.shadows),
                icon = parent.def.uiIcon,
                action = () => Weave(w),
            };
            if (mine.Count > 0) weave.Disable("RZ_Garb_Already".Translate());
            else if (Find.TickManager.TicksGame < nextUse) weave.Disable("RZ_Meteor_Recharging".Translate((nextUse - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
            yield return weave;
            if (mine.Count > 0)
                yield return new Command_Action
                {
                    defaultLabel = "RZ_Garb_Dismiss".Translate(),
                    defaultDesc = "RZ_Garb_DismissDesc".Translate(),
                    icon = parent.def.uiIcon,
                    action = () => { foreach (Pawn s in mine) Hediff_ShadowFigure.Vanish(s); },
                };
            yield return new Command_Action
            {
                defaultLabel = "RZ_Garb_Tear".Translate(),
                defaultDesc = "RZ_Garb_TearDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_Garb_TearConfirm".Translate(), () =>
                {
                    foreach (Pawn s in Shadows(w)) Hediff_ShadowFigure.Vanish(s);
                    parent.Destroy();
                    Messages.Message("RZ_Garb_Torn".Translate(w.Named("PAWN")), w, MessageTypeDefOf.NeutralEvent);
                }, true)),
            };
        }

        private void Weave(Pawn w)
        {
            if (!w.Spawned) return;
            nextUse = Find.TickManager.TicksGame + Props.cooldownTicks;
            for (int i = 0; i < Props.shadows; i++)
            {
                Pawn s = PawnGenerator.GeneratePawn(RZ_MeteorDefOf.RZ_ShadowFigure_Kind, w.Faction);
                s.Name = new NameSingle("RZ_Garb_ShadowName".Translate(w.LabelShort).ToString());
                IntVec3 at = CellFinder.RandomClosewalkCellNear(w.Position, w.Map, 2);
                GenSpawn.Spawn(s, at, w.Map);
                var h = (Hediff_ShadowFigure)HediffMaker.MakeHediff(RZ_MeteorDefOf.RZ_ShadowFigure, s);
                h.owner = w;
                h.garb = parent;
                h.expires = Find.TickManager.TicksGame + Props.durationTicks;
                s.health.AddHediff(h);
                SpellFx.Burst(s.DrawPos, w.Map, new Color(0.15f, 0.1f, 0.2f), 3, 0.4f, 1.4f);
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextUse, "nextUse");
        }
    }

    public class Hediff_ShadowFigure : HediffWithComps
    {
        public Pawn owner;
        public Thing garb;
        public int expires;
        private bool gone;

        public static void Vanish(Pawn s)
        {
            var h = s.health.hediffSet.GetFirstHediff<Hediff_ShadowFigure>();
            if (h != null) h.gone = true;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (s.Destroyed) return;
                if (s.Spawned) SpellFx.Burst(s.DrawPos, s.Map, new Color(0.15f, 0.1f, 0.2f), 3, 0.4f, 1.2f);
                s.Destroy(DestroyMode.Vanish);
            });
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (gone || !pawn.IsHashIntervalTick(45, delta) || !pawn.Spawned) return;
            bool garbOk = garb != null && !garb.Destroyed && (garb as Apparel)?.Wearer == owner;
            if (owner == null || owner.Dead || !garbOk || owner.MapHeld != pawn.Map || Find.TickManager.TicksGame > expires) { Vanish(pawn); return; }
            Meteors.Puppet(pawn, owner, 30f);
        }

        private void Recoil(float amount)
        {
            if (owner == null || owner.Dead || gone) return;
            Hediff r = owner.health.hediffSet.GetFirstHediffOfDef(RZ_MeteorDefOf.RZ_ShadowRecoil) ?? owner.health.AddHediff(RZ_MeteorDefOf.RZ_ShadowRecoil);
            r.Severity += amount;
        }

        public override void Notify_PawnPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.Notify_PawnPostApplyDamage(dinfo, totalDamageDealt);
            Recoil(totalDamageDealt / 160f);
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Recoil(0.3f);
            if (owner != null && !owner.Dead && PawnUtility.ShouldSendNotificationAbout(owner))
                Messages.Message("RZ_Garb_ShadowDied".Translate(owner.Named("PAWN")), owner, MessageTypeDefOf.NegativeHealthEvent);
            gone = true;
            Pawn me = pawn;
            WitchFactorComponent.Instance?.Defer(() => me.Corpse?.Destroy(DestroyMode.Vanish));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref owner, "owner");
            Scribe_References.Look(ref garb, "garb");
            Scribe_Values.Look(ref expires, "expires");
            Scribe_Values.Look(ref gone, "gone");
        }
    }

    public class CompProperties_ConcealCloak : CompProperties
    {
        public int cooldownTicks = 30000;
        public CompProperties_ConcealCloak() => compClass = typeof(CompConcealCloak);
    }

    /// <summary>The Cloak of Concealment tricks the eye. It can't hide sound, smell or footsteps: anyone hostile who gets close enough notices.</summary>
    public class CompConcealCloak : ThingComp
    {
        public CompProperties_ConcealCloak Props => (CompProperties_ConcealCloak)props;
        private int nextUse;

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetWornGizmosExtra()) yield return g;
            Pawn w = (parent as Apparel)?.Wearer;
            if (w == null || !w.IsColonistPlayerControlled) yield break;
            var c = new Command_Action
            {
                defaultLabel = "RZ_Cloak_Conceal".Translate(),
                defaultDesc = "RZ_Cloak_ConcealDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () =>
                {
                    nextUse = Find.TickManager.TicksGame + Props.cooldownTicks;
                    var h = (Hediff_CloakConcealed)HediffMaker.MakeHediff(RZ_MeteorDefOf.RZ_CloakConcealed, w);
                    h.cloak = parent;
                    w.health.AddHediff(h);
                },
            };
            if (w.health.hediffSet.HasHediff(RZ_MeteorDefOf.RZ_CloakConcealed)) c.Disable("RZ_Cloak_Already".Translate());
            else if (Find.TickManager.TicksGame < nextUse) c.Disable("RZ_Meteor_Recharging".Translate((nextUse - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
            yield return c;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextUse, "nextUse");
        }
    }

    public class Hediff_CloakConcealed : HediffWithComps
    {
        public Thing cloak;
        private int startTick = -1;
        private bool broken;

        public override bool ShouldRemove => broken || base.ShouldRemove;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            startTick = Find.TickManager.TicksGame;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (broken || !pawn.IsHashIntervalTick(30, delta) || !pawn.Spawned) return;
            string why = null;
            if (cloak == null || cloak.Destroyed || (cloak as Apparel)?.Wearer != pawn) why = "RZ_Cloak_Off";
            else if (pawn.mindState != null && pawn.mindState.lastAttackTargetTick > startTick) why = "RZ_Cloak_Attacked";
            else if (Meteors.HostilesNear(pawn, 2.9f)) why = "RZ_Cloak_Heard";
            if (why == null) return;
            broken = true;
            if (PawnUtility.ShouldSendNotificationAbout(pawn)) Messages.Message(why.Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref cloak, "cloak");
            Scribe_Values.Look(ref startTick, "startTick", -1);
        }
    }

    // ───────────────────────── Star Staff ─────────────────────────

    public class CompProperties_StarBeam : CompProperties_AbilityEffect
    {
        public float mana = 0.6f;
        public float length = 34f;
        public float damage = 55f;
        public float buildingDamage = 900f;
        public CompProperties_StarBeam() => compClass = typeof(CompAbilityEffect_StarBeam);
    }

    /// <summary>
    /// Shario's starlight, for anyone who can feed the staff mana. A straight beam that mows down everything in its
    /// path, blasts holes through walls and leaves scalding steam behind. Without a caster's Gate it burns Od instead.
    /// </summary>
    public class CompAbilityEffect_StarBeam : CompAbilityEffect
    {
        public new CompProperties_StarBeam Props => (CompProperties_StarBeam)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Pawn c = parent.pawn;
            if (!c.Spawned) return;
            GenDraw.DrawLineBetween(c.DrawPos, End(c, target.Cell).ToVector3Shifted(), SimpleColor.White);
        }

        private IntVec3 End(Pawn c, IntVec3 target)
        {
            Vector3 dir = (target - c.Position).ToVector3();
            if (dir.sqrMagnitude < 0.01f) dir = c.Rotation.FacingCell.ToVector3();
            Vector3 end = c.Position.ToVector3Shifted() + dir.normalized * Props.length;
            return end.ToIntVec3().ClampInsideMap(c.Map);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Meteors.PayMana(c, Props.mana);
            IntVec3 end = End(c, target.Cell);
            StarBeams.Add(map, c.DrawPos, end.ToVector3Shifted());
            var hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(c.Position, end))
            {
                if (!cell.InBounds(map) || cell == c.Position) continue;
                foreach (IntVec3 side in new[] { cell }.Concat(GenAdj.CardinalDirections.Select(d => cell + d)).Where(x => x.InBounds(map)))
                    foreach (Thing t in side.GetThingList(map).ToList())
                    {
                        if (t == c || !hit.Add(t) || t.Destroyed) continue;
                        if (t is Pawn p)
                        {
                            if (side != cell && Rand.Chance(0.6f)) continue;   // the edge of the beam
                            p.TakeDamage(new DamageInfo(DamageDefOf.Burn, Props.damage, 1f, -1f, c));
                            if (!p.Dead) p.health.AddHediff(RZ_MeteorDefOf.RZ_Scalded);
                        }
                        else if (side == cell && (t is Building || t is Plant)) t.TakeDamage(new DamageInfo(DamageDefOf.Bomb, Props.buildingDamage, 1f, -1f, c));
                        else if (side == cell && t.def.category == ThingCategory.Item && t.def.useHitPoints) t.TakeDamage(new DamageInfo(DamageDefOf.Burn, 40f, 1f, -1f, c));
                    }
                if (Rand.Chance(0.45f)) FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, Rand.Range(1.2f, 2.2f));
                if (Rand.Chance(0.3f)) FleckMaker.ThrowHeatGlow(cell, map, 1.5f);
            }
        }

        public override string ExtraTooltipPart() => "RZ_Staff_Cost".Translate(Props.mana.ToString("0.00"));
    }

    /// <summary>Draws the Star Staff's beam for a moment after it fires.</summary>
    public class StarBeams : MapComponent
    {
        private struct Beam { public Vector3 a, b; public int end; }
        private const int Life = 50;
        private readonly List<Beam> beams = new List<Beam>();
        private static Material mat;
        private static MaterialPropertyBlock mpb;

        public StarBeams(Map map) : base(map) { }

        public static void Add(Map map, Vector3 a, Vector3 b) =>
            map.GetComponent<StarBeams>()?.beams.Add(new Beam { a = a, b = b, end = Find.TickManager.TicksGame + Life });

        public override void MapComponentUpdate()
        {
            if (beams.Count == 0 || Find.CurrentMap != map || WorldRendererUtility.WorldSelected) return;
            mat ??= MaterialPool.MatFrom("ReZero/Effects/StarBeam", ShaderDatabase.MoteGlow);
            mpb ??= new MaterialPropertyBlock();
            int now = Find.TickManager.TicksGame;
            beams.RemoveAll(x => x.end < now);
            float y = AltitudeLayer.MoteOverhead.AltitudeFor();
            foreach (Beam bm in beams)
            {
                float f = Mathf.Clamp01((bm.end - now) / (float)Life);
                Vector3 a = bm.a, b = bm.b;
                a.y = b.y = y;
                Vector3 mid = (a + b) * 0.5f;
                float len = (b - a).MagnitudeHorizontal();
                float width = 0.6f + 1.4f * f;
                mpb.SetColor(ShaderPropertyIDs.Color, new Color(1f, 0.96f, 0.85f, f));
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(mid, Quaternion.AngleAxis((b - a).AngleFlat(), Vector3.up), new Vector3(width, 1f, len)), mat, 0, null, 0, mpb);
            }
        }
    }

    // ───────────────────────── Broadcast meteor ─────────────────────────

    public class CompProperties_Broadcast : CompProperties
    {
        public CompProperties_Broadcast() => compClass = typeof(CompBroadcast);
    }

    /// <summary>A pipe organ that carries a voice across the whole map, and beyond. Runs on magic stones.</summary>
    public class CompBroadcast : ThingComp
    {
        private int nextRally, nextCalm, nextAid;
        private CompRefuelable Fuel => parent.GetComp<CompRefuelable>();

        private Command_Action Cmd(string key, int stones, int n, System.Action act)
        {
            int now = Find.TickManager.TicksGame;
            var cmd = new Command_Action
            {
                defaultLabel = key.Translate(),
                defaultDesc = (key + "Desc").Translate(stones),
                icon = parent.def.uiIcon,
            };
            CompBroadcast me = this;
            cmd.action = () => { me.Fuel?.ConsumeFuel(stones); act(); };
            if ((Fuel?.Fuel ?? 0f) < stones) cmd.Disable("RZ_Broadcast_NoStones".Translate(stones));
            else if (now < n) cmd.Disable("RZ_Meteor_Recharging".Translate((n - now).ToStringTicksToPeriod()));
            return cmd;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;
            if (parent.Faction != Faction.OfPlayer) yield break;
            Map map = parent.Map;
            yield return Cmd("RZ_Broadcast_Rally", 1, nextRally, () =>
            {
                nextRally = Find.TickManager.TicksGame + 30000;
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) p.health.AddHediff(RZ_MeteorDefOf.RZ_Rallied);
                Messages.Message("RZ_Broadcast_Rallied".Translate(), parent, MessageTypeDefOf.PositiveEvent);
            });
            yield return Cmd("RZ_Broadcast_Calm", 1, nextCalm, () =>
            {
                nextCalm = Find.TickManager.TicksGame + 30000;
                int n = 0;
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
                    if (p.MentalState != null && !p.InAggroMentalState) { p.MentalState.RecoverFromState(); n++; }
                Messages.Message("RZ_Broadcast_Calmed".Translate(n), parent, MessageTypeDefOf.PositiveEvent);
            });
            yield return Cmd("RZ_Broadcast_Aid", 3, nextAid, () =>
            {
                Faction ally = Find.FactionManager.RandomAlliedFaction(false, false, false, TechLevel.Undefined);
                if (ally == null)
                {
                    Messages.Message("RZ_Broadcast_NoAlly".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                    Fuel?.Refuel(3f);
                    return;
                }
                nextAid = Find.TickManager.TicksGame + 600000;
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
                parms.faction = ally;
                parms.points = Mathf.Max(parms.points, 400f);
                parms.raidStrategy = RaidStrategyDefOf.ImmediateAttackFriendly;
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                parms.forced = true;
                IncidentDefOf.RaidFriendly.Worker.TryExecute(parms);
            });
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextRally, "nextRally");
            Scribe_Values.Look(ref nextCalm, "nextCalm");
            Scribe_Values.Look(ref nextAid, "nextAid");
        }
    }

    // ───────────────────────── Protective meteor ─────────────────────────

    /// <summary>Walls, doors and floor of a room holding a protective meteor shrug off almost anything, even dragon fire. Fires there go out.</summary>
    public class ProtectedRooms : MapComponent
    {
        private readonly HashSet<IntVec3> cells = new HashSet<IntVec3>();
        private int nextScan;

        public ProtectedRooms(Map map) : base(map) { }

        public static bool Protects(Thing t) => t.Spawned && t.Map.GetComponent<ProtectedRooms>()?.cells.Contains(t.Position) == true;

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame < nextScan) return;
            nextScan = Find.TickManager.TicksGame + 250;
            cells.Clear();
            foreach (Thing m in map.listerThings.ThingsOfDef(RZ_MeteorDefOf.RZ_ProtectiveMeteor))
            {
                Room r = m.GetRoom();
                if (r == null || r.PsychologicallyOutdoors) continue;
                foreach (IntVec3 c in r.Cells) cells.Add(c);
                foreach (IntVec3 c in r.BorderCells) cells.Add(c);
            }
            if (cells.Count == 0) return;
            foreach (Thing f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList())
                if (cells.Contains(f.Position)) f.Destroy();
        }

        public static void Adjust(Building b, ref DamageInfo dinfo)
        {
            if (!Protects(b)) return;
            bool fire = dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn;
            dinfo.SetAmount(fire ? 0f : dinfo.Amount * 0.1f);
        }
    }

    // ───────────────────────── Cup, pearl, magic stone ─────────────────────────

    /// <summary>Pour alcohol through the dull silver cup and it comes out as a painkiller. The rumour that it cures anything is false.</summary>
    public class CompUseEffect_Cup : CompUseEffect
    {
        private static bool Alcohol(ThingDef d) => d.IsIngestible && d.GetCompProperties<CompProperties_Drug>()?.chemical?.defName == "Alcohol";

        private Thing FindDrink(Pawn p) =>
            p.inventory?.innerContainer.FirstOrDefault(t => Alcohol(t.def)) ??
            GenRadial.RadialDistinctThingsAround(parent.PositionHeld, parent.MapHeld, 12f, true).FirstOrDefault(t => Alcohol(t.def) && !t.IsForbidden(p));

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (parent.MapHeld == null || FindDrink(p) == null) return "RZ_Cup_NoDrink".Translate();
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Thing drink = FindDrink(usedBy);
            if (drink == null) return;
            drink.SplitOff(1).Destroy();
            usedBy.health.AddHediff(RZ_MeteorDefOf.RZ_CupDraught);
            bool sick = usedBy.health.hediffSet.hediffs.Any(h => h.def.makesSickThought && !(h is Hediff_Injury));
            Messages.Message((sick ? "RZ_Cup_NoCure" : "RZ_Cup_Drunk").Translate(usedBy.Named("PAWN")), usedBy, MessageTypeDefOf.NeutralEvent);
        }
    }

    public class CompTargetable_Pearl : CompTargetable_SinglePawn
    {
        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true) =>
            target.Pawn != null && target.Pawn.RaceProps.Humanlike && base.ValidateTarget(target, showMessages);
    }

    /// <summary>The pearl takes the colour of the magic in whoever it's placed on. A caster who learns their affinity this way practises better.</summary>
    public class CompTargetEffect_Pearl : CompTargetEffect
    {
        public override void DoEffectOn(Pawn user, Thing target)
        {
            if (!(target is Pawn p)) return;
            if (!ManaUtility.HasRolled(p)) ManaUtility.Roll(p);
            Hediff_Gate g = ManaUtility.GateOf(p);
            Color col;
            string text;
            if (ShaulaUtility.IsShaula(p)) { col = new Color(0.6f, 0.08f, 0.1f); text = "RZ_Pearl_Beast".Translate(p.Named("PAWN")); }
            else if (g == null || g.broken) { col = new Color(0.85f, 0.85f, 0.8f); text = "RZ_Pearl_Dormant".Translate(p.Named("PAWN")); }
            else
            {
                col = ManaUtility.ColorOf(g.elements.FirstOrDefault());
                text = "RZ_Pearl_Caster".Translate(p.Named("PAWN"), string.Join(", ", g.elements.Select(ManaUtility.Label)), ManaUtility.AptitudeKeys[g.aptitude].Translate());
                if (!g.pearlRead)
                {
                    g.pearlRead = true;
                    foreach (ManaElement e in g.elements) g.practice[e] = g.Practice(e) + 150f;
                    g.RefreshSpells(true);
                    text += "\n\n" + "RZ_Pearl_Practice".Translate(p.Named("PAWN"));
                }
            }
            if (p.Spawned) SpellFx.Burst(p.DrawPos, p.Map, col, 4, 0.3f, 1f);
            Find.WindowStack.Add(new Dialog_MessageBox(text));
        }
    }

    public class CompUseEffect_MagicStone : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null || g.broken || g.Need == null) return "RZ_NoGate".Translate();
            if (g.Need.CurLevel >= g.Need.MaxLevel - 0.01f) return "RZ_Stone_Full".Translate();
            return base.CanBeUsedBy(p);
        }

        protected virtual float Amount => 0.5f;

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Need_Mana n = ManaUtility.GateOf(usedBy)?.Need;
            if (n != null) n.CurLevel = Mathf.Min(n.MaxLevel, n.CurLevel + Amount);
        }
    }

    /// <summary>A magic crystal: the purest kind of stone, a whole Gate's worth of mana and more.</summary>
    public class CompUseEffect_MagicCrystal : CompUseEffect_MagicStone
    {
        protected override float Amount => 3f;
    }

    // ───────────────────────── Where they come from ─────────────────────────

    public class StockGenerator_Meteors : StockGenerator
    {
        public bool exotic;

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null) => Generate().Where(t => t != null);

        private IEnumerable<Thing> Generate()
        {
            yield return Meteors.Stones(exotic ? Rand.RangeInclusive(6, 18) : Rand.RangeInclusive(10, 30));
            if (Rand.Chance(exotic ? 0.5f : 0.3f)) yield return ThingMaker.MakeThing(RZ_MeteorDefOf.RZ_ConversationMirror);
            if (exotic && Rand.Chance(RZMod.Settings.meteorTraderChance)) { Thing m = Meteors.Random(); if (m != null) yield return m; }
            // Lagmite and the rest of the trade in mana.
            if (!RZMod.Settings.manaTrade) yield break;
            if (Rand.Chance(exotic ? 0.6f : 0.25f)) yield return Make(RZ_ManaDepthDefOf.RZ_Glintstone, exotic ? Rand.RangeInclusive(1, 3) : 1);
            if (Rand.Chance(exotic ? 0.35f : 0.1f)) yield return Make(Def("RZ_MagicCrystal"), Rand.RangeInclusive(1, 2));
            if (Rand.Chance(exotic ? 0.3f : 0.5f)) yield return Make(Def("RZ_FireLagmite"), Rand.RangeInclusive(5, 15));
            if (Rand.Chance(0.35f)) yield return Make(Def("RZ_NightBanisher"), Rand.RangeInclusive(1, 3));
            if (!exotic && Rand.Chance(0.5f)) yield return Make(Def("RZ_BokkoFruit"), Rand.RangeInclusive(10, 30));
            if (exotic && Rand.Chance(0.2f)) yield return Make(Def("RZ_HexcelDrug"), Rand.RangeInclusive(2, 5));
        }

        private static ThingDef Def(string n) => DefDatabase<ThingDef>.GetNamedSilentFail(n);

        private static Thing Make(ThingDef d, int count)
        {
            if (d == null) return null;
            Thing t = ThingMaker.MakeThing(d);
            t.stackCount = Mathf.Min(count, d.stackLimit);
            return t;
        }

        private static readonly string[] Handled = { "RZ_Glintstone", "RZ_MagicCrystal", "RZ_FireLagmite", "RZ_NightBanisher", "RZ_BokkoFruit", "RZ_HexcelDrug" };

        public override bool HandlesThingDef(ThingDef d) => d == RZ_MeteorDefOf.RZ_MagicStone || Meteors.All.Contains(d) || System.Array.IndexOf(Handled, d.defName) >= 0;
    }

    [StaticConstructorOnStartup]
    public static class MeteorInjector
    {
        static MeteorInjector()
        {
            foreach (TraderKindDef t in DefDatabase<TraderKindDef>.AllDefsListForReading)
            {
                if (t.stockGenerators == null) continue;
                bool exotic = t.defName.IndexOf("Exotic", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool bulk = t.defName.IndexOf("BulkGoods", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!exotic && !bulk) continue;
                var gen = new StockGenerator_Meteors { exotic = exotic };
                gen.ResolveReferences(t);
                t.stockGenerators.Add(gen);
            }
        }
    }
}
