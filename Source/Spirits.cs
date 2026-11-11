using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Spirits, beyond the quasi-spirits a caster calls. Lesser spirits drift everywhere and gather round anyone they
    // love (healing them, Reinhard most of all), though never where there's miasma. Full spirits wander the world in
    // animal forms of light; someone with the affinity, and a crystal to anchor it, can try for a contract. Spirits
    // reflect their contractor's affinity (it takes real talent to bind one regardless), they dislike black hair and
    // eyes (or so Gusteko believes), and provoking one invites disaster. A contracted spirit strengthens every spell of
    // its element and can be manifested to fight, until its mana runs low and it returns to its crystal. A dead spirit
    // leaves a magic crystal. Too many contracts for a Gate to hold, and it blows apart. Evil spirits hate everything
    // living, and can possess someone compatible with spirits who has no contract of their own. And Zarestia's Light
    // Sphere: the Slasher's power, and her bloodlust, in the hand of whoever holds it.

    [DefOf]
    public static class RZ_SpiritsDefOf
    {
        public static HediffDef RZ_SpiritBody;
        public static HediffDef RZ_Possessed;
        public static HediffDef RZ_LightSphere;
        public static ThingDef RZ_LightSphereItem;
        public static AbilityDef RZ_SeekContract;
        public static AbilityDef RZ_ManifestSpirit;
        public static PawnKindDef RZ_EvilSpirit;
        static RZ_SpiritsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SpiritsDefOf));
    }

    public static class Spirits
    {
        private static readonly Dictionary<int, int> flocked = new Dictionary<int, int>();

        public static PawnKindDef Wild(ManaElement e) => DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_Spirit_" + e);
        public static PawnKindDef Ally(ManaElement e) => DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_SpiritAlly_" + e);

        public static Hediff_SpiritBody BodyOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_SpiritBody>();
        public static bool IsSpirit(Pawn p) => BodyOf(p) != null;

        public static DamageDef DamageOf(ManaElement e) => e switch
        {
            ManaElement.Fire => RZ_MagicDefOf.RZ_MagicFire,
            ManaElement.Water => RZ_MagicDefOf.RZ_MagicIce,
            ManaElement.Wind => RZ_MagicDefOf.RZ_MagicWind,
            ManaElement.Earth => RZ_MagicDefOf.RZ_MagicEarth,
            ManaElement.Yang => RZ_MagicDefOf.RZ_MagicLight,
            _ => DefDatabase<DamageDef>.GetNamedSilentFail("RZ_MagicCrystal") ?? DamageDefOf.Blunt,
        };

        public static Pawn Spawn(Map map, IntVec3 at, PawnKindDef kind, ManaElement e, Faction faction, Pawn caster, bool evil, int lifeTicks)
        {
            if (kind == null) return null;
            Pawn s = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            s.Name = new NameSingle(s.kindDef.label, true);   // a numbered name, not none: other mods read it
            GenSpawn.Spawn(s, at, map, Rot4.South);
            Hediff_SpiritBody b = BodyOf(s) ?? (Hediff_SpiritBody)s.health.AddHediff(RZ_SpiritsDefOf.RZ_SpiritBody);
            b.element = e;
            b.evil = evil;
            b.caster = caster;
            b.until = Find.TickManager.TicksGame + lifeTicks;
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = s.DrawPos, col = evil ? new Color(0.35f, 0.1f, 0.45f) : ManaUtility.ColorOf(e), radius = 0.9f, sparks = 12 });
            return s;
        }

        public static void Dissolve(Pawn s)
        {
            if (s == null || s.Destroyed) return;
            if (s.Spawned && FxManager.On)
            {
                Hediff_SpiritBody b = BodyOf(s);
                FxManager.Add(s.Map, new FxBurst { at = s.DrawPos, col = b != null ? ManaUtility.ColorOf(b.element) : Color.white, radius = 0.8f, sparks = 10, smoke = new Color(1f, 1f, 1f, 0.2f) });
            }
            s.Destroy();
        }

        /// <summary>A crystal to anchor a spirit in: a glintstone, a magic crystal, a green crystal pendant.</summary>
        public static bool HasAnchor(Pawn p)
        {
            if (ManaMods.Glintstone(p) != null || Puck.Crystal(p) != null) return true;
            ThingOwner inv = p?.inventory?.innerContainer;
            ThingDef crystal = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_MagicCrystal");
            return inv != null && crystal != null && inv.Any(t => t.def == crystal);
        }

        /// <summary>
        /// How likely a spirit is to accept a contract. Spirits reflect their contractor's affinity; binding one without
        /// it takes great talent. Each different element already bound makes another harder. Gusteko's belief: they
        /// like people less the closer their hair comes to black.
        /// </summary>
        public static float ContractChance(Pawn c, ManaElement e)
        {
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (g == null) return 0f;
            float chance = 0.3f + 0.015f * (c.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0);
            bool affinity = g.elements.Contains(e);
            if (affinity) chance += 0.25f;
            else if (!g.SpiritFriend && g.aptitude < 4) chance *= 0.3f;
            if (g.SpiritFriend) chance += 0.2f;
            if (RBDComponent.IsHolder(c)) chance += 0.15f;
            if (RZTraits.Has(c, RZ_TraitDefOf90.RZ_T_OdSensitive)) chance += 0.12f;
            chance *= AnimeCompat.ContractFactor(c);   // an odd, strong pull: spirits like him   // even true spirits are fond of them, if not blinded by it
            chance *= Mathf.Pow(0.85f, g.fullSpirits.Count(x => x != e));
            if (c.story != null)
            {
                Color.RGBToHSV(c.story.HairColor, out _, out _, out float v);
                if (v < 0.22f) chance -= 0.12f;
            }
            return Mathf.Clamp(chance, 0.02f, 0.95f);
        }

        /// <summary>More contracts than a Gate can hold, and it blows apart.</summary>
        public static void Hourly(Hediff_Gate g)
        {
            Pawn p = g.pawn;
            if (!RZMod.Settings.overContract || g.spirits.Count <= g.SpiritSlots + 1 || !p.Spawned) return;
            int excess = g.spirits.Count - g.SpiritSlots;
            for (int i = 0; i < excess; i++)
            {
                ManaElement e = g.spirits[g.spirits.Count - 1];
                g.spirits.RemoveAt(g.spirits.Count - 1);
                g.fullSpirits.Remove(e);
            }
            GenExplosion.DoExplosion(p.Position, p.Map, 2.9f, DamageDefOf.Bomb, null, 18);
            QuasiSpiritRenderer.Dirty();
            g.RefreshSpells(false);
            Find.LetterStack.ReceiveLetter("RZ_OverContractLabel".Translate(), "RZ_OverContract".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
        }

        /// <summary>
        /// Lesser spirits gather round someone they love and close their wounds: a little for anyone spirits favour,
        /// a great deal for a Sword Saint. Only outdoors, and never near miasma.
        /// </summary>
        public static void LesserSpirits(Pawn p)
        {
            if (!RZMod.Settings.lesserSpiritHealing || !p.Spawned || p.Position.Roofed(p.Map)) return;
            float heal = DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_SwordSaint) ? 6f
                       : DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_GatheringSpirits) ? 2f
                       : ManaUtility.GateOf(p)?.SpiritFriend == true ? 1.5f : 0f;
            if (heal <= 0f) return;
            if (RZ_MiasmaDefOf.RZ_MiasmaSickness != null && p.health.hediffSet.HasHediff(RZ_MiasmaDefOf.RZ_MiasmaSickness)) return;
            if (RZ_MiasmaDefOf.RZ_MiasmaStone != null && GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 8f, true).Any(t => t.def == RZ_MiasmaDefOf.RZ_MiasmaStone)) return;
            List<Hediff_Injury> hurt = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).ToList();
            ReinhardArts.Regrow(p);
            if (hurt.Count == 0) return;
            foreach (Hediff_Injury i in hurt) { if (heal <= 0f) break; float h = Mathf.Min(heal, i.Severity); i.Heal(h); heal -= h; }
            flocked[p.thingIDNumber] = Find.TickManager.TicksGame;
        }

        public static bool Flocking(Pawn p) => flocked.TryGetValue(p.thingIDNumber, out int t) && Find.TickManager.TicksGame - t < 240;

        /// <summary>A spirit's Od struck down leaves its crystal behind. A possessed host's death lets the evil spirit out.</summary>
        public static void OnDeath(Pawn dead)
        {
            Map map = dead.MapHeld;
            if (map == null) return;
            if (IsSpirit(dead))
            {
                ThingDef crystal = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_MagicCrystal");
                if (crystal != null && !BodyOf(dead).evil && BodyOf(dead).caster == null) GenPlace.TryPlaceThing(ThingMaker.MakeThing(crystal), dead.PositionHeld, map, ThingPlaceMode.Near);
                return;
            }
            if (RZ_SpiritsDefOf.RZ_Possessed != null && dead.health.hediffSet.HasHediff(RZ_SpiritsDefOf.RZ_Possessed))
                Emerge(dead, map, dead.PositionHeld);
        }

        public static void Emerge(Pawn host, Map map, IntVec3 at)
        {
            Pawn s = Spawn(map, CellFinder.StandableCellNear(at, map, 2f), RZ_SpiritsDefOf.RZ_EvilSpirit, ManaElement.Yin, null, null, true, GenDate.TicksPerDay * 2);
            s?.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            if (s != null) Messages.Message("RZ_EvilSpiritEmerges".Translate(host.Named("PAWN")), s, MessageTypeDefOf.ThreatSmall);
        }

        /// <summary>Contract and manifest abilities in step with the Gate.</summary>
        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            Hediff_Gate g = ManaUtility.GateOf(p);
            bool on = RZMod.Settings.wildSpirits && g != null && !g.broken;
            Set(p, RZ_SpiritsDefOf.RZ_SeekContract, on && g.SpiritUser);
            Set(p, RZ_SpiritsDefOf.RZ_ManifestSpirit, on && (g.fullSpirits.Count > 0 || (g.bloomed && g.spirits.Count > 0)));
        }

        private static void Set(Pawn p, AbilityDef a, bool want)
        {
            if (a == null) return;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        /// <summary>Zarestia's Light Sphere, carried: her power, and her bloodlust.</summary>
        public static void UpdateSphere(Pawn p)
        {
            if (RZ_SpiritsDefOf.RZ_LightSphereItem == null) return;
            bool holds = p.inventory?.innerContainer.Any(t => t.def == RZ_SpiritsDefOf.RZ_LightSphereItem) == true || p.equipment?.Primary?.def == RZ_SpiritsDefOf.RZ_LightSphereItem;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_SpiritsDefOf.RZ_LightSphere);
            if (holds && h == null) p.health.AddHediff(RZ_SpiritsDefOf.RZ_LightSphere);
            else if (!holds && h != null) p.health.RemoveHediff(h);
        }

        public static bool HoldsSphere(Pawn p) => RZ_SpiritsDefOf.RZ_LightSphere != null && p?.health?.hediffSet?.HasHediff(RZ_SpiritsDefOf.RZ_LightSphere) == true;
    }

    /// <summary>
    /// A spirit's body of mana. Wild ones fade after a while; a manifested one fights for its contractor, draining
    /// their mana, and returns to its crystal when that runs low or its time is up. Struck down, it perishes. Any
    /// spirit lashes out with its element at enemies right beside it. An evil spirit looks for someone to possess.
    /// </summary>
    public class Hediff_SpiritBody : Hediff_Summoned
    {
        public ManaElement element;
        public bool evil;
        public int until;

        public override string LabelInBrackets => evil ? "RZ_EvilSpiritLabel".Translate().ToString() : ManaUtility.Label(element);

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(60, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (pawn.Downed) { pawn.Kill(null); return; }
            if (until > 0 && now > until) { Spirits.Dissolve(pawn); return; }
            if (caster != null)
            {
                if (caster.Dead || !caster.Spawned || caster.Map != pawn.Map) { Spirits.Dissolve(pawn); return; }
                Hediff_Gate g = ManaUtility.GateOf(caster);
                if (g?.Need == null || g.Need.CurLevel <= 0.02f) { Spirits.Dissolve(pawn); return; }
                if (pawn.IsHashIntervalTick(250, delta)) g.Need.CurLevel -= 0.01f;
            }
            if (pawn.IsHashIntervalTick(180, delta))
                foreach (Pawn o in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 1.9f, true).OfType<Pawn>().ToList())
                {
                    if (o == pawn || o.Dead || !o.HostileTo(pawn)) continue;
                    MagicArts.Hit(o, Spirits.DamageOf(element), 7f, 0.3f, pawn);
                    if (FxManager.On) FxManager.Add(pawn.Map, new FxBurst { at = o.DrawPos, col = ManaUtility.ColorOf(element), radius = 0.4f, sparks = 5 });
                    break;
                }
            if (evil && RZMod.Settings.evilSpirits && pawn.IsHashIntervalTick(120, delta)) TryPossess();
        }

        /// <summary>Only someone compatible with spirits (a Gate) who has no contract of their own can be taken.</summary>
        private void TryPossess()
        {
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 1.9f, true).OfType<Pawn>())
            {
                if (o == pawn || o.Dead || !o.RaceProps.Humanlike || Spirits.IsSpirit(o)) continue;
                Hediff_Gate g = ManaUtility.GateOf(o);
                if (g == null || g.broken || g.spirits.Count > 0 || o.health.hediffSet.HasHediff(RZ_SpiritsDefOf.RZ_Possessed) || !Rand.Chance(0.25f)) continue;
                o.health.AddHediff(RZ_SpiritsDefOf.RZ_Possessed);
                Find.LetterStack.ReceiveLetter("RZ_PossessedLabel".Translate(), "RZ_PossessedText".Translate(o.Named("PAWN")), LetterDefOf.ThreatSmall, o);
                Spirits.Dissolve(pawn);
                return;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref element, "element");
            Scribe_Values.Look(ref evil, "evil");
            Scribe_Values.Look(ref until, "until");
        }
    }

    /// <summary>Possessed by an evil spirit: it drives the body against everything living for a day, then leaves. Cutting magic away (Dead Spot, the yellow eye) drives it out early.</summary>
    public class Hediff_Possessed : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta) || !pawn.Spawned || pawn.Downed || pawn.Dead) return;
            if (!pawn.InMentalState) pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_PossessedReason".Translate(), true);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn == null || pawn.Dead || !pawn.Spawned) return;
            if (pawn.MentalStateDef == MentalStateDefOf.Berserk) pawn.MentalState.RecoverFromState();
            Spirits.Emerge(pawn, pawn.Map, pawn.Position);
        }
    }

    /// <summary>Zarestia's bloodlust, carried in her Light Sphere: now and then, with an enemy anywhere near, it takes over.</summary>
    public class Hediff_LightSphere : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || !pawn.Spawned || pawn.InMentalState || pawn.Downed) return;
            bool foes = pawn.Map.mapPawns.AllPawnsSpawned.Any(o => !o.Dead && o.HostileTo(pawn) && o.Position.InHorDistOf(pawn.Position, 25f));
            if (foes && Rand.Chance(0.15f)) pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "RZ_SlasherBloodlust".Translate(), true);
        }
    }

    /// <summary>Holding the Slasher's sphere, alcohol is unbearable.</summary>
    public class ThoughtWorker_SphereFearsDrink : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) =>
            Spirits.HoldsSphere(p) && p.health.hediffSet.HasHediff(HediffDefOf.AlcoholHigh);
    }

    // ───────────────────────── Abilities ─────────────────────────

    public class CompProperties_SpiritContract : CompProperties_AbilityEffect
    {
        public bool manifest;
        public int manifestTicks = 10000;
        public CompProperties_SpiritContract() => compClass = typeof(CompAbilityEffect_SpiritContract);
    }

    public class CompAbilityEffect_SpiritContract : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_SpiritContract Props => (CompProperties_SpiritContract)props;
        public bool AISkip => !Props.manifest;

        public override bool GizmoDisabled(out string reason)
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            if (g == null || g.broken) { reason = "RZ_NoGate".Translate(); return true; }
            if (!Props.manifest && !Spirits.HasAnchor(parent.pawn)) { reason = "RZ_SpiritNeedsAnchor".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.manifest) return base.Valid(target, throwMessages);
            Hediff_SpiritBody b = Spirits.BodyOf(target.Pawn);
            if (b == null || b.evil || b.caster != null || target.Pawn.InMentalState)
            {
                if (throwMessages) Messages.Message("RZ_ContractNeedsSpirit".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            if (g != null && !g.spirits.Contains(b.element) && g.spirits.Count >= g.SpiritSlots)
            {
                if (throwMessages) Messages.Message("RZ_ContractNoRoom".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override string ExtraTooltipPart() => Props.manifest ? null : "RZ_ContractChanceTip".Translate();

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (Props.manifest) { Manifest(c); return; }
            Pawn s = target.Pawn;
            Hediff_SpiritBody b = Spirits.BodyOf(s);
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (b == null || g == null) return;
            float chance = Spirits.ContractChance(c, b.element);
            if (Rand.Chance(chance))
            {
                if (!g.spirits.Contains(b.element)) g.spirits.Add(b.element);
                if (!g.fullSpirits.Contains(b.element)) g.fullSpirits.Add(b.element);
                g.RefreshSpells(false);
                QuasiSpiritRenderer.Dirty();
                Spirits.Dissolve(s);
                Spirits.Sync(c);
                Find.LetterStack.ReceiveLetter("RZ_ContractMadeLabel".Translate(), "RZ_ContractMade".Translate(c.Named("PAWN"), ManaUtility.Label(b.element)), LetterDefOf.PositiveEvent, c);
                return;
            }
            // Provoking a spirit invites disaster.
            if (Rand.Chance(0.35f))
            {
                s.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, "RZ_SpiritOffended".Translate(), true);
                Messages.Message("RZ_ContractOffended".Translate(c.Named("PAWN")), s, MessageTypeDefOf.ThreatSmall);
            }
            else Messages.Message("RZ_ContractRefused".Translate(c.Named("PAWN"), (chance * 100f).ToString("0")), s, MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>Call a contracted spirit out of its crystal to fight beside you.</summary>
        private void Manifest(Pawn c)
        {
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (g == null || c.Map == null) return;
            var out_ = c.Map.mapPawns.AllPawnsSpawned.Where(p => Spirits.BodyOf(p)?.caster == c).Select(p => Spirits.BodyOf(p).element).ToList();
            List<ManaElement> ready = g.spirits.Where(e => (g.fullSpirits.Contains(e) || g.bloomed) && !out_.Contains(e)).ToList();
            if (ready.Count == 0) { Messages.Message("RZ_NoSpiritToManifest".Translate(), MessageTypeDefOf.RejectInput, false); return; }
            void Call(ManaElement e)
            {
                IntVec3 at = CellFinder.StandableCellNear(c.Position, c.Map, 2f, x => x != c.Position);
                if (at.IsValid) Spirits.Spawn(c.Map, at, Spirits.Ally(e), e, c.Faction, c, false, Props.manifestTicks);
            }
            if (!c.IsColonistPlayerControlled) { Call(ready.RandomElement()); return; }
            Find.WindowStack.Add(new FloatMenu(ready.Select(e => new FloatMenuOption(ManaUtility.Label(e), () => Call(e))).ToList()));
        }
    }

    // ───────────────────────── Incidents ─────────────────────────

    /// <summary>A spirit wanders in: an animal of light, here for a couple of days. Someone with the affinity, and a crystal, could try for a contract.</summary>
    public class IncidentWorker_WildSpirit : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => RZMod.Settings.wildSpirits && parms.target is Map;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 at, map, CellFinder.EdgeRoadChance_Animal)) return false;
            ManaElement e = MagicArts.Six.RandomElement();
            Pawn s = Spirits.Spawn(map, at, Spirits.Wild(e), e, null, null, false, GenDate.TicksPerDay * 2);
            if (s == null) return false;
            Find.LetterStack.ReceiveLetter("RZ_WildSpiritLabel".Translate(ManaUtility.Label(e)), "RZ_WildSpirit".Translate(ManaUtility.Label(e)), LetterDefOf.PositiveEvent, s);
            return true;
        }
    }

    /// <summary>An evil spirit: hostile to all life, and looking for a body.</summary>
    public class IncidentWorker_EvilSpirit : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => RZMod.Settings.evilSpirits && parms.target is Map;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 at, map, CellFinder.EdgeRoadChance_Animal)) return false;
            Pawn s = Spirits.Spawn(map, at, RZ_SpiritsDefOf.RZ_EvilSpirit, ManaElement.Yin, null, null, true, GenDate.TicksPerDay * 3);
            if (s == null) return false;
            s.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            Find.LetterStack.ReceiveLetter("RZ_EvilSpiritArrivesLabel".Translate(), "RZ_EvilSpiritArrives".Translate(), LetterDefOf.ThreatSmall, s);
            return true;
        }
    }

    public static class SpiritFx
    {
        /// <summary>A spirit's light, and the little motes of lesser spirits gathering round someone they love.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            Hediff_SpiritBody b = Spirits.BodyOf(p);
            if (b != null)
            {
                Color col = b.evil ? new Color(0.4f, 0.12f, 0.5f) : ManaUtility.ColorOf(b.element);
                float pulse = 0.85f + 0.15f * Mathf.Sin(clock * 3f + p.thingIDNumber);
                d.Sprite(FxMats.Glow, FxMath.A(col, 0.45f * pulse), p.DrawPos, 1.8f, 0f, 0.0018f);
                if (!d.Light)
                    for (int k = 0; k < 4; k++)
                    {
                        float ph = Mathf.Repeat(clock * 0.7f + k / 4f, 1f);
                        d.Sprite(FxMats.Glow, FxMath.A(col, 0.7f * (1f - ph)), p.DrawPos + Vector3.forward * ph * 0.8f + Vector3.right * FxMath.Noise(clock + k, p.thingIDNumber) * 0.3f, 0.14f, 0f, 0.0028f);
                    }
                if (b.evil) d.Sprite(FxMats.Puff, new Color(0.05f, 0f, 0.08f, 0.5f), p.DrawPos, 1.4f, clock * 20f, 0.0027f);
            }
            if (!d.Light && Spirits.Flocking(p))
                for (int k = 0; k < 7; k++)
                {
                    float a = clock * 60f + k * 51f;
                    Color col = ManaUtility.ColorOf(MagicArts.Six[k % 6]);
                    d.Sprite(FxMats.Glow, FxMath.A(col, 0.75f), p.DrawPos + FxMath.Dir(a) * (0.5f + 0.15f * Mathf.Sin(clock * 2f + k)) + Vector3.forward * 0.2f, 0.12f, 0f, 0.0034f);
                }
            if (Spirits.HoldsSphere(p) && !d.Light)
                d.Sprite(FxMats.Glow, new Color(0.7f, 1f, 0.75f, 0.5f), p.DrawPos + new Vector3(0.3f, 0f, 0.1f), 0.35f, 0f, 0.0042f);
        }
    }
}
