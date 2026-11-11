using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ReZeroAuthorities
{
    // Sound for the whole mod, in three beats, the way a move reads on screen:
    //  - the charge, while a caster winds up (an element's swell);
    //  - the release, the moment it goes off;
    //  - the hit, on the very frame its burst, beam or pillar appears (played from the effect itself, so the two never
    //    drift apart, and anything that makes an effect makes its sound too).
    // The clips are the mod's own (Sounds/ReZero/Fx, three takes each). An ability that already names a sound keeps it.

    public static class RZSfx
    {
        private static readonly Dictionary<string, SoundDef> defs = new Dictionary<string, SoundDef>();
        private static readonly Dictionary<string, int> last = new Dictionary<string, int>();
        private static int windowStart, inWindow;

        public static bool On => RZMod.Settings.sfx;

        public static SoundDef Def(string name)
        {
            if (name == null) return null;
            if (!defs.TryGetValue(name, out SoundDef d)) defs[name] = d = DefDatabase<SoundDef>.GetNamedSilentFail("RZ_Snd_" + name);
            return d;
        }

        /// <summary>Play one of the mod's sounds at a place, now or a little later (seconds of game time).</summary>
        public static void Play(string name, Map map, Vector3 at, float delay = 0f, float volume = 1f)
        {
            if (!On || map == null || name == null) return;
            IntVec3 cell = at.ToIntVec3();
            if (!cell.InBounds(map)) return;
            int ticks = Mathf.RoundToInt(delay * 60f);
            if (ticks <= 0) Now(name, map, cell, volume);
            else WitchFactorComponent.Instance?.After(ticks, () => { if (Find.Maps.Contains(map)) Now(name, map, cell, volume); });
        }

        private static void Now(string name, Map map, IntVec3 cell, float volume)
        {
            SoundDef d = Def(name);
            if (d == null) return;
            int now = Find.TickManager.TicksGame;
            // The same sound twice within a few ticks is one sound; and no more than eight in any half second.
            if (last.TryGetValue(name, out int t) && now - t < 4 && now >= t) return;
            if (now - windowStart > 30 || now < windowStart) { windowStart = now; inWindow = 0; }
            if (++inWindow > 8) return;
            last[name] = now;
            var info = SoundInfo.InMap(new TargetInfo(cell, map));
            info.volumeFactor = volume;
            d.PlayOneShot(info);
        }

        // ───── what an element sounds like ─────

        public static string Element(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            h *= 360f;
            if (s < 0.22f) return v > 0.7f ? "Light" : v < 0.3f ? "Dark" : "Earth";
            if (v < 0.25f) return "Dark";
            if (h < 18f || h >= 335f) return "Fire";
            if (h < 48f) return v < 0.6f ? "Earth" : "Fire";
            if (h < 68f) return v < 0.55f ? "Earth" : "Light";
            if (h < 165f) return "Wind";
            if (h < 200f) return s < 0.55f && v > 0.75f ? "Ice" : "Water";
            if (h < 245f) return s < 0.4f && v > 0.8f ? "Ice" : "Water";
            if (h < 320f) return "Dark";
            return "Fire";
        }

        public static string Element(ManaElement e)
        {
            switch (e)
            {
                case ManaElement.Fire: return "Fire";
                case ManaElement.Water: return "Water";
                case ManaElement.Wind: return "Wind";
                case ManaElement.Earth: return "Earth";
                case ManaElement.Yin: return "Dark";
                default: return "Light";
            }
        }
    }

    /// <summary>The charge and release an ability makes, worked out once from what it is.</summary>
    public static class AbilitySfx
    {
        public struct Profile { public string charge, cast; }

        private static readonly Dictionary<AbilityDef, Profile> cache = new Dictionary<AbilityDef, Profile>();

        // First match wins. Specific things before broad ones (Huma is ice before it's water).
        private static readonly (string[] keys, string charge, string cast)[] Table =
        {
            // These already play a sound of their own from code.
            (new[] { "LionsHeart", "Snipe", "StarBeam", "EatName", "EatMemor" }, null, "None"),
            (new[] { "SpiritHuman" }, "Light", "Spirit"),
            (new[] { "OlHuma" }, "Water", "CastWater"),
            (new[] { "Composition" }, "Light", "Magic"),
            (new[] { "Huma", "Ice", "Frost", "Freez", "Cocytus", "AbsoluteZero", "Icicle", "Snow", "Glacier" }, "Ice", "CastIce"),
            (new[] { "Lightning", "Thunder", "Railgun", "Electr", "Spark", "CloudFunnel" }, "Lightning", "CastLightning"),
            (new[] { "Time", "Clock", "LittleKing", "LionsHeart", "SecondShift", "Rewind", "Rewrite", "Stasis" }, "Dark", "TimeStop"),
            (new[] { "Unseen", "Hand", "Seize", "PressWound", "PressDown", "Fetch", "Cocoon" }, "Dark", "Hands"),
            (new[] { "EatName", "EatMemor", "EatSpirit", "Devour", "Feast", "Bite", "Famine", "Maw", "Gnaw", "SharedTable" }, "Dark", "Bite"),
            (new[] { "Heart", "Captiv", "Beloved", "Bride", "Love", "Charm", "Resonance" }, "Light", "Heartbeat"),
            (new[] { "Roar", "Howl", "Warcry" }, null, "Roar"),
            (new[] { "Breath" }, "Fire", "Breath"),
            (new[] { "Dragon", "TailSweep", "EarthFists" }, null, "Roar"),
            (new[] { "Spirit", "Puck", "Quasi", "Princess", "Contract", "Song", "Balladeer", "Musa" }, "Light", "Spirit"),
            (new[] { "Heal", "Mend", "Cure", "Regenerat", "Restore", "Anesthes", "Soothe", "Gentle", "Bless", "Recover", "Purif" }, "Light", "Heal"),
            (new[] { "Shield", "Barrier", "Ward", "Guard", "Veil", "Field", "Wall" }, "Light", "Shield"),
            (new[] { "Curse", "Hex", "Jinx", "Doll", "Condemn" }, "Dark", "Curse"),
            (new[] { "Miasma", "WitchFactor", "Contamina", "Shadow", "Void", "Abyss", "Black", "Karum", "Gravity", "Compress", "Crush" }, "Dark", "CastDark"),
            (new[] { "Beast", "Limb", "Transfig", "Transform", "Form", "Mimic", "Flesh", "Morph", "Regrow" }, null, "Flesh"),
            (new[] { "Sextet", "Judg", "Commandment", "Holy", "Divine", "Saint", "Halo", "Solar", "Radiant", "Stargaz", "FallingStar" }, "Light", "CastLight"),
            (new[] { "Slash", "Sword", "Blade", "Cut", "Chop", "Iai", "Edge", "Slice", "Sever", "Thread", "Kunai", "Needle" }, null, "Slash"),
            (new[] { "Fist", "Palm", "Punch", "Kick", "Strike", "Slam", "Smash", "Blow", "Bash", "Throw", "Fists" }, null, "Strike"),
            (new[] { "Leap", "Jump", "Warp", "Dash", "Step", "Teleport", "Blink", "Skip", "Rush", "Flight", "Fly" }, null, "Dash"),
            (new[] { "EvilEye", "YellowEye", "Hypno", "Sleep", "ImplantThought", "ScourMemor", "Coerce", "Usurp", "MindChange", "Deceive", "Misperceive",
                     "NeverCame", "Narrate", "Infantiliz", "Interrogat", "DemonManip", "Shackles", "StealColors", "TearMask", "WearMask", "Possess",
                     "Corpse", "Corebug", "Parasite", "Vessel", "NameCore", "Soul" }, "Dark", "Curse"),
            (new[] { "Circle", "Distortion", "Rupture", "Eclipse", "Erasing", "Domain" }, "Dark", "CastDark"),
            (new[] { "Shuriken", "Javelin", "Hatchet", "Hurl", "Barrage", "Thorns", "Pebble", "Antenna", "Leech", "Wing", "Flock", "Clon", "Afterimage", "Sprint", "Detour" }, null, "Dash"),
            (new[] { "Grapple", "Flurry", "FaJin", "PressurePoint", "Shockwave", "Heavens" }, null, "Strike"),
            (new[] { "Pitfall", "Burial", "Coffin" }, "Earth", "CastEarth"),
            (new[] { "Insect", "Serpent", "Horn", "BloodOni", "Rui" }, null, "Flesh"),
            (new[] { "Detonat", "SelfDestruct", "Meteor", "StarFall", "Shario" }, "Light", "CastLight"),
            (new[] { "BodyHeat" }, "Fire", "CastFire"),
            (new[] { "Goa", "Flame", "Fire", "Burn", "Ember", "Blaze", "Inferno", "Muspel", "Ignit", "Scorch" }, "Fire", "CastFire"),
            (new[] { "Hyuma", "Water", "Tide", "Wave", "Rain", "Shiha", "Sea", "Flood", "Bubble" }, "Water", "CastWater"),
            (new[] { "Fula", "Wind", "Gale", "Storm", "Cyclone", "Tornado", "Gust" }, "Wind", "CastWind"),
            (new[] { "Dona", "Earth", "Stone", "Rock", "Quake", "Ground", "Golem", "Sand", "Pillar" }, "Earth", "CastEarth"),
            (new[] { "Shamak", "Murak", "Minya", "Yin", "Dark", "Night" }, "Dark", "CastDark"),
            (new[] { "Light", "Yang", "Shine", "Flash" }, "Light", "CastLight"),
        };

        public static Profile Of(AbilityDef def)
        {
            if (def == null) return default;
            if (cache.TryGetValue(def, out Profile p)) return p;
            p = Work(def);
            cache[def] = p;
            return p;
        }

        private static Profile Work(AbilityDef def)
        {
            if (def.defName == null || !def.defName.StartsWith("RZ_")) return default;
            // It already has a sound of its own: leave it be.
            if (def.verbProperties?.soundCast != null) return default;
            string n = def.defName;
            foreach (var row in Table)
                if (row.keys.Any(k => n.IndexOf(k, StringComparison.Ordinal) >= 0))
                    return row.cast == "None" ? default : new Profile { charge = row.charge, cast = row.cast };
            SpellInfo si = def.GetModExtension<SpellInfo>();
            if (si != null && !si.anyElement)
            {
                string e = RZSfx.Element(si.element);
                return new Profile { charge = e, cast = "Cast" + e };
            }
            return new Profile { charge = "Light", cast = "Magic" };
        }
    }

    /// <summary>A caster winding up an ability: its charge sound, and the gathering light around them.</summary>
    [HarmonyPatch(typeof(Stance_Warmup), MethodType.Constructor, new[] { typeof(int), typeof(LocalTargetInfo), typeof(Verb) })]
    public static class Patch_WarmupCharge
    {
        public static void Postfix(Stance_Warmup __instance, int ticks, Verb verb)
        {
            if (!(verb is Verb_CastAbility va) || va.ability == null || ticks < 18) return;
            Pawn p = verb.CasterPawn;
            if (p?.Map == null || !p.Spawned) return;
            AbilitySfx.Profile prof = AbilitySfx.Of(va.ability.def);
            if (prof.cast == null) return;
            if (prof.charge != null) RZSfx.Play("Charge" + prof.charge, p.Map, p.DrawPos);
            if (FxManager.On && prof.charge != null)
                FxManager.Add(p.Map, new FxCharge { pawn = p, stance = __instance, col = FxCharge.Tint(prof.charge), life = ticks / 60f + 0.2f });
        }
    }

    /// <summary>The release, as it goes off.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityReleaseSound
    {
        public static void Postfix(Ability __instance, bool __result)
        {
            if (!__result || __instance?.pawn?.Map == null) return;
            AbilitySfx.Profile prof = AbilitySfx.Of(__instance.def);
            if (prof.cast != null) RZSfx.Play(prof.cast, __instance.pawn.Map, __instance.pawn.DrawPos, 0f, 0.85f);
        }
    }

    /// <summary>Effects that land make their sound on the frame they appear.</summary>
    public static class FxAudio
    {
        private static readonly Dictionary<string, string> Fixed = new Dictionary<string, string>
        {
            { "FxWaves", "Shockwave" }, { "FxSlash", "Slash" }, { "FxCrescentSlash", "SlashHeavy" }, { "FxWindBlade", "Slash" },
            { "FxQuakeCracks", "HitEarth" }, { "FxRockSpikes", "HitEarth" }, { "FxSlam", "HitEarth" }, { "FxPress", "HitDark" },
            { "FxIcePillar", "HitIce" }, { "FxIceStab", "HitIce" }, { "FxAbsoluteZero", "Shatter" }, { "FxFrostSpread", "CastIce" }, { "FxCrystalCrown", "CastIce" },
            { "FxFirePillar", "HitFire" }, { "FxFlames", "CastFire" },
            { "FxLightPillar", "HitLight" }, { "FxHalo", "CastLight" }, { "FxRays", "CastLight" },
            { "FxShadowPool", "HitDark" }, { "FxVoidFog", "CastDark" }, { "FxInkBurst", "HitDark" }, { "FxGravity", "HitDark" },
            { "FxMaw", "Bite" }, { "FxTimeRipple", "TimeStop" }, { "FxWindSwirl", "CastWind" }, { "FxWaterSwirl", "CastWater" },
            { "FxFallingStar", "BoomBig" }, { "FxArm", "Hands" }, { "FxFleshRipple", "Flesh" }, { "FxBrideBeat", "Heartbeat" },
            { "FxMendStrike", "Heal" }, { "FxImpact", "Strike" }, { "FxRewrite", "Magic" }, { "FxDeadSpot", "Curse" },
            { "FxSmite", "HitLight" }, { "FxShardBurst", "Shatter" }, { "FxThunder", "Thunder" },
        };

        private static readonly Dictionary<Type, Func<FxEffect, Vector3?>> where = new Dictionary<Type, Func<FxEffect, Vector3?>>();
        private static readonly string[] PlaceFields = { "at", "to", "pawn", "target", "centre", "center", "cell", "from" };

        public static void OnAdd(Map map, FxEffect e)
        {
            if (!RZSfx.On || map == null || e == null || e.silent) return;
            string name = null;
            float vol = 1f;
            switch (e)
            {
                case FxBurst b:
                    name = "Hit" + RZSfx.Element(b.col);
                    if (b.radius >= 3f) { RZSfx.Play("BoomBig", map, b.at.Pos(map), e.delay, Mathf.Clamp01(b.radius / 5f)); vol = 0.7f; }
                    else vol = Mathf.Clamp(0.55f + b.radius * 0.25f, 0.55f, 1f);
                    break;
                case FxBeam bm:
                    // A plain beam sounds when its burst lands; lightning cracks the moment it's there.
                    if (!(bm.jagged > 0f || bm.chain)) return;
                    name = "Thunder";
                    vol = 0.75f;
                    break;
                default:
                    if (!Fixed.TryGetValue(e.GetType().Name, out name)) return;
                    break;
            }
            Vector3? at = Where(map, e);
            if (at.HasValue) RZSfx.Play(name, map, at.Value, e.delay, vol);
        }

        private static Vector3? Where(Map map, FxEffect e)
        {
            Type t = e.GetType();
            if (!where.TryGetValue(t, out var f))
            {
                f = null;
                foreach (string n in PlaceFields)
                {
                    FieldInfo fi = AccessTools.Field(t, n);
                    if (fi == null) continue;
                    if (fi.FieldType == typeof(FxAnchor)) { f = x => ((FxAnchor)fi.GetValue(x)).Pos(x.map ?? map); break; }
                    if (fi.FieldType == typeof(Vector3)) { f = x => (Vector3)fi.GetValue(x); break; }
                    if (typeof(Thing).IsAssignableFrom(fi.FieldType)) { f = x => (fi.GetValue(x) as Thing)?.DrawPos; break; }
                    if (fi.FieldType == typeof(IntVec3)) { f = x => ((IntVec3)fi.GetValue(x)).ToVector3Shifted(); break; }
                }
                where[t] = f;
            }
            if (f == null) return null;
            Vector3? v = f(e);
            return v.HasValue && v.Value != Vector3.zero ? v : null;
        }
    }
}
