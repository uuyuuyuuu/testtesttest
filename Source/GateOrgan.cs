using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Gate is an organ, more or less: the door Od and mana pass through. A surgeon can take it out of someone (a
    // prisoner, a raider, a colonist who'd rather not have it) and put it into someone else, who then has that Gate's
    // aptitude, elements and quirks, though none of its owner's practice: the technique stays with the mind. Gates sell for
    // a great deal, more the better they are. Taking one is organ harvesting, and everyone treats it that way.

    [DefOf]
    public static class RZ_OrganDefOf
    {
        public static ThingDef RZ_GateOrgan;
        public static HediffDef RZ_GateExtracted;
        public static RecipeDef RZ_ExtractGate, RZ_InstallGate;
        static RZ_OrganDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_OrganDefOf));
    }

    public class CompGateOrgan : ThingComp
    {
        public int aptitude;
        public List<ManaElement> elements = new List<ManaElement>();
        public List<GateQuirk> quirks = new List<GateQuirk>();
        public string from;

        /// <summary>A Gate bought from a trader came out of somebody; who isn't recorded.</summary>
        public override void PostPostMake()
        {
            base.PostPostMake();
            if (aptitude > 0) return;
            float r = Rand.Value;
            aptitude = r < 0.55f ? 1 : r < 0.85f ? 2 : r < 0.97f ? 3 : 4;
            var basics = new List<ManaElement> { ManaElement.Fire, ManaElement.Water, ManaElement.Wind, ManaElement.Earth };
            elements.Add(Rand.Chance(0.1f) ? (Rand.Bool ? ManaElement.Yin : ManaElement.Yang) : basics.RandomElement());
            if (Rand.Chance(0.25f)) elements.Add(basics.Where(e => !elements.Contains(e)).RandomElement());
        }

        public void CopyFrom(Hediff_Gate g, Pawn owner)
        {
            aptitude = g.aptitude;
            elements = g.elements.ToList();
            quirks = g.quirks.ToList();
            from = owner?.LabelShort;
        }

        public override string TransformLabel(string label) =>
            label + " (" + ManaUtility.AptitudeKeys[Mathf.Clamp(aptitude, 0, ManaUtility.AptitudeKeys.Length - 1)].Translate() + ", " + string.Join("/", elements.Select(ManaUtility.Label)) + ")";

        public override string CompInspectStringExtra()
        {
            string s = "RZ_GateOrganInspect".Translate(ManaUtility.AptitudeKeys[Mathf.Clamp(aptitude, 0, ManaUtility.AptitudeKeys.Length - 1)].Translate(), string.Join(", ", elements.Select(ManaUtility.Label)));
            if (quirks.Count > 0) s += "\n" + "RZ_GateOrganQuirks".Translate(string.Join(", ", quirks.Select(ManaUtility.QuirkLabel)));
            if (!from.NullOrEmpty()) s += "\n" + "RZ_GateOrganFrom".Translate(from);
            return s;
        }

        /// <summary>Gates are priced by depth and breadth.</summary>
        public override float GetStatOffset(StatDef stat) =>
            stat == StatDefOf.MarketValue ? 250f * aptitude * aptitude + 300f * elements.Count + (quirks.Any(ManaUtility.Defect) ? -200f : quirks.Count > 0 ? 300f : 0f) : 0f;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref aptitude, "aptitude");
            Scribe_Collections.Look(ref elements, "elements", LookMode.Value);
            Scribe_Collections.Look(ref quirks, "quirks", LookMode.Value);
            Scribe_Values.Look(ref from, "from");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { elements ??= new List<ManaElement>(); quirks ??= new List<GateQuirk>(); }
        }
    }

    /// <summary>Take someone's Gate out.</summary>
    public class Recipe_ExtractGate : Recipe_Surgery
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null) =>
            thing is Pawn p && ManaUtility.GateOf(p) is Hediff_Gate g && !g.broken && base.AvailableOnNow(thing, part);

        public override bool IsViolationOnPawn(Pawn pawn, BodyPartRecord part, Faction billDoerFaction) =>
            pawn.Faction != billDoerFaction || pawn.IsQuestLodger();

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)) return;
            Hediff_Gate g = ManaUtility.GateOf(pawn);
            if (g == null) return;
            Thing organ = ThingMaker.MakeThing(RZ_OrganDefOf.RZ_GateOrgan);
            organ.TryGetComp<CompGateOrgan>()?.CopyFrom(g, pawn);
            GateOrgans.Strip(pawn, g);
            pawn.health.AddHediff(RZ_OrganDefOf.RZ_GateExtracted);
            if (pawn.Spawned) RZSfx.Play("Flesh", pawn.Map, pawn.DrawPos);
            if (pawn.MapHeld != null) GenPlace.TryPlaceThing(organ, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near);
            if (billDoer != null)
            {
                TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
                if (IsViolationOnPawn(pawn, part, Faction.OfPlayer)) ReportViolation(pawn, billDoer, pawn.HomeFaction, -70);
                ThoughtUtility.GiveThoughtsForPawnOrganHarvested(pawn, billDoer);
            }
        }
    }

    /// <summary>Put a Gate into someone who has none (or only a dormant one).</summary>
    public class Recipe_InstallGate : Recipe_Surgery
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null) =>
            thing is Pawn p && p.RaceProps.Humanlike && ManaUtility.GateOf(p) == null && base.AvailableOnNow(thing, part);

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)) return;
            CompGateOrgan c = ingredients?.Select(t => t.TryGetComp<CompGateOrgan>()).FirstOrDefault(x => x != null);
            if (c == null || ManaUtility.GateOf(pawn) != null) return;
            foreach (HediffDef d in new[] { RZ_ManaDefOf.RZ_GateDormant, RZ_OrganDefOf.RZ_GateExtracted })
            {
                Hediff h = d == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(d);
                if (h != null) pawn.health.RemoveHediff(h);
            }
            var g = (Hediff_Gate)HediffMaker.MakeHediff(RZ_ManaDefOf.RZ_Gate, pawn);
            g.aptitude = Mathf.Max(1, c.aptitude);
            g.elements.AddRange(c.elements);
            g.quirks.AddRange(c.quirks);
            // Someone else's Gate doesn't always sit right: elves take to one most easily.
            bool elf = HalfElf.Is(pawn) || Demihumans.Has(pawn, RZ_DemiDefOf.RZ_Elf);
            if (Rand.Chance(elf ? 0.05f : 0.2f))
            {
                g.damage = 0.6f;
                Messages.Message("RZ_GateRejected".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeEvent, false);
            }
            pawn.health.AddHediff(g);
            if (pawn.Spawned) RZSfx.Play("Heal", pawn.Map, pawn.DrawPos);
            if (billDoer != null) TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_GateInstalled".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    public static class GateOrgans
    {
        /// <summary>Remove a Gate and everything that came with it: spells, mana, spirit contracts.</summary>
        public static void Strip(Pawn p, Hediff_Gate g)
        {
            p.health.RemoveHediff(g);
            if (p.abilities != null)
                foreach (Ability a in p.abilities.abilities.ToList())
                    if (a.def.GetModExtension<SpellInfo>() != null) p.abilities.RemoveAbility(a.def);
            p.needs?.AddOrRemoveNeedsAsAppropriate();
            Spirits.Sync(p);
        }
    }

    /// <summary>The surgeries go on every humanlike race, not only baseline humans.</summary>
    [StaticConstructorOnStartup]
    public static class GateOrganRecipes
    {
        static GateOrganRecipes()
        {
            try
            {
                foreach (RecipeDef r in new[] { RZ_OrganDefOf.RZ_ExtractGate, RZ_OrganDefOf.RZ_InstallGate })
                {
                    if (r == null) continue;
                    r.recipeUsers ??= new List<ThingDef>();
                    foreach (ThingDef race in DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.race?.Humanlike == true))
                    {
                        if (!r.recipeUsers.Contains(race)) r.recipeUsers.Add(race);
                        Traverse.Create(race).Field("allRecipesCached").SetValue(null);
                    }
                }
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Gate surgeries: " + e.Message); }
        }
    }
}
