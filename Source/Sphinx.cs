using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using Verse.Sound;

namespace ReZeroAuthorities
{
    // Sphinx: a failed copy of Echidna who lived for centuries and became a Witch in her own right. Most of her spells
    // already exist (the Goa line, Ul Huma, the Jiwald line, Al Shario, flying magic, the blind spot in Od Lagna).
    // What's hers alone: magic circles drawn and hidden ahead of time (a blast on her word, a ring that empowers her
    // side, a snare that goes off when stepped on or broken); the space around her bent, so killing her sets it off;
    // a grip wrapped in wind that shatters whatever it catches; her black staff; and the Sacrament of the Immortal
    // King, perfected. She comes as the Great Disaster: undead herself, more than one of her, with an army of the dead
    // that won't stay down while she stands.

    [DefOf]
    public static class RZ_SphinxDefOf
    {
        public static TraitDef RZ_SphinxArts;
        public static HediffDef RZ_SpatialDistortion;
        public static HediffDef RZ_CircleEmpowered;
        public static ThingDef RZ_MagicCircle;
        public static ThingDef RZ_SphinxStaff;
        static RZ_SphinxDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SphinxDefOf));
    }

    public static class Sphinx
    {
        public static bool Is(Pawn p) => RZMod.Settings.undead && RZ_SphinxDefOf.RZ_SphinxArts != null && p?.story?.traits?.HasTrait(RZ_SphinxDefOf.RZ_SphinxArts) == true;
        public static bool HoldsStaff(Pawn p) => RZ_SphinxDefOf.RZ_SphinxStaff != null && p?.equipment?.Primary?.def == RZ_SphinxDefOf.RZ_SphinxStaff;

        public static void Sync(Pawn p) => Undead.Set(p, new[] { "RZ_DrawCircle", "RZ_ActivateCircles", "RZ_SpatialDistortion", "RZ_DimensionalSeal", "RZ_SphinxPocket" }, Is(p));

        /// <summary>The bent space around her bursts outward in white light when she's killed inside it.</summary>
        public static void OnDeath(Pawn dead)
        {
            if (RZ_SphinxDefOf.RZ_SpatialDistortion == null || !dead.health.hediffSet.HasHediff(RZ_SphinxDefOf.RZ_SpatialDistortion)) return;
            Map map = dead.MapHeld ?? dead.Corpse?.MapHeld;
            if (map == null) return;
            IntVec3 at = dead.PositionHeld;
            WitchFactorComponent.Instance?.Defer(() => Burst(at, map, dead));
        }

        public static void Burst(IntVec3 at, Map map, Pawn by)
        {
            const float r = 5.9f;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(at, map, r, true).ToList())
            {
                if (t.Destroyed) continue;
                if (t is Pawn p && !p.Dead && (by?.Faction == null || p.Faction != by.Faction)) p.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 45f, 0.8f, -1f, by));
                else if (t is Building b && b.def.useHitPoints) b.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 80f, 0.8f, -1f, by));
            }
            FxManager.Shake(5f);
            FleckMaker.Static(at.ToVector3Shifted(), map, FleckDefOf.ExplosionFlash, r * 4f);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = Color.white, radius = r, sparks = 30, smoke = new Color(1f, 1f, 1f, 0.4f) });
                FxManager.Add(map, new FxWaves { at = at.ToVector3Shifted(), col = Color.white, radius = r + 2f, count = 3 });
            }
        }

        /// <summary>Her grip, wrapped in wind: a blow caught in her hand, and the weapon (or the fist) shattered by the vibration.</summary>
        public static bool Grip(Pawn v, DamageInfo dinfo)
        {
            if (!Is(v) || v.Downed || dinfo.Def == null || dinfo.Def.isRanged || dinfo.Def.isExplosive || !(dinfo.Instigator is Pawn a) || a == v || !Rand.Chance(0.25f)) return false;
            ThingWithComps w = a.equipment?.Primary;
            if (w != null && w.def.useHitPoints && !(w is EnchantedSword)) w.TakeDamage(new DamageInfo(DamageDefOf.Blunt, w.MaxHitPoints * 0.4f, 1f, -1f, v));
            else a.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 10f, 0.5f, -1f, v));
            if (v.Spawned)
            {
                MoteMaker.ThrowText(v.DrawPos, v.Map, "RZ_Gripped".Translate(), new Color(0.75f, 0.95f, 0.85f), 1.8f);
                if (FxManager.On) FxManager.Add(v.Map, new FxWaves { at = a.DrawPos, col = ManaUtility.ColorOf(ManaElement.Wind), radius = 1f, count = 2 });
            }
            return true;
        }

        /// <summary>Sphinx herself (or someone very like her), for the Great Disaster and the dev tools.</summary>
        public static void Make(Pawn p, bool undead)
        {
            if (!p.story.traits.HasTrait(RZ_SphinxDefOf.RZ_SphinxArts)) p.story.traits.GainTrait(new Trait(RZ_SphinxDefOf.RZ_SphinxArts));
            Trait s = p.story.traits.GetTrait(RZ_UndeadDefOf.RZ_ImmortalKing);
            if (s != null && s.Degree < 2) p.story.traits.RemoveTrait(s);
            if (!p.story.traits.HasTrait(RZ_UndeadDefOf.RZ_ImmortalKing)) p.story.traits.GainTrait(new Trait(RZ_UndeadDefOf.RZ_ImmortalKing, 2));
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null && ManaUtility.Eligible(p)) { ManaUtility.MakeCaster(p, 4); g = ManaUtility.GateOf(p); }
            if (g != null)
            {
                g.aptitude = 4;
                g.elements.Clear(); g.elements.AddRange(MagicArts.Six);
                g.RefreshSpells(true);
                if (g.Need != null) g.Need.CurLevel = g.Need.MaxLevel;
            }
            SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null && melee.Level < 12) melee.Level = 12;
            if (p.equipment != null && RZ_SphinxDefOf.RZ_SphinxStaff != null && !HoldsStaff(p))
            {
                p.equipment.DestroyAllEquipment();
                p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(RZ_SphinxDefOf.RZ_SphinxStaff));
            }
            if (undead && !Undead.Is(p))
            {
                var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorebugZombie, p);
                u.soul = Undead.NewSoul();
                u.masterSoul = u.soul;   // she holds her own Sacrament: while any copy of her stands, she re-forms
                u.corePart = p.health.hediffSet.GetNotMissingParts().Where(x => x.depth == BodyPartDepth.Outside && x.coverageAbs > 0f).RandomElementByWeightWithFallback(x => x.coverageAbs);
                p.health.AddHediff(u);
                if (p.story != null) p.story.skinColorOverride = new Color(0.86f, 0.85f, 0.82f);
                p.needs?.AddOrRemoveNeedsAsAppropriate();
            }
            Undead.Sync(p);
            LustUtility.Refresh(p);
        }
    }

    // ───────────────────────── Magic circles ─────────────────────────

    public enum CircleKind { Blast, Empower, Snare }

    /// <summary>
    /// A magic circle drawn on the ground. Hidden from everyone but its owner's side until someone who can sense mana
    /// comes near; break it and it's nullified (unless it was a snare, which goes off).
    /// </summary>
    public class Building_MagicCircle : Building
    {
        public CircleKind kind;
        public Pawn caster;
        public bool discovered;
        private bool blown;

        public bool VisibleToPlayer => Faction == Faction.OfPlayerSilentFail || discovered;

        public override string Label => "RZ_CircleLabel".Translate(("RZ_Circle_" + kind).Translate());

        public override void Print(SectionLayer layer)
        {
            if (VisibleToPlayer) base.Print(layer);
        }

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned) return;
            Map map = Map;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(Position, map, kind == CircleKind.Empower ? 2.9f : 5.9f, true).ToList())
            {
                if (!(t is Pawn p) || p.Dead) continue;
                bool foe = Faction != null && p.Faction != null && p.Faction.HostileTo(Faction);
                if (kind == CircleKind.Empower && p.Faction == Faction && RZ_SphinxDefOf.RZ_CircleEmpowered != null)
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_SphinxDefOf.RZ_CircleEmpowered) ?? p.health.AddHediff(RZ_SphinxDefOf.RZ_CircleEmpowered);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                }
                if (kind == CircleKind.Snare && foe && p.Position.InHorDistOf(Position, 1.5f)) { Blow(); return; }
                // Someone who can feel mana notices the circle under their feet.
                if (!discovered && Faction != Faction.OfPlayerSilentFail && p.Faction == Faction.OfPlayerSilentFail && p.Position.InHorDistOf(Position, 5.9f) && ExplosionFormulas.Senses(p))
                {
                    discovered = true;
                    DirtyMapMesh(map);
                    Messages.Message("RZ_CircleFound".Translate(p.Named("PAWN")), this, MessageTypeDefOf.ThreatSmall, false);
                }
            }
        }

        public void Blow()
        {
            if (blown || !Spawned) return;
            blown = true;
            Map map = Map;
            IntVec3 at = Position;
            Faction own = Faction;
            Pawn by = caster;
            const float r = 3.9f;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(at, map, r, true).ToList())
            {
                if (t.Destroyed || t == this) continue;
                if (t is Pawn p && !p.Dead && (own == null || p.Faction != own)) p.TakeDamage(new DamageInfo(DamageDefOf.Flame, 24f, 0.4f, -1f, by));
                else if (t is Building b && b.def.useHitPoints && b.Faction != own) b.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 50f, 0.4f, -1f, by));
            }
            FleckMaker.Static(at.ToVector3Shifted(), map, FleckDefOf.ExplosionFlash, r * 4f);
            DamageDefOf.Bomb.soundExplosion?.PlayOneShot(new TargetInfo(at, map));
            if (FxManager.On)
            {
                FxManager.Add(map, new FxSigil { at = at.ToVector3Shifted(), col = new Color(0.9f, 0.25f, 0.2f), radius = 1.6f, life = 0.8f });
                FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = ManaUtility.ColorOf(ManaElement.Fire), radius = r, sparks = 22 });
            }
            if (!Destroyed) Destroy(DestroyMode.Vanish);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            // Breaking a snare is exactly what it was waiting for.
            bool snap = !blown && kind == CircleKind.Snare && (mode == DestroyMode.KillFinalize || mode == DestroyMode.Deconstruct) && Spawned;
            Map map = MapHeld;
            IntVec3 at = PositionHeld;
            base.Destroy(mode);
            if (snap && map != null)
            {
                blown = true;
                WitchFactorComponent.Instance?.Defer(() => BlastAt(at, map));
            }
        }

        private void BlastAt(IntVec3 at, Map map)
        {
            const float r = 3.9f;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(at, map, r, true).ToList())
                if (t is Pawn p && !p.Dead && (Faction == null || p.Faction != Faction)) p.TakeDamage(new DamageInfo(DamageDefOf.Flame, 24f, 0.4f, -1f, caster));
            FleckMaker.Static(at.ToVector3Shifted(), map, FleckDefOf.ExplosionFlash, r * 4f);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = ManaUtility.ColorOf(ManaElement.Fire), radius = r, sparks = 22 });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref kind, "kind");
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref discovered, "discovered");
        }
    }

    public enum SphinxArt { DrawCircle, Activate, Distortion }

    public class CompProperties_SphinxArt : CompProperties_AbilityEffect
    {
        public SphinxArt art;
        public float mana = 0.3f;
        public CompProperties_SphinxArt() => compClass = typeof(CompAbilityEffect_SphinxArt);
    }

    public class CompAbilityEffect_SphinxArt : CompAbilityEffect, IAIGuard
    {
        public const int MaxCircles = 6;
        public new CompProperties_SphinxArt Props => (CompProperties_SphinxArt)props;
        public bool AISkip => Props.art != SphinxArt.Distortion || (RZ_SphinxDefOf.RZ_SpatialDistortion != null && parent.pawn.health.hediffSet.HasHediff(RZ_SphinxDefOf.RZ_SpatialDistortion));

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.mana > 0f && !MiscMagic.CanUse(parent.pawn, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn;
            if (Props.art == SphinxArt.DrawCircle && (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map) || target.Cell.GetFirstThing<Building_MagicCircle>(c.Map) != null)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            if (Props.mana > 0f) Undead.Pay(c, Props.mana, 8f);
            switch (Props.art)
            {
                case SphinxArt.DrawCircle:
                {
                    IntVec3 cell = target.Cell;
                    void Draw(CircleKind k)
                    {
                        List<Building_MagicCircle> mine = map.listerThings.ThingsOfDef(RZ_SphinxDefOf.RZ_MagicCircle).OfType<Building_MagicCircle>().Where(x => x.caster == c).ToList();
                        if (mine.Count >= MaxCircles) mine[0].Destroy(DestroyMode.Vanish);
                        var circle = (Building_MagicCircle)ThingMaker.MakeThing(RZ_SphinxDefOf.RZ_MagicCircle);
                        circle.kind = k;
                        circle.caster = c;
                        circle.SetFaction(c.Faction);
                        GenSpawn.Spawn(circle, cell, map);
                    }
                    if (c.IsColonistPlayerControlled)
                        Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                        {
                            new FloatMenuOption("RZ_Circle_Blast".Translate().CapitalizeFirst(), () => Draw(CircleKind.Blast)),
                            new FloatMenuOption("RZ_Circle_Empower".Translate().CapitalizeFirst(), () => Draw(CircleKind.Empower)),
                            new FloatMenuOption("RZ_Circle_Snare".Translate().CapitalizeFirst(), () => Draw(CircleKind.Snare)),
                        }));
                    else Draw(Rand.Chance(0.6f) ? CircleKind.Snare : CircleKind.Empower);
                    break;
                }
                case SphinxArt.Activate:
                {
                    int i = 0;
                    foreach (Building_MagicCircle b in map.listerThings.ThingsOfDef(RZ_SphinxDefOf.RZ_MagicCircle).OfType<Building_MagicCircle>().Where(x => x.Faction == c.Faction && x.kind == CircleKind.Blast).ToList())
                    {
                        Building_MagicCircle me = b;
                        WitchFactorComponent.Instance?.After(1 + 8 * i++, () => me.Blow());
                    }
                    break;
                }
                case SphinxArt.Distortion:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_SphinxDefOf.RZ_SpatialDistortion);
                    if (h != null) c.health.RemoveHediff(h); else c.health.AddHediff(RZ_SphinxDefOf.RZ_SpatialDistortion);
                    break;
                }
            }
        }
    }

    public static class SphinxFx
    {
        /// <summary>The bent space around her: the air ripples in a slow ring.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (d.Light || RZ_SphinxDefOf.RZ_SpatialDistortion == null || !p.health.hediffSet.HasHediff(RZ_SphinxDefOf.RZ_SpatialDistortion)) return;
            float ph = Mathf.Repeat(clock * 0.5f, 1f);
            d.Sprite(FxMats.Ring, new Color(1f, 1f, 1f, 0.25f * (1f - ph)), p.DrawPos, 1.2f + ph * 1.8f, clock * 15f, 0.003f);
            d.Sprite(FxMats.Ring, new Color(0.85f, 0.9f, 1f, 0.18f), p.DrawPos, 1.5f + 0.1f * Mathf.Sin(clock * 5f), -clock * 25f, 0.003f);
        }
    }

    // ───────────────────────── Incidents ─────────────────────────

    /// <summary>
    /// The dead come: corpse soldiers following a necromancer with the incomplete Sacrament; or the Great Disaster,
    /// Sphinx herself (twice over) with an army of zombies that re-form while she stands.
    /// </summary>
    public class IncidentWorker_Undead : IncidentWorker
    {
        private bool Great => def.defName == "RZ_GreatDisaster";

        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.undead && RZMod.Settings.undeadRaids && parms.target is Map && (!Great || RZMod.Settings.greatDisaster);

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
            if (f == null || !f.def.humanlikeFaction) return false;
            parms.faction = f;
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            parms.forced = true;
            if (Great) parms.points = Mathf.Max(parms.points, 800f);
            var before = new HashSet<Pawn>(map.mapPawns.SpawnedPawnsInFaction(f));
            if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) return false;
            List<Pawn> came = map.mapPawns.SpawnedPawnsInFaction(f).Where(p => !before.Contains(p) && p.RaceProps.Humanlike).ToList();
            if (came.Count == 0) return false;
            Pawn leader;
            if (Great)
            {
                leader = MakeSphinx(came[0], f);
                if (leader == null) return false;
                Pawn copy = Undead.Duplicate(leader, leader);
                if (copy != null) { Sphinx.Make(copy, false); came.Add(copy); }
                int soul = Undead.Of(leader).soul;
                foreach (Pawn p in came.Where(p => p != copy)) Zombify(p, leader, soul);
                came.Add(leader);
                Find.LetterStack.ReceiveLetter("RZ_GreatDisasterLabel".Translate(), "RZ_GreatDisaster".Translate(f.Name), LetterDefOf.ThreatBig, new LookTargets(came));
                try { Arc8.OnGreatDisaster(map, f, leader, came, parms.points); }
                catch (System.Exception e) { Log.Error("[Re:Zero] Arc 8 additions to the Great Disaster failed: " + e); }
            }
            else
            {
                leader = came[0];
                if (!leader.story.traits.HasTrait(RZ_UndeadDefOf.RZ_ImmortalKing)) leader.story.traits.GainTrait(new Trait(RZ_UndeadDefOf.RZ_ImmortalKing, 1));
                if (ManaUtility.GateOf(leader) == null && ManaUtility.Eligible(leader)) ManaUtility.MakeCaster(leader, 2);
                Undead.Sync(leader);
                foreach (Pawn p in came.Skip(1))
                {
                    var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorpseSoldier, p);
                    u.master = leader;
                    u.masterSoul = leader.thingIDNumber;
                    u.Severity = Rand.Range(0.05f, 0.4f);
                    p.health.AddHediff(u);
                    if (p.story != null) p.story.skinColorOverride = new Color(0.6f, 0.65f, 0.55f);
                    p.needs?.AddOrRemoveNeedsAsAppropriate();
                    LustUtility.Refresh(p);
                }
                if (came.Count > 2) Undead.NameCore(leader, came[1]);
                Find.LetterStack.ReceiveLetter("RZ_CorpseSoldiersLabel".Translate(), "RZ_CorpseSoldiers".Translate(f.Name, leader.Named("PAWN")), LetterDefOf.ThreatBig, new LookTargets(came));
            }
            return true;
        }

        private static Pawn MakeSphinx(Pawn near, Faction f)
        {
            Pawn s;
            try
            {
                s = PawnGenerator.GeneratePawn(new PawnGenerationRequest(near.kindDef, f, PawnGenerationContext.NonPlayer, fixedGender: Gender.Female,
                    fixedBiologicalAge: 16f, fixedChronologicalAge: 420f, canGeneratePawnRelations: false, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                    forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
            }
            catch { return null; }
            s.Name = new NameSingle("Sphinx");
            if (s.story != null)
            {
                HairDef hair = DefDatabase<HairDef>.AllDefsListForReading.FirstOrDefault(h => h.defName.Contains("Long"));
                if (hair != null) s.story.hairDef = hair;
                s.story.HairColor = new Color(0.92f, 0.92f, 0.95f);
            }
            PawnCopy.Spawn(s, near.Position, near.Map, near);
            Sphinx.Make(s, true);
            return s;
        }

        private static void Zombify(Pawn p, Pawn master, int masterSoul)
        {
            var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorebugZombie, p);
            u.master = master;
            u.masterSoul = masterSoul;
            u.soul = Undead.NewSoul();
            u.corePart = p.health.hediffSet.GetNotMissingParts().Where(x => x.depth == BodyPartDepth.Outside && x.coverageAbs > 0f).RandomElementByWeightWithFallback(x => x.coverageAbs);
            p.health.AddHediff(u);
            if (p.story != null) p.story.skinColorOverride = new Color(0.86f, 0.85f, 0.82f);
            p.needs?.AddOrRemoveNeedsAsAppropriate();
            LustUtility.Refresh(p);
        }
    }

    /// <summary>Contaminated water: a few colonists have drunk Sphinx's parasites.</summary>
    public class IncidentWorker_Parasites : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.undead && RZMod.Settings.parasites && parms.target is Map m && m.mapPawns.FreeColonistsSpawned.Any(p => p.DevelopmentalStage.Adult());

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            List<Pawn> who = map.mapPawns.FreeColonistsSpawned.Where(p => p.DevelopmentalStage.Adult() && !Undead.Is(p)).InRandomOrder().Take(Rand.RangeInclusive(1, 3)).ToList();
            if (who.Count == 0) return false;
            Faction f = Find.FactionManager.RandomEnemyFaction(false, false, true);
            foreach (Pawn p in who) Undead.Infect(p, f);
            Find.LetterStack.ReceiveLetter("RZ_ParasitesLabel".Translate(), "RZ_Parasites".Translate(string.Join(", ", who.Select(p => p.LabelShort))), LetterDefOf.NegativeEvent, new LookTargets(who));
            return true;
        }
    }
}
