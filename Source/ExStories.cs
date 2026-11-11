using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // From the side stories and the history of the royal line.
    //  - The Lion Kings' intuition: Fourier felt the carriage wheel would break before it broke. Someone of royal blood
    //    sometimes feels a raid coming, and it comes later than it would have: time to get ready.
    //  - Farsale's blood: Volcanica, filled with nothing but instinct, still answers someone of the line (it abided by
    //    Felt as if she were Farsale). Royal blood can speak to the Divine Dragon, and it calms, and stands with them a while.
    //  - Filore of the Divine Dragon Church joins the Royal Selection as its sixth candidate, partway through.
    //  - Cecilus Segmunt crosses the border without the paperwork, looking for someone to cross swords with.

    [DefOf]
    public static class RZ_ExDefOf
    {
        public static HediffDef RZ_DragonsFavor;
        public static AbilityDef RZ_SpeakToDragon;
        public static ThoughtDef RZ_CrossedBlueLightning;
        static RZ_ExDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ExDefOf));
    }

    /// <summary>A raid on its way, and someone of royal blood with a bad feeling about the day: it comes a little later, and they're warned.</summary>
    [HarmonyPatch(typeof(Storyteller), nameof(Storyteller.TryFire))]
    public static class Patch_LionKingIntuition
    {
        public static bool Prefix(FiringIncident fi, bool queued, ref bool __result)
        {
            if (queued || fi?.def == null || fi.def.category != IncidentCategoryDefOf.ThreatBig || !(fi.parms?.target is Map map) || !map.IsPlayerHome) return true;
            Pawn royal = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => Bloodlines.On && Bloodlines.Royal(p) || Personalities3.Intuitive(p));
            if (royal == null || !Rand.Chance(0.3f)) return true;
            int hours = Rand.Range(6, 14);
            Find.Storyteller.incidentQueue.Add(fi.def, Find.TickManager.TicksGame + hours * GenDate.TicksPerHour, fi.parms, GenDate.TicksPerDay);
            Find.LetterStack.ReceiveLetter("RZ_LionIntuitionLabel".Translate(), "RZ_LionIntuition".Translate(royal.Named("PAWN"), hours), LetterDefOf.ThreatSmall, royal);
            __result = true;
            return false;
        }
    }

    public class CompProperties_SpeakToDragon : CompProperties_AbilityEffect
    {
        public CompProperties_SpeakToDragon() => compClass = typeof(CompAbilityEffect_SpeakToDragon);
    }

    /// <summary>Volcanica hears Farsale in the voice of his blood: it calms, and for a few days it stands with them.</summary>
    public class CompAbilityEffect_SpeakToDragon : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn d = target.Pawn;
            bool ok = d != null && d.def == RZ_DragonDefOf.RZ_Volcanica && !Dragons.InUse(d) && d.Faction != parent.pawn.Faction;
            if (!ok && throwMessages) Messages.Message("RZ_SpeakDragonInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn, d = target.Pawn;
            if (d == null) return;
            d.mindState?.mentalStateHandler?.Reset();
            d.jobs?.StopAll();
            d.SetFaction(c.Faction);
            d.health.AddHediff(RZ_ExDefOf.RZ_DragonsFavor);
            Find.LetterStack.ReceiveLetter("RZ_SpeakDragonLabel".Translate(), "RZ_SpeakDragon".Translate(c.Named("PAWN"), d.LabelShortCap), LetterDefOf.PositiveEvent, d);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    /// <summary>When the favour runs out, the dragon is its own again (and goes back above the clouds before long).</summary>
    public class Hediff_DragonsFavor : HediffWithComps
    {
        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.Dead || pawn.health.hediffSet.HasHediff(RZ_Arc9DefOf.RZ_HuskOverwritten)) return;
            Pawn d = pawn;
            WitchFactorComponent.Instance?.Defer(() => { if (!d.Dead && d.Faction == Faction.OfPlayer) d.SetFaction(null); });
        }
    }

    // ───────────────────────── Cecilus, without the paperwork ─────────────────────────

    public class IncidentWorker_CecilusVisit : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.vollachia && RZMod.Settings.nations && parms.target is Map m && Thrones.Strongest(m) != null;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Pawn best = Thrones.Strongest(map);
            if (best == null) return false;
            var node = new DiaNode("RZ_CecilusVisit".Translate(best.Named("PAWN")));
            node.options.Add(new DiaOption("RZ_CecilusDuel".Translate(best.Named("PAWN"))) { action = () => Duel(best), resolveTree = true });
            node.options.Add(new DiaOption("RZ_CecilusReport".Translate())
            {
                action = () =>
                {
                    NationDefs.Get(Nation.Lugunica)?.TryAffectGoodwillWith(Faction.OfPlayer, 8, false, false);
                    Messages.Message("RZ_CecilusReported".Translate(), MessageTypeDefOf.NeutralEvent, false);
                },
                resolveTree = true
            });
            node.options.Add(new DiaOption("RZ_CecilusIgnore".Translate()) { resolveTree = true });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_CecilusTitle".Translate()));
            return true;
        }

        /// <summary>A proxy match with the Blue Lightning. Almost nobody wins. Everybody learns.</summary>
        private static void Duel(Pawn p)
        {
            float me = Thrones.Prowess(p) + Rand.Range(-6f, 6f);
            bool won = me >= 48f;
            p.skills?.Learn(SkillDefOf.Melee, won ? 8000f : 5000f, true);
            if (RZ_ExDefOf.RZ_CrossedBlueLightning != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ExDefOf.RZ_CrossedBlueLightning);
            NationDefs.Get(Nation.Vollachia)?.TryAffectGoodwillWith(Faction.OfPlayer, won ? 15 : 5, false, false);
            if (RequestsWorld.I != null) RequestsWorld.I.renown += won ? 10 : 2;
            if (!won)
                for (int i = 0; i < 4 && !p.Dead; i++)
                {
                    BodyPartRecord part = p.health.hediffSet.GetNotMissingParts().Where(b => b.depth == BodyPartDepth.Outside && b.def != BodyPartDefOf.Head).RandomElementWithFallback();
                    if (part == null) break;
                    var cut = (Hediff_Injury)HediffMaker.MakeHediff(HediffDefOf.Cut, p, part);
                    cut.Severity = Rand.Range(1.5f, 4f);
                    p.health.AddHediff(cut, part);
                }
            Find.LetterStack.ReceiveLetter("RZ_CecilusDuelLabel".Translate(), (won ? "RZ_CecilusWon" : "RZ_CecilusLost").Translate(p.Named("PAWN")), won ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent, p);
        }
    }
}
