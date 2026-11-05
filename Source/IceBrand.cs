using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Ice Brand Arts: the technique Emilia and Subaru came up with. Weapons of ice conjured in an instant, as fragile
    // as ice and as quickly replaced; an armory of them strewn for allies; a cage of particles that turns into blades
    // (Icicle Line); soldiers of ice; wings to glide on. It takes a clear picture in the mind: the better the artist,
    // the finer the weapon. Mastered, the weapons freeze whoever they strike, so they can be taken alive.

    public static class IceBrand
    {
        public static readonly string[] Arts = { "RZ_IceBrand", "RZ_IceGift", "RZ_IceArmory", "RZ_IcicleLine", "RZ_IceSoldiers", "RZ_IceWings" };
        private static List<AbilityDef> arts;
        private static readonly SpellInfo Practice = new SpellInfo { element = ManaElement.Water, alsoElements = new List<ManaElement> { ManaElement.Fire } };

        public static IEnumerable<AbilityDef> ArtDefs => arts ??= Arts.Select(n => DefDatabase<AbilityDef>.GetNamedSilentFail(n)).Where(d => d != null).ToList();

        public static bool Knows(Pawn p) => RZMod.Settings.iceBrandArts && RZ_IceDefOf.RZ_IceBrandArts != null && p?.story?.traits?.HasTrait(RZ_IceDefOf.RZ_IceBrandArts) == true;

        /// <summary>Ice comes from water, or from fire drawing the heat out of the air.</summary>
        public static bool CanUse(Pawn p, out string why)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            why = null;
            if (g == null) why = "RZ_NoGate".Translate();
            else if (g.broken) why = "RZ_GateBroken".Translate().CapitalizeFirst();
            else if (!g.elements.Contains(ManaElement.Water) && !g.elements.Contains(ManaElement.Fire)) why = "RZ_IceNeedsElement".Translate();
            return why == null;
        }

        /// <summary>Practiced enough that the weapons freeze what they cut.</summary>
        public static bool Mastered(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            return g != null && (Mathf.Max(g.Practice(ManaElement.Water), g.Practice(ManaElement.Fire)) >= 1500f || (p.skills?.GetSkill(SkillDefOf.Artistic)?.Level ?? 0) >= 14);
        }

        public static void Pay(Pawn p, float mana, float xp)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            g?.Cast(Practice, mana, xp);
        }

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool knows = Knows(p);
            foreach (AbilityDef a in ArtDefs)
            {
                bool has = p.abilities.GetAbility(a, true) != null;
                if (knows && !has) p.abilities.GainAbility(a);
                else if (!knows && has) p.abilities.RemoveAbility(a);
            }
        }

        /// <summary>
        /// Somebody who casts ice, has the imagination of an artist and a lot of practice can come up with the technique
        /// on their own, the way Emilia did. A small chance each day.
        /// </summary>
        public static void MaybeInvent(Pawn p)
        {
            if (!RZMod.Settings.iceBrandArts || !RZMod.Settings.iceBrandInvent || Knows(p) || p.story?.traits == null || p.skills == null) return;
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null || g.broken || g.aptitude < 3) return;
            if (Mathf.Max(g.Practice(ManaElement.Water), g.Practice(ManaElement.Fire)) < 1200f || (p.skills.GetSkill(SkillDefOf.Artistic)?.Level ?? 0) < 8) return;
            if (!Rand.Chance(0.1f / 144f)) return;   // checked every ten seconds: about one in ten per day
            p.story.traits.GainTrait(new Trait(RZ_IceDefOf.RZ_IceBrandArts));
            Sync(p);
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_IceBrandInventedLabel".Translate(), "RZ_IceBrandInvented".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        public static QualityCategory QualityFor(Pawn p)
        {
            int art = p.skills?.GetSkill(SkillDefOf.Artistic)?.Level ?? 4;
            return art < 3 ? QualityCategory.Poor : art < 7 ? QualityCategory.Normal : art < 11 ? QualityCategory.Good : art < 15 ? QualityCategory.Excellent : art < 19 ? QualityCategory.Masterwork : QualityCategory.Legendary;
        }

        public static List<ThingDef> Weapons => DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.GetCompProperties<CompProperties_IceWeapon>() is CompProperties_IceWeapon c && !c.earth).ToList();

        public static ThingWithComps Make(Pawn by, ThingDef def, int uses = -1)
        {
            var w = (ThingWithComps)ThingMaker.MakeThing(def);
            CompIceWeapon ice = w.TryGetComp<CompIceWeapon>();
            bool earth = ice?.Props.earth == true;
            w.TryGetComp<CompQuality>()?.SetQuality(earth ? EarthBrand.QualityFor(by) : QualityFor(by), ArtGenerationContext.Colony);
            if (ice != null) { ice.conjurer = by; ice.freezing = !earth && Mastered(by); ice.maxUses = uses; }
            return w;
        }

        /// <summary>Hand a conjured weapon to someone else: theirs to use, but it's brittle in hands that didn't make it.</summary>
        public static void ArmOther(Pawn by, Pawn to, ThingDef def, int uses)
        {
            if (to?.equipment == null) return;
            ThingWithComps old = to.equipment.Primary;
            if (old != null)
            {
                if (old.TryGetComp<CompIceWeapon>() != null) to.equipment.DestroyEquipment(old);
                else if (to.inventory != null && !to.equipment.TryTransferEquipmentToContainer(old, to.inventory.innerContainer))
                    to.equipment.TryDropEquipment(old, out _, to.Position);
            }
            ThingWithComps w = Make(by, def, uses);
            to.equipment.AddEquipment(w);
            if (to.Spawned && FxManager.On)
            {
                bool earth = w.TryGetComp<CompIceWeapon>()?.Props.earth == true;
                FxManager.Add(to.Map, new FxBeam { from = by.DrawPos, to = to.DrawPos, col = earth ? EarthBrand.Stone : IceMagic.Ice, width = 0.08f, life = 0.35f, impact = false });
                FxManager.Add(to.Map, new FxBurst { at = FxAnchor.Of(to), col = earth ? EarthBrand.Stone : IceMagic.Ice, radius = 0.6f, sparks = 10 });
            }
        }

        /// <summary>Put a fresh ice weapon in their hands. Whatever they held goes into their pack; an old ice weapon just melts.</summary>
        public static void Arm(Pawn p, ThingDef def)
        {
            if (p.equipment == null) return;
            ThingWithComps old = p.equipment.Primary;
            if (old != null)
            {
                if (old.TryGetComp<CompIceWeapon>() != null) p.equipment.DestroyEquipment(old);
                else if (p.inventory != null && !p.equipment.TryTransferEquipmentToContainer(old, p.inventory.innerContainer))
                    p.equipment.TryDropEquipment(old, out _, p.Position);
            }
            p.equipment.AddEquipment(Make(p, def));
            if (p.Spawned && FxManager.On)
            {
                FxManager.Add(p.Map, new FxBurst { at = FxAnchor.Of(p), col = IceMagic.Ice, radius = 0.6f, sparks = 10, smoke = new Color(0.85f, 0.95f, 1f, 0.35f) });
            }
        }
    }

    public enum IceArt { Brand, Armory, IcicleLine, Soldiers, Wings, Gift }

    public class CompProperties_IceArt : CompProperties_AbilityEffect
    {
        public IceArt art;
        public float mana = 0.2f;
        public float xp = 10f;
        public float radius = 2.9f;
        public int count = 5;
        public int durationTicks = 600;
        public CompProperties_IceArt() => compClass = typeof(CompAbilityEffect_IceArt);
    }

    public class CompAbilityEffect_IceArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_IceArt Props => (CompProperties_IceArt)props;

        public bool AISkip => Props.art == IceArt.Wings || Props.art == IceArt.Armory;

        public override bool GizmoDisabled(out string reason)
        {
            if (!IceBrand.CanUse(parent.pawn, out reason)) return true;
            if (Props.art == IceArt.Soldiers && IceSoldiers.AtLimit(parent.pawn)) { reason = "RZ_IceSoldiersLimit".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            return "RZ_SpellCost".Translate((Props.mana * ManaMods.CostFactor(parent.pawn)).ToString("0.00"), (g?.Mana ?? 0f).ToString("0.00"));
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == IceArt.Armory) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
            else if (Props.art == IceArt.IcicleLine) GenDraw.DrawRadiusRing(target.Cell, LineRadius(target.Cell));
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (Props.art == IceArt.Wings && (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell)))
            {
                if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (Props.art == IceArt.Soldiers && (p.Map == null || !target.Cell.Standable(p.Map))) return false;
            if (Props.art == IceArt.Gift && (target.Pawn == null || target.Pawn == p || target.Pawn.Dead || target.Pawn.HostileTo(p) || target.Pawn.equipment == null || target.Pawn.WorkTagIsDisabled(WorkTags.Violent)))
            {
                if (throwMessages) Messages.Message("RZ_GiftNeedsAlly".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            if (Props.art != IceArt.Brand && Props.art != IceArt.Gift) IceBrand.Pay(c, Props.mana, Props.xp);
            switch (Props.art)
            {
                case IceArt.Brand: Brand(c, Props.mana, Props.xp); break;
                case IceArt.Armory: Armory(c, target.Cell); break;
                case IceArt.IcicleLine: Line(c, target.Cell); break;
                case IceArt.Soldiers: IceSoldiers.Summon(c, target.Cell); break;
                case IceArt.Wings: Wings(c, target); break;
                case IceArt.Gift: Gift(c, target.Pawn, IceBrand.Weapons, Props.mana, Props.xp, Props.count, (by, mana, xp) => IceBrand.Pay(by, mana, xp)); break;
            }
        }

        /// <summary>Conjure a weapon into an ally's hands. The player picks which; anyone else picks for themselves.</summary>
        public static void Gift(Pawn c, Pawn to, List<ThingDef> weapons, float mana, float xp, int uses, System.Action<Pawn, float, float> pay)
        {
            if (to == null || weapons.Count == 0) return;
            if (!c.IsColonistPlayerControlled)
            {
                pay(c, mana, xp);
                IceBrand.ArmOther(c, to, weapons.RandomElement(), uses);
                return;
            }
            Find.WindowStack.Add(new FloatMenu(weapons.Select(d => new FloatMenuOption(d.LabelCap, () =>
            {
                if (c.Dead || !c.Spawned || to.Dead || !to.Spawned) return;
                pay(c, mana, xp);
                IceBrand.ArmOther(c, to, d, uses);
            }, d)).ToList()));
        }

        /// <summary>Choose the weapon to picture (the mana is spent once it's chosen); others pick one themselves.</summary>
        private static void Brand(Pawn c, float mana, float xp)
        {
            List<ThingDef> weapons = IceBrand.Weapons;
            if (weapons.Count == 0) return;
            if (!c.IsColonistPlayerControlled)
            {
                IceBrand.Pay(c, mana, xp);
                IceBrand.Arm(c, weapons.RandomElement());
                return;
            }
            Find.WindowStack.Add(new FloatMenu(weapons.Select(d => new FloatMenuOption(d.LabelCap, () =>
            {
                if (c.Dead || !c.Spawned) return;
                IceBrand.Pay(c, mana, xp);
                IceBrand.Arm(c, d);
            }, d)).ToList()));
        }

        private void Armory(Pawn c, IntVec3 at)
        {
            List<ThingDef> weapons = IceBrand.Weapons;
            for (int i = 0; i < Props.count && weapons.Count > 0; i++)
            {
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(at, c.Map, Mathf.CeilToInt(Props.radius));
                ThingWithComps w = IceBrand.Make(c, weapons.RandomElement());
                GenPlace.TryPlaceThing(w, cell, c.Map, ThingPlaceMode.Near);
                if (FxManager.On) FxManager.Add(c.Map, new FxIcePillar { at = cell.ToVector3Shifted(), height = 1f, width = 0.35f, life = 0.8f, delay = i * 0.08f });
            }
        }

        /// <summary>Wide enough to hold every enemy near the target. The tighter it is drawn, the colder it gets.</summary>
        private float LineRadius(IntVec3 at)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return 2f;
            float r = 1.9f;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, c.Map, 4.9f, true).OfType<Pawn>())
                if (!p.Dead && p.HostileTo(c)) r = Mathf.Max(r, p.Position.DistanceTo(at) + 1.4f);
            return Mathf.Min(r, 6.4f);
        }

        private void Line(Pawn c, IntVec3 at)
        {
            float r = LineRadius(at);
            float power = Mathf.Clamp(Mathf.Pow(2.6f / r, 2f), 0.3f, 1.8f) * SpellAmp.For(c);
            IceFields.Of(c.Map)?.Add(IceFieldKind.IcicleLine, c, at, r, Props.durationTicks, power);
            if (FxManager.On) FxManager.Add(c.Map, new FxIcicleLine { at = at.ToVector3Shifted(), radius = r, life = Props.durationTicks / 60f });
        }

        private void Wings(Pawn c, LocalTargetInfo target)
        {
            JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
            if (FxManager.On && c.ParentHolder is Thing flyer && flyer.Spawned) FxManager.Add(flyer.Map, new FxIceWings { flyer = flyer });
        }
    }

    public class CompProperties_IceWeapon : CompProperties
    {
        public int uses = 12;          // swings before it shatters
        public int meltDays = 1;
        public bool earth;             // conjured stone (Earth Brand Arts) rather than ice
        public CompProperties_IceWeapon() => compClass = typeof(CompIceWeapon);
    }

    /// <summary>
    /// A conjured weapon of ice. It shatters after a dozen blows or so (the conjurer just makes another), melts away
    /// within a day, and faster lying in the warm. A master's weapons freeze what they hit.
    /// </summary>
    public class CompIceWeapon : ThingComp
    {
        public Pawn conjurer;
        public bool freezing;
        public int used;
        public int born = -1;
        public int maxUses = -1;

        public int Uses => maxUses > 0 ? maxUses : Props.uses;

        public CompProperties_IceWeapon Props => (CompProperties_IceWeapon)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (born < 0) born = Find.TickManager.TicksGame;
        }

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            if (born < 0) born = Find.TickManager.TicksGame;
        }

        public override void Notify_UsedWeapon(Pawn pawn)
        {
            base.Notify_UsedWeapon(pawn);
            if (++used < Uses) return;
            Shatter(pawn);
        }

        private void Shatter(Pawn holder)
        {
            ThingDef def = parent.def;
            Map map = holder?.MapHeld ?? parent.MapHeld;
            Vector3 at = holder?.DrawPos ?? parent.DrawPos;
            if (map != null && FxManager.On)
                FxManager.Add(map, Props.earth ? new FxBurst { at = at, col = EarthBrand.Stone, radius = 0.6f, sparks = 12, smoke = new Color(0.55f, 0.45f, 0.35f, 0.45f) }
                                               : new FxBurst { at = at, col = IceMagic.Ice, radius = 0.6f, sparks = 12, smoke = new Color(0.9f, 0.95f, 1f, 0.3f) });
            if (holder?.equipment != null && holder.equipment.Primary == parent) holder.equipment.DestroyEquipment((ThingWithComps)parent);
            else if (!parent.Destroyed) parent.Destroy();
            // Combat keeps flowing: the conjurer forms a new one on the spot, for a sliver of mana.
            if (Props.earth)
            {
                if (holder != null && holder == conjurer && !holder.Dead && EarthBrand.Knows(holder) && EarthBrand.CanUse(holder, out _))
                {
                    Hediff_Gate eg = ManaUtility.GateOf(holder);
                    if (eg != null && eg.Mana >= 0.05f) { EarthBrand.Pay(holder, 0.05f, 2f); EarthBrand.Arm(holder, def); }
                }
                return;
            }
            if (holder != null && holder == conjurer && !holder.Dead && IceBrand.Knows(holder) && IceBrand.CanUse(holder, out _))
            {
                Hediff_Gate g = ManaUtility.GateOf(holder);
                if (g != null && g.Mana >= 0.05f)
                {
                    IceBrand.Pay(holder, 0.05f, 2f);
                    IceBrand.Arm(holder, def);
                }
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (born < 0) { born = Find.TickManager.TicksGame; return; }
            int age = Find.TickManager.TicksGame - born;
            Pawn holder = (parent.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            // Out of the conjurer's hands it starts to go: within a day, sooner in the warm.
            bool kept = holder != null && holder == conjurer;
            float temp = parent.Spawned ? parent.AmbientTemperature : holder?.AmbientTemperature ?? 0f;
            if (!kept && !Props.earth && temp > 5f && parent.def.useHitPoints) parent.HitPoints -= Mathf.CeilToInt((temp - 5f) / 10f);
            if ((!kept && age > Props.meltDays * GenDate.TicksPerDay) || (parent.def.useHitPoints && parent.HitPoints <= 0))
            {
                if (holder?.equipment != null && holder.equipment.Primary == parent) holder.equipment.DestroyEquipment((ThingWithComps)parent);
                else if (!parent.Destroyed) parent.Destroy();
            }
        }

        public override string CompInspectStringExtra() =>
            (freezing ? "RZ_IceWeaponFreezing".Translate().ToString() + "\n" : "") + "RZ_IceWeaponUses".Translate(Mathf.Max(0, Uses - used)).ToString();

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref conjurer, "conjurer");
            Scribe_Values.Look(ref freezing, "freezing");
            Scribe_Values.Look(ref used, "used");
            Scribe_Values.Look(ref born, "born", -1);
            Scribe_Values.Look(ref maxUses, "maxUses", -1);
        }

        /// <summary>A hit from a freezing ice weapon: cold builds until the target freezes solid, down but alive.</summary>
        public static void OnHit(Pawn victim, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn by) || by.equipment?.Primary == null || dinfo.Weapon != by.equipment.Primary.def) return;
            CompIceWeapon ice = by.equipment.Primary.TryGetComp<CompIceWeapon>();
            if (ice == null) return;
            if (ice.Props.earth)
            {
                // Stone: heavy enough to knock the wind out of them now and then.
                if (Rand.Chance(0.15f) && !victim.Dead) victim.stances?.stunner?.StunFor(45, by, false, false, false);
                return;
            }
            IceMagic.Chill(victim, 0.05f);
            if (ice.freezing) IceMagic.Freeze(victim, 0.22f, by);
        }
    }
}
