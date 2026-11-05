using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// How each base spell looks, built from its element's pieces (see ElementLook). Every spell here has its own
    /// composition; anything not listed falls back to the element-styled generic look in FxCatalog.
    /// </summary>
    public static class SpellLooks
    {
        public struct Cast
        {
            public Map map;
            public Pawn caster, target;
            public FxAnchor me, ta;
            public Vector3 tp;
            public float radius;
            public int tier;
        }

        private static Dictionary<string, Action<Cast>> looks;

        private static T Add<T>(Map m, T e) where T : FxEffect => FxManager.Add(m, e);
        private static void Sig(Cast c, ManaElement e, FxAnchor at, float r, float life = 1.2f, float delay = 0f) =>
            Add(c.map, new FxElementSigil { element = e, at = at, radius = r, life = life, delay = delay });

        public static bool TryPlay(string defName, Cast c)
        {
            looks ??= Build();
            if (!looks.TryGetValue(defName, out Action<Cast> a)) return false;
            a(c);
            return true;
        }

        private static Dictionary<string, Action<Cast>> Build()
        {
            var L = new Dictionary<string, Action<Cast>>();
            const ManaElement F = ManaElement.Fire, W = ManaElement.Water, A = ManaElement.Wind, E = ManaElement.Earth, Y = ManaElement.Yin, G = ManaElement.Yang;

            // ── Fire: Goa ──
            L["RZ_Goa"] = c => { Sig(c, F, c.me, 0.55f, 0.6f); };
            L["RZ_ElGoa"] = c =>
            {
                Sig(c, F, c.me, 0.8f, 0.8f);
                Add(c.map, new FxFlames { at = c.ta, radius = 1.3f, edge = new Color(1f, 0.55f, 0.15f, 0.9f), core = new Color(0.55f, 0.08f, 0.02f, 0.85f), delay = 0.2f });
                Add(c.map, new FxMotes { at = c.ta, radius = 1.2f, rise = 2f, count = 16, delay = 0.2f });
            };
            L["RZ_UlGoa"] = c =>
            {
                Sig(c, F, c.ta, c.radius * 0.8f, 1.4f);
                Add(c.map, new FxFirePillar { at = c.ta, radius = Mathf.Max(0.8f, c.radius * 0.45f), height = 3.6f, delay = 0.25f });
                Add(c.map, new FxMotes { at = c.ta, radius = c.radius * 0.6f, rise = 3.2f, count = 26, size = 0.14f, delay = 0.3f, life = 2f });
                Add(c.map, new FxWaves { at = c.ta, col = ElementLook.Fire, radius = c.radius, count = 2, delay = 0.25f });
                FxManager.Shake(1.5f);
            };
            L["RZ_AlGoa"] = c =>
            {
                Sig(c, F, c.ta, c.radius * 0.55f, 1.8f);
                Add(c.map, new FxFireRing { at = c.ta, radius = c.radius, delay = 0.2f });
                Add(c.map, new FxFirePillar { at = c.ta, radius = 1.4f, height = 5.5f, delay = 0.2f, life = 2.2f });
                for (int i = 0; i < 5; i++)
                    Add(c.map, new FxFirePillar { at = c.tp + FxMath.Dir(i * 72f + 20f) * c.radius * 0.6f, radius = 0.8f, height = 3f, delay = 0.35f + i * 0.07f });
                Add(c.map, new FxMotes { at = c.ta, radius = c.radius, rise = 4f, count = 40, size = 0.16f, delay = 0.3f, life = 2.4f });
                FxManager.Shake(3f);
            };

            // ── Water: Huma, healing, binding ──
            L["RZ_Huma"] = c => { Sig(c, W, c.me, 0.55f, 0.6f); };
            L["RZ_ElHuma"] = c =>
            {
                Sig(c, W, c.me, 0.85f, 0.8f);
                Add(c.map, new FxCrystalCrown { at = c.me, count = 4, radius = 0.85f });
            };
            L["RZ_UlHuma"] = c =>
            {
                Sig(c, W, c.ta, 1.6f, 1.4f);
                Add(c.map, new FxFrostSpread { at = c.ta, radius = 3.5f, delay = 0.15f });
            };
            L["RZ_AlHuma"] = c =>
            {
                Sig(c, W, c.ta, 2.6f, 1.8f);
                Add(c.map, new FxFrostSpread { at = c.ta, radius = 6.5f, delay = 0.1f, life = 3f });
                Add(c.map, new FxMist { at = c.ta, radius = 4f, col = new Color(0.85f, 0.94f, 1f, 0.35f), glow = true, life = 2.6f, delay = 0.3f });
                FxManager.Shake(1.5f);
            };
            L["RZ_WaterHealing"] = c =>
            {
                Sig(c, W, c.ta, 0.8f, 1f);
                Add(c.map, new FxWaterSwirl { at = c.ta, radius = 0.7f });
                Add(c.map, new FxMotes { at = c.ta, radius = 0.7f, rise = 1.4f, count = 12, col = ElementLook.Frost, fall = true });
            };
            L["RZ_ElShiha"] = c =>
            {
                Sig(c, W, c.ta, 1.1f, 1.2f);
                Add(c.map, new FxWaterSwirl { at = c.ta, radius = 1f, height = 1.1f, life = 2f, col = ElementLook.Deep });
                Add(c.map, new FxWaterSwirl { at = c.ta, radius = 0.75f, height = 0.8f, life = 2f, delay = 0.15f });
                Add(c.map, new FxWaves { at = c.ta, col = ElementLook.Water, radius = 1.6f, count = 3, shade = true });
            };
            L["RZ_GateRupture"] = c =>
            {
                Sig(c, W, c.ta, c.radius * 0.7f, 1.2f);
                // The flow through the body turned back on itself: inward ripples, a jolt.
                for (int i = 0; i < 3; i++) Add(c.map, new FxGravity { at = c.ta, radius = c.radius * 0.7f, delay = i * 0.12f, life = 0.9f });
                Add(c.map, new FxBurst { at = c.ta, col = new Color(0.4f, 0.6f, 1f), radius = c.radius * 0.5f, sparks = 14, delay = 0.35f });
            };
            L["RZ_Anesthesia"] = c =>
            {
                Sig(c, W, c.ta, 0.6f, 0.9f);
                Add(c.map, new FxAura { pawn = c.target, col = new Color(0.6f, 0.85f, 1f), size = 0.8f, life = 1.4f });
                Add(c.map, new FxMist { at = c.ta, radius = 0.7f, col = new Color(0.85f, 0.94f, 1f, 0.35f), glow = true, life = 1.2f });
            };

            // ── Wind: Fura ──
            L["RZ_Fura"] = c => { Sig(c, A, c.me, 0.55f, 0.6f); };
            L["RZ_ElFura"] = c =>
            {
                Sig(c, A, c.me, 0.85f, 0.8f);
                Add(c.map, new FxWindSwirl { at = c.me, radius = 1.2f, arms = 3, life = 0.6f });
            };
            L["RZ_UlFura"] = c =>
            {
                Sig(c, A, c.ta, c.radius * 0.8f, 1.2f);
                Add(c.map, new FxWindSwirl { at = c.ta, radius = c.radius * 1.1f, arms = 5 });
                // Blades of air closing in from every side.
                for (int i = 0; i < 6; i++)
                {
                    Vector3 rim = c.tp + FxMath.Dir(i * 60f + 15f) * c.radius * 1.3f;
                    Add(c.map, new FxCrescentSlash { from = rim, dir = c.tp - rim, range = c.radius * 1.1f, span = 0.9f, thickness = 0.18f, col = ElementLook.Wind, life = 0.35f, delay = 0.1f + i * 0.05f, cutLine = false });
                }
            };
            L["RZ_AlFura"] = c =>
            {
                Sig(c, A, c.ta, c.radius * 0.5f, 1.6f);
                Add(c.map, new FxTornado { at = c.ta, radius = c.radius * 0.4f, height = 6f, life = 2.4f, delay = 0.15f });
                Add(c.map, new FxWindSwirl { at = c.ta, radius = c.radius * 1.2f, arms = 7, life = 1.6f });
                for (int i = 0; i < 8; i++)
                    Add(c.map, new FxSlash { at = c.ta, dir = FxMath.Dir(i * 45f + 10f), col = ElementLook.WindPale, radius = c.radius * (0.5f + 0.06f * i), arc = 160f, life = 0.45f, delay = 0.3f + i * 0.08f });
                FxManager.Shake(2f);
            };

            // ── Earth: Dona, and the land ──
            L["RZ_Dona"] = c =>
            {
                Sig(c, E, c.ta, 0.75f, 1f);
                Add(c.map, new FxRockSpikes { at = c.ta, count = 1, height = 1.7f, delay = 0.15f, life = 1.6f });
            };
            L["RZ_ElDona"] = c =>
            {
                Sig(c, E, c.me, 0.8f, 0.9f);
                Add(c.map, new FxRockSpikes { at = c.ta, radius = 1.2f, count = 4, height = 0.9f, wave = 0.1f, life = 1.2f });
                Add(c.map, new FxMotes { at = c.ta, radius = 1.6f, rise = 1.2f, count = 14, col = ElementLook.Dust, size = 0.22f });
            };
            L["RZ_UlDona"] = c =>
            {
                Sig(c, E, c.ta, c.radius * 0.6f, 1.4f);
                Add(c.map, new FxQuakeCracks { at = c.ta, radius = c.radius, life = 1.6f });
                Add(c.map, new FxRockSpikes { at = c.ta, count = 1, height = 2f, delay = 0.1f });
                Add(c.map, new FxRockSpikes { at = c.ta, radius = c.radius * 0.75f, count = 10, height = 1.3f, wave = 0.25f, delay = 0.15f });
                FxManager.Shake(1.5f);
            };
            L["RZ_AlDona"] = c =>
            {
                Sig(c, E, c.ta, c.radius * 0.45f, 1.8f);
                Add(c.map, new FxQuakeCracks { at = c.ta, radius = c.radius, life = 2.4f });
                Add(c.map, new FxRockSpikes { at = c.ta, count = 1, height = 3f, delay = 0.1f, life = 2.6f });
                Add(c.map, new FxRockSpikes { at = c.ta, radius = c.radius * 0.35f, count = 6, height = 2f, wave = 0.15f, delay = 0.15f, life = 2.4f });
                Add(c.map, new FxRockSpikes { at = c.ta, radius = c.radius * 0.65f, count = 10, height = 1.7f, wave = 0.2f, delay = 0.35f, life = 2.3f });
                Add(c.map, new FxRockSpikes { at = c.ta, radius = c.radius * 0.95f, count = 14, height = 1.4f, wave = 0.25f, delay = 0.55f, life = 2.2f });
                FxManager.Shake(3.5f);
            };
            L["RZ_FertileEarth"] = c =>
            {
                Sig(c, E, c.ta, 1.3f, 1.6f);
                Add(c.map, new FxMotes { at = c.ta, radius = 4.5f, rise = 1.5f, count = 30, col = new Color(0.55f, 0.85f, 0.35f), size = 0.16f, life = 2.2f });
                Add(c.map, new FxMotes { at = c.ta, radius = 4.5f, rise = 0.8f, count = 16, col = new Color(1f, 0.9f, 0.5f), size = 0.1f, life = 2.2f, delay = 0.3f });
            };
            L["RZ_BarrenEarth"] = c =>
            {
                Sig(c, E, c.ta, 1.3f, 1.6f);
                Add(c.map, new FxQuakeCracks { at = c.ta, radius = c.radius > 0f ? c.radius : 5.9f, life = 2f });
                Add(c.map, new FxMotes { at = c.ta, radius = 5f, rise = 1.4f, count = 24, col = new Color(0.45f, 0.38f, 0.28f, 0.8f), size = 0.18f, fall = true, life = 2.2f });
            };

            // ── Yin: Minya, Shamak, Vita, Murak ──
            L["RZ_Minya"] = c => { Sig(c, Y, c.me, 0.55f, 0.6f); };
            L["RZ_ElMinya"] = c =>
            {
                Sig(c, Y, c.me, 1f, 0.9f);
                Add(c.map, new FxCrystalCrown { at = c.me, count = 8, radius = 1f, violet = true });
            };
            L["RZ_UlMinya"] = c => { Sig(c, Y, c.ta, 1.4f, 1.6f); };
            L["RZ_Shamak"] = c => { Add(c.map, new FxVoidFog { at = c.ta, radius = Mathf.Max(1.5f, c.radius), tendrils = 0 }); };
            L["RZ_ElShamak"] = c => { Add(c.map, new FxVoidFog { at = c.ta, radius = Mathf.Max(2f, c.radius), tendrils = 4 }); };
            L["RZ_UlShamak"] = c =>
            {
                Sig(c, Y, c.ta, c.radius * 0.6f, 1.4f);
                Add(c.map, new FxVoidFog { at = c.ta, radius = Mathf.Max(3f, c.radius), tendrils = 8, life = 2.8f });
            };
            L["RZ_AlShamak"] = c =>
            {
                Sig(c, Y, c.ta, c.radius * 0.5f, 1.8f);
                Add(c.map, new FxVoidFog { at = c.ta, radius = Mathf.Max(4f, c.radius), tendrils = 12, life = 3.2f });
                Add(c.map, new FxWaves { at = c.ta, col = new Color(0.12f, 0.04f, 0.2f), radius = c.radius * 1.2f, count = 3, shade = true });
                FxManager.Shake(2f);
            };
            L["RZ_Vita"] = c =>
            {
                Sig(c, Y, c.ta, 0.7f, 1f);
                Add(c.map, new FxGravity { at = c.ta, radius = 1f });
            };
            L["RZ_ElVita"] = c =>
            {
                Sig(c, Y, c.ta, c.radius * 0.7f, 1.3f);
                Add(c.map, new FxGravity { at = c.ta, radius = c.radius, life = 1.8f });
                Add(c.map, new FxPress { at = c.tp, radius = c.radius * 0.6f, tint = new Color(0.08f, 0.03f, 0.14f, 0.6f), light = ElementLook.Yin, delay = 0.3f });
            };
            L["RZ_Murak"] = c =>
            {
                Sig(c, Y, c.ta, 0.7f, 1f);
                Add(c.map, new FxGravity { at = c.ta, radius = 0.9f, lighter = true });
                Add(c.map, new FxMotes { at = c.ta, radius = 0.6f, rise = 1.4f, count = 10, col = ElementLook.Yin, size = 0.12f });
            };
            L["RZ_BlindSpot"] = c => { Add(c.map, new FxBlindSpot { at = c.ta, radius = Mathf.Max(2f, c.radius) }); };

            // ── Yang: Jiwald, healing, blessing ──
            L["RZ_Jiwald"] = c => { Sig(c, G, c.me, 0.5f, 0.6f); };
            L["RZ_ElJiwald"] = c => { Sig(c, G, c.me, 0.8f, 0.8f); Add(c.map, new FxRays { at = c.me, length = 1.4f, count = 8, life = 0.6f }); };
            L["RZ_AlJiwald"] = c =>
            {
                Sig(c, G, c.me, 1.4f, 1.2f);
                Add(c.map, new FxRays { at = c.me, length = 3.5f, count = 16, life = 1f });
                FxManager.Shake(2.5f);
            };
            L["RZ_YangHealing"] = c =>
            {
                Sig(c, G, c.ta, 0.8f, 1f);
                Add(c.map, new FxMotes { at = c.ta, radius = 0.6f, rise = 1.3f, count = 12, col = ElementLook.Yang, fall = true });
                if (c.target != null) Add(c.map, new FxHalo { pawn = c.target });
            };
            L["RZ_UlYangHealing"] = c =>
            {
                Sig(c, G, c.ta, 1.1f, 1.3f);
                Add(c.map, new FxLightPillar { at = c.ta, radius = 0.7f, height = 6f });
                Add(c.map, new FxMotes { at = c.ta, radius = 0.9f, rise = 1.8f, count = 18, col = ElementLook.YangCore });
            };
            L["RZ_AlYang"] = c =>
            {
                Sig(c, G, c.ta, Mathf.Max(2.5f, c.radius * 0.6f), 2f);
                Add(c.map, new FxLightPillar { at = c.ta, radius = 1.6f, height = 9f, life = 1.8f });
                Add(c.map, new FxRays { at = c.ta, length = Mathf.Max(4f, c.radius), count = 18, life = 1.8f });
                Add(c.map, new FxMotes { at = c.ta, radius = Mathf.Max(3f, c.radius), rise = 2.2f, count = 36, col = ElementLook.YangCore, life = 2.4f });
            };
            L["RZ_YangBlessing"] = c =>
            {
                Sig(c, G, c.ta, 0.7f, 0.9f);
                if (c.target != null) Add(c.map, new FxHalo { pawn = c.target });
                Add(c.map, new FxMotes { at = c.ta, radius = 0.5f, rise = 1.6f, count = 10, col = ElementLook.Yang });
            };
            L["RZ_ManaTransfer"] = c =>
            {
                Sig(c, G, c.me, 0.6f, 0.8f);
                Add(c.map, new FxOrbStream { from = c.me, to = c.ta, col = ElementLook.YangCore, count = 10 });
            };
            return L;
        }
    }

    /// <summary>Where a spell bolt lands, in its element's look.</summary>
    public static class SpellImpactFx
    {
        public static void Play(ThingDef def, Map map, Vector3 at, Vector3 dir)
        {
            if (map == null || !FxManager.On) return;
            switch (SpellBoltFx.StyleOf(def))
            {
                case BoltStyle.Fire:
                    FxManager.Add(map, new FxBurst { at = at, col = ElementLook.Fire, radius = 0.7f, sparks = 12, smoke = new Color(0.25f, 0.15f, 0.1f, 0.5f) });
                    FxManager.Add(map, new FxFlames { at = at, radius = 0.6f, edge = new Color(1f, 0.55f, 0.15f, 0.9f), core = new Color(0.55f, 0.08f, 0.02f, 0.85f), life = 1f });
                    FxManager.Add(map, new FxMotes { at = at, radius = 0.4f, rise = 1.2f, count = 8, life = 1f });
                    break;
                case BoltStyle.Ice:
                    FxManager.Add(map, new FxBurst { at = at, col = ElementLook.Frost, radius = 0.6f, sparks = 10, smoke = new Color(0.85f, 0.94f, 1f, 0.4f) });
                    FxManager.Add(map, new FxFrostSpread { at = at, radius = 0.9f, life = 1.2f });
                    break;
                case BoltStyle.Wind:
                    Vector3 f = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
                    FxManager.Add(map, new FxSlash { at = at, dir = FxMath.Rot(f, 45f), col = ElementLook.WindPale, radius = 0.7f, arc = 140f, life = 0.3f });
                    FxManager.Add(map, new FxSlash { at = at, dir = FxMath.Rot(f, -45f), col = ElementLook.Wind, radius = 0.6f, arc = 140f, life = 0.3f, delay = 0.05f });
                    break;
                case BoltStyle.Crystal:
                    FxManager.Add(map, new FxBurst { at = at, col = ElementLook.Yin, radius = 0.5f, sparks = 10 });
                    FxManager.Add(map, new FxCrystalCrown { at = at, count = 5, radius = 0.25f, violet = true, life = 0.5f });
                    break;
            }
        }
    }
}
