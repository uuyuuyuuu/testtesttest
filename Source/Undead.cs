using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ReZeroAuthorities
{
    // The undead of the Sacrament of the Immortal King, a forbidden art only someone born with the aptitude can cast.
    //  - Corpse soldiers (the incomplete Sacrament): the body raised without its soul. No pain, no needs, no blood
    //    to lose; weaker than in life; simple labour and fighting only. They wither over a couple of weeks and fall to
    //    ash when destroyed. One can be named the core: it fights nearly as it did in life, and while it stands, each
    //    soldier that falls makes the rest stronger.
    //  - Zombies (the perfected Sacrament, with restoration magic): the soul called into a vessel of earth that copies
    //    the dead exactly, pale and cracked. A corebug somewhere in the body holds it together: hit anywhere else and
    //    it barely notices and knits itself back; hit the corebug and it crumbles. While whoever cast it lives, a
    //    crumbled zombie re-forms (at a cost in their mana), remembering everything. Fire and yin magic tear through
    //    them; wind and ice do little. Only the Yang Sword's flames, Gluttony eating them, or the Fiend Sword cutting
    //    them back to their living form (after which they burn out within a day) end one for good.
    //  - Parasite zombies: Sphinx's parasites, drunk in water. They grow for days (treatable, like a disease); in a
    //    grown man or an animal they take the body over, bloodless and tentacled, slowly rotting. In women and
    //    children they just sit, dormant.

    [DefOf]
    public static class RZ_UndeadDefOf
    {
        public static TraitDef RZ_ImmortalKing;
        public static HediffDef RZ_CorpseSoldier;
        public static HediffDef RZ_CoreSoldier;
        public static HediffDef RZ_FallenKin;
        public static HediffDef RZ_CorebugZombie;
        public static HediffDef RZ_ParasiteZombie;
        public static HediffDef RZ_ParasiteInfection;
        public static HediffDef RZ_ParasiteDormant;
        public static HediffDef RZ_Embers;
        static RZ_UndeadDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_UndeadDefOf));
    }

    public enum UndeadKind { CorpseSoldier, Zombie, Parasite }

    public static class PawnCopy
    {
        /// <summary>A new pawn exactly like another: looks, name, skills, traits (as filtered), and copies of their gear.</summary>
        public static Pawn Make(Pawn c, Faction faction, List<Thing> made, System.Func<TraitDef, bool> keepTrait = null, bool gear = true)
        {
            Pawn k;
            try
            {
                k = PawnGenerator.GeneratePawn(new PawnGenerationRequest(c.kindDef, faction, PawnGenerationContext.NonPlayer,
                    fixedGender: c.gender, fixedBiologicalAge: c.ageTracker.AgeBiologicalYearsFloat, fixedChronologicalAge: c.ageTracker.AgeChronologicalYearsFloat,
                    canGeneratePawnRelations: false, mustBeCapableOfViolence: true, forceGenerateNewPawn: true,
                    forcedXenotype: ModsConfig.BiotechActive ? c.genes?.Xenotype : null));
            }
            catch { return null; }
            if (c.Name != null) k.Name = SlothUtility.CopyName(c.Name);
            LustUtility.CopyLook(k, c);
            if (c.skills != null && k.skills != null) SlothUtility.CopySkills(c, k);
            if (k.story != null && c.story != null)
            {
                foreach (Trait t in k.story.traits.allTraits.ToList()) k.story.traits.RemoveTrait(t);
                foreach (Trait t in c.story.traits.allTraits)
                    if ((keepTrait == null || keepTrait(t.def)) && !t.def.HasModExtension<DivineProtectionExt>()) k.story.traits.GainTrait(new Trait(t.def, t.Degree, true));
            }
            if (k.apparel != null)
            {
                k.apparel.DestroyAll();
                if (gear)
                    foreach (Apparel a in c.apparel?.WornApparel ?? new List<Apparel>())
                    {
                        if (a.TryGetComp<CompEnchantedSword>() != null) continue;
                        Apparel copy = (Apparel)ThingMaker.MakeThing(a.def, a.Stuff);
                        if (a.TryGetQuality(out QualityCategory q)) copy.TryGetComp<CompQuality>()?.SetQuality(q, null);
                        if (!ApparelUtility.HasPartsToWear(k, a.def) || !k.apparel.CanWearWithoutDroppingAnything(a.def)) { copy.Destroy(); continue; }
                        k.apparel.Wear(copy, false, true);
                        made?.Add(copy);
                    }
            }
            if (k.equipment != null)
            {
                k.equipment.DestroyAllEquipment();
                ThingWithComps w = c.equipment?.Primary;
                if (gear && w != null && !(w is EnchantedSword))
                {
                    var copy = (ThingWithComps)ThingMaker.MakeThing(w.def, w.Stuff);
                    if (w.TryGetQuality(out QualityCategory q)) copy.TryGetComp<CompQuality>()?.SetQuality(q, null);
                    k.equipment.AddEquipment(copy);
                    made?.Add(copy);
                }
            }
            k.inventory?.DestroyAll();
            // Their Gate too: the same elements, the same practice, the same spells.
            Hediff_Gate g = ManaUtility.GateOf(c);
            if (g != null && !g.broken)
            {
                Hediff_Gate old = ManaUtility.GateOf(k);
                if (old != null) k.health.RemoveHediff(old);
                ManaUtility.MakeCaster(k, g.aptitude);
                Hediff_Gate kg = ManaUtility.GateOf(k);
                if (kg != null)
                {
                    kg.aptitude = g.aptitude;
                    kg.elements.Clear(); kg.elements.AddRange(g.elements);
                    kg.practice.Clear(); foreach (KeyValuePair<ManaElement, float> e in g.practice) kg.practice[e.Key] = e.Value;
                    kg.grimoires.Clear(); kg.grimoires.AddRange(g.grimoires);
                    kg.RefreshSpells(false);
                }
            }
            if (k.needs != null) foreach (Need n in k.needs.AllNeeds) n.CurLevelPercentage = 1f;
            return k;
        }

        public static void Spawn(Pawn k, IntVec3 near, Map map, Pawn leader)
        {
            if (!CellFinder.TryFindRandomCellNear(near, map, 4, x => x.Standable(map) && x.GetFirstPawn(map) == null, out IntVec3 at)) at = near;
            GenSpawn.Spawn(k, at, map, Rot4.South);
            JoinSide(k, leader);
        }

        /// <summary>Into the leader's lord if there is one; a lone hostile gets its own assault.</summary>
        public static void JoinSide(Pawn k, Pawn leader)
        {
            if (!k.Spawned || k.Faction == null || k.Faction == Faction.OfPlayer) return;
            Lord l = leader?.GetLord();
            if (l != null && leader.Faction == k.Faction) { if (k.GetLord() != l) { k.GetLord()?.RemovePawn(k); l.AddPawn(k); } return; }
            if (k.GetLord() == null && k.Faction.HostileTo(Faction.OfPlayer))
                LordMaker.MakeNewLord(k.Faction, new LordJob_AssaultColony(k.Faction, canKidnap: false, canTimeoutOrFlee: false), k.Map, new List<Pawn> { k });
        }
    }

    public static class Undead
    {
        private static readonly SpellInfo Practice = new SpellInfo { element = ManaElement.Yin, anyElement = true };
        private static int nextSoul = 1;

        public static Hediff_Undead Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Undead>();
        public static bool Is(Pawn p) => Of(p) != null;
        public static int Sacrament(Pawn p) => !RZMod.Settings.undead || RZ_UndeadDefOf.RZ_ImmortalKing == null ? 0 : p?.story?.traits?.GetTrait(RZ_UndeadDefOf.RZ_ImmortalKing)?.Degree ?? 0;

        public static void Pay(Pawn p, float mana, float xp) => ManaUtility.GateOf(p)?.Cast(Practice, mana, xp);

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            int s = Sacrament(p);
            Set(p, new[] { "RZ_RaiseCorpse", "RZ_NameCore" }, s >= 1);
            Set(p, new[] { "RZ_Corebug", "RZ_DuplicateVessel", "RZ_SeedParasites" }, s >= 2);
            Sphinx.Sync(p);
            // An enemy necromancer raises whatever falls near them.
            if (s >= 1 && p.Spawned && !p.Downed && p.Faction != Faction.OfPlayer && p.HostileTo(Faction.OfPlayer) && (ManaUtility.GateOf(p)?.Mana ?? 0f) > 0.4f)
            {
                Corpse c = GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 14.9f, true).OfType<Corpse>()
                    .FirstOrDefault(x => x.InnerPawn != null && (x.InnerPawn.RaceProps.Humanlike || x.InnerPawn.BodySize >= 0.8f) && !x.IsDessicated());
                if (c != null)
                {
                    Pay(p, 0.4f, 10f);
                    if (s >= 2 && c.InnerPawn.RaceProps.Humanlike) MakeZombie(c.InnerPawn, p, c.Position, p.Map);
                    else Raise(c, p);
                }
            }
        }

        public static void Set(Pawn p, string[] names, bool want)
        {
            foreach (string n in names)
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a == null) continue;
                bool has = p.abilities.GetAbility(a, true) != null;
                if (want && !has) p.abilities.GainAbility(a);
                else if (!want && has) p.abilities.RemoveAbility(a);
            }
        }

        private static void Refresh(Pawn p)
        {
            p.needs?.AddOrRemoveNeedsAsAppropriate();
            p.Notify_DisabledWorkTypesChanged();
            LustUtility.Refresh(p);
        }

        public static int NewSoul() => (int)(Find.TickManager.TicksGame % 100000) * 100 + (nextSoul++ % 100);

        // ───────────────────────── Corpse soldiers ─────────────────────────

        /// <summary>The incomplete Sacrament: the body gets up again, without its soul.</summary>
        public static Pawn Raise(Corpse corpse, Pawn master)
        {
            Pawn p = corpse?.InnerPawn;
            if (p == null || !p.Dead) return null;
            Map map = corpse.MapHeld;
            IntVec3 at = corpse.PositionHeld;
            if (!ResurrectionUtility.TryResurrect(p, null)) return null;
            if (master != null && p.Faction != master.Faction) p.SetFaction(master.Faction);
            // The perfected art brings them back in their prime.
            if (Sacrament(master) >= 2 && p.RaceProps.Humanlike && p.ageTracker.AgeBiologicalYears > 30)
            {
                p.ageTracker.AgeBiologicalTicks = 25L * GenDate.TicksPerYear;
                foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => h.def.chronic).ToList()) p.health.RemoveHediff(h);
            }
            var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorpseSoldier, p);
            u.master = master;
            u.masterSoul = Of(master)?.soul ?? master?.thingIDNumber ?? 0;
            p.health.AddHediff(u);
            if (p.RaceProps.Humanlike && p.story != null) p.story.skinColorOverride = new Color(0.6f, 0.65f, 0.55f);
            Refresh(p);
            if (p.Spawned) PawnCopy.JoinSide(p, master);
            if (map != null && FxManager.On)
            {
                FxManager.Add(map, new FxSigil { at = at.ToVector3Shifted(), col = new Color(0.55f, 0.25f, 0.3f), radius = 1f, life = 1.4f });
                FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = 1f, col = new Color(0.2f, 0.15f, 0.18f, 0.6f), life = 1.6f });
            }
            return p;
        }

        /// <summary>A corpse soldier destroyed: it falls to ash. Sometimes, first, some lingering impulse.</summary>
        public static void Ash(Pawn dead, Hediff_Undead u)
        {
            Corpse c = dead.Corpse;
            Map map = c?.MapHeld;
            if (c != null && map != null)
            {
                IntVec3 at = c.PositionHeld;
                if (Rand.Chance(0.15f) && dead.RaceProps.Humanlike)
                    Messages.Message("RZ_LingeringImpulse".Translate(dead.Named("PAWN")), new TargetInfo(at, map), MessageTypeDefOf.NeutralEvent, false);
                c.Destroy();
                FilthMaker.TryMakeFilth(at, map, ThingDefOf.Filth_Ash, 3);
                if (FxManager.On) FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = 1f, col = new Color(0.45f, 0.43f, 0.42f, 0.6f), life = 1.8f });
            }
            if (u.master == null) return;
            // The core has fallen: the others are no stronger than corpses again. Otherwise the rest take up the fallen's share.
            List<Pawn> kin = Soldiers(u.master).ToList();
            if (u.core) foreach (Pawn k in kin) { Hediff f = k.health.hediffSet.GetFirstHediffOfDef(RZ_UndeadDefOf.RZ_FallenKin); if (f != null) k.health.RemoveHediff(f); }
            else if (kin.Any(k => Of(k).core))
                foreach (Pawn k in kin) { Hediff f = k.health.hediffSet.GetFirstHediffOfDef(RZ_UndeadDefOf.RZ_FallenKin) ?? k.health.AddHediff(RZ_UndeadDefOf.RZ_FallenKin); f.Severity = Mathf.Min(1f, f.Severity + 0.1f); }
        }

        public static IEnumerable<Pawn> Soldiers(Pawn master)
        {
            if (master?.MapHeld == null) yield break;
            foreach (Pawn p in master.MapHeld.mapPawns.AllPawnsSpawned)
                if (Of(p) is Hediff_Undead u && u.Kind == UndeadKind.CorpseSoldier && u.master == master) yield return p;
        }

        public static void NameCore(Pawn master, Pawn t)
        {
            foreach (Pawn k in Soldiers(master))
            {
                Hediff_Undead u = Of(k);
                u.core = k == t;
                Hediff c = k.health.hediffSet.GetFirstHediffOfDef(RZ_UndeadDefOf.RZ_CoreSoldier);
                if (u.core && c == null) k.health.AddHediff(RZ_UndeadDefOf.RZ_CoreSoldier);
                else if (!u.core && c != null) k.health.RemoveHediff(c);
            }
        }

        // ───────────────────────── Zombies ─────────────────────────

        /// <summary>The perfected Sacrament: the soul of the dead called into a vessel of earth that copies them exactly.</summary>
        public static Pawn MakeZombie(Pawn template, Pawn master, IntVec3 near, Map map, int soul = 0, int revives = 0)
        {
            if (template == null || map == null || !template.RaceProps.Humanlike) return null;
            var made = new List<Thing>();
            Pawn k = PawnCopy.Make(template, master?.Faction ?? template.Faction, made);
            if (k == null) return null;
            var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorebugZombie, k);
            u.master = master;
            u.masterSoul = Of(master)?.soul ?? master?.thingIDNumber ?? 0;
            u.soul = soul != 0 ? soul : NewSoul();
            u.revives = revives;
            u.made.AddRange(made);
            u.corePart = k.health.hediffSet.GetNotMissingParts().Where(x => x.coverageAbs > 0f && x.depth == BodyPartDepth.Outside || x.def == BodyPartDefOf.Heart)
                .RandomElementByWeightWithFallback(x => x.coverageAbs + 0.02f);
            k.health.AddHediff(u);
            if (k.story != null) k.story.skinColorOverride = new Color(0.86f, 0.85f, 0.82f);
            Refresh(k);
            PawnCopy.Spawn(k, near, map, master);
            if (FxManager.On)
            {
                FxManager.Add(map, new FxSigil { at = k.DrawPos, col = new Color(0.85f, 0.3f, 0.25f), radius = 1.1f, life = 1.4f });
                FxManager.Add(map, new FxMist { at = k.DrawPos, radius = 1.1f, col = new Color(0.5f, 0.4f, 0.3f, 0.6f), life = 1.6f });
            }
            return k;
        }

        /// <summary>Lamia's insight: the same soul spread over more vessels. Three at most.</summary>
        public static Pawn Duplicate(Pawn z, Pawn master)
        {
            Hediff_Undead u = Of(z);
            if (u == null || u.Kind != UndeadKind.Zombie || !z.Spawned) return null;
            if (z.Map.mapPawns.AllPawnsSpawned.Count(p => Of(p)?.soul == u.soul) >= 3) return null;
            return MakeZombie(z, u.master ?? master, z.Position, z.Map, u.soul, u.revives);
        }

        /// <summary>Whoever holds the Sacrament for this one, alive (or one of their own copies, if they're undead too).</summary>
        public static Pawn LivingMaster(Hediff_Undead u, Pawn except = null)
        {
            if (u.master != null && u.master != except && !u.master.Dead && !u.master.Destroyed) return u.master;
            if (u.masterSoul == 0) return null;
            foreach (Map m in Find.Maps)
                foreach (Pawn p in m.mapPawns.AllPawnsSpawned)
                    if (p != except && Of(p) is Hediff_Undead o && o.soul == u.masterSoul && !p.Dead && !o.crumbling) { u.master = p; return p; }
            return null;
        }

        /// <summary>The corebug is broken: the vessel crumbles to earth. If its maker lives, it forms again.</summary>
        public static void Crumble(Pawn z)
        {
            Hediff_Undead u = Of(z);
            if (u == null || z.Destroyed) return;
            Map map = z.MapHeld;
            IntVec3 at = z.PositionHeld;
            u.crumbling = true;
            Pawn master = LivingMaster(u, z);
            Pawn again = null;
            if (!u.ended && RZMod.Settings.undeadReform && master != null && map != null)
            {
                Pay(master, 0.25f, 4f);
                var made = new List<Thing>();
                again = PawnCopy.Make(z, z.Faction, made);
                if (again != null)
                {
                    var nu = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorebugZombie, again);
                    nu.master = master; nu.masterSoul = u.masterSoul; nu.soul = u.soul; nu.revives = u.revives + 1; nu.made.AddRange(made);
                    nu.corePart = again.health.hediffSet.GetNotMissingParts().Where(x => x.coverageAbs > 0f && x.depth == BodyPartDepth.Outside || x.def == BodyPartDefOf.Heart)
                        .RandomElementByWeightWithFallback(x => x.coverageAbs + 0.02f);
                    again.health.AddHediff(nu);
                    if (again.story != null) again.story.skinColorOverride = new Color(0.86f, 0.85f, 0.82f);
                }
            }
            if (map != null)
            {
                FilthMaker.TryMakeFilth(at, map, ThingDefOf.Filth_Dirt, 3);
                if (FxManager.On)
                {
                    FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(0.55f, 0.42f, 0.3f), radius = 0.9f, sparks = 10, smoke = new Color(0.45f, 0.38f, 0.3f, 0.6f) });
                    FxManager.Add(map, new FxMist { at = at.ToVector3Shifted(), radius = 1f, col = new Color(0.5f, 0.42f, 0.32f, 0.55f), life = 1.6f });
                }
                if (u.Kind == UndeadKind.Zombie) MoteMaker.ThrowText(at.ToVector3Shifted(), map, "RZ_Crumbled".Translate(), new Color(0.75f, 0.6f, 0.45f), 2f);
            }
            foreach (Thing t in u.made) if (t != null && !t.Destroyed) t.Destroy();
            z.equipment?.DestroyAllEquipment();
            z.apparel?.DestroyAll();
            z.inventory?.DestroyAll();
            z.Destroy(DestroyMode.Vanish);
            if (Find.WorldPawns.Contains(z)) Find.WorldPawns.RemoveAndDiscardPawnViaGC(z);
            if (again == null) return;
            Pawn a = again, m = master;
            // The earth gathers itself back up into them, a little while later.
            WitchFactorComponent.Instance?.After(1500, () =>
            {
                if (map.Disposed || !Find.Maps.Contains(map) || Undead.LivingMaster(Of(a)) == null) { Discard(a); return; }
                IntVec3 where = at.InBounds(map) ? at : map.Center;
                PawnCopy.Spawn(a, where, map, m.Spawned && m.Map == map ? m : null);
                MoteMaker.ThrowText(a.DrawPos, map, "RZ_Reformed".Translate(), new Color(0.85f, 0.4f, 0.3f), 2.5f);
                if (FxManager.On) FxManager.Add(map, new FxSigil { at = a.DrawPos, col = new Color(0.85f, 0.3f, 0.25f), radius = 1.1f, life = 1.4f });
            });
        }

        /// <summary>A vessel that was never placed: gone, with everything made for it.</summary>
        public static void Discard(Pawn a)
        {
            Hediff_Undead u = Of(a);
            if (u != null) foreach (Thing t in u.made) if (t != null && !t.Destroyed) t.Destroy();
            a.apparel?.DestroyAll();
            a.equipment?.DestroyAllEquipment();
            if (!a.Destroyed) a.Destroy(DestroyMode.Vanish);
            if (Find.WorldPawns.Contains(a)) Find.WorldPawns.RemoveAndDiscardPawnViaGC(a);
        }

        // ───────────────────────── Damage and death ─────────────────────────

        /// <summary>Damage on an undead. True when it's absorbed (or the vessel just crumbled).</summary>
        public static bool OnDamage(Pawn v, ref DamageInfo dinfo)
        {
            Hediff_Undead u = Of(v);
            if (u == null || dinfo.Def == null) return false;
            Pawn by = dinfo.Instigator as Pawn;
            CompEnchantedSword sw = by != null && !dinfo.Def.isRanged ? EnchantedSwords.Wielded(by) : null;
            ManaElement? el = dinfo.Def.GetModExtension<MagicDamage>()?.element;
            bool fire = dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn || el == ManaElement.Fire;
            if (u.Kind == UndeadKind.Zombie)
            {
                // The Yang Sword's flames scorch the soul itself: it won't come back.
                if (sw?.Kind == SwordKind.Yang) u.ended = true;
                // The Fiend Sword cuts them back to who they were. Not undead any more: running on embers.
                if (sw?.Kind == SwordKind.Fiend && !v.health.hediffSet.HasHediff(RZ_UndeadDefOf.RZ_Embers))
                {
                    u.ended = true;
                    v.health.AddHediff(RZ_UndeadDefOf.RZ_Embers);
                    if (v.story != null) { v.story.skinColorOverride = null; LustUtility.Refresh(v); }
                    if (v.Spawned) MoteMaker.ThrowText(v.DrawPos, v.Map, "RZ_CutBackToLife".Translate(), new Color(1f, 0.85f, 0.7f), 2.5f);
                }
                if (fire) dinfo.SetAmount(dinfo.Amount * 2f);
                else if (el == ManaElement.Yin) dinfo.SetAmount(dinfo.Amount * 3f);
                else if (el == ManaElement.Wind) dinfo.SetAmount(dinfo.Amount * 0.5f);
                else if (el == ManaElement.Water) dinfo.SetAmount(dinfo.Amount * 0.6f);
                // The corebug: hit it, and the vessel goes. Anywhere else, it hardly notices.
                if (CoreHit(v, u, dinfo) || fire && dinfo.Amount >= 25f && Rand.Chance(0.35f))
                {
                    Pawn z = v;
                    WitchFactorComponent.Instance?.Defer(() => Crumble(z));
                    return true;
                }
                dinfo.SetAmount(dinfo.Amount * (fire || el == ManaElement.Yin ? 0.8f : 0.35f));
                return false;
            }
            if (fire) dinfo.SetAmount(dinfo.Amount * 1.5f);
            if (el == ManaElement.Yin) dinfo.SetAmount(dinfo.Amount * 1.5f);
            return false;
        }

        private static bool CoreHit(Pawn v, Hediff_Undead u, DamageInfo dinfo)
        {
            if (u.corePart == null || dinfo.Amount < 4f) return false;
            BodyPartRecord hit = dinfo.HitPart;
            if (hit != null)
            {
                if (hit == u.corePart) return true;
                for (BodyPartRecord x = u.corePart.parent; x != null; x = x.parent) if (x == hit) return Rand.Chance(0.25f);
                return false;
            }
            return Rand.Chance(Mathf.Clamp(u.corePart.coverageAbs * 1.5f, 0.06f, 0.3f));
        }

        /// <summary>Kill on an undead: a zombie crumbles (and may re-form) instead of leaving a body.</summary>
        public static bool InterceptDeath(Pawn p)
        {
            Hediff_Undead u = Of(p);
            if (u == null || u.Kind != UndeadKind.Zombie) return false;
            if (u.crumbling) return true;
            u.crumbling = true;
            Pawn z = p;
            WitchFactorComponent.Instance?.Defer(() => Crumble(z));
            return true;
        }

        /// <summary>After a death: a corpse soldier falls to ash; in Sphinx's presence the dead may rise again as zombies.</summary>
        public static void OnDeath(Pawn dead, DamageInfo? dinfo)
        {
            Hediff_Undead u = Of(dead);
            if (u != null && u.Kind == UndeadKind.CorpseSoldier) { Ash(dead, u); return; }
            Sphinx.OnDeath(dead);
            if (u != null || !RZMod.Settings.undeadRise || !dead.RaceProps.Humanlike || dead.Corpse?.MapHeld == null) return;
            // Killed by a zombie, with a perfected Sacrament caster on the map: they rise for the other side.
            if (!(dinfo?.Instigator is Pawn by) || Of(by)?.Kind != UndeadKind.Zombie) return;
            Pawn master = LivingMaster(Of(by));
            if (master == null || Sacrament(master) < 2 || !Rand.Chance(0.5f)) return;
            // Someone at peace when they died doesn't come back.
            if ((dead.needs?.mood?.CurLevelPercentage ?? 0f) > 0.85f) return;
            Map map = dead.Corpse.MapHeld;
            IntVec3 at = dead.Corpse.PositionHeld;
            Pawn d = dead;
            WitchFactorComponent.Instance?.After(600, () =>
            {
                if (map.Disposed) return;
                Pawn z = MakeZombie(d, master, at, map);
                if (z != null && d.Faction == Faction.OfPlayer)
                    Find.LetterStack.ReceiveLetter("RZ_DeadRiseLabel".Translate(d.LabelShort), "RZ_DeadRise".Translate(d.Named("PAWN")), LetterDefOf.ThreatBig, z);
            });
        }

        // ───────────────────────── Parasites ─────────────────────────

        public static void Infect(Pawn p, Faction master)
        {
            if (p == null || p.Dead || !p.RaceProps.IsFlesh || Is(p) || p.health.hediffSet.HasHediff(RZ_UndeadDefOf.RZ_ParasiteInfection)) return;
            var h = (Hediff_ParasiteInfection)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_ParasiteInfection, p);
            h.master = master;
            p.health.AddHediff(h);
        }

        public static void Takeover(Pawn p, Faction f)
        {
            bool ours = p.Faction == Faction.OfPlayer;
            var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_ParasiteZombie, p);
            p.health.AddHediff(u);
            if (f != null && p.Faction != f && !p.IsPrisoner) p.SetFaction(f);
            if (p.RaceProps.Humanlike && p.story != null) p.story.skinColorOverride = new Color(0.68f, 0.66f, 0.6f);
            Refresh(p);
            p.jobs?.EndCurrentJob(JobCondition.InterruptForced);
            if (p.Spawned) PawnCopy.JoinSide(p, null);
            if (ours || PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_ParasiteTakeoverLabel".Translate(p.LabelShort), "RZ_ParasiteTakeover".Translate(p.Named("PAWN")), ours ? LetterDefOf.ThreatBig : LetterDefOf.NeutralEvent, p);
        }
    }

    public class Hediff_Undead : HediffWithComps
    {
        public Pawn master;
        public int masterSoul, soul, revives;
        public bool core, ended, crumbling;
        public BodyPartRecord corePart;
        public List<Thing> made = new List<Thing>();

        public UndeadKind Kind => def == RZ_UndeadDefOf.RZ_CorebugZombie ? UndeadKind.Zombie : def == RZ_UndeadDefOf.RZ_ParasiteZombie ? UndeadKind.Parasite : UndeadKind.CorpseSoldier;

        public override string LabelInBrackets
        {
            get
            {
                if (core) return "RZ_CoreLabel".Translate();
                if (Kind == UndeadKind.Zombie && revives > 0) return "RZ_ReformedTimes".Translate(revives);
                return base.LabelInBrackets;
            }
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            // Withered away entirely.
            if (Kind != UndeadKind.Zombie && Severity >= 0.999f) { pawn.Kill(null, this); return; }
            if (Kind == UndeadKind.CorpseSoldier && master != null && (master.Dead || master.Destroyed) && Undead.LivingMaster(this) == null)
            {
                // With nobody holding the Sacrament, a corpse soldier is just a corpse.
                pawn.Kill(null, this);
                return;
            }
            if (Kind == UndeadKind.Zombie)
            {
                // The fragments wriggle back together.
                float heal = 3f;
                foreach (Hediff_Injury i in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())
                {
                    if (heal <= 0f) break;
                    float h = Mathf.Min(heal, i.Severity);
                    i.Heal(h); heal -= h;
                }
                if (Rand.Chance(0.1f))
                {
                    Hediff_MissingPart m = pawn.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                        .FirstOrDefault(x => x.Part.parent == null || !pawn.health.hediffSet.PartIsMissing(x.Part.parent));
                    if (m != null) pawn.health.RestorePart(m.Part);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref master, "master");
            Scribe_Values.Look(ref masterSoul, "masterSoul");
            Scribe_Values.Look(ref soul, "soul");
            Scribe_Values.Look(ref revives, "revives");
            Scribe_Values.Look(ref core, "core");
            Scribe_Values.Look(ref ended, "ended");
            Scribe_BodyParts.Look(ref corePart, "corePart");
            Scribe_Collections.Look(ref made, "made", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { made ??= new List<Thing>(); made.RemoveAll(t => t == null); }
        }
    }

    /// <summary>Running on embers: cut back to life by the Fiend Sword, it burns out within a day.</summary>
    public class Hediff_Embers : HediffWithComps
    {
        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.Dead || pawn.Destroyed) return;
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() => { if (!p.Dead && !p.Destroyed) { Hediff_Undead u = Undead.Of(p); if (u != null) u.ended = true; Undead.Crumble(p); } });
        }
    }

    public class Hediff_ParasiteInfection : HediffWithComps
    {
        public Faction master;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Severity < 0.999f || !pawn.IsHashIntervalTick(250, delta)) return;
            Pawn p = pawn;
            Faction f = master ?? Find.FactionManager.RandomEnemyFaction(false, false, true);
            bool host = !p.RaceProps.Humanlike || (p.gender == Gender.Male && p.DevelopmentalStage.Adult());
            p.health.RemoveHediff(this);
            if (host) Undead.Takeover(p, f);
            else if (RZ_UndeadDefOf.RZ_ParasiteDormant != null) p.health.AddHediff(RZ_UndeadDefOf.RZ_ParasiteDormant);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref master, "master");
        }
    }

    // ───────────────────────── The Sacrament's abilities ─────────────────────────

    public enum SacramentArt { RaiseCorpse, NameCore, Corebug, Duplicate, SeedParasites }

    public class CompProperties_Sacrament : CompProperties_AbilityEffect
    {
        public SacramentArt art;
        public float mana = 0.3f;
        public CompProperties_Sacrament() => compClass = typeof(CompAbilityEffect_Sacrament);
    }

    public class CompAbilityEffect_Sacrament : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_Sacrament Props => (CompProperties_Sacrament)props;
        public bool AISkip => Props.art != SacramentArt.SeedParasites;

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.mana > 0f && !MiscMagic.CanUse(parent.pawn, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            if (Props.mana <= 0f) return null;
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            return "RZ_SpellCost".Translate((Props.mana * ManaMods.CostFactor(parent.pawn)).ToString("0.00"), (g?.Mana ?? 0f).ToString("0.00"));
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Corpse corpse = target.Thing as Corpse;
            switch (Props.art)
            {
                case SacramentArt.RaiseCorpse:
                    if (corpse?.InnerPawn == null || corpse.IsDessicated() || !corpse.InnerPawn.RaceProps.IsFlesh) return false;
                    break;
                case SacramentArt.Corebug:
                    if (corpse?.InnerPawn == null || !corpse.InnerPawn.RaceProps.Humanlike) return false;
                    break;
                case SacramentArt.NameCore:
                    if (t == null || Undead.Of(t)?.Kind != UndeadKind.CorpseSoldier || Undead.Of(t).master != c) return false;
                    break;
                case SacramentArt.Duplicate:
                    if (t == null || Undead.Of(t)?.Kind != UndeadKind.Zombie || t.Faction != c.Faction) return false;
                    break;
                case SacramentArt.SeedParasites:
                    if (t == null || t == c || !t.RaceProps.IsFlesh || Undead.Is(t)) return false;
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (Props.mana > 0f) Undead.Pay(c, Props.mana, 10f);
            Corpse corpse = target.Thing as Corpse;
            switch (Props.art)
            {
                case SacramentArt.RaiseCorpse: Undead.Raise(corpse, c); break;
                case SacramentArt.NameCore: Undead.NameCore(c, target.Pawn); break;
                case SacramentArt.Corebug: if (corpse != null) Undead.MakeZombie(corpse.InnerPawn, c, corpse.PositionHeld, corpse.MapHeld); break;
                case SacramentArt.Duplicate:
                    if (Undead.Duplicate(target.Pawn, c) == null) Messages.Message("RZ_NoMoreVessels".Translate(), target.Pawn, MessageTypeDefOf.RejectInput, false);
                    break;
                case SacramentArt.SeedParasites: Undead.Infect(target.Pawn, c.Faction); break;
            }
        }
    }

    // ───────────────────────── Patches ─────────────────────────

    /// <summary>The undead need nothing: no food, no sleep, no joy, no mood. Only mana, if they have a Gate.</summary>
    [HarmonyPatch(typeof(Pawn_NeedsTracker), "ShouldHaveNeed")]
    public static class Patch_UndeadNeeds
    {
        public static void Postfix(NeedDef nd, Pawn ___pawn, ref bool __result)
        {
            if (!__result || ___pawn?.health?.hediffSet == null || !Undead.Is(___pawn)) return;
            if (nd.needClass != typeof(Need_Mana)) __result = false;
        }
    }

    /// <summary>A corpse soldier or a parasite's host only follows simple orders: labour and fighting.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.CombinedDisabledWorkTags), MethodType.Getter)]
    public static class Patch_UndeadWork
    {
        public static void Postfix(Pawn __instance, ref WorkTags __result)
        {
            if (__instance.health?.hediffSet == null) return;
            Hediff_Undead u = Undead.Of(__instance);
            if (u == null || u.Kind == UndeadKind.Zombie) return;
            __result |= WorkTags.Intellectual | WorkTags.Social | WorkTags.Artistic | WorkTags.Caring | WorkTags.Crafting | WorkTags.Cooking | WorkTags.Animals;
        }
    }

    public static class UndeadFx
    {
        /// <summary>A zombie's eyes: black, with radiant gold irises.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (d.Light || !p.RaceProps.Humanlike) return;
            Hediff_Undead u = Undead.Of(p);
            if (u == null || u.Kind != UndeadKind.Zombie || p.health.hediffSet.HasHediff(RZ_UndeadDefOf.RZ_Embers) || p.Rotation == Rot4.North) return;
            Vector3 head = p.DrawPos + new Vector3(0f, 0f, 0.3f);
            float a = 0.75f + 0.25f * Mathf.Sin(clock * 3f + p.thingIDNumber);
            Color gold = new Color(1f, 0.82f, 0.3f, a);
            if (p.Rotation == Rot4.South) { d.Sprite(FxMats.Glow, gold, head + new Vector3(-0.07f, 0f, 0f), 0.09f, 0f, 0.005f); d.Sprite(FxMats.Glow, gold, head + new Vector3(0.07f, 0f, 0f), 0.09f, 0f, 0.005f); }
            else d.Sprite(FxMats.Glow, gold, head + new Vector3(p.Rotation == Rot4.East ? 0.1f : -0.1f, 0f, 0f), 0.09f, 0f, 0.005f);
        }
    }
}
