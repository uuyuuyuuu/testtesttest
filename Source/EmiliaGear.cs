using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // What Emilia is and carries: half-elf blood (a vast Gate, a slow-ageing body, and the fear a silver-haired
    // half-elf meets for looking like the Witch of Envy), the robe Roswaal gave her so nobody would recognise her, and
    // Puck, the great spirit in her pendant: awake from nine to five, touchy about his contract, and the Beast of the
    // End if she dies.

    public static class HalfElf
    {
        public static bool Is(Pawn p) => RZ_IceDefOf.RZ_HalfElf != null && p?.genes?.HasActiveGene(RZ_IceDefOf.RZ_HalfElf) == true;

        public static bool SilverHaired(Pawn p)
        {
            if (p?.story == null) return false;
            Color.RGBToHSV(p.story.HairColor, out _, out float s, out float v);
            return s < 0.2f && v > 0.68f;
        }

        public static bool Obscured(Pawn p) => p?.health?.hediffSet?.HasHediff(RZ_IceDefOf.RZ_RecognitionObstructed) == true;
    }

    /// <summary>Most people are wary of half-elves; a silver-haired one looks like the Witch of Envy, and frightens them.</summary>
    public class ThoughtWorker_HalfElfStigma : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!RZMod.Settings.halfElfStigma || !p.RaceProps.Humanlike || !HalfElf.Is(other) || HalfElf.Is(p) || HalfElf.Obscured(other)) return false;
            if (p.story?.traits?.HasTrait(TraitDefOf.Kind) == true) return false;
            return ThoughtState.ActiveAtStage(HalfElf.SilverHaired(other) ? 1 : 0);
        }
    }

    // ───────────────────────── Recognition Obstruction Robe ─────────────────────────

    /// <summary>
    /// Hood up, nobody can make out who (or that anyone) is there, unless the wearer lets them or they're strong enough
    /// to see through it. Attacking from under it gives the wearer away for a while.
    /// </summary>
    public class CompRecognitionRobe : ThingComp
    {
        public bool active = true;
        public int revealedUntil;

        private static Texture2D icon;

        public Pawn Wearer => (parent as Apparel)?.Wearer;

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetWornGizmosExtra()) yield return g;
            Pawn w = Wearer;
            if (w == null || w.Faction != Faction.OfPlayerSilentFail) yield break;
            icon ??= ContentFinder<Texture2D>.Get("ReZero/Spells/RecognitionObstruction");
            yield return new Command_Toggle
            {
                defaultLabel = "RZ_RobeToggle".Translate(),
                defaultDesc = "RZ_RobeToggleDesc".Translate(),
                icon = icon,
                isActive = () => active,
                toggleAction = () => { active = !active; EmiliaGear.UpdateRobe(w, this); },
            };
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref active, "active", true);
            Scribe_Values.Look(ref revealedUntil, "revealedUntil");
        }
    }

    // ───────────────────────── Puck ─────────────────────────

    /// <summary>The great spirit's mood: asleep outside his hours, sulking when the contract is broken, awake otherwise.</summary>
    public class Hediff_Puck : HediffWithComps
    {
        public int sulkUntil;
        public int lastDefended;

        public bool Awake => CurStageIndex == 2;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sulkUntil, "sulkUntil");
            Scribe_Values.Look(ref lastDefended, "lastDefended");
        }
    }

    public static class Puck
    {
        public static Thing Crystal(Pawn p)
        {
            ThingOwner inv = p?.inventory?.innerContainer;
            if (inv == null || RZ_IceDefOf.RZ_PuckCrystal == null) return null;
            for (int i = 0; i < inv.Count; i++) if (inv[i].def == RZ_IceDefOf.RZ_PuckCrystal) return inv[i];
            return null;
        }

        public static Hediff_Puck Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Puck>();

        public static bool Awake(Pawn p) => RZMod.Settings.puck && Of(p)?.Awake == true;

        /// <summary>Who holds the crystal, keeps the contract, and has a Gate: their great spirit, and his mood.</summary>
        public static void Update(Pawn p)
        {
            Hediff_Puck h = Of(p);
            bool contracted = RZMod.Settings.puck && Crystal(p) != null && ManaUtility.GateOf(p) != null && !ManaUtility.GateOf(p).broken;
            AbilityDef seed = RZ_BeatriceDefOf.RZ_PuckIceSeed;
            if (seed != null && p.abilities != null)
            {
                bool has = p.abilities.GetAbility(seed, true) != null;
                if (contracted && !has) p.abilities.GainAbility(seed);
                else if (!contracted && has) p.abilities.RemoveAbility(seed);
            }
            PuckArts.Sync(p, contracted);
            if (!contracted) { if (h != null) p.health.RemoveHediff(h); return; }
            if (h == null) h = (Hediff_Puck)p.health.AddHediff(RZ_IceDefOf.RZ_Puck);
            int now = Find.TickManager.TicksGame;
            // The contract: don't go near a large body of water, and don't hide being a half-elf.
            if (now >= h.sulkUntil && p.Spawned)
            {
                string why = null;
                if (NearDeepWater(p)) why = "RZ_PuckSulkWater";
                else if (HalfElf.Is(p) && HalfElf.Obscured(p)) why = "RZ_PuckSulkHiding";
                if (why != null)
                {
                    h.sulkUntil = now + GenDate.TicksPerHour * 4;
                    if (PawnUtility.ShouldSendNotificationAbout(p)) Messages.Message(why.Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false);
                }
            }
            int hour = GenLocalDate.HourOfDay(p);
            h.Severity = now < h.sulkUntil ? 0.5f : hour >= 9 && hour < 17 ? 1f : 0.1f;
        }

        private static bool NearDeepWater(Pawn p)
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(p.Position, 2.9f, true))
            {
                if (!c.InBounds(p.Map)) continue;
                TerrainDef t = c.GetTerrain(p.Map);
                if (t != null && t.IsWater && t.defName.Contains("Deep")) return true;
            }
            return false;
        }

        /// <summary>Awake, he doesn't let anyone hurt her: ice straight back at whoever did it.</summary>
        public static void OnHurt(Pawn victim, DamageInfo dinfo)
        {
            if (!victim.Spawned || !(dinfo.Instigator is Pawn foe) || foe == victim || !foe.Spawned || foe.Map != victim.Map || !foe.HostileTo(victim)) return;
            Hediff_Puck h = Of(victim);
            if (h == null || !h.Awake || Find.TickManager.TicksGame < h.lastDefended + 180 || !foe.Position.InHorDistOf(victim.Position, 30f)) return;
            ThingDef bolt = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_Bolt_ElHuma");
            if (bolt == null) return;
            h.lastDefended = Find.TickManager.TicksGame;
            var pr = (Projectile)GenSpawn.Spawn(bolt, victim.Position, victim.Map);
            pr.Launch(victim, victim.DrawPos + new Vector3(0.38f, 0f, 0.55f), foe, foe, ProjectileHitFlags.IntendedTarget, false, null, null);
        }

        /// <summary>
        /// If his contractor dies, Puck becomes the Beast of the End: the crystal bursts, and everything around her
        /// that isn't hers freezes, under a winter that won't lift for days.
        /// </summary>
        public static void OnDeath(Pawn dead)
        {
            if (!RZMod.Settings.puck || !RZMod.Settings.puckBeast) return;
            Hediff_Puck h = Of(dead);
            Thing crystal = Crystal(dead);
            if (h == null || crystal == null) return;
            Map map = dead.MapHeld;
            IntVec3 at = dead.PositionHeld;
            crystal.Destroy();
            if (map == null) return;
            IceFields.Of(map)?.Add(IceFieldKind.Beast, null, at, 28f, GenDate.TicksPerDay, 1.2f).faction = dead.Faction;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, 28f, true).OfType<Pawn>().ToList())
            {
                if (p.Dead || p.Faction == dead.Faction || IceSoldiers.IsSoldier(p)) continue;
                IceMagic.Freeze(p, 1.2f, null);
                IceMagic.Hypothermia(p, 0.3f);
            }
            IceMagic.Snow(map, at, 28f, 1f, 0.8f);
            // And Puck takes his true form. His vow was to end the world if she died.
            Pawn already = PuckArts.Out(dead);
            if (already != null && !already.Destroyed) already.Destroy();
            PuckArts.MakeBeast(map, at, null, RZMod.Settings.puckBeastHostile ? null : dead.Faction, GenDate.TicksPerHour * Mathf.Max(1, RZMod.Settings.puckBeastHours));
            if (GameConditionDefOf.ColdSnap != null)
                map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, GenDate.TicksPerDay * 4));
            FxManager.Shake(6f);
            if (FxManager.On) FxManager.Add(map, new FxAbsoluteZero { at = at.ToVector3Shifted(), radius = 22f, life = 8f });
            Find.LetterStack.ReceiveLetter("RZ_BeastOfTheEndLabel".Translate(), "RZ_BeastOfTheEnd".Translate(dead.Named("PAWN")), LetterDefOf.ThreatBig, new TargetInfo(at, map));
        }
    }

    /// <summary>Runs the robe and Puck for everyone on the map: a light pass twice a second.</summary>
    public class EmiliaGear : MapComponent
    {
        public EmiliaGear(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 30 != 17) return;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (!p.RaceProps.Humanlike) continue;
                if (p.apparel != null)
                {
                    CompRecognitionRobe robe = null;
                    List<Apparel> worn = p.apparel.WornApparel;
                    for (int k = 0; k < worn.Count && robe == null; k++) robe = worn[k].TryGetComp<CompRecognitionRobe>();
                    if (robe != null || HalfElf.Obscured(p)) UpdateRobe(p, robe);
                }
                if (now % 250 == 17) { Puck.Update(p); Spirits.UpdateSphere(p); ReinhardArts.Track(p); ReinhardArts.Senses(p); Cecilus.Update(p); MiscMagic.Track(p); Dragonkin.Track(p); Demihumans.Track(p); Arsenal.Track(p); SideStories.Track(p); Personalities2.Track(p); }
                if (now % 600 == 17)
                {
                    IceBrand.Sync(p);
                    EarthBrand.Sync(p);
                    Crusch.Sync(p);
                    Roswaal.Sync(p);
                    Oni.Sync(p);
                    Insects.Sync(p);
                    Spirits.Sync(p);
                    Shinobi.Sync(p);
                    Shinobi.MaybePromote(p);
                    Noh.Sync(p);
                    SpiritEaters.Sync(p);
                    ReinhardArts.Sync(p);
                    Halibel.Sync(p);
                    Cecilus.Sync(p);
                    MiscMagic.Sync(p);
                    Undead.Sync(p);
                    GlutTech.Sync(p);
                    Dragonkin.Sync(p);
                    MiscGear.Sync(p);
                    Demihumans.Sync(p);
                    Stargazers.Sync(p);
                    Personalities.Sync(p);
                    Subaru.Sync(p);
                    Insignia.Sync(p);
                    Arc8Sync.Sync(p);
                    SideStories.Sync(p);
                    Lugunica.Sync(p);
                    Bloodlines.Sync(p);
                    Arc9Sync.Sync(p);
                    GospelSync.Sync(p);
                    SpiritPrincesses.Sync(p);
                    Legacy.Sync(p);
                    Personalities2.Sync(p);
                    Arsenal.Sync(p);
                    Spirits.LesserSpirits(p);
                    IceBrand.MaybeInvent(p);
                    EarthBrand.MaybeInvent(p);
                }
            }
        }

        public static void UpdateRobe(Pawn p, CompRecognitionRobe robe)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_IceDefOf.RZ_RecognitionObstructed);
            int now = Find.TickManager.TicksGame;
            bool want = robe != null && robe.active && RZMod.Settings.recognitionRobe && !p.Downed;
            if (want)
            {
                // Attacking gives you away.
                if (p.stances?.curStance is Stance_Busy busy && busy.verb != null && busy.verb.CasterIsPawn && (busy.focusTarg.Pawn?.HostileTo(p) ?? busy.verb.IsMeleeAttack))
                    robe.revealedUntil = now + 300;
                // Someone strong enough sees straight through it.
                if (h != null && SeenThrough(p, out Pawn seer))
                {
                    robe.revealedUntil = now + 600;
                    MoteMaker.ThrowText(seer.DrawPos, seer.Map, "RZ_RobeSeenThrough".Translate(), new Color(0.85f, 0.85f, 0.95f), 2f);
                }
                want = now >= robe.revealedUntil;
            }
            if (want && h == null) p.health.AddHediff(RZ_IceDefOf.RZ_RecognitionObstructed);
            else if (!want && h != null) p.health.RemoveHediff(h);
        }

        private static bool SeenThrough(Pawn p, out Pawn seer)
        {
            seer = null;
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 5.9f, true).OfType<Pawn>())
            {
                if (o == p || o.Dead || o.Downed || !o.RaceProps.Humanlike || !o.HostileTo(p)) continue;
                Hediff_Gate g = ManaUtility.GateOf(o);
                if (WitchFactorUtility.FactorsOf(o).Any() || Crusch.WindReader(o) || Crusch.EyeOpen(o) || (g != null && g.aptitude >= 4) || o.GetStatValue(StatDefOf.PsychicSensitivity) >= 1.6f) { seer = o; return true; }
            }
            return false;
        }
    }
}
