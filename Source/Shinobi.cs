using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The shinobi of Kararagi and Vollachia: people of the shadows, trained so brutally that only one in a thousand
    // becomes genin, one genin in a thousand chunin, one chunin in a thousand jonin. They take an enemy's attention,
    // cloud their mind, pin them, and kill them, and out of sight they're five to ten times as dangerous. Kunai,
    // exploding shuriken and fire-stone bombs; traps; steel thread; a body hardened like steel; crossing through
    // shadows and diving through the earth; a poisoned palm, pressure points, redirecting a blow back into its
    // thrower; burying the dead where nobody will find them; interrogation; a survival technique that orders the
    // organs to keep going; and Olbart's rarest, Infantilization, which turns an enemy's body back into a child's.

    [DefOf]
    public static class RZ_ShinobiDefOf
    {
        public static TraitDef RZ_Shinobi;
        public static TraitDef RZ_InfantilizationArt;
        public static HediffDef RZ_PresenceErased;
        public static HediffDef RZ_SteelBody;
        public static HediffDef RZ_ShinobiPoison;
        public static HediffDef RZ_PressurePoint;
        public static HediffDef RZ_SurvivalTechnique;
        public static HediffDef RZ_Infantilized;
        public static HediffDef RZ_ShinobiTraining;
        public static ThoughtDef RZ_Interrogated;
        static RZ_ShinobiDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ShinobiDefOf));
    }

    public static class Shinobi
    {
        public static readonly string[] Genin = { "RZ_ShinobiKunai", "RZ_PresenceErasure", "RZ_ShinobiTrap", "RZ_SurvivalTechnique" };
        public static readonly string[] Chunin = { "RZ_ShinobiShuriken", "RZ_SteelBodyArt", "RZ_SteelThread", "RZ_ShadowCrossing", "RZ_FireStoneBombs", "RZ_Interrogation" };
        public static readonly string[] Jonin = { "RZ_EarthDiving", "RZ_PoisonPalm", "RZ_PressurePoints", "RZ_ShinobiBurial", "RZ_ThreadIaido", "RZ_ThreadStep" };
        private static readonly Dictionary<int, int> revealedAt = new Dictionary<int, int>();
        [System.ThreadStatic] private static bool redirecting;

        /// <summary>0 for none; 1 genin, 2 chunin, 3 jonin.</summary>
        public static int Rank(Pawn p) => RZ_ShinobiDefOf.RZ_Shinobi == null ? 0 : p?.story?.traits?.GetTrait(RZ_ShinobiDefOf.RZ_Shinobi)?.Degree ?? 0;

        public static bool Hidden(Pawn p) => RZ_ShinobiDefOf.RZ_PresenceErased != null && p?.health?.hediffSet?.HasHediff(RZ_ShinobiDefOf.RZ_PresenceErased) == true;

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            int r = RZMod.Settings.shinobi ? Rank(p) : 0;
            // Thread arts also come from mastering Yae's rings, shinobi or not.
            bool threads = Arc9.ThreadMaster(p);
            string[] thread = { "RZ_SteelThread", "RZ_ThreadIaido", "RZ_ThreadStep" };
            Set(p, Genin, r >= 1);
            Set(p, Chunin.Except(thread).ToArray(), r >= 2);
            Set(p, Jonin.Except(thread).ToArray(), r >= 3);
            Set(p, new[] { "RZ_SteelThread" }, r >= 2 || threads);
            Set(p, new[] { "RZ_ThreadIaido", "RZ_ThreadStep" }, r >= 3 || threads);
            Set(p, Arc9.NewThreadArts, threads);
            bool inf = RZMod.Settings.shinobi && p.story?.traits?.HasTrait(RZ_ShinobiDefOf.RZ_InfantilizationArt) == true;
            Set(p, new[] { "RZ_Infantilization", "RZ_RestoreAge" }, inf);
        }

        private static void Set(Pawn p, string[] names, bool want)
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

        public static void SetRank(Pawn p, int rank)
        {
            if (p.story?.traits == null) return;
            Trait t = p.story.traits.GetTrait(RZ_ShinobiDefOf.RZ_Shinobi);
            if (t != null) p.story.traits.RemoveTrait(t);
            if (rank > 0) p.story.traits.GainTrait(new Trait(RZ_ShinobiDefOf.RZ_Shinobi, Mathf.Clamp(rank, 1, 3), true));
            Sync(p);
        }

        /// <summary>
        /// Rising through the ranks: a genin with the skill (melee 13) and the blood on their hands (8 people) may be
        /// made chunin; a chunin of melee 17 and 40 kills, jonin. Rarely, as it should be. Checked every ten seconds.
        /// </summary>
        public static void MaybePromote(Pawn p)
        {
            int r = Rank(p);
            if (r <= 0 || r >= 3 || !RZMod.Settings.shinobiPromotion || p.skills == null || p.records == null) return;
            int melee = p.skills.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
            int kills = p.records.GetAsInt(RecordDefOf.KillsHumanlikes);
            bool ready = r == 1 ? melee >= 13 && kills >= 8 : melee >= 17 && kills >= 40;
            if (!ready || !Rand.Chance((r == 1 ? 0.08f : 0.03f) / 144f)) return;
            SetRank(p, r + 1);
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_ShinobiPromotedLabel".Translate(), "RZ_ShinobiPromoted".Translate(p.Named("PAWN"), ("RZ_ShinobiRank_" + (r + 1)).Translate()), LetterDefOf.PositiveEvent, p);
        }

        /// <summary>The presence goes the moment they strike, but the strike out of nowhere lands five times over.</summary>
        public static void NoteRevealed(Pawn p) => revealedAt[p.thingIDNumber] = Find.TickManager.TicksGame;

        public static void HiddenStrike(Pawn victim, ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn by) || by == victim) return;
            bool hidden = Hidden(by) || (revealedAt.TryGetValue(by.thingIDNumber, out int t) && Find.TickManager.TicksGame - t < 150);
            if (!hidden || Rank(by) == 0) return;
            // Saintess of a Thousand Visages: there's no behind to strike from.
            if (RZ_GlutTechDefOf.RZ_Feat_Saintess != null && victim.health.hediffSet.HasHediff(RZ_GlutTechDefOf.RZ_Feat_Saintess)) return;
            revealedAt.Remove(by.thingIDNumber);
            dinfo.SetAmount(dinfo.Amount * (2f + Rank(by)));
            if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_FromTheShadows".Translate(), new Color(0.7f, 0.7f, 0.8f), 1.8f);
        }

        /// <summary>A jonin takes the force of a blow and sends it back into its thrower.</summary>
        public static bool Redirect(Pawn victim, DamageInfo dinfo)
        {
            if (redirecting || Rank(victim) < 3 || victim.Downed || dinfo.Def == null || dinfo.Def.isRanged || dinfo.Def.isExplosive) return false;
            if (!(dinfo.Instigator is Pawn a) || a == victim || !a.Spawned || !victim.Spawned || !a.Position.InHorDistOf(victim.Position, 1.9f) || !Rand.Chance(0.2f)) return false;
            redirecting = true;
            try { a.TakeDamage(new DamageInfo(DamageDefOf.Blunt, dinfo.Amount, 1f, -1f, victim)); }
            finally { redirecting = false; }
            MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Redirected".Translate(), new Color(0.8f, 0.8f, 0.9f), 1.8f);
            return true;
        }

        public static void Launch(Pawn c, ThingDef proj, LocalTargetInfo target, int n, float scatter)
        {
            if (proj == null || !c.Spawned) return;
            for (int i = 0; i < n; i++)
            {
                LocalTargetInfo t = target;
                if (scatter > 0f && i > 0)
                {
                    IntVec3 x = target.Cell + new IntVec3(Rand.RangeInclusive(-1, 1) * Mathf.CeilToInt(scatter * Rand.Value), 0, Rand.RangeInclusive(-1, 1) * Mathf.CeilToInt(scatter * Rand.Value));
                    if (x.InBounds(c.Map)) t = x;
                }
                var p = (Projectile)GenSpawn.Spawn(proj, c.Position, c.Map);
                p.Launch(c, c.DrawPos, t, t, ProjectileHitFlags.IntendedTarget, false, null, null);
            }
        }
    }

    /// <summary>Presence erased: nobody notices them, not even a curse that reaches everyone nearby. It ends the moment they attack (a jonin's kunai excepted).</summary>
    public class Hediff_PresenceErased : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(10, delta) || !pawn.Spawned) return;
            if (!(pawn.stances?.curStance is Stance_Busy busy) || busy.verb == null) return;
            bool attacking = busy.focusTarg.Pawn != null && busy.focusTarg.Pawn.HostileTo(pawn) || busy.verb.IsMeleeAttack || busy.verb.EquipmentSource != null;
            if (busy.verb is Verb_CastAbility va && va.ability?.def.defName == "RZ_ShinobiKunai" && Shinobi.Rank(pawn) >= 3) return;   // the throw nobody sees
            if (busy.verb is Verb_CastAbility vb && vb.ability?.def.hostile != true) return;
            if (!attacking && !(busy.verb is Verb_CastAbility)) return;
            Shinobi.NoteRevealed(pawn);
            pawn.health.RemoveHediff(this);
        }
    }

    /// <summary>A shinobi poison left in a handprint: the flesh steams, burns down to the bone, and it spreads. Tending holds it back.</summary>
    public class Hediff_ShinobiPoison : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(1000, delta) || pawn.Dead) return;
            pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 1f + Severity * 2f, 1f, -1f, null, Part));
            if (pawn.Spawned) FleckMaker.ThrowSmoke(pawn.DrawPos, pawn.Map, 0.5f);
        }
    }

    /// <summary>
    /// Infantilized: the Od forced back into a child's body. The mind follows it down slowly. Only the shinobi who did
    /// it (or someone with the same technique) can undo it.
    /// </summary>
    public class Hediff_Infantilized : HediffWithComps
    {
        public long originalAge;
        public BodyTypeDef originalBody;
        public Dictionary<SkillDef, int> sealedSkills;   // Chisha's way: the memories sealed along with the years

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(2500, delta)) Severity = Mathf.Min(1f, Severity + 0.01f);
        }

        public void Undo()
        {
            if (pawn.ageTracker != null && originalAge > 0) pawn.ageTracker.AgeBiologicalTicks = originalAge;
            if (pawn.story != null && originalBody != null) pawn.story.bodyType = originalBody;
            if (sealedSkills != null && pawn.skills != null)
                foreach (SkillRecord s in pawn.skills.skills)
                    if (sealedSkills.TryGetValue(s.def, out int lv)) s.Level = Mathf.Max(s.Level, lv);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            pawn.health.RemoveHediff(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref originalAge, "originalAge");
            Scribe_Defs.Look(ref originalBody, "originalBody");
            Scribe_Collections.Look(ref sealedSkills, "sealedSkills", LookMode.Def, LookMode.Value);
        }
    }

    /// <summary>The training that makes a shinobi. Brutal: days of it, and most don't come out the other side as one.</summary>
    public class Hediff_ShinobiTraining : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.Dead || ageTicks < GenDate.TicksPerDay * 5) return;
            int melee = pawn.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
            float chance = Mathf.Clamp(0.25f + 0.03f * (melee - 8) + (pawn.story?.traits?.HasTrait(TraitDef.Named("Tough")) == true ? 0.1f : 0f), 0.05f, 0.75f);
            pawn.health.RemoveHediff(this);
            if (Rand.Chance(chance))
            {
                Shinobi.SetRank(pawn, 1);
                Find.LetterStack.ReceiveLetter("RZ_ShinobiTrainedLabel".Translate(), "RZ_ShinobiTrained".Translate(pawn.Named("PAWN")), LetterDefOf.PositiveEvent, pawn);
                return;
            }
            for (int i = 0; i < 3; i++) pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(4f, 9f), 0f, -1f, null));
            Find.LetterStack.ReceiveLetter("RZ_ShinobiFailedLabel".Translate(), "RZ_ShinobiFailed".Translate(pawn.Named("PAWN")), LetterDefOf.NegativeEvent, pawn);
        }
    }

    public enum ShinobiArt { Kunai, Shuriken, Bombs, Erase, Trap, Survival, SteelBody, SteelThread, Shadow, Interrogate, EarthDive, PoisonPalm, PressurePoint, Burial, Infantilize, RestoreAge }

    public class CompProperties_ShinobiArt : CompProperties_AbilityEffect
    {
        public ShinobiArt art;
        public ThingDef projectile;
        public CompProperties_ShinobiArt() => compClass = typeof(CompAbilityEffect_ShinobiArt);
    }

    public class CompAbilityEffect_ShinobiArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_ShinobiArt Props => (CompProperties_ShinobiArt)props;

        public bool AISkip => Props.art == ShinobiArt.Interrogate || Props.art == ShinobiArt.Burial || Props.art == ShinobiArt.RestoreAge || Props.art == ShinobiArt.Trap || Props.art == ShinobiArt.Shadow || Props.art == ShinobiArt.EarthDive;

        public override bool GizmoDisabled(out string reason)
        {
            if ((Props.art == ShinobiArt.Infantilize || Props.art == ShinobiArt.RestoreAge) && !ModsConfig.BiotechActive) { reason = "RZ_NeedsBiotech".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            string why = null;
            switch (Props.art)
            {
                case ShinobiArt.Shadow:
                    if (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map) || c.Map.glowGrid.PsychGlowAt(target.Cell) != PsychGlow.Dark) why = "RZ_ShadowNeedsDark";
                    break;
                case ShinobiArt.EarthDive:
                case ShinobiArt.Trap:
                    if (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map) || (Props.art == ShinobiArt.Trap && target.Cell.GetEdifice(c.Map) != null)) why = "RZ_InvalidTarget";
                    break;
                case ShinobiArt.Interrogate:
                    if (t == null || !t.IsPrisonerOfColony) why = "RZ_NeedsPrisoner";
                    break;
                case ShinobiArt.Burial:
                    if (!(target.Thing is Corpse)) why = "RZ_NeedsCorpse";
                    break;
                case ShinobiArt.Infantilize:
                    if (t == null || !t.RaceProps.Humanlike || t.ageTracker.AgeBiologicalYears < 14 || t.health.hediffSet.HasHediff(RZ_ShinobiDefOf.RZ_Infantilized)) why = "RZ_InvalidTarget";
                    break;
                case ShinobiArt.RestoreAge:
                    if (t == null || !t.health.hediffSet.HasHediff(RZ_ShinobiDefOf.RZ_Infantilized)) why = "RZ_InvalidTarget";
                    break;
                case ShinobiArt.PoisonPalm:
                case ShinobiArt.PressurePoint:
                    if (t == null || t == c || !t.RaceProps.IsFlesh) why = "RZ_InvalidTarget";
                    break;
            }
            if (why != null)
            {
                if (throwMessages) Messages.Message(why.Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Map map = c.Map;
            if (map == null) return;
            int r = Mathf.Max(1, Shinobi.Rank(c));
            switch (Props.art)
            {
                case ShinobiArt.Kunai: Shinobi.Launch(c, Props.projectile, target, r + 1, 0f); break;
                case ShinobiArt.Shuriken: Shinobi.Launch(c, Props.projectile, target, 3, 1f); break;
                case ShinobiArt.Bombs: Shinobi.Launch(c, Props.projectile, target, r >= 3 ? 4 : 2, 2f); break;
                case ShinobiArt.Erase:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_ShinobiDefOf.RZ_PresenceErased) ?? c.health.AddHediff(RZ_ShinobiDefOf.RZ_PresenceErased);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = c.DrawPos, radius = 0.9f, col = new Color(0.15f, 0.15f, 0.18f, 0.6f), life = 1f });
                    break;
                }
                case ShinobiArt.Trap:
                {
                    ThingDef trap = DefDatabase<ThingDef>.GetNamedSilentFail("TrapSpike");
                    if (trap == null) break;
                    Thing s = ThingMaker.MakeThing(trap, trap.MadeFromStuff ? ThingDefOf.Steel : null);
                    s.SetFaction(c.Faction);
                    GenSpawn.Spawn(s, target.Cell, map);
                    break;
                }
                case ShinobiArt.Survival:
                    foreach (Hediff_Injury i in c.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => i.Bleeding).ToList()) i.Tended(0.6f, 1f);
                    c.health.AddHediff(RZ_ShinobiDefOf.RZ_SurvivalTechnique);
                    break;
                case ShinobiArt.SteelBody:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_ShinobiDefOf.RZ_SteelBody) ?? c.health.AddHediff(RZ_ShinobiDefOf.RZ_SteelBody);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    break;
                }
                case ShinobiArt.SteelThread: Thread(c, map, target); break;
                case ShinobiArt.EarthDive:
                {
                    Vector3 from = c.DrawPos;
                    c.Position = target.Cell;
                    c.Notify_Teleported(true, false);
                    if (FxManager.On) FxManager.Add(map, new FxBurrow { from = from, to = c.DrawPos, travelTime = Mathf.Clamp((c.DrawPos - from).magnitude / 18f, 0.3f, 0.8f) });
                    MoveFx.Hide(c, Mathf.RoundToInt(60f * (0.1f + Mathf.Clamp((c.DrawPos - from).magnitude / 18f, 0.3f, 0.8f))));
                    break;
                }
                case ShinobiArt.Shadow:
                {
                    Color col = Props.art == ShinobiArt.Shadow ? new Color(0.08f, 0.06f, 0.1f, 0.8f) : new Color(0.45f, 0.35f, 0.25f, 0.7f);
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = c.DrawPos, radius = 0.8f, col = col, life = 1f });
                    c.Position = target.Cell;
                    c.Notify_Teleported(true, false);
                    if (FxManager.On) FxManager.Add(map, new FxMist { at = c.DrawPos, radius = 0.8f, col = col, life = 1f });
                    break;
                }
                case ShinobiArt.Interrogate:
                    t.guest.resistance = Mathf.Max(0f, t.guest.resistance - 6f);
                    t.guest.will = Mathf.Max(0f, t.guest.will - 0.15f);
                    t.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_ShinobiDefOf.RZ_Interrogated, c);
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_InterrogatedMote".Translate(), new Color(0.85f, 0.75f, 0.75f), 2f);
                    break;
                case ShinobiArt.PoisonPalm:
                {
                    BodyPartRecord torso = t.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Torso);
                    t.health.AddHediff(RZ_ShinobiDefOf.RZ_ShinobiPoison, torso);
                    t.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 6f, 0.5f, -1f, c));
                    break;
                }
                case ShinobiArt.PressurePoint:
                    t.health.AddHediff(RZ_ShinobiDefOf.RZ_PressurePoint);
                    break;
                case ShinobiArt.Burial:
                {
                    Thing corpse = target.Thing;
                    if (FxManager.On) FxManager.Add(map, new FxWaves { at = corpse.DrawPos, col = new Color(0.55f, 0.45f, 0.35f), radius = 1.2f, count = 3 });
                    corpse.Destroy(DestroyMode.Vanish);
                    break;
                }
                case ShinobiArt.Infantilize: Infantilize(c, t); break;
                case ShinobiArt.RestoreAge: (t.health.hediffSet.GetFirstHediffOfDef(RZ_ShinobiDefOf.RZ_Infantilized) as Hediff_Infantilized)?.Undo(); break;
            }
        }

        /// <summary>Steel thread: a wire whipped out to the target that cuts and binds everyone along it.</summary>
        private static void Thread(Pawn c, Map map, LocalTargetInfo target)
        {
            Vector3 a = c.DrawPos, b = target.CenterVector3, dir = FxMath.Flat(b - a);
            float len = dir.magnitude;
            if (len < 0.1f) return;
            dir /= len;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => p != c && !p.Dead && p.HostileTo(c)).ToList())
            {
                Vector3 v = FxMath.Flat(p.DrawPos - a);
                float along = Vector3.Dot(v, dir);
                if (along < 0f || along > len + 0.5f || (v - dir * along).magnitude > 0.7f) continue;
                Arc9.Cut(c, p, 10f);
                if (!p.Dead) p.stances?.stunner?.StunFor(180, c, true, true, false);
            }
            if (FxManager.On) FxManager.Add(map, new FxBeam { from = a, to = b, col = new Color(0.85f, 0.88f, 0.95f), width = 0.06f, life = 0.8f, impact = false });
        }

        /// <summary>Olbart's rarest technique: a touch that alters the Od, and the body goes back to a child's.</summary>
        private static void Infantilize(Pawn c, Pawn t)
        {
            var h = (Hediff_Infantilized)HediffMaker.MakeHediff(RZ_ShinobiDefOf.RZ_Infantilized, t);
            h.originalAge = t.ageTracker.AgeBiologicalTicks;
            h.originalBody = t.story?.bodyType;
            h.Severity = 0.05f;
            t.health.AddHediff(h);
            // Through a stolen mask (Chisha's way), the memories are sealed as well: the skills of a lifetime go with the years.
            if (Noh.Worn(c) != null && t.skills != null)
            {
                h.sealedSkills = new Dictionary<SkillDef, int>();
                foreach (SkillRecord s in t.skills.skills) { h.sealedSkills[s.def] = s.Level; s.Level = s.Level / 4; }
            }
            t.ageTracker.AgeBiologicalTicks = 10L * GenDate.TicksPerYear;
            if (t.story != null && BodyTypeDefOf.Child != null) t.story.bodyType = BodyTypeDefOf.Child;
            // Nothing made for a grown body fits any more.
            if (t.apparel != null)
                foreach (Apparel ap in t.apparel.WornApparel.ToList())
                    if (!ap.def.apparel.developmentalStageFilter.Has(DevelopmentalStage.Child)) t.apparel.TryDrop(ap, out _, t.PositionHeld);
            t.Drawer?.renderer?.SetAllGraphicsDirty();
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxBurst { at = t.DrawPos, col = new Color(0.9f, 0.85f, 0.7f), radius = 0.7f, sparks = 8 });
            Messages.Message("RZ_InfantilizedMsg".Translate(t.Named("PAWN"), c.Named("BY")), t, MessageTypeDefOf.NeutralEvent);
        }
    }

    // ───────────────────────── The Book of Techniques ─────────────────────────

    public class CompProperties_TechniqueBook : CompProperties_UseEffect
    {
        public CompProperties_TechniqueBook() => compClass = typeof(CompUseEffect_TechniqueBook);
    }

    /// <summary>
    /// A shinobi's record of every technique they've seen. Someone strong enough (melee 8) can begin the brutal
    /// training from it; a jonin who studies it may master the rarest technique in it, Infantilization.
    /// </summary>
    public class CompUseEffect_TechniqueBook : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!RZMod.Settings.shinobi) return "RZ_Disabled".Translate();
            if (p.health.hediffSet.HasHediff(RZ_ShinobiDefOf.RZ_ShinobiTraining)) return "RZ_AlreadyTraining".Translate();
            int r = Shinobi.Rank(p);
            if (r == 0 && ((p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) < 8 || p.ageTracker.AgeBiologicalYears < 13)) return "RZ_TooWeakForTraining".Translate();
            if (r > 0 && r < 3) return "RZ_BookNothingNew".Translate();
            if (r >= 3 && p.story.traits.HasTrait(RZ_ShinobiDefOf.RZ_InfantilizationArt)) return "RZ_BookNothingNew".Translate();
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            if (Shinobi.Rank(usedBy) == 0)
            {
                usedBy.health.AddHediff(RZ_ShinobiDefOf.RZ_ShinobiTraining);
                Messages.Message("RZ_ShinobiTrainingBegins".Translate(usedBy.Named("PAWN")), usedBy, MessageTypeDefOf.NeutralEvent);
                return;
            }
            if (Rand.Chance(0.4f))
            {
                usedBy.story.traits.GainTrait(new Trait(RZ_ShinobiDefOf.RZ_InfantilizationArt));
                Shinobi.Sync(usedBy);
                Find.LetterStack.ReceiveLetter("RZ_InfantilizationLearnedLabel".Translate(), "RZ_InfantilizationLearned".Translate(usedBy.Named("PAWN")), LetterDefOf.PositiveEvent, usedBy);
            }
            else Messages.Message("RZ_InfantilizationNotYet".Translate(usedBy.Named("PAWN")), usedBy, MessageTypeDefOf.NeutralEvent);
        }
    }

    // ───────────────────────── Assassins ─────────────────────────

    /// <summary>Shinobi sent from Kararagi or Vollachia: a small group, arriving unseen. Mostly genin; some chunin; now and then a jonin.</summary>
    public class IncidentWorker_ShinobiAssassins : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) => RZMod.Settings.shinobi && RZMod.Settings.shinobiAssassins && parms.target is Map;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction f = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
            if (f == null || !f.def.humanlikeFaction) return false;
            parms.faction = f;
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            parms.points = Mathf.Max(200f, parms.points * 0.5f);
            parms.forced = true;
            var before = new HashSet<Pawn>(map.mapPawns.SpawnedPawnsInFaction(f));
            if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) return false;
            List<Pawn> came = map.mapPawns.SpawnedPawnsInFaction(f).Where(p => !before.Contains(p) && p.RaceProps.Humanlike).ToList();
            foreach (Pawn p in came)
            {
                float roll = Rand.Value;
                Shinobi.SetRank(p, roll < 0.05f ? 3 : roll < 0.3f ? 2 : 1);
                p.health.AddHediff(RZ_ShinobiDefOf.RZ_PresenceErased);
            }
            Find.LetterStack.ReceiveLetter("RZ_ShinobiAssassinsLabel".Translate(), "RZ_ShinobiAssassins".Translate(f.Name), LetterDefOf.ThreatBig, new LookTargets(came));
            return true;
        }
    }

    public static class ShinobiFx
    {
        /// <summary>The poison steams; steel body has a dull sheen; a hidden shinobi shows, to their own side only, as a faint outline.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_ShinobiDefOf.RZ_PresenceErased == null) return;
            HediffSet set = p.health.hediffSet;
            if (set.HasHediff(RZ_ShinobiDefOf.RZ_SteelBody))
                d.Sprite(FxMats.Ring, new Color(0.75f, 0.78f, 0.82f, 0.55f + 0.15f * Mathf.Sin(clock * 4f)), p.DrawPos, 1.3f, 0f, 0.003f);
            if (set.HasHediff(RZ_ShinobiDefOf.RZ_ShinobiPoison) && !d.Light)
                d.Sprite(FxMats.Puff, new Color(0.75f, 0.85f, 0.6f, 0.35f), p.DrawPos + Vector3.forward * (0.2f + Mathf.Repeat(clock * 0.5f, 0.5f)), 0.6f, clock * 40f, 0.0035f);
            if (set.HasHediff(RZ_ShinobiDefOf.RZ_PresenceErased) && p.Faction == Faction.OfPlayerSilentFail)
                d.Sprite(FxMats.Ring, new Color(0.5f, 0.5f, 0.6f, 0.25f), p.DrawPos, 1.1f, clock * 20f, 0.0028f);
        }
    }
}
