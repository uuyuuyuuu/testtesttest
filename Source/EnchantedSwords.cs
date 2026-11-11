using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Enchanted Swords: blades of unknown origin, unmatched by any others. Each has its own power, its own
    // conditions on who may use it, and its own price. All of them want blood: a wielder who doesn't kill with one
    // for long starts to feel it. Each exists only once in a world.

    public enum SwordKind { Reid, Yang, Fiend, Dream, Life, Aeon }

    [DefOf]
    public static class RZ_SwordDefOf
    {
        public static HediffDef RZ_YangFlame;
        public static HediffDef RZ_FiendToll;
        public static HediffDef RZ_SoulSevered;
        public static HediffDef RZ_AeonLight;
        public static HediffDef RZ_SkySheath;
        public static HediffDef RZ_DreamSheath;
        static RZ_SwordDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SwordDefOf));
    }

    public class CompProperties_EnchantedSword : CompProperties
    {
        public SwordKind kind;
        public HediffDef wieldHediff;
        public string drawnTexPath;      // Reid: the sword out of its sheath
        public float commonality = 1f;
        public CompProperties_EnchantedSword() => compClass = typeof(CompEnchantedSword);
    }

    public class CompEnchantedSword : ThingComp
    {
        public CompProperties_EnchantedSword Props => (CompProperties_EnchantedSword)props;
        public SwordKind Kind => Props.kind;
        public int lastKill = -1;
        // Reid
        public bool drawn, cutSinceDrawn;
        public int calmSince = -1;
        // Life Sword
        public float charge;
        // Curse Swords
        public bool lightOn;
        // Dream Sword
        public int nextDevour = -1;

        public const float MaxCharge = 5f;

        public override void PostPostMake()
        {
            base.PostPostMake();
            lastKill = Find.TickManager?.TicksGame ?? 0;
        }

        // It counts as out in the world once it's on a map or in someone's hand (not while it sits unbought in a trader's stock).
        public void Seen() => EnchantedSwordComponent.Instance?.made.Add(parent.def.defName);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            Seen();
        }

        public void Fed() => lastKill = Find.TickManager.TicksGame;

        public float DaysHungry => lastKill < 0 ? 0f : (Find.TickManager.TicksGame - lastKill) / 60000f;

        public override string CompInspectStringExtra()
        {
            var l = new List<string> { "RZ_Sword_Hunger".Translate(DaysHungry.ToString("0.0")).ToString() };
            if (Kind == SwordKind.Life) l.Add("RZ_Zeam_Charge".Translate(charge.ToString("0.00"), MaxCharge.ToString("0")).ToString());
            if (Kind == SwordKind.Reid) l.Add((drawn ? "RZ_Reid_IsDrawn" : "RZ_Reid_IsSheathed").Translate().ToString());
            return string.Join("\n", l);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastKill, "lastKill", -1);
            Scribe_Values.Look(ref drawn, "drawn");
            Scribe_Values.Look(ref cutSinceDrawn, "cutSinceDrawn");
            Scribe_Values.Look(ref calmSince, "calmSince", -1);
            Scribe_Values.Look(ref charge, "charge");
            Scribe_Values.Look(ref lightOn, "lightOn");
            Scribe_Values.Look(ref nextDevour, "nextDevour", -1);
        }
    }

    /// <summary>The sword itself. Its graphic follows its state (Reid in or out of its sheath), and it knows when it's taken up.</summary>
    public class EnchantedSword : ThingWithComps
    {
        private Graphic drawnGraphic;
        public CompEnchantedSword Sword => GetComp<CompEnchantedSword>();

        public override Graphic Graphic
        {
            get
            {
                CompEnchantedSword c = Sword;
                if (c != null && c.drawn && !c.Props.drawnTexPath.NullOrEmpty())
                {
                    if (drawnGraphic == null)
                    {
                        GraphicData gd = def.graphicData;
                        drawnGraphic = GraphicDatabase.Get<Graphic_Single>(c.Props.drawnTexPath, gd.shaderType?.Shader ?? ShaderDatabase.Cutout, gd.drawSize, gd.color);
                    }
                    return drawnGraphic;
                }
                return base.Graphic;
            }
        }

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            CompEnchantedSword c = Sword;
            if (c == null) return;
            c.Seen();
            if (c.Kind == SwordKind.Yang && !EnchantedSwords.WorthyOfYang(pawn))
            {
                EnchantedSwords.YangRejects(pawn, this);
                return;
            }
            if (c.Props.wieldHediff != null && !pawn.health.hediffSet.HasHediff(c.Props.wieldHediff))
            {
                var h = (Hediff_Wielding)HediffMaker.MakeHediff(c.Props.wieldHediff, pawn);
                h.sword = this;
                pawn.health.AddHediff(h);
            }
            if (c.Kind == SwordKind.Dream && c.nextDevour < 0) c.nextDevour = Find.TickManager.TicksGame + 5 * 60000;
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            CompEnchantedSword c = Sword;
            if (c == null) return;
            c.lightOn = false;
            c.drawn = false;
            Hediff light = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_SwordDefOf.RZ_AeonLight);
            if (light != null) pawn.health.RemoveHediff(light);
            Hediff w = c.Props.wieldHediff != null ? pawn.health.hediffSet.GetFirstHediffOfDef(c.Props.wieldHediff) : null;
            if (w != null) pawn.health.RemoveHediff(w);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit) drawnGraphic = null;
        }
    }

    public static class EnchantedSwords
    {
        private static List<ThingDef> all;
        public static List<ThingDef> All => all ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.HasComp(typeof(CompEnchantedSword))).ToList();

        public static EnchantedSword Held(Pawn p)
        {
            if (p?.equipment?.Primary is EnchantedSword s) return s;
            Hediff_SwordSheath sh = p?.health?.hediffSet?.GetFirstHediff<Hediff_SwordSheath>();
            return sh?.sword as EnchantedSword;
        }

        public static CompEnchantedSword Wielded(Pawn p) => (p?.equipment?.Primary as EnchantedSword)?.Sword;

        /// <summary>A sword this world hasn't seen yet, or null if all of them are already out there.</summary>
        public static Thing MakeUnseen()
        {
            var made = EnchantedSwordComponent.Instance?.made ?? new HashSet<string>();
            ThingDef d = All.Where(x => !made.Contains(x.defName)).RandomElementByWeightWithFallback(x => x.GetCompProperties<CompProperties_EnchantedSword>().commonality);
            return d == null ? null : ThingMaker.MakeThing(d);
        }

        public static bool SoulCut(Pawn p) => p?.health?.hediffSet != null &&
            (p.health.hediffSet.HasHediff(RZ_CurseDefOf.RZ_SoulTainted) || p.health.hediffSet.HasHediff(RZ_SwordDefOf.RZ_SoulSevered));

        // ───── The Yang Sword chooses its wielder ─────

        public static bool WorthyOfYang(Pawn p)
        {
            if (p?.skills == null) return false;
            if (Bloodlines.Chosen(p)) return true;   // it chose them already
            if (p.royalty?.MostSeniorTitle != null && p.royalty.MostSeniorTitle.def.seniority >= 500) return true;   // a noble of rank
            if (DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_Sun)) return true;
            if (WitchFactorUtility.FactorsOf(p).Any(f => f.Sin?.defName == "RZ_Pride")) return true;
            int social = p.skills.GetSkill(SkillDefOf.Social).Level;
            return social >= 10 && (p.skills.GetSkill(SkillDefOf.Intellectual).Level >= 8 || p.skills.GetSkill(SkillDefOf.Melee).Level >= 10);
        }

        public static void YangRejects(Pawn p, Thing sword)
        {
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p.equipment?.Primary == sword) p.equipment.TryDropEquipment((ThingWithComps)sword, out _, p.PositionHeld);
                // It burns the hand that took it, and the arm behind it. (Merciful, by its standards.)
                List<BodyPartRecord> arm = p.health.hediffSet.GetNotMissingParts()
                    .Where(b => b.def.tags != null && (b.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore) || b.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment))).ToList();
                for (int i = 0; i < 3 && !p.Dead; i++) p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 12f, 1f, -1f, null, arm.RandomElementWithFallback()));
                if (!p.Dead && p.Spawned) FireUtility.TryAttachFire(p, 0.3f, null);
                Find.LetterStack.ReceiveLetter("RZ_Yang_RejectLabel".Translate(), "RZ_Yang_Reject".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
            });
        }

        // ───── Reid: only drawn against a worthy opponent ─────

        public static bool WorthyFoe(Pawn wielder, Pawn foe)
        {
            if (foe.Dead || foe.Downed || !foe.HostileTo(wielder)) return false;
            if (WitchFactorUtility.FactorsOf(foe).Any(f => f.Sin?.defName == "RZ_Greed")) return false;   // it would not come out for Greed
            if (foe.equipment?.Primary is EnchantedSword) return true;
            if (DivineProtections.Has(foe, RZ_DPDefOf.RZ_DP_SwordSaint)) return true;
            if (foe.health.hediffSet.hediffs.Any(h => h.def.defName == "RZ_DragonForm")) return true;
            if (foe.kindDef == RZ_BeastDefOf.RZ_BlackSerpent || foe.kindDef == RZ_BeastDefOf.RZ_WhiteWhale) return true;
            if (foe.skills != null && foe.skills.GetSkill(SkillDefOf.Melee).Level >= 15 && foe.equipment?.Primary != null && foe.equipment.Primary.def.IsMeleeWeapon) return true;
            return false;
        }

        public static void DrawReid(Pawn p, CompEnchantedSword c)
        {
            c.drawn = true;
            c.cutSinceDrawn = false;
            c.calmSince = -1;
            if (!p.Spawned) return;
            Find.CameraDriver?.shaker?.DoShake(2f);
            SpellFx.Burst(p.DrawPos, p.Map, new Color(0.75f, 0.85f, 1f), 8, 1.2f, 2f);
            // The world holds its breath.
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 9f, true).OfType<Pawn>().ToList())
                if (o != p && o.HostileTo(p)) o.stances?.stunner?.StunFor(90, p, false, false, false);
            Messages.Message("RZ_Reid_Drawn".Translate(p.Named("PAWN")), p, MessageTypeDefOf.ThreatSmall);
        }

        // ───── Damage ─────

        /// <summary>
        /// Called first in the shared PreApplyDamage hook. Returns true when nothing else in the chain may touch this
        /// hit: Reid, drawn, cuts that which cannot be cut. Sets absorbed when a Yang wielder overwrites the flames.
        /// </summary>
        public static bool PreHit(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            // The Yang Sword's wielder commands fire. Other flames don't touch them.
            if ((dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn) && Wielded(victim)?.Kind == SwordKind.Yang)
            {
                absorbed = true;
                return true;
            }
            if (!(dinfo.Instigator is Pawn att)) return false;
            CompEnchantedSword c = Wielded(att);
            if (c == null || dinfo.Weapon != c.parent.def) return false;
            switch (c.Kind)
            {
                case SwordKind.Reid:
                    if (!c.drawn)
                    {
                        // Struck with the sheath.
                        dinfo.Def = DamageDefOf.Blunt;
                        dinfo.SetAmount(14f);
                        return false;
                    }
                    c.cutSinceDrawn = true;
                    dinfo.SetIgnoreArmor(true);
                    dinfo.SetAmount(dinfo.Amount * 1.6f);
                    return true;
                case SwordKind.Yang:
                    // In the hand of its own blood it burns brighter the fewer of them are left.
                    float might = Bloodlines.YangMight(att);
                    if (might > 1f) dinfo.SetAmount(dinfo.Amount * might);
                    Flame(victim, att, 0.15f * might);
                    break;
                case SwordKind.Fiend:
                    dinfo.SetIgnoreArmor(true);
                    dinfo.SetAmount(dinfo.Amount * 1.3f);
                    Toll(att, 0.02f, 0.06f);
                    break;
                case SwordKind.Dream:
                    dinfo.SetIgnoreArmor(true);
                    break;
                case SwordKind.Life:
                    if (c.charge >= 0.25f)
                    {
                        c.charge -= 0.25f;
                        Hediff s = victim.health.hediffSet.GetFirstHediffOfDef(RZ_SwordDefOf.RZ_SoulSevered) ?? victim.health.AddHediff(RZ_SwordDefOf.RZ_SoulSevered);
                        s.Severity = 1f;
                        if (Witchbeasts.IsBeast(victim)) dinfo.SetAmount(dinfo.Amount * 1.5f);
                    }
                    break;
                case SwordKind.Aeon:
                    Hediff_Gate vg = ManaUtility.GateOf(victim);
                    Need_Mana mine = ManaUtility.GateOf(att)?.Need;
                    float take = Witchbeasts.IsBeast(victim) || ShaulaUtility.IsShaula(victim) ? 0.1f : vg?.Need != null ? Mathf.Min(0.05f, vg.Need.CurLevel) : 0f;
                    if (vg?.Need != null) vg.Need.CurLevel -= take;
                    if (mine != null && take > 0f) mine.CurLevel = Mathf.Min(mine.MaxLevel, mine.CurLevel + take);
                    if (c.lightOn)
                    {
                        dinfo.SetIgnoreArmor(true);
                        dinfo.SetAmount(dinfo.Amount * (1f + 0.4f * (ManaUtility.GateOf(att)?.Capacity ?? 0f)));
                    }
                    break;
            }
            return false;
        }

        public static void Flame(Pawn victim, Pawn by, float amount)
        {
            if (victim.Dead || SoulCut(victim)) return;   // a soul the Life Sword has cut is out of its reach
            Hediff f = victim.health.hediffSet.GetFirstHediffOfDef(RZ_SwordDefOf.RZ_YangFlame) ?? victim.health.AddHediff(RZ_SwordDefOf.RZ_YangFlame);
            f.Severity += amount;
        }

        /// <summary>The Fiend Sword's price: a master pays in exhaustion, anyone else in life.</summary>
        public static void Toll(Pawn p, float skilledRest, float unskilledToll)
        {
            bool master = (p.skills != null && p.skills.GetSkill(SkillDefOf.Melee).Level >= 12);
            if (Cecilus.PaysNoPrice(p)) return;
            if (master)
            {
                if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Max(0f, p.needs.rest.CurLevel - skilledRest);
                return;
            }
            Hediff t = p.health.hediffSet.GetFirstHediffOfDef(RZ_SwordDefOf.RZ_FiendToll) ?? p.health.AddHediff(RZ_SwordDefOf.RZ_FiendToll);
            t.Severity += unskilledToll;
        }

        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!(dinfo?.Instigator is Pawn killer)) return;
            EnchantedSword s = Held(killer);
            if (s == null || dinfo.Value.Weapon != s.def) return;
            // The Yang Sword burns its victim down to the soul, and Zeam destroys souls outright: nothing returns to
            // Od Lagna, and their Book of the Dead stays empty.
            if (s.def.defName == "RZ_YangSwordVollachia" || s.def.defName == "RZ_LifeSwordZeam") DeadBookMemory.SoulDestroyed(victim);
            s.Sword.Fed();
            if (s.Sword.Kind == SwordKind.Aeon && ManaUtility.GateOf(victim) != null)
            {
                Need_Mana n = ManaUtility.GateOf(killer)?.Need;
                if (n != null) n.CurLevel = Mathf.Min(n.MaxLevel, n.CurLevel + 0.3f);
            }
        }
    }

    // ───────────────────────── Wielding ─────────────────────────

    /// <summary>On whoever holds an Enchanted Sword: its passive gifts, its buttons, and Reid's will.</summary>
    public class Hediff_Wielding : HediffWithComps
    {
        public Thing sword;
        private int nextAbility;
        public CompEnchantedSword Comp => sword?.TryGetComp<CompEnchantedSword>();

        public override bool ShouldRemove => base.ShouldRemove || sword == null || pawn.equipment?.Primary != sword;

        public override string LabelInBrackets => Comp?.Kind == SwordKind.Reid ? (Comp.drawn ? "RZ_Reid_IsDrawn" : "RZ_Reid_IsSheathed").Translate().ToString() : base.LabelInBrackets;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            CompEnchantedSword c = Comp;
            if (c == null || !pawn.Spawned || pawn.Dead) return;
            if (pawn.IsHashIntervalTick(60, delta))
            {
                if (c.Kind == SwordKind.Reid) ReidWill(c);
                if (c.Kind == SwordKind.Aeon && c.lightOn) AeonDrain(c);
            }
            if (!pawn.IsHashIntervalTick(2500, delta)) return;
            if (c.Kind == SwordKind.Yang) Meteors.PayMana(pawn, 0.05f);   // drawn, it eats mana: most keep it in the sky
            if (c.Kind == SwordKind.Dream && c.nextDevour > 0 && Find.TickManager.TicksGame >= c.nextDevour) { c.nextDevour = Find.TickManager.TicksGame + 5 * 60000; DevourDream(); }
        }

        private void ReidWill(CompEnchantedSword c)
        {
            bool saint = DivineProtections.Has(pawn, RZ_DPDefOf.RZ_DP_SwordSaint);
            bool worthy = saint && (GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 14f, true).OfType<Pawn>().Any(f => EnchantedSwords.WorthyFoe(pawn, f))
                                    || (Witchbeasts.Health(pawn) < 0.45f && Meteors.HostilesNear(pawn, 14f)));   // they've pushed the Sword Saint this far
            if (!c.drawn)
            {
                if (worthy || (saint && Meteors.HostilesNear(pawn, 14f) && Rand.Chance(0.002f))) EnchantedSwords.DrawReid(pawn, c);
                return;
            }
            // Once drawn, it has never been sheathed without cutting something.
            if (worthy || !c.cutSinceDrawn) { c.calmSince = -1; return; }
            int now = Find.TickManager.TicksGame;
            if (c.calmSince < 0) c.calmSince = now;
            if (now - c.calmSince > 600)
            {
                c.drawn = false;
                Messages.Message("RZ_Reid_Sheathed".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        private void AeonDrain(CompEnchantedSword c)
        {
            Need_Mana n = ManaUtility.GateOf(pawn)?.Need;
            if (n == null || n.CurLevel <= 0.03f) { SetLight(c, false); return; }
            n.CurLevel -= 0.03f;
        }

        private void SetLight(CompEnchantedSword c, bool on)
        {
            c.lightOn = on;
            Hediff l = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_SwordDefOf.RZ_AeonLight);
            if (on && l == null) pawn.health.AddHediff(RZ_SwordDefOf.RZ_AeonLight);
            if (!on && l != null) WitchFactorComponent.Instance?.Defer(() => { if (pawn.health.hediffSet.hediffs.Contains(l)) pawn.health.RemoveHediff(l); });
        }

        /// <summary>Masayume grants dreams by devouring them: every few days it eats a passion, unless the wielder's yearning is for the blade itself.</summary>
        private void DevourDream()
        {
            if (pawn.skills == null) return;
            if (pawn.skills.GetSkill(SkillDefOf.Melee).passion == Passion.Major || Cecilus.PaysNoPrice(pawn)) return;
            SkillRecord s = pawn.skills.skills.Where(x => x.passion != Passion.None).RandomElementWithFallback();
            if (s == null) return;
            s.passion = s.passion == Passion.Major ? Passion.Minor : Passion.None;
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_Dream_Devoured".Translate(pawn.Named("PAWN"), s.def.label), pawn, MessageTypeDefOf.NegativeEvent);
        }

        private Command_Action Cmd(string key, System.Action act) => new Command_Action
        {
            defaultLabel = key.Translate(),
            defaultDesc = (key + "Desc").Translate(),
            icon = sword?.def.uiIcon ?? BaseContent.BadTex,
            action = act,
        };

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos() ?? Enumerable.Empty<Gizmo>()) yield return g;
            CompEnchantedSword c = Comp;
            if (c == null || !pawn.IsColonistPlayerControlled) yield break;
            switch (c.Kind)
            {
                case SwordKind.Yang:
                    yield return Cmd("RZ_Yang_Sheathe", () => Hediff_SwordSheath.Sheathe(pawn, (ThingWithComps)sword, RZ_SwordDefOf.RZ_SkySheath));
                    break;
                case SwordKind.Dream:
                    yield return Cmd("RZ_Dream_Sheathe", () => Hediff_SwordSheath.Sheathe(pawn, (ThingWithComps)sword, RZ_SwordDefOf.RZ_DreamSheath));
                    break;
                case SwordKind.Aeon:
                    Command_Action light = Cmd(c.lightOn ? "RZ_Aeon_Dim" : "RZ_Aeon_Light", () => SetLight(c, !c.lightOn));
                    if (!c.lightOn && (ManaUtility.GateOf(pawn)?.Need?.CurLevel ?? 0f) < 0.1f) light.Disable("RZ_Aeon_NoMana".Translate());
                    yield return light;
                    break;
                case SwordKind.Life:
                    Command_Action feed = Cmd("RZ_Zeam_Feed", () => Feed(c));
                    feed.defaultDesc = "RZ_Zeam_FeedDesc".Translate(c.charge.ToString("0.00"), CompEnchantedSword.MaxCharge.ToString("0"));
                    if (c.charge >= CompEnchantedSword.MaxCharge - 0.01f) feed.Disable("RZ_Zeam_Full".Translate());
                    else if (Find.TickManager.TicksGame < nextAbility) feed.Disable("RZ_Meteor_Recharging".Translate((nextAbility - Find.TickManager.TicksGame).ToStringTicksToPeriod()));
                    yield return feed;
                    break;
            }
        }

        /// <summary>Feed the Life Sword: a caster pours in their mana, anyone can feed it magic stones they carry.</summary>
        private void Feed(CompEnchantedSword c)
        {
            float room = CompEnchantedSword.MaxCharge - c.charge;
            Need_Mana n = ManaUtility.GateOf(pawn)?.Need;
            float fed = 0f;
            if (n != null && n.CurLevel > 0.05f) { fed = Mathf.Min(room, n.CurLevel); n.CurLevel -= fed; }
            Thing stones = pawn.inventory?.innerContainer.FirstOrDefault(t => t.def == RZ_MeteorDefOf.RZ_MagicStone);
            while (stones != null && fed + 0.5f <= room + 0.001f)
            {
                stones.SplitOff(1).Destroy();
                fed += 0.5f;
                stones = pawn.inventory.innerContainer.FirstOrDefault(t => t.def == RZ_MeteorDefOf.RZ_MagicStone);
            }
            if (fed <= 0f) { Messages.Message("RZ_Zeam_NothingToFeed".Translate(), pawn, MessageTypeDefOf.RejectInput, false); return; }
            c.charge += fed;
            nextAbility = Find.TickManager.TicksGame + 2500;
            Messages.Message("RZ_Zeam_Fed".Translate(fed.ToString("0.00"), c.charge.ToString("0.00")), pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref sword, "sword");
            Scribe_Values.Look(ref nextAbility, "nextAbility");
        }
    }

    /// <summary>
    /// A sword sheathed somewhere no ordinary sheath reaches: the Yang Sword in the sky, Masayume in dreams. It's
    /// kept here, out of the world, until drawn again, from anywhere, in an instant.
    /// </summary>
    public class Hediff_SwordSheath : HediffWithComps
    {
        public Thing sword;
        private int lastDream = -1;

        public static void Sheathe(Pawn p, ThingWithComps s, HediffDef def)
        {
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p.equipment?.Primary != s) return;
                p.equipment.Remove(s);
                var h = (Hediff_SwordSheath)HediffMaker.MakeHediff(def, p);
                h.sword = s;
                h.lastDream = Find.TickManager.TicksGame;
                p.health.AddHediff(h);
            });
        }

        private bool Dreaming => def == RZ_SwordDefOf.RZ_DreamSheath;

        private bool CanDraw(out string why)
        {
            why = null;
            if (pawn.Downed || pawn.Dead) { why = "RZ_Sheath_Downed"; return false; }
            // Masayume is drawn from a dream: a recent sleep, or a memory surfacing in the pain of a fight.
            if (Dreaming && Find.TickManager.TicksGame - lastDream > 60000 && pawn.health.hediffSet.PainTotal < 0.3f) { why = "RZ_Dream_NoDream"; return false; }
            return true;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta) && !pawn.Awake()) lastDream = Find.TickManager.TicksGame;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos() ?? Enumerable.Empty<Gizmo>()) yield return g;
            if (!pawn.IsColonistPlayerControlled || sword == null) yield break;
            var cmd = new Command_Action
            {
                defaultLabel = (Dreaming ? "RZ_Dream_Draw" : "RZ_Yang_Draw").Translate(),
                defaultDesc = (Dreaming ? "RZ_Dream_DrawDesc" : "RZ_Yang_DrawDesc").Translate(),
                icon = sword.def.uiIcon,
                action = Draw,
            };
            if (!CanDraw(out string why)) cmd.Disable(why.Translate());
            yield return cmd;
        }

        private void Draw()
        {
            Thing s = sword;
            Pawn p = pawn;
            Hediff me = this;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (s == null || p.Dead) return;
                if (p.equipment.Primary != null) p.equipment.TryTransferEquipmentToContainer(p.equipment.Primary, p.inventory.innerContainer);
                sword = null;
                p.health.RemoveHediff(me);
                p.equipment.AddEquipment((ThingWithComps)s);
                if (p.Spawned) SpellFx.Burst(p.DrawPos, p.Map, Dreaming ? new Color(0.9f, 0.75f, 1f) : new Color(1f, 0.85f, 0.6f), 4, 0.5f, 1.4f);
            });
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            // With its wielder gone, it falls out of the sky (or the dream) where they lie.
            Thing s = sword;
            sword = null;
            Map map = pawn.MapHeld;
            IntVec3 at = pawn.PositionHeld;
            if (s != null && map != null) WitchFactorComponent.Instance?.Defer(() => GenPlace.TryPlaceThing(s, at, map, ThingPlaceMode.Near));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref sword, "sword");
            Scribe_Values.Look(ref lastDream, "lastDream", -1);
        }
    }

    // ───────────────────────── Sword abilities ─────────────────────────

    public class CompProperties_SwordArt : CompProperties_AbilityEffect
    {
        public string art;          // YangThrow, Sever, FlyingSlash, CutInstability
        public float damage = 30f;
        public float range = 30f;
        public CompProperties_SwordArt() => compClass = typeof(CompAbilityEffect_SwordArt);
    }

    public class CompAbilityEffect_SwordArt : CompAbilityEffect
    {
        public new CompProperties_SwordArt Props => (CompProperties_SwordArt)props;

        private static readonly string[] Unstable = { "RZ_FactorRejection", "RZ_OdDrain", "RZ_ShadowRecoil", "RZ_Overdrawn", "RZ_IdentityStrain", "RZ_Captivated", "RZ_DragonBloodCurse", "RZ_FiendToll", "RZ_YangFlame" };

        public override bool GizmoDisabled(out string reason)
        {
            if (!(parent.pawn.equipment?.Primary is EnchantedSword)) { reason = "RZ_Sword_NotHeld".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == "FlyingSlash" && parent.pawn.Spawned) GenDraw.DrawLineBetween(parent.pawn.DrawPos, target.CenterVector3, SimpleColor.Red);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            ThingDef weapon = c.equipment?.Primary?.def;
            switch (Props.art)
            {
                case "YangThrow":
                    // Thrown, it strikes, and it's back in the hand the moment it's called.
                    if (target.Pawn is Pawn tp)
                    {
                        float might = Bloodlines.YangMight(c);
                        tp.TakeDamage(new DamageInfo(DamageDefOf.Burn, Props.damage * might, 0.8f, -1f, c, null, weapon));
                        EnchantedSwords.Flame(tp, c, 0.35f * might);
                    }
                    if (map != null)
                    {
                        foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(c.Position, target.Cell)) if (Rand.Chance(0.5f)) FleckMaker.ThrowFireGlow(cell.ToVector3Shifted(), map, 0.9f);
                        FleckMaker.ThrowMicroSparks(target.CenterVector3, map);
                    }
                    break;
                case "Sever":
                    if (!(target.Pawn is Pawn sp)) break;
                    int cut = 0;
                    foreach (Hediff h in sp.health.hediffSet.hediffs.ToList())
                    {
                        if (h is Hediff_Curse || h is Hediff_Collared || h is Hediff_DemonControlled || h.def.defName == "RZ_RingCurse" || h.def.defName == "RZ_OvereatingBite" || h.def.defName == "RZ_SoulLink")
                        {
                            if (h is Hediff_DemonControlled && sp.Faction != null && sp.Faction != c.Faction) continue;
                            if (h is Hediff_DemonControlled) sp.SetFaction(null);
                            sp.health.RemoveHediff(h);
                            cut++;
                        }
                    }
                    if (cut == 0 && sp.HostileTo(c))
                    {
                        // Nothing to sever but the point of the thing itself.
                        var di = new DamageInfo(DamageDefOf.Cut, Props.damage, 1f, -1f, c, null, weapon);
                        di.SetIgnoreArmor(true);
                        sp.TakeDamage(di);
                    }
                    else Messages.Message("RZ_Fiend_Severed".Translate(sp.Named("PAWN"), cut), sp, MessageTypeDefOf.PositiveEvent, false);
                    EnchantedSwords.Toll(c, 0.3f, 0.35f);
                    break;
                case "FlyingSlash":
                    if (map == null) break;
                    Vector3 dir = (target.Cell - c.Position).ToVector3().normalized;
                    IntVec3 end = (c.Position.ToVector3Shifted() + dir * Props.range).ToIntVec3().ClampInsideMap(map);
                    var seen = new HashSet<Thing>();
                    foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(c.Position, end))
                    {
                        if (!cell.InBounds(map)) continue;
                        if (Rand.Chance(0.35f)) FleckMaker.ThrowAirPuffUp(cell.ToVector3Shifted(), map);
                        foreach (Thing t in cell.GetThingList(map).ToList())
                        {
                            if (t == c || !seen.Add(t) || t.Destroyed) continue;
                            if (t is Pawn p && p.HostileTo(c)) { var di = new DamageInfo(DamageDefOf.Cut, Props.damage, 1f, -1f, c, null, weapon); di.SetIgnoreArmor(true); p.TakeDamage(di); }
                            else if (t is Building || t is Plant) t.TakeDamage(new DamageInfo(DamageDefOf.Cut, Props.damage * 6f, 1f, -1f, c, null, weapon));
                        }
                    }
                    EnchantedSwords.Toll(c, 0.2f, 0.25f);
                    break;
                case "CutInstability":
                    if (!(target.Pawn is Pawn ip)) break;
                    int n = 0;
                    foreach (Hediff h in ip.health.hediffSet.hediffs.ToList())
                        if (Unstable.Contains(h.def.defName)) { ip.health.RemoveHediff(h); n++; }
                    Hediff_Gate g = ManaUtility.GateOf(ip);
                    if (g != null && !g.broken && g.damage > 0f) { g.Mend(1f); n++; }
                    if (ip.MentalState != null && !ip.InAggroMentalState) { ip.MentalState.RecoverFromState(); n++; }
                    Messages.Message("RZ_Dream_Cut".Translate(ip.Named("PAWN"), n), ip, n > 0 ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent, false);
                    if (map != null) SpellFx.Burst(ip.DrawPos, map, new Color(0.9f, 0.75f, 1f), 4, 0.4f, 1.2f);
                    break;
            }
        }
    }

    // ───────────────────────── Bookkeeping ─────────────────────────

    /// <summary>Each Enchanted Sword exists only once. This remembers which ones the world has already seen.</summary>
    public class EnchantedSwordComponent : GameComponent
    {
        public HashSet<string> made = new HashSet<string>();
        public static EnchantedSwordComponent Instance => Current.Game?.GetComponent<EnchantedSwordComponent>();
        public EnchantedSwordComponent(Game game) { }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref made, "made", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) made ??= new HashSet<string>();
        }
    }

    /// <summary>The blade wants blood. Fed, its wielder feels it purr; starved, it gnaws at them.</summary>
    public class ThoughtWorker_SwordHunger : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            EnchantedSword s = EnchantedSwords.Held(p);
            if (s == null) return ThoughtState.Inactive;
            float days = s.Sword.DaysHungry;
            if (days < 2f) return ThoughtState.ActiveAtStage(0);
            if (days < 5f) return ThoughtState.Inactive;
            return ThoughtState.ActiveAtStage(days < 10f ? 1 : 2);
        }
    }

    public class StockGenerator_EnchantedSword : StockGenerator
    {
        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (!Rand.Chance(RZMod.Settings.swordTraderChance)) yield break;
            Thing s = EnchantedSwords.MakeUnseen();
            if (s != null) yield return s;
        }

        public override bool HandlesThingDef(ThingDef d) => EnchantedSwords.All.Contains(d);
    }

    [StaticConstructorOnStartup]
    public static class EnchantedSwordInjector
    {
        static EnchantedSwordInjector()
        {
            foreach (TraderKindDef t in DefDatabase<TraderKindDef>.AllDefsListForReading)
            {
                if (t.stockGenerators == null || t.defName.IndexOf("Exotic", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var gen = new StockGenerator_EnchantedSword();
                gen.ResolveReferences(t);
                t.stockGenerators.Add(gen);
            }
        }
    }
}
