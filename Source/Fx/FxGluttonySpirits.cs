using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>An effect that also writes something on screen (drawn from FxManager's OnGUI).</summary>
    public interface IFxGui
    {
        void OnGUI(float age);
    }

    /// <summary>
    /// A name, eaten: the eater lifts their hand and licks it clean, twice, while the name hangs above them and comes
    /// apart letter by letter as the tongue passes.
    /// </summary>
    public class FxNameLick : FxEffect, IFxGui
    {
        public Pawn eater;
        public string name;

        private static readonly List<Vector3> pts = new List<Vector3>(16);
        private static readonly List<float> w1 = new List<float>(16), w2 = new List<float>(16), w3 = new List<float>(16);
        private static readonly Color Tongue = new Color(0.86f, 0.36f, 0.44f, 1f), TongueDark = new Color(0.45f, 0.08f, 0.14f, 0.85f);
        private const float Licks = 2f, LickTime = 0.8f, Start = 0.25f;

        public FxNameLick() { life = 2.6f; }

        public override bool Done => eater == null || !eater.Spawned || eater.Map != map;

        private Vector3 Mouth => eater.DrawPos + Vector3.forward * 0.36f;
        private Vector3 Wrist => eater.DrawPos + Vector3.forward * 0.42f + Vector3.right * 0.42f;
        private static readonly Vector3 HandDir = new Vector3(-0.35f, 0f, 1f).normalized;

        public override void Draw(FxDraw d, float age)
        {
            float env = Mathf.Clamp01(age / 0.2f) * (1f - FxMath.InCubic(Mathf.Clamp01((age - (life - 0.4f)) / 0.4f)));
            Color skin = eater.story?.SkinColor ?? new Color(0.92f, 0.78f, 0.68f);
            skin.a = 1f;
            // The hand comes up, open, palm toward the mouth.
            float raise = FxMath.OutBack(Mathf.Min(1f, age / 0.3f));
            Vector3 wrist = Vector3.Lerp(eater.DrawPos + Vector3.right * 0.3f, Wrist, raise);
            var st = new HandStyle { core = skin, rim = new Color(skin.r * 0.45f, skin.g * 0.38f, skin.b * 0.36f, 0.9f), smoke = skin };
            FxHand.Draw(d, wrist, HandDir, 0.62f, 1f, true, st, env);

            // The tongue: out, along the palm to the fingertips, back in. Twice.
            float lt = age - Start;
            if (lt <= 0f || lt >= Licks * LickTime) return;
            float ph = Mathf.Repeat(lt, LickTime) / LickTime;
            float ext = ph < 0.25f ? FxMath.OutCubic(ph / 0.25f) : ph < 0.75f ? 1f : 1f - FxMath.InCubic((ph - 0.75f) / 0.25f);
            float sweep = Mathf.Clamp01((ph - 0.2f) / 0.55f);
            Vector3 palm = wrist + HandDir * 0.12f, tips = wrist + HandDir * 0.48f;
            Vector3 tip = Vector3.Lerp(Mouth, Vector3.Lerp(palm, tips, sweep), ext);
            Vector3 mid = (Mouth + tip) * 0.5f + Vector3.left * 0.12f * ext + Vector3.forward * 0.05f;
            pts.Clear(); w1.Clear(); w2.Clear(); w3.Clear();
            for (int i = 0; i <= 10; i++)
            {
                float s = i / 10f;
                pts.Add(FxMath.Bezier(Mouth, mid, mid, tip, s));
                float w = (0.13f + 0.04f * Mathf.Sin(Mathf.PI * s)) * (s > 0.85f ? Mathf.Lerp(1f, 0.75f, (s - 0.85f) / 0.15f) : 1f);
                w1.Add(w); w2.Add(w * 0.18f); w3.Add(w * 0.25f);
            }
            d.Ribbon(FxMats.ShadeHard, FxMath.A(Tongue, env), pts, w1, 0.2f, 1f, 0.006f);
            d.Ribbon(FxMats.ShadeHard, FxMath.A(TongueDark, env), pts, w2, 0.2f, 1f, 0.0065f);
            // A wet shine along one side.
            for (int i = 0; i < pts.Count; i++) pts[i] += Vector3.right * 0.035f + Vector3.forward * 0.02f;
            d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.white, 0.45f * env), pts, w3, 0.2f, 1f, 0.007f);
            if (ext > 0.9f && sweep > 0f && sweep < 1f)
                d.Sprite(FxMats.Glow, FxMath.A(new Color(1f, 0.5f, 0.6f, 1f), 0.4f * env), tip, 0.35f, 0f, 0.0068f);
        }

        public void OnGUI(float age)
        {
            if (name.NullOrEmpty() || Done) return;
            Vector2 at = UI.MapToUIPosition(eater.DrawPos + Vector3.forward * 1.25f);
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            float total = Text.CalcSize(name).x;
            float x = at.x - total / 2f;
            float appear = Mathf.Clamp01(age / 0.3f);
            for (int i = 0; i < name.Length; i++)
            {
                string ch = name[i].ToString();
                float cw = Text.CalcSize(ch == " " ? "a" : ch).x;
                // Each letter goes when the tongue passes it.
                float eatenAt = Start + 0.25f * LickTime + (i + 0.5f) / name.Length * (Licks * LickTime - 0.35f * LickTime);
                float gone = Mathf.Clamp01((age - eatenAt) / 0.3f);
                float a = appear * (1f - gone);
                if (a > 0.01f)
                {
                    var r = new Rect(x - 2f, at.y - 16f - gone * 14f, cw + 4f, 32f);
                    GUI.color = new Color(0.25f, 0f, 0.04f, a * 0.8f);
                    Widgets.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), ch);
                    GUI.color = Color.Lerp(new Color(1f, 0.92f, 0.86f, a), new Color(0.95f, 0.2f, 0.25f, a), gone * 2f);
                    Widgets.Label(r, ch);
                }
                x += cw;
            }
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }
    }

    /// <summary>
    /// Quasi-spirits around their caster: each one orbits, wobbling in small circles of its own, dipping behind the
    /// caster and coming round in front, trailing light. New ones spiral out from the caster.
    /// </summary>
    public static class QuasiSpiritFx
    {
        private static readonly Dictionary<int, int> known = new Dictionary<int, int>();
        private static readonly Dictionary<long, float> born = new Dictionary<long, float>();
        private static readonly List<Vector3> pts = new List<Vector3>(10);
        private static readonly List<float> w1 = new List<float>(10), w2 = new List<float>(10);

        private static Vector3 Pos(float clock, int i, int n, float intro, bool tired)
        {
            float speed = tired ? 0.45f : 1.3f;
            float a = clock * speed + i * Mathf.PI * 2f / n + (1f - intro) * 5f;
            float r = (0.78f + 0.1f * Mathf.Sin(clock * 1.9f + i * 2.1f)) * intro;
            Vector3 orbit = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.42f + 0.32f);
            float g = clock * 6.3f + i * 1.7f;
            Vector3 gyre = new Vector3(Mathf.Cos(g), 0f, Mathf.Sin(g) * 0.8f) * 0.11f * intro;
            return orbit + gyre + Vector3.forward * 0.05f * Mathf.Sin(clock * 3.1f + i);
        }

        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (!p.RaceProps.Humanlike) return;
            Hediff_Gate g = ManaUtility.GateOf(p);
            int n = g?.spirits?.Count ?? 0;
            known.TryGetValue(p.thingIDNumber, out int had);
            if (n != had)
            {
                for (int i = had; i < n; i++) born[((long)p.thingIDNumber << 8) | (uint)i] = clock;
                known[p.thingIDNumber] = n;
            }
            if (n == 0) return;
            bool tired = Find.TickManager.TicksGame < g.spiritsTiredUntil;
            for (int i = 0; i < n; i++)
            {
                float since = born.TryGetValue(((long)p.thingIDNumber << 8) | (uint)i, out float b) ? clock - b : 99f;
                float intro = FxMath.OutBack(Mathf.Clamp01(since / 0.9f));
                Color col = ManaUtility.ColorOf(g.spirits[i]);
                Vector3 off = Pos(clock, i, n, intro, tired);
                float speed = tired ? 0.45f : 1.3f;
                bool behind = Mathf.Sin(clock * speed + i * Mathf.PI * 2f / n + (1f - intro) * 5f) > 0.15f;
                float yOff = behind ? d.Ground + 0.002f : 0.004f;
                float s = (tired ? 0.75f : 1f) * (behind ? 0.85f : 1f) * (g.bloomed ? 1.4f : 1f);
                float a = (tired ? 0.55f : 1f) * (behind ? 0.75f : 1f);
                Vector3 c = p.DrawPos + off;
                // A trail along where it's just been.
                pts.Clear(); w1.Clear(); w2.Clear();
                for (int k = 0; k < 8; k++)
                {
                    pts.Add(p.DrawPos + Pos(clock - k * 0.035f, i, n, intro, tired));
                    float u = k / 7f;
                    w1.Add(0.22f * s * (1f - u)); w2.Add(0.08f * s * (1f - u));
                }
                d.Ribbon(FxMats.GlowStrip, FxMath.A(col, 0.5f * a), pts, w1, 1f, 0.15f, yOff - 0.0003f);
                d.Ribbon(FxMats.GlowStrip, FxMath.A(Color.Lerp(col, Color.white, 0.6f), 0.7f * a), pts, w2, 1f, 0.15f, yOff - 0.0002f);
                float flick = 0.85f + 0.15f * Mathf.Sin(clock * 11f + i * 3f);
                d.Sprite(FxMats.Glow, FxMath.A(col, 0.75f * a * flick), c, 0.62f * s, 0f, yOff);
                d.Sprite(FxMats.Glow, FxMath.A(Color.Lerp(col, Color.white, 0.75f), a), c, 0.22f * s, 0f, yOff + 0.0002f);
                // Bloomed into a true spirit: a ring of its own light around it.
                if (g.bloomed) d.Sprite(FxMats.Ring, FxMath.A(Color.Lerp(col, Color.white, 0.4f), 0.6f * a), c, 0.5f * s, clock * 60f, yOff + 0.0001f);
                // Born just now: a little flare as it leaves the caster.
                if (since < 0.6f) d.Sprite(FxMats.Ring, FxMath.A(col, 1f - since / 0.6f), c, 0.3f + since * 1.6f, 0f, yOff + 0.0003f);
            }
        }
    }
}
