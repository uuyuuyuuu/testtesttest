using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReZeroAuthorities
{
    // ───────────────────────── The box ─────────────────────────

    /// <summary>A black box holding one sin's Witch Factor. Opening it lets the factor into whoever opened it.</summary>
    public class CompProperties_TakeFactor : CompProperties_UseEffect
    {
        public SinDef sin;
        public CompProperties_TakeFactor() => compClass = typeof(CompUseEffect_TakeFactor);
    }

    public class CompUseEffect_TakeFactor : CompUseEffect
    {
        public CompProperties_TakeFactor Props => (CompProperties_TakeFactor)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (Props.sin == null) return false;
            if (p.genes == null || !p.RaceProps.Humanlike) return "RZ_Reason_NotHumanlike".Translate();
            if (WitchFactorUtility.HasSin(p, Props.sin)) return "RZ_Reason_AlreadySin".Translate(Props.sin.label);
            if (WitchFactorUtility.ChooseVariant(p, Props.sin) == null) return "RZ_Box_NoRoom".Translate(Props.sin.label);
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            // It didn't choose them: they chose it. Compatibility depends on their nature.
            if (!WitchFactorUtility.TryGrant(usedBy, Props.sin, null, out string reason, notify: true, chosen: false))
                Messages.Message(reason, usedBy, MessageTypeDefOf.RejectInput, false);
        }
    }

    // ───────────────────────── Where boxes turn up ─────────────────────────

    public static class FactorBoxes
    {
        private static List<ThingDef> all;

        public static List<ThingDef> All => all ??= DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.comps != null && d.comps.Any(c => c is CompProperties_TakeFactor)).ToList();

        public static SinDef SinOf(ThingDef d) => d.comps?.OfType<CompProperties_TakeFactor>().FirstOrDefault()?.sin;

        /// <summary>A random box, preferring sins that still have room for a bearer somewhere in the world.</summary>
        public static ThingDef Random()
        {
            List<ThingDef> open = All.Where(d => SinOf(d) is SinDef s && WitchFactorUtility.CountHolders(s, null) < s.maxHolders).ToList();
            return (open.Count > 0 ? open : All).RandomElementWithFallback();
        }

        public static Thing Make()
        {
            ThingDef d = Random();
            return d == null ? null : ThingMaker.MakeThing(d);
        }
    }

    /// <summary>Exotic traders occasionally carry one box (see Mod settings for the chance).</summary>
    public class StockGenerator_FactorBox : StockGenerator
    {
        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (!Rand.Chance(RZMod.Settings.boxTraderChance)) yield break;
            Thing t = FactorBoxes.Make();
            if (t != null) yield return t;
        }

        public override bool HandlesThingDef(ThingDef thingDef) => FactorBoxes.SinOf(thingDef) != null;
    }

    [StaticConstructorOnStartup]
    public static class FactorBoxInjector
    {
        static FactorBoxInjector()
        {
            // Any exotic trader, vanilla or modded, can stock one.
            foreach (TraderKindDef t in DefDatabase<TraderKindDef>.AllDefsListForReading)
            {
                if (t.defName.IndexOf("Exotic", System.StringComparison.OrdinalIgnoreCase) < 0 || t.stockGenerators == null) continue;
                var gen = new StockGenerator_FactorBox();
                gen.ResolveReferences(t);
                t.stockGenerators.Add(gen);
                var book = new StockGenerator_Grimoire();
                book.ResolveReferences(t);
                t.stockGenerators.Add(book);
            }
        }
    }

    /// <summary>
    /// Rare loot: a small chance for a box among ancient-site contents, item stashes and quest item rewards.
    /// Matched by the generator def's name so modded sites of the same kind count too.
    /// </summary>
    [HarmonyPatch(typeof(ThingSetMaker), nameof(ThingSetMaker.Generate), new[] { typeof(ThingSetMakerParams) })]
    public static class Patch_ThingSetMaker_Generate
    {
        private static Dictionary<ThingSetMaker, string> roots;
        private static readonly string[] Keywords = { "AncientTemple", "AncientComplex", "AncientShrine", "ItemStash", "Reward_Items", "Loot" };

        public static void Postfix(ThingSetMaker __instance, List<Thing> __result)
        {
            if (__result == null || RZMod.Settings.boxLootChance <= 0f) return;
            try
            {
                roots ??= DefDatabase<ThingSetMakerDef>.AllDefsListForReading.Where(d => d.root != null).GroupBy(d => d.root).ToDictionary(g => g.Key, g => g.First().defName);
                if (!roots.TryGetValue(__instance, out string name) || !Keywords.Any(k => name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0)) return;
                if (Rand.Chance(RZMod.Settings.grimoireLootChance) && Grimoires.All.Count > 0)
                    __result.Add(ThingMaker.MakeThing(Grimoires.All.RandomElementByWeight(t => Grimoires.Forbidden(t) ? (RZMod.Settings.forbiddenArts ? RZMod.Settings.forbiddenGrimoireWeight : 0f) : 1f)));
                Meteors.AddLoot(__result);
                if (!Rand.Chance(RZMod.Settings.boxLootChance)) return;
                Thing box = FactorBoxes.Make();
                if (box != null) __result.Add(box);
            }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Factor box loot failed: {e}", 0x52A30); }
        }
    }
}
