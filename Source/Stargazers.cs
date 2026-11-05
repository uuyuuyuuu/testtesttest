using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Stargazers take commandments from the stars, the Observers who fix fate.
    //  - There's only ever one commandment at a time, and no new one until it's done. Several Stargazers may share it;
    //    now and then two get commandments that pull against each other (one must keep someone alive, the other
    //    must see them dead).
    //  - While a commandment stands, the Stargazer is a puppet that lives to fulfil it: steadier, colder.
    //  - Fulfilled: they're glad, sometimes the Observers grant a Divine Protection, and sometimes they drop the
    //    Stargazer altogether, their part done (as with Ubilk).
    //  - Defied or failed: the Observers don't like a gazer who strays (as Stride found). Misery, and often abandonment.
    //  - Stargazers share what they know: they pick up each other's skills.
    //  - They can't be wiped out. When one dies, the stars may pick someone else close by, and the commandment passes
    //    to them, as Mariuli's passed to Taritta.
    //  - Cecilus, though counted one, never hears them: he plays to his "audience" instead.

    [DefOf]
    public static class RZ_StarDefOf
    {
        public static HediffDef RZ_Commandment;
        public static ThoughtDef RZ_CommandmentFulfilled;
        public static ThoughtDef RZ_DefiedTheStars;
        public static ThoughtDef RZ_RelinquishedLove;
        public static ThoughtDef RZ_RelinquishedPassion;
        public static ThoughtDef RZ_AudienceCheers;
        static RZ_StarDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_StarDefOf));
    }

    public enum CommandmentKind { SlayWitchbeast, SlayFoes, Shelter, Protect, Sacrifice, Endure, HeavenlySword, Relinquish }

    public class StarWorld : WorldComponent
    {
        public int nextIssue = -1;
        public int nextGroup;

        public StarWorld(World world) : base(world) { }
        public static StarWorld Of => Find.World?.GetComponent<StarWorld>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextIssue, "nextIssue", -1);
            Scribe_Values.Look(ref nextGroup, "nextGroup");
        }
    }

    public static class Stargazers
    {
        public static readonly Color Star = new Color(0.8f, 0.85f, 1f);

        public static bool Is(Pawn p) => RZ_MiscGearDefOf.RZ_Stargazer != null && p?.story?.traits?.HasTrait(RZ_MiscGearDefOf.RZ_Stargazer) == true;
        public static bool Hears(Pawn p) => Is(p) && !Cecilus.Is(p);
        public static Hediff_Commandment CommandmentOf(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_Commandment>();

        private static IEnumerable<Pawn> Colony(Map map) => map.mapPawns.FreeColonistsSpawned.Where(Is);

        /// <summary>Called for every colonist every ten seconds; does its work for each map once.</summary>
        public static void Sync(Pawn p)
        {
            if (!Is(p) || !p.Spawned || !p.IsColonist) return;
            // Shared knowledge: whatever another Stargazer here knows well, this one picks up.
            foreach (Pawn o in Colony(p.Map))
            {
                if (o == p || p.skills == null || o.skills == null) continue;
                foreach (SkillRecord s in p.skills.skills)
                {
                    SkillRecord theirs = o.skills.GetSkill(s.def);
                    if (theirs != null && !s.TotallyDisabled && theirs.Level - s.Level >= 3) s.Learn(60f, true);
                }
            }
            if (!Hears(p) || CommandmentOf(p) != null) return;
            StarWorld w = StarWorld.Of;
            if (w == null) return;
            int now = Find.TickManager.TicksGame;
            if (w.nextIssue < 0) { w.nextIssue = now + Rand.RangeInclusive(3, 8) * GenDate.TicksPerDay; return; }
            if (now < w.nextIssue) return;
            // Only one commandment at a time, anywhere.
            if (PawnsFinder.AllMaps_FreeColonistsSpawned.Any(x => CommandmentOf(x) != null)) return;
            Issue(p.Map);
        }

        public static void Issue(Map map)
        {
            List<Pawn> gazers = Colony(map).Where(Hears).ToList();
            if (gazers.Count == 0) return;
            StarWorld w = StarWorld.Of;
            int now = Find.TickManager.TicksGame;
            List<Pawn> others = map.mapPawns.FreeColonistsSpawned.Where(x => !Is(x)).ToList();
            var options = new List<(CommandmentKind kind, float weight)>
            {
                (CommandmentKind.SlayWitchbeast, 1f), (CommandmentKind.SlayFoes, 1.5f), (CommandmentKind.Shelter, 1f), (CommandmentKind.Endure, 1f),
            };
            if (others.Count > 0) { options.Add((CommandmentKind.Protect, 1f)); options.Add((CommandmentKind.Sacrifice, 0.25f)); }
            if (!PawnsFinder.AllMaps_FreeColonists.Any(x => (x.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 18)) options.Add((CommandmentKind.HeavenlySword, 0.4f));
            // The stars bend a life to their purpose: what someone loved, or what they lived for, can be asked of them.
            if (gazers.Any(g => Relinquishable(g, out _, out _))) options.Add((CommandmentKind.Relinquish, 0.6f));
            CommandmentKind kind = options.RandomElementByWeight(o => o.weight).kind;
            if (kind == CommandmentKind.Relinquish) { IssueRelinquish(gazers.Where(g => Relinquishable(g, out _, out _)).RandomElement()); return; }
            Pawn target = (kind == CommandmentKind.Protect || kind == CommandmentKind.Sacrifice) ? others.RandomElement() : null;
            int days = kind switch
            {
                CommandmentKind.SlayWitchbeast => 15, CommandmentKind.SlayFoes => 10, CommandmentKind.Shelter => 20, CommandmentKind.Protect => 10,
                CommandmentKind.Sacrifice => 8, CommandmentKind.HeavenlySword => 60, _ => 6,
            };
            int need = kind == CommandmentKind.SlayFoes ? Rand.RangeInclusive(5, 10) : 1;
            int endureAt = -1;
            if (kind == CommandmentKind.Endure)
            {
                // The stars set the disaster in motion themselves, and the commandment is to come through it whole.
                if (!QueueDisaster(map, out endureAt)) { kind = CommandmentKind.SlayFoes; need = 6; days = 10; }
                else days = Mathf.CeilToInt((endureAt - now) / (float)GenDate.TicksPerDay) + 1;
            }
            int group = w.nextGroup++;
            // Commandments can pull against each other: with two or more Stargazers, one may be told to see dead the
            // very person another must keep alive.
            Pawn contrary = kind == CommandmentKind.Protect && gazers.Count >= 2 && Rand.Chance(0.3f) ? gazers.RandomElement() : null;
            foreach (Pawn g in gazers)
            {
                bool flip = g == contrary;
                var h = (Hediff_Commandment)HediffMaker.MakeHediff(RZ_StarDefOf.RZ_Commandment, g);
                h.kind = flip ? CommandmentKind.Sacrifice : kind;
                h.target = target;
                h.need = need;
                h.deadline = now + days * GenDate.TicksPerDay;
                h.endureAt = endureAt;
                h.baseline = map.mapPawns.FreeColonistsCount;
                h.group = flip ? w.nextGroup++ : group;
                h.ownWish = !flip && OwnWish(g, h.kind);
                g.health.AddHediff(h);
            }
            string who = string.Join(", ", gazers.Select(g => g.LabelShortCap));
            string text = "RZ_CommandmentText".Translate(who, ("RZ_Cmd_" + kind).Translate(target?.LabelShortCap ?? "", need), days);
            if (contrary != null) text += "\n\n" + "RZ_CommandmentContrary".Translate(contrary.LabelShortCap, target.LabelShortCap);
            List<Pawn> own = gazers.Where(g => CommandmentOf(g)?.ownWish == true).ToList();
            if (own.Count > 0) text += "\n\n" + "RZ_CommandmentOwnWish".Translate(string.Join(", ", own.Select(g => g.LabelShortCap)));
            Find.LetterStack.ReceiveLetter("RZ_CommandmentLabel".Translate(), text, LetterDefOf.NeutralEvent, new LookTargets(gazers));
        }

        /// <summary>
        /// Like Rowan Segmunt: the commandment happens to be what they wanted all along. Nobody around them sees their
        /// life bent out of shape, and if they fall short, the stars don't throw them away for it.
        /// </summary>
        public static bool OwnWish(Pawn g, CommandmentKind kind)
        {
            bool Burns(SkillDef s) => g.skills?.GetSkill(s)?.passion == Passion.Major;
            return kind switch
            {
                CommandmentKind.SlayFoes or CommandmentKind.SlayWitchbeast => Burns(SkillDefOf.Melee) || Burns(SkillDefOf.Shooting),
                CommandmentKind.HeavenlySword => Burns(SkillDefOf.Melee),
                CommandmentKind.Shelter => Burns(SkillDefOf.Social),
                CommandmentKind.Protect or CommandmentKind.Endure => Burns(SkillDefOf.Medicine),
                _ => false,
            };
        }

        /// <summary>What the stars could ask a Stargazer to give up: the one they love, or their burning passion.</summary>
        public static bool Relinquishable(Pawn g, out Pawn love, out SkillDef passion)
        {
            love = LoverOf(g);
            passion = g.skills?.skills.Where(s => s.passion == Passion.Major && !s.TotallyDisabled).OrderByDescending(s => s.Level).FirstOrDefault()?.def;
            return love != null || passion != null;
        }

        private static readonly PawnRelationDef[] LoveRels = { PawnRelationDefOf.Spouse, PawnRelationDefOf.Fiance, PawnRelationDefOf.Lover };

        public static Pawn LoverOf(Pawn g)
        {
            if (g.relations == null) return null;
            foreach (PawnRelationDef r in LoveRels)
            {
                Pawn o = g.relations.GetFirstDirectRelationPawn(r, x => !x.Dead);
                if (o != null) return o;
            }
            return null;
        }

        /// <summary>A commandment to give something up. The player decides whether they obey.</summary>
        public static void IssueRelinquish(Pawn g)
        {
            if (!Relinquishable(g, out Pawn love, out SkillDef passion)) return;
            StarWorld w = StarWorld.Of;
            bool takeLove = love != null && (passion == null || Rand.Bool);
            var h = (Hediff_Commandment)HediffMaker.MakeHediff(RZ_StarDefOf.RZ_Commandment, g);
            h.kind = CommandmentKind.Relinquish;
            h.target = takeLove ? love : null;
            h.skill = takeLove ? null : passion;
            h.deadline = Find.TickManager.TicksGame + 3 * GenDate.TicksPerDay;
            h.group = w.nextGroup++;
            g.health.AddHediff(h);
            string what = takeLove ? "RZ_RelinquishLove".Translate(love.Named("LOVE")).ToString() : "RZ_RelinquishPassion".Translate(passion.label).ToString();
            var node = new DiaNode("RZ_RelinquishText".Translate(g.Named("PAWN"), what));
            node.options.Add(new DiaOption("RZ_RelinquishObey".Translate(g.Named("PAWN"))) { action = () => h.Obey(), resolveTree = true });
            node.options.Add(new DiaOption("RZ_RelinquishDefy".Translate(g.Named("PAWN"))) { action = () => h.Defy(), resolveTree = true });
            node.options.Add(new DiaOption("RZ_RelinquishLater".Translate()) { resolveTree = true });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "RZ_CommandmentLabel".Translate()));
        }

        /// <summary>A Stargazer with a commandment hears the Observers now and then: voices nobody else can hear.</summary>
        public static string Voices()
        {
            var sb = new System.Text.StringBuilder();
            int n = Rand.RangeInclusive(3, 9);
            for (int i = 0; i < n; i++) sb.Append(Rand.Chance(0.6f) ? '■' : '●');
            if (Rand.Chance(0.3f)) sb.Append(Rand.Bool ? "!!" : ".");
            return sb.ToString();
        }

        private static bool QueueDisaster(Map map, out int at)
        {
            at = -1;
            foreach (string n in new[] { "RaidEnemy", "ManhunterPack" }.InRandomOrder())
            {
                IncidentDef d = DefDatabase<IncidentDef>.GetNamedSilentFail(n);
                if (d == null) continue;
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(d.category, map);
                if (!d.Worker.CanFireNow(parms)) continue;
                at = Find.TickManager.TicksGame + Rand.RangeInclusive(2, 4) * GenDate.TicksPerDay;
                Find.Storyteller.incidentQueue.Add(d, at, parms, GenDate.TicksPerDay);
                return true;
            }
            return false;
        }

        /// <summary>Kills count toward commandments; a colonist's death counts against enduring.</summary>
        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (victim == null) return;
            bool byColony = dinfo?.Instigator?.Faction == Faction.OfPlayerSilentFail;
            bool colonist = victim.Faction == Faction.OfPlayerSilentFail && victim.RaceProps.Humanlike;
            foreach (Pawn g in PawnsFinder.AllMaps_FreeColonistsSpawned.ToList())
            {
                Hediff_Commandment h = CommandmentOf(g);
                if (h == null) continue;
                if (byColony && h.kind == CommandmentKind.SlayWitchbeast && Witchbeasts.IsBeast(victim)) h.progress++;
                else if (byColony && h.kind == CommandmentKind.SlayFoes && victim.HostileTo(Faction.OfPlayer)) h.progress++;
                else if (colonist && h.kind == CommandmentKind.Endure && Find.TickManager.TicksGame >= h.endureAt - GenDate.TicksPerDay / 2) h.lost++;
            }
            // The stars don't run out of gazers: one dies, and they may pick someone close by.
            if (Is(victim) && victim.Faction == Faction.OfPlayerSilentFail && Rand.Chance(0.5f))
            {
                Pawn heir = PawnsFinder.AllMaps_FreeColonistsSpawned.Where(x => x != victim && !Is(x) && x.story?.traits != null && x.DevelopmentalStage.Adult()).RandomElementWithFallback();
                if (heir == null) return;
                heir.story.traits.GainTrait(new Trait(RZ_MiscGearDefOf.RZ_Stargazer));
                Hediff_Commandment old = CommandmentOf(victim);
                if (old != null && Hears(heir))
                {
                    var h = (Hediff_Commandment)HediffMaker.MakeHediff(RZ_StarDefOf.RZ_Commandment, heir);
                    h.CopyFrom(old);
                    heir.health.AddHediff(h);
                }
                Find.LetterStack.ReceiveLetter("RZ_StargazerHeirLabel".Translate(), "RZ_StargazerHeir".Translate(victim.Named("DEAD"), heir.Named("PAWN")), LetterDefOf.NeutralEvent, heir);
            }
        }

        /// <summary>The commandment is done or lost, for everyone who shared it.</summary>
        public static void Resolve(int group, bool fulfilled)
        {
            StarWorld w = StarWorld.Of;
            if (w != null) w.nextIssue = Find.TickManager.TicksGame + Rand.RangeInclusive(6, 12) * GenDate.TicksPerDay;
            foreach (Pawn g in PawnsFinder.AllMaps_FreeColonistsSpawned.ToList())
            {
                Hediff_Commandment h = CommandmentOf(g);
                if (h == null || h.group != group) continue;
                g.health.RemoveHediff(h);
                if (fulfilled)
                {
                    g.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_StarDefOf.RZ_CommandmentFulfilled);
                    string extra = "";
                    if (Rand.Chance(0.2f))
                    {
                        TraitDef dp = DivineProtections.Pick(g);
                        if (dp != null) { DivineProtections.Give(g, dp); extra += "\n\n" + "RZ_CommandmentGift".Translate(g.Named("PAWN"), dp.DataAtDegree(0).label); }
                    }
                    if (Rand.Chance(0.25f)) { Release(g); extra += "\n\n" + "RZ_StarsFallSilent".Translate(g.Named("PAWN")); }
                    Find.LetterStack.ReceiveLetter("RZ_CommandmentDoneLabel".Translate(), "RZ_CommandmentDone".Translate(g.Named("PAWN")) + extra, LetterDefOf.PositiveEvent, g);
                }
                else
                {
                    g.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_StarDefOf.RZ_DefiedTheStars);
                    string extra = "";
                    if (h.ownWish) extra = "\n\n" + "RZ_StarsKeepOwnWish".Translate(g.Named("PAWN"));
                    else if (Rand.Chance(0.35f)) { Release(g); extra = "\n\n" + "RZ_StarsAbandon".Translate(g.Named("PAWN")); }
                    Find.LetterStack.ReceiveLetter("RZ_CommandmentFailedLabel".Translate(), "RZ_CommandmentFailed".Translate(g.Named("PAWN")) + extra, LetterDefOf.NegativeEvent, g);
                }
            }
        }

        private static void Release(Pawn g)
        {
            Trait t = g.story?.traits?.GetTrait(RZ_MiscGearDefOf.RZ_Stargazer);
            if (t != null) g.story.traits.RemoveTrait(t);
        }
    }

    /// <summary>A commandment from the stars. Its holder is a puppet until it's done: steadier, colder.</summary>
    public class Hediff_Commandment : HediffWithComps
    {
        public CommandmentKind kind;
        public Pawn target;
        public int deadline, need = 1, progress, baseline, endureAt = -1, lost, group;
        public bool ownWish;
        public SkillDef skill;
        private bool resolved;

        /// <summary>Obeyed: the love is broken off, or the passion simply isn't there any more.</summary>
        public void Obey()
        {
            if (resolved || kind != CommandmentKind.Relinquish) return;
            if (target != null && !target.Dead && pawn.relations != null)
            {
                foreach (PawnRelationDef r in new[] { PawnRelationDefOf.Spouse, PawnRelationDefOf.Fiance, PawnRelationDefOf.Lover })
                    if (pawn.relations.DirectRelationExists(r, target))
                    {
                        pawn.relations.RemoveDirectRelation(r, target);
                        PawnRelationDef ex = r == PawnRelationDefOf.Spouse ? PawnRelationDefOf.ExSpouse : PawnRelationDefOf.ExLover;
                        if (!pawn.relations.DirectRelationExists(ex, target)) pawn.relations.AddDirectRelation(ex, target);
                    }
                if (RZ_StarDefOf.RZ_RelinquishedLove != null) target.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_StarDefOf.RZ_RelinquishedLove, pawn);
                if (RZ_StarDefOf.RZ_RelinquishedPassion != null) pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_StarDefOf.RZ_RelinquishedPassion);
            }
            else if (skill != null)
            {
                SkillRecord s = pawn.skills?.GetSkill(skill);
                if (s != null) s.passion = Passion.None;
                if (RZ_StarDefOf.RZ_RelinquishedPassion != null) pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_StarDefOf.RZ_RelinquishedPassion);
            }
            Done(true);
        }

        public void Defy() { if (!resolved) Done(false); }

        public void CopyFrom(Hediff_Commandment o)
        {
            kind = o.kind; target = o.target; deadline = o.deadline; need = o.need; progress = o.progress; ownWish = o.ownWish; skill = o.skill;
            baseline = o.baseline; endureAt = o.endureAt; lost = o.lost; group = o.group;
        }

        private int DaysLeft => Mathf.Max(0, Mathf.CeilToInt((deadline - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay));

        public override string LabelInBrackets
        {
            get
            {
                if (kind == CommandmentKind.Relinquish) return "RZ_CmdShort_Relinquish".Translate() + ", " + "RZ_DaysLeft".Translate(DaysLeft);
                string goal = ("RZ_CmdShort_" + kind).Translate(target?.LabelShortCap ?? "", need);
                if (kind == CommandmentKind.SlayFoes) goal += $" {progress}/{need}";
                return goal + ", " + "RZ_DaysLeft".Translate(DaysLeft);
            }
        }

        public override string Description => base.Description + "\n\n" + (kind == CommandmentKind.Relinquish
            ? "RZ_Cmd_Relinquish".Translate(target != null ? target.LabelShortCap : skill?.label ?? "").ToString()
            : ("RZ_Cmd_" + kind).Translate(target?.LabelShortCap ?? "", need).ToString())
            + (ownWish ? "\n\n" + "RZ_CmdOwnWish".Translate() : "");

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (resolved || !pawn.IsHashIntervalTick(250, delta) || pawn.Dead) return;
            int now = Find.TickManager.TicksGame;
            if (pawn.Spawned && Rand.Chance(0.06f)) MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.7f), pawn.Map, Stargazers.Voices(), Stargazers.Star, 2.2f);
            bool late = now >= deadline;
            switch (kind)
            {
                case CommandmentKind.SlayWitchbeast:
                case CommandmentKind.SlayFoes:
                    if (progress >= need) { Done(true); return; }
                    break;
                case CommandmentKind.Shelter:
                    if (pawn.Spawned && pawn.Map.mapPawns.FreeColonistsCount > baseline) { Done(true); return; }
                    break;
                case CommandmentKind.Protect:
                    if (target == null || target.Dead) { Done(false); return; }
                    if (late) { Done(true); return; }
                    break;
                case CommandmentKind.Sacrifice:
                    if (target == null || target.Dead) { Done(true); return; }
                    break;
                case CommandmentKind.Endure:
                    if (lost > 0) { Done(false); return; }
                    if (endureAt > 0 && now >= endureAt + GenDate.TicksPerDay) { Done(true); return; }
                    break;
                case CommandmentKind.Relinquish:
                    if (target != null && (target.Dead || Stargazers.LoverOf(pawn) != target)) { Done(true); return; }
                    break;
                case CommandmentKind.HeavenlySword:
                    if (PawnsFinder.AllMaps_FreeColonists.Any(x => (x.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0) >= 18 || DivineProtections.HasTrait(x, RZ_DPDefOf.RZ_DP_SwordSaint))) { Done(true); return; }
                    break;
            }
            if (late) Done(false);
        }

        private void Done(bool ok)
        {
            resolved = true;   // don't resolve twice while the deferred call waits
            int g = group;
            WitchFactorComponent.Instance?.Defer(() => Stargazers.Resolve(g, ok));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref kind, "kind");
            Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref deadline, "deadline");
            Scribe_Values.Look(ref need, "need", 1);
            Scribe_Values.Look(ref progress, "progress");
            Scribe_Values.Look(ref baseline, "baseline");
            Scribe_Values.Look(ref endureAt, "endureAt", -1);
            Scribe_Values.Look(ref lost, "lost");
            Scribe_Values.Look(ref group, "group");
            Scribe_Values.Look(ref ownWish, "ownWish");
            Scribe_Defs.Look(ref skill, "skill");
        }
    }

    /// <summary>The stars pick someone new. Anyone can become a Stargazer.</summary>
    public class IncidentWorker_StarsChoose : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            RZ_MiscGearDefOf.RZ_Stargazer != null && parms.target is Map map && map.mapPawns.FreeColonistsSpawned.Any(p => !Stargazers.Is(p) && p.DevelopmentalStage.Adult());

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Pawn p = map.mapPawns.FreeColonistsSpawned.Where(x => !Stargazers.Is(x) && x.DevelopmentalStage.Adult() && x.story?.traits != null).RandomElementWithFallback();
            if (p == null) return false;
            p.story.traits.GainTrait(new Trait(RZ_MiscGearDefOf.RZ_Stargazer));
            SendStandardLetter("RZ_StarsChooseLabel".Translate(), "RZ_StarsChoose".Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, parms, p);
            return true;
        }
    }
}
