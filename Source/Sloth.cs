using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_SlothDefOf
    {
        public static DamageDef RZ_UnseenHand;
        public static HediffDef RZ_SlothFinger;
        public static HediffDef RZ_PressedFlat;
        public static FleckDef RZ_UnseenHandFleck;
        public static FleckDef RZ_UnseenCrushFleck;
        static RZ_SlothDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SlothDefOf));
    }

    public static class SlothUtility
    {
        private static readonly Color HandColor = new Color(0.45f, 0.52f, 0.22f, 0.8f);

        /// <summary>Psychically sharp pawns can see the hands coming. Deaf pawns never can.</summary>
        public static float DodgeChance(Pawn p)
        {
            if (p == null || p.Downed || !p.Awake()) return 0f;
            float sens = p.GetStatValue(StatDefOf.PsychicSensitivity);
            return Mathf.Clamp((sens - 1f) * 0.5f, 0f, 0.75f);
        }

        public static bool TryDodge(Pawn victim, float factor = 1f)
        {
            if (!Rand.Chance(DodgeChance(victim) * factor)) return false;
            if (victim.Spawned) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_SawTheHand".Translate(), new Color(0.7f, 0.8f, 0.4f), 2.5f);
            return true;
        }

        public static void HandFleck(Pawn victim)
        {
            if (victim.Spawned) FleckMaker.ThrowDustPuffThick(victim.DrawPos, victim.Map, 1.4f, HandColor);
        }

        /// <summary>
        /// Can the player see the hands on this map? Canon: only those touched by a Witch Factor or with keen
        /// psychic senses can. The setting picks between always, that canon rule, and never.
        /// </summary>
        public static bool HandsVisible(Map map)
        {
            switch (RZMod.Settings.handVisibility)
            {
                case HandVisibility.Always: return true;
                case HandVisibility.Never: return false;
                default:
                    return map != null && map.mapPawns.FreeColonistsSpawned.Any(c =>
                        WitchFactorUtility.FactorsOf(c).Any() || c.GetStatValue(StatDefOf.PsychicSensitivity) >= 1.4f);
            }
        }

        /// <summary>How long a hand takes to reach something this far away (seconds of game time). The blow lands then.</summary>
        public static float ReachTime(Pawn caster, Vector3 at, int index = 0) =>
            0.16f + Mathf.Min(0.36f, FxMath.Flat(at - caster.DrawPos).magnitude * 0.022f) + index * 0.07f;

        public static int Ticks(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * 60f));

        /// <summary>
        /// An arm grows out of the caster's back and reaches the target: through anything in between. Returns the
        /// seconds until it arrives, whether or not anyone can see it (the hands are just as fast unseen).
        /// </summary>
        public static float ShowHand(Pawn caster, Thing target, Vector3 at, int index = 0, int count = 1, float size = 1.2f,
            float hold = 0f, bool gentle = false, HandStyle? style = null)
        {
            float reach = ReachTime(caster, at, index);
            Map map = caster?.Map;
            if (map == null || !HandsVisible(map)) return reach;
            if (!FxManager.On)
            {
                OldHandFleck(caster, at, index, count, size * 1.3f);
                return reach;
            }
            HandStyle st = style ?? (gentle ? HandStyle.Gentle : HandStyle.For(caster));
            FxManager.Add(map, new FxArm
            {
                caster = caster, target = target, point = at, index = index, count = count, size = size, style = st,
                reach = reach - index * 0.07f, delay = index * 0.07f, grip = gentle ? 0.5f : 0.22f, hold = hold, retract = 0.38f, gentle = gentle,
            }.Ready());
            if (!gentle)
                FxManager.Add(map, new FxInkBurst { at = target is Pawn tp && tp.Spawned ? tp.DrawPos : at, size = 0.9f * size, style = st, delay = reach });
            return reach;
        }

        public static float ShowHand(Pawn caster, Vector3 at, int index = 0, int count = 1, float scale = 1.3f) =>
            ShowHand(caster, null, at, index, count, scale / 1.3f);

        private static void OldHandFleck(Pawn caster, Vector3 targetPos, int index, int count, float scale)
        {
            Map map = caster.Map;
            Vector3 dir = targetPos - caster.DrawPos;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.1f) return;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x).normalized;
            float spread = count > 1 ? (index - (count - 1) / 2f) * 0.55f : 0f;
            Vector3 start = caster.DrawPos + side * spread + dir.normalized * 0.4f;
            Vector3 travel = targetPos - start;
            travel.y = 0f;
            float angle = travel.AngleFlat();
            FleckCreationData data = FleckMaker.GetDataStatic(start, map, RZ_SlothDefOf.RZ_UnseenHandFleck, scale);
            data.rotation = angle;
            data.velocityAngle = angle;
            data.velocitySpeed = travel.magnitude / 0.3f;
            data.solidTimeOverride = 0.22f;
            map.flecks.CreateFleck(data);
        }

        /// <summary>
        /// An enormous palm, on an arm from the caster if there is one, comes down on an area. Returns the seconds
        /// until it hits the ground.
        /// </summary>
        public static float ShowCrush(Map map, IntVec3 center, float radius, Pawn caster = null)
        {
            const float fall = 0.42f;
            if (map == null) return fall;
            bool see = HandsVisible(map);
            if (FxManager.On)
            {
                Vector3 at = center.ToVector3Shifted();
                HandStyle st = caster != null ? HandStyle.For(caster) : HandStyle.Witch;
                if (see && caster != null && caster.Spawned && caster.Map == map)
                    FxManager.Add(map, new FxArm
                    {
                        caster = caster, point = at, size = 1.25f + radius * 0.12f, handScale = Mathf.Max(1.2f, radius * 1.25f), style = st,
                        reach = fall, grip = 0.15f, hold = 0.55f, retract = 0.45f, palmDown = true,
                    }.Ready());
                // Even unseen, the ground still breaks. Without a caster (compression, a squeezed heart) it's a press, not a slam.
                if (caster != null) FxManager.Add(map, new FxSlam { at = at, radius = Mathf.Max(1.2f, radius), style = st, delay = fall });
                else FxManager.Add(map, new FxPress { at = at, radius = Mathf.Max(0.8f, radius) });
            }
            else if (see)
            {
                FleckCreationData data = FleckMaker.GetDataStatic(center.ToVector3Shifted(), map, RZ_SlothDefOf.RZ_UnseenCrushFleck, radius * 2.4f);
                data.rotation = Rand.Range(-15f, 15f);
                map.flecks.CreateFleck(data);
            }
            return fall;
        }

        public static void DrainRest(Pawn p, float amount)
        {
            if (amount > 0f && p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Max(0f, p.needs.rest.CurLevel - amount);
        }

        /// <summary>
        /// Passive: the bearer's hands snatch bullets out of the air and catch blades. Chance and strain come from
        /// the variant's WitchFactorExtension. Explosions, fire and the like are too big to catch.
        /// </summary>
        public static bool TryCatch(Pawn p, DamageInfo dinfo)
        {
            if (p.Downed || !p.Spawned || !p.Awake() || dinfo.Def.isExplosive || !dinfo.Def.ExternalViolenceFor(p)) return false;
            WitchFactorExtension ext = null;
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p))
                if (f.Ext != null && (f.Ext.catchRangedChance > 0f || f.Ext.parryMeleeChance > 0f)) { ext = f.Ext; break; }
            if (ext == null) return false;

            bool ranged = dinfo.Def.isRanged;
            Thing instigator = dinfo.Instigator;
            bool melee = !ranged && instigator != null && instigator.Spawned && instigator.Map == p.Map
                         && instigator.Position.AdjacentTo8WayOrInside(p.Position);
            float chance = ranged ? ext.catchRangedChance : melee ? ext.parryMeleeChance : 0f;
            if (chance > 0f && SlothArts.Manifest(p) != null) chance += SlothArts.ManifestCatch;
            if (!Rand.Chance(chance)) return false;

            if (instigator != null && instigator.Spawned && instigator.Map == p.Map)
            {
                Vector3 toward = p.DrawPos + (instigator.DrawPos - p.DrawPos).normalized * Mathf.Min(2.5f, (instigator.DrawPos - p.DrawPos).magnitude);
                ShowHand(p, toward, 0, 1, 1f);
            }
            MoteMaker.ThrowText(p.DrawPos, p.Map, (ranged ? "RZ_Caught" : "RZ_Parried").Translate(), new Color(0.7f, 0.8f, 0.4f), 1.8f);
            WitchFactorUtility.AddStrain(p, ext.catchStrain, SlothGene(p));
            return true;
        }

        public static GeneDef SlothGene(Pawn p) => GreedUtility.FactorGene(p, "RZ_Sloth");

        public static string CostText(float strain, float rest)
        {
            string s = "RZ_AbilityStrainCost".Translate(strain.ToStringPercent());
            if (rest > 0f) s += "\n" + "RZ_RestCost".Translate(rest.ToStringPercent());
            return s;
        }

        public static IEnumerable<Pawn> FingersOf(Pawn holder)
        {
            if (holder == null) yield break;
            foreach (Pawn p in PawnCache.WorldAlive)
            {
                var f = p.health?.hediffSet?.GetFirstHediff<Hediff_SlothFinger>();
                if (f != null && f.holder == holder) yield return p;
            }
        }

        /// <summary>
        /// The holder died: the Witch Factor moves into one finger, carrying traits, skills and passions with it
        /// (and the name, by default). Remaining fingers now answer to the new body. Each finger works once.
        /// </summary>
        public static void TransferToHeir(Pawn dead, Gene_WitchFactor gene)
        {
            Pawn heir = FingersOf(dead)
                .OrderByDescending(p => p.Faction == dead.Faction)
                .ThenByDescending(p => p.MapHeld == dead.MapHeld)
                .ThenByDescending(p => p.IsColonist)
                .FirstOrDefault();
            if (heir == null || dead.genes == null) return;
            if (EnchantedSwords.SoulCut(dead)) return;   // the Life Sword killed the soul itself: there's nothing left to move

            heir.health.RemoveHediff(heir.health.hediffSet.GetFirstHediff<Hediff_SlothFinger>());
            string heirOldName = heir.LabelShort;

            // Traits (keep anything a gene forces on the heir).
            if (heir.story?.traits != null && dead.story?.traits != null)
            {
                foreach (Trait t in heir.story.traits.allTraits.Where(t => t.sourceGene == null).ToList())
                    heir.story.traits.RemoveTrait(t, true);
                foreach (Trait t in dead.story.traits.allTraits.Where(t => t.sourceGene == null))
                    if (!heir.story.traits.HasTrait(t.def))
                        heir.story.traits.GainTrait(new Trait(t.def, t.Degree), true);
            }
            CopySkills(dead, heir);
            if (RZMod.Settings.heirTakesName && dead.Name != null) heir.Name = CopyName(dead.Name);

            dead.genes.RemoveGene(gene);
            Compatibility.arrivingChosen = true;   // a finger is chosen and prepared for it
            try { heir.genes.AddGene(gene.def, false); }
            finally { Compatibility.arrivingChosen = null; }

            foreach (Pawn other in FingersOf(dead).ToList())
                other.health.hediffSet.GetFirstHediff<Hediff_SlothFinger>().holder = heir;

            Find.LetterStack.ReceiveLetter("RZ_HeirLabel".Translate(),
                "RZ_HeirText".Translate(dead.Named("DEAD"), heirOldName.Named("HEIROLD"), heir.Named("HEIR")),
                LetterDefOf.ThreatSmall, heir);
        }

        public static void CopySkills(Pawn from, Pawn to)
        {
            if (from.skills == null || to.skills == null) return;
            foreach (SkillRecord s in from.skills.skills)
            {
                SkillRecord t = to.skills.GetSkill(s.def);
                if (t == null) continue;
                t.levelInt = s.levelInt;
                t.passion = s.passion;
                t.xpSinceLastLevel = s.xpSinceLastLevel;
            }
        }

        public static Name CopyName(Name n) => n is NameTriple t ? new NameTriple(t.First, t.Nick, t.Last) : (Name)new NameSingle(n.ToStringShort);
    }

    // ───────────────────────── Unseen Hands / Invisible Providence ─────────────────────────

    public class CompProperties_UnseenHands : CompProperties_AbilityEffect
    {
        public int hands = 3;
        public FloatRange damagePerHand = new FloatRange(6f, 9f);
        public float armorPenetration = 1f;
        public float strain = 0.1f;
        public float dodgeFactor = 1f;   // < 1: harder to see coming
        public float restCost;           // lethargic variants pay in exhaustion too
        public CompProperties_UnseenHands() => compClass = typeof(CompAbilityEffect_UnseenHands);
    }

    /// <summary>Crushing hands that pass through walls, armor and shields. Each hand can be dodged by the psychically sharp.</summary>
    public class CompAbilityEffect_UnseenHands : CompAbilityEffect
    {
        public new CompProperties_UnseenHands Props => (CompProperties_UnseenHands)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn victim = target.Pawn, caster = parent.pawn;
            for (int i = 0; i < Props.hands; i++)
            {
                float t = SlothUtility.ShowHand(caster, victim, victim.DrawPos, i, Props.hands);
                WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () =>
                {
                    if (victim.Dead || !victim.Spawned) return;
                    if (SlothUtility.TryDodge(victim, Props.dodgeFactor)) return;
                    victim.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damagePerHand.RandomInRange, Props.armorPenetration, -1f, caster));
                    if (!FxManager.On) SlothUtility.HandFleck(victim);
                });
            }
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, SlothUtility.SlothGene(parent.pawn));
            SlothUtility.DrainRest(parent.pawn, Props.restCost);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null ? "RZ_DodgeChance".Translate((SlothUtility.DodgeChance(target.Pawn) * Props.dodgeFactor).ToStringPercent()) : null;

        public override string ExtraTooltipPart() => SlothUtility.CostText(Props.strain, Props.restCost);
    }

    public class CompProperties_UnseenSeize : CompProperties_AbilityEffect
    {
        public IntRange stunTicks = new IntRange(180, 300);
        public float strain = 0.06f;
        public CompProperties_UnseenSeize() => compClass = typeof(CompAbilityEffect_UnseenSeize);
    }

    public class CompAbilityEffect_UnseenSeize : CompAbilityEffect
    {
        public new CompProperties_UnseenSeize Props => (CompProperties_UnseenSeize)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn victim = target.Pawn, caster = parent.pawn;
            int stun = Props.stunTicks.RandomInRange;
            bool dodged = SlothUtility.TryDodge(victim);
            float t = SlothUtility.ShowHand(caster, victim, victim.DrawPos, 0, 1, 1.1f, dodged ? 0f : Mathf.Min(4.5f, stun / 60f));
            if (!dodged)
                WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () =>
                {
                    if (victim.Dead || !victim.Spawned) return;
                    victim.stances?.stunner?.StunFor(stun, caster, true, true, false);
                    if (!FxManager.On) SlothUtility.HandFleck(victim);
                });
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, SlothUtility.SlothGene(parent.pawn));
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null ? "RZ_DodgeChance".Translate(SlothUtility.DodgeChance(target.Pawn).ToStringPercent()) : null;

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_PressWound : CompProperties_AbilityEffect
    {
        public int maxTends = 2;
        public FloatRange quality = new FloatRange(0.25f, 0.4f);
        public float strain = 0.05f;
        public CompProperties_PressWound() => compClass = typeof(CompAbilityEffect_PressWound);
    }

    /// <summary>The gentle use of the hands: press the worst bleeding wounds closed, from a distance, through walls.</summary>
    public class CompAbilityEffect_PressWound : CompAbilityEffect
    {
        public new CompProperties_PressWound Props => (CompProperties_PressWound)props;

        private static IEnumerable<Hediff_Injury> Bleeders(Pawn p) =>
            p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => h.Bleeding && h.TendableNow()).OrderByDescending(h => h.BleedRate);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (target.Pawn == null || !Bleeders(target.Pawn).Any())
            {
                if (throwMessages) Messages.Message("RZ_NoBleeding".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = target.Pawn;
            float t = SlothUtility.ShowHand(parent.pawn, p, p.DrawPos, 0, 1, 0.9f, 0.6f, gentle: true);
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(t), () =>
            {
                if (p.Dead) return;
                int i = 0;
                foreach (Hediff_Injury h in Bleeders(p).Take(Props.maxTends).ToList())
                    h.Tended(Props.quality.RandomInRange, 1f, i++);
                if (!FxManager.On) SlothUtility.HandFleck(p);
            });
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, SlothUtility.SlothGene(parent.pawn));
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Unseen Leap ─────────────────────────

    public class CompProperties_UnseenLeap : CompProperties_AbilityEffect
    {
        public float strain = 0.06f;
        public CompProperties_UnseenLeap() => compClass = typeof(CompAbilityEffect_UnseenLeap);
    }

    /// <summary>The hands throw their own bearer across the field: it looks like flight, but it's a game of catch.</summary>
    public class CompAbilityEffect_UnseenLeap : CompAbilityEffect
    {
        public new CompProperties_UnseenLeap Props => (CompProperties_UnseenLeap)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent.pawn;
            if (p.Map == null || !target.Cell.IsValid || !JumpUtility.ValidJumpTarget(p, p.Map, target.Cell))
            {
                if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Vector3 from = p.DrawPos;
            if (!FxManager.On)
            {
                SlothUtility.ShowHand(p, p.DrawPos + (target.CenterVector3 - p.DrawPos).normalized * 1.5f, 0, 2, 1.1f);
                SlothUtility.ShowHand(p, p.DrawPos + (target.CenterVector3 - p.DrawPos).normalized * 1.5f, 1, 2, 1.1f);
            }
            WitchFactorUtility.AddStrain(p, Props.strain, SlothUtility.SlothGene(p));
            if (JumpUtility.DoJump(p, target, null, parent.verb.verbProps, parent, target, null)) SlothArtsFx.Leap(p, from);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Crushing Weight ─────────────────────────

    public class CompProperties_CrushingWeight : CompProperties_AbilityEffect
    {
        public float radius = 3.9f;
        public FloatRange damage = new FloatRange(20f, 28f);
        public IntRange stunTicks = new IntRange(120, 240);
        public float buildingDamage = 40f;
        public float dodgeFactor = 0.5f;
        public float strain = 0.18f;
        public float restCost = 0.08f;
        public CompProperties_CrushingWeight() => compClass = typeof(CompAbilityEffect_CrushingWeight);
    }

    /// <summary>An unseen palm the size of a house comes down on everyone hostile in the area.</summary>
    public class CompAbilityEffect_CrushingWeight : CompAbilityEffect
    {
        public new CompProperties_CrushingWeight Props => (CompProperties_CrushingWeight)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null) return;
            float fall = SlothUtility.ShowCrush(map, target.Cell, Props.radius, caster);
            IntVec3 cell = target.Cell;
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(fall), () => Crush(caster, map, cell));
            WitchFactorUtility.AddStrain(caster, Props.strain, SlothUtility.SlothGene(caster));
            SlothUtility.DrainRest(caster, Props.restCost);
        }

        private void Crush(Pawn caster, Map map, IntVec3 cell)
        {
            if (map == null || !Find.Maps.Contains(map)) return;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(cell, Props.radius, true))
                if (c.InBounds(map) && Rand.Chance(0.25f) && !FxManager.On) FleckMaker.ThrowDustPuffThick(c.ToVector3Shifted(), map, Rand.Range(1.2f, 2f), new Color(0.35f, 0.33f, 0.28f));
            var things = GenRadial.RadialDistinctThingsAround(cell, map, Props.radius, true).ToList();
            foreach (Thing t in things)
            {
                if (t == caster || t.Destroyed) continue;
                if (t is Pawn victim)
                {
                    // Friends and bystanders are spared: the weight only falls where the bearer can be bothered to aim it.
                    if (victim.Dead || !victim.HostileTo(caster)) continue;
                    if (SlothUtility.TryDodge(victim, Props.dodgeFactor)) continue;
                    victim.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, 1f, -1f, caster));
                    if (!victim.Dead) victim.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, caster, true, true, false);
                }
                else if (t is Building b && b.Faction != null && b.Faction.HostileTo(caster.Faction) && b.def.useHitPoints)
                    b.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.buildingDamage, 1f, -1f, caster));
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, Props.radius);

        public override string ExtraTooltipPart() => SlothUtility.CostText(Props.strain, Props.restCost);
    }

    public class CompProperties_PressDown : CompProperties_AbilityEffect
    {
        public IntRange stunTicks = new IntRange(360, 480);
        public FloatRange damage = new FloatRange(8f, 12f);
        public float dodgeFactor = 0.5f;
        public float strain = 0.08f;
        public float restCost = 0.05f;
        public CompProperties_PressDown() => compClass = typeof(CompAbilityEffect_PressDown);
    }

    /// <summary>Pins one target flat to the ground: a long stun, some crushing, and they move like they're under water for a while.</summary>
    public class CompAbilityEffect_PressDown : CompAbilityEffect
    {
        public new CompProperties_PressDown Props => (CompProperties_PressDown)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, caster = parent.pawn;
            float fall = SlothUtility.ShowCrush(v.Map, v.Position, 0.9f, caster);
            bool dodged = SlothUtility.TryDodge(v, Props.dodgeFactor);
            if (!dodged) WitchFactorComponent.Instance?.After(SlothUtility.Ticks(fall), () => Pin(v, caster));
            WitchFactorUtility.AddStrain(caster, Props.strain, SlothUtility.SlothGene(caster));
            SlothUtility.DrainRest(caster, Props.restCost);
        }

        private void Pin(Pawn v, Pawn caster)
        {
            if (v.Dead || !v.Spawned) return;
            {
                v.TakeDamage(new DamageInfo(RZ_SlothDefOf.RZ_UnseenHand, Props.damage.RandomInRange, 1f, -1f, caster));
                if (!v.Dead)
                {
                    v.stances?.stunner?.StunFor(Props.stunTicks.RandomInRange, caster, true, true, false);
                    Hediff old = v.health.hediffSet.GetFirstHediffOfDef(RZ_SlothDefOf.RZ_PressedFlat);
                    if (old != null) v.health.RemoveHediff(old);
                    v.health.AddHediff(RZ_SlothDefOf.RZ_PressedFlat);
                }
            }
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            target.Pawn != null ? "RZ_DodgeChance".Translate((SlothUtility.DodgeChance(target.Pawn) * Props.dodgeFactor).ToStringPercent()) : null;

        public override string ExtraTooltipPart() => SlothUtility.CostText(Props.strain, Props.restCost);
    }

    // ───────────────────────── Fingers ─────────────────────────

    public class CompProperties_ChooseFinger : CompProperties_AbilityEffect
    {
        public int maxFingers = 3;
        public int minOpinion = 10;
        public float strain = 0.2f;
        public CompProperties_ChooseFinger() => compClass = typeof(CompAbilityEffect_ChooseFinger);
    }

    public class CompAbilityEffect_ChooseFinger : CompAbilityEffect
    {
        public new CompProperties_ChooseFinger Props => (CompProperties_ChooseFinger)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn, p = parent.pawn;
            string why = null;
            if (t == null || t == p || !t.RaceProps.Humanlike || t.genes == null) why = "RZ_InvalidTarget".Translate();
            else if (t.health.hediffSet.HasHediff(RZ_SlothDefOf.RZ_SlothFinger)) why = "RZ_AlreadyFinger".Translate();
            else if (SlothUtility.FingersOf(p).Count() >= Props.maxFingers) why = "RZ_TooManyFingers".Translate(Props.maxFingers);
            else if (!(t.IsPrisonerOfColony || t.IsSlaveOfColony || (t.IsColonist && t.relations.OpinionOf(p) >= Props.minOpinion)))
                why = "RZ_FingerUnwilling".Translate(Props.minOpinion);
            if (why != null)
            {
                if (throwMessages) Messages.Message(why, t, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            var h = (Hediff_SlothFinger)HediffMaker.MakeHediff(RZ_SlothDefOf.RZ_SlothFinger, target.Pawn);
            h.holder = parent.pawn;
            target.Pawn.health.AddHediff(h);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, SlothUtility.SlothGene(parent.pawn));
            Messages.Message("RZ_FingerChosen".Translate(parent.pawn.Named("PAWN"), target.Pawn.Named("FINGER"),
                SlothUtility.FingersOf(parent.pawn).Count(), Props.maxFingers), target.Pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        public override string ExtraTooltipPart() =>
            "RZ_FingersNow".Translate(SlothUtility.FingersOf(parent.pawn).Count(), Props.maxFingers) + "\n" +
            "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class Hediff_SlothFinger : HediffWithComps
    {
        public Pawn holder;

        public override bool ShouldRemove => holder == null || holder.Discarded;
        public override string LabelInBrackets => holder?.LabelShort;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref holder, "holder", true);
        }
    }
}
