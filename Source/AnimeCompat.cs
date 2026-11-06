using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// Soft integration with Kindred (vampires and werewolves), Jujutsu Kaisen and Isekai RPG Leveling. Nothing here
    /// references those mods directly: every hook is looked up by name at startup and simply stays off if it isn't there.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class AnimeCompat
    {
        // ── Kindred ──
        private static Func<Pawn, bool> isVampire, isGarou;
        // ── JJK ──
        private static Func<Pawn, bool> isCursedSpirit, hasSixEyes, canPerceiveCurses;
        private static Func<Pawn, string> gradeLabel;
        private static MethodInfo hasCEGene;
        // ── Isekai ──
        private static MethodInfo isekaiGet, isekaiGainXP, isekaiRankString;
        private static FieldInfo isekaiStats, isekaiLevel, statInt, statWis;

        public static bool Kindred => isVampire != null;
        public static bool JJK => isCursedSpirit != null;
        public static bool Isekai => isekaiGet != null;
        private static bool On => RZMod.Settings.animeCompat;

        private static Func<Pawn, T> Static<T>(string type, string method, params Type[] args)
        {
            try
            {
                MethodInfo m = AccessTools.Method(AccessTools.TypeByName(type), method, args.Length > 0 ? args : new[] { typeof(Pawn) });
                if (m == null || m.ReturnType != typeof(T)) return null;
                if (m.GetParameters().Length == 1) return (Func<Pawn, T>)Delegate.CreateDelegate(typeof(Func<Pawn, T>), m);
                return p => (T)m.Invoke(null, new object[] { p }.Concat(m.GetParameters().Skip(1).Select(x => x.DefaultValue)).ToArray());
            }
            catch { return null; }
        }

        static AnimeCompat()
        {
            try
            {
                if (AccessTools.TypeByName("Kindred.KindredUtility") != null)
                {
                    isVampire = Static<bool>("Kindred.KindredUtility", "IsVampire");
                    isGarou = Static<bool>("Kindred.KindredGarou", "IsGarou");
                    Log.Message("[Re:Zero] Kindred found: vampires and Garou now feel the world's Od, fire and spirits.");
                }
                if (AccessTools.TypeByName("JJKMod.CursedSpiritUtility") != null)
                {
                    isCursedSpirit = Static<bool>("JJKMod.CursedSpiritUtility", "IsCursedSpirit");
                    canPerceiveCurses = Static<bool>("JJKMod.CursedSpiritUtility", "CanPerceiveCursedSpirits");
                    hasSixEyes = Static<bool>("JJKMod.JJKGeneUtility", "HasSixEyes");
                    gradeLabel = Static<string>("JJKMod.SorcererGradeUtility", "GetGradeLabelForPawn");
                    hasCEGene = AccessTools.Method(AccessTools.TypeByName("JJKMod.JJKGeneUtility"), "HasCursedEnergyGene");
                    Log.Message("[Re:Zero] Jujutsu Kaisen found: cursed energy and Od now answer to each other.");
                }
                Type comp = AccessTools.TypeByName("IsekaiLeveling.IsekaiComponent");
                if (comp != null)
                {
                    isekaiGet = AccessTools.Method(comp, "GetCached", new[] { typeof(Pawn) });
                    isekaiGainXP = AccessTools.Method(comp, "GainXP", new[] { typeof(int), typeof(string) });
                    isekaiRankString = AccessTools.Method(comp, "GetRankString");
                    isekaiStats = AccessTools.Field(comp, "stats");
                    isekaiLevel = AccessTools.Field(comp, "currentLevel");
                    Type alloc = AccessTools.TypeByName("IsekaiLeveling.IsekaiStatAllocation");
                    statInt = alloc == null ? null : AccessTools.Field(alloc, "intelligence");
                    statWis = alloc == null ? null : AccessTools.Field(alloc, "wisdom");
                    RegisterRanks();
                    Log.Message("[Re:Zero] Isekai RPG Leveling found: the world's monsters are ranked, and deeds pay experience.");
                }
            }
            catch (Exception e) { Log.Warning("[Re:Zero] Anime mod integration could not start: " + e.Message); }
        }

        // ───────────── queries ─────────────

        private static bool Safe(Func<Pawn, bool> f, Pawn p)
        {
            if (f == null || p == null || !On) return false;
            try { return f(p); } catch { return false; }
        }

        public static bool Vampire(Pawn p) => Safe(isVampire, p);
        public static bool Garou(Pawn p) => Safe(isGarou, p);
        public static bool CursedSpirit(Pawn p) => Safe(isCursedSpirit, p);
        public static bool SixEyes(Pawn p) => Safe(hasSixEyes, p);
        public static bool SeesCurses(Pawn p) => Safe(canPerceiveCurses, p);

        public static bool Sorcerer(Pawn p)
        {
            if (hasCEGene == null || p?.genes == null || !On) return false;
            try { return (bool)hasCEGene.Invoke(null, new object[] { p, false }); } catch { return false; }
        }

        private static object IsekaiComp(Pawn p)
        {
            if (isekaiGet == null || p == null || !On) return null;
            try { return isekaiGet.Invoke(null, new object[] { p }); } catch { return null; }
        }

        public static void GiveXP(Pawn p, int amount, string why)
        {
            object c = IsekaiComp(p);
            if (c == null || isekaiGainXP == null || amount <= 0) return;
            try { isekaiGainXP.Invoke(c, new object[] { amount, why }); } catch { }
        }

        private static int Stat(Pawn p, FieldInfo f)
        {
            object c = IsekaiComp(p);
            if (c == null || f == null || isekaiStats == null) return 5;
            try { object s = isekaiStats.GetValue(c); return s == null ? 5 : (int)f.GetValue(s); } catch { return 5; }
        }

        // ───────────── Isekai: ranks and experience ─────────────

        private static void RegisterRanks()
        {
            Type reg = AccessTools.TypeByName("IsekaiLeveling.MobRanking.AuthoredCreatureRanks");
            Type tierT = AccessTools.TypeByName("IsekaiLeveling.MobRanking.MobRankTier");
            MethodInfo register = reg == null ? null : AccessTools.Method(reg, "Register");
            if (register == null || tierT == null) return;
            void R(string race, string tier)
            {
                try { register.Invoke(null, new object[] { race, Enum.Parse(tierT, tier) }); } catch { }
            }
            // The Great Witchbeasts are calamities a nation answers; the Dragon is above them all.
            R("RZ_WhiteWhale", "Nation");
            R("RZ_BlackSerpent", "Nation");
            R("RZ_GreatRabbit", "C");
            R("RZ_WhiteWhaleClone", "S");
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (d.race == null) continue;
                DragonExt e = Dragons.Ext(d);
                if (e != null && e.trueDragon) R(d.defName, d.defName.Contains("Volcanica") ? "Nation" : "SSS");
            }
        }

        public static void RequestKept(Map map, int renown)
        {
            if (!Isekai || map == null) return;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) GiveXP(p, 150 * Mathf.Max(1, renown), "a kept request");
        }

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!On || !(dinfo?.Instigator is Pawn k) || k.Faction != Faction.OfPlayer) return;
            if (Isekai)
            {
                int xp = 0;
                if (victim.kindDef == WitchCultDefs.Archbishop) xp = 1500;
                else if (victim.kindDef?.defName == "RZ_WhiteWhale" || victim.kindDef?.defName == "RZ_BlackSerpent") xp = 4000;
                else if (Dragons.IsTrueDragon(victim)) xp = 3000;
                else if (WitchFactorUtility.FactorsOf(victim).Any()) xp = 1200;
                if (xp > 0) GiveXP(k, xp, victim.LabelShortCap);
            }
        }

        // ───────────── mana ─────────────

        private static readonly Dictionary<int, (int tick, float cap, float regen, float cost)> manaCache = new Dictionary<int, (int, float, float, float)>();

        private static (float cap, float regen, float cost) Mana(Pawn p)
        {
            if (p == null || !On || !(Kindred || JJK || Isekai)) return (1f, 1f, 1f);
            int now = Find.TickManager?.TicksGame ?? 0;
            if (manaCache.TryGetValue(p.thingIDNumber, out var c) && now - c.tick < 2500 && now >= c.tick) return (c.cap, c.regen, c.cost);
            float cap = 1f, regen = 1f, cost = 1f;
            if (Isekai)
            {
                // Intelligence deepens the Gate; wisdom lets it breathe.
                cap *= 1f + Mathf.Clamp(0.01f * (Stat(p, statInt) - 5), 0f, 1.5f);
                regen *= 1f + Mathf.Clamp(0.01f * (Stat(p, statWis) - 5), 0f, 1.5f);
            }
            if (JJK)
            {
                // Cursed energy and Od are two names for the same well.
                if (Sorcerer(p)) regen *= 1.25f;
                if (SixEyes(p)) cost *= 0.6f;
            }
            if (Kindred && Vampire(p)) { regen *= 0.5f; cap *= 1.2f; }   // dead Od: deep, and slow to refill
            manaCache[p.thingIDNumber] = (now, cap, regen, cost);
            return (cap, regen, cost);
        }

        public static float CapacityFactor(Pawn p) => Mana(p).cap;
        public static float RegenFactor(Pawn p) => Mana(p).regen;
        public static float CostFactor(Pawn p) => Mana(p).cost;

        // ───────────── combat and spirits ─────────────

        private static readonly HashSet<string> FireDamage = new HashSet<string> { "RZ_MagicFire", "Flame", "Burn", "RZ_DragonBreath" };

        public static void PreHit(Pawn victim, ref DamageInfo dinfo)
        {
            if (!On || dinfo.Def == null) return;
            // Kindred dread fire, and the Od-fire of the world burns them worse than most.
            if (Kindred && FireDamage.Contains(dinfo.Def.defName) && Vampire(victim)) dinfo.SetAmount(dinfo.Amount * 1.4f);
            // Garou smell the Wyrm on witchbeasts, the Witch Cult and Witch Factor bearers.
            if (Kindred && dinfo.Instigator is Pawn by && Garou(by) &&
                (Witchbeasts.IsBeast(victim) || victim.Faction != null && victim.Faction == WitchCultDefs.Get() || WitchFactorUtility.FactorsOf(victim).Any()))
                dinfo.SetAmount(dinfo.Amount * 1.25f);
        }

        /// <summary>Spirits shy from the dead; they gather to Garou the way Gaia's spirits do.</summary>
        public static float ContractFactor(Pawn p)
        {
            if (!On) return 1f;
            if (Vampire(p)) return 0.3f;
            if (Garou(p)) return 1.2f;
            if (SixEyes(p)) return 1.15f;
            return 1f;
        }

        /// <summary>Kills that count for a witchbeast bounty: witchbeasts, and with JJK, cursed spirits.</summary>
        public static bool CountsAsBeast(Pawn p) => Witchbeasts.IsBeast(p) || CursedSpirit(p);

        // ───────────── Six Eyes ─────────────

        /// <summary>Hourly: the Six Eyes see Od itself, so presence erasure and recognition-blocking don't hide anyone from them.</summary>
        public static void Hourly(Map map)
        {
            if (!JJK || !On || map == null) return;
            List<Pawn> seers = map.mapPawns.FreeColonistsSpawned.Where(SixEyes).ToList();
            if (seers.Count == 0) return;
            foreach (Pawn o in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (!o.HostileTo(Faction.OfPlayer) || !seers.Any(s => s.Position.InHorDistOf(o.Position, 30f))) continue;
                Hediff h = RZ_ShinobiDefOf.RZ_PresenceErased == null ? null : o.health.hediffSet.GetFirstHediffOfDef(RZ_ShinobiDefOf.RZ_PresenceErased);
                if (h == null) continue;
                o.health.RemoveHediff(h);
                if (map == Find.CurrentMap) MoteMaker.ThrowText(o.DrawPos, map, "RZ_Compat_SixEyesSee".Translate(), new Color(0.55f, 0.85f, 1f), 3f);
            }
        }

        // ───────────── registry lines ─────────────

        public static IEnumerable<string> Marks(Pawn p)
        {
            if (!On) yield break;
            if (Vampire(p)) yield return "RZ_Compat_Vampire".Translate();
            if (Garou(p)) yield return "RZ_Compat_Garou".Translate();
            if (JJK && Sorcerer(p) && gradeLabel != null)
            {
                string g = null;
                try { g = gradeLabel(p); } catch { }
                if (!g.NullOrEmpty()) yield return "RZ_Compat_Grade".Translate(g);
            }
            if (SixEyes(p)) yield return "RZ_Compat_SixEyes".Translate();
            object c = IsekaiComp(p);
            if (c != null && isekaiLevel != null)
            {
                string rank = null;
                int lvl = 0;
                try { lvl = (int)isekaiLevel.GetValue(c); rank = isekaiRankString?.Invoke(c, null) as string; } catch { }
                if (lvl > 1) yield return "RZ_Compat_Level".Translate(lvl, rank ?? "?");
            }
        }
    }

    /// <summary>The Six Eyes' hourly sweep, one map at a time.</summary>
    public class AnimeCompatMap : MapComponent
    {
        public AnimeCompatMap(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 2500 != 1555 || !AnimeCompat.JJK) return;
            try { AnimeCompat.Hourly(map); }
            catch (Exception e) { Log.ErrorOnce("[Re:Zero] Six Eyes sweep failed: " + e, 0x52C94); }
        }
    }
}
