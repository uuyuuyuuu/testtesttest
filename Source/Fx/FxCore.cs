using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The effects engine. Everything is drawn as geometry built fresh each frame (ribbons along curves, fans, quads),
    // batched by material and colour into a handful of meshes. It keeps its own clock, which runs with game speed and
    // stops when paused. It never touches Verse.Rand: anything random here comes from hashes of a seed, so effects
    // can't change the game's random sequence.

    [StaticConstructorOnStartup]
    public static class FxMats
    {
        public static readonly Material Shade, ShadeHard, Ink, GlowStrip, InkGlow, Glow, Puff, PuffGlow, Ring, RingShade, Streak, StreakShade, Runes;
        // The particle set: a hot flash, a twinkle, smoke clumps, shards, a broken shockwave, a splash, ground cracks, an ember.
        public static readonly Material Flash, Spark, Shock, Splat, Crack, Ember;
        // Minerva's fists: a pale fist that takes on whatever colour it's drawn in, and its glowing afterimage.
        public static readonly Material Fist, FistGlow;
        public static readonly Material[] Smoke, Shard;

        static FxMats()
        {
            Shade = Make("Strip", ShaderDatabase.Transparent);
            ShadeHard = Make("StripHard", ShaderDatabase.Transparent);
            Ink = Make("Ink", ShaderDatabase.Transparent, true);
            GlowStrip = Make("Strip", ShaderDatabase.MoteGlow);
            InkGlow = Make("Ink", ShaderDatabase.MoteGlow, true);
            Glow = Make("Glow", ShaderDatabase.MoteGlow);
            Puff = Make("Puff", ShaderDatabase.Transparent);
            PuffGlow = Make("Puff", ShaderDatabase.MoteGlow);
            Ring = Make("Ring", ShaderDatabase.MoteGlow);
            RingShade = Make("Ring", ShaderDatabase.Transparent);
            Streak = Make("Streak", ShaderDatabase.MoteGlow);
            StreakShade = Make("Streak", ShaderDatabase.Transparent);
            Runes = Make("Runes", ShaderDatabase.MoteGlow, true);
            Flash = Make("Flash", ShaderDatabase.MoteGlow);
            Spark = Make("Spark", ShaderDatabase.MoteGlow);
            Shock = Make("Shock", ShaderDatabase.MoteGlow);
            Splat = Make("Splat", ShaderDatabase.Transparent);
            Crack = Make("Crack", ShaderDatabase.Transparent);
            Ember = Make("Ember", ShaderDatabase.MoteGlow);
            Fist = Make("Fist", ShaderDatabase.Transparent);
            FistGlow = Make("FistGlow", ShaderDatabase.MoteGlow);
            Smoke = new[] { Make("Smoke0", ShaderDatabase.Transparent), Make("Smoke1", ShaderDatabase.Transparent), Make("Smoke2", ShaderDatabase.Transparent) };
            Shard = new[] { Make("Shard0", ShaderDatabase.Transparent), Make("Shard1", ShaderDatabase.Transparent), Make("Shard2", ShaderDatabase.Transparent) };
        }

        private static Material Make(string tex, Shader shader, bool repeat = false)
        {
            Texture2D t = ContentFinder<Texture2D>.Get("ReZero/Effects/Fx/" + tex);
            if (repeat) t.wrapMode = TextureWrapMode.Repeat;
            else t.wrapMode = TextureWrapMode.Clamp;
            return MaterialPool.MatFrom(new MaterialRequest(t, shader, Color.white));
        }

        // Everything above the ground draws in one late queue of its own. Glow and shade shaders otherwise sit in
        // different queues, so glow was painted over the dark bodies (bright pink arms), and some of it went under
        // pawns. In one queue, Unity sorts our layers back to front by height, which is the order we build them in.
        public const int OverQueue = 3600;
        private static readonly Dictionary<Material, Material> over = new Dictionary<Material, Material>();

        public static Material Over(Material m)
        {
            if (!over.TryGetValue(m, out Material o))
            {
                o = new Material(m) { renderQueue = OverQueue };
                over[m] = o;
            }
            return o;
        }
    }

    /// <summary>Deterministic noise and easing. No game RNG.</summary>
    public static class FxMath
    {
        public static float Hash(int n)
        {
            unchecked
            {
                uint x = (uint)n * 747796405u + 2891336453u;
                x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
        public static float Hash(int a, int b) => Hash(a * 92821 + b * 68917);
        public static float Range(int seed, int k, float min, float max) => min + (max - min) * Hash(seed, k);
        public static float Noise(float x, int seed) => Mathf.PerlinNoise(x, seed * 0.173f + 0.5f) * 2f - 1f;
        public static float OutCubic(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
        public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float InOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        public static float OutBack(float t) { t = Mathf.Clamp01(t) - 1f; return 1f + t * t * (2.7f * t + 1.7f); }
        public static float Pulse(float t, float a, float b) => t <= a || t >= b ? 0f : Mathf.Sin((t - a) / (b - a) * Mathf.PI);
        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        public static Vector3 Perp(Vector3 f) => new Vector3(f.z, 0f, -f.x);
        public static Vector3 Rot(Vector3 v, float deg) => Quaternion.AngleAxis(deg, Vector3.up) * v;
        public static Vector3 Dir(float deg) => Quaternion.AngleAxis(deg, Vector3.up) * Vector3.forward;
        public static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }
        public static Color A(Color c, float a) { c.a *= Mathf.Clamp01(a); return c; }
    }

    /// <summary>Builds the frame's geometry, batched by material, colour and height, then draws each batch once.</summary>
    public class FxDraw
    {
        private class Layer
        {
            public Material mat;
            public Color col;
            public float y;
            public readonly List<Vector3> v = new List<Vector3>(256);
            public readonly List<Vector2> uv = new List<Vector2>(256);
            public readonly List<int> tri = new List<int>(512);
            public Mesh mesh;
        }

        private readonly Dictionary<(int, int, int), Layer> layers = new Dictionary<(int, int, int), Layer>();
        private readonly List<Layer> order = new List<Layer>();
        private static MaterialPropertyBlock mpb;
        private float baseY;
        public bool Light => RZMod.Settings.fxLevel < 2;
        /// <summary>Offset that puts geometry on the ground, under pawns (magic circles, scorch, shadows).</summary>
        public float Ground { get; private set; }

        public void Begin()
        {
            baseY = AltitudeLayer.MoteOverhead.AltitudeFor();
            Ground = AltitudeLayer.MoteLow.AltitudeFor() - baseY;
            foreach (Layer l in order) { l.v.Clear(); l.uv.Clear(); l.tri.Clear(); }
        }

        private Layer Get(Material m, Color c, float yOff)
        {
            int q(float f) => Mathf.Clamp(Mathf.RoundToInt(f * 31f), 0, 31);
            var key = (m.GetInstanceID(), (q(c.r) << 15) | (q(c.g) << 10) | (q(c.b) << 5) | q(c.a), Mathf.RoundToInt(yOff * 2000f));
            if (!layers.TryGetValue(key, out Layer l))
            {
                // Ground pieces (circles, shadows, scorch) keep their shader's queue so pawns stand on them.
                l = new Layer { mat = yOff < Ground * 0.5f ? m : FxMats.Over(m), col = c, y = yOff, mesh = new Mesh() };
                l.mesh.MarkDynamic();
                layers[key] = l;
                order.Add(l);
            }
            return l;
        }

        /// <summary>A strip along a polyline. u runs u0..u1 along it, v across. Width per point.</summary>
        public void Ribbon(Material m, Color c, List<Vector3> pts, List<float> widths, float u0 = 0f, float u1 = 1f, float yOff = 0f)
        {
            int n = pts.Count;
            if (n < 2 || c.a <= 0.004f) return;
            Layer l = Get(m, c, yOff);
            float y = baseY + yOff;
            int start = l.v.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(n - 1, i + 1)];
                Vector3 t = FxMath.Flat(b - a);
                if (t.sqrMagnitude < 1e-8f) t = Vector3.forward;
                Vector3 side = FxMath.Perp(t.normalized) * (widths[i] * 0.5f);
                Vector3 p = pts[i]; p.y = y;
                float u = Mathf.Lerp(u0, u1, i / (float)(n - 1));
                l.v.Add(p - side); l.uv.Add(new Vector2(u, 0f));
                l.v.Add(p + side); l.uv.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int k = start + i * 2;
                Tri(l, k, k + 2, k + 1);
                Tri(l, k + 1, k + 2, k + 3);
            }
        }

        /// <summary>A filled shape: a fan from the centre to the rim. With a strip texture, the rim comes out soft.</summary>
        public void Fan(Material m, Color c, Vector3 centre, List<Vector3> rim, float yOff = 0f, float rimV = 0.12f)
        {
            int n = rim.Count;
            if (n < 3 || c.a <= 0.004f) return;
            Layer l = Get(m, c, yOff);
            float y = baseY + yOff;
            int start = l.v.Count;
            centre.y = y;
            l.v.Add(centre); l.uv.Add(new Vector2(0.6f, 0.5f));
            for (int i = 0; i < n; i++) { Vector3 p = rim[i]; p.y = y; l.v.Add(p); l.uv.Add(new Vector2(0.6f, rimV)); }
            // Faces turned the wrong way are culled, so a rim wound the other way (a mirrored palm, a lower jaw)
            // vanished. Wind every triangle the way the camera sees it.
            for (int i = 0; i < n; i++) Tri(l, start, start + 1 + i, start + 1 + (i + 1) % n);
        }

        /// <summary>A textured quad, sx wide and sz long, turned by rot degrees.</summary>
        public void Quad(Material m, Color c, Vector3 centre, float sx, float sz, float rot = 0f, float yOff = 0f, float u0 = 0f, float u1 = 1f)
        {
            if (c.a <= 0.004f || sx <= 0f || sz <= 0f) return;
            Layer l = Get(m, c, yOff);
            centre.y = baseY + yOff;
            Vector3 f = FxMath.Dir(rot) * (sz * 0.5f), r = FxMath.Perp(FxMath.Dir(rot)) * (sx * 0.5f);
            int k = l.v.Count;
            l.v.Add(centre - f - r); l.uv.Add(new Vector2(u0, 0f));
            l.v.Add(centre - f + r); l.uv.Add(new Vector2(u0, 1f));
            l.v.Add(centre + f - r); l.uv.Add(new Vector2(u1, 0f));
            l.v.Add(centre + f + r); l.uv.Add(new Vector2(u1, 1f));
            l.tri.Add(k); l.tri.Add(k + 2); l.tri.Add(k + 1);
            l.tri.Add(k + 1); l.tri.Add(k + 2); l.tri.Add(k + 3);
        }

        /// <summary>A sprite stretched to its own width and length (texture up along <paramref name="rot"/>).</summary>
        public void Sprite2(Material m, Color c, Vector3 centre, float width, float length, float rot = 0f, float yOff = 0f)
        {
            if (c.a <= 0.004f || width <= 0f || length <= 0f) return;
            Layer l = Get(m, c, yOff);
            centre.y = baseY + yOff;
            Vector3 f = FxMath.Dir(rot) * (length * 0.5f), r = FxMath.Perp(FxMath.Dir(rot)) * (width * 0.5f);
            int k = l.v.Count;
            l.v.Add(centre - f - r); l.uv.Add(new Vector2(0f, 0f));
            l.v.Add(centre - f + r); l.uv.Add(new Vector2(1f, 0f));
            l.v.Add(centre + f - r); l.uv.Add(new Vector2(0f, 1f));
            l.v.Add(centre + f + r); l.uv.Add(new Vector2(1f, 1f));
            l.tri.Add(k); l.tri.Add(k + 2); l.tri.Add(k + 1);
            l.tri.Add(k + 1); l.tri.Add(k + 2); l.tri.Add(k + 3);
        }

        /// <summary>A radial sprite (glow, puff, ring) of a given diameter.</summary>
        public void Sprite(Material m, Color c, Vector3 centre, float size, float rot = 0f, float yOff = 0f)
        {
            if (c.a <= 0.004f || size <= 0f) return;
            Layer l = Get(m, c, yOff);
            centre.y = baseY + yOff;
            Vector3 f = FxMath.Dir(rot) * (size * 0.5f), r = FxMath.Perp(FxMath.Dir(rot)) * (size * 0.5f);
            int k = l.v.Count;
            l.v.Add(centre - f - r); l.uv.Add(new Vector2(0f, 0f));
            l.v.Add(centre - f + r); l.uv.Add(new Vector2(1f, 0f));
            l.v.Add(centre + f - r); l.uv.Add(new Vector2(0f, 1f));
            l.v.Add(centre + f + r); l.uv.Add(new Vector2(1f, 1f));
            l.tri.Add(k); l.tri.Add(k + 2); l.tri.Add(k + 1);
            l.tri.Add(k + 1); l.tri.Add(k + 2); l.tri.Add(k + 3);
        }

        /// <summary>A ring band of runes (or any tiling strip) around a centre, turning.</summary>
        public void Band(Material m, Color c, Vector3 centre, float radius, float width, float turn, int segments = 48, float tiles = 6f, float yOff = 0f)
        {
            if (c.a <= 0.004f || radius <= 0f) return;
            Layer l = Get(m, c, yOff);
            float y = baseY + yOff;
            int start = l.v.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = turn + i * 360f / segments;
                Vector3 d = FxMath.Dir(a);
                Vector3 inner = centre + d * (radius - width * 0.5f), outer = centre + d * (radius + width * 0.5f);
                inner.y = outer.y = y;
                // Keep clear of the texture's faded first columns, so a closed ring has no seam.
                float u = 0.12f + i * (tiles - 0.12f) / segments;
                l.v.Add(inner); l.uv.Add(new Vector2(u, 0f));
                l.v.Add(outer); l.uv.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Tri(l, k, k + 2, k + 1);
                Tri(l, k + 1, k + 2, k + 3);
            }
        }

        /// <summary>Adds a triangle wound so it faces the camera (back faces are culled).</summary>
        private static void Tri(Layer l, int a, int b, int c)
        {
            Vector3 vb = l.v[b] - l.v[a], vc = l.v[c] - l.v[a];
            if (vb.x * vc.z - vb.z * vc.x > 0f) { int t = b; b = c; c = t; }
            l.tri.Add(a); l.tri.Add(b); l.tri.Add(c);
        }

        public void Flush()
        {
            mpb ??= new MaterialPropertyBlock();
            foreach (Layer l in order)
            {
                if (l.v.Count == 0) { if (l.mesh.vertexCount > 0) l.mesh.Clear(); continue; }
                l.mesh.Clear();
                l.mesh.SetVertices(l.v);
                l.mesh.SetUVs(0, l.uv);
                l.mesh.SetTriangles(l.tri, 0);
                l.mesh.RecalculateBounds();
                mpb.SetColor(ShaderPropertyIDs.Color, l.col);
                Graphics.DrawMesh(l.mesh, Matrix4x4.identity, l.mat, 0, null, 0, mpb);
            }
            // Don't let the cache grow without end when lots of colours have come and gone.
            if (order.Count > 160)
            {
                foreach (Layer l in order) Object.Destroy(l.mesh);
                layers.Clear();
                order.Clear();
            }
        }
    }

    public abstract class FxEffect
    {
        public float born, life = 1f, delay;
        public bool silent;   // no sound of its own (the caller plays one, or it's only decoration)
        public Map map;
        public int seed;
        public virtual bool Done => false;
        /// <summary>Draw at this many seconds (game time) after it started.</summary>
        public abstract void Draw(FxDraw d, float age);
    }

    /// <summary>Holds and draws a map's live effects.</summary>
    public class FxManager : MapComponent
    {
        private readonly List<FxEffect> live = new List<FxEffect>();
        private readonly FxDraw draw = new FxDraw();
        public float clock;
        private static int seeds;

        public FxManager(Map map) : base(map) { }

        public static FxManager Of(Map map) => map?.GetComponent<FxManager>();

        public static bool On => RZMod.Settings.fxLevel > 0;

        public static T Add<T>(Map map, T e) where T : FxEffect
        {
            if (map == null || e == null) return e;
            try { FxAudio.OnAdd(map, e); } catch (System.Exception ex) { Log.ErrorOnce("[Re:Zero] Effect sound failed: " + ex.Message, 0x52A74); }
            if (!On) return e;
            FxManager m = Of(map);
            if (m == null) return e;
            e.born = m.clock + e.delay;
            e.map = map;
            if (e.seed == 0) e.seed = ++seeds * 7919 + 13;
            m.live.Add(e);
            if (m.live.Count > 300) m.live.RemoveAt(0);
            return e;
        }

        public override void MapComponentUpdate()
        {
            TickManager tm = Find.TickManager;
            float dt = Mathf.Min(Time.deltaTime, 0.1f) * (tm.Paused ? 0f : tm.TickRateMultiplier);
            clock += dt;
            bool visible = Find.CurrentMap == map && !WorldRendererUtility.WorldSelected && On;
            if (!visible && live.Count == 0) return;
            if (visible)
            {
                draw.Begin();
                try { FxAmbient.Draw(map, draw, clock); }
                catch (System.Exception ex) { Log.ErrorOnce($"[Re:Zero] Ambient effects failed: {ex}", 0x52A72); }
            }
            for (int i = live.Count - 1; i >= 0; i--)
            {
                FxEffect e = live[i];
                float age = clock - e.born;
                if (age > e.life || e.Done) { live.RemoveAt(i); continue; }
                if (!visible || age < 0f) continue;
                try { e.Draw(draw, age); }
                catch (System.Exception ex) { Log.ErrorOnce($"[Re:Zero] Effect {e.GetType().Name} failed: {ex}", 0x52A70 ^ e.GetType().Name.GetHashCode()); live.RemoveAt(i); }
            }
            if (visible) draw.Flush();
        }

        public override void MapComponentOnGUI()
        {
            if (live.Count == 0 || Find.CurrentMap != map || WorldRendererUtility.WorldSelected) return;
            for (int i = 0; i < live.Count; i++)
            {
                if (!(live[i] is IFxGui g)) continue;
                float age = clock - live[i].born;
                if (age < 0f || age > live[i].life) continue;
                try { g.OnGUI(age); }
                catch (System.Exception ex) { Log.ErrorOnce($"[Re:Zero] Effect text failed: {ex}", 0x52A73); }
            }
        }

        public static void Shake(float mag)
        {
            if (On) Find.CameraDriver?.shaker?.DoShake(mag);
        }
    }
}
