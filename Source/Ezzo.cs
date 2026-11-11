using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // Ezzo Cadner, and the rest of what was missing.
    //  - Ezzo's magic: El Shiha (water that binds), silencing magic (a voice too high to hear: no incantation, no spell),
    //    and magic composition rewriting (take a spell apart mid-flight and drink it as mana; a rewritten spell also slips
    //    past Reinhard's Excess Mana Circulation). The White Fox's Nest meteor pulls people into trials. A mask woven with
    //    cognitive disruption hides who you are, from Gluttony too.
    //  - Ezzo himself comes for the colony's best mage's colour title, the way he came for Roswaal's.
    //  - Al Karum: a point of crushing gravity that drags everything in.
    //  - The Magia Railgun: Al and the dragon he filled, together, firing a scale shaped like a blade.
    //  - Grimm's shield: the Zergev Squadron's tower shields; Grimm turned Sphinx's Al Jiwald back on her with one.
    //  - Libre Fermi, puppeted by Sphinx, whose soul comes back at the end.

    [DefOf]
    public static class RZ_EzzoDefOf
    {
        public static HediffDef RZ_LibreCorpse, RZ_NestKeeper;
        public static ThingDef RZ_TowerShield, RZ_DisruptionMask, RZ_WhiteFoxNest, RZ_FoxNestTrial, RZ_TwinBlade;
        public static AbilityDef RZ_MagiaRailgun;
        public static ThoughtDef RZ_NestPassed, RZ_NestFailed;
        static RZ_EzzoDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_EzzoDefOf));
    }

    public static class Legacy
    {
        public static bool Rewriting(Pawn p) => RZ_LegacyDefOf.RZ_MagicRewriting != null && p?.health?.hediffSet?.HasHediff(RZ_LegacyDefOf.RZ_MagicRewriting) == true;

        public static bool Masked(Pawn p) => RZ_EzzoDefOf.RZ_DisruptionMask != null && p?.apparel?.WornApparel.Any(a => a.def == RZ_EzzoDefOf.RZ_DisruptionMask) == true;

        /// <summary>Whoever filled a husk can fire the Magia Railgun with it.</summary>
        public static void Sync(Pawn p)
        {
            AbilityDef a = RZ_EzzoDefOf.RZ_MagiaRailgun;
            if (a == null || p.abilities == null || !p.IsColonist) return;
            bool want = Readers().Contains(p);
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        private static readonly HashSet<Pawn> readers = new HashSet<Pawn>();
        private static int readersAt = -9999;

        /// <summary>Everyone who has filled a husk that's still alive (looked up once every ten seconds, not per colonist).</summary>
        private static HashSet<Pawn> Readers()
        {
            int now = Find.TickManager.TicksGame;
            if (now - readersAt < 600 && now >= readersAt) return readers;
            readersAt = now;
            readers.Clear();
            foreach (Pawn d in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
                if (d.RaceProps.Animal && d.health?.hediffSet?.GetFirstHediff<Hediff_HuskOverwritten>()?.reader is Pawn r) readers.Add(r);
            return readers;
        }

        public static Pawn RailgunDragon(Pawn reader, bool nearby)
        {
            if (reader == null || !Readers().Contains(reader)) return null;   // cheap check first: this runs every frame for the gizmo
            IEnumerable<Pawn> pool = nearby ? reader.Map?.mapPawns.AllPawnsSpawned ?? Enumerable.Empty<Pawn>() : PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive;
            return pool.FirstOrDefault(d => d.health?.hediffSet?.GetFirstHediff<Hediff_HuskOverwritten>()?.reader == reader && !d.Dead
                && (!nearby || d.Position.InHorDistOf(reader.Position, 30f)));
        }

        /// <summary>Damage: composition rewriting drinks spells; Grimm's shield turns them back; Libre's blade poisons.</summary>
        public static void PreHit(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            bool magic = dinfo.Def.HasModExtension<MagicDamage>();
            Pawn att = dinfo.Instigator as Pawn;
            if (magic && Rewriting(victim))
            {
                Need_Mana n = ManaUtility.GateOf(victim)?.Need;
                if (n != null) n.CurLevel = Mathf.Min(n.MaxLevel, n.CurLevel + dinfo.Amount / 80f);
                if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Rewritten".Translate(), new Color(0.6f, 0.95f, 0.75f), 2f);
                absorbed = true;
                return;
            }
            Apparel shield = victim.apparel?.WornApparel.FirstOrDefault(x => x.def == RZ_EzzoDefOf.RZ_TowerShield);
            if (shield != null && att != null && !att.Position.InHorDistOf(victim.Position, 2.5f))
            {
                if (magic && Rand.Chance(0.5f))
                {
                    // Turned back on whoever cast it, as Grimm turned Sphinx's heat rays into the ceiling.
                    float amt = dinfo.Amount * 0.5f;
                    Pawn a = att;
                    DamageDef d = dinfo.Def;
                    WitchFactorComponent.Instance?.Defer(() => { if (!a.Dead) a.TakeDamage(new DamageInfo(d, amt, 0.3f, -1f, victim)); });
                    if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_ShieldReflect".Translate(), new Color(0.9f, 0.85f, 0.6f), 2f);
                    shield.HitPoints = Mathf.Max(1, shield.HitPoints - 4);
                    absorbed = true;
                    return;
                }
                if (!magic && dinfo.Weapon != null && dinfo.Weapon.IsRangedWeapon && Rand.Chance(0.3f))
                {
                    shield.HitPoints = Mathf.Max(1, shield.HitPoints - 2);
                    if (victim.Spawned && Rand.Chance(0.3f)) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_ShieldBlock".Translate(), new Color(0.9f, 0.85f, 0.6f), 1.6f);
                    absorbed = true;
                    return;
                }
            }
            // A snake person's blade: Libre's venom.
            if (att != null && RZ_EzzoDefOf.RZ_LibreCorpse != null && att.health.hediffSet.HasHediff(RZ_EzzoDefOf.RZ_LibreCorpse) && !victim.Dead)
                HealthUtility.AdjustSeverity(victim, HediffDefOf.ToxicBuildup, 0.05f);
        }
    }

    // ───────────────────────── spells ─────────────────────────

    public enum LegacySpell { AlKarum, Silence, Rewrite }

    public class CompProperties_LegacySpell : CompProperties_AbilityEffect
    {
        public LegacySpell spell;
        public float radius = 5.9f, damage = 40f;
        public CompProperties_LegacySpell() => compClass = typeof(CompAbilityEffect_LegacySpell);
    }

    public class CompAbilityEffect_LegacySpell : CompAbilityEffect
    {
        public new CompProperties_LegacySpell Props => (CompProperties_LegacySpell)props;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.spell == LegacySpell.AlKarum) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            switch (Props.spell)
            {
                case LegacySpell.AlKarum: BlackHole(c, map, target.Cell); break;
                case LegacySpell.Silence:
                    if (target.Pawn is Pawn s && RZ_SideDefOf.RZ_Silenced != null)
                    {
                        SideStories.Refresh(s, RZ_SideDefOf.RZ_Silenced, 1200);
                        MoteMaker.ThrowText(s.DrawPos, map, "RZ_Silenced".Translate(), new Color(1f, 0.95f, 0.75f), 2f);
                    }
                    break;
                case LegacySpell.Rewrite:
                    SideStories.Refresh(c, RZ_LegacyDefOf.RZ_MagicRewriting, 900);
                    break;
            }
        }

        /// <summary>Al Karum: gravity gathered to a point. Everything hostile nearby is dragged in and crushed.</summary>
        private void BlackHole(Pawn c, Map map, IntVec3 at)
        {
            var caught = GenRadial.RadialDistinctThingsAround(at, map, Props.radius, true).OfType<Pawn>().Where(p => p != c && !p.Dead && p.HostileTo(c)).ToList();
            for (int step = 1; step <= 4; step++)
            {
                int s = step;
                WitchFactorComponent.Instance?.After(s * 15, () =>
                {
                    foreach (Pawn p in caught.Where(p => p.Spawned && !p.Dead))
                    {
                        IntVec3 next = p.Position + new IntVec3(System.Math.Sign(at.x - p.Position.x), 0, System.Math.Sign(at.z - p.Position.z));
                        if (next.InBounds(map) && next.Walkable(map)) { p.Position = next; p.Notify_Teleported(true, false); }
                        if (s == 4) p.TakeDamage(new DamageInfo(DamageDefOf.Crush, Props.damage, 0.8f, -1f, c));
                    }
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(0.12f, 0.02f, 0.18f), radius = 1.2f + 0.3f * s, smoke = new Color(0.02f, 0f, 0.04f, 0.9f) });
                });
            }
        }
    }

    /// <summary>The Magia Railgun: the filled dragon's scale, molded into a blade and fired along a rail of purple lightning.</summary>
    public class CompProperties_MagiaRailgun : CompProperties_AbilityEffect
    {
        public CompProperties_MagiaRailgun() => compClass = typeof(CompAbilityEffect_MagiaRailgun);
    }

    public class CompAbilityEffect_MagiaRailgun : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            if (Legacy.RailgunDragon(parent.pawn, true) == null) { reason = "RZ_RailgunNoDragon".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn, d = Legacy.RailgunDragon(c, true);
            Map map = c.Map;
            if (d == null || map == null) return;
            Vector3 from = d.DrawPos, dir = FxMath.Flat(target.CenterVector3 - from).normalized;
            var hit = new HashSet<Thing>();
            for (float s = 1f; s <= 40f; s += 0.5f)
            {
                IntVec3 cell = (from + dir * s).ToIntVec3();
                if (!cell.InBounds(map)) break;
                foreach (Thing t in cell.GetThingList(map).ToList())
                {
                    if (t == c || t == d || !hit.Add(t)) continue;
                    if (t is Pawn p && !p.HostileTo(c)) continue;
                    if (t is Pawn || t is Building) t.TakeDamage(new DamageInfo(DamageDefOf.Cut, 110f, 1.5f, -1f, c));
                }
            }
            if (FxManager.On)
            {
                FxManager.Add(map, new FxBeam { from = from, to = from + dir * 40f, col = new Color(0.75f, 0.45f, 1f), width = 0.25f, life = 0.6f, impact = true });
                FxManager.Shake(3f);
            }
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    // ───────────────────────── the White Fox's Nest ─────────────────────────

    /// <summary>Ezzo's meteor: it takes up to two people into trials built from its owner's own magic. Nobody dies in there.</summary>
    public class CompTargetEffect_FoxNest : CompTargetEffect
    {
        public override void DoEffectOn(Pawn user, Thing target)
        {
            if (!(target is Pawn t) || !t.Spawned) return;
            Map map = t.Map;
            IntVec3 at = t.Position;
            var nest = (FoxNestTrial)ThingMaker.MakeThing(RZ_EzzoDefOf.RZ_FoxNestTrial);
            nest.sealedAt = Find.TickManager.TicksGame;
            nest.releaseAt = nest.sealedAt + 10000;
            nest.keeper = user;
            foreach (Pawn p in new[] { t }.Concat(GenAdj.CellsAdjacent8Way(t).Where(c => c.InBounds(map)).Select(c => c.GetFirstPawn(map)).Where(p => p != null && p != user && p.RaceProps.Humanlike)).Distinct().Take(2).ToList())
            {
                p.jobs?.StopAll();
                p.DeSpawn(DestroyMode.Vanish);
                if (!nest.inner.TryAdd(p)) GenSpawn.Spawn(p, at, map);
            }
            if (nest.inner.Count == 0) return;
            GenSpawn.Spawn(nest, at, map);
            // Whoever holds the nest can't cast while a trial runs, or it lets them go.
            SideStories.Refresh(user, RZ_EzzoDefOf.RZ_NestKeeper, 10000);
            Messages.Message("RZ_FoxNestTaken".Translate(user.Named("PAWN"), nest.Names), nest, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    public class FoxNestTrial : OlShamakOrb
    {
        public int releaseAt;
        public Pawn keeper;
        protected override bool Breakable => false;

        public override void TickRare()
        {
            base.TickRare();
            if (inner.Count == 0) { if (!Destroyed) Destroy(); return; }
            // The keeper used magic: the trial lets everyone go early.
            bool broken = keeper != null && (keeper.Dead || !keeper.health.hediffSet.HasHediff(RZ_EzzoDefOf.RZ_NestKeeper));
            if (Find.TickManager.TicksGame >= releaseAt || broken) Release(true);
        }

        public override void Release(bool destroy)
        {
            // Each comes out having passed or failed the trial set for them.
            foreach (Pawn p in inner.InnerListForReading.ToList())
            {
                float s = p.skills == null ? 0f : (p.skills.GetSkill(SkillDefOf.Intellectual).Level + p.skills.GetSkill(SkillDefOf.Melee).Level) / 2f;
                bool pass = Rand.Chance(Mathf.Clamp(0.15f + s * 0.05f, 0.1f, 0.9f));
                if (pass)
                {
                    p.skills?.Learn(SkillDefOf.Intellectual, 2500f, true);
                    p.skills?.Learn(SkillDefOf.Melee, 2500f, true);
                    if (RZ_EzzoDefOf.RZ_NestPassed != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EzzoDefOf.RZ_NestPassed);
                }
                else if (RZ_EzzoDefOf.RZ_NestFailed != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EzzoDefOf.RZ_NestFailed);
            }
            if (keeper?.health?.hediffSet?.GetFirstHediffOfDef(RZ_EzzoDefOf.RZ_NestKeeper) is Hediff h) keeper.health.RemoveHediff(h);
            base.Release(destroy);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref releaseAt, "releaseAt");
            Scribe_References.Look(ref keeper, "keeper");
        }
    }

    /// <summary>Casting anything while keeping the nest lets the trial go.</summary>
    [HarmonyLib.HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_NestKeeperCasts
    {
        public static void Postfix(Ability __instance)
        {
            Pawn p = __instance?.pawn;
            if (p == null || RZ_EzzoDefOf.RZ_NestKeeper == null || __instance.def.GetModExtension<SpellInfo>() == null) return;
            Hediff h = p.health?.hediffSet?.GetFirstHediffOfDef(RZ_EzzoDefOf.RZ_NestKeeper);
            if (h != null) p.health.RemoveHediff(h);
        }
    }

    // ───────────────────────── Ezzo comes for a title ─────────────────────────

    public class IncidentWorker_EzzoChallenge : IncidentWorker
    {
        private static Pawn Mage(Map map) =>
            map.mapPawns.FreeColonistsSpawned.Where(p => ManaUtility.GateOf(p) != null)
                .OrderByDescending(p => p.health.hediffSet.HasHediff(RZ_LugDefOf.RZ_ColorTitle) ? 10 : 0)
                .ThenByDescending(p => ManaUtility.GateOf(p).aptitude).FirstOrDefault();

        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZMod.Settings.mana && parms.target is Map m && Mage(m) is Pawn p && (ManaUtility.GateOf(p).aptitude >= 3 || p.health.hediffSet.HasHediff(RZ_LugDefOf.RZ_ColorTitle));

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Pawn mage = Mage(map);
            if (mage == null) return false;
            Hediff_Gate g = ManaUtility.GateOf(mage);
            float chance = Mathf.Clamp(0.15f + 0.12f * g.aptitude + 0.02f * mage.skills.GetSkill(SkillDefOf.Intellectual).Level, 0.1f, 0.9f);
            bool won = Rand.Chance(chance);
            RZSfx.Play("Clash", map, mage.DrawPos);
            RZSfx.Play("HitLight", map, mage.DrawPos, 0.35f, 0.7f);
            var node = new DiaNode((won ? "RZ_EzzoWon" : "RZ_EzzoLost").Translate(mage.Named("PAWN")));
            if (won)
            {
                node.options.Add(new DiaOption("RZ_EzzoInvite".Translate()) { action = () => Join(map), resolveTree = true });
                node.options.Add(new DiaOption("RZ_EzzoTheories".Translate())
                {
                    action = () =>
                    {
                        // He leaves his unpublished theories: every caster here learns from them.
                        foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                            if (ManaUtility.GateOf(p) is Hediff_Gate pg) foreach (ManaElement e in pg.elements.ToList()) { pg.practice.TryGetValue(e, out float v); pg.practice[e] = v + 300f; pg.RefreshSpells(true); }
                    },
                    resolveTree = true
                });
            }
            else
            {
                mage.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EzzoDefOf.RZ_NestFailed);
                node.options.Add(new DiaOption("RZ_EzzoBye".Translate()) { resolveTree = true });
            }
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_EzzoTitle".Translate()));
            return true;
        }

        private static void Join(Map map)
        {
            Pawn e = SideStories.Generate(PawnKindDefOf.Colonist, Faction.OfPlayer, Gender.Male, Rand.Range(27f, 29f), false);
            if (e == null) return;
            e.Name = new NameTriple("Ezzo", "Ezzo", "Cadner");
            SideStories.Hair(e, new Color(0.25f, 0.5f, 0.35f));
            if (ModsConfig.BiotechActive && RZ_DemiDefOf.RZ_Dwarf != null && e.genes != null && !e.genes.HasActiveGene(RZ_DemiDefOf.RZ_Dwarf)) e.genes.AddGene(RZ_DemiDefOf.RZ_Dwarf, true);
            Hediff_Gate old = ManaUtility.GateOf(e);
            if (old != null) e.health.RemoveHediff(old);
            Hediff dormant = e.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_GateDormant);
            if (dormant != null) e.health.RemoveHediff(dormant);
            ManaUtility.MakeCaster(e, 4);
            if (ManaUtility.GateOf(e) is Hediff_Gate g)
            {
                g.elements.Clear();
                g.elements.AddRange(new[] { ManaElement.Fire, ManaElement.Water, ManaElement.Wind, ManaElement.Earth, ManaElement.Yin, ManaElement.Yang });
                foreach (ManaElement el in g.elements) g.practice[el] = 1500f;
                g.RefreshSpells(false);
            }
            SideStories.Skill(e, SkillDefOf.Intellectual, 6, 14);
            SideStories.Trait(e, DefDatabase<TraitDef>.GetNamedSilentFail("RZ_P_CraftPride"));
            if (RZ_EzzoDefOf.RZ_WhiteFoxNest != null) e.inventory?.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_EzzoDefOf.RZ_WhiteFoxNest));
            Thrones.Join(e, map);
            Find.LetterStack.ReceiveLetter("RZ_EzzoJoinedLabel".Translate(), "RZ_EzzoJoined".Translate(), LetterDefOf.PositiveEvent, e);
        }
    }

    // ───────────────────────── Libre Fermi ─────────────────────────

    /// <summary>
    /// Libre Fermi, the snake man who wanted reconciliation, killed by Sphinx and made her puppet. His body regenerates as a
    /// snake person's does, and his twin-bladed sword is poisoned. Beaten down far enough, the soul comes back for a moment:
    /// he turns on the people who came with him, and then he's ash.
    /// </summary>
    public class IncidentWorker_LibreCorpse : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => RZMod.Settings.undead && parms.target is Map m && Thrones.HostileFor(null) != null;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Slasher") ?? PawnKindDefOf.Villager;
            Faction f = Thrones.HostileFor(null);
            Pawn libre = SideStories.Generate(kind, f, Gender.Male, 40f);
            if (libre == null) return false;
            libre.Name = new NameTriple("Libre", "Libre", "Fermi");
            SideStories.Skill(libre, SkillDefOf.Melee, 8, 17);
            if (RZ_EzzoDefOf.RZ_TwinBlade != null) SideStories.Equip(libre, RZ_EzzoDefOf.RZ_TwinBlade);
            libre.health.AddHediff(RZ_EzzoDefOf.RZ_LibreCorpse);
            if (libre.story != null) libre.story.skinColorOverride = new Color(0.45f, 0.62f, 0.4f);
            List<Pawn> came = Thrones.Band(map, libre, f, 0.6f);
            if (came == null) return false;
            Find.LetterStack.ReceiveLetter("RZ_LibreLabel".Translate(), "RZ_Libre".Translate(), LetterDefOf.ThreatBig, libre);
            return true;
        }
    }

    public class Hediff_LibreCorpse : HediffWithComps
    {
        public bool returned;
        public int ashAt = -1;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Dead) return;
            if (pawn.IsHashIntervalTick(90, delta))
            {
                // A snake person's body knits itself back together.
                Hediff_Injury worst = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).OrderByDescending(i => i.Severity).FirstOrDefault();
                if (worst != null) worst.Heal(2f);
            }
            if (!returned && pawn.health.summaryHealth.SummaryHealthPercent < 0.45f)
            {
                // The soul comes back, for long enough to settle a debt.
                returned = true;
                ashAt = Find.TickManager.TicksGame + 1800;
                pawn.SetFaction(Faction.OfPlayer);
                pawn.mindState?.mentalStateHandler?.Reset();
                RZSfx.Play("Heartbeat", pawn.Map, pawn.DrawPos);
                Find.LetterStack.ReceiveLetter("RZ_LibreReturnsLabel".Translate(), "RZ_LibreReturns".Translate(), LetterDefOf.NeutralEvent, pawn);
            }
            if (returned && Find.TickManager.TicksGame >= ashAt)
            {
                Map map = pawn.Map;
                IntVec3 at = pawn.Position;
                ThingWithComps blade = pawn.equipment?.Primary;
                if (blade != null) { pawn.equipment.Remove(blade); GenPlace.TryPlaceThing(blade, at, map, ThingPlaceMode.Near); }
                FilthMaker.TryMakeFilth(at, map, ThingDefOf.Filth_Ash, 4);
                RZSfx.Play("Curse", map, pawn.DrawPos);
                Messages.Message("RZ_LibreAsh".Translate(), new TargetInfo(at, map), MessageTypeDefOf.NeutralEvent, false);
                pawn.Destroy(DestroyMode.Vanish);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref returned, "returned");
            Scribe_Values.Look(ref ashAt, "ashAt", -1);
        }
    }
}
