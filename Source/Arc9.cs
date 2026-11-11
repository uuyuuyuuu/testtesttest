using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // The Pleiades Sealing Conflict.
    //  - Ol Shamak makes an orb of whoever it seals. Al carried Subaru and Beatrice around in his pocket; the colony can
    //    carry, store, caravan or hide its orbs the same way. An orb around a Witch Factor or Authority bearer can't be broken
    //    by force: only by someone who knows the art, or a stroke of the Dragon Sword Reid. Anyone else's orb shatters easily.
    //    Sealed long enough, people come out bedridden.
    //  - Yae's steel thread rings: the more of them worn, the more the threads do. Studied hard enough (Al needed loop after
    //    loop for one ring), they teach the full technique: binding, striking from every side, sewing wounds shut, and
    //    burning threads.
    //  - The poison packet in Al's mouth: inside his Domain, a way back to the Matrix whenever he likes.
    //  - The "change of names": a makeshift adoption that changes the true name Od Lagna holds, so Gluttony can't take it.
    //  - Reading one's Book of the Dead to a dragonhusk fills the empty dragon with that person's mind.

    [DefOf]
    public static class RZ_Arc9DefOf
    {
        public static ThingDef RZ_OlShamakOrb, RZ_ThreadRing;
        public static HediffDef RZ_SealAftermath, RZ_ThreadTechnique, RZ_ThreadsAblaze, RZ_NewName, RZ_HuskOverwritten;
        static RZ_Arc9DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_Arc9DefOf));
    }

    public static class Arc9
    {
        // ───── Ol Shamak ─────

        public static bool Bearer(Pawn p) => WitchFactorUtility.FactorsOf(p).Any() || DomainAuthority.Of(p) != null
            || RZ_ArsenalDefOf.RZ_Domain != null && p?.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_Domain) == true;

        /// <summary>
        /// Close the orb. On a Witch Factor or Authority bearer, anyone standing right beside them is taken in too (Beatrice,
        /// jumping in front of Subaru).
        /// </summary>
        public static OlShamakOrb Seal(Pawn caster, Pawn target)
        {
            if (target == null || target.Dead || !target.Spawned || RZ_Arc9DefOf.RZ_OlShamakOrb == null) return null;
            Map map = target.Map;
            IntVec3 at = target.Position;
            bool strong = Bearer(target);
            var inside = new List<Pawn> { target };
            if (strong)
                inside.AddRange(GenRadial.RadialDistinctThingsAround(at, map, 1.5f, true).OfType<Pawn>()
                    .Where(p => p != target && p != caster && !p.Dead && (p.RaceProps.Humanlike || p.def.defName.Contains("Spirit"))));
            var orb = (OlShamakOrb)ThingMaker.MakeThing(RZ_Arc9DefOf.RZ_OlShamakOrb);
            orb.strong = strong;
            orb.sealer = caster;
            orb.sealedAt = Find.TickManager.TicksGame;
            foreach (Pawn p in inside.Distinct().ToList())
            {
                if (p.Dead || !p.Spawned) continue;
                p.jobs?.StopAll();
                p.DeSpawn(DestroyMode.Vanish);
                if (!orb.inner.TryAdd(p)) GenSpawn.Spawn(p, at, map);
            }
            if (!orb.inner.Any) return null;
            GenSpawn.Spawn(orb, at, map);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(0.25f, 0.1f, 0.4f), radius = 1.4f, smoke = new Color(0.02f, 0f, 0.04f, 0.9f) });
            Find.LetterStack.ReceiveLetter("RZ_OlShamakLabel".Translate(),
                (strong ? "RZ_OrbSealedStrong" : "RZ_OrbSealed").Translate(caster?.LabelShort ?? "?", orb.Names), LetterDefOf.NeutralEvent, orb);
            return orb;
        }

        // ───── steel threads ─────

        public static readonly string[] NewThreadArts = { "RZ_ThreadWeb", "RZ_ThreadAmbush", "RZ_ThreadSuture", "RZ_ThreadIgnite" };

        public static bool ThreadMaster(Pawn p) => RZ_Arc9DefOf.RZ_ThreadTechnique != null && p?.health?.hediffSet?.HasHediff(RZ_Arc9DefOf.RZ_ThreadTechnique) == true;

        public static int Rings(Pawn p) => Mathf.Min(21, p?.inventory?.innerContainer.Where(t => t.def == RZ_Arc9DefOf.RZ_ThreadRing).Sum(t => t.stackCount) ?? 0);

        /// <summary>What the threads are worth: barely anything on one ring, double on all twenty-one (ten fingers, ten toes, the tongue).</summary>
        public static float ThreadPower(Pawn p) => 1f + Rings(p) / 21f;

        public static bool Ablaze(Pawn p) => RZ_Arc9DefOf.RZ_ThreadsAblaze != null && p?.health?.hediffSet?.HasHediff(RZ_Arc9DefOf.RZ_ThreadsAblaze) == true;

        /// <summary>A thread's cut, burning if the rings have been kissed.</summary>
        public static void Cut(Pawn by, Pawn victim, float amount)
        {
            victim.TakeDamage(new DamageInfo(DamageDefOf.Cut, amount * ThreadPower(by), 0.6f, -1f, by));
            if (Ablaze(by) && !victim.Dead) victim.TakeDamage(new DamageInfo(DamageDefOf.Flame, amount * 0.4f, 0f, -1f, by));
        }

        // ───── names ─────

        public static bool NewName(Pawn p) => RZ_Arc9DefOf.RZ_NewName != null && p?.health?.hediffSet?.HasHediff(RZ_Arc9DefOf.RZ_NewName) == true;
    }

    // ───────────────────────── the orb ─────────────────────────

    public class OlShamakOrb : ThingWithComps, IThingHolder
    {
        public ThingOwner<Pawn> inner;
        public bool strong;
        public Pawn sealer;
        public int sealedAt;

        public OlShamakOrb() { inner = new ThingOwner<Pawn>(this, false, LookMode.Deep); }

        public ThingOwner GetDirectlyHeldThings() => inner;
        public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());

        public string Names => inner.Count == 0 ? "-" : string.Join(", ", inner.InnerListForReading.Select(p => p.LabelShortCap.ToString()));

        public override string LabelNoCount => base.LabelNoCount + " (" + Names + ")";

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string mine = (strong ? "RZ_OrbStrongInspect" : "RZ_OrbWeakInspect").Translate(Names, (Find.TickManager.TicksGame - sealedAt).ToStringTicksToPeriod());
            return s.NullOrEmpty() ? mine : s + "\n" + mine;
        }

        /// <summary>Whether someone of this colony can open it: anyone, for a weak orb; for a strong one, someone who knows Ol Shamak or holds Reid.</summary>
        public bool CanOpen(Faction f, Map map, out string why)
        {
            why = null;
            if (!strong) return true;
            // With whoever cast it dead, nothing holds the seal shut any more.
            if (sealer != null && (sealer.Dead || sealer.Destroyed)) return true;
            IEnumerable<Pawn> ours = map?.mapPawns.SpawnedPawnsInFaction(f) ?? Enumerable.Empty<Pawn>();
            if (ours.Any(p => p.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_OlShamak"), true) != null)) return true;
            if (ours.Any(p => EnchantedSwords.Wielded(p)?.Kind == SwordKind.Reid)) return true;
            why = "RZ_OrbTooStrong".Translate();
            return false;
        }

        protected virtual bool Breakable => true;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (!Spawned || inner.Count == 0 || !Breakable) yield break;
            var cmd = new Command_Action
            {
                defaultLabel = "RZ_OrbShatter".Translate(),
                defaultDesc = (strong ? "RZ_OrbShatterStrongDesc" : "RZ_OrbShatterDesc").Translate(),
                icon = def.uiIcon,
                action = () => Release(true),
            };
            if (!CanOpen(Faction.OfPlayer, Map, out string why)) cmd.Disable(why);
            yield return cmd;
        }

        /// <summary>Break it and let them out where it lies (or into the caravan carrying it).</summary>
        public virtual void Release(bool destroy)
        {
            Map map = MapHeld;
            IntVec3 at = PositionHeld;
            int days = (Find.TickManager.TicksGame - sealedAt) / GenDate.TicksPerDay;
            Caravan caravan = (ParentHolder as Pawn_InventoryTracker)?.pawn?.GetCaravan();
            foreach (Pawn p in inner.InnerListForReading.ToList())
            {
                inner.Remove(p);
                if (map != null) { IntVec3 c = CellFinder.StandableCellNear(at, map, 2f); GenSpawn.Spawn(p, c.IsValid ? c : at, map); }
                else if (caravan != null) caravan.AddPawn(p, true);
                else if (!Find.WorldPawns.Contains(p)) Find.WorldPawns.PassToWorld(p);
                if (days >= 3 && RZ_Arc9DefOf.RZ_SealAftermath != null && p.health != null)
                {
                    Hediff h = HediffMaker.MakeHediff(RZ_Arc9DefOf.RZ_SealAftermath, p);
                    h.Severity = Mathf.Clamp(days / 60f, 0.05f, 1f);
                    p.health.AddHediff(h);
                }
            }
            if (map != null && FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(0.55f, 0.3f, 0.9f), radius = 1.2f, sparks = 14 });
            if (map != null) Messages.Message("RZ_OrbShattered".Translate(), new TargetInfo(at, map), MessageTypeDefOf.NeutralEvent, false);
            if (destroy && !Destroyed) Destroy(DestroyMode.Vanish);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            // Nothing inside is ever simply lost: whatever ends the orb lets them out.
            if (inner.Count > 0) Release(false);
            base.Destroy(mode);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref inner, "inner", this);
            Scribe_Values.Look(ref strong, "strong");
            Scribe_References.Look(ref sealer, "sealer");
            Scribe_Values.Look(ref sealedAt, "sealedAt");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && inner == null) inner = new ThingOwner<Pawn>(this, false, LookMode.Deep);
        }
    }

    /// <summary>A Dragon Sword stroke breaks any orb: Reinhard, cutting Subaru and Beatrice out.</summary>
    [HarmonyLib.HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    public static class Patch_OrbReid
    {
        public static void Prefix(Thing __instance, DamageInfo dinfo)
        {
            if (!(__instance is OlShamakOrb orb) || orb.inner.Count == 0) return;
            if (dinfo.Instigator is Pawn p && EnchantedSwords.Wielded(p)?.Kind == SwordKind.Reid && dinfo.Weapon == p.equipment?.Primary?.def)
                WitchFactorComponent.Instance?.Defer(() => { if (!orb.Destroyed) orb.Release(true); });
        }
    }

    // ───────────────────────── steel threads ─────────────────────────

    /// <summary>Practising with a set of thread rings, until the threads go where one means them to.</summary>
    public class CompUseEffect_StudyThreads : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (Arc9.ThreadMaster(p)) return "RZ_ThreadsKnown".Translate();
            if (p.skills == null || p.skills.GetSkill(SkillDefOf.Melee).Level < 8) return "RZ_ThreadsNeedMelee".Translate();
            return true;
        }

        public override void DoEffect(Pawn p)
        {
            base.DoEffect(p);
            float chance = (p.skills.GetSkill(SkillDefOf.Melee).Level - 7) * 0.05f + Shinobi.Rank(p) * 0.15f
                + (RZ_ArsenalDefOf.RZ_Domain != null && p.story.traits.HasTrait(RZ_ArsenalDefOf.RZ_Domain) ? 0.4f : 0f)   // Al: loop after loop
                + p.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation) * 0.1f - 0.1f;
            if (Rand.Chance(Mathf.Clamp(chance, 0.04f, 0.9f)))
            {
                p.health.AddHediff(RZ_Arc9DefOf.RZ_ThreadTechnique);
                Shinobi.Sync(p);
                Find.LetterStack.ReceiveLetter("RZ_ThreadsLearnedLabel".Translate(), "RZ_ThreadsLearned".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
            }
            else
            {
                // The wire bites the fingers that can't hold it.
                BodyPartRecord hand = p.health.hediffSet.GetNotMissingParts().Where(b => b.def.defName == "Finger" || b.def.defName == "Hand").RandomElementWithFallback();
                p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 4f, 0f, -1f, null, hand));
                Messages.Message("RZ_ThreadsFailed".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent, false);
            }
        }
    }

    public enum ThreadArt { Web, Ambush, Suture, Ignite }

    public class CompProperties_ThreadArt : CompProperties_AbilityEffect
    {
        public ThreadArt art;
        public CompProperties_ThreadArt() => compClass = typeof(CompAbilityEffect_ThreadArt);
    }

    public class CompAbilityEffect_ThreadArt : CompAbilityEffect
    {
        public new CompProperties_ThreadArt Props => (CompProperties_ThreadArt)props;

        public override bool GizmoDisabled(out string reason)
        {
            if (Arc9.Rings(parent.pawn) < 1) { reason = "RZ_ThreadsNoRings".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Color wire = Arc9.Ablaze(c) ? new Color(1f, 0.55f, 0.25f) : new Color(0.88f, 0.9f, 0.97f);
            switch (Props.art)
            {
                case ThreadArt.Web:
                {
                    // Threads strung through everything around the target: everyone hostile in it is cut and held.
                    float r = 2.5f + Arc9.Rings(c) / 7f;
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, r, true).OfType<Pawn>().Where(p => p != c && !p.Dead && p.HostileTo(c)).ToList())
                    {
                        Arc9.Cut(c, p, 6f);
                        if (!p.Dead) p.stances?.stunner?.StunFor(Mathf.RoundToInt(150 * Arc9.ThreadPower(c)), c, false, false, false);
                        if (FxManager.On) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = p.DrawPos, col = wire, width = 0.03f, life = 0.7f, impact = false });
                    }
                    break;
                }
                case ThreadArt.Ambush:
                {
                    // Threads go around walls: the target needn't be in sight.
                    if (!(target.Pawn is Pawn t)) break;
                    for (int i = 0; i < 3 && !t.Dead; i++) Arc9.Cut(c, t, 8f);
                    if (FxManager.On)
                        for (int k = 0; k < 6; k++)
                        {
                            Vector3 from = t.DrawPos + Quaternion.AngleAxis(k * 60f, Vector3.up) * Vector3.forward * 2.5f;
                            FxManager.Add(map, new FxBeam { from = from, to = t.DrawPos, col = wire, width = 0.03f, life = 0.4f, impact = false, delay = k * 0.04f });
                        }
                    break;
                }
                case ThreadArt.Suture:
                {
                    // Sewn shut with the finest threads: every bleeding wound on them stops bleeding.
                    Pawn t = target.Pawn ?? c;
                    foreach (Hediff_Injury inj in t.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => h.Bleeding).ToList())
                        inj.Tended(Mathf.Clamp01(0.45f + 0.03f * Arc9.Rings(c)), 1f);
                    if (FxManager.On) FxManager.Add(map, new FxAura { pawn = t, col = wire, size = 0.9f, life = 1.2f });
                    break;
                }
                case ThreadArt.Ignite:
                    // A kiss to the rings, and every thread burns.
                    c.health.AddHediff(RZ_Arc9DefOf.RZ_ThreadsAblaze);
                    if (FxManager.On) FxManager.Add(map, new FxBurst { at = c.DrawPos, col = new Color(1f, 0.5f, 0.2f), radius = 0.8f, sparks = 12 });
                    break;
            }
        }
    }

    // ───────────────────────── the poison packet ─────────────────────────

    public class CompProperties_PoisonPacket : CompProperties_AbilityEffect
    {
        public CompProperties_PoisonPacket() => compClass = typeof(CompAbilityEffect_PoisonPacket);
    }

    /// <summary>Crush the packet in his teeth: inside the Domain, the fastest way back to the Matrix.</summary>
    public class CompAbilityEffect_PoisonPacket : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Hediff_Domain d = DomainAuthority.Of(parent.pawn);
            if (d == null || !d.Inside) { reason = "RZ_PacketNoDomain".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn p = parent.pawn;
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_PacketCrushed".Translate(), new Color(0.55f, 0.75f, 0.95f), 2f);
            DomainAuthority.TryRewind(p);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    // ───────────────────────── a change of names ─────────────────────────

    public class CompProperties_AdoptName : CompProperties_AbilityEffect
    {
        public CompProperties_AdoptName() => compClass = typeof(CompAbilityEffect_AdoptName);
    }

    /// <summary>
    /// A makeshift adoption: the target takes the caster's family name, and Od Lagna takes it as their true name. Until
    /// it's known, Gluttony grasps at nothing.
    /// </summary>
    public class CompAbilityEffect_AdoptName : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!(target.Pawn is Pawn t) || t == parent.pawn || !(t.Name is NameTriple) || !(parent.pawn.Name is NameTriple) || t.Faction != parent.pawn.Faction)
            {
                if (throwMessages) Messages.Message("RZ_AdoptInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn, t = target.Pawn;
            if (!(t?.Name is NameTriple tn) || !(c.Name is NameTriple cn)) return;
            t.Name = new NameTriple(tn.First, tn.Nick, cn.Last);
            Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_Arc9DefOf.RZ_NewName);
            if (h != null) t.health.RemoveHediff(h);
            t.health.AddHediff(RZ_Arc9DefOf.RZ_NewName);
            GluttonyComponent.Instance?.revealedNames.Remove(t.thingIDNumber);
            Messages.Message("RZ_Adopted".Translate(t.Named("PAWN"), cn.Last), t, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    // ───────────────────────── a dragonhusk filled ─────────────────────────

    public class CompProperties_FillHusk : CompProperties_AbilityEffect
    {
        public CompProperties_FillHusk() => compClass = typeof(CompAbilityEffect_FillHusk);
    }

    /// <summary>
    /// Read a Book of the Dead to a dragonhusk and the empty dragon fills with that person: their memories, their way of
    /// thinking, and their loyalties (to whoever read it to them). The book goes into the dragon.
    /// </summary>
    public class CompAbilityEffect_FillHusk : CompAbilityEffect
    {
        private Thing Book => parent.pawn.inventory?.innerContainer.FirstOrDefault(t => t.TryGetComp<CompBookOfDead>() is CompBookOfDead b && !b.who.NullOrEmpty());

        public override bool GizmoDisabled(out string reason)
        {
            if (Book == null) { reason = "RZ_HuskNeedBook".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn d = target.Pawn;
            bool ok = d != null && Dragons.Ext(d.def)?.trueDragon == true && !Dragons.InUse(d) && d.Faction != parent.pawn.Faction;
            if (!ok && throwMessages) Messages.Message("RZ_HuskInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn c = parent.pawn, d = target.Pawn;
            Thing book = Book;
            if (d == null || book == null) return;
            string who = book.TryGetComp<CompBookOfDead>().who;
            book.Destroy();
            d.mindState?.mentalStateHandler?.Reset();
            d.jobs?.StopAll();
            d.SetFaction(c.Faction);
            if (d.training != null)
                foreach (TrainableDef t in DefDatabase<TrainableDef>.AllDefsListForReading)
                    if (d.training.CanAssignToTrain(t).Accepted) d.training.Train(t, c, true);
            var h = (Hediff_HuskOverwritten)HediffMaker.MakeHediff(RZ_Arc9DefOf.RZ_HuskOverwritten, d);
            h.who = who;
            h.reader = c;
            d.health.AddHediff(h);
            if (d.Name == null || d.Name.Numerical) d.Name = new NameSingle("Alter " + d.LabelShortCap);
            if (FxManager.On) FxManager.Add(d.Map, new FxBeam { from = c.DrawPos, to = d.DrawPos, col = new Color(0.85f, 0.75f, 0.55f), width = 0.15f, life = 0.8f, impact = false });
            Find.LetterStack.ReceiveLetter("RZ_HuskFilledLabel".Translate(), "RZ_HuskFilled".Translate(c.Named("PAWN"), d.LabelShortCap, who), LetterDefOf.PositiveEvent, d);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    public class Hediff_HuskOverwritten : HediffWithComps
    {
        public string who;
        public Pawn reader;
        public override string LabelInBrackets => who;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref who, "who");
            Scribe_References.Look(ref reader, "reader");
        }
    }

    /// <summary>Who may fill a husk: anyone carrying a Book of the Dead with a name in it.</summary>
    public static class Arc9Sync
    {
        public static void Sync(Pawn p)
        {
            if (p?.abilities == null || !p.IsColonist) return;
            AbilityDef fill = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_FillHusk");
            if (fill != null)
            {
                bool want = p.inventory?.innerContainer.Any(t => t.TryGetComp<CompBookOfDead>() is CompBookOfDead b && !b.who.NullOrEmpty()) == true;
                bool has = p.abilities.GetAbility(fill, true) != null;
                if (want && !has) p.abilities.GainAbility(fill);
                else if (!want && has) p.abilities.RemoveAbility(fill);
            }
            AbilityDef adopt = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_AdoptName");
            if (adopt != null)
            {
                // Someone the household would follow can take people into the family.
                bool want = p.DevelopmentalStage.Adult() && p.Name is NameTriple && (p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) >= 10;
                bool has = p.abilities.GetAbility(adopt, true) != null;
                if (want && !has) p.abilities.GainAbility(adopt);
                else if (!want && has) p.abilities.RemoveAbility(adopt);
            }
            AbilityDef packet = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_PoisonPacket");
            if (packet != null)
            {
                bool want = RZ_ArsenalDefOf.RZ_Domain != null && p.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_Domain) == true;
                bool has = p.abilities.GetAbility(packet, true) != null;
                if (want && !has) p.abilities.GainAbility(packet);
                else if (!want && has) p.abilities.RemoveAbility(packet);
            }
        }
    }
}
