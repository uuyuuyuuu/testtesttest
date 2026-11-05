using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The rest of the Divine Protections: most of Reinhard's long list, and the odd ones from around the story.
    // Pure stat bundles live only in XML; everything that has to watch for something is here.

    [DefOf]
    public static class RZ_DP2DefOf
    {
        public static TraitDef RZ_DP_PhoenixNext;
        public static TraitDef RZ_DP_ArrowStriking;
        public static TraitDef RZ_DP_AntiMalignance;
        public static TraitDef RZ_DP_FireAvoidance;
        public static TraitDef RZ_DP_WindAbsorption;
        public static TraitDef RZ_DP_MudSlippage;
        public static TraitDef RZ_DP_WaterDrainage;
        public static TraitDef RZ_DP_DarknessNullification;
        public static TraitDef RZ_DP_LightDisentanglement;
        public static TraitDef RZ_DP_Initiative;
        public static TraitDef RZ_DP_FirstSight;
        public static TraitDef RZ_DP_SecondComing;
        public static TraitDef RZ_DP_TearySkies;
        public static TraitDef RZ_DP_BlueSkies;
        public static TraitDef RZ_DP_NightSkies;
        public static TraitDef RZ_DP_NewSkies;
        public static TraitDef RZ_DP_UnarmedCombat;
        public static TraitDef RZ_DP_Lakes;
        public static TraitDef RZ_DP_Fog;
        public static TraitDef RZ_DP_LightningCloud;
        public static TraitDef RZ_DP_Fireplay;
        public static TraitDef RZ_DP_Waterplay;
        public static TraitDef RZ_DP_WaterAvoidance;
        public static TraitDef RZ_DP_Nightmares;
        public static TraitDef RZ_DP_Sunburn;
        public static TraitDef RZ_DP_BallBalancing;
        public static TraitDef RZ_DP_SheddingBlood;
        public static TraitDef RZ_DP_Drafts;
        public static TraitDef RZ_DP_Detoxification;
        public static TraitDef RZ_DP_Panacea;
        public static TraitDef RZ_DP_ChildOfWind;
        public static TraitDef RZ_DP_Instruction;
        public static TraitDef RZ_DP_Vegetation;
        public static TraitDef RZ_DP_Sandplay;
        public static TraitDef RZ_DP_Laundry;
        public static HediffDef RZ_PhoenixNextSpent;
        public static HediffDef RZ_DPMemory;
        public static HediffDef RZ_DP_SkyBlessing;
        public static HediffDef RZ_DP_UnarmedActive;
        public static HediffDef RZ_DP_BloodFury;
        public static HediffDef RZ_DP_EscapeRoute;
        public static HediffDef RZ_DP_SureFooted;
        public static HediffDef RZ_DP_FogSight;
        public static HediffDef RZ_DP_Instructed;
        static RZ_DP2DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DP2DefOf));
    }

    /// <summary>Who has hit this pawn before, and who they've already struck: for First Sight, Second Coming and Initiative.</summary>
    public class Hediff_DPMemory : HediffWithComps
    {
        public HashSet<int> seen = new HashSet<int>();
        public Dictionary<int, int> hits = new Dictionary<int, int>();
        public HashSet<int> engaged = new HashSet<int>();

        public override bool Visible => false;

        public static Hediff_DPMemory Of(Pawn p) =>
            (Hediff_DPMemory)(p.health.hediffSet.GetFirstHediffOfDef(RZ_DP2DefOf.RZ_DPMemory) ?? p.health.AddHediff(RZ_DP2DefOf.RZ_DPMemory));

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref seen, "seen", LookMode.Value);
            Scribe_Collections.Look(ref hits, "hits", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref engaged, "engaged", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { seen ??= new HashSet<int>(); hits ??= new Dictionary<int, int>(); engaged ??= new HashSet<int>(); }
        }
    }

    public static class DPMore
    {
        private static bool Has(Pawn p, TraitDef t) => DivineProtections.Has(p, t);

        [System.ThreadStatic] private static bool reflecting;

        private static bool CanReact(Pawn p) => !p.Downed && p.stances?.stunner?.Stunned != true && !(p.InBed() && p.jobs?.curDriver?.asleep == true);

        private static void Text(Pawn p, string key, Color c)
        {
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, key.Translate(), c, 1.6f);
        }

        /// <summary>Victim and attacker effects. Returns true when the hit is cancelled.</summary>
        public static bool OnDamage(Pawn victim, ref DamageInfo dinfo, Pawn attacker, bool authority)
        {
            DamageDef d = dinfo.Def;
            MagicDamage magic = d.GetModExtension<MagicDamage>();

            // Lightning Cloud: lightning never strikes them.
            if (d == DamageDefOf.Flame && attacker == null && Has(victim, RZ_DP2DefOf.RZ_DP_LightningCloud) && LightningStrikes.Recent(victim)) return true;
            // Sunburn: no burn of any kind (an Authority's black flames excepted).
            if (!authority && (d == DamageDefOf.Burn || d == DamageDefOf.Flame || magic?.element == ManaElement.Fire) && Has(victim, RZ_DP2DefOf.RZ_DP_Sunburn))
            {
                Text(victim, "RZ_Unburnt", new Color(1f, 0.8f, 0.5f));
                return true;
            }
            if (d.isExplosive && Has(victim, RZ_DP2DefOf.RZ_DP_Fireplay)) dinfo.SetAmount(dinfo.Amount * 0.3f);

            // The element-specific protections against magic.
            if (magic != null)
            {
                if (d.isRanged && Has(victim, RZ_DP2DefOf.RZ_DP_BallBalancing) && Rand.Chance(0.6f)) { Text(victim, "RZ_Deflected", Color.white); return true; }
                float f = 1f;
                switch (magic.element)
                {
                    case ManaElement.Fire: if (Has(victim, RZ_DP2DefOf.RZ_DP_FireAvoidance)) f *= 0.2f; break;
                    case ManaElement.Earth: if (Has(victim, RZ_DP2DefOf.RZ_DP_MudSlippage)) f *= 0.2f; break;
                    case ManaElement.Yin: if (Has(victim, RZ_DP2DefOf.RZ_DP_DarknessNullification)) f *= 0.2f; break;
                    case ManaElement.Wind:
                        if (Has(victim, RZ_DP2DefOf.RZ_DP_WindAbsorption))
                        {
                            f *= 0.2f;
                            Need_Mana n = ManaUtility.GateOf(victim)?.Need;
                            if (n != null) n.CurLevel += dinfo.Amount * 0.01f;   // and the wind feeds them
                        }
                        break;
                    case ManaElement.Water:
                        if (Has(victim, RZ_DP2DefOf.RZ_DP_WaterAvoidance)) f *= 0.5f;
                        if (Has(victim, RZ_DP2DefOf.RZ_DP_Waterplay)) f *= 0.5f;
                        if (Has(victim, RZ_DP2DefOf.RZ_DP_WaterDrainage))
                        {
                            float back = dinfo.Amount * f * 0.8f;
                            f *= 0.2f;
                            if (!reflecting && attacker != null && attacker != victim && back > 0.5f)
                            {
                                reflecting = true;
                                try { attacker.TakeDamage(new DamageInfo(d, back, 0f, -1f, victim)); }
                                finally { reflecting = false; }
                                Text(victim, "RZ_Reflected", new Color(0.6f, 0.8f, 1f));
                            }
                        }
                        break;
                }
                if (f < 1f) dinfo.SetAmount(dinfo.Amount * f);
            }

            if (attacker == null || attacker == victim || authority) return false;

            // First Sight: an attack they've never seen before, they know how to dodge. Second Coming: one they've seen twice, even faster.
            bool watch = Has(victim, RZ_DP2DefOf.RZ_DP_FirstSight) || Has(victim, RZ_DP2DefOf.RZ_DP_SecondComing);
            if (watch && CanReact(victim))
            {
                Hediff_DPMemory mem = Hediff_DPMemory.Of(victim);
                int id = attacker.thingIDNumber;
                mem.hits.TryGetValue(id, out int n);
                mem.hits[id] = n + 1;
                if (Has(victim, RZ_DP2DefOf.RZ_DP_FirstSight) && mem.seen.Add(id)) { Text(victim, "RZ_Foreseen", new Color(0.85f, 0.8f, 0.5f)); return true; }
                if (Has(victim, RZ_DP2DefOf.RZ_DP_SecondComing) && n >= 2 && Rand.Chance(0.6f)) { Text(victim, "RZ_Evaded", new Color(0.85f, 0.8f, 0.5f)); return true; }
            }

            // Initiative: their first blow on any opponent always counts.
            if (Has(attacker, RZ_DP2DefOf.RZ_DP_Initiative) && Hediff_DPMemory.Of(attacker).engaged.Add(victim.thingIDNumber))
                dinfo.SetAmount(dinfo.Amount * 1.5f);
            return false;
        }

        /// <summary>Hediffs some protections simply refuse.</summary>
        public static bool Refuses(Pawn p, HediffDef def)
        {
            if (!DivineProtections.HasAny(p)) return false;
            // Anti-Malignance: no magic buff, no magic debuff, no curse, no miasma.
            if (Has(p, RZ_DP2DefOf.RZ_DP_AntiMalignance) && AntiMalignanceBlocks.Contains(def.defName)) return true;
            if (Has(p, RZ_DP2DefOf.RZ_DP_DarknessNullification) && (def.defName == "RZ_Shamak" || def.defName == "RZ_DarknessSleep") && Rand.Chance(0.8f)) return true;
            if (Has(p, RZ_DP2DefOf.RZ_DP_Nightmares) && def.defName == "RZ_WhaleMist") return true;
            bool disease = def.CompProps<HediffCompProperties_Immunizable>() != null && !def.defName.StartsWith("RZ_");
            if (disease && Has(p, RZ_DP2DefOf.RZ_DP_Panacea)) return true;
            if (disease && Has(p, RZ_DP2DefOf.RZ_DP_ChildOfWind) && Rand.Chance(0.7f)) return true;
            if (Has(p, RZ_DP2DefOf.RZ_DP_Detoxification) && (def.defName == "DrugOverdose" || def.defName == "Hangover" || def.chemicalNeed != null || (def == HediffDefOf.ToxicBuildup && Rand.Chance(0.8f)))) return true;
            return false;
        }

        private static readonly HashSet<string> AntiMalignanceBlocks = new HashSet<string>
        {
            "RZ_Shamak", "RZ_DarknessSleep", "RZ_Murak", "RZ_YangBlessing", "RZ_Chilled", "RZ_WolgarmCurse",
            "RZ_WhaleMist", "RZ_BlindSpot", "RZ_DeathGodMark",
            // curse arts
            "RZ_CurseMark", "RZ_CursePain", "RZ_OrbBound", "RZ_OathMark", "RZ_CurseDoll", "RZ_CurseOfThorns", "RZ_KillingCurse", "RZ_DragonBloodCurse",
        };

        /// <summary>Called from the protection ticker every 250 ticks.</summary>
        public static void Tick(Pawn pawn, bool longTick)
        {
            Map map = pawn.MapHeld;
            bool outside = pawn.Spawned && !pawn.Position.Roofed(map);
            int hour = map != null ? GenLocalDate.HourOfDay(map) : 12;
            WeatherDef w = map?.weatherManager.curWeather;

            bool sky = outside && w != null && (
                (Has(pawn, RZ_DP2DefOf.RZ_DP_TearySkies) && w.rainRate > 0f) ||
                (Has(pawn, RZ_DP2DefOf.RZ_DP_BlueSkies) && w.rainRate <= 0f && w.accuracyMultiplier >= 0.99f && map.skyManager.CurSkyGlow > 0.6f) ||
                (Has(pawn, RZ_DP2DefOf.RZ_DP_NightSkies) && (hour >= 20 || hour < 5)) ||
                (Has(pawn, RZ_DP2DefOf.RZ_DP_NewSkies) && hour >= 5 && hour < 9));
            Toggle(pawn, RZ_DP2DefOf.RZ_DP_SkyBlessing, sky);
            Toggle(pawn, RZ_DP2DefOf.RZ_DP_UnarmedActive, Has(pawn, RZ_DP2DefOf.RZ_DP_UnarmedCombat) && pawn.equipment != null && pawn.equipment.Primary == null);
            Toggle(pawn, RZ_DP2DefOf.RZ_DP_EscapeRoute, Has(pawn, RZ_DP2DefOf.RZ_DP_Drafts) && Witchbeasts.Health(pawn) < 0.5f);
            Toggle(pawn, RZ_DP2DefOf.RZ_DP_FogSight, Has(pawn, RZ_DP2DefOf.RZ_DP_Fog) && w != null && w.accuracyMultiplier < 0.95f);
            TerrainDef terrain = pawn.Spawned ? pawn.Position.GetTerrain(map) : null;
            Toggle(pawn, RZ_DP2DefOf.RZ_DP_SureFooted, terrain != null &&
                ((Has(pawn, RZ_DP2DefOf.RZ_DP_Lakes) && terrain.IsWater) || (Has(pawn, RZ_DP2DefOf.RZ_DP_Sandplay) && terrain.defName.Contains("Sand"))));

            // Shedding Blood: the more they bleed, the stronger they get.
            if (Has(pawn, RZ_DP2DefOf.RZ_DP_SheddingBlood))
            {
                float blood = (pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss)?.Severity ?? 0f) + 0.04f * pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Count();
                Hediff fury = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_DP2DefOf.RZ_DP_BloodFury);
                if (blood > 0.05f) { fury ??= pawn.health.AddHediff(RZ_DP2DefOf.RZ_DP_BloodFury); fury.Severity = Mathf.Clamp01(blood); }
                else if (fury != null) pawn.health.RemoveHediff(fury);
            }

            // Instruction: anyone learning near them learns faster.
            if (Has(pawn, RZ_DP2DefOf.RZ_DP_Instruction) && pawn.Spawned)
                foreach (Pawn s in GenRadial.RadialDistinctThingsAround(pawn.Position, map, 6f, true).OfType<Pawn>())
                    if (s != pawn && s.RaceProps.Humanlike && s.Faction == pawn.Faction && !s.health.hediffSet.HasHediff(RZ_DP2DefOf.RZ_DP_Instructed))
                        s.health.AddHediff(RZ_DP2DefOf.RZ_DP_Instructed);

            if (!longTick) return;
            // Vegetation: plants nearby grow with new life.
            if (Has(pawn, RZ_DP2DefOf.RZ_DP_Vegetation) && pawn.Spawned)
                foreach (Plant pl in GenRadial.RadialDistinctThingsAround(pawn.Position, map, 6f, true).OfType<Plant>())
                    if (pl.Growth < 1f) pl.Growth = Mathf.Min(1f, pl.Growth + 0.03f);
            // Laundry: even blood-soaked clothes come clean.
            if (Has(pawn, RZ_DP2DefOf.RZ_DP_Laundry) && pawn.apparel != null)
                foreach (Apparel a in pawn.apparel.WornApparel) if (a.WornByCorpse) a.WornByCorpse = false;
        }

        private static void Toggle(Pawn p, HediffDef def, bool on)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (on && h == null) p.health.AddHediff(def);
            else if (!on && h != null) p.health.RemoveHediff(h);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff), new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class Patch_AddHediff_Refuse
    {
        public static bool Prefix(Hediff hediff, Pawn ___pawn)
        {
            try { return hediff?.def == null || ___pawn == null || !DPMore.Refuses(___pawn, hediff.def); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Protection hediff filter failed: {e}", 0x52A50); return true; }
        }
    }

    /// <summary>Remembers where lightning just struck, for the Lightning Cloud's protection.</summary>
    [HarmonyPatch(typeof(WeatherEvent_LightningStrike), nameof(WeatherEvent_LightningStrike.DoStrike))]
    public static class LightningStrikes
    {
        private static IntVec3 cell = IntVec3.Invalid;
        private static int tick = -1, mapId = -1;

        public static void Prefix(IntVec3 strikeLoc, Map map)
        {
            cell = strikeLoc;
            tick = Find.TickManager.TicksGame;
            mapId = map?.uniqueID ?? -1;
        }

        public static bool Recent(Pawn p) => p.Spawned && p.Map.uniqueID == mapId && Find.TickManager.TicksGame - tick <= 2 && p.Position.InHorDistOf(cell, 4f);
    }

    /// <summary>Air Dashing: kick off the air itself and fly to a spot.</summary>
    public class CompAbilityEffect_AirDash : CompAbilityEffect_DP
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))
            {
                if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            JumpUtility.DoJump(parent.pawn, target, null, parent.verb.verbProps, parent, target, null);
        }
    }
}
