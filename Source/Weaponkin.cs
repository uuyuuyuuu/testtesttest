using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Weaponkin. The core gene is the metal in them: tough against blades, bad in the cold, and able to reforge.
    // Which parts are metal is three more genes (iron arms, like Harlein; iron legs, like Breznon; a silver tail, like
    // Oulouzo), each spliceable on its own. A weaponkin born with only the core grows whichever parts it grows (rolled
    // once). Each metal part holds one shape at a time, and the Reforge ability draws it out into another.
    //
    // The cold: below what they find comfortable, the metal stiffens, then seizes. Warm clothing keeps it off, as
    // anything that keeps them comfortable does. Frost and ice magic bite them half again as hard. In a vacuum, without
    // something warm, they lock up.

    public class WeaponkinFormExt : DefModExtension
    {
        public string part, form;
        public int order;
    }

    [DefOf]
    public static class RZ_WeaponkinDefOf
    {
        public static GeneDef RZ_Weaponkin, RZ_WeaponkinArms, RZ_WeaponkinLegs, RZ_WeaponkinTail;
        public static HediffDef RZ_WeaponkinBody, RZ_WeaponkinChill, RZ_WeaponkinReforging;
        public static AbilityDef RZ_WeaponkinReforge;
        static RZ_WeaponkinDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_WeaponkinDefOf));
    }

    public static class Weaponkin
    {
        public static readonly string[] Parts = { "Arms", "Legs", "Tail" };

        private static Dictionary<string, List<HediffDef>> forms;
        public static List<HediffDef> FormsOf(string part)
        {
            if (forms == null)
            {
                forms = new Dictionary<string, List<HediffDef>>();
                foreach (HediffDef d in DefDatabase<HediffDef>.AllDefsListForReading)
                {
                    WeaponkinFormExt e = d.GetModExtension<WeaponkinFormExt>();
                    if (e == null) continue;
                    if (!forms.TryGetValue(e.part, out var l)) forms[e.part] = l = new List<HediffDef>();
                    l.Add(d);
                }
                foreach (var l in forms.Values) l.SortBy(d => d.GetModExtension<WeaponkinFormExt>().order);
            }
            return forms.TryGetValue(part, out var r) ? r : new List<HediffDef>();
        }

        public static GeneDef PartGene(string part) =>
            part == "Arms" ? RZ_WeaponkinDefOf.RZ_WeaponkinArms : part == "Legs" ? RZ_WeaponkinDefOf.RZ_WeaponkinLegs : RZ_WeaponkinDefOf.RZ_WeaponkinTail;

        public static bool Is(Pawn p) => RZ_WeaponkinDefOf.RZ_Weaponkin != null && p?.genes?.HasActiveGene(RZ_WeaponkinDefOf.RZ_Weaponkin) == true;

        public static bool HasPart(Pawn p, string part) => Is(p) && PartGene(part) is GeneDef g && p.genes.HasActiveGene(g);

        public static Hediff CurrentForm(Pawn p, string part)
        {
            var defs = FormsOf(part);
            return p.health.hediffSet.hediffs.FirstOrDefault(h => defs.Contains(h.def));
        }

        public static IEnumerable<string> MetalParts(Pawn p) => Parts.Where(x => HasPart(p, x));

        /// <summary>Every ten seconds, from Demihumans.Sync.</summary>
        public static void Sync(Pawn p)
        {
            if (p?.genes == null || p.health == null || RZ_WeaponkinDefOf.RZ_Weaponkin == null) return;
            bool core = Is(p);
            if (!core && !p.health.hediffSet.hediffs.Any(h => h.def.HasModExtension<WeaponkinFormExt>())) return;
            if (core) RollParts(p);
            foreach (string part in Parts)
            {
                bool has = core && HasPart(p, part);
                Hediff cur = CurrentForm(p, part);
                if (has && cur == null)
                {
                    HediffDef d = FormsOf(part).FirstOrDefault();
                    if (d != null) p.health.AddHediff(d);
                }
                else if (!has && cur != null)
                    foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => FormsOf(part).Contains(h.def)).ToList()) p.health.RemoveHediff(h);
            }
        }

        /// <summary>A weaponkin with the core gene and no part genes grows its own (once): which parts, by chance.</summary>
        private static void RollParts(Pawn p)
        {
            if (Parts.Any(x => PartGene(x) != null && p.genes.HasActiveGene(PartGene(x)))) return;
            if (!(p.health.hediffSet.GetFirstHediffOfDef(RZ_WeaponkinDefOf.RZ_WeaponkinBody) is Hediff_WeaponkinBody body) || body.rolled) return;
            body.rolled = true;
            bool xeno = p.genes.Xenogenes.Any(g => g.def == RZ_WeaponkinDefOf.RZ_Weaponkin);
            var want = new List<string>();
            var r = new System.Random(p.thingIDNumber * 7919);
            if (r.NextDouble() < 0.65) want.Add("Arms");
            if (r.NextDouble() < 0.5) want.Add("Tail");
            if (r.NextDouble() < 0.35) want.Add("Legs");
            if (want.Count == 0) want.Add(new[] { "Arms", "Legs", "Tail" }[r.Next(3)]);
            foreach (string part in want)
            {
                GeneDef g = PartGene(part);
                if (g != null && !p.genes.HasActiveGene(g)) p.genes.AddGene(g, xeno);
            }
            // A metal tail shows: Biotech's smooth tail, where there's no tail already.
            if (want.Contains("Tail") && ModsConfig.BiotechActive && DefDatabase<GeneDef>.GetNamedSilentFail("Tail_Smooth") is GeneDef tail
                && !p.genes.GenesListForReading.Any(g => g.def.defName.StartsWith("Tail_")))
                p.genes.AddGene(tail, xeno);
        }

        /// <summary>Frost and ice magic bite weaponkin half again as hard.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (dinfo.Def == null || !Is(victim)) return;
            if (dinfo.Def == DamageDefOf.Frostbite || dinfo.Def.defName == "RZ_MagicIce") dinfo.SetAmount(dinfo.Amount * 1.5f);
        }

        public static void Reforge(Pawn p, HediffDef to)
        {
            WeaponkinFormExt e = to?.GetModExtension<WeaponkinFormExt>();
            if (e == null) return;
            foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => FormsOf(e.part).Contains(h.def)).ToList()) p.health.RemoveHediff(h);
            p.health.AddHediff(to);
            if (RZ_WeaponkinDefOf.RZ_WeaponkinReforging != null)
            {
                Hediff ache = p.health.hediffSet.GetFirstHediffOfDef(RZ_WeaponkinDefOf.RZ_WeaponkinReforging);
                if (ache != null) p.health.RemoveHediff(ache);
                p.health.AddHediff(RZ_WeaponkinDefOf.RZ_WeaponkinReforging);
            }
            p.meleeVerbs?.Notify_PawnDespawned();   // re-pick melee verbs from the new shape
            if (p.Spawned)
            {
                RZSfx.Play("Clash", p.Map, p.DrawPos);
                if (FxManager.On) FxManager.Add(p.Map, new FxBurst { at = FxAnchor.Of(p), col = new Color(0.82f, 0.84f, 0.9f), radius = 0.7f, sparks = 14, silent = true });
                MoteMaker.ThrowText(p.DrawPos, p.Map, to.LabelCap, new Color(0.85f, 0.88f, 0.95f), 2.5f);
            }
        }
    }

    /// <summary>The metal body: it tracks the cold, and remembers whether its parts have been grown.</summary>
    public class Hediff_WeaponkinBody : HediffWithComps
    {
        public bool rolled;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || RZ_WeaponkinDefOf.RZ_WeaponkinChill == null) return;
            float t = Chill(pawn);
            Hediff c = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_WeaponkinDefOf.RZ_WeaponkinChill);
            if (t <= 0f) { if (c != null) pawn.health.RemoveHediff(c); return; }
            if (c == null) c = pawn.health.AddHediff(RZ_WeaponkinDefOf.RZ_WeaponkinChill);
            // The metal follows the cold, a little behind it.
            c.Severity = Mathf.MoveTowards(c.Severity, t, 0.08f);
        }

        /// <summary>How far below their comfort the cold is, 0 to 1 (30 degrees under = locked solid).</summary>
        public static float Chill(Pawn p)
        {
            if (!p.Spawned && p.GetCaravan() == null) return 0f;
            float temp = p.AmbientTemperature;
            float comfy = p.GetStatValue(StatDefOf.ComfyTemperatureMin, true, 600);
            return Mathf.Clamp01((comfy - temp) / 30f);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            Hediff c = RZ_WeaponkinDefOf.RZ_WeaponkinChill == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(RZ_WeaponkinDefOf.RZ_WeaponkinChill);
            if (c != null) pawn.health.RemoveHediff(c);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rolled, "rolled");
        }
    }

    public class CompProperties_Reforge : CompProperties_AbilityEffect
    {
        public CompProperties_Reforge() => compClass = typeof(CompAbilityEffect_Reforge);
    }

    public class CompAbilityEffect_Reforge : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (!Weaponkin.MetalParts(p).Any()) { reason = "RZ_ReforgeNoParts".Translate(); return true; }
            Hediff c = RZ_WeaponkinDefOf.RZ_WeaponkinChill == null ? null : p.health.hediffSet.GetFirstHediffOfDef(RZ_WeaponkinDefOf.RZ_WeaponkinChill);
            if (c != null && c.Severity >= 0.35f) { reason = "RZ_ReforgeCold".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn p = parent.pawn;
            var opts = new List<FloatMenuOption>();
            foreach (string part in Weaponkin.MetalParts(p))
            {
                Hediff cur = Weaponkin.CurrentForm(p, part);
                foreach (HediffDef d in Weaponkin.FormsOf(part))
                {
                    if (cur?.def == d) continue;
                    HediffDef dd = d;
                    opts.Add(new FloatMenuOption(("RZ_ReforgePart_" + part).Translate() + ": " + d.LabelCap, () => Weaponkin.Reforge(p, dd)));
                }
            }
            if (opts.Count > 0 && p.Faction == Faction.OfPlayer) Find.WindowStack.Add(new FloatMenu(opts));
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }
}

namespace ReZeroAuthorities
{
    /// <summary>A weaponkin arrives already shaped: parts grown and weapons formed the moment they're generated.</summary>
    [HarmonyLib.HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_WeaponkinOnGenerate
    {
        public static void Postfix(Pawn __result)
        {
            if (__result?.genes == null || !Weaponkin.Is(__result)) return;
            try { Demihumans.Sync(__result); }
            catch (System.Exception e) { Log.ErrorOnce("[Re:Zero] Weaponkin generation: " + e.Message, 0x52CA1); }
        }
    }
}
