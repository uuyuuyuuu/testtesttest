using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Enemy magic. Every Authority, spell and art is marked aiCanUse=false, because most of them need a player's judgement
    // (who to eat, what to read, which memory to wear). This gives raiders and other hostiles a curated set they can
    // use well on their own: offensive spells and Authorities at whoever is fighting them, self-buffs once a fight is on,
    // healing when they're hurt, and Gluttony's mouths for anyone who goes down.

    public enum AIUse { Attack, AttackDowned, SelfInFight, SelfWhenHurt, Heal }

    public static class AICasting
    {
        private static Dictionary<AbilityDef, AIUse> profiles;

        private static readonly string[] Attack =
        {
            "RZ_UnseenHands", "RZ_InvisibleProvidence", "RZ_UnseenSeize", "RZ_WitchsHands", "RZ_CrushingWeight", "RZ_PressDown",
            "RZ_EyeFamine", "RZ_EyeApastia", "RZ_ResonanceWrath", "RZ_ResonanceSorrow", "RZ_SharedSenses", "RZ_LethalCaptivation",
            "RZ_BlackFlames", "RZ_Judgment", "RZ_MassJudgment", "RZ_ShadowTendrils", "RZ_ShadowHeart", "RZ_DevouringShadow",
            "RZ_RewriteBuried", "RZ_CompressCrush", "RZ_Feat_UltimatePalm", "RZ_Devour", "RZ_Transfigure", "RZ_Curse_Thorns",
            "RZ_DPA_Coerce", "RZ_YangThrow", "RZ_FiendSlash", "RZ_StarBeam", "RZ_StoppedWind", "RZ_StoppedEarth", "RZ_SendFlying", "RZ_UnseenFist", "RZ_UnseenChop", "RZ_UnseenSlam", "RZ_UnseenBarrage", "RZ_JoinedHands", "RZ_ThrowFireLagmite", "RZ_Jiwald", "RZ_ElJiwald", "RZ_AlJiwald", "RZ_Lightning", "RZ_UlGora", "RZ_AlClauzeria", "RZ_OlShamak", "RZ_RingFireball", "RZ_InfiniteHellsSnipe", "RZ_HellsSnipeArt", "RZ_AlClarista",
            "RZ_DK_WindStrike", "RZ_DK_ThunderKick", "RZ_ArmFlurry", "RZ_HurlHatchet", "RZ_Grapple", "RZ_ThreadIaido", "RZ_DPA_Paralyze", "RZ_RoaringWave", "RZ_EvilEye_Binding", "RZ_EvilEye_Withering", "RZ_EvilEye_Bewitch", "RZ_EvilEye_Pride", "RZ_EvilEye_Vainglory", "RZ_EvilEye_Avarice", "RZ_EvilEye_Mark", "RZ_ShatterPebble", "RZ_RingFinger", "RZ_CentaurJavelin", "RZ_DPA_EarthBurst", "RZ_DA_Breath", "RZ_DA_RuptureSpace", "RZ_DA_WingBlades",
        };
        private static readonly string[] Downed = { "RZ_EatName", "RZ_EatMemories", "RZ_TenCommandments" };
        private static readonly string[] SelfFight =
        {
            "RZ_LionsHeart", "RZ_HeartOfWrath", "RZ_BeastLimbs", "RZ_DragonForm", "RZ_ShadowVeil", "RZ_HectorField",
            "RZ_FaithfulShield", "RZ_DPA_Conceal", "RZ_SecondShift", "RZ_Curse_KillingWeave", "RZ_HandCocoon", "RZ_ManifestHands", "RZ_MentalContamination", "RZ_FlowMethod", "RZ_MultiBarrier", "RZ_AlCranvel", "RZ_Cloning", "RZ_Afterimage", "RZ_SpatialDistortion", "RZ_Feat_BloodOni", "RZ_FacelessVeil", "RZ_Heartstop", "RZ_WrathSprint", "RZ_Misperceive", "RZ_BattleForm", "RZ_DK_LightningMantle", "RZ_DPA_EarthShield", "RZ_WindShroudArt", "RZ_BeastArms", "RZ_EvilEye_Absorb", "RZ_Silence", "RZ_Detour", "RZ_LionsHowl", "RZ_RemendisStyle",
        };
        private static readonly string[] SelfHurt = { "RZ_Regenerate", "RZ_MendingQuake" };
        private static readonly string[] Heals = { "RZ_WaterHealing", "RZ_YangHealing", "RZ_UlYangHealing", "RZ_AlYang" };

        public static Dictionary<AbilityDef, AIUse> Profiles
        {
            get
            {
                if (profiles != null) return profiles;
                profiles = new Dictionary<AbilityDef, AIUse>();
                void Add(IEnumerable<string> names, AIUse use)
                {
                    foreach (string n in names) { AbilityDef d = DefDatabase<AbilityDef>.GetNamedSilentFail(n); if (d != null) profiles[d] = use; }
                }
                Add(Attack, AIUse.Attack);
                Add(Downed, AIUse.AttackDowned);
                Add(SelfFight, AIUse.SelfInFight);
                Add(SelfHurt, AIUse.SelfWhenHurt);
                Add(Heals, AIUse.Heal);
                // Every offensive spell: the bolts and the blasts.
                foreach (AbilityDef d in DefDatabase<AbilityDef>.AllDefsListForReading)
                    if (d.hostile && d.HasModExtension<SpellInfo>() && d.comps != null && d.comps.Any(c => c is CompProperties_SpellBolt || c is CompProperties_SpellArea || c is CompProperties_IcePillars || c is CompProperties_IceFlower))
                        profiles[d] = AIUse.Attack;
                // Ice Brand Arts that make sense thrown at the nearest enemy.
                foreach (AbilityDef d in DefDatabase<AbilityDef>.AllDefsListForReading)
                    if (d.comps != null && d.comps.Any(c => c is CompProperties_IceArt ia && (ia.art == IceArt.IcicleLine || ia.art == IceArt.Soldiers) || c is CompProperties_HundredFelled hf && !hf.gale
                                                     || c is CompProperties_InsectArt ia2 && !ia2.organ && ia2.kind != InsectKind.Wings
                                                     || c is CompProperties_ShinobiArt sa && (sa.art == ShinobiArt.Kunai || sa.art == ShinobiArt.Shuriken || sa.art == ShinobiArt.Bombs || sa.art == ShinobiArt.SteelThread || sa.art == ShinobiArt.PoisonPalm || sa.art == ShinobiArt.PressurePoint)
                                                     || c is CompProperties_EaterArt ea && (ea.art == EaterArt.FlameBurst || ea.art == EaterArt.FlameFist || ea.art == EaterArt.GalePalm || ea.art == EaterArt.WaterJet || ea.art == EaterArt.LightBelt || ea.art == EaterArt.Crystals)
                                                     || c is CompProperties_SaintArt sw && sw.art == SaintArt.HeavenlySlash
                                                     || c is CompProperties_CecilusArt ce && ce.art == CecilusArt.CloudCutting
                                                     || c is CompProperties_HalibelArt ha && ha.art == HalibelArt.EarthDrag
                                                     || c is CompProperties_GlutArt ga && ga.art != GlutArt.BloodOni && ga.art != GlutArt.RuiSplit && ga.art != GlutArt.RuiAttach && ga.art != GlutArt.AstralEclipse
                                                     || c is CompProperties_BrideArt br && br.art == BrideArt.Gaze
                                                     || c is CompProperties_PandoraArt pa && (pa.art == PandoraArt.Deceive || pa.art == PandoraArt.NeverCame)
                                                     || c is CompProperties_CapellaArt ca2 && ca2.art == CapellaArt.BelovedFace
                                                     || c is CompProperties_MiscArt ma && (ma.art == MiscArt.Musa || ma.art == MiscArt.ElMusa || ma.art == MiscArt.Hypnosis || ma.art == MiscArt.MassSleep)))
                        profiles[d] = AIUse.Attack;
                return profiles;
            }
        }

        public static bool HasAny(Pawn p)
        {
            List<Ability> list = p.abilities?.abilities;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++) if (Profiles.ContainsKey(list[i].def)) return true;
            return false;
        }

        /// <summary>Try to use one ability now. True if a cast was started.</summary>
        public static bool TryCast(Pawn p, List<Pawn> foes)
        {
            List<Ability> list = p.abilities.abilities;
            float hp = Witchbeasts.Health(p);
            foreach (Ability a in list.InRandomOrder())
            {
                if (!Profiles.TryGetValue(a.def, out AIUse use) || a.OnCooldown || !a.CanCast) continue;
                if (a.GizmoDisabled(out _)) continue;
                if (Guarded(a)) continue;
                // A sensible caster doesn't tear their own Gate or snap under their Authority's strain.
                CompAbilityEffect_Spell spell = a.CompOfType<CompAbilityEffect_Spell>();
                if (spell != null) { Hediff_Gate g = ManaUtility.GateOf(p); if (g == null || spell.Cost(g) > g.Mana) continue; }
                else if (Compatibility.SourceOf(p, a.def) != null && WitchFactorUtility.GetStrain(p) > 0.8f) continue;
                LocalTargetInfo t = Choose(p, a, use, foes, hp);
                if (!t.IsValid) continue;
                if (!a.verb.ValidateTarget(t, false)) continue;
                Job job = a.GetJob(t, t);
                if (job == null) continue;
                p.jobs.StartJob(job, JobCondition.InterruptForced);
                return true;
            }
            return false;
        }

        private static bool Guarded(Ability a)
        {
            if (a.comps == null) return false;
            for (int i = 0; i < a.comps.Count; i++) if (a.comps[i] is IAIGuard g && g.AISkip) return true;
            return false;
        }

        private static LocalTargetInfo Choose(Pawn p, Ability a, AIUse use, List<Pawn> foes, float hp)
        {
            float range = a.verb?.verbProps?.range ?? 1.9f;
            bool los = a.verb?.verbProps?.requireLineOfSight ?? true;
            switch (use)
            {
                case AIUse.Attack:
                {
                    // The nearest standing enemy in reach, now and then a random one so they don't all pile on the same colonist.
                    Pawn best = null; float bestD = float.MaxValue;
                    foreach (Pawn f in foes)
                    {
                        if (f.Downed) continue;
                        float d = f.Position.DistanceTo(p.Position);
                        if (d > range + 0.5f || (los && !GenSight.LineOfSight(p.Position, f.Position, p.Map))) continue;
                        float score = d + Rand.Range(0f, 6f);
                        if (score < bestD) { bestD = score; best = f; }
                    }
                    return best != null ? (LocalTargetInfo)best : LocalTargetInfo.Invalid;
                }
                case AIUse.AttackDowned:
                {
                    // Gluttony doesn't waste a meal. Anyone down within a short walk.
                    Pawn meal = foes.Where(f => f.Downed && f.RaceProps.Humanlike && f.Position.InHorDistOf(p.Position, 12f))
                                    .OrderBy(f => f.Position.DistanceToSquared(p.Position)).FirstOrDefault();
                    return meal != null ? (LocalTargetInfo)meal : LocalTargetInfo.Invalid;
                }
                case AIUse.SelfInFight:
                    return foes.Any(f => !f.Downed && f.Position.InHorDistOf(p.Position, 14f)) ? (LocalTargetInfo)p : LocalTargetInfo.Invalid;
                case AIUse.SelfWhenHurt:
                    return hp < 0.6f ? (LocalTargetInfo)p : LocalTargetInfo.Invalid;
                case AIUse.Heal:
                {
                    if (hp < 0.7f) return p;
                    Pawn hurt = p.Map.mapPawns.SpawnedPawnsInFaction(p.Faction)
                        .Where(o => o != p && !o.Dead && o.Position.InHorDistOf(p.Position, range) && Witchbeasts.Health(o) < 0.6f)
                        .FirstOrDefault();
                    return hurt != null ? (LocalTargetInfo)hurt : LocalTargetInfo.Invalid;
                }
            }
            return LocalTargetInfo.Invalid;
        }
    }

    /// <summary>Runs the hostiles on a map that know something worth casting. A cheap list, rebuilt every ten seconds.</summary>
    public class EnemyCasting : MapComponent
    {
        private readonly List<Pawn> casters = new List<Pawn>();
        private readonly Dictionary<int, int> next = new Dictionary<int, int>();
        private readonly List<Pawn> foes = new List<Pawn>();
        private int nextScan;

        public EnemyCasting(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 30 != 11 || !RZMod.Settings.enemyMagic) return;
            if (now >= nextScan)
            {
                nextScan = now + 600;
                casters.Clear();
                foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
                    if (p.Faction != Faction.OfPlayerSilentFail && !p.IsPrisoner && p.RaceProps.Humanlike && AICasting.HasAny(p)) casters.Add(p);
                if (casters.Count == 0) next.Clear();
            }
            for (int i = 0; i < casters.Count; i++)
            {
                Pawn p = casters[i];
                if (p.Dead || !p.Spawned || p.Map != map || p.Downed || p.InMentalState && !p.InAggroMentalState || p.IsPrisoner || p.Faction == Faction.OfPlayerSilentFail) continue;
                if (next.TryGetValue(p.thingIDNumber, out int t) && now < t) continue;
                if (p.CurJob?.ability != null || p.stances?.stunner?.Stunned == true) continue;
                foes.Clear();
                foreach (Thing th in GenRadial.RadialDistinctThingsAround(p.Position, map, 34f, true))
                    if (th is Pawn f && !f.Dead && f.HostileTo(p)) foes.Add(f);
                if (foes.Count == 0) { next[p.thingIDNumber] = now + 120; continue; }
                bool cast = false;
                try { cast = AICasting.TryCast(p, foes); }
                catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Enemy casting failed for {p}: {e}", 0x52A60 ^ p.thingIDNumber); }
                // A breath between casts, so a fight is a fight and not a wall of magic.
                next[p.thingIDNumber] = now + (cast ? Rand.RangeInclusive(300, 540) : 150);
            }
        }
    }
}
