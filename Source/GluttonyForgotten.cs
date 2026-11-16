using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Someone whose Name has been eaten is someone the world has forgotten, and there's no penalty for harming what
    // nobody remembers. Their faction doesn't hold it against you, nobody grieves them, and whatever their faction held
    // against you on their account goes too: kill a raider and eat their Name afterwards, and the goodwill you lost for
    // it comes back. Gluttony can eat the Name of the freshly dead for exactly that.
    //
    // And someone from another world (Subaru, Al) still remembers, and can tell the others who it was they've lost.
    // They don't get the memories back; but they know, and the hole stops tearing at them.

    public static class Forgotten
    {
        public static bool Is(Pawn p) =>
            p != null && (p.health?.hediffSet?.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten) == true || ForgottenWorld.I?.dead.Contains(p) == true);
    }

    [HarmonyPatch(typeof(Faction), nameof(Faction.Notify_MemberTookDamage))]
    public static class Patch_ForgottenDamage
    {
        public static bool Prefix(Faction __instance, Pawn member, out int __state)
        {
            __state = __instance.IsPlayer ? 0 : __instance.GoodwillWith(Faction.OfPlayer);
            return !Forgotten.Is(member);
        }
        public static void Postfix(Faction __instance, Pawn member, int __state) => ForgottenWorld.Note(__instance, member, __state);
    }

    [HarmonyPatch(typeof(Faction), nameof(Faction.Notify_MemberCaptured))]
    public static class Patch_ForgottenCaptured
    {
        public static bool Prefix(Faction __instance, Pawn member, out int __state)
        {
            __state = __instance.IsPlayer ? 0 : __instance.GoodwillWith(Faction.OfPlayer);
            return !Forgotten.Is(member);
        }
        public static void Postfix(Faction __instance, Pawn member, int __state) => ForgottenWorld.Note(__instance, member, __state);
    }

    [HarmonyPatch(typeof(Faction), nameof(Faction.Notify_MemberStripped))]
    public static class Patch_ForgottenStripped
    {
        public static bool Prefix(Faction __instance, Pawn member, out int __state)
        {
            __state = __instance.IsPlayer ? 0 : __instance.GoodwillWith(Faction.OfPlayer);
            return !Forgotten.Is(member);
        }
        public static void Postfix(Faction __instance, Pawn member, int __state) => ForgottenWorld.Note(__instance, member, __state);
    }

    [HarmonyPatch(typeof(Faction), nameof(Faction.Notify_MemberDied))]
    public static class Patch_ForgottenDied
    {
        public static bool Prefix(Faction __instance, Pawn member, out int __state)
        {
            __state = __instance.IsPlayer ? 0 : __instance.GoodwillWith(Faction.OfPlayer);
            return !Forgotten.Is(member);
        }
        public static void Postfix(Faction __instance, Pawn member, int __state) => ForgottenWorld.Note(__instance, member, __state);
    }

    /// <summary>Nobody grieves someone nobody remembers.</summary>
    [HarmonyPatch(typeof(PawnDiedOrDownedThoughtsUtility), nameof(PawnDiedOrDownedThoughtsUtility.TryGiveThoughts), new[] { typeof(Pawn), typeof(DamageInfo?), typeof(PawnDiedOrDownedThoughtsKind) })]
    public static class Patch_ForgottenThoughts
    {
        public static bool Prefix(Pawn victim) => !Forgotten.Is(victim);
    }

    /// <summary>What each faction held against the colony on account of each of its people: given back if they're forgotten.</summary>
    public class ForgottenWorld : GameComponent
    {
        public HashSet<Pawn> dead = new HashSet<Pawn>();
        private Dictionary<Pawn, int> lost = new Dictionary<Pawn, int>();
        private Dictionary<Pawn, Faction> of = new Dictionary<Pawn, Faction>();
        private List<Pawn> k1, k2; private List<int> v1; private List<Faction> v2;

        public ForgottenWorld(Game g) { }
        public static ForgottenWorld I => Current.Game?.GetComponent<ForgottenWorld>();

        public static void Note(Faction f, Pawn member, int before)
        {
            var w = I;
            if (w == null || f == null || f.IsPlayer || member == null) return;
            int after = f.GoodwillWith(Faction.OfPlayer);
            if (after >= before) return;
            w.lost.TryGetValue(member, out int had);
            w.lost[member] = had + (before - after);
            w.of[member] = f;
        }

        /// <summary>Their Name is gone: so is every grudge their people held on their account.</summary>
        public static void Forget(Pawn p)
        {
            var w = I;
            if (w == null || p == null || !w.lost.TryGetValue(p, out int amount) || amount <= 0) return;
            Faction f = w.of.TryGetValue(p, out Faction ff) ? ff : p.Faction;
            w.lost.Remove(p); w.of.Remove(p);
            if (f == null || f.IsPlayer || f.defeated) return;
            f.TryAffectGoodwillWith(Faction.OfPlayer, amount, false, false);
            Messages.Message("RZ_WorldForgot".Translate(f.Name, amount), MessageTypeDefOf.PositiveEvent, false);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref dead, "dead", LookMode.Reference);
            Scribe_Collections.Look(ref lost, "lost", LookMode.Reference, LookMode.Value, ref k1, ref v1);
            Scribe_Collections.Look(ref of, "of", LookMode.Reference, LookMode.Reference, ref k2, ref v2);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                dead ??= new HashSet<Pawn>(); lost ??= new Dictionary<Pawn, int>(); of ??= new Dictionary<Pawn, Faction>();
                dead.RemoveWhere(p => p == null);
                lost.RemoveAll(kv => kv.Key == null);
                of.RemoveAll(kv => kv.Key == null || kv.Value == null);
            }
        }
    }

    // ───── eating the Name of the dead ─────

    public class CompProperties_EatDeadName : CompProperties_AbilityEffect
    {
        public float maxDays = 2f;
        public CompProperties_EatDeadName() => compClass = typeof(CompAbilityEffect_EatDeadName);
    }

    /// <summary>A Name is still there to be eaten for a little while after death. Eat it, and the dead are simply forgotten.</summary>
    public class CompAbilityEffect_EatDeadName : CompAbilityEffect
    {
        public new CompProperties_EatDeadName Props => (CompProperties_EatDeadName)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            string why = null;
            if (!(target.Thing is Corpse c) || c.InnerPawn == null || !c.InnerPawn.RaceProps.Humanlike) why = "RZ_EatDeadNotCorpse".Translate();
            else if (c.Age > Props.maxDays * GenDate.TicksPerDay) why = "RZ_EatDeadTooOld".Translate();
            else if (Forgotten.Is(c.InnerPawn)) why = "RZ_AlreadyEatenName".Translate();
            else if (RZMod.Settings.subaruExtras && GluttonyBonds.Otherworlder(c.InnerPawn)) why = "RZ_CantEatHim".Translate(parent.pawn.Named("EATER"), c.InnerPawn.Named("VICTIM"));
            if (why != null) { if (throwMessages) Messages.Message(why, MessageTypeDefOf.RejectInput, false); return false; }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (!(target.Thing is Corpse c)) return;
            Pawn v = c.InnerPawn, eater = parent.pawn;
            StoredMemory m = GluttonyUtility.Capture(v, eater, true, false, 0.6f);
            m.victim = null;   // nothing to give back to: the dead stay dead
            m.eater = eater;
            m.nameDigestion = 1f;
            ForgottenWorld.I?.dead.Add(v);
            // Nobody remembers them: no grief, no ties, and no grudge on their account.
            foreach (Pawn o in PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead)
            {
                if (o == v || o.relations == null || GluttonyBonds.Otherworlder(o)) continue;
                foreach (DirectPawnRelation r in o.relations.DirectRelations.Where(r => r.otherPawn == v).ToList()) o.relations.RemoveDirectRelation(r);
                o.needs?.mood?.thoughts?.memories?.RemoveMemoriesWhereOtherPawnIs(v);
            }
            PawnDiedOrDownedThoughtsUtility.RemoveDiedThoughts(v);
            ForgottenWorld.Forget(v);
            GluttonyUtility.Feed(eater, 0.2f);
            if (eater.Spawned) FxManager.Add(eater.Map, new FxNameLick { eater = eater, name = m.name, delay = 0.4f });
            Messages.Message("RZ_AteDeadName".Translate(eater.Named("EATER"), m.name), eater, MessageTypeDefOf.NeutralEvent, false);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    // ───── someone from another world, filling the others in ─────

    public static class TellOthers
    {
        private static int cachedAt = -9999;
        private static List<Pawn> eaten = new List<Pawn>();

        /// <summary>Everyone alive whose Name has been eaten (looked up at most every few seconds).</summary>
        public static List<Pawn> Eaten()
        {
            int now = Find.TickManager.TicksGame;
            if (now - cachedAt < 250 && now >= cachedAt) return eaten;
            cachedAt = now;
            eaten = PawnsFinder.AllMapsWorldAndTemporary_Alive.Where(p => p.health?.hediffSet?.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten) == true).ToList();
            return eaten;
        }

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!p.Spawned || p.Downed || !GluttonyBonds.Otherworlder(p) || Eaten().Count == 0) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_TellAbout".Translate(),
                defaultDesc = "RZ_TellAboutDesc".Translate(p.Named("PAWN")),
                icon = ContentFinder<Texture2D>.Get("ReZero/Spells/TellAbout", false) ?? BaseContent.BadTex,
                action = () => Find.WindowStack.Add(new FloatMenu(Eaten().Select(v => new FloatMenuOption(v.LabelShortCap, () =>
                    Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = true, canTargetBuildings = false, canTargetLocations = false, validator = t => t.Thing is Pawn tp && tp.RaceProps.Humanlike && tp != p && tp != v },
                        t => Tell(p, t.Pawn, v)))).ToList())),
            };
        }

        /// <summary>"Her name is Rem." They don't remember her; but now they know, and the hole stops tearing at them.</summary>
        public static void Tell(Pawn teller, Pawn listener, Pawn about)
        {
            if (listener == null || about == null) return;
            if (!listener.Position.InHorDistOf(teller.Position, 6f) && listener.Map == teller.Map)
            {
                Job j = JobMaker.MakeJob(JobDefOf.Goto, listener.Position);
                teller.jobs.TryTakeOrderedJob(j, JobTag.Misc);
            }
            Hediff_NameVoid v = listener.health.hediffSet.hediffs.OfType<Hediff_NameVoid>().FirstOrDefault(h => h.forgotten == about);
            if (v != null) { v.explained = true; v.Severity = Mathf.Min(v.Severity, 0.2f); }
            if (RZ_BondsDefOf.RZ_ToldAbout != null) listener.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_BondsDefOf.RZ_ToldAbout, about);
            if (teller.Spawned) MoteMaker.ThrowText(teller.DrawPos, teller.Map, "RZ_TellLine".Translate(about.LabelShort), new Color(0.85f, 0.9f, 1f), 4f);
            Messages.Message("RZ_ToldAbout".Translate(teller.Named("PAWN"), listener.Named("LISTENER"), about.LabelShort), listener, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
