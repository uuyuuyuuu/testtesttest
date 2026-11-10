using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Arc 8, the Great Disaster in the Imperial Capital. What the mod didn't have yet:
    //  - Spica's Star Eating: the reborn Gluttony that devours an undead's soul, so it can't Escape by Death again.
    //  - Subaru's poison capsule, kept behind a molar: Start Over with nothing sharp to hand.
    //  - The dead the Witch called back: Eugard Vollachia (the King of Thorns), Balleroy Temeglyph on his dragon Carillon,
    //    and Rowan Segmunt burning his soul away after the Heavenly Sword.
    //  - The Giant Magic Crystal Soldier, risen from the Crystal Palace.
    //  - The five-pointed star: Sphinx's magic circle, laid to drain a city's mana into her.
    //  - Al Shamak swallowing a shot that would have ended everything.

    [DefOf]
    public static class RZ_Arc8DefOf
    {
        public static AbilityDef RZ_StarEating, RZ_ShamakSwallow;
        public static HediffDef RZ_ShamakVoid, RZ_KingOfThorns, RZ_Sharpshooter, RZ_BurningSoul, RZ_SuicidePoison, RZ_StarCircleFed, RZ_GiantEye, RZ_LamiaInsight;
        public static ThingDef RZ_PoisonCapsule, RZ_StarCircleAnchor;
        public static PawnKindDef RZ_CrystalColossus;
        static RZ_Arc8DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Arc8DefOf));
    }

    public static class Arc8
    {
        public static bool On => RZMod.Settings.arc8;

        // ───────────────────────── Spica ─────────────────────────

        public static bool IsLouis(Pawn p) => RZ_CorridorDefOf.RZ_LouisMind != null && p?.health?.hediffSet?.HasHediff(RZ_CorridorDefOf.RZ_LouisMind) == true;

        /// <summary>On the girl who came out of the white world: if someone with Return by Death is here, they can give her a name of her own.</summary>
        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!On || !IsLouis(p) || p.Faction != Faction.OfPlayerSilentFail || RZ_Arc8DefOf.RZ_StarEating == null) yield break;
            if (p.abilities?.GetAbility(RZ_Arc8DefOf.RZ_StarEating, true) != null) yield break;
            Pawn namer = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.FirstOrDefault(RBDComponent.IsHolder);
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_NameSpica".Translate(),
                defaultDesc = "RZ_NameSpicaDesc".Translate(),
                icon = RZ_Arc8DefOf.RZ_StarEating.uiIcon,
                action = () => NameSpica(p, namer),
            };
            if (namer == null) cmd.Disable("RZ_NameSpicaNoOne".Translate());
            yield return cmd;
        }

        private static void NameSpica(Pawn p, Pawn namer)
        {
            p.Name = new NameTriple("Spica", "Spica", "");
            p.abilities?.GainAbility(RZ_Arc8DefOf.RZ_StarEating);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_SpicaUau".Translate(), new Color(1f, 0.9f, 0.55f), 3f);
            Find.LetterStack.ReceiveLetter("RZ_SpicaNamedLabel".Translate(), "RZ_SpicaNamed".Translate(namer.Named("NAMER"), p.Named("SPICA")), LetterDefOf.PositiveEvent, p);
        }

        // ───────────────────────── Poison ─────────────────────────

        public static Thing Capsule(Pawn p) => RZ_Arc8DefOf.RZ_PoisonCapsule == null ? null : p.inventory?.innerContainer?.FirstOrDefault(t => t.def == RZ_Arc8DefOf.RZ_PoisonCapsule);

        /// <summary>Bite down on it. Return by Death goes back through the agony that follows.</summary>
        public static void BiteCapsule(Pawn p)
        {
            Thing c = Capsule(p);
            if (c == null || p.Dead) return;
            if (c.stackCount > 1) c.SplitOff(1).Destroy(); else c.Destroy();
            Hediff h = HediffMaker.MakeHediff(RZ_Arc8DefOf.RZ_SuicidePoison, p);
            h.Severity = 0.05f;
            p.health.AddHediff(h);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_CapsuleBitten".Translate(), new Color(0.5f, 0.75f, 0.35f), 3f);
        }

        // ───────────────────────── The Great Disaster's dead ─────────────────────────

        private static readonly string[] EliteKinds = { "Eugard", "Balleroy", "Rowan", "Izmail", "Lamia" };

        /// <summary>Called by the Great Disaster: some of its dead are people the Empire remembers, and with enough of an army
        /// behind it, the Witch raises the Giant Magic Crystal Soldier and lays the five-pointed star.</summary>
        public static void OnGreatDisaster(Map map, Faction f, Pawn leader, List<Pawn> came, float points)
        {
            if (!On || map == null) return;
            var vessels = came.Where(p => p != leader && p.Spawned && !p.Dead && p.RaceProps.Humanlike && Undead.Is(p)).ToList();
            int n = points >= 2500f ? 3 : points >= 1500f ? 2 : 1;
            var named = new List<Pawn>();
            foreach (string kind in EliteKinds.InRandomOrder().Take(Mathf.Min(n, vessels.Count)))
            {
                Pawn v = kind == "Lamia" ? vessels.FirstOrDefault(x => x.gender == Gender.Female && !named.Contains(x)) : null;
                v ??= vessels.FirstOrDefault(x => !named.Contains(x));
                if (v != null && MakeElite(v, kind, f, map)) named.Add(v);
            }
            if (named.Count > 0)
                Find.LetterStack.ReceiveLetter("RZ_Arc8EliteLabel".Translate(), "RZ_Arc8Elite".Translate(string.Join("\n", named.Select(p => "  - " + p.LabelShortCap + ": " + ("RZ_Arc8EliteOf_" + Kind(p)).Translate()))),
                    LetterDefOf.ThreatBig, new LookTargets(named));
            if (RZMod.Settings.arc8Colossus && (points >= 3000f || Rand.Chance(0.2f))) SpawnColossus(map, f, came.FirstOrDefault(p => p.Spawned)?.GetLord());
            if (RZMod.Settings.arc8StarCircle && leader != null) StarCircle.Lay(map, f, leader);
        }

        private static string Kind(Pawn p)
        {
            HediffSet s = p.health.hediffSet;
            if (s.HasHediff(RZ_Arc8DefOf.RZ_KingOfThorns)) return "Eugard";
            if (s.HasHediff(RZ_Arc8DefOf.RZ_Sharpshooter)) return "Balleroy";
            if (s.HasHediff(RZ_Arc8DefOf.RZ_GiantEye)) return "Izmail";
            if (s.HasHediff(RZ_Arc8DefOf.RZ_LamiaInsight)) return "Lamia";
            return "Rowan";
        }

        private static void Equip(Pawn p, string def)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(def);
            if (d == null || p.equipment == null) return;
            p.equipment.DestroyAllEquipment();
            p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(d, GenStuff.DefaultStuffFor(d)));
        }

        private static void Skill(Pawn p, SkillDef s, int lvl)
        {
            SkillRecord r = p.skills?.GetSkill(s);
            if (r != null && !r.TotallyDisabled) r.Level = Mathf.Max(r.Level, lvl);
        }

        public static bool MakeElite(Pawn p, string kind, Faction f, Map map)
        {
            try
            {
                switch (kind)
                {
                    case "Eugard":
                        p.Name = new NameTriple("Eugard", "Eugard", "Vollachia");
                        Skill(p, SkillDefOf.Melee, 17);
                        Equip(p, "MeleeWeapon_LongSword");
                        p.health.AddHediff(RZ_Arc8DefOf.RZ_KingOfThorns);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_KingOfThorns);
                        break;
                    case "Balleroy":
                        p.Name = new NameTriple("Balleroy", "Balleroy", "Temeglyph");
                        Skill(p, SkillDefOf.Shooting, 18);
                        Equip(p, "RZ_SharpshooterSpear");
                        p.health.AddHediff(RZ_Arc8DefOf.RZ_Sharpshooter);
                        // His beloved dragon came back with him.
                        PawnKindDef dk = RZ_DragonKindDefOf.RZ_FlyingDragon;
                        if (dk != null)
                        {
                            Pawn dragon = PawnGenerator.GeneratePawn(new PawnGenerationRequest(dk, f));
                            dragon.Name = new NameSingle("Carillon");
                            GenSpawn.Spawn(dragon, CellFinder.RandomClosewalkCellNear(p.Position, map, 3), map);
                            Lord lord = p.GetLord();
                            if (lord != null) lord.AddPawn(dragon);
                            else dragon.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                        }
                        break;
                    case "Izmail":
                        p.Name = new NameTriple("Izmail", "Izmail", "");
                        Skill(p, SkillDefOf.Melee, 16);
                        Equip(p, "MeleeWeapon_Mace");
                        if (p.genes != null && RZ_DemiDefOf.RZ_Cyclops != null && !p.genes.HasActiveGene(RZ_DemiDefOf.RZ_Cyclops)) p.genes.AddGene(RZ_DemiDefOf.RZ_Cyclops, true);
                        p.health.AddHediff(RZ_Arc8DefOf.RZ_GiantEye);
                        break;
                    case "Lamia":
                        p.Name = new NameTriple("Lamia", "Lamia", "Godwin");
                        Skill(p, SkillDefOf.Melee, 14);
                        Skill(p, SkillDefOf.Intellectual, 16);
                        p.health.AddHediff(RZ_Arc8DefOf.RZ_LamiaInsight);
                        SideStories.Trait(p, RZ_Persona2DefOf.RZ_P_PoisonPrincess);
                        break;
                    default:
                        p.Name = new NameTriple("Rowan", "Rowan", "Segmunt");
                        Skill(p, SkillDefOf.Melee, 19);
                        Equip(p, "MeleeWeapon_LongSword");
                        p.health.AddHediff(RZ_Arc8DefOf.RZ_BurningSoul);
                        // "Next." The same soul, spread over a squad of himself.
                        for (int i = 0; i < 3; i++) Copy(p, map, RZ_Arc8DefOf.RZ_BurningSoul);
                        break;
                }
                return true;
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Could not raise " + kind + ": " + e.Message); return false; }
        }

        /// <summary>Another vessel for the same soul (no cap: the Witch is generous with the Empire's dead). Star Eating ends them all at once.</summary>
        public static Pawn Copy(Pawn p, Map map, HediffDef mark)
        {
            Hediff_Undead u = Undead.Of(p);
            if (u == null || map == null || !p.Spawned) return null;
            Pawn k = Undead.MakeZombie(p, u.master, CellFinder.RandomClosewalkCellNear(p.Position, map, 3), map, u.soul, u.revives);
            if (k == null) return null;
            k.Name = p.Name;
            if (mark != null && !k.health.hediffSet.HasHediff(mark)) k.health.AddHediff(mark);
            Lord lord = p.GetLord();
            if (lord != null && k.GetLord() == null) lord.AddPawn(k);
            if (map == Find.CurrentMap) MoteMaker.ThrowText(k.DrawPos, map, "RZ_NextCopy".Translate(), new Color(0.85f, 0.85f, 0.95f), 2f);
            return k;
        }

        // ───────────────────────── The Giant Magic Crystal Soldier ─────────────────────────

        public static Pawn SpawnColossus(Map map, Faction f, Lord lord)
        {
            if (RZ_Arc8DefOf.RZ_CrystalColossus == null || map == null) return null;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 at, map, 0f, false, c => c.Standable(map))) return null;
            Pawn g = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_Arc8DefOf.RZ_CrystalColossus, f));
            GenSpawn.Spawn(g, at, map);
            if (lord != null) lord.AddPawn(g);
            else g.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            FxManager.Shake(4f);
            Find.LetterStack.ReceiveLetter("RZ_ColossusLabel".Translate(), "RZ_Colossus".Translate(), LetterDefOf.ThreatBig, g);
            return g;
        }

        // ───────────────────────── Damage hooks ─────────────────────────

        private static readonly HashSet<Pawn> voids = new HashSet<Pawn>();
        public static void VoidOpen(Pawn p) { if (p != null) voids.Add(p); }
        public static void VoidClosed(Pawn p) => voids.Remove(p);

        /// <summary>Shots swallowed by an open Al Shamak, sent back at whoever fired them; and the dead elites' own touches.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (!On) return;
            Pawn by = dinfo.Instigator as Pawn;
            if (voids.Count > 0 && by != null && victim.Spawned && Ranged(dinfo, by, victim))
            {
                voids.RemoveWhere(v => v == null || v.Dead || !v.Spawned || !v.health.hediffSet.HasHediff(RZ_Arc8DefOf.RZ_ShamakVoid));
                Pawn holder = voids.FirstOrDefault(v => v.Map == victim.Map && !v.HostileTo(victim) && v.Position.InHorDistOf(victim.Position, 9.9f) && by.HostileTo(v));
                if (holder != null)
                {
                    absorbed = true;
                    DamageInfo back = new DamageInfo(dinfo.Def, dinfo.Amount, dinfo.ArmorPenetrationInt, -1f, holder, null, dinfo.Weapon);
                    Pawn shooter = by;
                    Map map = victim.Map;
                    Vector3 from = victim.DrawPos;
                    WitchFactorComponent.Instance?.After(20, () =>
                    {
                        if (shooter.Dead || !shooter.Spawned || shooter.Map != map) return;
                        if (FxManager.On) FxManager.Add(map, new FxBeam { from = (FxAnchor)from, to = (FxAnchor)shooter.DrawPos, col = new Color(0.25f, 0.1f, 0.35f), width = 0.25f, life = 0.4f, impact = true });
                        shooter.TakeDamage(back);
                    });
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = victim.DrawPos, col = new Color(0.12f, 0.06f, 0.18f), radius = 0.6f, sparks = 6 });
                    return;
                }
            }
            // The Yang Sword's fire runs along an undead emperor's blade, and along a burning swordsman's.
            if (by != null && by.health?.hediffSet != null && !Ranged(dinfo, by, victim) &&
                (by.health.hediffSet.HasHediff(RZ_Arc8DefOf.RZ_KingOfThorns) || by.health.hediffSet.HasHediff(RZ_Arc8DefOf.RZ_BurningSoul)) && Rand.Chance(0.3f))
                victim.TryAttachFire(0.3f, by);
            // The Poison Princess.
            if (by != null && by.health?.hediffSet != null && RZ_Arc8DefOf.RZ_LamiaInsight != null && by.health.hediffSet.HasHediff(RZ_Arc8DefOf.RZ_LamiaInsight)
                && !Ranged(dinfo, by, victim) && victim.RaceProps.IsFlesh)
                HealthUtility.AdjustSeverity(victim, HediffDefOf.ToxicBuildup, 0.06f);
        }

        private static bool Ranged(DamageInfo d, Pawn by, Pawn victim) =>
            d.Weapon != null ? d.Weapon.IsRangedWeapon : by.Spawned && victim.Spawned && by.Map == victim.Map && !by.Position.InHorDistOf(victim.Position, 2.5f);
    }

    // ───────────────────────── Abilities ─────────────────────────

    public class CompProperties_StarEating : CompProperties_AbilityEffect
    {
        public CompProperties_StarEating() => compClass = typeof(CompAbilityEffect_StarEating);
    }

    /// <summary>
    /// Star Eating. Not a punch or a strike: Spica touches the soul and devours its way of being. An undead loses the one
    /// thing that made it hard to kill, Escape by Death; every vessel holding the same soul goes with it. It takes someone
    /// she trusts holding her hand to aim it.
    /// </summary>
    public class CompAbilityEffect_StarEating : CompAbilityEffect
    {
        private static Pawn Guide(Pawn c) => c.Map?.mapPawns.FreeColonistsSpawned.FirstOrDefault(o => o != c && RBDComponent.IsHolder(o) && o.Position.InHorDistOf(c.Position, 4.9f));

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!(target.Pawn is Pawn t) || t == parent.pawn) return false;
            if (Guide(parent.pawn) == null)
            {
                if (throwMessages) Messages.Message("RZ_StarEatingNoGuide".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn, t = target.Pawn;
            if (t == null || t.Dead || c.Map == null) return;
            Map map = c.Map;
            if (FxManager.On)
            {
                FxManager.Add(map, new FxSigil { at = FxAnchor.Of(t), radius = 1.3f, col = new Color(1f, 0.85f, 0.45f), life = 1.6f });
                FxManager.Add(map, new FxWaves { at = t.DrawPos, col = new Color(1f, 0.9f, 0.6f), radius = 2.5f, count = 2 });
            }
            Hediff_Undead u = Undead.Of(t);
            if (u != null)
            {
                int soul = u.soul;
                var gone = new List<Pawn>();
                foreach (Map m in Find.Maps)
                    foreach (Pawn o in m.mapPawns.AllPawnsSpawned.ToList())
                    {
                        Hediff_Undead ou = Undead.Of(o);
                        if (ou == null || (o != t && (soul == 0 || ou.soul != soul))) continue;
                        ou.ended = true;
                        gone.Add(o);
                    }
                foreach (Pawn o in gone) if (!o.Dead && !o.Destroyed) o.Kill(null, Undead.Of(o));
                Messages.Message("RZ_StarEaten".Translate(t.LabelShort, gone.Count), new LookTargets(c), MessageTypeDefOf.PositiveEvent, false);
                return;
            }
            // A living soul only flinches: something of it was tasted.
            t.stances?.stunner?.StunFor(240, c, false, false, false);
            if (RZ_ManaDefOf.RZ_OdDrain != null)
            {
                Hediff od = t.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_OdDrain) ?? t.health.AddHediff(RZ_ManaDefOf.RZ_OdDrain);
                od.Severity = Mathf.Min(1f, od.Severity + 0.3f);
            }
        }
    }

    public class CompProperties_ShamakSwallow : CompProperties_AbilityEffect
    {
        public CompProperties_ShamakSwallow() => compClass = typeof(CompAbilityEffect_ShamakSwallow);
    }

    /// <summary>Open a void in the sky above the people near you: for a few seconds every shot fired at them is swallowed,
    /// and sent back out at whoever fired it.</summary>
    public class CompAbilityEffect_ShamakSwallow : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_Arc8DefOf.RZ_ShamakVoid) ?? c.health.AddHediff(RZ_Arc8DefOf.RZ_ShamakVoid);
            if (h.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears d) d.ticksToDisappear = 600;
            Arc8.VoidOpen(c);
            if (c.Spawned && FxManager.On) FxManager.Add(c.Map, new FxWaves { at = c.DrawPos, col = new Color(0.1f, 0.05f, 0.15f), radius = 9.9f, count = 2 });
        }
    }

    public class Hediff_ShamakVoid : HediffWithComps
    {
        public override void PostAdd(DamageInfo? dinfo) { base.PostAdd(dinfo); Arc8.VoidOpen(pawn); }
        public override void PostRemoved() { base.PostRemoved(); Arc8.VoidClosed(pawn); }
        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit) Arc8.VoidOpen(pawn);
        }
    }

    // ───────────────────────── The dead elites ─────────────────────────

    /// <summary>The King of Thorns: he never felt the curse himself. Everyone near him who isn't already dead feels it for him.</summary>
    public class Hediff_KingOfThorns : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || !pawn.IsHashIntervalTick(150, delta) || RZ_CurseDefOf.RZ_Thorns == null) return;
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 5.9f, true).OfType<Pawn>().ToList())
            {
                if (o == pawn || o.Dead || !o.RaceProps.IsFlesh || Undead.Is(o) || !o.HostileTo(pawn)) continue;
                float near = 1f - Mathf.Clamp01(o.Position.DistanceTo(pawn.Position) / 6f);
                o.TakeDamage(new DamageInfo(RZ_CurseDefOf.RZ_Thorns, 3f + 5f * near, 999f, -1f, pawn, GreedUtility.Heart(o)));
            }
        }
    }

    /// <summary>Rowan Segmunt, burning his own soul to keep reaching for the Heavenly Sword: the fire around him is his.</summary>
    public class Hediff_BurningSoul : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || !pawn.IsHashIntervalTick(240, delta)) return;
            IntVec3 c = pawn.Position + GenAdj.AdjacentCellsAround.RandomElement();
            if (c.InBounds(pawn.Map) && c.Standable(pawn.Map) && Rand.Chance(0.35f)) FireUtility.TryStartFireIn(c, pawn.Map, 0.3f, pawn);
            if (FxManager.On && pawn.Map == Find.CurrentMap) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = new Color(1f, 0.45f, 0.15f), radius = 0.7f, sparks = 5 });
        }
    }

    /// <summary>The Giant Magic Crystal Soldier: every so often its crystals loose the light of destruction.</summary>
    public class CompProperties_CrystalColossus : CompProperties
    {
        public CompProperties_CrystalColossus() => compClass = typeof(CompCrystalColossus);
    }

    public class CompCrystalColossus : ThingComp
    {
        public override void CompTick()
        {
            base.CompTick();
            if (!(parent is Pawn p) || !p.Spawned || p.Downed || !p.IsHashIntervalTick(420)) return;
            Pawn t = p.Map.mapPawns.AllPawnsSpawned.Where(o => !o.Dead && !o.Downed && o.HostileTo(p) && o.Position.InHorDistOf(p.Position, 32f) && GenSight.LineOfSight(p.Position, o.Position, p.Map))
                .OrderBy(o => o.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if (t == null) return;
            DragonArts.Breath(p, t.Position, new Color(0.75f, 0.95f, 1f), 32f, 2.2f, 32f);
        }
    }

    // ───────────────────────── The five-pointed star ─────────────────────────

    /// <summary>
    /// Sphinx lays a magic circle in the shape of a five-pointed star around the colony, to draw its mana into her. Break
    /// all five points before it closes. If it closes: every Gate on the map runs dry, the colony's magic stones and crystals
    /// crumble, the Witch is fed, and starlight falls.
    /// </summary>
    public class StarCircle : MapComponent
    {
        public List<Thing> anchors = new List<Thing>();
        public int closesAt = -1;
        public Pawn witch;

        public StarCircle(Map map) : base(map) { }
        public static StarCircle Of(Map m) => m?.GetComponent<StarCircle>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref anchors, "anchors", LookMode.Reference);
            Scribe_Values.Look(ref closesAt, "closesAt", -1);
            Scribe_References.Look(ref witch, "witch");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { anchors ??= new List<Thing>(); anchors.RemoveAll(a => a == null); }
        }

        public static void Lay(Map map, Faction f, Pawn witch)
        {
            StarCircle sc = Of(map);
            if (sc == null || sc.closesAt > 0 || RZ_Arc8DefOf.RZ_StarCircleAnchor == null) return;
            IntVec3 center = map.mapPawns.FreeColonistsSpawned.Any() ? map.mapPawns.FreeColonistsSpawned.Select(p => p.Position).Aggregate((a, b) => a + b) : map.Center;
            if (map.mapPawns.FreeColonistsSpawnedCount > 0) center = new IntVec3(center.x / map.mapPawns.FreeColonistsSpawnedCount, 0, center.z / map.mapPawns.FreeColonistsSpawnedCount);
            float r = Mathf.Min(30f, Mathf.Min(map.Size.x, map.Size.z) * 0.35f);
            float rot = Rand.Range(0f, 72f);
            for (int i = 0; i < 5; i++)
            {
                float a = (rot + 72f * i) * Mathf.Deg2Rad;
                IntVec3 want = new IntVec3(center.x + Mathf.RoundToInt(Mathf.Cos(a) * r), 0, center.z + Mathf.RoundToInt(Mathf.Sin(a) * r));
                want = want.ClampInsideMap(map);
                if (!CellFinder.TryFindRandomCellNear(want, map, 8, c => c.Standable(map) && !c.Fogged(map) && c.GetFirstBuilding(map) == null, out IntVec3 at)) continue;
                Thing t = ThingMaker.MakeThing(RZ_Arc8DefOf.RZ_StarCircleAnchor);
                t.SetFaction(f);
                GenSpawn.Spawn(t, at, map);
                sc.anchors.Add(t);
            }
            if (sc.anchors.Count == 0) return;
            sc.witch = witch;
            sc.closesAt = Find.TickManager.TicksGame + (int)(GenDate.TicksPerDay * 0.75f);
            Find.LetterStack.ReceiveLetter("RZ_StarCircleLabel".Translate(), "RZ_StarCircle".Translate(sc.anchors.Count, ((int)(GenDate.TicksPerDay * 0.75f)).ToStringTicksToPeriod()), LetterDefOf.ThreatBig, new LookTargets(sc.anchors));
        }

        public override void MapComponentTick()
        {
            if (closesAt < 0 || Find.TickManager.TicksGame % 60 != 23) return;
            anchors.RemoveAll(a => a == null || a.Destroyed);
            if (anchors.Count == 0)
            {
                closesAt = -1;
                Find.LetterStack.ReceiveLetter("RZ_StarCircleBrokenLabel".Translate(), "RZ_StarCircleBroken".Translate(), LetterDefOf.PositiveEvent);
                RequestsWorld.I?.Gain(3, "RZ_StarCircleBrokenLabel".Translate());
                return;
            }
            if (Find.TickManager.TicksGame < closesAt) return;
            closesAt = -1;
            Close();
        }

        private void Close()
        {
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p.Faction == null || anchors.FirstOrDefault()?.Faction == null || p.Faction == anchors[0].Faction) continue;
                Need_Mana n = ManaUtility.GateOf(p)?.Need;
                if (n != null) n.CurLevel = 0f;
            }
            foreach (string d in new[] { "RZ_MagicCrystal", "RZ_MagicStone" })
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(d);
                if (td == null) continue;
                foreach (Thing t in map.listerThings.ThingsOfDef(td).ToList()) if (Rand.Chance(0.5f)) t.Destroy();
            }
            if (witch != null && !witch.Dead && RZ_Arc8DefOf.RZ_StarCircleFed != null) witch.health.AddHediff(RZ_Arc8DefOf.RZ_StarCircleFed);
            // Starlight, falling on the colony.
            List<IntVec3> targets = map.listerBuildings.allBuildingsColonist.Select(b => b.Position).InRandomOrder().Take(6).ToList();
            for (int i = 0; i < targets.Count; i++)
            {
                IntVec3 c = targets[i];
                if (FxManager.On) FxManager.Add(map, new FxFallingStar { at = c.ToVector3Shifted(), life = 2.2f + i * 0.4f });
                WitchFactorComponent.Instance?.After(130 + i * 24, () => { if (Find.Maps.Contains(map)) GenExplosion.DoExplosion(c, map, 4.9f, DamageDefOf.Bomb, null, 45); });
            }
            foreach (Thing a in anchors.ToList()) if (!a.Destroyed) a.Destroy();
            anchors.Clear();
            Find.LetterStack.ReceiveLetter("RZ_StarCircleClosedLabel".Translate(), "RZ_StarCircleClosed".Translate(), LetterDefOf.ThreatBig);
        }
    }
}

namespace ReZeroAuthorities
{
    public static class Arc8Sync
    {
        private static AbilityDef alShamak;

        /// <summary>Whoever can cast Al Shamak can also open it to swallow what's fired at their people.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null || RZ_Arc8DefOf.RZ_ShamakSwallow == null) return;
            alShamak ??= DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_AlShamak");
            bool want = Arc8.On && alShamak != null && p.abilities.GetAbility(alShamak, true) != null;
            bool has = p.abilities.GetAbility(RZ_Arc8DefOf.RZ_ShamakSwallow, true) != null;
            if (want && !has) p.abilities.GainAbility(RZ_Arc8DefOf.RZ_ShamakSwallow);
            else if (!want && has) p.abilities.RemoveAbility(RZ_Arc8DefOf.RZ_ShamakSwallow);
            // The Songstress sings.
            if (RZ_SongDefOf.RZ_SongstressSong != null)
            {
                bool sing = RZTraits.Has(p, RZ_SongDefOf.RZ_T_Songstress), sings = p.abilities.GetAbility(RZ_SongDefOf.RZ_SongstressSong, true) != null;
                if (sing && !sings) p.abilities.GainAbility(RZ_SongDefOf.RZ_SongstressSong);
                else if (!sing && sings) p.abilities.RemoveAbility(RZ_SongDefOf.RZ_SongstressSong);
            }
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>
    /// Lamia Godwin's insight into the soul: dilute it and fill another vessel. In battle she keeps making more of herself,
    /// a few at a time, the way she filled the coupled dragon carriages with Lamias.
    /// </summary>
    public class Hediff_LamiaInsight : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || !pawn.IsHashIntervalTick(900, delta)) return;
            Hediff_Undead u = Undead.Of(pawn);
            if (u == null) return;
            Map map = pawn.Map;
            if (!map.mapPawns.AllPawnsSpawned.Any(o => o.HostileTo(pawn) && !o.Downed && o.Position.InHorDistOf(pawn.Position, 25f))) return;
            if (map.mapPawns.AllPawnsSpawned.Count(o => Undead.Of(o)?.soul == u.soul) >= 5) return;
            Arc8.Copy(pawn, map, null);
        }
    }

    /// <summary>Vollachia hates wolfpeople and molepeople, because of the woman Iris and her betrayal four hundred years ago.</summary>
    public class ThoughtWorker_VollachianWolfScorn : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!RZMod.Settings.nations || !p.RaceProps.Humanlike || !other.RaceProps.Humanlike) return false;
            if (NationDefs.Of(p) != Nation.Vollachia || RZ_DemiDefOf.RZ_Beast_Wolf == null) return false;
            return other.genes?.HasActiveGene(RZ_DemiDefOf.RZ_Beast_Wolf) == true;
        }
    }
}
