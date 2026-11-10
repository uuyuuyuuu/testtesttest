using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_TraitDefOf90
    {
        public static TraitDef RZ_T_BeastHunter, RZ_T_WitchFearing, RZ_T_OdSensitive, RZ_T_Knightly, RZ_T_MayoDevotee, RZ_T_KararagiMerchant, RZ_T_AugriaBorn;
        public static ThoughtDef RZ_T_BeastKill, RZ_T_MayoBliss;
        public static ThingDef RZ_WitchbeastHorn, RZ_BeastWard;
        public static ScenPartDef RZ_Origin;
        static RZ_TraitDefOf90() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_TraitDefOf90));
    }

    // ───────────────────────── Witchbeast horns ─────────────────────────

    /// <summary>Every witchbeast carries a horn: it's how they're commanded, and what the realm pays for. Butchering yields them.</summary>
    [StaticConstructorOnStartup]
    public static class WitchbeastHorns
    {
        static WitchbeastHorns()
        {
            ThingDef horn = RZ_TraitDefOf90.RZ_WitchbeastHorn;
            if (horn == null) return;
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (d.race == null || !d.HasModExtension<WitchbeastExtension>() || d.race.Humanlike) continue;
                d.butcherProducts ??= new List<ThingDefCountClass>();
                if (d.butcherProducts.Any(x => x.thingDef == horn)) continue;
                d.butcherProducts.Add(new ThingDefCountClass(horn, Mathf.Clamp(Mathf.RoundToInt(d.race.baseBodySize * 2f), 1, 12)));
            }
        }
    }

    public static class BeastWard
    {
        private static readonly Dictionary<int, (int tick, bool on)> cache = new Dictionary<int, (int, bool)>();

        public static bool On(Map map)
        {
            if (map == null || RZ_TraitDefOf90.RZ_BeastWard == null) return false;
            int now = Find.TickManager.TicksGame;
            if (cache.TryGetValue(map.uniqueID, out var c) && now - c.tick < 2500 && now >= c.tick) return c.on;
            bool on = map.listerBuildings.ColonistsHaveBuilding(RZ_TraitDefOf90.RZ_BeastWard);
            cache[map.uniqueID] = (now, on);
            return on;
        }
    }

    // ───────────────────────── Traits ─────────────────────────

    public static class RZTraits
    {
        public static bool Has(Pawn p, TraitDef t) => t != null && p?.story?.traits?.HasTrait(t) == true;

        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (dinfo.Instigator is Pawn by && Has(by, RZ_TraitDefOf90.RZ_T_BeastHunter) && Witchbeasts.IsBeast(victim))
                dinfo.SetAmount(dinfo.Amount * 1.3f);
        }

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (dinfo?.Instigator is Pawn by && Has(by, RZ_TraitDefOf90.RZ_T_BeastHunter) && Witchbeasts.IsBeast(victim) && RZ_TraitDefOf90.RZ_T_BeastKill != null)
                by.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_TraitDefOf90.RZ_T_BeastKill);
        }
    }

    public class ThoughtWorker_WitchFearing : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!RZTraits.Has(p, RZ_TraitDefOf90.RZ_T_WitchFearing) || !p.Spawned) return ThoughtState.Inactive;
            foreach (Pawn o in p.Map.mapPawns.FreeColonistsSpawned)
            {
                if (o == p) continue;
                if (HalfElf.Is(o) && HalfElf.SilverHaired(o) && !HalfElf.Obscured(o)) return ThoughtState.ActiveAtStage(1);
                if ((o.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_Miasma)?.Severity ?? 0f) > 0.3f) return ThoughtState.ActiveAtStage(0);
            }
            return ThoughtState.Inactive;
        }
    }

    public class ThoughtWorker_OdSensitive : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!RZTraits.Has(p, RZ_TraitDefOf90.RZ_T_OdSensitive) || !p.Spawned) return ThoughtState.Inactive;
            return p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && ManaUtility.GateOf(o) != null);
        }
    }

    public class ThoughtWorker_Knightly : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => RZTraits.Has(p, RZ_TraitDefOf90.RZ_T_Knightly) && p.Drafted;
    }

    public class ThoughtWorker_NoMayonnaise : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!RZTraits.Has(p, RZ_TraitDefOf90.RZ_T_MayoDevotee) || !p.Spawned) return ThoughtState.Inactive;
            ThingDef mayo = RZ_SubaruDefOf.RZ_Mayonnaise;
            return mayo != null && p.Map.listerThings.ThingsOfDef(mayo).Count == 0 && !(p.inventory?.innerContainer.Any(t => t.def == mayo) ?? false);
        }
    }

    // ───────────────────────── Ideology ─────────────────────────

    public static class Precepts
    {
        private static readonly Dictionary<string, PreceptDef> defs = new Dictionary<string, PreceptDef>();

        public static bool Holds(Pawn p, string name)
        {
            if (!ModsConfig.IdeologyActive || p?.Ideo == null) return false;
            if (!defs.TryGetValue(name, out PreceptDef d)) defs[name] = d = DefDatabase<PreceptDef>.GetNamedSilentFail(name);
            return d != null && p.Ideo.HasPrecept(d);
        }

        public static bool Bearer(Pawn p) => WitchFactorUtility.FactorsOf(p).Any();

        public static void OnDragonDeath(Pawn victim)
        {
            if (!ModsConfig.IdeologyActive || !Dragons.IsTrueDragon(victim)) return;
            ThoughtDef mourn = DefDatabase<ThoughtDef>.GetNamedSilentFail("RZ_DragonSlain_Mourn"), glad = DefDatabase<ThoughtDef>.GetNamedSilentFail("RZ_DragonSlain_Glad");
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                if (mourn != null && Holds(p, "RZ_DragonCovenant_Revered")) p.needs?.mood?.thoughts?.memories?.TryGainMemory(mourn);
                else if (glad != null && Holds(p, "RZ_DragonCovenant_Slayers")) p.needs?.mood?.thoughts?.memories?.TryGainMemory(glad);
            }
        }
    }

    /// <summary>Someone else in the colony carries a Witch Factor.</summary>
    public class ThoughtWorker_Precept_BearerAmongUs : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p) =>
            p.Spawned && p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && Precepts.Bearer(o));
    }

    /// <summary>This pawn carries one themselves.</summary>
    public class ThoughtWorker_Precept_BearerSelf : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p) => Precepts.Bearer(p);
    }

    public class ThoughtWorker_Precept_BearerSocial : ThoughtWorker_Precept_Social
    {
        protected override ThoughtState ShouldHaveThought(Pawn p, Pawn other) => other.RaceProps.Humanlike && Precepts.Bearer(other);
    }

    public class ThoughtWorker_Precept_HalfElfAmongUs : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p) =>
            p.Spawned && p.Map.mapPawns.FreeColonistsSpawned.Any(o => o != p && HalfElf.Is(o));
    }

    public class ThoughtWorker_Precept_HalfElfSocial : ThoughtWorker_Precept_Social
    {
        protected override ThoughtState ShouldHaveThought(Pawn p, Pawn other) => HalfElf.Is(other) && !HalfElf.Obscured(other);
    }

    /// <summary>The covenant holds: someone in the colony bears the Dragon's chosen mark, or a dragon lives among us.</summary>
    public class ThoughtWorker_Precept_DragonWatches : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (!p.Spawned) return false;
            foreach (Pawn o in p.Map.mapPawns.PawnsInFaction(Faction.OfPlayer))
                if (Insignia.Chosen(o) || Dragons.IsTrueDragon(o) || Dragonkin.DragonOf(o) != null) return true;
            return false;
        }
    }

    // ───────────────────────── Scenarios ─────────────────────────

    public enum RZOrigin { Summoned, EmiliaCamp, Archbishop, Knights }

    /// <summary>Re:Zero starts: who the starting colonists are when the game begins.</summary>
    public class ScenPart_RZOrigin : ScenPart
    {
        public RZOrigin origin;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref origin, "origin");
        }

        public override void DoEditInterface(Listing_ScenEdit listing)
        {
            Rect r = listing.GetScenPartRect(this, RowHeight);
            if (Widgets.ButtonText(r, ("RZ_Origin_" + origin).Translate()))
            {
                var opts = new List<FloatMenuOption>();
                foreach (RZOrigin o in System.Enum.GetValues(typeof(RZOrigin)))
                {
                    RZOrigin oo = o;
                    opts.Add(new FloatMenuOption(("RZ_Origin_" + o).Translate(), () => origin = oo));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
        }

        public override string Summary(Scenario scen) => "RZ_Origin_Summary".Translate(("RZ_Origin_" + origin).Translate());

        public override void PostGameStart()
        {
            base.PostGameStart();
            GameInitData init = Find.GameInitData;
            List<Pawn> pawns = init?.startingAndOptionalPawns == null ? new List<Pawn>()
                : init.startingAndOptionalPawns.Take(init.startingPawnCount).Where(p => p != null && !p.Dead && p.Faction == Faction.OfPlayer).ToList();
            if (pawns.Count == 0) pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.ToList();
            pawns = pawns.Where(p => p.RaceProps.Humanlike && p.genes != null).ToList();
            if (pawns.Count == 0) return;
            try { Apply(pawns); }
            catch (System.Exception e) { Log.Error("[Re:Zero] Origin " + origin + " failed: " + e); }
        }

        private static GeneDef RBDGene => DefDatabase<GeneDef>.GetNamedSilentFail("RZ_WF_ReturnByDeath");

        private static void GiveRBD(Pawn p)
        {
            GeneDef g = RBDGene;
            SinDef sin = g?.GetModExtension<WitchFactorExtension>()?.sin;
            if (sin != null) WitchFactorUtility.TryGrant(p, sin, g, out _, false);
        }

        private static void Give(Pawn p, string def, int count = 1)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(def);
            if (d == null) return;
            Thing t = ThingMaker.MakeThing(d, GenStuff.DefaultStuffFor(d));
            t.stackCount = Mathf.Min(count, d.stackLimit);
            if (d.IsApparel && p.apparel != null && t is Apparel a && ApparelUtility.HasPartsToWear(p, d)) { p.apparel.Wear(a, false); return; }
            if (d.IsWeapon && p.equipment != null && t is ThingWithComps w) { if (p.equipment.Primary != null) p.equipment.DestroyEquipment(p.equipment.Primary); p.equipment.AddEquipment(w); return; }
            p.inventory?.innerContainer.TryAdd(t);
        }

        private void Apply(List<Pawn> pawns)
        {
            Pawn a = pawns[0], b = pawns.Count > 1 ? pawns[1] : null, c = pawns.Count > 2 ? pawns[2] : null;
            switch (origin)
            {
                case RZOrigin.Summoned:
                    GiveRBD(a);
                    Give(a, "RZ_Apparel_SubaruCloak");
                    Give(a, "RZ_Mayonnaise", 6);
                    Give(a, "RZ_PoisonCapsule", 2);
                    break;
                case RZOrigin.EmiliaCamp:
                    GiveRBD(a);
                    Give(a, "RZ_Apparel_SubaruCloak");
                    if (b != null) { RZDevTools.MakeEmilia(b); RZDevTools.GiveCrystal(b); }
                    if (c != null && c.genes != null && RZ_OniDefOf.RZ_Oni != null && !Oni.Is(c))
                    {
                        c.genes.AddGene(RZ_OniDefOf.RZ_Oni, true);
                        ManaUtility.MakeCaster(c, 2);
                        Oni.Sync(c);
                    }
                    break;
                case RZOrigin.Archbishop:
                    foreach (SinDef s in SinDef.AllInOrder.InRandomOrder())
                    {
                        GeneDef v = s.Variants.Where(x => x != RBDGene).RandomElementWithFallback();
                        if (v != null && WitchFactorUtility.TryGrant(a, s, v, out _, false)) break;
                    }
                    Give(a, "RZ_Apparel_CultRobe");
                    if (RZMod.Settings.mana) ManaUtility.MakeCaster(a, 2);
                    break;
                case RZOrigin.Knights:
                    foreach (Pawn p in pawns)
                    {
                        if (RZMod.Settings.mana && Rand.Chance(0.6f)) ManaUtility.MakeCaster(p, 1);
                        Give(p, "MeleeWeapon_LongSword");
                        if (p.story?.traits != null && RZ_TraitDefOf90.RZ_T_Knightly != null && !p.story.traits.HasTrait(RZ_TraitDefOf90.RZ_T_Knightly) && p.story.traits.allTraits.Count < 4)
                            p.story.traits.GainTrait(new Trait(RZ_TraitDefOf90.RZ_T_Knightly));
                    }
                    if (RequestsWorld.I != null) RequestsWorld.I.renown = Mathf.Max(RequestsWorld.I.renown, RequestsWorld.Tiers[1]);
                    break;
            }
        }
    }

    /// <summary>Builds the Re:Zero scenarios as copies of vanilla ones plus an origin part, so they keep up with vanilla balance.</summary>
    [StaticConstructorOnStartup]
    public static class OriginScenarios
    {
        static OriginScenarios()
        {
            if (RZ_TraitDefOf90.RZ_Origin == null) return;
            ScenarioDef lone = DefDatabase<ScenarioDef>.GetNamedSilentFail("TheRichExplorer") ?? ScenarioDefOf.Crashlanded;
            Make(RZOrigin.Summoned, ScenarioDefOf.Crashlanded);
            Make(RZOrigin.EmiliaCamp, ScenarioDefOf.Crashlanded);
            Make(RZOrigin.Archbishop, lone);
            Make(RZOrigin.Knights, ScenarioDefOf.Crashlanded);
            ScenarioLister.MarkDirty();
        }

        private static void Make(RZOrigin o, ScenarioDef from)
        {
            try
            {
                Scenario baseScen = from?.scenario;
                if (baseScen == null) return;
                Scenario scen = baseScen.CopyForEditing();
                scen.name = ("RZ_OriginScen_" + o).Translate();
                scen.summary = ("RZ_OriginScenSummary_" + o).Translate();
                scen.description = ("RZ_OriginScenDesc_" + o).Translate() + "\n\n" + baseScen.description;
                var part = (ScenPart_RZOrigin)ScenarioMaker.MakeScenPart(RZ_TraitDefOf90.RZ_Origin);
                part.origin = o;
                var parts = typeof(Scenario).GetField("parts", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(scen) as List<ScenPart>;
                if (parts == null) return;
                parts.Add(part);
                scen.Category = ScenarioCategory.FromDef;
                DefDatabase<ScenarioDef>.Add(new ScenarioDef
                {
                    defName = "RZ_Origin_" + o,
                    label = scen.name,
                    description = scen.summary,
                    scenario = scen,
                    modContentPack = LoadedModManager.GetMod<RZMod>()?.Content,
                });
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Could not build scenario " + o + ": " + e.Message); }
        }
    }
}
