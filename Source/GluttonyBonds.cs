using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // What Gluttony does to the people around its meals, not just the meal.
    //
    //  - Memories carry feelings. Whoever eats someone's memories (and the siblings, who share the same library) takes
    //    on what that person felt: Rui, through Rem's memories, fell for Subaru herself.
    //  - Memories discarded don't always just vanish. Someone the eaten person loved may see them, once: Rem in the
    //    Corridor of Memories, telling Subaru to stand up. Nobody else sees a thing.
    //  - A Name eaten leaves a hole in everyone who was close to them, as deep as they were close. The mind keeps
    //    reaching for someone who isn't there (Ram, on her knees with a headache, trying to remember the silver-haired
    //    girl), worst near the forgotten person, and it fills the gap with whoever's left: half of Ram's world was Rem,
    //    and once Rem was gone, all of it was Roswaal.
    //  - When the Name comes back, so does everything, and with it the shame of having lived on without them
    //    ("how heartless was Ram, as your Nee-sama").
    //  - Subaru (and Al, from another world too) is strange to Gluttony. His Name won't come loose at all; his
    //    memories can be taken, but he stays oddly calm about it, and they come back, as if from a copy. And he goes
    //    on remembering the people others have forgotten.

    [DefOf]
    public static class RZ_BondsDefOf
    {
        public static HediffDef RZ_NameVoid, RZ_VoidHeadache, RZ_StandUp;
        public static ThoughtDef RZ_FilledTheGap, RZ_ForgotThem, RZ_BorrowedFeelings, RZ_StandUpThought, RZ_ToldAbout;
        static RZ_BondsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_BondsDefOf));
    }

    public static class GluttonyBonds
    {
        /// <summary>From another world (Subaru, Al): Gluttony's hold on names doesn't take with them.</summary>
        public static bool Otherworlder(Pawn p) =>
            p != null && (RBDComponent.IsHolder(p) || RZ_ArsenalDefOf.RZ_Domain != null && p.story?.traits?.HasTrait(RZ_ArsenalDefOf.RZ_Domain) == true);

        /// <summary>The people this person loved most: everyone they know, by opinion, the strongest three.</summary>
        public static void CaptureLoved(Pawn victim, StoredMemory m)
        {
            m.loved.Clear(); m.lovedOpinion.Clear();
            if (victim.relations == null) return;
            foreach (var (o, op) in Known(victim).Select(o => (o, victim.relations.OpinionOf(o))).Where(x => x.Item2 >= 25).OrderByDescending(x => x.Item2).Take(3))
            {
                m.loved.Add(o); m.lovedOpinion.Add(op);
            }
        }

        private static IEnumerable<Pawn> Known(Pawn p)
        {
            var seen = new HashSet<Pawn>();
            foreach (Pawn o in p.relations.RelatedPawns) if (o != p && !o.Dead && seen.Add(o)) yield return o;
            if (p.MapHeld != null)
                foreach (Pawn o in p.MapHeld.mapPawns.AllPawnsSpawned)
                    if (o != p && o.RaceProps.Humanlike && seen.Add(o)) yield return o;
        }

        // ───── borrowed feelings ─────

        private static readonly Dictionary<Pawn, (int at, Dictionary<Pawn, int> map)> borrowed = new Dictionary<Pawn, (int, Dictionary<Pawn, int>)>();

        /// <summary>What a Gluttony bearer feels toward people, borrowed from the memories in the library (shared by all the siblings).</summary>
        public static Dictionary<Pawn, int> Borrowed(Pawn bearer)
        {
            int now = Find.TickManager.TicksGame;
            if (borrowed.TryGetValue(bearer, out var c) && now - c.at < 2500 && now >= c.at) return c.map;
            var map = new Dictionary<Pawn, int>();
            var comp = GluttonyComponent.Instance;
            if (comp != null && GluttonyUtility.GluttonyGene(bearer) != null)
                foreach (StoredMemory m in comp.library)
                {
                    if (!m.hasMemories) continue;
                    for (int i = 0; i < m.loved.Count && i < m.lovedOpinion.Count; i++)
                    {
                        Pawn o = m.loved[i];
                        if (o == null || o == bearer || o.Dead) continue;
                        int v = Mathf.RoundToInt(m.lovedOpinion[i] * 0.5f);
                        if (!map.TryGetValue(o, out int had) || v > had) map[o] = v;
                    }
                }
            borrowed[bearer] = (now, map);
            return map;
        }

        // ───── discarded memories ─────

        /// <summary>Thrown-away memories that loved someone show themselves to that person, once.</summary>
        public static void Manifest(StoredMemory m)
        {
            if (RZ_BondsDefOf.RZ_StandUp == null) return;
            for (int i = 0; i < m.loved.Count; i++)
            {
                Pawn o = m.loved[i];
                if (o == null || o.Dead || !o.Spawned || !o.RaceProps.Humanlike) continue;
                Hediff old = o.health.hediffSet.GetFirstHediffOfDef(RZ_BondsDefOf.RZ_StandUp);
                if (old != null) o.health.RemoveHediff(old);
                o.health.AddHediff(RZ_BondsDefOf.RZ_StandUp);
                if (RZ_BondsDefOf.RZ_StandUpThought != null) o.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_BondsDefOf.RZ_StandUpThought);
                // On the ground? Not for long.
                if (o.Downed) o.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).OrderByDescending(h => h.Severity).Take(3).ToList().ForEach(h => h.Heal(h.Severity * 0.5f));
                if (FxManager.On) FxManager.Add(o.Map, new FxMist { at = o.DrawPos + new Vector3(0.8f, 0f, 0.4f), radius = 0.9f, col = new Color(0.6f, 0.75f, 1f, 0.45f), puffs = 6, life = 3f, silent = true });
                MoteMaker.ThrowText(o.DrawPos + new Vector3(0f, 0f, 0.9f), o.Map, "RZ_StandUpLine".Translate(o.Named("PAWN")), new Color(0.65f, 0.8f, 1f), 6f);
                RZSfx.Play("Spirit", o.Map, o.DrawPos, 0f, 0.7f);
                if (PawnUtility.ShouldSendNotificationAbout(o))
                    Find.LetterStack.ReceiveLetter("RZ_StandUpLabel".Translate(), "RZ_StandUp".Translate(o.Named("PAWN"), m.name), LetterDefOf.PositiveEvent, o);
                return;   // the strongest love only
            }
        }

        // ───── a Name eaten ─────

        /// <summary>Everyone close to them gets a hole the shape of them, and fills it with whoever is left.</summary>
        public static void OnNameEaten(Pawn victim)
        {
            ForgottenWorld.Forget(victim);
            var w = BondsWorld.I;
            if (w == null || RZ_BondsDefOf.RZ_NameVoid == null) return;
            foreach (Pawn other in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                if (other == victim || !other.RaceProps.Humanlike || other.relations == null || Otherworlder(other)) continue;
                float c = Closeness(other, victim);
                if (c < 0.2f) continue;
                var h = (Hediff_NameVoid)HediffMaker.MakeHediff(RZ_BondsDefOf.RZ_NameVoid, other);
                h.forgotten = victim;
                h.closeness = c;
                h.Severity = c;
                other.health.AddHediff(h);
                w.Record(other, victim, c);
                // Half of their world was this person. The other half becomes all of it.
                Pawn rest = Known(other).Where(o => o != victim && !o.Dead).Select(o => (o, other.relations.OpinionOf(o))).Where(x => x.Item2 >= 10)
                    .OrderByDescending(x => x.Item2).Select(x => x.o).FirstOrDefault();
                if (rest != null && RZ_BondsDefOf.RZ_FilledTheGap != null && other.needs?.mood?.thoughts?.memories != null)
                {
                    var t = (Thought_MemorySocial)ThoughtMaker.MakeThought(RZ_BondsDefOf.RZ_FilledTheGap);
                    t.opinionOffset = Mathf.Round(c * 45f);
                    other.needs.mood.thoughts.memories.TryGainMemory(t, rest);
                    w.RecordGap(other, rest, victim);
                }
            }
        }

        /// <summary>How much of someone's world this person was: their regard, and any bond of family or love.</summary>
        public static float Closeness(Pawn other, Pawn victim)
        {
            float op = other.relations.OpinionOf(victim);
            bool bond = other.relations.DirectRelations.Any(r => r.otherPawn == victim);
            return Mathf.Clamp01(op / 100f + (bond ? 0.35f : 0f));
        }

        /// <summary>The Name returns: the hole closes, and in its place, shame at having lived on without them.</summary>
        public static void OnNameReturned(Pawn victim)
        {
            var w = BondsWorld.I;
            if (w == null) return;
            foreach (var (holder, c) in w.Forgetters(victim))
            {
                if (holder == null || holder.Dead) continue;
                Hediff v = holder.health.hediffSet.hediffs.OfType<Hediff_NameVoid>().FirstOrDefault(x => x.forgotten == victim);
                if (v != null) holder.health.RemoveHediff(v);
                if (RZ_BondsDefOf.RZ_ForgotThem != null && holder.needs?.mood?.thoughts?.memories != null)
                {
                    int stage = c >= 0.8f ? 2 : c >= 0.5f ? 1 : 0;
                    holder.needs.mood.thoughts.memories.TryGainMemory(ThoughtMaker.MakeThought(RZ_BondsDefOf.RZ_ForgotThem, stage), victim);
                }
            }
            foreach (var (holder, filler) in w.Gaps(victim))
                holder?.needs?.mood?.thoughts?.memories?.RemoveMemoriesOfDefWhereOtherPawnIs(RZ_BondsDefOf.RZ_FilledTheGap, filler);
            w.Clear(victim);
        }

        // ───── Subaru ─────

        public static void Bewildered(Pawn eater, Pawn v)
        {
            Messages.Message("RZ_RuiBewildered".Translate(eater.Named("EATER"), v.Named("VICTIM")), v, MessageTypeDefOf.NeutralEvent, false);
            BondsWorld.I?.Backup(v, Find.TickManager.TicksGame + GenDate.TicksPerDay * 5);
        }
    }

    /// <summary>The hole someone's Name left in this person.</summary>
    public class Hediff_NameVoid : HediffWithComps
    {
        public Pawn forgotten;
        public float closeness;
        public bool explained;   // someone who still remembers told them who it was
        private int lastFlare = -99999;

        public override string LabelInBrackets => null;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            // The mind rewires itself, slowly (faster, once someone has told them who it was).
            Severity = Mathf.Max(0.01f, Severity - (explained ? 0.002f : 0.0004f));
            if (explained || forgotten == null || forgotten.Dead || !pawn.Spawned || forgotten.MapHeld != pawn.Map || !forgotten.Spawned) return;
            if (!forgotten.Position.InHorDistOf(pawn.Position, 10f) || !GenSight.LineOfSight(pawn.Position, forgotten.Position, pawn.Map)) return;
            int now = Find.TickManager.TicksGame;
            if (now - lastFlare < GenDate.TicksPerHour * 6 && now >= lastFlare) return;
            lastFlare = now;
            // Looking at a stranger the mind keeps insisting it knows: a splitting headache, and for those who were
            // closest, down on their knees.
            if (RZ_BondsDefOf.RZ_VoidHeadache != null)
            {
                Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_BondsDefOf.RZ_VoidHeadache) ?? pawn.health.AddHediff(RZ_BondsDefOf.RZ_VoidHeadache);
                h.Severity = Mathf.Max(h.Severity, closeness);
            }
            if (closeness >= 0.6f) pawn.stances?.stunner?.StunFor(Mathf.RoundToInt(90 * closeness), pawn, false, false);
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_VoidFlare".Translate(), new Color(0.8f, 0.75f, 0.95f), 3f);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref forgotten, "forgotten");
            Scribe_Values.Look(ref closeness, "closeness");
            Scribe_Values.Look(ref explained, "explained");
            Scribe_Values.Look(ref lastFlare, "lastFlare", -99999);
        }
    }

    /// <summary>Feelings that came with someone else's memories: a Gluttony bearer's regard for the people their meal loved.</summary>
    public class ThoughtWorker_BorrowedFeelings : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!p.RaceProps.Humanlike || GluttonyUtility.GluttonyGene(p) == null) return false;
            return GluttonyBonds.Borrowed(p).ContainsKey(other);
        }
    }

    public class Thought_BorrowedFeelings : Thought_SituationalSocial
    {
        public override float OpinionOffset() =>
            otherPawn != null && GluttonyBonds.Borrowed(pawn).TryGetValue(otherPawn, out int v) ? v : 0f;
    }

    /// <summary>Who forgot whom, how close they were, and whose regard swelled to fill the gap: kept until the Name returns.</summary>
    public class BondsWorld : GameComponent
    {
        private List<Pawn> holders = new List<Pawn>(), victims = new List<Pawn>();
        private List<float> closeness = new List<float>();
        private List<Pawn> gapHolders = new List<Pawn>(), gapFillers = new List<Pawn>(), gapVictims = new List<Pawn>();
        private List<Pawn> backups = new List<Pawn>();
        private List<int> backupAt = new List<int>();

        public BondsWorld(Game g) { }
        public static BondsWorld I => Current.Game?.GetComponent<BondsWorld>();

        public void Record(Pawn holder, Pawn victim, float c) { holders.Add(holder); victims.Add(victim); closeness.Add(c); }
        public void RecordGap(Pawn holder, Pawn filler, Pawn victim) { gapHolders.Add(holder); gapFillers.Add(filler); gapVictims.Add(victim); }
        public void Backup(Pawn p, int at) { backups.Add(p); backupAt.Add(at); }

        public IEnumerable<(Pawn, float)> Forgetters(Pawn victim)
        {
            for (int i = 0; i < victims.Count; i++) if (victims[i] == victim) yield return (holders[i], closeness[i]);
        }

        public IEnumerable<(Pawn, Pawn)> Gaps(Pawn victim)
        {
            for (int i = 0; i < gapVictims.Count; i++) if (gapVictims[i] == victim) yield return (gapHolders[i], gapFillers[i]);
        }

        public void Clear(Pawn victim)
        {
            for (int i = victims.Count - 1; i >= 0; i--) if (victims[i] == victim) { holders.RemoveAt(i); victims.RemoveAt(i); closeness.RemoveAt(i); }
            for (int i = gapVictims.Count - 1; i >= 0; i--) if (gapVictims[i] == victim) { gapHolders.RemoveAt(i); gapFillers.RemoveAt(i); gapVictims.RemoveAt(i); }
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 2500 != 0 || backups.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = backups.Count - 1; i >= 0; i--)
            {
                Pawn p = backups[i];
                if (p == null || p.Dead) { backups.RemoveAt(i); backupAt.RemoveAt(i); continue; }
                if (now < backupAt[i]) continue;
                backups.RemoveAt(i); backupAt.RemoveAt(i);
                // As if from a copy kept somewhere else: it all comes back.
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_MemoryEaten);
                if (h == null) continue;
                p.health.RemoveHediff(h);
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Find.LetterStack.ReceiveLetter("RZ_MemoriesBackLabel".Translate(), "RZ_MemoriesBack".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref holders, "holders", LookMode.Reference);
            Scribe_Collections.Look(ref victims, "victims", LookMode.Reference);
            Scribe_Collections.Look(ref closeness, "closeness", LookMode.Value);
            Scribe_Collections.Look(ref gapHolders, "gapHolders", LookMode.Reference);
            Scribe_Collections.Look(ref gapFillers, "gapFillers", LookMode.Reference);
            Scribe_Collections.Look(ref gapVictims, "gapVictims", LookMode.Reference);
            Scribe_Collections.Look(ref backups, "backups", LookMode.Reference);
            Scribe_Collections.Look(ref backupAt, "backupAt", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                holders ??= new List<Pawn>(); victims ??= new List<Pawn>(); closeness ??= new List<float>();
                gapHolders ??= new List<Pawn>(); gapFillers ??= new List<Pawn>(); gapVictims ??= new List<Pawn>();
                backups ??= new List<Pawn>(); backupAt ??= new List<int>();
                Trim(holders, victims, closeness);
                for (int i = gapHolders.Count - 1; i >= 0; i--)
                    if (i >= gapFillers.Count || i >= gapVictims.Count || gapHolders[i] == null || gapFillers[i] == null || gapVictims[i] == null)
                    { gapHolders.RemoveAt(i); if (i < gapFillers.Count) gapFillers.RemoveAt(i); if (i < gapVictims.Count) gapVictims.RemoveAt(i); }
                for (int i = backups.Count - 1; i >= 0; i--) if (backups[i] == null || i >= backupAt.Count) { backups.RemoveAt(i); if (i < backupAt.Count) backupAt.RemoveAt(i); }
            }
        }

        private static void Trim(List<Pawn> a, List<Pawn> b, List<float> c)
        {
            int n = Mathf.Min(a.Count, Mathf.Min(b.Count, c.Count));
            while (a.Count > n) a.RemoveAt(a.Count - 1);
            while (b.Count > n) b.RemoveAt(b.Count - 1);
            while (c.Count > n) c.RemoveAt(c.Count - 1);
            for (int i = n - 1; i >= 0; i--) if (a[i] == null || b[i] == null) { a.RemoveAt(i); b.RemoveAt(i); c.RemoveAt(i); }
        }
    }
}
