using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // True dragons: Volcanica, the Divine Dragon, and Mezoreia, the Cloud Dragon. Both are dragonhusks: what's left is
    // mostly instinct, and they only defend themselves. A dragon is guarded twice over:
    //  - its scales stop physical blows, and grow denser the longer it lives (Volcanica's are harder than diamond);
    //  - its halo stops magic (Volcanica's shrugged off Roswaal's fivefold spell).
    // Only when both are broken is its Heart Stone exposed, and only then can it really be hurt. Reid's sword, drawn,
    // cuts straight through both; so does Reinhard; a dragonkin past their third shackle pierces the scales.
    // A dragon's last heartbeat leaves its blood: blood that heals anything. Drunk raw, it usually kills, but now
    // and then it makes an "immortal knight".
    // Flying dragons are lesser dragons: big, fast, rideable if you can win one over.

    [DefOf]
    public static class RZ_DragonDefOf
    {
        public static HediffDef RZ_DragonHide;
        public static HediffDef RZ_DragonMist;
        public static HediffDef RZ_HeavensWrath;
        public static HediffDef RZ_ImmortalKnight;
        public static HediffDef RZ_DragonBloodOverload;
        public static HediffDef RZ_Possessing;
        public static HediffDef RZ_DragonkinBody;
        public static HediffDef RZ_Shackles;
        public static HediffDef RZ_LightningMantle;
        public static HediffDef RZ_BodyHeat;
        public static HediffDef RZ_FlockBound;
        public static DamageDef RZ_DragonBreath;
        public static DamageDef RZ_DragonLightning;
        public static DamageDef RZ_SpaceRupture;
        public static ThingDef RZ_Volcanica;
        public static HediffDef RZ_HuskStrain;
        public static ThingDef RZ_Mezoreia;
        public static ThingDef RZ_FlyingDragon;
        public static ThingDef RZ_FlyingDragonBound;
        public static ThingDef RZ_DragonsBlood;
        public static ThingDef RZ_RawDragonBlood;
        public static ThingDef RZ_FlyingWingedBlade;
        public static ThingDef RZ_Proj_WingedBladeReturn;
        public static GeneDef RZ_Dragonkin;
        public static GeneDef RZ_Lineage_Divine;
        public static GeneDef RZ_Lineage_Cloud;
        static RZ_DragonDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DragonDefOf));
    }

    [DefOf]
    public static class RZ_DragonKindDefOf
    {
        public static PawnKindDef RZ_Volcanica;
        public static PawnKindDef RZ_Mezoreia;
        public static PawnKindDef RZ_FlyingDragon;
        public static PawnKindDef RZ_FlyingDragonBound;
        static RZ_DragonKindDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_DragonKindDefOf));
    }

    public enum DragonArt { Breath, MistBreath, Shockwave, WingBlades, Purify, RuptureSpace, Heavens, Gale, TailSweep, EarthFists, BreathVolley, CloudFunnel }

    /// <summary>On a dragon race: what kind of dragon it is and what it can do.</summary>
    public class DragonExt : DefModExtension
    {
        public bool trueDragon = true;
        public bool blight;   // a Blight Dragon: never a peaceful visitor, only comes to destroy
        public string uniqueName;
        public float scalePool = 600f, haloPool = 600f;
        public float scaleBlock = 0.9f, haloBlock = 0.9f;
        public float regenPerDay = 1f;
        public float age = 500f;
        public string texPath;
        public float drawSize = 6f;
        public bool hover;
        public float lift = 0.45f;
        public Color breath = Color.white;
        public float breathDamage = 60f, breathWidth = 1.2f, breathRange = 30f;
        public List<DragonArt> arts = new List<DragonArt>();
    }

    public static class Dragons
    {
        public static readonly Color Scale = new Color(1f, 0.85f, 0.45f);
        public static readonly Color HaloCol = new Color(0.75f, 1f, 0.92f);
        public static readonly Color Heart = new Color(1f, 0.3f, 0.2f);

        public static DragonExt Ext(ThingDef d) => d?.GetModExtension<DragonExt>();
        public static bool IsTrueDragon(Pawn p) => Ext(p?.def)?.trueDragon == true;
        public static bool IsLesserDragon(Pawn p) => p?.def != null && (p.def == RZ_DragonDefOf.RZ_FlyingDragon || p.def == RZ_DragonDefOf.RZ_FlyingDragonBound || p.def.defName.StartsWith("RZ_EarthDragon"));

        public static Hediff_DragonHide HideOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_DragonHide>();

        /// <summary>What a dragon (or a dragonkin wearing one) breathes and how hard: the possessed husk's, or its own.</summary>
        public static DragonExt ArtsOf(Pawn p)
        {
            Hediff_Possessing h = Possession.Of(p);
            return h != null ? Ext(h.dragon) : Ext(p?.def);
        }

        public static PawnKindDef KindOf(ThingDef race) => DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(k => k.race == race);

        // ───────────────────────── Damage ─────────────────────────

        /// <summary>Damage hook: scales and halo soak what they can; once both are gone, the Heart Stone takes it all.</summary>
        public static void Hide(Pawn victim, ref DamageInfo dinfo, bool cutsAnything)
        {
            if (!RZMod.Settings.dragons || dinfo.Def == null || dinfo.Amount <= 0f) return;
            Hediff_DragonHide h = HideOf(victim);
            if (h == null) return;
            if (cutsAnything)
            {
                if (victim.Spawned && Rand.Chance(0.4f)) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_CutThrough".Translate(), Heart, 1.8f);
                return;
            }
            // The inverse scale: the white scar under the jaw where Reid once cut. A blow up close can find it, and then
            // nothing protects the dragon, and it goes mad trying to kill whoever touched it.
            if (Ext(victim.def)?.trueDragon == true && dinfo.Instigator is Pawn att && att.Position.InHorDistOf(victim.Position, 3f) && !dinfo.Def.isRanged
                && Rand.Chance(Dragonkin.Is(att) ? 0.2f : 0.06f))
            {
                dinfo.SetIgnoreArmor(true);
                dinfo.SetAmount(dinfo.Amount * 2f);
                if (victim.Spawned)
                {
                    MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_InverseScale".Translate(), Heart, 3f);
                    if (!victim.InMentalState) victim.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, null, true);
                }
                return;
            }
            h.OnHit(ref dinfo);
        }

        // ───────────────────────── Husks ─────────────────────────

        public static bool Slain(ThingDef race) => DragonWorld.Of?.slain.Contains(race) == true;

        /// <summary>The one dragon of this race, wherever it is: on a map, or above the clouds. Made the first time it's needed.</summary>
        public static Pawn Husk(ThingDef race, bool create)
        {
            if (race == null || Slain(race)) return null;
            foreach (Map m in Find.Maps)
            {
                Pawn on = m.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.def == race && !p.Dead);
                if (on != null) return on;
            }
            Pawn held = Find.WorldPawns.AllPawnsAlive.FirstOrDefault(p => p.def == race);
            if (held != null) return held;
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                Hediff_Possessing pos = Possession.Of(p);
                if (pos?.husk != null && pos.husk.def == race) return pos.husk;
            }
            if (!create) return null;
            PawnKindDef kind = KindOf(race);
            if (kind == null) return null;
            Pawn d = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, forceGenerateNewPawn: true));
            Prepare(d);
            Find.WorldPawns.PassToWorld(d, PawnDiscardDecideMode.KeepForever);
            return d;
        }

        public static bool InUse(Pawn husk) =>
            husk != null && PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.Any(p => Possession.Of(p)?.husk == husk);

        /// <summary>Name, age (Volcanica's past a thousand years) and hide.</summary>
        public static void Prepare(Pawn d)
        {
            DragonExt e = Ext(d.def);
            if (e == null) return;
            if (!e.uniqueName.NullOrEmpty() && d.Name == null) d.Name = new NameSingle(e.uniqueName);
            if (e.trueDragon)
            {
                long want = (long)(e.age * GenDate.TicksPerYear);
                if (d.ageTracker.AgeBiologicalTicks < want) { d.ageTracker.AgeBiologicalTicks = want; d.ageTracker.AgeChronologicalTicks = want; }
                if (HideOf(d) == null) d.health.AddHediff(RZ_DragonDefOf.RZ_DragonHide);
            }
        }

        public static void Arrive(Pawn d, Map map, IntVec3 at)
        {
            if (Find.WorldPawns.Contains(d)) Find.WorldPawns.RemovePawn(d);
            GenSpawn.Spawn(d, at, map, Rot4.South);
            if (FxManager.On)
            {
                Color c = Ext(d.def)?.breath ?? Color.white;
                FxManager.Add(map, new FxWaves { at = d.DrawPos, col = c, radius = 5f, count = 3 });
                FxManager.Add(map, new FxMist { at = d.DrawPos, radius = 3.5f, col = new Color(0.9f, 0.92f, 0.96f, 0.5f), puffs = 18 });
            }
            FxManager.Shake(2f);
        }

        /// <summary>It takes wing and goes back above the clouds.</summary>
        public static void FlyAway(Pawn d)
        {
            if (d == null || !d.Spawned) return;
            Map map = d.Map;
            if (FxManager.On)
            {
                FxManager.Add(map, new FxWaves { at = d.DrawPos, col = new Color(0.9f, 0.95f, 1f), radius = 4.5f, count = 2 });
                FxManager.Add(map, new FxMist { at = d.DrawPos, radius = 3f, col = new Color(0.9f, 0.92f, 0.96f, 0.45f), puffs = 14 });
            }
            Gift(d);
            d.mindState?.mentalStateHandler?.Reset();
            d.jobs?.StopAll();
            if (d.Faction == null) Messages.Message("RZ_DragonLeaves".Translate(d.Named("PAWN")), new TargetInfo(d.Position, map), MessageTypeDefOf.NeutralEvent, false);
            if (IsTrueDragon(d)) { d.DeSpawn(); Find.WorldPawns.PassToWorld(d, PawnDiscardDecideMode.KeepForever); }
            else d.Destroy();
        }

        /// <summary>
        /// Volcanica, left in peace, leaves what it once left the royal family of Lugunica: the Dragon History Stone,
        /// and a Dragon Jewel. Once.
        /// </summary>
        private static void Gift(Pawn d)
        {
            DragonWorld w = DragonWorld.Of;
            if (w == null || w.stoneGiven || d.def != RZ_DragonDefOf.RZ_Volcanica || d.Faction != null || d.InAggroMentalState) return;
            Hediff_DragonHide h = HideOf(d);
            if (h != null && (h.ScaleFrac < 0.95f || h.HaloFrac < 0.95f)) return;
            ThingDef stone = RZ_MiscGearDefOf.RZ_DragonHistoryStone;
            if (stone == null) return;
            w.stoneGiven = true;
            Map map = d.Map;
            Thing s = MinifyUtility.MakeMinified(ThingMaker.MakeThing(stone));
            GenPlace.TryPlaceThing(s, d.Position, map, ThingPlaceMode.Near);
            if (RZ_MiscGearDefOf.RZ_DragonJewel != null) GenPlace.TryPlaceThing(ThingMaker.MakeThing(RZ_MiscGearDefOf.RZ_DragonJewel), d.Position, map, ThingPlaceMode.Near);
            Find.LetterStack.ReceiveLetter("RZ_VolcanicaGiftLabel".Translate(), "RZ_VolcanicaGift".Translate(d.Named("PAWN")), LetterDefOf.PositiveEvent, s);
        }

        public static void OnDeath(Pawn p)
        {
            Possession.Of(p)?.Release(false);
            if (!IsTrueDragon(p)) { Dragonkin.OnDeath(p); return; }
            DragonWorld.Of?.slain.AddDistinct(p.def);
            if (p.MapHeld != null && RZ_DragonDefOf.RZ_DragonsBlood != null)
            {
                // Siphoned from the final heartbeat: the only blood that heals anything.
                Thing b = ThingMaker.MakeThing(RZ_DragonDefOf.RZ_DragonsBlood);
                b.stackCount = 2;
                GenPlace.TryPlaceThing(b, p.PositionHeld, p.MapHeld, ThingPlaceMode.Near);
                if (FxManager.On) FxManager.Add(p.MapHeld, new FxWaves { at = p.PositionHeld.ToVector3Shifted(), col = Heart, radius = 6f, count = 4 });
            }
            Find.LetterStack.ReceiveLetter("RZ_DragonSlainLabel".Translate(p.LabelShortCap), "RZ_DragonSlain".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, new TargetInfo(p.PositionHeld, p.MapHeld));
        }

        // ───────────────────────── Drawing ─────────────────────────

        public static bool Form(Pawn p, out Graphic g, out float lift)
        {
            g = null; lift = 0f;
            if (p == null || p.Dead) return false;
            Hediff_Possessing pos = Possession.Of(p);
            DragonExt e;
            if (pos != null)
            {
                e = Ext(pos.dragon);
                if (e == null) return false;
                g = pos.Graphic;
                lift = (e.hover ? e.lift : 0.3f) + Bob(p, 0.07f);
                return true;
            }
            e = Ext(p.def);
            if (e == null || !e.hover || p.Downed) return false;
            g = p.ageTracker?.CurKindLifeStage?.bodyGraphicData?.Graphic;
            if (g == null) return false;
            lift = e.lift + Bob(p, 0.08f);
            return true;
        }

        private static float Bob(Pawn p, float amp) => amp * Mathf.Sin((Find.TickManager.TicksGame + p.thingIDNumber * 37) / 38f);
    }

    public class DragonWorld : WorldComponent
    {
        public List<ThingDef> slain = new List<ThingDef>();
        public List<ThingDef> orphaned = new List<ThingDef>();
        public bool stoneGiven;

        public DragonWorld(World world) : base(world) { }

        public static DragonWorld Of => Find.World?.GetComponent<DragonWorld>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref slain, "slain", LookMode.Def);
            Scribe_Collections.Look(ref orphaned, "orphaned", LookMode.Def);
            Scribe_Values.Look(ref stoneGiven, "stoneGiven");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                slain ??= new List<ThingDef>(); slain.RemoveAll(d => d == null);
                orphaned ??= new List<ThingDef>(); orphaned.RemoveAll(d => d == null);
            }
        }
    }

    // ───────────────────────── Scales, halo, Heart Stone ─────────────────────────

    public class Hediff_DragonHide : HediffWithComps
    {
        public ThingDef source;              // a dragonkin wearing a husk: the husk's race
        public float scales = -1f, halo = -1f;
        public int exposedUntil = -1;
        private int lastGlance;

        private static readonly DragonExt Fallback = new DragonExt();
        public DragonExt Ext => Dragons.Ext(source ?? pawn.def) ?? Fallback;

        /// <summary>The longer a dragon lives, the more mana it holds and the denser its scales and halo.</summary>
        public float Density
        {
            get
            {
                float age = source != null ? Ext.age : Mathf.Max(1f, pawn.ageTracker?.AgeBiologicalYearsFloat ?? Ext.age);
                return Mathf.Clamp(0.55f + Mathf.Log10(1f + age) / 6.7f, 0.6f, 1.15f);
            }
        }

        public float ScaleMax => Ext.scalePool * Density;
        public float HaloMax => Ext.haloPool * Density;
        public bool Exposed => Find.TickManager.TicksGame < exposedUntil;
        public float ScaleFrac => ScaleMax > 0f ? Mathf.Clamp01(scales / ScaleMax) : 0f;
        public float HaloFrac => HaloMax > 0f ? Mathf.Clamp01(halo / HaloMax) : 0f;

        private float Block(bool magic)
        {
            float b = magic ? Ext.haloBlock : Ext.scaleBlock;
            return Mathf.Clamp(1f - (1f - b) / Density, 0f, 0.985f);
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (scales < 0f) scales = ScaleMax;
            if (halo < 0f) halo = HaloMax;
        }

        public override string LabelInBrackets => Exposed
            ? "RZ_HeartStoneExposed".Translate().ToString()
            : "RZ_HideState".Translate(ScaleFrac.ToStringPercent(), HaloFrac.ToStringPercent()).ToString();

        public override string TipStringExtra
        {
            get
            {
                string s = base.TipStringExtra;
                s += "\n" + "RZ_HideTip".Translate(Block(false).ToStringPercent(), Block(true).ToStringPercent());
                return s;
            }
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (exposedUntil > 0 && now >= exposedUntil)
            {
                // The scales and the halo knit back over the Heart Stone.
                exposedUntil = -1;
                scales = Mathf.Max(scales, ScaleMax * 0.35f);
                halo = Mathf.Max(halo, HaloMax * 0.35f);
                if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_HideRegrown".Translate(), Dragons.Scale, 2.5f);
                return;
            }
            if (Exposed) return;
            float r = Ext.regenPerDay * 250f / 60000f;
            scales = Mathf.Min(ScaleMax, scales + ScaleMax * r);
            halo = Mathf.Min(HaloMax, halo + HaloMax * r);
            // A true dragon's body is mana: wounds close on their own while the Heart Stone is covered.
            if (source == null)
            {
                Hediff_Injury inj = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault(i => !i.IsPermanent());
                inj?.Heal(3f);
            }
        }

        public void OnHit(ref DamageInfo d)
        {
            Pawn by = d.Instigator as Pawn;
            bool magic = d.Def.HasModExtension<MagicDamage>();
            int now = Find.TickManager.TicksGame;
            if (Exposed)
            {
                d.SetAmount(d.Amount * 1.5f);
                if (pawn.Spawned && FxManager.On && now - lastGlance > 20) { lastGlance = now; FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = Dragons.Heart, radius = 0.8f, sparks = 10 }); }
                return;
            }
            // Past the third shackle, a dragonkin's blow goes through the reverse scale.
            if (!magic && Dragonkin.PiercesScales(by))
            {
                if (scales > 0f)
                {
                    scales -= d.Amount * 2f;
                    if (pawn.Spawned && Rand.Chance(0.35f)) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_ReverseScale".Translate(), Dragons.Scale, 1.8f);
                    if (scales <= 0f) Broke(false);
                }
                return;
            }
            float pool = magic ? halo : scales;
            if (pool <= 0f) return;   // that guard is down: the blow lands in full
            pool -= d.Amount * (1f + Mathf.Max(0f, d.ArmorPenetrationInt));
            d.SetAmount(d.Amount * (1f - Block(magic)));
            if (pawn.Spawned && FxManager.On && now - lastGlance > 12)
            {
                lastGlance = now;
                Vector3 at = pawn.DrawPos + (by != null ? (by.DrawPos - pawn.DrawPos).normalized * 0.8f : Vector3.zero);
                if (magic) FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = Dragons.HaloCol, radius = 1.6f, count = 1 });
                else FxManager.Add(pawn.Map, new FxBurst { at = at, col = Dragons.Scale, radius = 0.35f, sparks = 6, smoke = new Color(0, 0, 0, 0) });
            }
            if (magic) halo = Mathf.Max(0f, pool); else scales = Mathf.Max(0f, pool);
            if (pool <= 0f) Broke(magic);
        }

        private void Broke(bool magic)
        {
            if (pawn.Spawned)
            {
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, (magic ? "RZ_HaloBroken" : "RZ_ScalesBroken").Translate(), magic ? Dragons.HaloCol : Dragons.Scale, 3f);
                if (FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = pawn.DrawPos, col = magic ? Dragons.HaloCol : Dragons.Scale, radius = 1.6f, sparks = 22 });
                FxManager.Shake(1.5f);
            }
            if (scales <= 0f && halo <= 0f) Expose();
        }

        private void Expose()
        {
            exposedUntil = Find.TickManager.TicksGame + 1800;
            if (!pawn.Spawned) return;
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_HeartStoneExposed".Translate(), Dragons.Heart, 4f);
            Messages.Message("RZ_HeartStoneMsg".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.ThreatSmall, false);
            if (FxManager.On) FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = Dragons.Heart, radius = 4f, count = 3 });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref source, "source");
            Scribe_Values.Look(ref scales, "scales", -1f);
            Scribe_Values.Look(ref halo, "halo", -1f);
            Scribe_Values.Look(ref exposedUntil, "exposedUntil", -1);
        }
    }

    // ───────────────────────── The husk's instinct ─────────────────────────

    public class CompProperties_Dragon : CompProperties
    {
        public CompProperties_Dragon() => compClass = typeof(CompDragon);
    }

    /// <summary>
    /// A husk only defends itself, so it does nothing until it's attacked (or someone else's will is driving it).
    /// Then it charges a breath (the glow at its mouth and a faint line on the ground give it away) and lets go.
    /// </summary>
    public class CompDragon : ThingComp
    {
        public int leaveAt = -1;
        private int charging = -1;
        private DragonArt chargingArt;
        private LocalTargetInfo chargeTarget = LocalTargetInfo.Invalid;
        private Dictionary<DragonArt, int> ready = new Dictionary<DragonArt, int>();
        private List<DragonArt> tmpK; private List<int> tmpV;

        private Pawn P => parent as Pawn;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad && P != null) Dragons.Prepare(P);
        }

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            Pawn d = P;
            if (d == null || !d.Spawned || d.Dead || !d.IsHashIntervalTick(15, delta)) return;
            if (d.Downed) { charging = -1; return; }
            int now = Find.TickManager.TicksGame;
            if (charging >= 0)
            {
                charging -= 15;
                if (charging <= 0)
                {
                    charging = -1;
                    if (chargeTarget.IsValid) DragonArts.Fire(d, chargingArt, chargeTarget, Watchtower.ArtPower(d));
                }
                return;
            }
            if (leaveAt > 0 && now >= leaveAt && !d.InAggroMentalState) { Dragons.FlyAway(d); return; }
            if (!RZMod.Settings.dragons || !d.IsHashIntervalTick(60, delta)) return;
            if (!d.InAggroMentalState && (d.Faction == null || d.Faction == Faction.OfPlayerSilentFail) && !Watchtower.Summoned(d)) return;
            DragonExt e = Dragons.Ext(d.def);
            if (e == null || e.arts.Count == 0) return;
            Pawn foe = GenRadial.RadialDistinctThingsAround(d.Position, d.Map, e.breathRange, true).OfType<Pawn>()
                .Where(p => p != d && !p.Dead && !p.Downed && d.HostileTo(p) && !Dragons.IsTrueDragon(p) && !(d.def == RZ_DragonDefOf.RZ_Volcanica && MiscGear.Covenant(p)) && GenSight.LineOfSight(d.Position, p.Position, d.Map))
                .OrderBy(p => p.Position.DistanceToSquared(d.Position)).FirstOrDefault();
            if (foe == null) return;
            foreach (DragonArt a in e.arts.InRandomOrder())
            {
                if (ready.TryGetValue(a, out int t) && now < t) continue;
                if (Watchtower.ExaminerForbids(d, a)) continue;
                if (!DragonArts.AIWants(d, a, foe, out LocalTargetInfo target)) continue;
                ready[a] = now + DragonArts.Cooldown(a);
                Charge(d, a, target);
                return;
            }
        }

        private void Charge(Pawn d, DragonArt a, LocalTargetInfo target)
        {
            chargingArt = a;
            chargeTarget = target;
            charging = a == DragonArt.Breath ? 90 : 45;
            d.rotationTracker?.FaceCell(target.Cell);
            if (!FxManager.On) return;
            Color c = Dragons.Ext(d.def)?.breath ?? Color.white;
            FxManager.Add(d.Map, new FxSigil { at = FxAnchor.Of(d), radius = 1.4f, col = c, life = charging / 60f + 0.2f });
            if (a == DragonArt.Breath)
                FxManager.Add(d.Map, new FxBeam { from = d.DrawPos, to = target.CenterVector3, col = FxMath.A(c, 0.35f), width = 0.06f, life = charging / 60f, impact = false });
        }

        public override string CompInspectStringExtra()
        {
            if (leaveAt > 0 && P?.Faction == null) return "RZ_DragonStaying".Translate((leaveAt - Find.TickManager.TicksGame).ToStringTicksToPeriod());
            return null;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref leaveAt, "leaveAt", -1);
            Scribe_Collections.Look(ref ready, "ready", LookMode.Value, LookMode.Value, ref tmpK, ref tmpV);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) ready ??= new Dictionary<DragonArt, int>();
        }
    }

    // ───────────────────────── Breath and the rest ─────────────────────────

    public static class DragonArts
    {
        private static readonly HashSet<Thing> hit = new HashSet<Thing>();

        public static int Cooldown(DragonArt a)
        {
            switch (a)
            {
                case DragonArt.Breath: return 720;
                case DragonArt.MistBreath: return 1800;
                case DragonArt.Shockwave: return 2400;
                case DragonArt.WingBlades: return 900;
                case DragonArt.Purify: return 4000;
                case DragonArt.RuptureSpace: return 1500;
                case DragonArt.Heavens: return 8000;
                case DragonArt.TailSweep: return 600;
                case DragonArt.EarthFists: return 2000;
                case DragonArt.BreathVolley: return 1500;
                case DragonArt.CloudFunnel: return 40000;
                default: return 900;
            }
        }

        public static bool AIWants(Pawn d, DragonArt a, Pawn foe, out LocalTargetInfo target)
        {
            target = foe;
            float dist = d.Position.DistanceTo(foe.Position);
            Map map = d.Map;
            switch (a)
            {
                case DragonArt.Breath: return dist >= 3f;
                case DragonArt.MistBreath: return dist <= 12f && Cone(d, foe.Position, 12f, 70f).Count(p => d.HostileTo(p)) >= 2;
                case DragonArt.Shockwave: return dist <= 20f && GenRadial.RadialDistinctThingsAround(foe.Position, map, 4f, true).OfType<Pawn>().Count(p => d.HostileTo(p)) >= 3;
                case DragonArt.WingBlades: return dist <= 9f;
                case DragonArt.Gale: return dist <= 5f;
                case DragonArt.TailSweep: return dist <= 3.5f;
                case DragonArt.CloudFunnel: return map.mapPawns.AllPawnsSpawned.Count(p => d.HostileTo(p) && !p.Downed && p.Position.InHorDistOf(foe.Position, 10f)) >= 5;
                case DragonArt.EarthFists: return dist <= 18f;
                case DragonArt.BreathVolley: return dist >= 4f && map.mapPawns.AllPawnsSpawned.Count(p => d.HostileTo(p) && !p.Downed && p.Position.InHorDistOf(d.Position, 25f)) >= 2;
                case DragonArt.RuptureSpace: return dist <= 22f;
                case DragonArt.Heavens: return map.mapPawns.AllPawnsSpawned.Count(p => d.HostileTo(p) && !p.Downed && p.Position.InHorDistOf(d.Position, 30f)) >= 3;
                case DragonArt.Purify:
                    target = d;
                    Hediff_DragonHide h = Dragons.HideOf(d);
                    return Witchbeasts.Health(d) < 0.6f || (h != null && h.ScaleFrac < 0.3f);
            }
            return false;
        }

        public static void Fire(Pawn c, DragonArt a, LocalTargetInfo t, float power = 1f)
        {
            Map map = c.Map;
            if (map == null || !c.Spawned) return;
            DragonExt e = Dragons.ArtsOf(c) ?? new DragonExt();
            switch (a)
            {
                case DragonArt.Breath: Breath(c, t.Cell, e.breath, e.breathDamage * power, e.breathWidth, e.breathRange); break;
                case DragonArt.MistBreath: Mist(c, t.Cell); break;
                case DragonArt.Shockwave: Shockwave(c, t.Cell, power); break;
                case DragonArt.WingBlades: WingBlades(c, t.Cell, power); break;
                case DragonArt.Purify: Purify(c); break;
                case DragonArt.RuptureSpace: Rupture(c, t.Cell, power); break;
                case DragonArt.Heavens: Storm(c); break;
                case DragonArt.Gale: Gale(c, t.Cell); break;
                case DragonArt.TailSweep: TailSweep(c, power); break;
                case DragonArt.CloudFunnel: CloudFunnel(c, t.Cell, power); break;
                case DragonArt.EarthFists: EarthFists(c, t.Cell, power); break;
                case DragonArt.BreathVolley:
                    // Mezoreia's way: not one great breath but several weaker ones, one after another, at whoever's about.
                    var foes = c.Map.mapPawns.AllPawnsSpawned.Where(p => c.HostileTo(p) && !p.Downed && p.Position.InHorDistOf(c.Position, 25f)).InRandomOrder().Take(3).ToList();
                    if (foes.Count == 0) foes.Add(t.Pawn);
                    for (int k = 0; k < foes.Count; k++)
                    {
                        Pawn f = foes[k];
                        if (f == null) continue;
                        IntVec3 cell = f.Position;
                        WitchFactorComponent.Instance?.After(k * 20 + 1, () => { if (c.Spawned && !c.Dead) Breath(c, cell, e.breath, e.breathDamage * 0.45f * power, e.breathWidth * 0.6f, e.breathRange); });
                    }
                    break;
            }
        }

        /// <summary>Cells along a line, so many cells either side.</summary>
        private static IEnumerable<Thing> Line(Map map, Vector3 a, Vector3 dir, float range, float width)
        {
            hit.Clear();
            var res = new List<Thing>();
            for (float s = 1f; s <= range; s += 0.5f)
            {
                IntVec3 mid = (a + dir * s).ToIntVec3();
                if (!mid.InBounds(map)) break;
                foreach (IntVec3 c in GenRadial.RadialCellsAround(mid, width, true))
                {
                    if (!c.InBounds(map)) continue;
                    List<Thing> things = c.GetThingList(map);
                    for (int i = 0; i < things.Count; i++)
                        if ((things[i] is Pawn || things[i] is Building) && hit.Add(things[i])) res.Add(things[i]);
                }
            }
            return res;
        }

        public static List<Pawn> Cone(Pawn c, IntVec3 target, float range, float angle)
        {
            Vector3 dir = FxMath.Flat(target.ToVector3Shifted() - c.DrawPos).normalized;
            return GenRadial.RadialDistinctThingsAround(c.Position, c.Map, range, true).OfType<Pawn>()
                .Where(p => p != c && !p.Dead && Vector3.Angle(dir, FxMath.Flat(p.DrawPos - c.DrawPos)) <= angle * 0.5f).ToList();
        }

        /// <summary>Dragon's breath: not magic, just a torrent of mana. Whatever it touches is gone.</summary>
        public static void Breath(Pawn c, IntVec3 target, Color col, float dmg, float width, float range)
        {
            Map map = c.Map;
            Vector3 a = c.DrawPos;
            Vector3 dir = FxMath.Flat(target.ToVector3Shifted() - a);
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            float angle = Vector3.SignedAngle(Vector3.forward, dir, Vector3.up);
            foreach (Thing th in Line(map, a, dir, range, width).ToList())
            {
                if (th == c || th.Destroyed) continue;
                if (th is Pawn p) p.TakeDamage(new DamageInfo(RZ_DragonDefOf.RZ_DragonBreath, dmg, 1.2f, angle, c));
                else th.TakeDamage(new DamageInfo(RZ_DragonDefOf.RZ_DragonBreath, dmg * 3f, 2f, angle, c));
            }
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_ShaulaBeam, c);
            if (!FxManager.On) return;
            Vector3 end = a + dir * range;
            FxManager.Add(map, new FxBeam { from = a, to = end, col = col, width = 0.45f * width + 0.35f, life = 0.9f, impact = false });
            FxManager.Add(map, new FxBeam { from = a, to = end, col = Color.white, width = 0.18f * width + 0.1f, life = 0.7f, impact = false });
            FxManager.Add(map, new FxBurst { at = a + dir * 1.2f, col = col, radius = 1f, sparks = 14 });
            FxManager.Shake(3f);
        }

        /// <summary>Watery mist that freezes and blinds whoever it rolls over.</summary>
        public static void Mist(Pawn c, IntVec3 target)
        {
            Map map = c.Map;
            foreach (Pawn p in Cone(c, target, 12f, 70f))
            {
                if (!p.HostileTo(c) && p.Faction != null) continue;
                p.TakeDamage(new DamageInfo(DamageDefOf.Frostbite, 7f, 0f, -1f, c));
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_DragonMist) ?? p.health.AddHediff(RZ_DragonDefOf.RZ_DragonMist);
                HediffComp_Disappears dis = h.TryGetComp<HediffComp_Disappears>();
                if (dis != null) dis.ticksToDisappear = Mathf.Max(dis.ticksToDisappear, 900);
            }
            Vector3 dir = FxMath.Flat(target.ToVector3Shifted() - c.DrawPos).normalized;
            for (int k = 2; k <= 10; k += 3)
            {
                IntVec3 cell = (c.DrawPos + dir * k).ToIntVec3();
                if (cell.InBounds(map)) GasUtility.AddGas(cell, map, GasType.BlindSmoke, 1.5f + k * 0.25f);
                if (FxManager.On) FxManager.Add(map, new FxMist { at = c.DrawPos + dir * k, radius = 1.2f + k * 0.25f, col = new Color(0.82f, 0.92f, 1f, 0.6f), delay = k * 0.03f });
            }
        }

        /// <summary>Fire and water at once: they meet and blow apart.</summary>
        public static void Shockwave(Pawn c, IntVec3 at, float power)
        {
            Map map = c.Map;
            GenExplosion.DoExplosion(at, map, 5.9f, DamageDefOf.Bomb, c, Mathf.RoundToInt(55 * power));
            if (!FxManager.On) return;
            Vector3 v = at.ToVector3Shifted();
            FxManager.Add(map, new FxBurst { at = v, col = new Color(1f, 0.55f, 0.2f), radius = 2.5f, sparks = 26 });
            FxManager.Add(map, new FxBurst { at = v, col = new Color(0.4f, 0.7f, 1f), radius = 2f, sparks = 20, delay = 0.08f });
            FxManager.Add(map, new FxWaves { at = v, col = new Color(0.95f, 0.95f, 1f), radius = 7f, count = 3 });
            FxManager.Add(map, new FxMist { at = v, radius = 4f, col = new Color(0.9f, 0.9f, 0.92f, 0.55f), puffs = 18 });
            FxManager.Shake(4f);
        }

        /// <summary>
        /// Mezoreia's last resort: every cloud in the sky pulled into one funnel of thunder over a spot. It takes ten seconds
        /// to gather; hurt the dragon badly enough in that time, or stun it, and the funnel comes apart.
        /// </summary>
        public static void CloudFunnel(Pawn c, IntVec3 at, float power)
        {
            Map map = c.Map;
            float healthAt = c.health.summaryHealth.SummaryHealthPercent;
            Messages.Message("RZ_CloudFunnelGathers".Translate(c.LabelShortCap), new TargetInfo(at, map), MessageTypeDefOf.ThreatBig, false);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = at.ToVector3Shifted(), col = new Color(0.6f, 0.62f, 0.75f), radius = 11f, count = 6 });
            WitchFactorComponent.Instance?.After(600, () =>
            {
                if (!Find.Maps.Contains(map) || c.Dead || !c.Spawned || c.Downed || c.stances?.stunner?.Stunned == true
                    || c.health.summaryHealth.SummaryHealthPercent < healthAt - 0.1f)
                {
                    Messages.Message("RZ_CloudFunnelBroken".Translate(c.LabelShortCap), new TargetInfo(at, map), MessageTypeDefOf.PositiveEvent, false);
                    return;
                }
                for (int k = 0; k < 16; k++)
                {
                    IntVec3 cell = k < 4 ? at : CellFinder.RandomClosewalkCellNear(at, map, 9);
                    WitchFactorComponent.Instance?.After(k * 8, () =>
                    {
                        if (!Find.Maps.Contains(map)) return;
                        map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningStrike(map, cell));
                        foreach (Pawn p in GenRadial.RadialDistinctThingsAround(cell, map, 2.2f, true).OfType<Pawn>().ToList())
                            if (p != c && !p.Dead && p.HostileTo(c)) p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 30f * power, 0.5f, -1f, c));
                    });
                }
                FxManager.Shake(6f);
            });
        }

        /// <summary>One swing of the tail: everything around the dragon is smashed and thrown down, and the ground splits.</summary>
        public static void TailSweep(Pawn c, float power)
        {
            Map map = c.Map;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, 3.9f, true).OfType<Pawn>().ToList())
            {
                if (p == c || p.Dead || !(p.HostileTo(c) || p.Faction == null && c.InAggroMentalState)) continue;
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 34f * power, 0.4f, -1f, c));
                if (!p.Dead) p.stances?.stunner?.StunFor(150, c, true, true, false);
            }
            if (!FxManager.On) return;
            FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.75f, 0.68f, 0.55f), radius = 4.5f, count = 2 });
            FxManager.Shake(2.5f);
        }

        /// <summary>Volcanica raises gigantic fists of stone and brings them down where it wants.</summary>
        public static void EarthFists(Pawn c, IntVec3 at, float power)
        {
            Map map = c.Map;
            for (int k = 0; k < 3; k++)
            {
                IntVec3 cell = k == 0 ? at : CellFinder.RandomClosewalkCellNear(at, map, 3);
                WitchFactorComponent.Instance?.After(k * 25 + 10, () =>
                {
                    if (!Find.Maps.Contains(map)) return;
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(cell, map, 1.9f, true).OfType<Pawn>().ToList())
                        if (p != c && !p.Dead && (p.HostileTo(c) || p.Faction == null && c.InAggroMentalState))
                            p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 40f * power, 0.5f, -1f, c));
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = cell.ToVector3Shifted(), col = new Color(0.62f, 0.55f, 0.45f), radius = 1.8f, sparks = 14 });
                    FxManager.Shake(2f);
                });
            }
        }

        /// <summary>A beat of the wings and blades of wind go out in a fan.</summary>
        public static void WingBlades(Pawn c, IntVec3 target, float power)
        {
            Map map = c.Map;
            Vector3 dir = FxMath.Flat(target.ToVector3Shifted() - c.DrawPos).normalized;
            foreach (Pawn p in Cone(c, target, 10f, 100f))
                if (p.HostileTo(c) || p.Faction == null && c.InAggroMentalState)
                    p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 26f * power, 0.5f, -1f, c));
            if (!FxManager.On) return;
            for (int k = -2; k <= 2; k++)
            {
                Vector3 d = FxMath.Rot(dir, k * 18f);
                FxManager.Add(map, new FxWindBlade { from = c.DrawPos, to = c.DrawPos + d * 10f, life = 0.35f, delay = Mathf.Abs(k) * 0.04f });
                FxManager.Add(map, new FxSlash { at = c.DrawPos + d * 2f, dir = d, radius = 1.6f, travel = 8f, col = new Color(0.85f, 0.95f, 1f), life = 0.45f, delay = Mathf.Abs(k) * 0.04f });
            }
        }

        /// <summary>Volcanica's mana purifies flame and closes wounds that would have killed.</summary>
        public static void Purify(Pawn c)
        {
            Map map = c.Map;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, 9.9f, true).OfType<Pawn>().ToList())
            {
                if (p.Dead || p.HostileTo(c)) continue;
                float left = p == c ? 80f : 40f;
                foreach (Hediff_Injury inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).OrderByDescending(i => i.Severity).ToList())
                {
                    if (left <= 0f) break;
                    float h = Mathf.Min(left, inj.Severity);
                    inj.Heal(h);
                    left -= h;
                }
            }
            foreach (Thing f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).Where(f => f.Position.InHorDistOf(c.Position, 9.9f)).ToList())
                f.Destroy();
            Hediff_DragonHide hide = Dragons.HideOf(c);
            if (hide != null && !hide.Exposed) hide.scales = Mathf.Min(hide.ScaleMax, hide.scales + hide.ScaleMax * 0.2f);
            if (!FxManager.On) return;
            FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(1f, 0.95f, 0.75f), radius = 9.9f, count = 3 });
            FxManager.Add(map, new FxAura { pawn = c, col = new Color(1f, 0.95f, 0.75f), size = 2f, life = 2f });
        }

        /// <summary>Space itself tears open; what's inside is crushed by the seam.</summary>
        public static void Rupture(Pawn c, IntVec3 at, float power)
        {
            Map map = c.Map;
            foreach (Thing th in GenRadial.RadialDistinctThingsAround(at, map, 2.9f, true).Where(x => x is Pawn || x is Building).ToList())
            {
                if (th == c || th.Destroyed) continue;
                th.TakeDamage(new DamageInfo(RZ_DragonDefOf.RZ_SpaceRupture, (th is Pawn ? 45f : 120f) * power, 2f, -1f, c));
            }
            if (!FxManager.On) return;
            Vector3 v = at.ToVector3Shifted();
            FxManager.Add(map, new FxQuakeCracks { at = v, radius = 3.2f, life = 1.2f });
            FxManager.Add(map, new FxSigil { at = v, radius = 2.4f, col = new Color(0.55f, 0.6f, 1f), life = 0.9f });
            FxManager.Add(map, new FxWaves { at = v, col = new Color(0.25f, 0.2f, 0.45f), radius = 3.5f, count = 2, shade = true });
            FxManager.Add(map, new FxBurst { at = v, col = new Color(0.6f, 0.65f, 1f), radius = 1.4f, sparks = 18, smoke = new Color(0.1f, 0.08f, 0.18f, 0.6f) });
            FxManager.Shake(2.5f);
        }

        /// <summary>Mezoreia bends the sky: a thunderstorm whose lightning finds its enemies.</summary>
        public static void Storm(Pawn c)
        {
            WeatherDef storm = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
            if (storm != null) c.Map.weatherManager.TransitionTo(storm);
            Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_DragonDefOf.RZ_HeavensWrath);
            if (h != null) c.health.RemoveHediff(h);
            c.health.AddHediff(RZ_DragonDefOf.RZ_HeavensWrath);
            if (FxManager.On) FxManager.Add(c.Map, new FxWaves { at = c.DrawPos, col = new Color(0.85f, 0.9f, 1f), radius = 12f, count = 2 });
        }

        public static void Weather(Pawn c, string defName)
        {
            WeatherDef w = DefDatabase<WeatherDef>.GetNamedSilentFail(defName);
            if (w != null) c.Map.weatherManager.TransitionTo(w);
            if (FxManager.On) FxManager.Add(c.Map, new FxWaves { at = c.DrawPos, col = new Color(0.85f, 0.9f, 1f), radius = 12f, count = 2 });
        }

        /// <summary>A gale off the wings: everyone in front is thrown back and left reeling.</summary>
        public static void Gale(Pawn c, IntVec3 target)
        {
            Map map = c.Map;
            foreach (Pawn p in Cone(c, target, 9f, 90f))
            {
                if (!p.HostileTo(c) && !c.InAggroMentalState) continue;
                SlothArts.Knockback(p, p.DrawPos - c.DrawPos, 4, c);
                if (!p.Dead) p.stances?.stunner?.StunFor(90, c, true, true, false);
            }
            if (!FxManager.On) return;
            Vector3 dir = FxMath.Flat(target.ToVector3Shifted() - c.DrawPos).normalized;
            for (int k = 1; k <= 3; k++)
                FxManager.Add(map, new FxMist { at = c.DrawPos + dir * k * 2.5f, radius = 1.5f + k * 0.5f, col = new Color(0.95f, 0.97f, 1f, 0.45f), delay = k * 0.06f });
            FxManager.Add(map, new FxSlash { at = c.DrawPos + dir, dir = dir, radius = 3f, arc = 100f, travel = 6f, col = new Color(0.95f, 0.97f, 1f), life = 0.5f });
        }
    }

    /// <summary>Mezoreia's storm: for a while its lightning picks out enemies one by one.</summary>
    public class Hediff_HeavensWrath : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(50, delta)) return;
            Pawn t = pawn.Map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && !p.Downed && pawn.HostileTo(p) && p.Position.InHorDistOf(pawn.Position, 32f) && !p.Position.Roofed(p.Map))
                .RandomElementWithFallback();
            if (t != null) pawn.Map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningStrike(pawn.Map, t.Position));
        }
    }

    public class CompProperties_DragonArt : CompProperties_AbilityEffect
    {
        public DragonArt art;
        public float power = 1f;
        public CompProperties_DragonArt() => compClass = typeof(CompAbilityEffect_DragonArt);
    }

    /// <summary>A dragon's art in a dragonkin's hands, while they're wearing the husk.</summary>
    public class CompAbilityEffect_DragonArt : CompAbilityEffect
    {
        public new CompProperties_DragonArt Props => (CompProperties_DragonArt)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == DragonArt.Shockwave) GenDraw.DrawRadiusRing(target.Cell, 5.9f);
            else if (Props.art == DragonArt.RuptureSpace) GenDraw.DrawRadiusRing(target.Cell, 2.9f);
            else if (Props.art == DragonArt.Purify) GenDraw.DrawRadiusRing(parent.pawn.Position, 9.9f);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (Props.art == DragonArt.Heavens && c.Faction == Faction.OfPlayerSilentFail)
            {
                // The player picks what the sky does.
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption("RZ_Heavens_Storm".Translate(), () => DragonArts.Storm(c)),
                    new FloatMenuOption("RZ_Heavens_Fog".Translate(), () => DragonArts.Weather(c, "Fog")),
                    new FloatMenuOption("RZ_Heavens_Rain".Translate(), () => DragonArts.Weather(c, "Rain")),
                    new FloatMenuOption("RZ_Heavens_Clear".Translate(), () => DragonArts.Weather(c, "Clear")),
                }));
                return;
            }
            DragonArts.Fire(c, Props.art, target, Props.power);
        }
    }

    // ───────────────────────── Dragon's blood ─────────────────────────

    /// <summary>Blood from a dragon's last heartbeat: it heals every wound and cures any ailment, and grows back what was lost.</summary>
    public class CompUseEffect_DragonsBlood : CompUseEffect
    {
        public override void DoEffect(Pawn p)
        {
            base.DoEffect(p);
            foreach (Hediff h in p.health.hediffSet.hediffs.ToList())
            {
                if (h is Hediff_Injury) { p.health.RemoveHediff(h); continue; }
                if (h.def.isBad && h.def.everCurableByItem && !(h is Hediff_MissingPart)) p.health.RemoveHediff(h);
            }
            foreach (Hediff_MissingPart m in p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().Where(x => x.Part.parent == null || !p.health.hediffSet.PartIsMissing(x.Part.parent)).ToList())
                if (p.health.hediffSet.hediffs.Contains(m)) p.health.RestorePart(m.Part);
            if (p.Spawned)
            {
                MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_DragonsBloodHealed".Translate(), Dragons.Heart, 3f);
                if (FxManager.On) FxManager.Add(p.Map, new FxAura { pawn = p, col = new Color(1f, 0.45f, 0.35f), size = 1.3f, life = 2.5f });
            }
        }
    }

    /// <summary>Raw dragon's blood, undiluted. Most die of it. A few come out the other side all but unkillable.</summary>
    public class CompUseEffect_RawDragonBlood : CompUseEffect
    {
        public override void DoEffect(Pawn p)
        {
            base.DoEffect(p);
            if (p.health.hediffSet.HasHediff(RZ_DragonDefOf.RZ_ImmortalKnight)) return;
            if (Rand.Chance(0.25f))
            {
                p.health.AddHediff(RZ_DragonDefOf.RZ_ImmortalKnight);
                Find.LetterStack.ReceiveLetter("RZ_ImmortalKnightLabel".Translate(), "RZ_ImmortalKnightText".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
            }
            else
            {
                p.health.AddHediff(RZ_DragonDefOf.RZ_DragonBloodOverload);
                Messages.Message("RZ_DragonBloodOverloadMsg".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NegativeHealthEvent, false);
            }
        }
    }

    // ───────────────────────── Arrivals ─────────────────────────

    public class DragonIncident : DefModExtension
    {
        public bool hostile;
    }

    /// <summary>A dragonhusk comes down from above the clouds. Leave it be and it leaves you be, and goes after a few days.</summary>
    public class IncidentWorker_DragonDescends : IncidentWorker
    {
        private bool Hostile => def.GetModExtension<DragonIncident>()?.hostile == true;

        private static IEnumerable<ThingDef> Candidates() =>
            DefDatabase<ThingDef>.AllDefsListForReading.Where(d => Dragons.Ext(d)?.trueDragon == true && Dragons.Ext(d)?.blight != true && !Dragons.Slain(d))
                .Where(d => { Pawn h = Dragons.Husk(d, false); return h == null || (!h.Spawned && !Dragons.InUse(h)); });

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (!RZMod.Settings.dragons || !(parms.target is Map map)) return false;
            return Candidates().Any() && RCellFinder.TryFindRandomPawnEntryCell(out _, map, 0f, true, null);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            ThingDef race = Candidates().RandomElementWithFallback();
            if (race == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0f, true, null)) return false;
            Pawn d = Dragons.Husk(race, true);
            if (d == null) return false;
            IntVec3 at = CellFinder.RandomClosewalkCellNear(edge, map, 8);
            Dragons.Arrive(d, map, at);
            RZSfx.Play("Roar", map, at.ToVector3Shifted(), 0.4f);
            CompDragon comp = d.TryGetComp<CompDragon>();
            bool orphan = DragonWorld.Of?.orphaned.Contains(race) == true;
            if (Hostile)
            {
                d.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                SendStandardLetter("RZ_DragonRampageLabel".Translate(d.LabelShortCap), "RZ_DragonRampage".Translate(d.Named("PAWN")), LetterDefOf.ThreatBig, parms, d);
            }
            else
            {
                if (comp != null) comp.leaveAt = Find.TickManager.TicksGame + Rand.RangeInclusive(2, 4) * GenDate.TicksPerDay;
                string text = "RZ_DragonDescends".Translate(d.Named("PAWN"));
                if (orphan) text += "\n\n" + "RZ_DragonOrphaned".Translate(d.Named("PAWN"));
                SendStandardLetter("RZ_DragonDescendsLabel".Translate(d.LabelShortCap), text, LetterDefOf.NeutralEvent, parms, d);
            }
            return true;
        }
    }

    /// <summary>Wild flying dragons, a flock of them, and something has set them off.</summary>
    public class IncidentWorker_FlyingDragons : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.dragons && parms.target is Map map && RZ_DragonKindDefOf.RZ_FlyingDragon != null && RCellFinder.TryFindRandomPawnEntryCell(out _, map, 0f, true, null);

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 edge, map, 0f, true, null)) return false;
            PawnKindDef k = RZ_DragonKindDefOf.RZ_FlyingDragon;
            int n = Mathf.Clamp(Mathf.RoundToInt(parms.points / Mathf.Max(1f, k.combatPower)), 2, 8);
            var list = new List<Pawn>();
            for (int i = 0; i < n; i++)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, null));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(edge, map, 6), map);
                p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                list.Add(p);
            }
            SendStandardLetter(def.letterLabel, def.letterText, LetterDefOf.ThreatBig, parms, new LookTargets(list));
            return true;
        }
    }

    // ───────────────────────── Ambient ─────────────────────────

    public static class DragonFx
    {
        /// <summary>
        /// A dragon's guard, shown on the dragon rather than in a panel: the halo above its head dims and breaks up as
        /// it's worn down, the scales glint gold while they hold, and a red glow beats in its chest when the Heart Stone shows.
        /// Hovering dragons cast a shadow on the ground beneath them.
        /// </summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (Dragons.Form(p, out _, out float lift) && lift > 0.2f)
                d.Sprite(FxMats.Shade, new Color(0f, 0f, 0f, 0.3f), p.DrawPos + new Vector3(0f, 0f, -0.35f), 2.2f + lift, 0f, -0.02f);
            Hediff_DragonHide h = Dragons.HideOf(p);
            if (h == null) return;
            DragonExt e = h.Ext;
            float size = Mathf.Max(1f, e.drawSize * (h.source != null ? 0.8f : 1f));
            Vector3 head = p.DrawPos + new Vector3(0f, 0f, size * 0.42f + lift);
            if (h.Exposed)
            {
                float beat = 0.5f + 0.5f * Mathf.Sin(clock * 9f);
                d.Sprite(FxMats.Glow, FxMath.A(Dragons.Heart, 0.45f + 0.4f * beat), p.DrawPos + new Vector3(0f, 0f, size * 0.12f + lift), 0.8f + 0.5f * beat, 0f, 0.006f);
                return;
            }
            float hf = h.HaloFrac;
            if (hf > 0.01f && !d.Light)
            {
                // The ring of the halo: as it wears down, it dims and gaps open in it.
                int segs = 7;
                for (int k = 0; k < segs; k++)
                {
                    if (k + 1 > Mathf.CeilToInt(hf * segs)) break;
                    Vector3 at = head + FxMath.Dir(k * 360f / segs + clock * 12f) * size * 0.11f;
                    d.Sprite(FxMats.Glow, FxMath.A(Dragons.HaloCol, 0.22f + 0.25f * hf), at, 0.35f, 0f, 0.005f);
                }
            }
            float sf = h.ScaleFrac;
            if (sf > 0.05f && !d.Light && Mathf.Repeat(clock * 0.7f + p.thingIDNumber * 0.13f, 1f) < 0.12f)
            {
                Vector3 at = p.DrawPos + new Vector3(FxMath.Noise(clock, p.thingIDNumber) * size * 0.25f, 0f, size * 0.1f + lift);
                d.Sprite(FxMats.Glow, FxMath.A(Dragons.Scale, 0.5f * sf), at, 0.25f, 0f, 0.006f);
            }
        }
    }
}
