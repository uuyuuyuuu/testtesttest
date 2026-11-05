using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Earth Brand Arts: Aldebaran's answer to Emilia's Ice Brand Arts (the name is Subaru's joke). Earth magic shaped
    // into things: a stone arm where flesh was lost, weapons, a mantle of plates, wings to glide on. And the plainer
    // side of earth magic, which works inside living things and borrows the strength of the ground underfoot: it can
    // make a field rich, or starve it bare.

    [DefOf]
    public static class RZ_EarthDefOf
    {
        public static TraitDef RZ_EarthBrandArts;
        public static HediffDef RZ_StoneArm;
        public static HediffDef RZ_StoneMantle;
        public static HediffDef RZ_EarthStarved;
        static RZ_EarthDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_EarthDefOf));
    }

    public static class EarthBrand
    {
        public static readonly Color Stone = new Color(0.66f, 0.55f, 0.4f);
        public static readonly string[] Arts = { "RZ_EarthBrand", "RZ_EarthGift", "RZ_StoneArm", "RZ_StoneMantle", "RZ_StoneWings" };
        private static List<AbilityDef> arts;
        private static readonly SpellInfo Practice = new SpellInfo { element = ManaElement.Earth };

        public static IEnumerable<AbilityDef> ArtDefs => arts ??= Arts.Select(n => DefDatabase<AbilityDef>.GetNamedSilentFail(n)).Where(d => d != null).ToList();

        public static bool Knows(Pawn p) => RZMod.Settings.earthBrandArts && RZ_EarthDefOf.RZ_EarthBrandArts != null && p?.story?.traits?.HasTrait(RZ_EarthDefOf.RZ_EarthBrandArts) == true;

        public static bool CanUse(Pawn p, out string why)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            why = null;
            if (g == null) why = "RZ_NoGate".Translate();
            else if (g.broken) why = "RZ_GateBroken".Translate().CapitalizeFirst();
            else if (!g.elements.Contains(ManaElement.Earth)) why = "RZ_EarthNeedsElement".Translate();
            return why == null;
        }

        public static void Pay(Pawn p, float mana, float xp) => ManaUtility.GateOf(p)?.Cast(Practice, mana, xp);

        public static QualityCategory QualityFor(Pawn p)
        {
            int s = p.skills?.GetSkill(SkillDefOf.Crafting)?.Level ?? 4;
            return s < 3 ? QualityCategory.Poor : s < 7 ? QualityCategory.Normal : s < 11 ? QualityCategory.Good : s < 15 ? QualityCategory.Excellent : s < 19 ? QualityCategory.Masterwork : QualityCategory.Legendary;
        }

        public static List<ThingDef> Weapons => DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.GetCompProperties<CompProperties_IceWeapon>()?.earth == true).ToList();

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
        /// Al's Domain and earth magic go together: whoever holds both works it out. Otherwise, an earth mage with a
        /// craftsman's hands and a lot of practice may come up with it on their own: a small chance each day.
        /// </summary>
        public static void MaybeInvent(Pawn p)
        {
            if (!RZMod.Settings.earthBrandArts || Knows(p) || p.story?.traits == null || p.skills == null) return;
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null || g.broken || !g.elements.Contains(ManaElement.Earth)) return;
            bool domain = RZ_ArsenalDefOf.RZ_Domain != null && p.story.traits.HasTrait(RZ_ArsenalDefOf.RZ_Domain);
            if (!domain)
            {
                if (!RZMod.Settings.iceBrandInvent || g.aptitude < 3 || g.Practice(ManaElement.Earth) < 1200f || (p.skills.GetSkill(SkillDefOf.Crafting)?.Level ?? 0) < 8) return;
                if (!Rand.Chance(0.1f / 144f)) return;
            }
            p.story.traits.GainTrait(new Trait(RZ_EarthDefOf.RZ_EarthBrandArts));
            Sync(p);
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_EarthBrandInventedLabel".Translate(), "RZ_EarthBrandInvented".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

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
            p.equipment.AddEquipment(IceBrand.Make(p, def));
            if (p.Spawned && FxManager.On)
                FxManager.Add(p.Map, new FxBurst { at = FxAnchor.Of(p), col = Stone, radius = 0.7f, sparks = 12, smoke = new Color(0.55f, 0.45f, 0.35f, 0.5f) });
        }

        /// <summary>The outermost missing piece of an arm: a shoulder, an arm or a hand (whatever the rest hangs from).</summary>
        public static BodyPartRecord MissingArm(Pawn p)
        {
            HediffSet set = p.health.hediffSet;
            foreach (Hediff_MissingPart m in set.hediffs.OfType<Hediff_MissingPart>())
            {
                BodyPartRecord part = m.Part;
                if (part == null || part.parent != null && set.PartIsMissing(part.parent)) continue;
                string n = part.def.defName;
                if (n == "Shoulder" || n == "Arm" || n == "Hand" || n == "Clavicle" || n == "Humerus" || n == "Radius") return part;
                if (part.def.tags != null && (part.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore) || part.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment))) return part;
            }
            return null;
        }
    }

    public enum EarthArt { Brand, Gift, Arm, Mantle, Wings, Fertile, Starve }

    public class CompProperties_EarthArt : CompProperties_AbilityEffect
    {
        public EarthArt art;
        public float mana = 0.2f;
        public float xp = 10f;
        public float radius = 4.9f;
        public int count = 20;
        public HediffDef hediff;
        public CompProperties_EarthArt() => compClass = typeof(CompAbilityEffect_EarthArt);
    }

    public class CompAbilityEffect_EarthArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_EarthArt Props => (CompProperties_EarthArt)props;

        public bool AISkip => Props.art == EarthArt.Wings || Props.art == EarthArt.Fertile || Props.art == EarthArt.Arm || Props.art == EarthArt.Gift;

        private bool IsSpell => parent.def.HasModExtension<SpellInfo>();

        public override bool GizmoDisabled(out string reason)
        {
            // The two land spells are ordinary earth magic, paid for by their spell comp; the arts need the technique.
            if (!IsSpell && !EarthBrand.CanUse(parent.pawn, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            if (IsSpell) return null;
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            return "RZ_SpellCost".Translate((Props.mana * ManaMods.CostFactor(parent.pawn)).ToString("0.00"), (g?.Mana ?? 0f).ToString("0.00"));
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == EarthArt.Fertile || Props.art == EarthArt.Starve) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            switch (Props.art)
            {
                case EarthArt.Wings:
                    if (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))
                    {
                        if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    break;
                case EarthArt.Gift:
                    if (target.Pawn == null || target.Pawn == p || target.Pawn.Dead || target.Pawn.HostileTo(p) || target.Pawn.equipment == null || target.Pawn.WorkTagIsDisabled(WorkTags.Violent))
                    {
                        if (throwMessages) Messages.Message("RZ_GiftNeedsAlly".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                    break;
                case EarthArt.Arm:
                    Pawn t = target.Pawn ?? p;
                    if (t.Dead || t.HostileTo(p) || !t.RaceProps.Humanlike || EarthBrand.MissingArm(t) == null)
                    {
                        if (throwMessages) Messages.Message("RZ_StoneArmNothing".Translate(), MessageTypeDefOf.RejectInput, false);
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
            bool payNow = !IsSpell && Props.art != EarthArt.Brand && Props.art != EarthArt.Gift;
            if (payNow) EarthBrand.Pay(c, Props.mana, Props.xp);
            switch (Props.art)
            {
                case EarthArt.Brand: Brand(c); break;
                case EarthArt.Gift: CompAbilityEffect_IceArt.Gift(c, target.Pawn, EarthBrand.Weapons, Props.mana, Props.xp, Props.count, EarthBrand.Pay); break;
                case EarthArt.Arm: StoneArm(c, target.Pawn ?? c); break;
                case EarthArt.Mantle: Mantle(c); break;
                case EarthArt.Wings: Wings(c, target); break;
                case EarthArt.Fertile: Land(c, target.Cell, false); break;
                case EarthArt.Starve: Land(c, target.Cell, true); break;
            }
        }

        private void Brand(Pawn c)
        {
            List<ThingDef> weapons = EarthBrand.Weapons;
            if (weapons.Count == 0) return;
            if (!c.IsColonistPlayerControlled) { EarthBrand.Pay(c, Props.mana, Props.xp); EarthBrand.Arm(c, weapons.RandomElement()); return; }
            Find.WindowStack.Add(new FloatMenu(weapons.Select(d => new FloatMenuOption(d.LabelCap, () =>
            {
                if (c.Dead || !c.Spawned) return;
                EarthBrand.Pay(c, Props.mana, Props.xp);
                EarthBrand.Arm(c, d);
            }, d)).ToList()));
        }

        /// <summary>A stone arm where one was lost: Al's own. Heavy, a little clumsy, and unbreakable by anything short of magic.</summary>
        private static void StoneArm(Pawn c, Pawn t)
        {
            BodyPartRecord part = EarthBrand.MissingArm(t);
            if (part == null || RZ_EarthDefOf.RZ_StoneArm == null) return;
            t.health.RestorePart(part);
            t.health.AddHediff(RZ_EarthDefOf.RZ_StoneArm, part);
            if (t.Spawned && FxManager.On)
            {
                FxManager.Add(t.Map, new FxBurst { at = FxAnchor.Of(t), col = EarthBrand.Stone, radius = 0.9f, sparks = 16, smoke = new Color(0.55f, 0.45f, 0.35f, 0.5f) });
                FxManager.Add(t.Map, new FxSigil { at = FxAnchor.Of(t), radius = 1f, col = EarthBrand.Stone, life = 1.2f });
            }
            Messages.Message("RZ_StoneArmMade".Translate(c.Named("PAWN"), t.Named("TARGET")), t, MessageTypeDefOf.PositiveEvent, false);
        }

        private void Mantle(Pawn c)
        {
            HediffDef h = Props.hediff ?? RZ_EarthDefOf.RZ_StoneMantle;
            if (h == null) return;
            Hediff old = c.health.hediffSet.GetFirstHediffOfDef(h);
            if (old != null) c.health.RemoveHediff(old);
            c.health.AddHediff(h);
            if (c.Spawned && FxManager.On)
            {
                FxManager.Add(c.Map, new FxAura { pawn = c, col = EarthBrand.Stone, size = 1.1f, life = 1.2f });
                FxManager.Add(c.Map, new FxMist { at = c.DrawPos, radius = 1.2f, col = new Color(0.55f, 0.45f, 0.35f, 0.45f), puffs = 10 });
            }
        }

        private void Wings(Pawn c, LocalTargetInfo target)
        {
            if (FxManager.On) FxManager.Add(c.Map, new FxMist { at = c.DrawPos, radius = 1.4f, col = new Color(0.55f, 0.45f, 0.35f, 0.5f), puffs = 12 });
            JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
        }

        /// <summary>
        /// Earth works inside living things and draws on the ground underfoot. Rich: the soil deepens, everything growing
        /// there shoots up, and allies standing on it feel the ground's strength. Starved: the reverse, and enemies in the
        /// field go weak and hungry.
        /// </summary>
        private void Land(Pawn c, IntVec3 at, bool starve)
        {
            Map map = c.Map;
            float r = Props.radius;
            TerrainDef soil = DefDatabase<TerrainDef>.GetNamedSilentFail("Soil"), rich = DefDatabase<TerrainDef>.GetNamedSilentFail("SoilRich"),
                       gravel = DefDatabase<TerrainDef>.GetNamedSilentFail("Gravel");
            int changed = 0;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(at, r, true))
            {
                if (!cell.InBounds(map)) continue;
                TerrainDef t = map.terrainGrid.TerrainAt(cell);
                if (t != null && !t.IsWater && t.passability != Traversability.Impassable && cell.GetEdifice(map) == null)
                {
                    TerrainDef to = null;
                    if (!starve) { if (t == soil) to = rich; else if (t == gravel || t.defName.Contains("Sand") && !t.defName.Contains("Stone")) to = soil; }
                    else { if (t == rich) to = soil; else if (t == soil) to = gravel; }
                    if (to != null && to != t && Rand.Chance(starve ? 0.6f : 0.75f)) { map.terrainGrid.SetTerrain(cell, to); changed++; }
                }
                foreach (Thing th in cell.GetThingList(map).ToList())
                {
                    if (th is Plant pl && !pl.Destroyed)
                    {
                        if (!starve) { pl.Growth = Mathf.Min(1f, pl.Growth + 0.35f); pl.DirtyMapMesh(map); }
                        else
                        {
                            pl.Growth = Mathf.Max(0f, pl.Growth - 0.6f);
                            if (pl.Growth < 0.08f) pl.Kill(); else pl.DirtyMapMesh(map);
                        }
                    }
                    else if (th is Pawn p && !p.Dead)
                    {
                        if (starve && p.HostileTo(c))
                        {
                            if (p.needs?.food != null) p.needs.food.CurLevel -= p.needs.food.MaxLevel * 0.35f;
                            if (RZ_EarthDefOf.RZ_EarthStarved != null && p.RaceProps.IsFlesh)
                            {
                                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_EarthDefOf.RZ_EarthStarved) ?? p.health.AddHediff(RZ_EarthDefOf.RZ_EarthStarved);
                                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                            }
                        }
                        else if (!starve && !p.HostileTo(c) && p.needs?.rest != null) p.needs.rest.CurLevel += 0.1f;
                    }
                }
            }
            if (FxManager.On)
            {
                Color col = starve ? new Color(0.45f, 0.38f, 0.3f) : new Color(0.45f, 0.62f, 0.3f);
                FxManager.Add(map, new FxWaves { at = at.ToVector3Shifted(), col = col, radius = r, count = 3 });
                FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = r * 0.8f, col = new Color(col.r, col.g, col.b, 0.35f), puffs = 18 });
            }
            if (changed > 0) map.mapDrawer.MapMeshDirty(at, MapMeshFlagDefOf.Terrain, true, false);
        }
    }

    /// <summary>A conjured stone arm. It can't be cut off by ordinary means; it's part of them now.</summary>
    public class Hediff_StoneArm : Hediff_AddedPart
    {
        public override string LabelBase => "RZ_StoneArmLabel".Translate();
    }
}
