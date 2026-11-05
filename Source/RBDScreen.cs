using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    // ───────────────────────── The moment of death ─────────────────────────
    // The camera closes in on the holder, time drags to a halt, the colour drains out of the world,
    // and only then does the Witch's dark open. Then the death screen takes over, drawn over the grey still.

    public class Window_RBDCinematic : Window
    {
        /// <summary>Read by the TickRateMultiplier patch while the world is slowing.</summary>
        public static bool Slowing;
        public static float TimeFactor = 1f;

        private const float SlowTime = 2.3f, MonoAt = 2.35f, MonoTime = 0.9f, End = 3.7f;

        private readonly LoopCarry carry;
        private readonly Pawn holder;
        private readonly Map focusMap;
        private readonly IntVec3 focusCell;
        private float opened = -1f, monoStart = -1f, captureAsked;
        private bool camReady, panning, captureTried, capturing, closed;
        private Vector3 fromPos, toPos;
        private float fromSize, toSize;
        private Texture2D still;

        public static void Begin(LoopCarry carry, Pawn holder, Map focusMap = null, IntVec3 focusCell = default)
        {
            if (!RZMod.Settings.rbdCinematic)
            {
                Find.WindowStack.Add(new Dialog_ReturnByDeath(carry, holder, null));
                return;
            }
            Find.WindowStack.Add(new Window_RBDCinematic(carry, holder, focusMap, focusCell));
        }

        public Window_RBDCinematic(LoopCarry carry, Pawn holder, Map focusMap, IntVec3 focusCell)
        {
            this.carry = carry;
            this.holder = holder;
            this.focusMap = focusMap;
            this.focusCell = focusCell;
            layer = WindowLayer.Super;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnCancel = false;
            closeOnClickedOutside = false;
            doCloseX = false;
            preventCameraMotion = true;
            preventSave = true;
        }

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;
        private float T => opened < 0f ? 0f : Time.realtimeSinceStartup - opened;

        public override void PostOpen()
        {
            base.PostOpen();
            opened = Time.realtimeSinceStartup;
            Slowing = true;
            TimeFactor = 1f;
            if (RZMod.Settings.rbdSounds) RZ_RBDDefOf.RZ_RBD_CallOfTheWitch?.PlayOneShotOnCamera();
        }

        public override void PostClose()
        {
            base.PostClose();
            closed = true;
            Slowing = false;
            TimeFactor = 1f;
        }

        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>Find where the body lies (it may only become a corpse a moment after the death call) and frame it.</summary>
        private void SetUpCamera()
        {
            camReady = true;
            Thing body = (Thing)holder?.Corpse ?? holder;
            Map map = body?.MapHeld;
            IntVec3 cell = body?.PositionHeld ?? IntVec3.Invalid;
            if (map == null && focusMap != null && focusCell.IsValid) { map = focusMap; cell = focusCell; }   // carried off: where they were last seen
            if (map != null && !Find.Maps.Contains(map)) map = null;   // the map they died on has already closed
            if (map == null || !cell.IsValid || Find.CameraDriver == null) return;
            if (Find.CurrentMap != map || WorldRendererUtility.WorldSelected)
                CameraJumper.TryJump(new GlobalTargetInfo(cell, map));
            CameraDriver cam = Find.CameraDriver;
            fromPos = Traverse.Create(cam).Field("rootPos").GetValue<Vector3>();
            if (fromPos == Vector3.zero) fromPos = cam.MapPosition.ToVector3Shifted();
            fromSize = cam.RootSize;
            toPos = cell.ToVector3Shifted();
            toPos.y = fromPos.y;
            toSize = Mathf.Max(cam.config?.sizeRange.min ?? 11f, Mathf.Min(fromSize, 12f) * 0.85f);
            panning = true;
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            float t = T;
            if (!camReady) SetUpCamera();
            if (panning)
            {
                float k = Smooth(t / 2.1f);
                // Ease in hard at the end: a slow drift that suddenly sinks onto the body.
                float z = k * k;
                Find.CameraDriver?.SetRootPosAndSize(Vector3.Lerp(fromPos, toPos, k), Mathf.Lerp(fromSize, toSize, z));
                if (t > 2.1f) panning = false;
            }
            // Time drags: 1× → nothing, then the world is held still.
            TimeFactor = Mathf.Max(0.02f, 1f - Smooth(t / SlowTime));
            if (t >= SlowTime) forcePause = true;

            // The screen can only be read once a frame has finished drawing, so the grab is queued for the end of
            // this frame, and nothing of ours is drawn in it.
            if (t >= MonoAt && !captureTried)
            {
                captureTried = true;
                capturing = true;
                captureAsked = t;
                RBDVisuals.RequestCapture(tex =>
                {
                    if (closed) { if (tex != null) Object.Destroy(tex); return; }
                    still = tex;
                    capturing = false;
                    monoStart = T;
                });
            }
            if (capturing && t - captureAsked > 0.6f) { capturing = false; monoStart = t; }   // never came back: grey wash
            if (monoStart >= 0f && t >= Mathf.Max(End, monoStart + MonoTime + 0.4f))
            {
                Texture2D s = still;
                still = null;
                Close(false);
                Find.WindowStack.Add(new Dialog_ReturnByDeath(carry, holder, s));
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            float t = T;
            if (capturing) return;

            // The edges darken first, as if the world were narrowing to one point.
            GUI.color = new Color(1f, 1f, 1f, Smooth(t / 2.5f) * 0.85f);
            GUI.DrawTexture(inRect, RBDVisuals.Vignette);

            float mono = monoStart < 0f ? 0f : Smooth((t - monoStart) / MonoTime);
            if (mono > 0f)
            {
                if (still != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, mono);
                    GUI.DrawTexture(inRect, still);
                    GUI.color = new Color(1f, 1f, 1f, mono * 0.85f);
                    GUI.DrawTexture(inRect, RBDVisuals.Vignette);
                }
                else Widgets.DrawBoxSolid(inRect, new Color(0.42f, 0.42f, 0.44f, mono * 0.6f));   // no capture: a grey wash
            }
            // One heartbeat, the last one, right before the dark comes in.
            float beat = monoStart < 0f ? 0f : Mathf.Exp(-Mathf.Abs(t - (monoStart + 0.85f)) * 12f);
            Widgets.DrawBoxSolid(inRect, new Color(0f, 0f, 0f, beat * 0.35f));
            GUI.color = Color.white;
        }
    }

    [HarmonyPatch(typeof(TickManager), nameof(TickManager.TickRateMultiplier), MethodType.Getter)]
    public static class Patch_TickRateMultiplier
    {
        public static void Postfix(ref float __result)
        {
            if (Window_RBDCinematic.Slowing) __result *= Window_RBDCinematic.TimeFactor;
        }
    }

    // ───────────────────────── Shared art ─────────────────────────

    [StaticConstructorOnStartup]
    public static class RBDVisuals
    {
        public const int Variants = 2, Frames = 8;
        public static readonly Texture2D[,] Hand = new Texture2D[Variants, Frames];
        public static readonly Texture2D[,] HandGlow = new Texture2D[Variants, Frames];
        public static readonly Texture2D Orb = ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Orb");
        public static readonly Texture2D Glow = ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Glow");
        public static readonly Texture2D Fog = ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Fog");
        public static readonly Texture2D Vignette = ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Vignette");
        public static readonly Texture2D[] Smoke =
        {
            ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Smoke0"), ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Smoke1"),
            ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Smoke2"), ContentFinder<Texture2D>.Get("ReZero/UI/RBD/Smoke3"),
        };

        // One violet for every rim and glow (the hand textures are baked with the same colour).
        public static readonly Color Violet = new Color(0.50f, 0.36f, 1f);
        public static readonly Color Ink = new Color(0.01f, 0.008f, 0.02f);
        public static readonly Color Pale = new Color(0.88f, 0.86f, 0.95f);

        static RBDVisuals()
        {
            for (int v = 0; v < Variants; v++)
                for (int f = 0; f < Frames; f++)
                {
                    Hand[v, f] = ContentFinder<Texture2D>.Get($"ReZero/UI/RBD/Hand{v}_{f}");
                    HandGlow[v, f] = ContentFinder<Texture2D>.Get($"ReZero/UI/RBD/Hand{v}_{f}_Glow");
                }
        }

        public static float EaseOut(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 3f);

        /// <summary>Heartbeat: a sharp double pulse roughly once a second.</summary>
        public static float Beat(float t)
        {
            float b = t % 1.05f;
            return Mathf.Exp(-b * 14f) + 0.6f * Mathf.Exp(-Mathf.Abs(b - 0.22f) * 18f);
        }

        /// <summary>
        /// Reads the finished frame at the end of this frame and hands back a grey copy (slightly cold, a little more
        /// contrast), or null if the engine won't give the screen back; callers then fade to a dark wash instead.
        /// </summary>
        public static void RequestCapture(System.Action<Texture2D> done)
        {
            try { Current.Root.StartCoroutine(CaptureAtEndOfFrame(done)); }
            catch (System.Exception e)
            {
                Log.Warning("[Re:Zero] Death screen could not schedule a screen grab: " + e.Message);
                done(null);
            }
        }

        private static IEnumerator CaptureAtEndOfFrame(System.Action<Texture2D> done)
        {
            yield return new WaitForEndOfFrame();
            Texture2D result = null;
            try { result = CaptureGreyNow(); }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Death screen grab failed: " + e.Message); }
            done(result);
        }

        private static Texture2D CaptureGreyNow()
        {
            Color32[] px = null;
            int w = 0, h = 0;
            string how = null;
            try
            {
                w = Screen.width; h = Screen.height;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
                px = tex.GetPixels32();
                Object.Destroy(tex);
                how = "ReadPixels";
            }
            catch (System.Exception e) { Log.Message("[Re:Zero] ReadPixels unavailable: " + e.Message); }
            if (Blank(px))
            {
                try
                {
                    Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                    if (tex != null) { w = tex.width; h = tex.height; px = tex.GetPixels32(); Object.Destroy(tex); how = "ScreenCapture"; }
                }
                catch (System.Exception e) { Log.Message("[Re:Zero] ScreenCapture unavailable: " + e.Message); }
            }
            if (Blank(px) || px.Length != w * h)
            {
                Log.Warning("[Re:Zero] Death screen could not read the screen back; the world fades to dark instead of grey.");
                return null;
            }
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                float l = (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f;
                l = Mathf.Clamp01((l - 0.5f) * 1.18f + 0.47f);
                l = l * l * (3f - 2f * l) * 0.5f + l * 0.5f;
                byte g = (byte)(l * 255f);
                px[i] = new Color32(g, g, (byte)Mathf.Min(255, g + 5), 255);
            }
            var grey = new Texture2D(w, h, TextureFormat.RGBA32, false);
            grey.SetPixels32(px);
            grey.Apply(false);
            Log.Message($"[Re:Zero] Death screen captured the world via {how}.");
            return grey;
        }

        private static bool Blank(Color32[] px)
        {
            if (px == null || px.Length == 0) return true;
            long sum = 0;
            int step = Mathf.Max(1, px.Length / 4096), n = 0;
            for (int i = 0; i < px.Length; i += step, n++) sum += px[i].r + px[i].g + px[i].b;
            return sum / (3L * n) < 2;
        }
    }

    // ───────────────────────── The Witch's arms ─────────────────────────

    /// <summary>
    /// Long black arms reaching in from beyond the edges of the screen toward the centre: they sway like something
    /// under water, trail black smoke, glow violet, and their claws open and clench with the heartbeat.
    /// Shared by the death screen and the loading screen after a return, so the arms never stop moving.
    /// </summary>
    public class RBDHands
    {
        private class Arm
        {
            public float angle, baseOffset, delay, stop, phase, speed, bow, thick, handScale;
            public int variant;
            public bool giant;
            // per-frame geometry
            public readonly List<Vector2> pts = new List<Vector2>();
            public readonly List<float> widths = new List<float>();
            public float reach, handH, rot, smokeDebt;
            public Vector2 tip, tangent;
        }

        private class Puff
        {
            public Vector2 pos, vel;
            public float age, life, size0, size1, alpha;
            public int tex;
            public bool flip, front;
        }

        private readonly List<Arm> arms = new List<Arm>();
        private readonly List<Puff> puffs = new List<Puff>();
        private readonly System.Random rng;
        private float lastFrame = -1f, edgeDebt;
        private const int MaxPuffs = 420;

        public RBDHands(int seed)
        {
            rng = new System.Random(seed);
            // Each hand stops in a ring around the centre, claws just short of it, so they never pile up.
            const int count = 8;
            for (int i = 0; i < count; i++)
                arms.Add(new Arm
                {
                    angle = (118f + i * 304f / (count - 1) + R(-8f, 8f)) * Mathf.Deg2Rad,   // the bottom is left to the big one
                    baseOffset = R(-0.5f, 0.5f),
                    delay = 0.35f + i % 3 * 0.45f + R(0f, 0.5f),
                    stop = R(0.05f, 0.12f),
                    phase = R(0f, 6.28f),
                    speed = R(1.4f, 2.3f),
                    bow = R(-0.18f, 0.18f),
                    thick = R(3.0f, 3.8f),
                    handScale = R(0.27f, 0.33f),
                    variant = rng.Next(RBDVisuals.Variants),
                });
            // The big one: from below, slowly, stopping under the words. Drawn first, behind everything.
            arms.Insert(0, new Arm { angle = 90f * Mathf.Deg2Rad, delay = 2.4f, stop = 0.17f, phase = 1f, speed = 0.9f, bow = 0.05f, thick = 2.4f, handScale = 0.55f, variant = rng.Next(RBDVisuals.Variants), giant = true });
        }

        private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>
        /// Lays an arm out along a swaying curve from far off-screen to its hand. A travelling wave runs down the
        /// limb toward the hand, with a slow bow on top. Points are spaced by arc length relative to the local
        /// width, so the outline stays smooth however long the arm gets.
        /// </summary>
        private void Layout(Arm a, Vector2 c, float scr, float diag, float t, float beat)
        {
            a.pts.Clear();
            a.widths.Clear();
            a.reach = RBDVisuals.EaseOut((t - a.delay) / (a.giant ? 4.5f : 2.6f));
            if (a.reach <= 0f) return;

            a.handH = scr * a.handScale * (1f + 0.03f * Mathf.Sin(t * 2.1f + a.phase));
            Vector2 dir = new Vector2(Mathf.Cos(a.angle), Mathf.Sin(a.angle));
            Vector2 from = c + new Vector2(Mathf.Cos(a.angle + a.baseOffset), Mathf.Sin(a.angle + a.baseOffset)) * diag * 0.62f;
            float sway = Mathf.Sin(t * 0.7f + a.phase) * 0.08f;
            Vector2 tipDir = new Vector2(Mathf.Cos(a.angle + sway), Mathf.Sin(a.angle + sway));
            // The wrist stops a hand's length out, so the claws end just short of the centre.
            float stopR = a.handH * 0.9f + a.stop * scr - (a.giant ? 0f : beat * scr * 0.02f);
            Vector2 to = c + tipDir * Mathf.Lerp(diag * 0.62f, stopR, a.reach);
            Vector2 along = to - from;
            float len = along.magnitude;
            if (len < 1f) return;
            Vector2 n = new Vector2(-along.y, along.x) / len;

            float wrist = a.handH * 0.667f * 0.19f;
            float amp = (a.giant ? 0.025f : 0.05f) * len;
            float bowNow = a.bow * len * (0.6f + 0.4f * Mathf.Sin(t * 0.5f + a.phase));
            int fine = Mathf.Clamp((int)(len / 3f), 60, 600);
            Vector2 prev = Vector2.zero;
            float travelled = 0f;
            for (int i = 0; i <= fine; i++)
            {
                float s = i / (float)fine;
                float wave = Mathf.Sin(s * 7.5f - t * a.speed * 2.2f + a.phase) * amp * s * (1.15f - s);
                Vector2 p = from + along * s + n * (wave + Mathf.Sin(s * Mathf.PI) * bowNow);
                // Thick where it leaves the dark, thin at the wrist, breathing slowly.
                float w = Mathf.Lerp(wrist * a.thick, wrist, Mathf.Pow(s, 0.65f)) * (1f + 0.035f * Mathf.Sin(s * 4f - t * 1.6f + a.phase));
                if (i > 0) travelled += (p - prev).magnitude;
                prev = p;
                if (i == 0 || i == fine || travelled >= w * 0.18f)
                {
                    a.pts.Add(p);
                    a.widths.Add(w);
                    travelled = 0f;
                }
            }
            int last = a.pts.Count - 1;
            a.tip = a.pts[last];
            Vector2 tan = a.tip - a.pts[Mathf.Max(0, last - 2)];
            a.tangent = tan.sqrMagnitude > 0.01f ? tan.normalized : -dir;
            a.rot = Mathf.Atan2(a.tangent.y, a.tangent.x) * Mathf.Rad2Deg + 90f;
            // The arm runs on under the hand's wrist, which fades out in the texture: one continuous limb, no cuff.
            for (float d = wrist * 0.18f; d <= a.handH * 0.30f; d += wrist * 0.18f)
            {
                a.pts.Add(a.tip + a.tangent * d);
                a.widths.Add(wrist);
            }
        }

        /// <summary>Claw pose: half-open while reaching, clenching with each heartbeat, closing as it gets near.</summary>
        private static int Frame(Arm a, float t, float beat)
        {
            float curl = 0.12f + 0.22f * (0.5f + 0.5f * Mathf.Sin(t * 1.3f + a.phase)) + beat * 0.45f + Mathf.Clamp01(a.reach - 0.85f) * 1.2f;
            return Mathf.Clamp(Mathf.RoundToInt(curl * (RBDVisuals.Frames - 1)), 0, RBDVisuals.Frames - 1);
        }

        /// <summary>Advance the arms and smoke. Call once per frame (on the repaint pass).</summary>
        public void Step(Rect r, float t, float beat, bool edgeSmoke)
        {
            float now = Time.realtimeSinceStartup;
            float dt = lastFrame < 0f ? 0f : Mathf.Clamp(now - lastFrame, 0f, 0.1f);
            lastFrame = now;
            float scr = Mathf.Min(r.width, r.height);
            float diag = Mathf.Sqrt(r.width * r.width + r.height * r.height);
            foreach (Arm a in arms) Layout(a, r.center, scr, diag, t, beat);
            foreach (Arm a in arms) Emit(a, dt, scr / 1000f);
            if (edgeSmoke) EmitEdges(r, dt, t, scr);
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                Puff p = puffs[i];
                p.age += dt;
                p.pos += p.vel * dt;
                p.vel *= 1f - 0.4f * dt;
                if (p.age >= p.life) puffs.RemoveAt(i);
            }
        }

        private void Emit(Arm a, float dt, float scale)
        {
            if (a.pts.Count < 4) return;
            a.smokeDebt += dt * (a.giant ? 30f : 22f) * a.reach;
            while (a.smokeDebt >= 1f)
            {
                a.smokeDebt -= 1f;
                if (puffs.Count >= MaxPuffs) puffs.RemoveAt(0);   // oldest goes first, so the arms never run dry
                Vector2 p, n;
                float w;
                if (rng.NextDouble() < 0.3)
                {
                    // off the hand and claws
                    p = a.tip - a.tangent * a.handH * R(0.35f, 0.85f) + new Vector2(-a.tangent.y, a.tangent.x) * a.handH * R(-0.22f, 0.22f);
                    n = (p - a.tip).sqrMagnitude > 0.01f ? (p - a.tip).normalized : -a.tangent;
                    w = a.handH * 0.14f;
                }
                else
                {
                    int i = Mathf.Min(a.pts.Count - 1, (int)((float)rng.NextDouble() * a.pts.Count));
                    Vector2 seg = a.pts[Mathf.Min(i + 1, a.pts.Count - 1)] - a.pts[Mathf.Max(i - 1, 0)];
                    n = seg.sqrMagnitude > 0.01f ? new Vector2(-seg.y, seg.x).normalized : Vector2.up;
                    if (rng.NextDouble() < 0.5) n = -n;
                    w = a.widths[i];
                    p = a.pts[i] + n * w * R(0.45f, 0.65f);   // born at the edge of the limb, not inside it
                }
                puffs.Add(new Puff
                {
                    pos = p,
                    vel = n * R(18f, 46f) * scale + new Vector2(R(-6f, 6f), -R(14f, 34f)) * scale,
                    life = R(1.6f, 3.2f),
                    size0 = w * R(0.9f, 1.2f),
                    size1 = w * R(3.0f, 4.2f),
                    alpha = R(0.6f, 0.9f),
                    tex = rng.Next(RBDVisuals.Smoke.Length),
                    flip = rng.NextDouble() < 0.5,
                    front = rng.NextDouble() < 0.45,
                });
            }
        }

        /// <summary>The dark also floods in from the edges of the screen, heavier as time passes.</summary>
        private void EmitEdges(Rect r, float dt, float t, float scr)
        {
            edgeDebt += dt * Mathf.Lerp(4f, 14f, Mathf.Clamp01(t / 5f));
            while (edgeDebt >= 1f)
            {
                edgeDebt -= 1f;
                if (puffs.Count >= MaxPuffs) puffs.RemoveAt(0);
                float a = R(0f, Mathf.PI * 2f);
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float k = Mathf.Min(r.width / 2f / Mathf.Max(0.001f, Mathf.Abs(d.x)), r.height / 2f / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                puffs.Add(new Puff
                {
                    pos = r.center + d * k * R(1.0f, 1.08f),
                    vel = -d * R(18f, 45f) * scr / 1000f,
                    life = R(3f, 5f),
                    size0 = scr * R(0.18f, 0.26f),
                    size1 = scr * R(0.38f, 0.55f),
                    alpha = R(0.45f, 0.7f),
                    tex = rng.Next(RBDVisuals.Smoke.Length),
                    flip = rng.NextDouble() < 0.5,
                });
            }
        }

        private void DrawPuffs(bool front, float master)
        {
            Color v = RBDVisuals.Violet, ink = RBDVisuals.Ink;
            foreach (Puff p in puffs)
            {
                if (p.front != front) continue;
                float k = p.age / p.life;
                float size = Mathf.Lerp(p.size0, p.size1, Mathf.Sqrt(k));
                float al = p.alpha * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) * master * (front ? 0.6f : 1f);
                Rect uv = p.flip ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
                // A faint violet lining, so black smoke still reads against the dark.
                float s2 = size * 1.18f;
                GUI.color = new Color(v.r, v.g, v.b, al * 0.24f);
                GUI.DrawTextureWithTexCoords(new Rect(p.pos.x - s2 / 2f, p.pos.y - s2 / 2f, s2, s2), RBDVisuals.Smoke[p.tex], uv);
                GUI.color = new Color(ink.r, ink.g, ink.b, al);
                GUI.DrawTextureWithTexCoords(new Rect(p.pos.x - size / 2f, p.pos.y - size / 2f, size, size), RBDVisuals.Smoke[p.tex], uv);
            }
        }

        private static void DrawAt(Texture2D tex, Vector2 center, float size, Color col)
        {
            GUI.color = col;
            GUI.DrawTexture(new Rect(center.x - size / 2f, center.y - size / 2f, size, size), tex);
        }

        private static void DrawHand(Texture2D tex, Vector2 wrist, float h, float rot, Color col)
        {
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(rot, wrist);
            GUI.color = col;
            float w = h * 0.667f;
            GUI.DrawTexture(new Rect(wrist.x - w / 2f, wrist.y - h, w, h), tex);
            GUI.matrix = m;
        }

        public void Draw(float t, float beat, float master = 1f)
        {
            Color v = RBDVisuals.Violet, ink = RBDVisuals.Ink;
            // Smoke behind the arms, and the soft halo the limbs give off.
            DrawPuffs(false, master);
            foreach (Arm a in arms)
                for (int i = 0; i < a.pts.Count; i += 3)
                    DrawAt(RBDVisuals.Glow, a.pts[i], a.widths[i] * 3.4f, new Color(v.r, v.g, v.b, 0.10f * a.reach * (1f + beat * 0.6f) * master));
            foreach (Arm a in arms)
                if (a.reach > 0f)
                    DrawHand(RBDVisuals.HandGlow[a.variant, Frame(a, t, beat)], a.tip, a.handH, a.rot, new Color(v.r, v.g, v.b, (a.giant ? 0.3f : 0.45f) * a.reach * (0.8f + beat * 0.4f) * master));

            // A thin bright rim, then the black body on top, so crossing limbs merge into one shadow.
            foreach (Arm a in arms)
            {
                float al = Mathf.Min(1f, a.reach * 2f) * master;
                for (int i = 0; i < a.pts.Count; i++)
                    DrawAt(RBDVisuals.Orb, a.pts[i], a.widths[i] * 1.05f + 3f, new Color(v.r, v.g, v.b, 0.95f * al));
            }
            foreach (Arm a in arms)
                for (int i = 0; i < a.pts.Count; i++)
                    DrawAt(RBDVisuals.Orb, a.pts[i], a.widths[i], new Color(ink.r, ink.g, ink.b, master));

            // The hands, opening and clenching.
            foreach (Arm a in arms)
                if (a.reach > 0f)
                    DrawHand(RBDVisuals.Hand[a.variant, Frame(a, t, beat)], a.tip, a.handH, a.rot, new Color(1f, 1f, 1f, Mathf.Min(1f, a.reach * 2f) * master));

            DrawPuffs(true, master);
            GUI.color = Color.white;
        }
    }

    // ───────────────────────── Sound that survives a reload ─────────────────────────

    /// <summary>
    /// The whisper is played on our own audio source that outlives scene changes, so "I love you" carries on
    /// through the loading screen. Falls back to the normal sound system if the engine won't allow it.
    /// </summary>
    public static class RBDAudio
    {
        private static GameObject holder;
        private static AudioSource source;

        public static void Play(string clipPath, SoundDef fallback, float volume)
        {
            try
            {
                AudioClip clip = ContentFinder<AudioClip>.Get(clipPath, false);
                if (clip == null) throw new System.Exception("clip not found");
                if (source == null)
                {
                    holder = new GameObject("ReZero_WitchVoice");
                    Object.DontDestroyOnLoad(holder);
                    source = holder.AddComponent<AudioSource>();
                }
                source.Stop();
                source.clip = clip;
                source.loop = false;
                source.volume = volume * Prefs.VolumeGame;
                source.Play();
            }
            catch (System.Exception e)
            {
                Log.Message("[Re:Zero] Persistent voice unavailable, using normal sound: " + e.Message);
                fallback?.PlayOneShotOnCamera();
            }
        }

        public static void Stop()
        {
            try { if (source != null) source.Stop(); }
            catch { }
        }
    }

    // ───────────────────────── The death screen ─────────────────────────

    /// <summary>Over the frozen grey world, the Witch's arms close in on the body. Then the whisper.</summary>
    public class Dialog_ReturnByDeath : Window
    {
        private const float WhisperAt = 3.4f;

        private readonly LoopCarry carry;
        private readonly Pawn holder;
        private Texture2D still;
        private readonly RBDHands hands;
        private float opened = -1f;
        private bool whispered;
        private Sustainer theme;

        public Dialog_ReturnByDeath(LoopCarry carry, Pawn holder, Texture2D still)
        {
            this.carry = carry;
            this.holder = holder;
            this.still = still;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            doCloseX = false;
            doWindowBackground = false;
            drawShadow = false;
            preventCameraMotion = true;
            preventSave = true;
            layer = WindowLayer.Super;
            hands = new RBDHands((holder?.thingIDNumber ?? 7) * 31 + (carry?.loops ?? 0));
        }

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;
        private float T => opened < 0f ? 0f : Time.realtimeSinceStartup - opened;

        public override void PostOpen()
        {
            base.PostOpen();
            opened = Time.realtimeSinceStartup;
        }

        public override void PostClose()
        {
            base.PostClose();
            if (still != null) { Object.Destroy(still); still = null; }
            theme?.End();
            theme = null;
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (!RZMod.Settings.rbdSounds) return;
            if (carry == null)
            {
                // No return: the long, low theme plays out under the screen.
                if (theme == null || theme.Ended) theme = RZ_RBDDefOf.RZ_RBD_DeathTheme?.TrySpawnSustainer(SoundInfo.OnCamera(MaintenanceType.PerFrame));
                theme?.Maintain();
            }
            else if (!whispered && T > WhisperAt - 0.4f)
            {
                whispered = true;
                RBDAudio.Play("ReZero/RBD/Aishiteru", RZ_RBDDefOf.RZ_RBD_Aishiteru, 0.6f);
            }
        }

        /// <summary>The world behind the arms: the grey still sinking into the dark, or (no still) a dim violet dusk.</summary>
        public static void DrawBackdrop(Rect r, Texture2D still, float t, float darken)
        {
            if (still != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(r, still);
                Widgets.DrawBoxSolid(r, new Color(0f, 0f, 0f, darken));
            }
            else
            {
                float flash = 1f - Mathf.Clamp01((t - 0.15f) / 1.1f);
                Widgets.DrawBoxSolid(r, Color.Lerp(new Color(0.085f, 0.07f, 0.12f), new Color(0.80f, 0.79f, 0.83f), flash));
                // a faint light where the body lies, so the black smoke and arms have something to stand against
                float s = Mathf.Max(r.width, r.height) * 1.1f;
                GUI.color = new Color(0.42f, 0.38f, 0.52f, 0.45f);
                GUI.DrawTexture(new Rect(r.center.x - s / 2f, r.center.y - s / 2f, s, s), RBDVisuals.Glow);
            }
            GUI.color = new Color(0.6f, 0.55f, 0.75f, Mathf.Clamp01(t / 2f) * 0.3f);
            GUI.DrawTextureWithTexCoords(r, RBDVisuals.Fog, new Rect(t * 0.012f, t * 0.006f, r.width / 700f, r.height / 700f));
            GUI.color = Color.white;
        }

        public override void DoWindowContents(Rect inRect)
        {
            float t = T;
            float beat = RBDVisuals.Beat(t) * Mathf.Clamp01(t - 0.8f);
            Vector2 c = inRect.center;
            if (Event.current.type == EventType.Repaint) hands.Step(inRect, t, beat, true);

            DrawBackdrop(inRect, still, t, RBDVisuals.EaseOut(t / 6f) * 0.55f);
            hands.Draw(t, beat);
            GUI.color = new Color(1f, 1f, 1f, 0.75f + beat * 0.2f);
            GUI.DrawTexture(inRect, RBDVisuals.Vignette);
            Widgets.DrawBoxSolid(inRect, new Color(0f, 0f, 0f, beat * 0.22f));
            GUI.color = Color.white;

            // The whisper, typed out a letter at a time, with a violet halo.
            Color v = RBDVisuals.Violet, pale = RBDVisuals.Pale;
            string line = carry != null ? "RZ_Whisper".Translate().ToString() : "RZ_NoReturn".Translate(holder.LabelShort).ToString();
            int shown = Mathf.Clamp(Mathf.FloorToInt((t - WhisperAt) * 12f), 0, line.Length);
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Rect textR = new Rect(c.x - 400f, c.y - 22f, 800f, 44f);
            string part = line.Substring(0, shown);
            GUI.color = new Color(v.r, v.g, v.b, 0.4f);
            for (int dx = -2; dx <= 2; dx += 2) for (int dy = -2; dy <= 2; dy += 2)
                Widgets.Label(new Rect(textR.x + dx, textR.y + dy, textR.width, textR.height), part);
            GUI.color = pale;
            Widgets.Label(textR, part);
            Text.Font = GameFont.Small;

            // Choices, once the line is done: bare words, no boxes.
            float doneAt = WhisperAt + line.Length / 12f + 0.5f;
            if (shown >= line.Length && t > doneAt)
            {
                float fade = Mathf.Clamp01((t - doneAt) * 1.5f);
                if (carry != null)
                {
                    if (Choice(new Rect(c.x - 120f, c.y + 34f, 240f, 32f), "RZ_Return".Translate(), GameFont.Medium, fade)) Return();
                    if (Choice(new Rect(c.x - 120f, c.y + 78f, 240f, 22f), "RZ_LetItEnd".Translate(), GameFont.Tiny, fade * 0.45f)) LetItEnd();
                }
                else if (Choice(new Rect(c.x - 120f, c.y + 34f, 240f, 32f), "RZ_Accept".Translate(), GameFont.Medium, fade)) LetItEnd();
            }
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        private static bool Choice(Rect r, string label, GameFont font, float alpha)
        {
            Color v = RBDVisuals.Violet, pale = RBDVisuals.Pale;
            bool over = Mouse.IsOver(r);
            Text.Font = font;
            GUI.color = new Color(0f, 0f, 0f, alpha * 0.8f);
            Widgets.Label(new Rect(r.x + 1f, r.y + 2f, r.width, r.height), label);
            if (over)
            {
                GUI.color = new Color(v.r, v.g, v.b, alpha * 0.6f);
                Widgets.Label(new Rect(r.x - 1f, r.y, r.width, r.height), label);
                Widgets.Label(new Rect(r.x + 1f, r.y, r.width, r.height), label);
            }
            GUI.color = new Color(pale.r, pale.g, pale.b, alpha * (over ? 1f : 0.75f));
            Widgets.Label(r, label);
            Text.Font = GameFont.Small;
            return alpha > 0.2f && Widgets.ButtonInvisible(r);
        }

        private void Return()
        {
            LoopMemory.pending = carry;
            if (RZMod.Settings.rbdCinematic)
            {
                // The arms and the whisper carry on over a black loading screen; the still is handed over with them.
                RBDLoadScreen.Begin(hands, opened, still);
                still = null;
            }
            Close();
            GameDataSaveLoader.LoadGame(carry.checkpointName);
        }

        private void LetItEnd()
        {
            RBDAudio.Stop();
            Close();
            if (holder != null && PawnUtility.ShouldSendNotificationAbout(holder))
                Messages.Message("RZ_LoopBroken".Translate(holder.Named("PAWN")), MessageTypeDefOf.NegativeEvent);
        }
    }

    // ───────────────────────── Loading back in ─────────────────────────

    /// <summary>
    /// Replaces the loading screen while a return loads: no text, no mod list, just the dark and the arms,
    /// still moving from the death screen, while the whisper finishes. It keeps covering everything until the
    /// game has fully settled (several loading steps can follow one another), then hands over to the pale flash.
    /// </summary>
    public static class RBDLoadScreen
    {
        private static RBDHands hands;
        private static Texture2D still;
        private static float openedAt, began, idleSince = -1f;
        private static bool active, sawEvent;

        public static bool Active => active;

        public static void Begin(RBDHands h, float handsOpenedAt, Texture2D s)
        {
            hands = h;
            still = s;
            openedAt = handsOpenedAt;
            began = Time.realtimeSinceStartup;
            idleSince = -1f;
            sawEvent = false;
            active = true;
        }

        /// <summary>True once loading has been quiet for a moment, i.e. nothing else is about to pop up.</summary>
        public static bool Settled()
        {
            float now = Time.realtimeSinceStartup;
            if (LongEventHandler.AnyEventNowOrWaiting) { sawEvent = true; idleSince = -1f; return false; }
            if (idleSince < 0f) idleSince = now;
            return now - idleSince > 0.25f;
        }

        /// <summary>Called in place of the vanilla loading GUI. Returns true when it drew the screen itself.</summary>
        public static bool OnGUI()
        {
            if (!active) return false;
            float now = Time.realtimeSinceStartup;
            // Safety nets: the load failed back to the menu, never started, or something hangs.
            bool failed = sawEvent && !LongEventHandler.AnyEventNowOrWaiting && Current.ProgramState == ProgramState.Entry;
            if (failed || (!sawEvent && now - began > 5f) || now - began > 240f || (Current.ProgramState == ProgramState.Playing && Settled() && now - idleSince > 4f))
            {
                End();
                if (Current.ProgramState == ProgramState.Playing) Window_ReturnFlash.Play();
                return false;
            }
            if (LongEventHandler.AnyEventNowOrWaiting) sawEvent = true;
            try
            {
                UI.ApplyUIScale();
                Draw(new Rect(0f, 0f, UI.screenWidth, UI.screenHeight), 1f);
            }
            catch (System.Exception e)
            {
                Log.Warning("[Re:Zero] Return loading screen failed, showing the normal one: " + e.Message);
                End();
                return false;
            }
            return true;
        }

        public static void Draw(Rect r, float alpha)
        {
            float now = Time.realtimeSinceStartup;
            float t = now - openedAt;
            float beat = RBDVisuals.Beat(t);
            if (Event.current.type == EventType.Repaint) hands?.Step(r, t, beat, false);
            Widgets.DrawBoxSolid(new Rect(r.x - 10f, r.y - 10f, r.width + 20f, r.height + 20f), new Color(0.012f, 0.009f, 0.02f, alpha));
            // The grey world goes out like a light.
            float fade = 1f - Mathf.Clamp01((now - began) / 0.9f);
            if (still != null && fade > 0f)
            {
                GUI.color = new Color(0.45f, 0.45f, 0.45f, fade * alpha);
                GUI.DrawTexture(r, still);
            }
            hands?.Draw(t, beat, alpha);
            GUI.color = new Color(1f, 1f, 1f, 0.85f * alpha);
            GUI.DrawTexture(r, RBDVisuals.Vignette);
            GUI.color = Color.white;
        }

        public static void End()
        {
            if (!active) return;
            active = false;
            hands = null;
            if (still != null) { Object.Destroy(still); still = null; }
        }
    }

    [HarmonyPatch(typeof(LongEventHandler), nameof(LongEventHandler.LongEventsOnGUI))]
    public static class Patch_LongEventsOnGUI
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix() => !RBDLoadScreen.OnGUI();
    }

    // ───────────────────────── Waking up ─────────────────────────

    /// <summary>
    /// After a return. While the game is still settling it keeps the dark and the arms on screen (so the vanilla
    /// loading screen never shows through); then a pale flash clears like a held breath, and the world starts again.
    /// </summary>
    public class Window_ReturnFlash : Window
    {
        private float flashAt = -1f;

        public static void Play()
        {
            if (!RZMod.Settings.rbdCinematic && !RBDLoadScreen.Active) { Wake(); return; }
            Find.WindowStack.Add(new Window_ReturnFlash());
        }

        private static void Wake()
        {
            RBDAudio.Stop();
            if (RZMod.Settings.rbdSounds) RZ_RBDDefOf.RZ_RBD_Respawn?.PlayOneShotOnCamera();
        }

        public Window_ReturnFlash()
        {
            layer = WindowLayer.Super;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnCancel = false;
            closeOnClickedOutside = false;
            doCloseX = false;
            preventSave = true;
        }

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            float now = Time.realtimeSinceStartup;
            if (flashAt < 0f)
            {
                if (RBDLoadScreen.Active && !RBDLoadScreen.Settled()) return;
                RBDLoadScreen.End();
                flashAt = now;
                Wake();
            }
            else if (now - flashAt > 1.6f) Close(false);
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (flashAt < 0f)
            {
                if (RBDLoadScreen.Active) RBDLoadScreen.Draw(inRect, 1f);
                else Widgets.DrawBoxSolid(inRect, new Color(0.012f, 0.009f, 0.02f));
                return;
            }
            float t = Time.realtimeSinceStartup - flashAt;
            float a = 1f - Mathf.Clamp01(t / 1.5f);
            Widgets.DrawBoxSolid(inRect, new Color(0.93f, 0.92f, 0.97f, a * a));
        }
    }
}
