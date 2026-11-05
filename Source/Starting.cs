using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // ───────────────────────── Scenario part ─────────────────────────

    /// <summary>Gives a starting colonist a Witch Factor when the game begins. Usable in any scenario via the editor.</summary>
    public class ScenPart_StartWithWitchFactor : ScenPart
    {
        public SinDef sin;          // null = random sin
        public GeneDef variant;     // null = chosen by personality
        public bool firstPawn = true; // false = random starting colonist

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref sin, "sin");
            Scribe_Defs.Look(ref variant, "variant");
            Scribe_Values.Look(ref firstPawn, "firstPawn", true);
        }

        public override void DoEditInterface(Listing_ScenEdit listing)
        {
            Rect rect = listing.GetScenPartRect(this, RowHeight * 3f);
            Rect r1 = new Rect(rect.x, rect.y, rect.width, RowHeight);
            Rect r2 = new Rect(rect.x, rect.y + RowHeight, rect.width, RowHeight);
            Rect r3 = new Rect(rect.x, rect.y + RowHeight * 2f, rect.width, RowHeight);

            if (Widgets.ButtonText(r1, sin == null ? "RZ_Scen_RandomSin".Translate().ToString() : sin.LabelCap.ToString()))
            {
                var opts = new List<FloatMenuOption> { new FloatMenuOption("RZ_Scen_RandomSin".Translate(), () => { sin = null; variant = null; }) };
                foreach (SinDef s in SinDef.AllInOrder)
                    opts.Add(new FloatMenuOption(s.LabelCap, () => { sin = s; variant = null; }));
                Find.WindowStack.Add(RZDevTools.DevMenu(opts));
            }
            if (sin != null && Widgets.ButtonText(r2, variant == null ? "RZ_Scen_ByPersonality".Translate().ToString() : variant.LabelCap.ToString()))
            {
                var opts = new List<FloatMenuOption> { new FloatMenuOption("RZ_Scen_ByPersonality".Translate(), () => variant = null) };
                foreach (GeneDef v in sin.Variants)
                    opts.Add(new FloatMenuOption(v.LabelCap, () => variant = v));
                Find.WindowStack.Add(RZDevTools.DevMenu(opts));
            }
            if (Widgets.ButtonText(r3, firstPawn ? "RZ_Scen_FirstPawn".Translate() : "RZ_Scen_RandomPawn".Translate()))
                firstPawn = !firstPawn;
        }

        public override string Summary(Scenario scen) =>
            "RZ_Scen_Summary".Translate(sin?.label ?? "RZ_Scen_RandomSin".Translate().ToString(),
                variant?.GetModExtension<WitchFactorExtension>()?.authorityLabel ?? "RZ_Scen_ByPersonality".Translate().ToString(),
                firstPawn ? "RZ_Scen_FirstPawn".Translate() : "RZ_Scen_RandomPawn".Translate());

        public override bool CanCoexistWith(ScenPart other) =>
            !(other is ScenPart_StartWithWitchFactor o) || o.sin == null || sin == null || o.sin != sin;

        public override void PostGameStart()
        {
            base.PostGameStart();
            // Starting pawns may still be inside drop pods here, so don't require them to be spawned.
            GameInitData init = Find.GameInitData;
            List<Pawn> candidates = init?.startingAndOptionalPawns == null ? new List<Pawn>()
                : init.startingAndOptionalPawns.Take(init.startingPawnCount).Where(p => p != null && !p.Dead && p.Faction == Faction.OfPlayer).ToList();
            if (candidates.Count == 0)
                candidates = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.ToList();
            candidates = candidates.Where(p => p.RaceProps.Humanlike && p.genes != null).ToList();
            if (candidates.Count == 0) return;

            // Try the chosen pawn first, then the rest (a random sin may already be taken by an earlier part).
            IEnumerable<Pawn> order = firstPawn ? candidates : candidates.InRandomOrder();
            IEnumerable<SinDef> sins = sin != null ? new[] { sin } : SinDef.AllInOrder.InRandomOrder();
            foreach (Pawn p in order)
                foreach (SinDef s in sins)
                    if (WitchFactorUtility.TryGrant(p, s, variant?.GetModExtension<WitchFactorExtension>()?.sin == s ? variant : null, out _))
                        return;
            Log.Warning("[Re:Zero] Scenario could not grant a Witch Factor: every requested sin is already held.");
        }
    }

    // ───────────────────────── Ready-made scenario ─────────────────────────

    /// <summary>Builds "Witch Factor Bearer" as a copy of Crashlanded plus our part, so it tracks vanilla balance changes.</summary>
    [StaticConstructorOnStartup]
    public static class ScenarioInjector
    {
        static ScenarioInjector()
        {
            Scenario baseScen = ScenarioDefOf.Crashlanded?.scenario;
            if (baseScen == null) return;
            Scenario scen = baseScen.CopyForEditing();
            scen.name = "RZ_ScenarioName".Translate();
            scen.summary = "RZ_ScenarioSummary".Translate();
            scen.description = "RZ_ScenarioDesc".Translate() + "\n\n" + baseScen.description;

            var part = (ScenPart_StartWithWitchFactor)ScenarioMaker.MakeScenPart(RZ_DefOf.RZ_StartWithWitchFactor);
            var partsField = typeof(Scenario).GetField("parts", BindingFlags.Instance | BindingFlags.NonPublic);
            (partsField?.GetValue(scen) as List<ScenPart>)?.Add(part);

            var def = new ScenarioDef
            {
                defName = "RZ_WitchFactorBearer",
                label = scen.name,
                description = scen.summary,
                scenario = scen,
                modContentPack = LoadedModManager.GetMod<RZMod>()?.Content,
            };
            scen.Category = ScenarioCategory.FromDef;
            DefDatabase<ScenarioDef>.Add(def);
            ScenarioLister.MarkDirty();
        }
    }

    // ───────────────────────── Dev-mode tools ─────────────────────────
    // Dev mode → Debug actions menu → "Re:Zero" category.

    public static class RZDebugActions
    {
        private const string Cat = "Re:Zero Authorities";

        [DebugAction(Cat, "Grant Witch Factor...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GrantFactor(Pawn pawn) => OpenDevMenu(pawn, includeTools: false);

        /// <summary>Shared by the debug action and the dev-mode pawn button.</summary>
        public static void OpenDevMenu(Pawn pawn, bool includeTools)
        {
            if (pawn.genes == null) { Messages.Message("No genes on this pawn.", MessageTypeDefOf.RejectInput, false); return; }
            var opts = new List<FloatMenuOption>();
            if (includeTools)
            {
                opts.AddRange(RZDevTools.PawnOptions(pawn));
                opts.Add(new FloatMenuOption("Authority Strain +25%", () => WitchFactorUtility.AddStrain(pawn, 0.25f)));
                opts.Add(new FloatMenuOption("Clear Authority Strain", () => ClearStrain(pawn)));
                if (WitchFactorUtility.FactorsOf(pawn).Any())
                    opts.Add(new FloatMenuOption("Remove all Witch Factors", () => WitchFactorUtility.RemoveAll(pawn)));
                foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(pawn).ToList())
                {
                    Gene_WitchFactor g = f;
                    opts.Add(new FloatMenuOption($"{g.Ext.authorityLabel}: make {(g.compatible ? "incompatible" : "compatible")}", () => { g.compatible = !g.compatible; g.attunement = 0f; }));
                    if (!g.compatible)
                    {
                        opts.Add(new FloatMenuOption($"{g.Ext.authorityLabel}: attune now (pays the price)", () => Compatibility.BecomeCompatible(pawn, g)));
                        opts.Add(new FloatMenuOption($"{g.Ext.authorityLabel}: alter personality", () => Compatibility.AlterPersonality(pawn, g)));
                    }
                }
            }
            // Authorities that aren't Witch Factors.
            if (RZ_ArsenalDefOf.RZ_Domain != null && pawn.story?.traits != null && !pawn.story.traits.HasTrait(RZ_ArsenalDefOf.RZ_Domain))
                opts.Add(new FloatMenuOption("Domain (Al's appropriated Authority, no Witch Factor)", () => { pawn.story.traits.GainTrait(new Trait(RZ_ArsenalDefOf.RZ_Domain)); Arsenal.Sync(pawn); }));
            foreach (SinDef sin in SinDef.AllInOrder)
            {
                GeneDef auto = WitchFactorUtility.ChooseVariant(pawn, sin);
                string autoLabel = auto != null ? $"{sin.LabelCap}: by personality → {auto.GetModExtension<WitchFactorExtension>().authorityLabel}" : $"{sin.LabelCap}: (unavailable)";
                opts.Add(new FloatMenuOption(autoLabel, auto == null ? null : (System.Action)(() => Grant(pawn, sin, null))));
                foreach (GeneDef v in sin.Variants)
                {
                    var ext = v.GetModExtension<WitchFactorExtension>();
                    bool ok = WitchFactorUtility.CanReceive(pawn, v, out string why);
                    string label = $"    {ext.authorityLabel}  (fit {ext.AffinityFor(pawn):0.#})" + (ok ? "" : $" — {why}");
                    opts.Add(new FloatMenuOption(label, ok ? (System.Action)(() => Grant(pawn, sin, v)) : null));
                }
            }
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        private static void Grant(Pawn pawn, SinDef sin, GeneDef v)
        {
            if (!WitchFactorUtility.TryGrant(pawn, sin, v, out string reason))
                Messages.Message(reason, pawn, MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Cat, "Remove Witch Factors", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RemoveFactors(Pawn pawn) => WitchFactorUtility.RemoveAll(pawn);

        [DebugAction(Cat, "Authority Strain +25%", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void AddStrain(Pawn pawn) => WitchFactorUtility.AddStrain(pawn, 0.25f);

        [DebugAction(Cat, "Clear Authority Strain", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ClearStrain(Pawn pawn)
        {
            Hediff h = pawn.health?.hediffSet?.GetFirstHediffOfDef(RZ_DefOf.RZ_AuthorityStrain);
            if (h != null) pawn.health.RemoveHediff(h);
        }

        [DebugAction(Cat, "List Witch Factor holders", allowedGameStates = AllowedGameStates.Playing)]
        private static void ListHolders()
        {
            var sb = new System.Text.StringBuilder();
            foreach (SinDef sin in SinDef.AllInOrder)
            {
                List<Pawn> holders = WitchFactorUtility.Holders(sin).ToList();
                sb.AppendLine($"{sin.LabelCap} ({holders.Count}/{sin.maxHolders})");
                foreach (Pawn p in holders)
                    foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p).Where(f => f.Sin == sin))
                        sb.AppendLine($"    {p.LabelShortCap} [{p.Faction?.Name ?? "no faction"}] — {f.Ext.authorityLabel}, strain {WitchFactorUtility.GetStrain(p).ToStringPercent()}");
            }
            Find.WindowStack.Add(new Dialog_MessageBox(sb.ToString()));
        }

        [DebugAction(Cat, "Return by Death: status", allowedGameStates = AllowedGameStates.Playing)]
        private static void RBDStatus()
        {
            var c = RBDComponent.Instance;
            string text = c == null ? "No component." : c.Diagnose().Replace(", ", "\n");
            Log.Message("[Re:Zero] " + text);
            Find.WindowStack.Add(new Dialog_MessageBox(text));
        }

        [DebugAction(Cat, "Return by Death: set checkpoint now", allowedGameStates = AllowedGameStates.Playing)]
        private static void RBDCheckpointNow()
        {
            var c = RBDComponent.Instance;
            if (c == null || RBDComponent.Holder() == null) { Messages.Message("No Return by Death holder in the colony.", MessageTypeDefOf.RejectInput, false); return; }
            c.WriteCheckpoint();
            Messages.Message("Checkpoint queued: " + c.checkpointName, MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction(Cat, "Shaula arrives", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnShaula() => ShaulaUtility.Arrive(Find.CurrentMap);

        [DebugAction(Cat, "Spawn every meteor", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnMeteors()
        {
            IntVec3 at = UI.MouseCell();
            foreach (ThingDef d in Meteors.All) GenPlace.TryPlaceThing(Meteors.Make(d), at, Find.CurrentMap, ThingPlaceMode.Near);
            GenPlace.TryPlaceThing(Meteors.Stones(20), at, Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Cat, "Spawn every Enchanted Sword", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnSwords()
        {
            foreach (ThingDef d in EnchantedSwords.All) GenPlace.TryPlaceThing(ThingMaker.MakeThing(d), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Cat, "Witch Cult raid", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CultRaid()
        {
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail("RZ_WitchCultRaid");
            if (def == null) return;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(def.category, Find.CurrentMap);
            parms.points = Mathf.Max(parms.points, 1500f);
            def.Worker.TryExecute(parms);
        }

        [DebugAction(Cat, "Run exclusivity audit", allowedGameStates = AllowedGameStates.Playing)]
        private static void RunAudit() => WitchFactorComponent.Instance?.Audit();
    }
}
