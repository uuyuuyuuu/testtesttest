using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_LustDefOf
    {
        public static HediffDef RZ_Captivated;
        public static HediffDef RZ_DragonForm;
        public static HediffDef RZ_Transfigured;
        public static HediffDef RZ_Mimicry;
        public static HediffDef RZ_DragonBloodCurse;
        public static HediffDef RZ_DragonBlooded;
        public static ThoughtDef RZ_SawBeloved;
        public static ThoughtDef RZ_BelovedSocial;
        public static ThoughtDef RZ_Understood;
        public static DamageDef RZ_BlackFlame;
        static RZ_LustDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_LustDefOf));
    }

    public static class LustUtility
    {
        public static GeneDef LustGene(Pawn p) => GreedUtility.FactorGene(p, "RZ_Lust");

        public static float Sight(Pawn p) => p.health?.capacities?.GetLevel(PawnCapacityDefOf.Sight) ?? 0f;

        public static bool SeesBearer(Pawn watcher, Pawn bearer, float range) =>
            bearer != null && bearer.Spawned && watcher.Spawned && bearer.Map == watcher.Map && !bearer.Downed
            && watcher.Position.InHorDistOf(bearer.Position, range) && GenSight.LineOfSight(bearer.Position, watcher.Position, bearer.Map);

        public static void Captivate(Pawn victim, Pawn bearer, float cap)
        {
            if (DivineProtections.Has(victim, RZ_DPDefOf.RZ_DP_WindReading)) return;   // Wind Reading sees through her
            if (Carmilla.ToughHeart(victim)) return;   // her guards' hearts are tough enough
            TraitDef nerves = DefDatabase<TraitDef>.GetNamedSilentFail("Nerves");
            if (nerves != null && victim.story?.traits?.GetTrait(nerves)?.Degree >= 2) cap = Mathf.Min(cap, 0.5f);   // a tough heart resists, to an extent
            var h = victim.health.hediffSet.GetFirstHediff<Hediff_Captivated>();
            if (h == null)
            {
                h = (Hediff_Captivated)HediffMaker.MakeHediff(RZ_LustDefOf.RZ_Captivated, victim);
                h.captivator = bearer;
                h.cap = cap;
                h.Severity = 0.05f;
                victim.health.AddHediff(h);
            }
            else
            {
                h.captivator = bearer;
                h.cap = Mathf.Max(h.cap, cap);
            }
            // The worst match there is: captivate someone soul-linked (Sirius's Wrath), and everyone linked to them is captivated too.
            if (!spreading && victim.health.hediffSet.GetFirstHediff<Hediff_SoulLink>() is Hediff_SoulLink link)
            {
                spreading = true;
                try { foreach (Pawn o in link.Others().ToList()) Captivate(o, bearer, cap); }
                finally { spreading = false; }
            }
        }

        private static bool spreading;

        /// <summary>Copy another pawn's look onto <paramref name="p"/>. Returns false if there was nothing to copy.</summary>
        public static void CopyLook(Pawn p, Pawn from)
        {
            if (p.story == null || from.story == null) return;
            p.story.hairDef = from.story.hairDef;
            p.story.HairColor = from.story.HairColor;
            p.story.skinColorOverride = from.story.SkinColor;
            if (from.gender == p.gender)
            {
                p.story.headType = from.story.headType;
                p.story.bodyType = from.story.bodyType;
                if (p.style != null) p.style.beardDef = from.style?.beardDef;
            }
            Refresh(p);
        }

        public static void Refresh(Pawn p)
        {
            p.Drawer?.renderer?.SetAllGraphicsDirty();
            PortraitsCache.SetDirty(p);
        }
    }

    // ═════════════════════════ Faceless Bride ═════════════════════════

    public class CompProperties_LethalCaptivation : CompProperties_AbilityEffect
    {
        public float radius = 5.9f;
        public float strain = 0.25f;
        public CompProperties_LethalCaptivation() => compClass = typeof(CompAbilityEffect_LethalCaptivation);
    }

    /// <summary>Every enemy in the area who can see the bearer is captivated. Left looking long enough, they forget to breathe.</summary>
    public class CompAbilityEffect_LethalCaptivation : CompAbilityEffect
    {
        public new CompProperties_LethalCaptivation Props => (CompProperties_LethalCaptivation)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn b = parent.pawn;
            if (b.Map == null) return;
            int n = 0;
            foreach (Pawn p in b.Map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.HostileTo(b) && x.Position.InHorDistOf(target.Cell, Props.radius)).ToList())
            {
                if (LustUtility.Sight(p) <= 0.05f || !LustUtility.SeesBearer(p, b, 30f)) continue;
                LustUtility.Captivate(p, b, 1f);
                n++;
            }
            Messages.Message("RZ_CaptivatedN".Translate(b.Named("PAWN"), n), b, MessageTypeDefOf.NeutralEvent, false);
            WitchFactorUtility.AddStrain(b, Props.strain, LustUtility.LustGene(b));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>
    /// Captivated: frozen in place, feeling nothing, watching. Deepens every second the bearer stays in sight
    /// (faster with better eyesight) and ebbs when they don't. At the very end, the heart simply stops.
    /// <c>cap</c> limits how deep it can go: the passive allure never kills.
    /// </summary>
    public class Hediff_Captivated : HediffWithComps
    {
        public Pawn captivator;
        public float cap = 1f;

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (!pawn.IsHashIntervalTick(60, delta) || pawn.Dead) return;
            bool watching = LustUtility.SeesBearer(pawn, captivator, 30f);
            if (watching) Severity = Mathf.Min(cap, Severity + 0.03f * Mathf.Clamp(LustUtility.Sight(pawn), 0.2f, 1.5f));
            else Severity -= 0.06f;
            if (watching && Severity > 0.1f) pawn.stances?.stunner?.StunFor(75, captivator, false, false, false);
        }

        public override bool ShouldRemove => base.ShouldRemove || captivator == null || captivator.Dead;

        public override string LabelInBrackets => captivator?.LabelShort;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref captivator, "captivator");
            Scribe_Values.Look(ref cap, "cap", 1f);
        }
    }

    /// <summary>
    /// The Faceless Bride's curse: just existing is dangerous. Now and then someone nearby loses themselves
    /// staring at the bearer. It never goes deep enough to kill, but they stop whatever they were doing.
    /// </summary>
    public class Hediff_Allure : HediffWithComps
    {
        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            bool veiled = RZ_WrathLustDefOf.RZ_FacelessVeil != null && pawn.health.hediffSet.HasHediff(RZ_WrathLustDefOf.RZ_FacelessVeil);
            if (!pawn.IsHashIntervalTick(veiled ? 600 : 2500, delta) || !pawn.Spawned || pawn.Downed || !Rand.Chance(veiled ? 0.5f : 0.15f)) return;
            Pawn victim = pawn.Map.mapPawns.AllPawnsSpawned
                .Where(p => p != pawn && p.RaceProps.Humanlike && !p.Dead && !p.Downed && LustUtility.Sight(p) > 0.05f
                            && !WitchFactorUtility.FactorsOf(p).Any() && !Carmilla.ToughHeart(p) && LustUtility.SeesBearer(p, pawn, 8f))
                .RandomElementWithFallback();
            if (victim == null) return;
            LustUtility.Captivate(victim, pawn, 0.35f);
            if (PawnUtility.ShouldSendNotificationAbout(victim))
                Messages.Message("RZ_AllureVictim".Translate(victim.Named("VICTIM"), pawn.Named("BEARER")), victim, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    public class CompProperties_BelovedIllusion : CompProperties_AbilityEffect
    {
        public float strain = 0.1f;
        public CompProperties_BelovedIllusion() => compClass = typeof(CompAbilityEffect_BelovedIllusion);
    }

    /// <summary>The target sees and hears the bearer as the person they most want to see.</summary>
    public class CompAbilityEffect_BelovedIllusion : CompAbilityEffect
    {
        public new CompProperties_BelovedIllusion Props => (CompProperties_BelovedIllusion)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && target.Pawn.RaceProps.Humanlike && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, b = parent.pawn;
            if (v.HostileTo(b))
            {
                // An enemy suddenly faced with someone they love: lost and wandering.
                if (Rand.Chance(0.75f * Mathf.Clamp01(LustUtility.Sight(v))))
                    v.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, "RZ_IllusionReason".Translate(),
                        true, true, false, null, false, false, false);
            }
            else
            {
                v.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_LustDefOf.RZ_SawBeloved);
                v.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_LustDefOf.RZ_BelovedSocial, b);
                if (v.IsPrisonerOfColony && v.guest != null)
                {
                    v.guest.resistance = Mathf.Max(0f, v.guest.resistance - 6f);
                    v.guest.will = Mathf.Max(0f, v.guest.will - 2f);
                }
            }
            if (v.Spawned) MoteMaker.ThrowText(v.DrawPos, v.Map, "RZ_IllusionMote".Translate(), new Color(0.95f, 0.7f, 0.8f), 2.5f);
            WitchFactorUtility.AddStrain(b, Props.strain, LustUtility.LustGene(b));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_EmpathicUnderstanding : CompProperties_AbilityEffect
    {
        public float radius = 7.9f;
        public float strain = 0.12f;
        public CompProperties_EmpathicUnderstanding() => compClass = typeof(CompAbilityEffect_EmpathicUnderstanding);
    }

    /// <summary>Everyone nearby suddenly understands how everyone else feels: grudges between them dissolve and fights stop.</summary>
    public class CompAbilityEffect_EmpathicUnderstanding : CompAbilityEffect
    {
        public new CompProperties_EmpathicUnderstanding Props => (CompProperties_EmpathicUnderstanding)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn b = parent.pawn;
            if (b.Map == null) return;
            var group = b.Map.mapPawns.AllPawnsSpawned
                .Where(p => p.RaceProps.Humanlike && !p.Dead && !p.HostileTo(b) && p.Position.InHorDistOf(b.Position, Props.radius)).ToList();
            foreach (Pawn p in group)
            {
                var mem = p.needs?.mood?.thoughts?.memories;
                if (mem != null)
                {
                    foreach (Thought_Memory t in mem.Memories.Where(t => t is ISocialThought s && group.Contains(s.OtherPawn()) && s.OpinionOffset() < 0f).ToList())
                        mem.RemoveMemory(t);
                    foreach (Pawn o in group) if (o != p) mem.TryGainMemory(RZ_LustDefOf.RZ_Understood, o);
                }
                if (p.InMentalState && !p.InAggroMentalState) p.MentalState.RecoverFromState();
                else if (p.MentalStateDef == MentalStateDefOf.SocialFighting) p.MentalState.RecoverFromState();
            }
            Messages.Message("RZ_UnderstoodN".Translate(b.Named("PAWN"), group.Count), b, MessageTypeDefOf.PositiveEvent, false);
            WitchFactorUtility.AddStrain(b, Props.strain, LustUtility.LustGene(b));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);
        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ═════════════════════════ Transmutation ═════════════════════════

    /// <summary>Simple self-cast: put on a hediff (replacing any old copy) and pay strain. Used by Beast Limbs and Dragon Form.</summary>
    public class CompProperties_SelfHediff : CompProperties_AbilityEffect
    {
        public HediffDef hediff;
        public float strain = 0.1f;
        public CompProperties_SelfHediff() => compClass = typeof(CompAbilityEffect_SelfHediff);
    }

    public class CompAbilityEffect_SelfHediff : CompAbilityEffect
    {
        public new CompProperties_SelfHediff Props => (CompProperties_SelfHediff)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff old = p.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
            if (old != null) p.health.RemoveHediff(old);
            p.health.AddHediff(Props.hediff);
            if (p.Spawned) FleckMaker.ThrowDustPuffThick(p.DrawPos, p.Map, 2f, new Color(0.2f, 0.12f, 0.16f));
            WitchFactorUtility.AddStrain(p, Props.strain, WitchFactorUtility.FactorsOf(p).FirstOrDefault()?.def);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>A black dragon: the body is swapped for a hulking frame for the duration and put back afterwards.</summary>
    public class Hediff_DragonForm : HediffWithComps
    {
        private BodyTypeDef origBody;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (pawn.story == null) return;
            origBody = pawn.story.bodyType;
            pawn.story.bodyType = BodyTypeDefOf.Hulk;
            LustUtility.Refresh(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.story == null || origBody == null) return;
            pawn.story.bodyType = origBody;
            LustUtility.Refresh(pawn);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_EndDragon".Translate(),
                defaultDesc = "RZ_EndDragonDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Abilities/DragonForm"),
                defaultIconColor = new Color(0.55f, 0.55f, 0.55f),
                action = () => { if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this); },
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref origBody, "origBody");
        }
    }

    public class CompProperties_BlackFlames : CompProperties_AbilityEffect
    {
        public float radius = 3.9f;
        public FloatRange damage = new FloatRange(18f, 26f);
        public float strain = 0.08f;
        public CompProperties_BlackFlames() => compClass = typeof(CompAbilityEffect_BlackFlames);
    }

    /// <summary>Only in dragon form: jet-black fire that burns everyone in the area and sets it alight.</summary>
    public class CompAbilityEffect_BlackFlames : CompAbilityEffect
    {
        public new CompProperties_BlackFlames Props => (CompProperties_BlackFlames)props;

        public override bool GizmoDisabled(out string reason)
        {
            if (!parent.pawn.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonForm)) { reason = "RZ_NeedsDragon".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn b = parent.pawn;
            Map map = b.Map;
            if (map == null) return;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(target.Cell, Props.radius, true))
            {
                if (!c.InBounds(map)) continue;
                FleckMaker.ThrowSmoke(c.ToVector3Shifted(), map, 1.6f);
                if (Rand.Chance(0.5f)) FireUtility.TryStartFireIn(c, map, 0.6f, b);
            }
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(target.Cell, map, Props.radius, true).OfType<Pawn>().Where(p => p != b && !p.Dead).ToList())
                p.TakeDamage(new DamageInfo(RZ_LustDefOf.RZ_BlackFlame, Props.damage.RandomInRange, 0.5f, -1f, b));
            WitchFactorUtility.AddStrain(b, Props.strain, LustUtility.LustGene(b));
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_Regenerate : CompProperties_AbilityEffect
    {
        public float strain = 0.25f;
        public CompProperties_Regenerate() => compClass = typeof(CompAbilityEffect_Regenerate);
    }

    /// <summary>Reshape damaged flesh into undamaged flesh: every wound and scar is gone and every lost part grows back.</summary>
    public class CompAbilityEffect_Regenerate : CompAbilityEffect
    {
        public new CompProperties_Regenerate Props => (CompProperties_Regenerate)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            foreach (Hediff_MissingPart m in p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().OrderBy(m => m.Part.depth).ToList())
                if (p.health.hediffSet.hediffs.Contains(m)) p.health.RestorePart(m.Part, null, true);
            foreach (Hediff_Injury i in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())
                p.health.RemoveHediff(i);
            if (p.Spawned) FleckMaker.ThrowDustPuffThick(p.DrawPos, p.Map, 2f, new Color(0.45f, 0.08f, 0.12f));
            WitchFactorUtility.AddStrain(p, Props.strain, LustUtility.LustGene(p));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_Transfigure : CompProperties_AbilityEffect
    {
        public List<PawnKindDef> forms;
        public float strain = 0.2f;
        public CompProperties_Transfigure() => compClass = typeof(CompAbilityEffect_Transfigure);
    }

    /// <summary>
    /// Turn a helpless person into an animal of the bearer's choice. The animal belongs to the bearer and carries the
    /// person's name. The person isn't gone: they're kept aside and Restore Form brings them back. If the animal dies, so do they.
    /// </summary>
    public class CompAbilityEffect_Transfigure : CompAbilityEffect
    {
        public new CompProperties_Transfigure Props => (CompProperties_Transfigure)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn v = target.Pawn;
            bool ok = v != null && v != parent.pawn && v.RaceProps.Humanlike && !v.Dead
                      && (v.Downed || v.IsPrisonerOfColony || v.IsSlaveOfColony) && !WitchFactorUtility.FactorsOf(v).Any();
            if (!ok && throwMessages) Messages.Message("RZ_TransfigureTarget".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, b = parent.pawn;
            Ability ability = parent;
            bool chosen = false;
            // Someone the player doesn't control picks for themselves.
            if (!b.IsColonistPlayerControlled)
            {
                PawnKindDef k = Props.forms?.Where(x => x != null).RandomElementWithFallback();
                if (k != null && !v.Dead && v.Spawned) { Transfigure(v, b, k); WitchFactorUtility.AddStrain(b, Props.strain, LustUtility.LustGene(b)); }
                return;
            }
            var opts = (Props.forms ?? new List<PawnKindDef>()).Where(k => k != null).Select(k => new FloatMenuOption(k.LabelCap, () =>
            {
                if (chosen || v.Dead || !v.Spawned) return;
                chosen = true;
                Transfigure(v, b, k);
                WitchFactorUtility.AddStrain(b, Props.strain, LustUtility.LustGene(b));
            })).ToList();
            if (opts.Count == 0) return;
            // Closing the menu without choosing gives the cooldown back.
            var menu = new FloatMenu(opts, "RZ_TransfigureInto".Translate(v.LabelShort));
            menu.onCloseCallback = () => { if (!chosen) ability.ResetCooldown(); };
            Find.WindowStack.Add(menu);
        }

        public static void Transfigure(Pawn v, Pawn bearer, PawnKindDef kind)
        {
            Map map = v.Map;
            IntVec3 pos = v.Position;
            // An enemy's victim doesn't serve them: it's left bewildered and wild, to be kept safe until the bearer falls.
            Faction side = bearer.Faction == Faction.OfPlayerSilentFail || bearer.Faction == v.Faction ? bearer.Faction : null;
            Pawn animal = PawnGenerator.GeneratePawn(kind, side, null);
            animal.Name = new NameSingle(v.LabelShort);
            v.DeSpawn();
            Find.WorldPawns.PassToWorld(v, PawnDiscardDecideMode.KeepForever);
            GenSpawn.Spawn(animal, pos, map);
            var h = (Hediff_Transfigured)HediffMaker.MakeHediff(RZ_LustDefOf.RZ_Transfigured, animal);
            h.original = v;
            h.caster = bearer;
            animal.health.AddHediff(h);
            FleckMaker.ThrowDustPuffThick(animal.DrawPos, map, 2.5f, new Color(0.45f, 0.08f, 0.12f));
            Messages.Message("RZ_Transfigured".Translate(v.Named("VICTIM"), kind.label), animal, MessageTypeDefOf.NeutralEvent);
        }
    }

    public class Hediff_Transfigured : HediffWithComps
    {
        public Pawn original;
        public Pawn caster;

        // Kill the Lust bearer who did it and the spell breaks: the victim comes back as themselves.
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (original == null || caster == null || !pawn.Spawned || !pawn.IsHashIntervalTick(250, delta)) return;
            if (caster.Dead) WitchFactorComponent.Instance?.Defer(Restore);
        }

        public override string LabelInBrackets => original?.LabelShort;

        public void Restore()
        {
            if (original == null || !pawn.Spawned) return;
            Map map = pawn.Map;
            IntVec3 pos = pawn.Position;
            Pawn o = original;
            original = null;
            if (Find.WorldPawns.Contains(o)) Find.WorldPawns.RemovePawn(o);
            GenSpawn.Spawn(o, pos, map);
            pawn.Destroy(DestroyMode.Vanish);
            FleckMaker.ThrowDustPuffThick(o.DrawPos, map, 2.5f, new Color(0.45f, 0.08f, 0.12f));
            Messages.Message("RZ_Restored".Translate(o.Named("VICTIM")), o, MessageTypeDefOf.PositiveEvent);
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Pawn o = original;
            original = null;
            if (o == null || o.Dead) return;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                try { o.Kill(null); }
                catch (System.Exception e) { Log.Warning($"[Re:Zero] Couldn't kill transfigured original {o}: {e.Message}"); }
                Messages.Message("RZ_TransfiguredDied".Translate(o.Named("VICTIM")), MessageTypeDefOf.NegativeEvent);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref original, "original", true);
            Scribe_References.Look(ref caster, "caster");
        }
    }

    public class CompProperties_RestoreForm : CompProperties_AbilityEffect
    {
        public CompProperties_RestoreForm() => compClass = typeof(CompAbilityEffect_RestoreForm);
    }

    public class CompAbilityEffect_RestoreForm : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            bool ok = target.Pawn?.health?.hediffSet?.GetFirstHediff<Hediff_Transfigured>()?.original != null
                      || (RZ_VainLustDefOf.RZ_FleshLump != null && target.Pawn?.health?.hediffSet?.HasHediff(RZ_VainLustDefOf.RZ_FleshLump) == true);
            if (!ok && throwMessages) Messages.Message("RZ_NotTransfigured".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Hediff lump = RZ_VainLustDefOf.RZ_FleshLump != null ? target.Pawn.health.hediffSet.GetFirstHediffOfDef(RZ_VainLustDefOf.RZ_FleshLump) : null;
            if (lump != null) { target.Pawn.health.RemoveHediff(lump); return; }
            target.Pawn.health.hediffSet.GetFirstHediff<Hediff_Transfigured>()?.Restore();
        }
    }

    public class CompProperties_Mimic : CompProperties_AbilityEffect
    {
        public float strain = 0.08f;
        public CompProperties_Mimic() => compClass = typeof(CompAbilityEffect_Mimic);
    }

    /// <summary>Take on someone else's face, hair and build (and, canonically, voice and gait) for a day.</summary>
    public class CompAbilityEffect_Mimic : CompAbilityEffect
    {
        public new CompProperties_Mimic Props => (CompProperties_Mimic)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && target.Pawn != parent.pawn && target.Pawn.RaceProps.Humanlike && target.Pawn.story != null && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_Mimicry);
            if (old != null) p.health.RemoveHediff(old);   // puts the true face back first
            var h = (Hediff_Mimicry)HediffMaker.MakeHediff(RZ_LustDefOf.RZ_Mimicry, p);
            h.copied = target.Pawn.LabelShort;
            h.source = target.Pawn;
            p.health.AddHediff(h);
            WitchFactorUtility.AddStrain(p, Props.strain, LustUtility.LustGene(p));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class Hediff_Mimicry : HediffWithComps
    {
        public string copied;
        public Pawn source;
        private HairDef hair; private Color hairColor; private HeadTypeDef head; private BodyTypeDef body; private Color? skin; private BeardDef beard;
        private bool saved;

        public override string LabelInBrackets => copied;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (pawn.story == null || source == null) return;
            hair = pawn.story.hairDef; hairColor = pawn.story.HairColor; head = pawn.story.headType; body = pawn.story.bodyType;
            skin = pawn.story.skinColorOverride; beard = pawn.style?.beardDef; saved = true;
            LustUtility.CopyLook(pawn, source);
            source = null;
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (!saved || pawn.story == null) return;
            pawn.story.hairDef = hair; pawn.story.HairColor = hairColor; pawn.story.headType = head;
            pawn.story.bodyType = pawn.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonForm) ? BodyTypeDefOf.Hulk : body;
            pawn.story.skinColorOverride = skin;
            if (pawn.style != null) pawn.style.beardDef = beard;
            LustUtility.Refresh(pawn);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_EndMimic".Translate(),
                defaultDesc = "RZ_EndMimicDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Abilities/Mimic"),
                defaultIconColor = new Color(0.55f, 0.55f, 0.55f),
                action = () => { if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this); },
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref copied, "copied");
            Scribe_Values.Look(ref saved, "saved");
            Scribe_Defs.Look(ref hair, "hair");
            Scribe_Values.Look(ref hairColor, "hairColor");
            Scribe_Defs.Look(ref head, "head");
            Scribe_Defs.Look(ref body, "body");
            Scribe_Values.Look(ref skin, "skin");
            Scribe_Defs.Look(ref beard, "beard");
        }
    }

    public class CompProperties_RatScatter : CompProperties_AbilityEffect
    {
        public float strain = 0.1f;
        public CompProperties_RatScatter() => compClass = typeof(CompAbilityEffect_RatScatter);
    }

    /// <summary>Come apart into a swarm of rats, scatter through any gap, and pull back together somewhere else. Shakes off stuns.</summary>
    public class CompAbilityEffect_RatScatter : CompAbilityEffect
    {
        public new CompProperties_RatScatter Props => (CompProperties_RatScatter)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Map map = parent.pawn.Map;
            bool ok = map != null && target.Cell.IsValid && target.Cell.InBounds(map) && target.Cell.Standable(map) && !target.Cell.Fogged(map);
            if (!ok && throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Map map = p.Map;
            Vector3 from = p.DrawPos;
            p.stances?.stunner?.StopStun();
            p.Position = target.Cell;
            p.Notify_Teleported(true, true);
            if (FxManager.On) FxManager.Add(map, new FxRatSwarm { from = from, to = p.DrawPos });
            else Swarm(p.DrawPos, map);
            MoveFx.Hide(p, 70);
            WitchFactorUtility.AddStrain(p, Props.strain, LustUtility.LustGene(p));
        }

        public static void Swarm(Vector3 at, Map map)
        {
            for (int i = 0; i < 8; i++)
                FleckMaker.ThrowDustPuffThick(at + new Vector3(Rand.Range(-1.2f, 1.2f), 0f, Rand.Range(-1.2f, 1.2f)), map, Rand.Range(0.6f, 1.1f), new Color(0.25f, 0.22f, 0.2f));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_DragonBlood : CompProperties_AbilityEffect
    {
        public float symbiosisChance = 0.2f;
        public float strain = 0.15f;
        public CompProperties_DragonBlood() => compClass = typeof(CompAbilityEffect_DragonBlood);
    }

    /// <summary>Infect someone with cursed dragon's blood. Most fall gravely ill; a lucky few bond with it instead.</summary>
    public class CompAbilityEffect_DragonBlood : CompAbilityEffect
    {
        public new CompProperties_DragonBlood Props => (CompProperties_DragonBlood)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn v = target.Pawn;
            bool ok = v != null && v != parent.pawn && !v.Dead && !v.RaceProps.IsMechanoid
                      && !v.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonBloodCurse) && !v.health.hediffSet.HasHediff(RZ_LustDefOf.RZ_DragonBlooded);
            if (!ok && throwMessages) Messages.Message("RZ_InvalidTarget".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn;
            bool symbiosis = Rand.Chance(Props.symbiosisChance);
            v.health.AddHediff(symbiosis ? RZ_LustDefOf.RZ_DragonBlooded : RZ_LustDefOf.RZ_DragonBloodCurse);
            Messages.Message((symbiosis ? "RZ_DragonBloodSymbiosis" : "RZ_DragonBloodCursed").Translate(v.Named("VICTIM")), v,
                symbiosis ? MessageTypeDefOf.NeutralEvent : MessageTypeDefOf.NegativeHealthEvent);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, LustUtility.LustGene(parent.pawn));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>Transmutation's passive: a captive bearer eventually comes apart into rats and slips away. Called from Gene_WitchFactor.</summary>
    public static class RatEscape
    {
        public static void TryEscape(Pawn p)
        {
            if (!p.Spawned || !p.IsPrisonerOfColony || p.Downed || !Rand.Chance(0.02f)) return;
            Map map = p.Map;
            PawnKindDef rat = DefDatabase<PawnKindDef>.GetNamedSilentFail("Rat");
            if (rat != null)
                for (int i = 0; i < 5; i++)
                {
                    Pawn r = PawnGenerator.GeneratePawn(rat, null, null);
                    GenSpawn.Spawn(r, CellFinder.RandomClosewalkCellNear(p.Position, map, 2), map);
                    r.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.PanicFlee, null, true, false, false, null, false, false, false);
                }
            CompAbilityEffect_RatScatter.Swarm(p.DrawPos, map);
            p.guest?.SetGuestStatus(null, GuestStatus.Guest);
            p.DeSpawn();
            Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
            Find.LetterStack.ReceiveLetter("RZ_RatEscapeLabel".Translate(), "RZ_RatEscape".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent);
        }
    }
}
