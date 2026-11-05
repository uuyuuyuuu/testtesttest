using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Beatrice, keeper of the Forbidden Library, and the yin arts she's known for: Minya's stakes that burst into
    // shrapnel that keeps chasing, Ul Minya's binding ring and the light that falls after it, Murak to make a body light
    // or throw an enemy off balance, a barrier, healing good enough to grow back what was lost, Door Crossing and the
    // Infinite Corridor, and her two "absolute" spells: EMM (nothing outside reaches you, but you can't move) and EMT (a
    // great sphere in which nobody else's mana works). Also Echidna's replica Book of Wisdom, Puck's seed of ice
    // flowers, and El Jiwald's claw.

    [DefOf]
    public static class RZ_BeatriceDefOf
    {
        public static HediffDef RZ_OffBalance;
        public static HediffDef RZ_EMM;
        public static HediffDef RZ_IceSeed;
        public static AbilityDef RZ_PuckIceSeed;
        static RZ_BeatriceDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_BeatriceDefOf));
    }

    public static class BeatriceArts
    {
        public static readonly Color Violet = new Color(0.7f, 0.55f, 1f);

        /// <summary>The closest ally standing right beside the caster: the one an EMM or EMT holds along with them.</summary>
        public static Pawn Beside(Pawn c, float range = 2.9f)
        {
            if (!c.Spawned) return null;
            return GenRadial.RadialDistinctThingsAround(c.Position, c.Map, range, true).OfType<Pawn>()
                .Where(p => p != c && !p.Dead && p.Faction == c.Faction && p.RaceProps.Humanlike)
                .OrderBy(p => p.Position.DistanceToSquared(c.Position)).FirstOrDefault();
        }

        /// <summary>
        /// A master of healing magic (3000 practice, a gifted Gate) grows back what was lost: one missing part a cast.
        /// Not what a surgeon took out on purpose.
        /// </summary>
        public static void Regenerate(Pawn healer, Pawn p, ManaElement e)
        {
            Hediff_Gate g = ManaUtility.GateOf(healer);
            if (g == null || g.aptitude < 3 || g.Practice(e) < 3000f) return;
            Hediff_MissingPart lost = p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                .Where(m => m.lastInjury != HediffDefOf.SurgicalCut && (m.Part.parent == null || !p.health.hediffSet.PartIsMissing(m.Part.parent)))
                .OrderByDescending(m => m.Part.def.tags.Any(t => t.vital) ? 1 : 0).FirstOrDefault();
            if (lost == null) return;
            p.health.RestorePart(lost.Part);
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_Regrown".Translate(lost.Part.Label), new Color(0.7f, 0.95f, 1f), 2.5f);
        }
    }

    // ───────────────────────── Minya ─────────────────────────

    /// <summary>On a stake of Minya: how many smaller stakes it bursts into, and what they are.</summary>
    public class MinyaShards : DefModExtension
    {
        public int count = 4;
        public ThingDef shard;
        public float radius = 5.9f;
    }

    /// <summary>
    /// A stake of crystallised mana. Where it strikes it bursts into smaller stakes that fly out after anyone else
    /// nearby, and they lose none of their bite.
    /// </summary>
    public class Projectile_Minya : Projectile_Spell
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 at = Position;
            Vector3 from = ExactPosition;
            Thing by = launcher;
            base.Impact(hitThing, blockedByShield);
            MinyaShards ext = def.GetModExtension<MinyaShards>();
            if (map == null || ext?.shard == null || ext.count <= 0) return;
            List<Pawn> foes = GenRadial.RadialDistinctThingsAround(at, map, ext.radius, true).OfType<Pawn>()
                .Where(p => !p.Dead && p != hitThing && (by is Pawn bp ? p.HostileTo(bp) : p.HostileTo(Faction.OfPlayerSilentFail))).ToList();
            for (int i = 0; i < ext.count; i++)
            {
                LocalTargetInfo t = foes.Count > 0 ? (LocalTargetInfo)foes[i % foes.Count] : (LocalTargetInfo)(at + GenRadial.RadialPattern[Rand.Range(9, 37)]);
                if (!t.Cell.InBounds(map)) continue;
                var s = (Projectile)GenSpawn.Spawn(ext.shard, at, map);
                s.Launch(by, from, t, t, ProjectileHitFlags.IntendedTarget, false, null, null);
            }
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = from, col = BeatriceArts.Violet, radius = 0.6f, sparks = 10 });
        }
    }

    public class CompProperties_UlMinya : CompProperties_AbilityEffect
    {
        public float damage = 45f;
        public int bindTicks = 150;
        public CompProperties_UlMinya() => compClass = typeof(CompAbilityEffect_UlMinya);
    }

    /// <summary>Ul Minya: a ring of violet light closes on the target and binds them, spreading over the body; then a huge light falls.</summary>
    public class CompAbilityEffect_UlMinya : CompAbilityEffect
    {
        public new CompProperties_UlMinya Props => (CompProperties_UlMinya)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            Map map = c.Map;
            if (t == null || map == null) return;
            float amp = SpellAmp.For(c);
            t.stances?.stunner?.StunFor(Props.bindTicks + 60, c, true, true, false);
            if (FxManager.On) FxManager.Add(map, new FxUlMinya { pawn = t, life = Props.bindTicks / 60f + 0.8f });
            WitchFactorComponent.Instance?.After(Props.bindTicks, () =>
            {
                if (t.Dead || !t.Spawned || t.Map != map) return;
                t.TakeDamage(new DamageInfo(DamageDefOf.Crush, Props.damage * amp, 0.8f, -1f, c));
                if (!t.Dead) t.TakeDamage(new DamageInfo(RZ_MagicDefOf.RZ_MagicLight, Props.damage * 0.4f * amp, 0.8f, -1f, c));
                FxManager.Shake(1.5f);
            });
        }
    }

    // ───────────────────────── Murak ─────────────────────────

    public class CompProperties_Murak : CompProperties_AbilityEffect
    {
        public HediffDef light;
        public CompProperties_Murak() => compClass = typeof(CompAbilityEffect_Murak);
    }

    /// <summary>Murak: an ally's weight falls away; an enemy's footing goes, and with it their guard.</summary>
    public class CompAbilityEffect_Murak : CompAbilityEffect
    {
        public new CompProperties_Murak Props => (CompProperties_Murak)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            if (t == null) return;
            if (t.HostileTo(c))
            {
                Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_BeatriceDefOf.RZ_OffBalance) ?? t.health.AddHediff(RZ_BeatriceDefOf.RZ_OffBalance);
                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                t.stances?.stunner?.StunFor(45, c, true, true, false);
            }
            else if (Props.light != null)
            {
                Hediff h = t.health.hediffSet.GetFirstHediffOfDef(Props.light) ?? t.health.AddHediff(Props.light);
                h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
            }
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxWaves { at = t.DrawPos, col = BeatriceArts.Violet, radius = 1.2f, count = 2 });
        }
    }

    // ───────────────────────── Door Crossing and the Infinite Corridor ─────────────────────────

    public class CompProperties_DoorArt : CompProperties_AbilityEffect
    {
        public bool corridor;
        public int durationTicks = 60000;
        public CompProperties_DoorArt() => compClass = typeof(CompAbilityEffect_DoorArt);
    }

    public class CompAbilityEffect_DoorArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_DoorArt Props => (CompProperties_DoorArt)props;
        public bool AISkip => true;

        private Building_Door DoorBeside(Pawn c) =>
            GenRadial.RadialDistinctThingsAround(c.Position, c.Map, 1.9f, true).OfType<Building_Door>().FirstOrDefault();

        public override bool GizmoDisabled(out string reason)
        {
            if (!Props.corridor && parent.pawn.Spawned && DoorBeside(parent.pawn) == null) { reason = "RZ_DoorCrossingNeedsDoor".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!(target.Thing is Building_Door door) || (!Props.corridor && door == DoorBeside(parent.pawn)))
            {
                if (throwMessages) Messages.Message("RZ_NeedsADoor".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (!(target.Thing is Building_Door door) || map == null) return;
            if (Props.corridor)
            {
                InfiniteCorridors.Of(map)?.Loop(c, door, Props.durationTicks);
                if (FxManager.On) FxManager.Add(map, new FxSigil { at = door.DrawPos, col = BeatriceArts.Violet, radius = 0.9f, life = 1.5f });
                return;
            }
            // Through one door and out of another: the caster, and whoever is right beside them.
            var going = new List<Pawn> { c };
            going.AddRange(GenRadial.RadialDistinctThingsAround(c.Position, map, 1.9f, true).OfType<Pawn>()
                .Where(p => p != c && !p.Dead && !p.Downed && p.Faction == c.Faction).Take(3));
            foreach (Pawn p in going)
            {
                IntVec3 to = CellFinder.StandableCellNear(door.Position, map, 2.9f, x => x.GetFirstPawn(map) == null);
                if (!to.IsValid) continue;
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = p.DrawPos, col = BeatriceArts.Violet, radius = 0.6f, sparks = 6 });
                p.Position = to;
                p.Notify_Teleported(true, false);
                if (FxManager.On) FxManager.Add(map, new FxBurst { at = to.ToVector3Shifted(), col = BeatriceArts.Violet, radius = 0.6f, sparks = 6 });
            }
        }
    }

    /// <summary>
    /// Doors looped by the Infinite Corridor: an enemy who walks through comes out where they went in, again and
    /// again, until they happen on the right way (about one try in four).
    /// </summary>
    public class InfiniteCorridors : MapComponent
    {
        private class Looped { public Building_Door door; public int until; public Faction faction; public HashSet<int> through = new HashSet<int>(); }
        private readonly List<Looped> loops = new List<Looped>();
        private readonly Dictionary<int, IntVec3> lastSide = new Dictionary<int, IntVec3>();

        public InfiniteCorridors(Map map) : base(map) { }
        public static InfiniteCorridors Of(Map map) => map?.GetComponent<InfiniteCorridors>();

        public void Loop(Pawn c, Building_Door door, int ticks)
        {
            loops.RemoveAll(l => l.door == door);
            loops.Add(new Looped { door = door, until = Find.TickManager.TicksGame + ticks, faction = c.Faction });
        }

        public override void MapComponentTick()
        {
            if (loops.Count == 0 || Find.TickManager.TicksGame % 10 != 0) return;
            loops.RemoveAll(l => l.door == null || l.door.Destroyed || !l.door.Spawned || Find.TickManager.TicksGame > l.until);
            foreach (Looped l in loops)
            {
                IntVec3 d = l.door.Position;
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(d, map, 2.9f, true).OfType<Pawn>())
                {
                    if (p.Dead || p.Faction == null || l.faction == null || !p.Faction.HostileTo(l.faction) || l.through.Contains(p.thingIDNumber)) continue;
                    if (p.Position != d) { lastSide[p.thingIDNumber] = p.Position; continue; }
                    if (Rand.Chance(0.25f)) { l.through.Add(p.thingIDNumber); continue; }
                    if (!lastSide.TryGetValue(p.thingIDNumber, out IntVec3 back) || !back.Standable(map)) continue;
                    p.Position = back;
                    p.Notify_Teleported(true, false);
                    MoteMaker.ThrowText(p.DrawPos, map, "RZ_CorridorLoops".Translate(), BeatriceArts.Violet, 1.8f);
                }
            }
        }
    }

    // ───────────────────────── EMM and EMT ─────────────────────────

    public class CompProperties_Absolute : CompProperties_AbilityEffect
    {
        public bool negation;          // EMT: the field that negates mana; otherwise EMM
        public float radius = 14.9f;
        public float drainPerSecond = 0.03f;
        public CompProperties_Absolute() => compClass = typeof(CompAbilityEffect_Absolute);
    }

    public class CompAbilityEffect_Absolute : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_Absolute Props => (CompProperties_Absolute)props;
        public bool AISkip => true;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.negation) GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            if (c.Map == null) return;
            Pawn partner = BeatriceArts.Beside(c);
            if (Props.negation)
            {
                NegationFields f = NegationFields.Of(c.Map);
                if (f == null) return;
                if (f.Holds(c)) { f.End(c); return; }   // cast again to let it go
                f.Open(c, partner, Props.radius, Props.drainPerSecond);
                return;
            }
            foreach (Pawn p in new[] { c, partner })
            {
                if (p == null || p.health.hediffSet.HasHediff(RZ_BeatriceDefOf.RZ_EMM)) continue;
                var h = (Hediff_EMM)HediffMaker.MakeHediff(RZ_BeatriceDefOf.RZ_EMM, p);
                h.caster = c;
                h.drain = Props.drainPerSecond;
                p.health.AddHediff(h);
            }
        }
    }

    /// <summary>
    /// EMM: time and space folded around the caster (and whoever is beside them). Nothing from outside reaches them,
    /// not even an Authority; but neither of them can move until it's let go, or the caster's mana runs out.
    /// </summary>
    public class Hediff_EMM : HediffWithComps
    {
        public Pawn caster;
        public float drain = 0.03f;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(20, delta)) return;
            pawn.stances?.stunner?.StunFor(40, null, false, false, false);
            if (pawn != caster)
            {
                if (caster == null || caster.Dead || !caster.health.hediffSet.HasHediff(RZ_BeatriceDefOf.RZ_EMM)) pawn.health.RemoveHediff(this);
                return;
            }
            Hediff_Gate g = ManaUtility.GateOf(pawn);
            if (g?.Need == null || g.Need.CurLevel <= 0.005f) { pawn.health.RemoveHediff(this); return; }
            g.Need.CurLevel = Mathf.Max(0f, g.Need.CurLevel - drain / 3f);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (pawn != caster || pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_EMMRelease".Translate(),
                defaultDesc = "RZ_EMMReleaseDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/Spells/EMM"),
                action = () => pawn.health.RemoveHediff(this),
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref drain, "drain", 0.03f);
        }
    }

    /// <summary>
    /// EMT: a great sphere around the caster in which mana stops working for everyone but the caster and the one
    /// beside them: spells can't be cast, magic that comes in comes to nothing, magic holding people up falls away.
    /// It does nothing to anyone who fights without mana, or to an Authority.
    /// </summary>
    public class NegationFields : MapComponent
    {
        private class Field { public Pawn caster, partner; public float radius, drain; }
        private readonly List<Field> fields = new List<Field>();

        public NegationFields(Map map) : base(map) { }
        public static NegationFields Of(Map map) => map?.GetComponent<NegationFields>();

        public bool Holds(Pawn c) => fields.Any(f => f.caster == c);
        public void End(Pawn c) => fields.RemoveAll(f => f.caster == c);

        public void Open(Pawn c, Pawn partner, float radius, float drain)
        {
            fields.Add(new Field { caster = c, partner = partner, radius = radius, drain = drain });
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = c.DrawPos, col = new Color(0.85f, 0.85f, 0.95f), radius = radius, count = 2 });
        }

        public override void MapComponentTick()
        {
            if (fields.Count == 0 || Find.TickManager.TicksGame % 30 != 0) return;
            fields.RemoveAll(f =>
            {
                Hediff_Gate g = ManaUtility.GateOf(f.caster);
                if (f.caster == null || f.caster.Dead || f.caster.Downed || f.caster.Map != map || g?.Need == null || g.Need.CurLevel <= 0.005f) return true;
                g.Need.CurLevel = Mathf.Max(0f, g.Need.CurLevel - f.drain / 2f);
                return false;
            });
            foreach (Field f in fields)
                foreach (Pawn p in GenRadial.RadialDistinctThingsAround(f.caster.Position, map, f.radius, true).OfType<Pawn>())
                {
                    if (p == f.caster || p == f.partner || p.Dead) continue;
                    foreach (HediffDef d in new[] { RZ_IceDefOf.RZ_HumaVeil, RZ_MagicDefOf.RZ_Camouflage, RZ_JuliusDefOf.RZ_SpiritStrength, RZ_JuliusDefOf.RZ_ClaristaEdge, RZ_IceDefOf.RZ_RecognitionObstructed })
                    {
                        Hediff h = d != null ? p.health.hediffSet.GetFirstHediffOfDef(d) : null;
                        if (h != null) p.health.RemoveHediff(h);
                    }
                }
        }

        /// <summary>Is this pawn's mana negated here (inside someone else's field)?</summary>
        public static bool Negated(Pawn p)
        {
            if (p?.Map == null) return false;
            NegationFields m = Of(p.Map);
            if (m == null || m.fields.Count == 0) return false;
            foreach (Field f in m.fields)
                if (p != f.caster && p != f.partner && f.caster.Spawned && p.Position.InHorDistOf(f.caster.Position, f.radius)) return true;
            return false;
        }

        /// <summary>Magic that comes to nothing: cast by someone negated, or landing on someone inside a field it wasn't cast from.</summary>
        public static bool Negates(Pawn victim, DamageInfo dinfo)
        {
            if (dinfo.Def == null || !dinfo.Def.HasModExtension<MagicDamage>() || victim.Map == null) return false;
            NegationFields m = Of(victim.Map);
            if (m == null || m.fields.Count == 0) return false;
            Pawn by = dinfo.Instigator as Pawn;
            foreach (Field f in m.fields)
            {
                if (by == f.caster || by == f.partner) continue;
                bool inside = victim.Position.InHorDistOf(f.caster.Position, f.radius) || (by != null && by.Spawned && by.Map == victim.Map && by.Position.InHorDistOf(f.caster.Position, f.radius));
                if (inside) return true;
            }
            return false;
        }

        public void DrawFor(FxDraw d, float clock)
        {
            foreach (Field f in fields)
            {
                if (f.caster == null || !f.caster.Spawned) continue;
                Vector3 c = f.caster.DrawPos;
                d.Band(FxMats.GlowStrip, new Color(0.9f, 0.9f, 1f, 0.25f), c, f.radius, 0.12f, clock * 3f, 96, 1f, 0.0035f);
                d.Sprite(FxMats.Glow, new Color(0.85f, 0.85f, 0.95f, 0.06f), c, f.radius * 2.1f, 0f, d.Ground + 0.0008f);
            }
        }
    }

    // ───────────────────────── The Book of Wisdom ─────────────────────────

    public class CompProperties_BookOfWisdom : CompProperties_UseEffect
    {
        public float research = 2000f;
        public int pages = 5;
        public float blankChance = 0.2f;
        public CompProperties_BookOfWisdom() => compClass = typeof(CompUseEffect_BookOfWisdom);
    }

    /// <summary>
    /// An imperfect replica of Echidna's Book of Wisdom. Asked, it shows the way to what its owner wants to know: a
    /// great deal of progress on the current research. It can stop showing anything, suddenly and for good, as
    /// Beatrice's did. And it burns.
    /// </summary>
    public class CompUseEffect_BookOfWisdom : CompUseEffect
    {
        public int used;
        public bool blank;
        public CompProperties_BookOfWisdom Props => (CompProperties_BookOfWisdom)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (blank || used >= Props.pages) return "RZ_BookBlank".Translate();
            if (Find.ResearchManager.GetProject(null) == null) return "RZ_BookNoQuestion".Translate();
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            ResearchProjectDef proj = Find.ResearchManager.GetProject(null);
            if (proj == null) return;
            Find.ResearchManager.ResearchPerformed(Props.research, usedBy);
            used++;
            if (Rand.Chance(Props.blankChance)) blank = true;
            Find.LetterStack.ReceiveLetter("RZ_BookLabel".Translate(), (blank ? "RZ_BookWentBlank" : "RZ_BookAnswered").Translate(usedBy.Named("PAWN"), proj.LabelCap), blank ? LetterDefOf.NeutralEvent : LetterDefOf.PositiveEvent, usedBy);
        }

        public override string CompInspectStringExtra() => blank || used >= Props.pages ? "RZ_BookBlank".Translate() : "RZ_BookPages".Translate(Props.pages - used);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref used, "used");
            Scribe_Values.Look(ref blank, "blank");
        }
    }

    // ───────────────────────── Puck's seed of ice flowers ─────────────────────────

    public class CompProperties_IceSeed : CompProperties_AbilityEffect
    {
        public CompProperties_IceSeed() => compClass = typeof(CompAbilityEffect_IceSeed);
    }

    public class CompAbilityEffect_IceSeed : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            if (!Puck.Awake(parent.pawn)) { reason = "RZ_PuckAsleep".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            if (t == null || t == parent.pawn || !t.RaceProps.IsFlesh || t.health.hediffSet.HasHediff(RZ_BeatriceDefOf.RZ_IceSeed)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn t = target.Pawn;
            var h = (Hediff_IceSeed)HediffMaker.MakeHediff(RZ_BeatriceDefOf.RZ_IceSeed, t);
            h.caster = parent.pawn;
            h.Severity = 0.05f;
            t.health.AddHediff(h);
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxBurst { at = t.DrawPos, col = IceMagic.Ice, radius = 0.4f, sparks = 6 });
        }
    }

    /// <summary>A seed of ice planted by Puck. It feeds on unhappiness; when it has had enough, ice flowers bloom across the body.</summary>
    public class Hediff_IceSeed : HediffWithComps
    {
        public Pawn caster;

        public override bool Visible => Severity > 0.5f || (pawn.Faction != null && pawn.Faction == Faction.OfPlayerSilentFail && caster?.Faction == Faction.OfPlayerSilentFail);

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.Dead) return;
            float mood = pawn.needs?.mood?.CurLevel ?? 0.3f;
            Severity += pawn.InMentalState ? 0.3f : mood < 0.35f ? 0.15f : mood < 0.5f ? 0.05f : 0.01f;
            if (Severity < 1f) return;
            BodyPartRecord[] parts = pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside).InRandomOrder().Take(3).ToArray();
            foreach (BodyPartRecord part in parts)
            {
                var f = (Hediff_IceFlower)HediffMaker.MakeHediff(RZ_IceDefOf.RZ_IceFlower, pawn, part);
                f.caster = caster;
                f.Severity = 0.2f;
                pawn.health.AddHediff(f);
            }
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_IceSeedBloomed".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent, false);
            pawn.health.RemoveHediff(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
        }
    }

    // ───────────────────────── Effects ─────────────────────────

    /// <summary>Ul Minya: the ring closes and binds, the lattice spreads over the body, and a column of light comes down.</summary>
    public class FxUlMinya : FxEffect
    {
        public Pawn pawn;

        public override void Draw(FxDraw d, float age)
        {
            if (pawn == null || !pawn.Spawned) return;
            Vector3 c = pawn.DrawPos;
            float fall = life - 0.8f;
            float close = FxMath.OutCubic(Mathf.Clamp01(age / 0.6f));
            Color v = BeatriceArts.Violet;
            d.Sprite(FxMats.Ring, FxMath.A(v, 0.95f), c, Mathf.Lerp(3.2f, 1f, close), age * 40f, 0.003f);
            if (age > 0.5f) d.Band(FxMats.Runes, FxMath.A(v, 0.8f * Mathf.Clamp01((age - 0.5f) * 2f)), c, 0.5f, 0.35f, age * 60f, 32, 2f, 0.0031f);
            float t = Mathf.Clamp01((age - (fall - 0.6f)) / 0.6f);
            if (t > 0f)
            {
                d.Quad(FxMats.GlowStrip, FxMath.A(new Color(0.65f, 0.75f, 1f), t), c + Vector3.forward * (4f * (1f - t) + 1.5f), 1.4f * t, 3f, 0f, 0.0035f);
                d.Sprite(FxMats.Glow, FxMath.A(new Color(0.7f, 0.8f, 1f), t), c, 2.5f * t, 0f, 0.0034f);
            }
            if (age > fall) d.Sprite(FxMats.Glow, FxMath.A(Color.white, 1f - (age - fall) / 0.8f), c, 3.5f, 0f, 0.0036f);
        }
    }

    public static class BeatriceFx
    {
        /// <summary>EMM: a still, faintly violet shell around each one held in it.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_BeatriceDefOf.RZ_EMM == null || !p.health.hediffSet.HasHediff(RZ_BeatriceDefOf.RZ_EMM)) return;
            Vector3 c = p.DrawPos;
            d.Sprite(FxMats.Glow, new Color(0.75f, 0.65f, 1f, 0.25f), c, 2f, 0f, 0.003f);
            d.Sprite(FxMats.Ring, new Color(0.85f, 0.8f, 1f, 0.8f), c, 1.7f, 0f, 0.0031f);
            d.Band(FxMats.Runes, new Color(0.75f, 0.6f, 1f, 0.5f), c, 0.85f, 0.12f, clock * 8f, 40, 2f, 0.0031f);
        }
    }
}
