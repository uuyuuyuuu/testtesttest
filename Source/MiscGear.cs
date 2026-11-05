using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Odds and ends from across the world:
    //  - Lugunica: Dragon Jewels (they shine for those fit to rule; Volcanica's covenant spares them) and the Dragon
    //    History Stone (Volcanica's lithograph, which foretells what's coming, exactly).
    //  - Vollachia: Stargazers, who get vaguer word from the stars (the Observers), who now and then grant a
    //    Divine Protection. Battle Craze Syndrome, the old engineered disease. Curse tools: the blood hatchet.
    //  - Mana goods: Warning Stones, bird mail, Costuul's magicreation heater and stove, a sonic magic crystal set in
    //    the throat, Groovy's magic knuckles and werewolf cloak.
    //  - Weapons: the Holy Sword Astrea, the Twin Swords Trias, Kurgan's demon cleavers, Onibami, sai, Gusteko's
    //    crossbow, Groovy's kusarigama and poison daggers, the Guiltywhip, a magic stone cannon, and Jiranme darts.

    [DefOf]
    public static class RZ_MiscGearDefOf
    {
        public static HediffDef RZ_JewelShining;
        public static HediffDef RZ_BattleCrazeFever;
        public static HediffDef RZ_BattleCraze;
        public static HediffDef RZ_GroovyPoison;
        public static HediffDef RZ_Jiranme;
        public static TraitDef RZ_Stargazer;
        public static ThingDef RZ_DragonJewel;
        public static ThingDef RZ_DragonHistoryStone;
        public static ThingDef RZ_BloodHatchet;
        public static ThingDef RZ_PoisonDagger;
        public static ThingDef RZ_JiranmeDart;
        public static ThingDef RZ_MagicStove;
        static RZ_MiscGearDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_MiscGearDefOf));
    }

    public static class MiscGear
    {
        public static readonly Color JewelRed = new Color(1f, 0.25f, 0.25f);

        // ───── Lugunica ─────

        public static bool WearsJewel(Pawn p)
        {
            List<Apparel> worn = p?.apparel?.WornApparel;
            if (worn == null || RZ_MiscGearDefOf.RZ_DragonJewel == null) return false;
            for (int i = 0; i < worn.Count; i++) if (worn[i].def == RZ_MiscGearDefOf.RZ_DragonJewel) return true;
            return false;
        }

        /// <summary>The jewel shines for someone fit to rule: a gift for people, a title, a Witch Factor or a protection.</summary>
        public static bool Candidate(Pawn p) =>
            (p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) >= 10
            || (p.royalty != null && p.royalty.AllTitlesForReading.Count > 0)
            || WitchFactorUtility.FactorsOf(p).Any()
            || DivineProtections.AnyDP(p);

        /// <summary>Volcanica's covenant with Lugunica: its arts aren't turned on someone its jewel shines for.</summary>
        public static bool Covenant(Pawn p) => RZ_MiscGearDefOf.RZ_JewelShining != null && p?.health?.hediffSet?.HasHediff(RZ_MiscGearDefOf.RZ_JewelShining) == true;

        // ───── Every ten seconds ─────

        public static void Sync(Pawn p)
        {
            if (p.health?.hediffSet == null || p.Dead) return;
            // The jewel's shine.
            Hediff shine = RZ_MiscGearDefOf.RZ_JewelShining != null ? p.health.hediffSet.GetFirstHediffOfDef(RZ_MiscGearDefOf.RZ_JewelShining) : null;
            bool want = WearsJewel(p) && Candidate(p);
            if (want && shine == null) p.health.AddHediff(RZ_MiscGearDefOf.RZ_JewelShining);
            else if (!want && shine != null) p.health.RemoveHediff(shine);
            ApparelAbilities.Sync(p);
            // A Stargazer hears the stars now and then; very rarely, the Observers grant something.
            if (RZ_MiscGearDefOf.RZ_Stargazer != null && p.Spawned && p.IsColonist && p.story?.traits?.HasTrait(RZ_MiscGearDefOf.RZ_Stargazer) == true)
            {
                if (Rand.MTBEventOccurs(12f, GenDate.TicksPerDay, 600f)) Prophecy.Foretell(p.Map, false, p);
                if (Rand.MTBEventOccurs(150f, GenDate.TicksPerDay, 600f))
                {
                    TraitDef dp = DivineProtections.Pick(p);
                    if (dp != null)
                    {
                        DivineProtections.Give(p, dp);
                        Find.LetterStack.ReceiveLetter("RZ_ObserversGiftLabel".Translate(), "RZ_ObserversGift".Translate(p.Named("PAWN"), dp.DataAtDegree(0).label.Named("DP")), LetterDefOf.PositiveEvent, p);
                    }
                }
            }
        }

        // ───── Damage ─────

        /// <summary>A blood hatchet locks on while its wielder bleeds: it goes through armour.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo d)
        {
            if (d.Weapon == null || !(d.Instigator is Pawn by)) return;
            if (d.Weapon == RZ_MiscGearDefOf.RZ_BloodHatchet && by.health.hediffSet.BleedRateTotal > 0.01f)
            {
                d.SetIgnoreArmor(true);
                d.SetAmount(d.Amount * 1.4f);
            }
        }

        public static void OnHit(Pawn victim, DamageInfo d)
        {
            if (d.Weapon == null || victim.Dead) return;
            Pawn by = d.Instigator as Pawn;
            if (d.Weapon == RZ_MiscGearDefOf.RZ_BloodHatchet && Rand.Chance(0.4f))
            {
                // The blade's shaking goes straight through to bone and gut.
                Pawn v = victim;
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    if (v.Dead || !v.Spawned) return;
                    BodyPartRecord inner = v.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside).RandomElementWithFallback();
                    if (inner == null) return;
                    var dinfo = new DamageInfo(DamageDefOf.Blunt, 8f, 0f, -1f, by, inner);
                    dinfo.SetIgnoreArmor(true);
                    v.TakeDamage(dinfo);
                    MoteMaker.ThrowText(v.DrawPos, v.Map, "RZ_Shattered".Translate(), new Color(0.75f, 0.2f, 0.2f), 1.8f);
                });
            }
            else if (d.Weapon == RZ_MiscGearDefOf.RZ_PoisonDagger) Poison(victim, RZ_MiscGearDefOf.RZ_GroovyPoison, 0.22f);
            else if (d.Weapon == RZ_MiscGearDefOf.RZ_JiranmeDart) Poison(victim, RZ_MiscGearDefOf.RZ_Jiranme, 0.3f);
        }

        private static void Poison(Pawn v, HediffDef def, float add)
        {
            if (def == null || v.RaceProps.IsMechanoid) return;
            Hediff h = v.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) { h = HediffMaker.MakeHediff(def, v); h.Severity = add; v.health.AddHediff(h); }
            else h.Severity += add;
        }
    }

    // ───────────────────────── Abilities from apparel ─────────────────────────

    public class CompProperties_ApparelAbilities : CompProperties
    {
        public List<AbilityDef> abilities = new List<AbilityDef>();
        public CompProperties_ApparelAbilities() => compClass = typeof(CompApparelAbilities);
    }

    /// <summary>Worn, it gives these abilities (Groovy's knuckles, the werewolf cloak's Ambushing); taken off, they go.</summary>
    public class CompApparelAbilities : ThingComp
    {
        public CompProperties_ApparelAbilities Props => (CompProperties_ApparelAbilities)props;
        public override void Notify_Equipped(Pawn pawn) { base.Notify_Equipped(pawn); ApparelAbilities.Sync(pawn); }
        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() => ApparelAbilities.Sync(p));
        }
    }

    public static class ApparelAbilities
    {
        private static HashSet<AbilityDef> all;

        private static HashSet<AbilityDef> All => all ??= new HashSet<AbilityDef>(DefDatabase<ThingDef>.AllDefsListForReading
            .SelectMany(d => d.comps?.OfType<CompProperties_ApparelAbilities>().SelectMany(c => c.abilities) ?? Enumerable.Empty<AbilityDef>()).Where(a => a != null));

        public static void Sync(Pawn p)
        {
            if (p?.abilities == null || All.Count == 0) return;
            var want = new HashSet<AbilityDef>();
            // A weapon can carry abilities too (Balleroy's spear, Groovy's hatchet).
            CompApparelAbilities held = p.equipment?.Primary?.TryGetComp<CompApparelAbilities>();
            if (held != null) foreach (AbilityDef d in held.Props.abilities) if (d != null) want.Add(d);
            if (p.apparel != null)
                foreach (Apparel a in p.apparel.WornApparel)
                {
                    CompApparelAbilities c = a.TryGetComp<CompApparelAbilities>();
                    if (c != null) foreach (AbilityDef d in c.Props.abilities) if (d != null) want.Add(d);
                }
            foreach (AbilityDef d in All)
            {
                bool has = p.abilities.GetAbility(d, true) != null;
                // Something else may give the same ability (a Divine Protection): leave that alone.
                bool other = DivineProtections.Held(p).Any(t => t.def.GetModExtension<DivineProtectionExt>()?.abilities?.Contains(d) == true);
                if (want.Contains(d) && !has) p.abilities.GainAbility(d);
                else if (!want.Contains(d) && has && !other) p.abilities.RemoveAbility(d);
            }
        }
    }

    // ───────────────────────── Prophecy ─────────────────────────

    /// <summary>
    /// The Dragon History Stone and the stars both foretell. Whatever they foretell is set in motion: it really comes,
    /// at the time given. The stone says exactly what and when; the stars only hint whether it's good or bad.
    /// </summary>
    public static class Prophecy
    {
        private static readonly string[] Good = { "TraderCaravanArrival", "WandererJoin", "ResourcePodCrash", "FarmAnimalsWanderIn", "ThrumboPasses", "AmbrosiaSprout" };
        private static readonly string[] Bad = { "RaidEnemy", "ManhunterPack", "ColdSnap", "HeatWave", "Eclipse", "Flashstorm", "ShortCircuit" };

        public static bool Foretell(Map map, bool exact, Pawn seer)
        {
            if (map == null) return false;
            bool bad = Rand.Chance(0.55f);
            IncidentDef pick = null;
            IncidentParms parms = null;
            foreach (string n in (bad ? Bad : Good).InRandomOrder())
            {
                IncidentDef d = DefDatabase<IncidentDef>.GetNamedSilentFail(n);
                if (d == null) continue;
                IncidentParms pr = StorytellerUtility.DefaultParmsNow(d.category, map);
                if (!d.Worker.CanFireNow(pr)) continue;
                pick = d; parms = pr;
                break;
            }
            if (pick == null) return false;
            int days = Rand.RangeInclusive(2, 4);
            int at = Find.TickManager.TicksGame + days * GenDate.TicksPerDay + Rand.Range(0, GenDate.TicksPerDay / 2);
            Find.Storyteller.incidentQueue.Add(pick, at, parms, GenDate.TicksPerDay);
            if (exact)
                Find.LetterStack.ReceiveLetter("RZ_HistoryStoneLabel".Translate(), "RZ_HistoryStoneText".Translate(pick.LabelCap, days), bad ? LetterDefOf.ThreatSmall : LetterDefOf.PositiveEvent, new TargetInfo(seer?.Position ?? map.Center, map));
            else
                Find.LetterStack.ReceiveLetter("RZ_StarsLabel".Translate(), (bad ? "RZ_StarsBad" : "RZ_StarsGood").Translate(seer.Named("PAWN")), LetterDefOf.NeutralEvent, seer);
            return true;
        }
    }

    // ───────────────────────── Buildings ─────────────────────────

    public class CompProperties_HistoryStone : CompProperties
    {
        public int intervalDays = 10;
        public CompProperties_HistoryStone() => compClass = typeof(CompHistoryStone);
    }

    /// <summary>Volcanica's lithograph. Every so often the carving shifts and shows what's coming.</summary>
    public class CompHistoryStone : ThingComp
    {
        public CompProperties_HistoryStone Props => (CompProperties_HistoryStone)props;
        private int next = -1;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (next < 0) next = Find.TickManager.TicksGame + 3 * GenDate.TicksPerDay;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || Find.TickManager.TicksGame < next) return;
            next = Find.TickManager.TicksGame + Props.intervalDays * GenDate.TicksPerDay;
            if (parent.Faction == Faction.OfPlayerSilentFail) Prophecy.Foretell(parent.Map, true, null);
        }

        public override string CompInspectStringExtra() =>
            next > 0 ? "RZ_HistoryStoneNext".Translate((next - Find.TickManager.TicksGame).ToStringTicksToPeriod()).ToString() : null;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref next, "next", -1);
        }
    }

    public class CompProperties_WarningStone : CompProperties
    {
        public float radius = 12.9f;
        public CompProperties_WarningStone() => compClass = typeof(CompWarningStone);
    }

    /// <summary>A Warning Stone: anyone hostile crossing its ring sets it off. It feels the unseen too.</summary>
    public class CompWarningStone : ThingComp
    {
        public CompProperties_WarningStone Props => (CompProperties_WarningStone)props;
        private int lastAlert = -99999;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Faction != Faction.OfPlayerSilentFail) return;
            int now = Find.TickManager.TicksGame;
            if (now - lastAlert < 2500) return;
            Pawn intruder = parent.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => !p.Dead && !p.Downed && p.HostileTo(Faction.OfPlayer) && p.Position.InHorDistOf(parent.Position, Props.radius));
            if (intruder == null) return;
            lastAlert = now;
            bool unseen = intruder.IsPsychologicallyInvisible();
            Messages.Message((unseen ? "RZ_WarningStoneUnseen" : "RZ_WarningStone").Translate(), unseen ? new LookTargets(parent) : new LookTargets(intruder), MessageTypeDefOf.ThreatSmall);
            if (FxManager.On) FxManager.Add(parent.Map, new FxWaves { at = parent.DrawPos, col = new Color(1f, 0.35f, 0.3f), radius = Props.radius, count = 2 });
        }

        public override void PostDrawExtraSelectionOverlays() => GenDraw.DrawRadiusRing(parent.Position, Props.radius);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastAlert, "lastAlert", -99999);
        }
    }

    public class CompProperties_BirdMail : CompProperties
    {
        public int letterCost = 20, caravanCost = 60;
        public float cooldownDays = 3f;
        public CompProperties_BirdMail() => compClass = typeof(CompBirdMail);
    }

    /// <summary>Roswaal's bird mail: trained birds carry letters to anyone friendly. Expensive, but no power needed.</summary>
    public class CompBirdMail : ThingComp
    {
        public CompProperties_BirdMail Props => (CompProperties_BirdMail)props;
        private int lastSent = -9999999;
        private static Texture2D iconLetter, iconCaravan;

        private int Ready => lastSent + (int)(Props.cooldownDays * GenDate.TicksPerDay);

        private IEnumerable<Thing> Silver() => parent.Map.listerThings.ThingsOfDef(ThingDefOf.Silver)
            .Where(t => !t.IsForbidden(Faction.OfPlayer) && parent.Map.areaManager.Home[t.Position]);

        private bool Pay(int n)
        {
            if (Silver().Sum(t => t.stackCount) < n) return false;
            int left = n;
            foreach (Thing t in Silver().ToList())
            {
                int take = Mathf.Min(left, t.stackCount);
                t.SplitOff(take).Destroy();
                left -= take;
                if (left <= 0) break;
            }
            return true;
        }

        private IEnumerable<Faction> Friends() => Find.FactionManager.AllFactionsVisible
            .Where(f => !f.IsPlayer && !f.defeated && !f.def.hidden && f.def.humanlikeFaction && !f.HostileTo(Faction.OfPlayer));

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;
            if (parent.Faction != Faction.OfPlayerSilentFail) yield break;
            iconLetter ??= ContentFinder<Texture2D>.Get("ReZero/Spells/BirdMailLetter");
            iconCaravan ??= ContentFinder<Texture2D>.Get("ReZero/Spells/BirdMailCaravan");
            int now = Find.TickManager.TicksGame;
            string wait = now < Ready ? "RZ_BirdMailResting".Translate((Ready - now).ToStringTicksToPeriod()).ToString() : null;
            var letter = new Command_Action
            {
                defaultLabel = "RZ_BirdMailLetter".Translate(),
                defaultDesc = "RZ_BirdMailLetterDesc".Translate(Props.letterCost),
                icon = iconLetter,
                action = () => Find.WindowStack.Add(new FloatMenu(Friends().Select(f => new FloatMenuOption(f.Name, () =>
                {
                    if (!Pay(Props.letterCost)) { Messages.Message("RZ_BirdMailNoSilver".Translate(Props.letterCost), MessageTypeDefOf.RejectInput, false); return; }
                    lastSent = Find.TickManager.TicksGame;
                    f.TryAffectGoodwillWith(Faction.OfPlayer, 6, true, false, null, null);
                })).DefaultIfEmpty(new FloatMenuOption("RZ_BirdMailNobody".Translate(), null)).ToList())),
            };
            if (wait != null) letter.Disable(wait);
            yield return letter;
            var caravan = new Command_Action
            {
                defaultLabel = "RZ_BirdMailCaravan".Translate(),
                defaultDesc = "RZ_BirdMailCaravanDesc".Translate(Props.caravanCost),
                icon = iconCaravan,
                action = () => Find.WindowStack.Add(new FloatMenu(Friends().Where(f => !f.def.caravanTraderKinds.NullOrEmpty()).Select(f => new FloatMenuOption(f.Name, () =>
                {
                    if (!Pay(Props.caravanCost)) { Messages.Message("RZ_BirdMailNoSilver".Translate(Props.caravanCost), MessageTypeDefOf.RejectInput, false); return; }
                    lastSent = Find.TickManager.TicksGame;
                    IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, parent.Map);
                    parms.faction = f;
                    Find.Storyteller.incidentQueue.Add(IncidentDefOf.TraderCaravanArrival, Find.TickManager.TicksGame + Rand.Range(GenDate.TicksPerDay, GenDate.TicksPerDay * 2), parms, GenDate.TicksPerDay);
                    Messages.Message("RZ_BirdMailCaravanSent".Translate(f.Name), parent, MessageTypeDefOf.PositiveEvent, false);
                })).DefaultIfEmpty(new FloatMenuOption("RZ_BirdMailNobody".Translate(), null)).ToList())),
            };
            if (wait != null) caravan.Disable(wait);
            yield return caravan;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastSent, "lastSent", -9999999);
        }
    }

    /// <summary>The magicreation stove cooks everything a fueled stove does: it's added to those recipes and to the cooks' work.</summary>
    [StaticConstructorOnStartup]
    public static class MagicStoveSetup
    {
        static MagicStoveSetup()
        {
            ThingDef stove = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_MagicStove");
            ThingDef fueled = DefDatabase<ThingDef>.GetNamedSilentFail("FueledStove");
            if (stove == null || fueled == null) return;
            foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefsListForReading)
                if (r.recipeUsers != null && r.recipeUsers.Contains(fueled) && !r.recipeUsers.Contains(stove)) r.recipeUsers.Add(stove);
            AccessTools.Field(typeof(ThingDef), "allRecipesCached")?.SetValue(stove, null);
            foreach (WorkGiverDef w in DefDatabase<WorkGiverDef>.AllDefsListForReading)
                if (w.fixedBillGiverDefs != null && w.fixedBillGiverDefs.Contains(fueled) && !w.fixedBillGiverDefs.Contains(stove)) w.fixedBillGiverDefs.Add(stove);
        }
    }

    // ───────────────────────── Battle Craze Syndrome ─────────────────────────

    /// <summary>The first, acute stage. Beat it and it doesn't leave: it goes quiet and stays, and the pain goes with it.</summary>
    public class Hediff_BattleCrazeFever : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(200, delta)) return;
            HediffComp_Immunizable imm = this.TryGetComp<HediffComp_Immunizable>();
            if (imm == null || !imm.FullyImmune) return;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p.Dead || !p.health.hediffSet.hediffs.Contains(this)) return;
                p.health.RemoveHediff(this);
                if (RZ_MiscGearDefOf.RZ_BattleCraze != null && !p.health.hediffSet.HasHediff(RZ_MiscGearDefOf.RZ_BattleCraze))
                {
                    p.health.AddHediff(RZ_MiscGearDefOf.RZ_BattleCraze);
                    if (p.Faction == Faction.OfPlayerSilentFail)
                        Find.LetterStack.ReceiveLetter("RZ_BattleCrazeLabel".Translate(), "RZ_BattleCrazeText".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
                }
            });
        }
    }

    public class CompProperties_UseEffectCure : CompProperties_UseEffect
    {
        public List<HediffDef> hediffs = new List<HediffDef>();
        public CompProperties_UseEffectCure() => compClass = typeof(CompUseEffect_Cure);
    }

    public class CompUseEffect_Cure : CompUseEffect
    {
        public CompProperties_UseEffectCure Props => (CompProperties_UseEffectCure)props;

        public override void DoEffect(Pawn p)
        {
            base.DoEffect(p);
            foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => Props.hediffs.Contains(h.def)).ToList()) p.health.RemoveHediff(h);
        }
    }

    // ───────────────────────── Gear abilities ─────────────────────────

    public enum GearArt { SonicScream, ManaFist }

    public class CompProperties_GearArt : CompProperties_AbilityEffect
    {
        public GearArt art;
        public ThingDef projectile;
        public CompProperties_GearArt() => compClass = typeof(CompAbilityEffect_GearArt);
    }

    public class CompAbilityEffect_GearArt : CompAbilityEffect
    {
        public new CompProperties_GearArt Props => (CompProperties_GearArt)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.art)
            {
                case GearArt.SonicScream:
                {
                    // Sonic pressure from the crystal in the throat: everyone in front reels.
                    foreach (Pawn p in DragonArts.Cone(c, target.Cell, 8f, 80f))
                    {
                        if (!p.HostileTo(c)) continue;
                        p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 6f, 0f, -1f, c));
                        if (!p.Dead) p.stances?.stunner?.StunFor(150, c, true, true, false);
                    }
                    if (FxManager.On)
                    {
                        Vector3 dir = FxMath.Flat(target.CenterVector3 - c.DrawPos).normalized;
                        for (int k = 1; k <= 4; k++)
                            FxManager.Add(map, new FxSlash { at = c.DrawPos + dir * 0.6f, dir = dir, radius = 0.8f + k * 0.9f, arc = 80f, col = new Color(0.85f, 0.9f, 1f), life = 0.4f, delay = k * 0.05f });
                    }
                    break;
                }
                case GearArt.ManaFist:
                {
                    if (Props.projectile == null) break;
                    var proj = (Projectile)GenSpawn.Spawn(Props.projectile, c.Position, map);
                    proj.Launch(c, c.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, null, null);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(0.8f, 0.85f, 1f), radius = 0.5f, sparks = 8 });
                    break;
                }
            }
        }
    }

    // ───────────────────────── Projectiles ─────────────────────────

    /// <summary>A magic stone cannon's shell: the blast throws people off their feet.</summary>
    public class Projectile_BlastAway : Projectile_Explosive
    {
        protected override void Explode()
        {
            Map map = Map;
            IntVec3 at = Position;
            float r = def.projectile.explosionRadius;
            Thing by = launcher;
            base.Explode();
            if (map == null) return;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, r + 0.5f, true).OfType<Pawn>().ToList())
                if (!p.Dead && p.Spawned) SlothArts.Knockback(p, p.DrawPos - at.ToVector3Shifted(), 2, by as Pawn);
        }
    }

    // ───────────────────────── Drawing ─────────────────────────

    public static class MiscGearFx
    {
        /// <summary>A shining Dragon Jewel glows red at the chest.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (!MiscGear.Covenant(p) || d.Light) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 2.2f + p.thingIDNumber);
            d.Sprite(FxMats.Glow, FxMath.A(MiscGear.JewelRed, 0.25f + 0.25f * pulse), p.DrawPos + new Vector3(0f, 0f, -0.05f), 0.35f + 0.15f * pulse, 0f, 0.004f);
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>The one who came from another world (the Return by Death holder), wearing the tracksuit.</summary>
    public class ThoughtWorker_PieceOfHome : RimWorld.ThoughtWorker
    {
        private static Verse.ThingDef suit;

        protected override RimWorld.ThoughtState CurrentStateInternal(Verse.Pawn p)
        {
            suit ??= Verse.DefDatabase<Verse.ThingDef>.GetNamedSilentFail("RZ_Apparel_Tracksuit");
            if (suit == null || p.apparel == null || !RBDComponent.IsHolder(p)) return false;
            var worn = p.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++) if (worn[i].def == suit) return true;
            return false;
        }
    }
}

namespace ReZeroAuthorities
{
    /// <summary>A bearer of Greed in the Archbishop's white suit: dressed for the part.</summary>
    public class ThoughtWorker_GreedSuit : RimWorld.ThoughtWorker
    {
        private static Verse.ThingDef suit;

        protected override RimWorld.ThoughtState CurrentStateInternal(Verse.Pawn p)
        {
            suit ??= Verse.DefDatabase<Verse.ThingDef>.GetNamedSilentFail("RZ_Apparel_GreedSuit");
            if (suit == null || p.apparel == null) return false;
            bool greed = false;
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p)) if (f.Sin?.defName == "RZ_Greed") { greed = true; break; }
            if (!greed) return false;
            var worn = p.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++) if (worn[i].def == suit) return true;
            return false;
        }
    }
}
