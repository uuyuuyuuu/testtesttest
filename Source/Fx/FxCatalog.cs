using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Which effects each move gets. Spells are coloured by element, Authorities by their sin; most moves are a few
    // library pieces composed by hand below. The Sloth arts draw their own arms (FxSloth) and aren't listed here.

    public static class FxCatalog
    {
        private static Dictionary<AbilityDef, Color> sinColor;
        private static readonly Dictionary<AbilityDef, Color> colorCache = new Dictionary<AbilityDef, Color>();

        private static readonly HashSet<string> DrawsItself = new HashSet<string>
        {
            "RZ_UnseenHands", "RZ_InvisibleProvidence", "RZ_UnseenSeize", "RZ_PressWound", "RZ_PressWoundProvidence",
            "RZ_UnseenLeap", "RZ_WitchsHands", "RZ_CrushingWeight", "RZ_PressDown",
            "RZ_UnseenFist", "RZ_UnseenChop", "RZ_UnseenSlam", "RZ_UnseenBarrage", "RZ_JoinedHands", "RZ_HandCocoon", "RZ_ManifestHands", "RZ_MentalContamination", "RZ_SootheBeast", "RZ_GentleTaming", "RZ_ProvidenceFetch", "RZ_ThrowFireLagmite", "RZ_LaunchNightBanisher", "RZ_VentMana", "RZ_SoulMarriage", "RZ_BelovedArticle", "RZ_SoulDetonation", "RZ_SoulReshape",
            "RZ_ShadowTendrils", "RZ_ShadowHeart", "RZ_DevouringShadow", "RZ_WatchOver", "RZ_Judgment", "RZ_MassJudgment",
        };

        // A few colours that aren't a sin's or an element's.
        private static readonly Color Gold = new Color(1f, 0.82f, 0.38f, 1f), Crimson = new Color(0.85f, 0.12f, 0.16f, 1f),
            Violet = new Color(0.6f, 0.32f, 0.95f, 1f), Shadow = new Color(0.32f, 0.16f, 0.45f, 1f), Ice = new Color(0.55f, 0.85f, 1f, 1f),
            Pale = new Color(0.82f, 0.88f, 1f, 1f), Pink = new Color(1f, 0.5f, 0.75f, 1f), Heal = new Color(0.6f, 1f, 0.7f, 1f),
            BloodRed = new Color(0.7f, 0.08f, 0.12f, 1f), White = new Color(1f, 0.97f, 0.92f, 1f);

        public static Color ColorOf(AbilityDef def)
        {
            if (def == null) return White;
            if (colorCache.TryGetValue(def, out Color c)) return c;
            SpellInfo s = def.GetModExtension<SpellInfo>();
            if (s != null) c = ManaUtility.ColorOf(s.element);
            else
            {
                if (sinColor == null)
                {
                    sinColor = new Dictionary<AbilityDef, Color>();
                    foreach (GeneDef g in DefDatabase<GeneDef>.AllDefsListForReading)
                    {
                        SinDef sin = g.GetModExtension<WitchFactorExtension>()?.sin;
                        if (sin == null || g.abilities == null) continue;
                        foreach (AbilityDef a in g.abilities) sinColor[a] = sin.color;
                    }
                }
                c = sinColor.TryGetValue(def, out Color sc) ? sc : def.defName.StartsWith("RZ_Curse") ? BloodRed : def.defName.StartsWith("RZ_DP") ? Gold : White;
            }
            c.a = 1f;
            // Very dark sin colours (Gluttony) still need to read as light.
            if (c.r + c.g + c.b < 0.9f) c = Color.Lerp(c, Color.white, 0.25f);
            colorCache[def] = c;
            return c;
        }

        // ── Shorthand ──
        private static T Add<T>(Map m, T e) where T : FxEffect => FxManager.Add(m, e);
        private static void Sigil(Map m, FxAnchor at, Color c, float r, float delay = 0f, int points = 7, float life = 1.3f) =>
            Add(m, new FxSigil { at = at, col = c, radius = r, delay = delay, points = points, life = life });
        private static void ESig(Map m, ManaElement e, FxAnchor at, float r, float life) =>
            Add(m, new FxElementSigil { element = e, at = at, radius = r, life = life });
        private static void Burst(Map m, FxAnchor at, Color c, float r, float delay = 0f) => Add(m, new FxBurst { at = at, col = c, radius = r, delay = delay });
        private static void Beam(Map m, FxAnchor a, FxAnchor b, Color c, float w, float jag = 0f, float life = 0.5f, bool chain = false) =>
            Add(m, new FxBeam { from = a, to = b, col = c, width = w, jagged = jag, life = life, chain = chain, impact = !chain });
        private static void Aura(Map m, Pawn p, Color c, float size = 1f, float life = 1.6f) { if (p != null) Add(m, new FxAura { pawn = p, col = c, size = size, life = life }); }
        private static void Waves(Map m, FxAnchor at, Color c, float r, int n = 3, bool shade = false) => Add(m, new FxWaves { at = at, col = c, radius = r, count = n, shade = shade });
        private static void Mist(Map m, FxAnchor at, Color c, float r, bool glow = false, float life = 2.4f) => Add(m, new FxMist { at = at, col = c, radius = r, glow = glow, life = life });
        private static void Slash(Map m, FxAnchor at, Vector3 dir, Color c, float r, float travel = 0f, float life = 0.4f) =>
            Add(m, new FxSlash { at = at, dir = dir, col = c, radius = r, travel = travel, life = life });

        public static void Play(Ability a, LocalTargetInfo target)
        {
            Pawn c = a.pawn;
            Map map = c?.Map;
            if (map == null || !FxManager.On || a.def == null || DrawsItself.Contains(a.def.defName)) return;
            Vector3 tp = target.IsValid ? (target.Thing != null && target.Thing.Spawned ? target.Thing.DrawPos : target.CenterVector3) : c.DrawPos;
            FxAnchor ta = target.Thing != null ? FxAnchor.Of(target.Thing) : (FxAnchor)tp;
            FxAnchor me = FxAnchor.Of(c);
            Pawn tpawn = target.Pawn;
            Vector3 dir = FxMath.Flat(tp - c.DrawPos);
            if (dir.sqrMagnitude < 0.01f) dir = c.Rotation.FacingCell.ToVector3();
            Color col = ColorOf(a.def);

            SpellInfo spell = a.def.GetModExtension<SpellInfo>();
            if (spell != null) { Spell(a, spell, map, me, ta, tp, tpawn, col); return; }

            switch (a.def.defName)
            {
                // ── Greed ──
                case "RZ_LionsHeart": Sigil(map, me, Gold, 1.1f, 0f, 12, 1.6f); Aura(map, c, Gold, 1.2f, 2f); Waves(map, me, Gold, 2.5f, 2); break;
                case "RZ_LittleKing": case "RZ_ShoulderBurden": Beam(map, me, ta, Gold, 0.18f, 0f, 0.9f, true); Aura(map, tpawn, Gold, 0.8f); break;
                case "RZ_SecondShift": Waves(map, me, Gold, 6f, 3); Aura(map, c, Gold); break;
                case "RZ_ConsultBook": Sigil(map, me, Gold, 1.2f, 0f, 8, 2f); break;
                case "RZ_ReadPerson": case "RZ_Appraise": Sigil(map, ta, col, 0.8f, 0f, 5, 1.2f); Beam(map, me, ta, col, 0.1f, 0f, 0.5f, true); break;
                case "RZ_GrantTome": Beam(map, me, ta, Gold, 0.15f, 0f, 0.8f, true); Sigil(map, ta, Gold, 0.8f, 0.3f); break;
                case "RZ_ChooseFinger": Beam(map, me, ta, col, 0.15f, 0f, 1f, true); Aura(map, tpawn, col, 0.9f); break;

                // ── Gluttony ──
                case "RZ_EatName": case "RZ_EatMemories": case "RZ_Devour": case "RZ_BizarreFeast":
                    Add(map, new FxMaw { at = ta, size = a.def.defName == "RZ_Devour" ? 2f : 1.4f });
                    if (a.def.defName == "RZ_EatMemories") Mist(map, ta, new Color(0.85f, 0.85f, 1f, 0.5f), 0.8f, true, 1.2f);
                    break;
                case "RZ_LunarEclipse": Sigil(map, me, new Color(0.75f, 0.82f, 1f), 1.3f, 0f, 8, 1.8f); Aura(map, c, new Color(0.75f, 0.82f, 1f), 1.1f, 2f); break;
                case "RZ_SolarEclipse": Sigil(map, me, new Color(1f, 0.7f, 0.3f), 1.3f, 0f, 8, 1.8f); Aura(map, c, new Color(1f, 0.7f, 0.3f), 1.1f, 2f); break;
                case "RZ_SharedTable": Waves(map, me, Crimson, 4f, 2); break;
                case "RZ_EyeFamine": Beam(map, me, ta, Crimson, 0.22f, 0.2f, 0.6f); break;
                case "RZ_EyeApastia": Beam(map, me, ta, Violet, 0.22f, 0.3f, 0.6f); Mist(map, ta, new Color(0.1f, 0.03f, 0.12f, 0.6f), 0.9f, false, 1.5f); break;
                case "RZ_Plead": Waves(map, me, Pink, 3f, 2); break;
                case "RZ_FaithfulShield": Aura(map, c, Pink, 1.2f, 2f); Waves(map, me, Pink, 5f, 2); break;
                case "RZ_CommandWitchbeast": Beam(map, me, ta, Crimson, 0.2f, 0f, 1f, true); Add(map, new FxMaw { at = ta, size = 1f, delay = 0.2f }); break;

                // ── Wrath ──
                case "RZ_MendingBlow": Add(map, new FxMendStrike { at = ta, size = 1.3f }); FxManager.Shake(1f); break;
                case "RZ_MendingQuake":
                    Add(map, new FxQuakeCracks { at = me, radius = 6.9f }); Add(map, new FxMendStrike { at = me, size = 1.6f });
                    Waves(map, me, new Color(1f, 0.6f, 0.25f), 7f, 3, true); FxManager.Shake(2.5f); break;
                case "RZ_MercyBarrage": case "RZ_WrathSprint": case "RZ_FistBarrage": case "RZ_KnockOutCold": case "RZ_SkyPunch": break;   // they draw their own
                case "RZ_MendTheLand": FxManager.Shake(1.5f); break;
                case "RZ_WorldsMana": Waves(map, me, new Color(1f, 0.85f, 0.45f), 12f, 4, true); FxManager.Shake(2f); break;
                case "RZ_MendingThrow": Burst(map, me, new Color(1f, 0.7f, 0.35f), 0.5f); break;
                case "RZ_DigPitfall": Burst(map, ta, new Color(0.6f, 0.48f, 0.35f), 0.7f); break;
                case "RZ_ResonanceJoy": Waves(map, me, Gold, 8f, 4); break;
                case "RZ_ResonanceWrath": Waves(map, ta, new Color(1f, 0.3f, 0.15f), 4f, 4); Burst(map, ta, new Color(1f, 0.35f, 0.15f), 1.3f, 0.2f); break;
                case "RZ_ResonanceSorrow": Waves(map, ta, new Color(0.4f, 0.55f, 1f), 4f, 4); Mist(map, ta, new Color(0.1f, 0.14f, 0.3f, 0.5f), 3f, false, 2f); break;
                case "RZ_SharedSenses": Waves(map, ta, col, 4f, 3); Sigil(map, ta, col, 1.6f, 0f, 7); break;
                case "RZ_HeartOfWrath": Aura(map, c, new Color(1f, 0.35f, 0.15f), 1.3f, 2.2f); Waves(map, me, new Color(1f, 0.35f, 0.15f), 3f, 2); break;

                // ── Lust ──
                case "RZ_LethalCaptivation": Add(map, new FxBrideVeil { at = me, radius = 6f }); Mist(map, ta, new Color(1f, 0.55f, 0.8f, 0.3f), 3f, true, 2f); break;
                case "RZ_BelovedIllusion":
                    Mist(map, ta, new Color(1f, 0.6f, 0.8f, 0.45f), 1f, true, 1.4f);
                    Beam(map, ta, me, WrathLustColors.Rose, 0.08f, 0f, 1f);
                    Add(map, new FxBrideBeat { at = ta, col = WrathLustColors.Rose, beats = 2 }); break;
                case "RZ_Mimic": Mist(map, me, new Color(1f, 0.6f, 0.8f, 0.45f), 1f, true, 1.4f); Add(map, new FxFleshRipple { at = me, size = 0.9f }); break;
                case "RZ_EmpathicUnderstanding":
                {
                    Aura(map, c, Pink);
                    var group = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Dead && c != null && !p.HostileTo(c) && p.Position.InHorDistOf(c.Position, 7.9f)).ToList();
                    if (group.Count > 1) Add(map, new FxThreads { pawns = group });
                    Add(map, new FxBrideVeil { at = me, radius = 7.9f });
                    break;
                }
                case "RZ_BridesGaze": Add(map, new FxBrideBeat { at = ta, col = WrathLustColors.Rose, beats = 3 }); break;
                case "RZ_FacelessVeil": Add(map, new FxBrideVeil { at = me, radius = 3f }); Aura(map, c, WrathLustColors.Blush, 1.2f, 2f); break;
                case "RZ_ToughHeart": break;
                case "RZ_Heartstop": Add(map, new FxBrideVeil { at = me, radius = 12f }); break;
                case "RZ_BeastLimbs": Add(map, new FxFleshRipple { at = me, size = 1.2f }); Aura(map, c, BloodRed, 1f, 2f); break;
                case "RZ_DragonForm": Add(map, new FxFleshRipple { at = me, size = 2.4f }); Burst(map, me, BloodRed, 2.2f); Mist(map, me, new Color(0.15f, 0.04f, 0.06f, 0.7f), 2f, false, 2f); FxManager.Shake(1.5f); break;
                case "RZ_BlackFlames": Add(map, new FxFlames { at = ta, radius = 1.2f }); Beam(map, me, ta, Violet, 0.25f, 0.4f, 0.4f); break;
                case "RZ_Regenerate": Add(map, new FxFleshRipple { at = me, size = 1.1f }); Aura(map, c, Heal, 1f, 2f); break;
                case "RZ_Transfigure": case "RZ_RestoreForm": Add(map, new FxFleshRipple { at = ta, size = 1.2f }); Mist(map, ta, new Color(0.6f, 0.15f, 0.3f, 0.6f), 1f, false, 1.4f); break;
                // Capella's newer arts draw their own ripple when they land.
                case "RZ_BattleForm": case "RZ_DemiBeastMake": case "RZ_FleshLump": case "RZ_BelovedFace": case "RZ_FleshPocket": break;
                case "RZ_BelovedChild": Add(map, new FxFleshRipple { at = me, size = 0.8f }); break;
                // ── Vainglory: every rewrite turns a page ──
                case "RZ_RewriteUndo": case "RZ_RewriteMemory": Add(map, new FxRewrite { at = ta, size = 1f }); break;
                case "RZ_RewriteBuried": Add(map, new FxRewrite { at = ta, size = 1f }); Add(map, new FxBurst { at = ta, col = new Color(0.55f, 0.43f, 0.3f), radius = 0.9f, sparks = 10, smoke = new Color(0.5f, 0.4f, 0.3f, 0.6f) }); break;
                case "RZ_RewriteNeverWas": Add(map, new FxRewrite { at = ta, size = 1.4f }); break;
                case "RZ_NeverCame": case "RZ_Misperceive": case "RZ_Deceive": case "RZ_Narrate": case "RZ_CallWitchbeasts": break;
                case "RZ_RatScatter": case "RZ_EarthDiving": break;   // they draw their own (rats; a burrow)
                case "RZ_DragonBlood": Beam(map, me, ta, BloodRed, 0.18f, 0f, 0.8f, true); Aura(map, tpawn, BloodRed, 0.9f); Add(map, new FxFleshRipple { at = ta, size = 0.8f }); break;

                // ── Pride ──
                case "RZ_Judgment": Beam(map, me, ta, Pale, 0.32f, 0.6f, 0.45f); break;
                case "RZ_MassJudgment": Sigil(map, ta, Pale, 3f, 0f, 10, 1.6f); Waves(map, ta, Pale, 4f, 3); break;
                case "RZ_TenCommandments": Sigil(map, ta, col, 0.9f, 0f, 10, 1.4f); Beam(map, me, ta, col, 0.16f, 0f, 0.8f, true); break;
                case "RZ_DrawOutLimit": Aura(map, tpawn ?? c, Gold, 1.2f, 2f); Burst(map, ta, Gold, 0.9f); break;

                // ── Envy, Vainglory, Melancholy ──
                case "RZ_ShadowTendrils": Beam(map, me, ta, Shadow, 0.3f, 0.8f, 0.6f); break;
                case "RZ_ShadowHeart": Beam(map, me, ta, Shadow, 0.22f, 0.4f, 0.6f); Add(map, new FxPress { at = tp, radius = 0.8f, tint = new Color(0.05f, 0.02f, 0.08f, 0.7f), light = Violet, delay = 0.3f }); break;
                case "RZ_DevouringShadow": Mist(map, ta, new Color(0.05f, 0.02f, 0.07f, 0.8f), 3.5f, false, 3f); Waves(map, ta, Shadow, 3.5f, 3, true); break;
                case "RZ_ShadowVeil": EnvyFx.Veil(c); Mist(map, me, new Color(0.05f, 0.02f, 0.07f, 0.6f), 0.9f, false, 2f); break;
                case "RZ_WatchOver": Beam(map, me, ta, Shadow, 0.16f, 0f, 1f, true); break;
                case "RZ_CompressCrush": case "RZ_CompressAgony": case "RZ_CompressThought":
                    Add(map, new FxPress { at = tp, radius = 1f, light = col }); break;
                case "RZ_CompressDistance": Beam(map, me, ta, col, 0.2f, 0f, 0.35f); Add(map, new FxPress { at = c.DrawPos, radius = 0.8f, light = col }); break;
                case "RZ_HectorField": Waves(map, me, col, 3f, 4, true); Aura(map, c, col, 1.3f, 2.2f); break;

                // ── Feats ──
                case "RZ_Feat_Warp": case "RZ_DPA_AirDash": Burst(map, me, Pale, 0.8f); Burst(map, ta, Pale, 0.8f, 0.15f); break;
                case "RZ_Feat_UltimatePalm": Burst(map, ta, Gold, 1.6f); Waves(map, ta, Gold, 2.5f, 2); FxManager.Shake(1.2f); break;

                // ── Curses ──
                case "RZ_Curse_Mark": case "RZ_Curse_Bind": case "RZ_Curse_Oath": case "RZ_Curse_Doll": case "RZ_Curse_Thorns": case "RZ_Curse_Siphon":
                    Beam(map, me, ta, BloodRed, 0.16f, 0f, 0.9f, true); Sigil(map, ta, BloodRed, 0.7f, 0.2f, 5, 1.2f); break;
                case "RZ_Curse_SoulMarriage": Sigil(map, ta, BloodRed, 1f, 0f, 7, 1.6f); break;
                case "RZ_Curse_KillingWeave": Aura(map, c, BloodRed, 1f, 2f); break;

                // ── Divine Protections ──
                case "RZ_DPA_Conceal": Mist(map, me, new Color(0.7f, 0.75f, 0.7f, 0.4f), 0.9f, false, 1.2f); break;
                case "RZ_DPA_Coerce": case "RZ_DPA_Usurp": case "RZ_DemonManipulation": Beam(map, me, ta, col, 0.15f, 0f, 0.8f, true); break;
                case "RZ_DPA_Mindspeak": case "RZ_DPA_MindChange": Waves(map, ta, Gold, 1.5f, 2); break;
                case "RZ_DPA_Reminisce": case "RZ_DPA_ImbueWall": case "RZ_DPA_FarSight": Sigil(map, ta, Gold, 0.9f); break;

                // ── Swords, meteors, Shaula ──
                case "RZ_YangThrow": Beam(map, me, ta, new Color(1f, 0.45f, 0.25f), 0.3f, 0f, 0.3f); Slash(map, ta, dir, new Color(1f, 0.5f, 0.3f), 0.8f, 0f, 0.3f); break;
                case "RZ_FiendSever": Slash(map, ta, dir, Violet, 0.9f, 0f, 0.35f); Slash(map, ta, FxMath.Rot(dir, 90f), Violet, 0.8f, 0f, 0.35f); break;
                case "RZ_FiendSlash": Slash(map, me, dir, Violet, 1.1f, 30f, 0.55f); Slash(map, me, dir, Pale, 0.9f, 30f, 0.6f); break;
                case "RZ_DreamCut": Slash(map, ta, dir, Pink, 0.9f, 0f, 0.4f); Burst(map, ta, Pink, 0.7f, 0.1f); break;
                case "RZ_StarBeam": Sigil(map, me, White, 1.1f, 0f, 8, 1f); Burst(map, me, White, 1.2f); FxManager.Shake(1.5f); break;
                case "RZ_RingFireball": Sigil(map, me, ManaUtility.ColorOf(ManaElement.Fire), 0.6f, 0f, 5, 0.6f); break;
                case "RZ_InfiniteHellsSnipe":
                    for (int i = 0; i < 9; i++)
                    {
                        Vector3 p = c.DrawPos + FxMath.Dir(dir.AngleFlat() + (i - 4) * 16f) * 1.4f + Vector3.forward * (0.5f + 0.15f * Mathf.Abs(i - 4));
                        Add(map, new FxSigil { at = p, col = White, radius = 0.38f, overhead = true, life = 0.9f, delay = i * 0.025f, points = 5 });
                    }
                    break;
                case "RZ_ShaulaTransform": Burst(map, me, Crimson, 2.4f); Mist(map, me, new Color(0.4f, 0.05f, 0.08f, 0.7f), 2.2f, false, 2.4f); FxManager.Shake(2f); break;

                default:
                    // Anything else: a circle where it's cast, and a mark where it lands.
                    if (a.def.hostile && target.IsValid && target.Thing != c) { Beam(map, me, ta, col, 0.2f, 0.1f, 0.4f); }
                    else Sigil(map, ta, col, 0.9f);
                    break;
            }
        }

        private static void Spell(Ability a, SpellInfo s, Map map, FxAnchor me, FxAnchor ta, Vector3 tp, Pawn tpawn, Color col)
        {
            List<AbilityCompProperties> comps = a.def.comps;
            float scale = 1f + 0.35f * s.tier;
            float rad = 0f;
            if (comps != null)
                foreach (AbilityCompProperties cp in comps)
                {
                    if (cp is CompProperties_SpellArea sa) rad = sa.radius;
                    else if (cp is CompProperties_EarthArt ea) rad = ea.radius;
                }
            // The base spells each have their own look, in their element's style.
            if (SpellLooks.TryPlay(a.def.defName, new SpellLooks.Cast { map = map, caster = a.pawn, target = tpawn, me = me, ta = ta, tp = tp, radius = rad, tier = s.tier })) return;
            if (comps == null) return;
            foreach (AbilityCompProperties cp in comps)
            {
                switch (cp)
                {
                    case CompProperties_SpellBolt _:
                        ESig(map, s.element, me, 0.55f * scale, 0.6f);
                        return;
                    case CompProperties_SpellArea area:
                        float r = area.radius;
                        ESig(map, s.element, ta, r * 0.85f, 1.1f + 0.2f * s.tier);
                        switch (s.element)
                        {
                            case ManaElement.Fire:
                                Burst(map, ta, col, r * 0.6f, 0.25f);
                                Add(map, new FxFlames { at = ta, radius = r * 0.6f, edge = new Color(1f, 0.55f, 0.15f, 0.9f), core = new Color(0.55f, 0.08f, 0.02f, 0.85f), delay = 0.25f });
                                if (s.tier >= 2) FxManager.Shake(1f + s.tier * 0.5f);
                                break;
                            case ManaElement.Water:
                                Burst(map, ta, Ice, r * 0.55f, 0.25f);
                                Mist(map, ta, new Color(0.75f, 0.9f, 1f, 0.35f), r * 0.8f, true, 1.6f);
                                break;
                            case ManaElement.Wind:
                                for (int i = 0; i < 3 + s.tier; i++)
                                    Add(map, new FxSlash { at = ta, dir = FxMath.Dir(i * 137f), col = col, radius = r * (0.5f + 0.15f * i), arc = 200f, life = 0.5f, delay = 0.2f + i * 0.06f });
                                Waves(map, ta, col, r, 2);
                                break;
                            case ManaElement.Earth:
                                Add(map, new FxSlam { at = tp, radius = r, dust = new Color(0.45f, 0.36f, 0.24f, 0.75f), style = new HandStyle { rim = col, core = col, smoke = col }, delay = 0.25f });
                                break;
                            case ManaElement.Yin:
                                Mist(map, ta, new Color(0.06f, 0.02f, 0.1f, 0.8f), r, false, 2.6f);
                                Waves(map, ta, col, r, 2, true);
                                break;
                            default:
                                Burst(map, ta, col, r * 0.6f, 0.25f);
                                Waves(map, ta, col, r, 3);
                                break;
                        }
                        return;
                    case CompProperties_SpellHeal _:
                        ESig(map, s.element, ta, 0.9f * scale, 1.2f);
                        Aura(map, tpawn, Color.Lerp(col, Heal, 0.5f), 1f, 1.8f);
                        return;
                    case CompProperties_SpellWall _:
                        Add(map, new FxSlam { at = tp, radius = 1.5f, dust = new Color(0.45f, 0.36f, 0.24f, 0.75f), style = new HandStyle { rim = col, core = col, smoke = col } });
                        return;
                    case CompProperties_ManaTransfer _:
                        Beam(map, me, ta, col, 0.18f, 0f, 0.9f, true);
                        return;
                    case CompProperties_Clarista _:
                        Beam(map, me, ta, col, 0.45f, 0f, 0.7f);
                        return;
                }
            }
            // Blessings, sleep, blindness, contracts: a circle where it lands, and the colour on whoever it's on.
            ESig(map, s.element, ta, 0.8f * scale, 1.1f);
            Aura(map, tpawn, col, 0.9f, 1.4f);
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityActivate_Fx
    {
        public static void Postfix(Ability __instance, LocalTargetInfo target, bool __result)
        {
            if (!__result || !FxManager.On || __instance?.def == null || !__instance.def.defName.StartsWith("RZ_")) return;
            try { FxCatalog.Play(__instance, target); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Effect for {__instance.def.defName} failed: {e}", 0x52A71 ^ __instance.def.shortHash); }
        }
    }

    /// <summary>
    /// Drawn every frame without being spawned as effects: the circle that gathers under someone while they channel a
    /// move, and the glowing trails behind spell bolts and needles.
    /// </summary>
    public static class FxAmbient
    {
        private static readonly Dictionary<int, List<Vector3>> trails = new Dictionary<int, List<Vector3>>();
        private static readonly HashSet<int> seen = new HashSet<int>();
        private static readonly List<int> stale = new List<int>();
        private static readonly List<Vector3> pts = new List<Vector3>(16);
        private static readonly List<float> w1 = new List<float>(16), w2 = new List<float>(16);
        private static readonly Dictionary<ThingDef, Color?> projColor = new Dictionary<ThingDef, Color?>();

        public static void Draw(Map map, FxDraw d, float clock)
        {
            Charges(map, d, clock);
            Trails(map, d);
            BreathTraps.Of(map)?.DrawFor(d, clock);
            NegationFields.Of(map)?.DrawFor(d, clock);
            WindBladeTraps.Of(map)?.DrawFor(d, clock);
            ExplosionFormulas.Of(map)?.DrawFor(d, clock);
            Pitfalls.Of(map)?.DrawFor(d, clock);
            ShaulaAim.Cursor(map, d, clock);
        }

        private static void Charges(Map map, FxDraw d, float clock)
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p.health?.hediffSet != null) { GreedFx.Ambient(d, p, clock); QuasiSpiritFx.Ambient(d, p, clock); SlothArtsFx.Ambient(d, p, clock); MagicArtsFx.Ambient(d, p, clock); SoulMarriageFx.Ambient(d, p, clock); IceFx.Ambient(d, p, clock); CruschFx.Ambient(d, p, clock); JuliusFx.Ambient(d, p, clock); BeatriceFx.Ambient(d, p, clock); OniFx.Ambient(d, p, clock); InsectFx.Ambient(d, p, clock); SpiritFx.Ambient(d, p, clock); ShinobiFx.Ambient(d, p, clock); EaterFx.Ambient(d, p, clock); ReinhardFx.Ambient(d, p, clock); HalibelFx.Ambient(d, p, clock); UndeadFx.Ambient(d, p, clock); SphinxFx.Ambient(d, p, clock); EchidnaFx.Ambient(d, p, clock); WrathLustFx.Ambient(d, p, clock); VainLustFx.Ambient(d, p, clock); DragonFx.Ambient(d, p, clock); MiscGearFx.Ambient(d, p, clock); DemiFx.Ambient(d, p, clock); }
                if (!(p.stances?.curStance is Stance_Warmup w) || !(w.verb is Verb_CastAbility v) || v.ability?.def == null) continue;
                AbilityDef def = v.ability.def;
                if (!def.defName.StartsWith("RZ_")) continue;
                float total = Mathf.Max(1f, v.WarmupTime * 60f);
                float prog = Mathf.Clamp01(1f - w.ticksLeft / total);
                Color col = FxCatalog.ColorOf(def);
                Vector3 c = p.DrawPos;
                float r = 0.55f + 0.35f * prog;
                float y = d.Ground + 0.0015f;
                SpellInfo si = def.GetModExtension<SpellInfo>();
                if (si != null) ElementLook.Sigil(d, si.element, c, r * (0.9f + 0.15f * si.tier), 0.45f + 0.55f * prog, clock, y);
                else
                {
                    d.Sprite(FxMats.Glow, FxMath.A(col, 0.25f + 0.35f * prog), c, r * 2.6f, 0f, y - 0.0005f);
                    d.Sprite(FxMats.Ring, FxMath.A(col, 0.5f + 0.5f * prog), c, r * 2f, 0f, y);
                    d.Band(FxMats.Runes, FxMath.A(col, 0.4f + 0.5f * prog), c, r * 0.8f, r * 0.24f, clock * 90f, 40, 1f, y);
                }
                if (d.Light) continue;
                // Motes drawn inward to the caster.
                for (int k = 0; k < 7; k++)
                {
                    float ph = Mathf.Repeat(clock * 1.6f + k / 7f, 1f);
                    Vector3 m = c + FxMath.Dir(k * 51.4f + clock * 40f) * (1.7f * (1f - ph)) + Vector3.forward * 0.3f * ph;
                    d.Sprite(FxMats.Glow, FxMath.A(col, ph * prog), m, 0.22f, 0f, 0.002f);
                }
            }
        }

        private static Color? ProjectileColor(ThingDef def)
        {
            if (projColor.TryGetValue(def, out Color? c)) return c;
            string n = def.defName;
            if (!n.StartsWith("RZ_")) c = null;
            else if (n.Contains("Goa") || n.Contains("Fire")) c = ManaUtility.ColorOf(ManaElement.Fire);
            else if (n.Contains("Huma")) c = new Color(0.6f, 0.88f, 1f);
            else if (n.Contains("Fura")) c = ManaUtility.ColorOf(ManaElement.Wind);
            else if (n.Contains("Dona")) c = ManaUtility.ColorOf(ManaElement.Earth);
            else if (n.Contains("Minya")) c = new Color(0.85f, 0.75f, 1f);
            else if (n.Contains("Shamak") || n.Contains("Murak")) c = ManaUtility.ColorOf(ManaElement.Yin);
            else if (n.Contains("Thorn")) c = new Color(0.62f, 0.3f, 0.85f);
            else if (n.Contains("Antenna")) c = new Color(0.9f, 0.2f, 0.2f);
            else if (n.Contains("ManaLeech")) c = new Color(0.6f, 0.9f, 0.5f);
            else if (n.Contains("HellNeedle") || n.Contains("TinyNeedle") || n.Contains("HellSnipe")) c = new Color(0.82f, 0.9f, 1f);
            else if (n.Contains("Needle")) c = new Color(1f, 0.55f, 0.5f);
            else if (n.Contains("Musa")) c = new Color(0.72f, 0.72f, 0.75f);
            else if (n.Contains("MendingStone")) c = new Color(1f, 0.62f, 0.3f);
            else if (n.Contains("Snowball")) c = new Color(0.9f, 0.95f, 1f);
            else c = new Color(1f, 0.95f, 0.85f);
            projColor[def] = c;
            return c;
        }

        private static void Trails(Map map, FxDraw d)
        {
            List<Thing> projs = map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile);
            seen.Clear();
            for (int i = 0; i < projs.Count; i++)
            {
                Thing t = projs[i];
                Color? col = ProjectileColor(t.def);
                if (col == null) continue;
                seen.Add(t.thingIDNumber);
                if (!trails.TryGetValue(t.thingIDNumber, out List<Vector3> h)) trails[t.thingIDNumber] = h = new List<Vector3>(14);
                Vector3 now = t.DrawPos;
                if (h.Count == 0 || (h[0] - now).sqrMagnitude > 0.01f) { h.Insert(0, now); if (h.Count > 12) h.RemoveAt(h.Count - 1); }
                if (h.Count < 2) continue;
                // Spell bolts draw their own head and trail together, styled by element.
                if (t is Projectile_Spell sp && SpellBoltFx.StyleOf(t.def) != BoltStyle.Generic) { SpellBoltFx.Draw(d, sp, h, FxManager.Of(map)?.clock ?? 0f); continue; }
                pts.Clear(); w1.Clear(); w2.Clear();
                float size = t.def.defName.Contains("Needle") ? 0.18f : 0.34f;
                for (int k = 0; k < h.Count; k++)
                {
                    float u = k / (float)(h.Count - 1);
                    pts.Add(h[k]);
                    w1.Add(size * 2.4f * (1f - u)); w2.Add(size * 0.8f * (1f - u));
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(col.Value, 0.7f), pts, w1, 1f, 0.15f, 0.001f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(col.Value, Color.white, 0.7f), 0.9f), pts, w2, 1f, 0.15f, 0.0015f);
                d.Sprite(FxMats.Glow, FxMath.A(col.Value, 0.9f), now, size * 4f, 0f, 0.0015f);
            }
            stale.Clear();
            foreach (int id in trails.Keys) if (!seen.Contains(id)) stale.Add(id);
            foreach (int id in stale) trails.Remove(id);
        }
    }
}
