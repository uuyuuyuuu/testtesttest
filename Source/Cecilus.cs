using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Cecilus Segmunt, the Blue Lightning: the fastest man alive, born with the Flow Method. Cloud Cutting, his father's
    // life's work, splits whatever is in the air in front of him (arrows, bolts, fire) and makes weaker hearts feel
    // their own flesh cleaved. He kicks off the sky itself (and pays for it in a leg). The longer he fights, the further
    // his concentration goes, until an instant stops. He senses everything around him, sees shots coming, and when he's
    // fired up the mana in him burns off any ice. The Fiend Sword and the Dream Sword never take their price from him.

    [DefOf]
    public static class RZ_CecilusDefOf
    {
        public static TraitDef RZ_BlueLightning;
        public static HediffDef RZ_Concentration;
        static RZ_CecilusDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_CecilusDefOf));
    }

    public static class Cecilus
    {
        public static bool Is(Pawn p) => RZMod.Settings.cecilus && p?.story?.traits?.HasTrait(RZ_CecilusDefOf.RZ_BlueLightning) == true;

        public static float Focus(Pawn p) => RZ_CecilusDefOf.RZ_Concentration == null ? 0f : p?.health?.hediffSet?.GetFirstHediffOfDef(RZ_CecilusDefOf.RZ_Concentration)?.Severity ?? 0f;
        public static bool Serious(Pawn p) => Focus(p) >= 0.4f;

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool on = Is(p);
            foreach (string n in new[] { "RZ_CloudCutting", "RZ_SkyKick" })
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a == null) continue;
                bool has = p.abilities.GetAbility(a, true) != null;
                if (on && !has) p.abilities.GainAbility(a);
                else if (!on && has) p.abilities.RemoveAbility(a);
            }
        }

        /// <summary>Every few seconds: concentration climbs while there's a fight and falls away after; his mana, fired up, burns off ice.</summary>
        public static void Update(Pawn p)
        {
            if (!Is(p) || !p.Spawned) return;
            bool fight = !p.Downed && Meteors.HostilesNear(p, 15f);
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_CecilusDefOf.RZ_Concentration);
            if (fight)
            {
                if (h == null) { h = p.health.AddHediff(RZ_CecilusDefOf.RZ_Concentration); h.Severity = 0.05f; }
                else h.Severity = Mathf.Min(1f, h.Severity + 0.06f);
                // The one Stargazer the stars can't bind: he hears them too, and takes it all as cheering.
                if (Rand.Chance(0.2f))
                {
                    MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.8f), p.Map, Stargazers.Voices(), new Color(0.6f, 0.75f, 1f), 2f);
                    h.Severity = Mathf.Min(1f, h.Severity + 0.03f);
                    if (RZ_StarDefOf.RZ_AudienceCheers != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_StarDefOf.RZ_AudienceCheers);
                }
                Crusch.Unveil(p, 13.9f);
                foreach (HediffDef d in new[] { RZ_IceDefOf.RZ_FrozenSolid, RZ_IceDefOf.RZ_Freezing, RZ_MagicDefOf.RZ_Chilled, HediffDefOf.Hypothermia })
                {
                    Hediff ice = d != null ? p.health.hediffSet.GetFirstHediffOfDef(d) : null;
                    if (ice == null) continue;
                    p.health.RemoveHediff(ice);
                    MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_IceBurnedOff".Translate(), new Color(0.6f, 0.75f, 1f), 1.8f);
                }
            }
            else if (h != null)
            {
                h.Severity -= 0.15f;
                if (h.Severity <= 0.01f) p.health.RemoveHediff(h);
            }
        }

        /// <summary>He feels a shot coming before it's fired, even from someone he can't see.</summary>
        public static bool Intuition(Pawn victim, DamageInfo dinfo)
        {
            if (!Is(victim) || victim.Downed || dinfo.Def == null || !dinfo.Def.isRanged || dinfo.Def.isExplosive || MagicArts.PiercingAuthority) return false;
            if (!Rand.Chance(0.35f + 0.4f * Focus(victim))) return false;
            if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_SawItComing".Translate(), new Color(0.6f, 0.75f, 1f), 1.6f);
            return true;
        }

        /// <summary>The Fiend Sword and the Dream Sword take nothing from someone like him.</summary>
        public static bool PaysNoPrice(Pawn p) => Is(p);
    }

    public enum CecilusArt { CloudCutting, SkyKick }

    public class CompProperties_CecilusArt : CompProperties_AbilityEffect
    {
        public CecilusArt art;
        public CompProperties_CecilusArt() => compClass = typeof(CompAbilityEffect_CecilusArt);
    }

    public class CompAbilityEffect_CecilusArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_CecilusArt Props => (CompProperties_CecilusArt)props;
        public bool AISkip => Props.art == CecilusArt.SkyKick;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (Props.art == CecilusArt.SkyKick && (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            if (Props.art == CecilusArt.CloudCutting) Cut(c, map, target);
            else Kick(c, map, target);
        }

        /// <summary>
        /// A slash so fast it makes no sound: a cut that runs up into the sky. Anything in the air along it (arrows,
        /// bullets, spells, fire) is split in two; anyone in its path is cut; anyone near it without real courage feels
        /// their own flesh cleaved and freezes.
        /// </summary>
        private static void Cut(Pawn c, Map map, LocalTargetInfo target)
        {
            const float len = 24f;
            Vector3 a = c.DrawPos, dir = FxMath.Flat(target.CenterVector3 - a).normalized, b = a + dir * len;
            float Dist(Vector3 x)
            {
                Vector3 v = FxMath.Flat(x - a);
                float s = Mathf.Clamp(Vector3.Dot(v, dir), 0f, len);
                return (FxMath.Flat(x - (a + dir * s))).magnitude;
            }
            bool Ahead(Vector3 x) => Vector3.Dot(FxMath.Flat(x - a), dir) > 0.3f;
            int cut = 0;
            foreach (Thing pr in map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile).ToList())
                if (pr is Projectile proj && proj.Launcher != c && (proj.Launcher == null || proj.Launcher.HostileTo(c)) && Ahead(proj.ExactPosition) && Dist(proj.ExactPosition) < 1.6f) { proj.Destroy(); cut++; }
            foreach (Thing f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList())
                if (Ahead(f.DrawPos) && Dist(f.DrawPos) < 1.2f) f.Destroy();
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == c || p.Dead || !p.HostileTo(c) || !Ahead(p.DrawPos)) continue;
                float d = Dist(p.DrawPos);
                if (d < 0.9f) p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 40f, 1.2f, -1f, c));
                else if (d < 3.5f && !p.Dead && (p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) < 12 && Rand.Chance(0.6f))
                {
                    p.stances?.stunner?.StunFor(120, c, false, false);
                    MoteMaker.ThrowText(p.DrawPos, map, "RZ_FeltCleaved".Translate(), new Color(0.8f, 0.85f, 1f), 1.6f);
                }
            }
            if (cut > 0) MoteMaker.ThrowText(c.DrawPos, map, "RZ_CutFromTheAir".Translate(cut), new Color(0.8f, 0.85f, 1f), 2f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxSlash { at = a, dir = dir, col = Color.white, radius = 1.4f, arc = 130f, life = 0.22f });
                FxManager.Add(map, new FxCrescentSlash { from = a, dir = dir, range = len, span = 2.6f, bulge = 0.8f, thickness = 0.3f, col = new Color(0.6f, 0.78f, 1f), life = 0.4f });
            }
        }

        /// <summary>Kick off the sky: a crack like thunder, and he's there. The leg that kicked pays for it.</summary>
        private void Kick(Pawn c, Map map, LocalTargetInfo target)
        {
            IntVec3 from = c.Position;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(from, map, 1.9f, true).OfType<Pawn>().ToList())
                if (p != c && !p.Dead && p.HostileTo(c)) p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 12f, 0f, -1f, c));
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.6f, 0.75f, 1f), radius = 2.5f, count = 2 });
                FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(0.6f, 0.75f, 1f), radius = 1.2f, sparks = 12 });
            }
            FxManager.Shake(1.5f);
            JumpUtility.DoJump(c, target, null, parent.verb.verbProps, parent, target, null);
            BodyPartRecord leg = c.health.hediffSet.GetNotMissingParts().Where(x => x.def == BodyPartDefOf.Leg).RandomElementWithFallback();
            if (leg == null) return;
            Hediff hurt = HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"), c, leg);
            hurt.Severity = 7f;
            c.health.AddHediff(hurt, leg);
        }
    }
}
