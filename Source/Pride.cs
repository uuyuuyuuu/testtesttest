using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_PrideDefOf
    {
        public static HediffDef RZ_RingCurse;
        public static HediffDef RZ_LimbRot;
        public static HediffDef RZ_Strangled;
        public static HediffDef RZ_Overdrawn;
        public static HediffDef RZ_Spent;
        static RZ_PrideDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_PrideDefOf));
    }

    // ═════════════════════════ Judgment ═════════════════════════

    /// <summary>
    /// Typhon's standards, adapted to what RimWorld tracks. Sin rises with official guilt (killing during a breakdown),
    /// humanlike kills, cruel traits and hostility toward the judge; kindness and childhood lower it.
    /// Anything without the capacity for guilt (animals, machines, entities) can't be judged.
    /// </summary>
    public static class Judgment
    {
        public const float Threshold = 2f;

        public static bool CanBeJudged(Pawn p) => p != null && p.RaceProps.Humanlike && !p.Dead && !Coffins.In(p);   // inside the Centipede Coffin there's no mind for Pride to judge

        public static float Sin(Pawn p, Pawn judge)
        {
            if (!CanBeJudged(p)) return 0f;
            float s = 0f;
            if (p.guilt != null && p.guilt.IsGuilty) s += 5f;
            if (p.records != null) s += Mathf.Min(6f, p.records.GetValue(RecordDefOf.KillsHumanlikes) * 0.5f);
            var traits = p.story?.traits;
            if (traits != null)
            {
                if (traits.HasTrait(TraitDefOf.Psychopath)) s += 2f;
                if (Has(traits, "Bloodlust")) s += 1.5f;
                if (Has(traits, "Cannibal")) s += 1f;
                if (traits.HasTrait(TraitDefOf.Kind)) s -= 2f;
            }
            if (judge != null && p.HostileTo(judge)) s += 2f;
            if (p.DevelopmentalStage.Juvenile()) s -= 2f;
            return Mathf.Max(0f, s);
        }

        private static bool Has(TraitSet t, string name)
        {
            TraitDef d = DefDatabase<TraitDef>.GetNamedSilentFail(name);
            return d != null && t.HasTrait(d);
        }

        public static string Verdict(Pawn p, Pawn judge)
        {
            if (!CanBeJudged(p)) return "RZ_VerdictNone".Translate();
            float s = Sin(p, judge);
            return (s >= Threshold ? "RZ_VerdictGuilty" : "RZ_VerdictInnocent").Translate(s.ToString("0.#"));
        }

        /// <summary>Limbs that can crumble, smallest first: fingers and toes, then hands and feet, then arms and legs.</summary>
        public static IEnumerable<BodyPartRecord> Crumbleable(Pawn p) =>
            p.health.hediffSet.GetNotMissingParts().Where(x => x.def.tags != null && x.depth == BodyPartDepth.Outside &&
                (x.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbDigit) || x.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment)
                 || x.def.tags.Contains(BodyPartTagDefOf.MovingLimbDigit) || x.def.tags.Contains(BodyPartTagDefOf.MovingLimbSegment)
                 || x.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore) || x.def.tags.Contains(BodyPartTagDefOf.MovingLimbCore)))
             .OrderBy(x => x.coverageAbsWithChildren);

        /// <summary>The part turns to dust: gone, but no bleeding.</summary>
        public static void Crumble(Pawn p, BodyPartRecord part)
        {
            if (part == null || p.health.hediffSet.PartIsMissing(part)) return;
            var h = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, p, part);
            h.IsFresh = false;
            p.health.AddHediff(h, part);
            if (p.Spawned)
            {
                FleckMaker.ThrowDustPuffThick(p.DrawPos, p.Map, 1.3f, new Color(0.75f, 0.75f, 0.78f));
                MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Crumbles".Translate(part.Label), new Color(0.75f, 0.82f, 0.95f), 2.5f);
            }
        }

        /// <summary>Pass sentence: the heavier the sin, the more crumbles. Unforgivable sin takes the heart.</summary>
        public static void Condemn(Pawn p, Pawn judge, float sin)
        {
            if (sin >= 12f)
            {
                BodyPartRecord heart = GreedUtility.Heart(p);
                if (heart != null) Crumble(p, heart);
                if (!p.Dead) p.Kill(null);
                return;
            }
            int parts = Mathf.Clamp(Mathf.CeilToInt(sin / 2f), 1, 4);
            foreach (BodyPartRecord part in Crumbleable(p).Take(parts).ToList()) Crumble(p, part);
        }

        /// <summary>Damage hook: a guilty hand that strikes the judge crumbles. The blow still lands.</summary>
        public static void Retribution(Pawn judge, DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn attacker) || attacker == judge || attacker.Dead || !attacker.Spawned || dinfo.Def.isRanged) return;
            if (!attacker.Position.AdjacentTo8WayOrInside(judge.Position)) return;
            GeneDef gene = WitchFactorUtility.FactorsOf(judge).FirstOrDefault(f => f.Ext?.retribution == true)?.def;
            if (gene == null || Sin(attacker, judge) < Threshold) return;
            BodyPartRecord hand = Crumbleable(attacker).Where(x => x.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbSegment)).FirstOrDefault()
                                  ?? Crumbleable(attacker).FirstOrDefault();
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (attacker.Dead) return;
                Crumble(attacker, hand);
                WitchFactorUtility.AddStrain(judge, 0.03f, gene);
            });
        }
    }

    public class CompProperties_Judgment : CompProperties_AbilityEffect
    {
        public float radius;          // 0 = single target
        public float strain = 0.12f;
        public CompProperties_Judgment() => compClass = typeof(CompAbilityEffect_Judgment);
    }

    public class CompAbilityEffect_Judgment : CompAbilityEffect
    {
        public new CompProperties_Judgment Props => (CompProperties_Judgment)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.radius > 0f) return base.Valid(target, throwMessages);
            bool ok = Judgment.CanBeJudged(target.Pawn) && target.Pawn != parent.pawn;
            if (!ok && throwMessages) Messages.Message("RZ_CannotJudge".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn judge = parent.pawn;
            var accused = Props.radius > 0f
                ? judge.Map.mapPawns.AllPawnsSpawned.Where(p => p != judge && Judgment.CanBeJudged(p) && p.Position.InHorDistOf(target.Cell, Props.radius)).ToList()
                : new List<Pawn> { target.Pawn };
            int condemned = 0;
            foreach (Pawn p in accused)
            {
                float sin = Judgment.Sin(p, judge);
                bool guilty = sin >= Judgment.Threshold;
                if (p.Spawned) FxManager.Add(p.Map, new FxScale { pawn = p, guilty = guilty, delay = accused.Count > 1 ? Mathf.Min(0.6f, accused.IndexOf(p) * 0.08f) : 0f });
                if (!guilty)
                {
                    if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Innocent".Translate(), new Color(0.85f, 0.9f, 1f), 2f);
                    continue;
                }
                // The sentence falls when the scale settles.
                Pawn accusedPawn = p;
                float weight = sin;
                WitchFactorComponent.Instance?.After(FxManager.On && p.Spawned ? 66 : 0, () => { if (!accusedPawn.Dead) Judgment.Condemn(accusedPawn, judge, weight); });
                condemned++;
            }
            if (Props.radius > 0f)
                Messages.Message("RZ_MassJudgment".Translate(judge.Named("PAWN"), condemned, accused.Count), judge, MessageTypeDefOf.NeutralEvent, false);
            WitchFactorUtility.AddStrain(judge, Props.strain, GreedUtility.FactorGene(judge, "RZ_Pride"));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            Props.radius <= 0f && target.Pawn != null ? Judgment.Verdict(target.Pawn, parent.pawn) : null;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.radius > 0f) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ═════════════════════════ Hubristic Ten Commandments ═════════════════════════

    public enum Ring { Jade, Amber, Azure, Scarlet, Amethyst }

    public static class Rings
    {
        public const int CopiesPerRing = 2;

        public static Color ColorOf(Ring r) => r switch
        {
            Ring.Jade => new Color(0.35f, 0.75f, 0.5f),
            Ring.Amber => new Color(0.95f, 0.7f, 0.25f),
            Ring.Azure => new Color(0.45f, 0.75f, 1f),
            Ring.Scarlet => new Color(0.9f, 0.25f, 0.25f),
            _ => new Color(0.65f, 0.45f, 0.9f),
        };

        public static IEnumerable<Hediff_RingCurse> WornBy(Pawn bearer)
        {
            foreach (Pawn p in PawnCache.MapsAndCaravans)
            {
                var h = p.health?.hediffSet?.GetFirstHediff<Hediff_RingCurse>();
                if (h != null && h.bearer == bearer) yield return h;
            }
        }

        public static int Free(Pawn bearer, Ring r) => CopiesPerRing - WornBy(bearer).Count(h => h.ring == r);
    }

    public class CompProperties_TenCommandments : CompProperties_AbilityEffect
    {
        public float resistChance = 0.5f;   // chance an able-bodied, free target shrugs the ring off
        public float strain = 0.15f;
        public CompProperties_TenCommandments() => compClass = typeof(CompAbilityEffect_TenCommandments);
    }

    /// <summary>Put one of the ten rings on someone: they become a puppet. Pick the ring from a menu; closing it refunds the cooldown.</summary>
    public class CompAbilityEffect_TenCommandments : CompAbilityEffect
    {
        public new CompProperties_TenCommandments Props => (CompProperties_TenCommandments)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            string why = null;
            if (t == null || t == parent.pawn || !t.RaceProps.Humanlike || t.Dead) why = "RZ_InvalidTarget".Translate();
            else if (t.health.hediffSet.HasHediff(RZ_PrideDefOf.RZ_RingCurse)) why = "RZ_AlreadyRinged".Translate();
            else if (WitchFactorUtility.FactorsOf(t).Any()) why = "RZ_RingRejectsFactor".Translate();
            if (why != null)
            {
                if (throwMessages) Messages.Message(why, t, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn, b = parent.pawn;
            Ability ability = parent;
            bool chosen = false;
            var opts = new List<FloatMenuOption>();
            var picks = new List<System.Action>();
            foreach (Ring r in System.Enum.GetValues(typeof(Ring)))
            {
                int free = Rings.Free(b, r);
                string label = ("RZ_Ring_" + r).Translate() + $" ({free}/{Rings.CopiesPerRing})";
                System.Action pick = () =>
                {
                    if (chosen || t.Dead) return;
                    chosen = true;
                    bool helpless = t.Downed || t.IsPrisonerOfColony || t.IsSlaveOfColony || t.Faction == b.Faction;
                    WitchFactorUtility.AddStrain(b, Props.strain, GreedUtility.FactorGene(b, "RZ_Pride"));
                    if (!helpless && Rand.Chance(Props.resistChance))
                    {
                        if (t.Spawned) MoteMaker.ThrowText(t.DrawPos, t.Map, "RZ_RingResisted".Translate(), Color.gray, 2f);
                        return;
                    }
                    var h = (Hediff_RingCurse)HediffMaker.MakeHediff(RZ_PrideDefOf.RZ_RingCurse, t);
                    h.ring = r;
                    h.bearer = b;
                    t.health.AddHediff(h);
                };
                if (free > 0) picks.Add(pick);
                opts.Add(new FloatMenuOption(label, free <= 0 ? null : pick));
            }
            // Someone the player doesn't control picks for themselves.
            if (!b.IsColonistPlayerControlled)
            {
                picks.RandomElementWithFallback()?.Invoke();
                return;
            }
            var menu = new FloatMenu(opts, "RZ_ChooseRing".Translate(t.LabelShort));
            menu.onCloseCallback = () => { if (!chosen) ability.ResetCooldown(); };
            Find.WindowStack.Add(menu);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
        {
            Pawn t = target.Pawn;
            if (t == null) return null;
            bool helpless = t.Downed || t.IsPrisonerOfColony || t.IsSlaveOfColony || t.Faction == parent.pawn.Faction;
            return "RZ_RingChance".Translate((helpless ? 1f : 1f - Props.resistChance).ToStringPercent());
        }

        public override string ExtraTooltipPart() =>
            "RZ_RingsFree".Translate(string.Join(", ", System.Enum.GetValues(typeof(Ring)).Cast<Ring>()
                .Select(r => $"{("RZ_Ring_" + r).Translate()} {Rings.Free(parent.pawn, r)}"))) + "\n" +
            "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>
    /// A ring of the Ten Commandments. The wearer becomes a puppet of the bearer (outsiders join the bearer's faction for
    /// as long as the ring is on) and can't break down. Scarlet rots the limbs; Amethyst strangles near loved ones.
    /// The ring comes off when released, when the bearer dies, or when the wearer dies.
    /// </summary>
    public class Hediff_RingCurse : HediffWithComps
    {
        public Ring ring;
        public Pawn bearer;
        private Faction originalFaction;
        private bool puppeted;

        public override string LabelBase => ("RZ_Ring_" + ring).Translate();
        public override Color LabelColor => Rings.ColorOf(ring);
        public override string LabelInBrackets => bearer?.LabelShort;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (bearer?.Faction != null && pawn.Faction != bearer.Faction)
            {
                originalFaction = pawn.Faction;
                puppeted = true;
                Pawn p = pawn;
                Faction to = bearer.Faction;
                WitchFactorComponent.Instance?.Defer(() =>
                {
                    if (p.Dead) return;
                    if (p.guest != null && p.IsPrisoner) p.guest.SetGuestStatus(null, GuestStatus.Guest);
                    p.SetFaction(to, bearer);
                });
            }
            if (ring == Ring.Scarlet)
            {
                Pawn p = pawn;
                WitchFactorComponent.Instance?.Defer(() => { if (!p.Dead && !p.health.hediffSet.HasHediff(RZ_PrideDefOf.RZ_LimbRot)) p.health.AddHediff(RZ_PrideDefOf.RZ_LimbRot); });
            }
            if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, LabelBase, Rings.ColorOf(ring), 3f);
        }

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            // Amethyst: touching someone you love closes the throat.
            if (ring != Ring.Amethyst || !pawn.IsHashIntervalTick(250, delta) || !pawn.Spawned || pawn.relations == null) return;
            bool nearLoved = pawn.Map.mapPawns.AllPawnsSpawned.Any(o => o != pawn && o.RaceProps.Humanlike && o.Position.AdjacentTo8WayOrInside(pawn.Position)
                && (pawn.relations.OpinionOf(o) >= 40 || pawn.relations.DirectRelations.Any(r => r.otherPawn == o)));
            Hediff s = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_PrideDefOf.RZ_Strangled);
            if (nearLoved)
            {
                if (s == null)
                {
                    Pawn p = pawn;
                    WitchFactorComponent.Instance?.Defer(() => { if (!p.Dead) p.health.AddHediff(RZ_PrideDefOf.RZ_Strangled); });
                }
                else s.Severity += 0.08f;
            }
        }

        public override bool ShouldRemove => bearer == null || bearer.Dead || bearer.Discarded;

        public override void PostRemoved()
        {
            base.PostRemoved();
            Pawn p = pawn;
            bool restore = puppeted && !p.Dead;
            Faction back = originalFaction;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                Hediff rot = p.health?.hediffSet?.GetFirstHediffOfDef(RZ_PrideDefOf.RZ_LimbRot);
                if (rot != null && ring == Ring.Scarlet) p.health.RemoveHediff(rot);
                Hediff over = p.health?.hediffSet?.GetFirstHediffOfDef(RZ_PrideDefOf.RZ_Overdrawn);
                if (over != null) p.health.RemoveHediff(over);
                if (restore && !p.Dead && p.Faction != back)
                {
                    p.SetFaction(back);
                    if (PawnUtility.ShouldSendNotificationAbout(p) || back == null || back.HostileTo(Faction.OfPlayerSilentFail))
                        Messages.Message("RZ_RingReleasedFaction".Translate(p.Named("PAWN")), p, MessageTypeDefOf.ThreatSmall);
                }
            });
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (bearer?.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_ReleaseRing".Translate(LabelBase),
                defaultDesc = "RZ_ReleaseRingDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Abilities/TenCommandments"),
                defaultIconColor = Rings.ColorOf(ring),
                action = () => { if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this); },
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ring, "ring");
            Scribe_References.Look(ref bearer, "bearer", true);
            Scribe_References.Look(ref originalFaction, "originalFaction");
            Scribe_Values.Look(ref puppeted, "puppeted");
        }
    }

    public class CompProperties_DrawOutLimit : CompProperties_AbilityEffect
    {
        public float strain = 0.15f;
        public CompProperties_DrawOutLimit() => compClass = typeof(CompAbilityEffect_DrawOutLimit);
    }

    /// <summary>The rings' last resort: wring every drop of potential out of a puppet. It tears them apart if it isn't stopped in time.</summary>
    public class CompAbilityEffect_DrawOutLimit : CompAbilityEffect
    {
        public new CompProperties_DrawOutLimit Props => (CompProperties_DrawOutLimit)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            bool ok = target.Pawn?.health?.hediffSet?.GetFirstHediff<Hediff_RingCurse>()?.bearer == parent.pawn
                      && !target.Pawn.health.hediffSet.HasHediff(RZ_PrideDefOf.RZ_Overdrawn);
            if (!ok && throwMessages) Messages.Message("RZ_NeedsYourRing".Translate(), MessageTypeDefOf.RejectInput, false);
            return ok && base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            target.Pawn.health.AddHediff(RZ_PrideDefOf.RZ_Overdrawn);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GreedUtility.FactorGene(parent.pawn, "RZ_Pride"));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>Overdrawn: superhuman for a short while, then the body gives out. Stop it in time and they're merely spent.</summary>
    public class Hediff_Overdrawn : HediffWithComps
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_StopOverdraw".Translate(),
                defaultDesc = "RZ_StopOverdrawDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Abilities/DrawOutLimit"),
                defaultIconColor = new Color(0.6f, 0.6f, 0.6f),
                action = () =>
                {
                    if (!pawn.health.hediffSet.hediffs.Contains(this)) return;
                    pawn.health.RemoveHediff(this);
                    pawn.health.AddHediff(RZ_PrideDefOf.RZ_Spent);
                },
            };
        }
    }
}
