using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Re:Patching Together (Tsugihagu, the Gluttony IF). Someone whose memories were eaten goes looking for who they
    // used to be in the Books of the Dead of the people who knew them: each book is a piece, seen through someone
    // else's eyes. They ask strangers "Hey, do you know my name?", and spare the ones who say no. The ones whose books
    // they read walk beside them afterwards, chatting about lunch, until something happens and they freeze and fade.
    // Shaula goes along, and does whatever her Master says.

    [DefOf]
    public static class RZ_IFDefOf
    {
        public static HediffDef RZ_Patchwork;
        public static JobDef RZ_AskName;
        public static ThoughtDef RZ_AskedMyName;
        public static ThoughtDef RZ_TheyKnewMe;
        public static ThoughtDef RZ_NoOneKnows;
        public static ThoughtDef RZ_PhantomCompany;
        public static ThoughtDef RZ_LastToDie;
        public static HediffDef RZ_GreedContract;
        public static HediffDef RZ_EchidnaAdvice;
        public static HediffDef RZ_CounterForEverything;
        public static ThingDef RZ_PandemoniumThrone;
        public static ThoughtDef RZ_TalkingToNoOne;
        public static ThoughtDef RZ_OnlyAnswer;
        public static TraitDef RZ_MurderHabit;
        static RZ_IFDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_IFDefOf));
    }

    /// <summary>One of the dead, read: a piece of the reader, and someone they talk to now (who isn't there).</summary>
    public class PhantomEntry : IExposable
    {
        public Pawn reader, dead;
        public string who;
        public int since;
        public float weight = 1f;

        public void ExposeData()
        {
            Scribe_References.Look(ref reader, "reader");
            Scribe_References.Look(ref dead, "dead", true);
            Scribe_Values.Look(ref who, "who");
            Scribe_Values.Look(ref since, "since");
            Scribe_Values.Look(ref weight, "weight", 1f);
        }
    }

    public class PatchworkComponent : GameComponent
    {
        public List<PhantomEntry> phantoms = new List<PhantomEntry>();
        public List<string> knew = new List<string>();      // "dead:reader": noted when they died, they knew the reader
        public List<string> killed = new List<string>();    // "dead:reader": the reader (or their Shaula) killed them
        public List<string> answered = new List<string>();  // "y" or "n" + "target:asker"
        public List<Thing> pendingBooks = new List<Thing>();
        public List<Pawn> promised = new List<Pawn>();
        public int purged;
        private HashSet<string> knewSet, killedSet, answeredSet;

        public PatchworkComponent(Game game) { }

        public static PatchworkComponent I => Current.Game?.GetComponent<PatchworkComponent>();
        public HashSet<string> KnewSet => knewSet ??= new HashSet<string>(knew);
        public HashSet<string> KilledSet => killedSet ??= new HashSet<string>(killed);
        public HashSet<string> AnsweredSet => answeredSet ??= new HashSet<string>(answered);

        public void Note(List<string> list, ref HashSet<string> set, string key)
        {
            set ??= new HashSet<string>(list);
            if (set.Add(key)) list.Add(key);
        }

        public void NoteKnew(string k) => Note(knew, ref knewSet, k);
        public void NoteKilled(string k) => Note(killed, ref killedSet, k);
        public void NoteAnswer(string k) => Note(answered, ref answeredSet, k);

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 300 == 77) DeadTalk.Speak(this);
            if (now % 2500 == 913 && pendingBooks.Count > 0) Patchwork.DrainPending(this);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref phantoms, "phantoms", LookMode.Deep);
            Scribe_Collections.Look(ref knew, "knew", LookMode.Value);
            Scribe_Collections.Look(ref killed, "killed", LookMode.Value);
            Scribe_Collections.Look(ref answered, "answered", LookMode.Value);
            Scribe_Collections.Look(ref pendingBooks, "pendingBooks", LookMode.Deep);
            Scribe_Collections.Look(ref promised, "promised", LookMode.Reference);
            Scribe_Values.Look(ref purged, "purged");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                phantoms ??= new List<PhantomEntry>();
                phantoms.RemoveAll(e => e == null || e.reader == null || e.dead == null);
                knew ??= new List<string>(); killed ??= new List<string>(); answered ??= new List<string>();
                pendingBooks ??= new List<Thing>(); pendingBooks.RemoveAll(t => t == null);
                promised ??= new List<Pawn>(); promised.RemoveAll(p => p == null);
                knewSet = killedSet = answeredSet = null;
            }
        }
    }

    public static class Patchwork
    {
        private static string Key(Pawn a, Pawn b) => a.thingIDNumber + ":" + b.thingIDNumber;

        /// <summary>Someone putting themselves back together: their memories eaten, or already patched.</summary>
        public static bool Patching(Pawn p)
        {
            HediffSet s = p?.health?.hediffSet;
            if (s == null) return false;
            return (RZ_GluttonyDefOf.RZ_MemoryEaten != null && s.HasHediff(RZ_GluttonyDefOf.RZ_MemoryEaten))
                || (RZ_IFDefOf.RZ_Patchwork != null && s.HasHediff(RZ_IFDefOf.RZ_Patchwork));
        }

        /// <summary>Did <paramref name="other"/> know <paramref name="me"/>? (The reverse of the library's question:
        /// not whether you remember them, but whether they remembered you.)</summary>
        public static bool KnewMe(Pawn other, Pawn me)
        {
            if (other == null || me == null || other == me || !other.RaceProps.Humanlike) return false;
            PatchworkComponent c = PatchworkComponent.I;
            if (c != null && (c.KnewSet.Contains(Key(other, me)) || c.AnsweredSet.Contains("y" + Key(other, me)))) return true;
            // Eat the name too, and the living forget you with it. Only the dead still have you written down.
            if (!other.Dead && RZ_GluttonyDefOf.RZ_NameEaten != null && me.health?.hediffSet?.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten) == true) return false;
            if (other.relations != null)
            {
                if (other.relations.DirectRelations.Any(r => r.otherPawn == me)) return true;
                if (other.relations.FamilyByBlood.Contains(me)) return true;
            }
            if (other.needs?.mood?.thoughts?.memories?.Memories?.Any(m => m.otherPawn == me) == true) return true;
            Faction player = Faction.OfPlayerSilentFail;
            return player != null && me.Faction == player && (other.Faction == player || other.HostFaction == player);
        }

        public static bool Killed(Pawn reader, Pawn dead) =>
            reader != null && dead != null && PatchworkComponent.I?.KilledSet.Contains(Key(dead, reader)) == true;

        /// <summary>A memory-eaten reader can open the book of anyone who knew them, even if they don't remember them back.</summary>
        public static bool Readable(Pawn reader, Pawn dead) => Patching(reader) && KnewMe(dead, reader);

        public static IEnumerable<string> Pieces(Pawn reader)
        {
            PatchworkComponent c = PatchworkComponent.I;
            if (c == null) yield break;
            foreach (PhantomEntry e in c.phantoms) if (e.reader == reader) yield return e.who;
        }

        public static float PieceCount(Pawn reader) => PatchworkComponent.I?.phantoms.Where(e => e.reader == reader).Sum(e => e.weight) ?? 0f;

        /// <summary>A book read: if its subject knew the reader, it is a piece of them. Someone who barely knew them
        /// ("a guy who came along with his older brother") is only half a piece. Returns the paragraph for the letter.</summary>
        public static string OnRead(Pawn r, CompBookOfDead book)
        {
            PatchworkComponent c = PatchworkComponent.I;
            if (c == null || RZ_IFDefOf.RZ_Patchwork == null || book?.dead == null || !Readable(r, book.dead)) return null;
            if (c.phantoms.Any(e => e.reader == r && e.dead == book.dead)) return null;
            bool killed = Killed(r, book.dead);
            bool close = TaygetaHall.Strong(book.dead, r);
            float weight = close || killed ? 1f : 0.5f;
            c.phantoms.Add(new PhantomEntry { reader = r, dead = book.dead, who = book.who, since = Find.TickManager.TicksGame, weight = weight });
            if (Find.WorldPawns.Contains(book.dead)) Find.WorldPawns.ForcefullyKeptPawns.Add(book.dead);

            float pieces = PieceCount(r);
            int need = Mathf.Max(1, RZMod.Settings.patchworkPieces);
            Hediff pw = r.health.hediffSet.GetFirstHediffOfDef(RZ_IFDefOf.RZ_Patchwork) ?? r.health.AddHediff(RZ_IFDefOf.RZ_Patchwork);
            pw.Severity = Mathf.Max(0.5f, pieces);
            string key = killed ? "RZ_PatchPieceKilled" : weight < 1f ? "RZ_PatchPieceThin" : "RZ_PatchPiece";
            string text = key.Translate(r.Named("PAWN"), book.who.Named("WHO"), pieces.ToString("0.#").Named("N"), need.Named("MAX"));
            // Living all the way through the end of someone they loved: the hair goes white.
            if (close && pw is Hediff_Patchwork hp && !hp.whitened && r.story != null)
            {
                hp.whitened = true;
                r.story.HairColor = new Color(0.92f, 0.92f, 0.9f);
                r.Drawer?.renderer?.SetAllGraphicsDirty();
                PortraitsCache.SetDirty(r);
                text += "\n\n" + "RZ_PatchHairWhite".Translate(r.Named("PAWN"), book.who.Named("WHO"));
            }
            // Someone else's whole life, crammed into their head: they come to beating it against the wall.
            if (pw is Hediff_Patchwork hb && (book.full || killed || Rand.Chance(0.6f)))
            {
                string bash = Bash(r, hb);
                if (!bash.NullOrEmpty()) text += "\n\n" + bash;
            }
            if (r.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_MemoryEaten) is Hediff_MemoryEaten eaten)
            {
                if (pieces >= need)
                {
                    r.health.RemoveHediff(eaten);
                    text += "\n\n" + "RZ_PatchWhole".Translate(r.Named("PAWN"));
                }
                else eaten.Restore(pieces / need);
            }
            // Three of them by their own hand (or Shaula's): it's no longer a last resort. It's the answer.
            if (killed && RZ_IFDefOf.RZ_MurderHabit != null && r.story?.traits != null && !r.story.traits.HasTrait(RZ_IFDefOf.RZ_MurderHabit)
                && c.phantoms.Count(e => e.reader == r && Killed(r, e.dead)) >= 3)
            {
                Trait kind = r.story.traits.allTraits.FirstOrDefault(t => t.def.defName == "Kind");
                if (kind != null) r.story.traits.RemoveTrait(kind);
                r.story.traits.GainTrait(new Trait(RZ_IFDefOf.RZ_MurderHabit));
                text += "\n\n" + "RZ_MurderHabitGained".Translate(r.Named("PAWN"));
            }
            DeadTalk.After(r, book.who);
            return text;
        }

        public static HediffDef CloudedEye => DefDatabase<HediffDef>.GetNamedSilentFail("RZ_CloudedEye");

        /// <summary>Head against the stone, again and again, to make it stop. After enough of it, the left eye clouds over.</summary>
        private static string Bash(Pawn r, Hediff_Patchwork hb)
        {
            if (!r.Spawned) return null;
            hb.bashes++;
            BodyPartRecord head = r.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Head);
            if (head != null) r.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 3f, 0f, -1f, null, head));
            MoteMaker.ThrowText(r.DrawPos + new Vector3(0f, 0f, 0.75f), r.Map, "RZ_PatchBashMote".Translate(), new Color(0.9f, 0.85f, 0.95f), 2.5f);
            HediffDef cloud = CloudedEye;
            if (hb.bashes < 3 || cloud == null || r.health.hediffSet.HasHediff(cloud)) return "RZ_PatchBash".Translate(r.Named("PAWN"));
            List<BodyPartRecord> eyes = r.health.hediffSet.GetNotMissingParts().Where(x => x.def == BodyPartDefOf.Eye).ToList();
            BodyPartRecord left = eyes.FirstOrDefault(x => (x.customLabel ?? x.Label).ToLowerInvariant().Contains("left")) ?? eyes.FirstOrDefault();
            if (left == null) return "RZ_PatchBash".Translate(r.Named("PAWN"));
            r.health.AddHediff(cloud, left);
            return "RZ_PatchEyeClouds".Translate(r.Named("PAWN"));
        }

        /// <summary>Arc 6, the other way it goes: a holder whose memories were eaten finds their own Books of the Dead,
        /// meets the self who lived the lost year in the Corridor of Memories, and gets all of it back at once. The
        /// pieces stop mattering, and so do the voices.</summary>
        public static void OwnBook(Pawn r)
        {
            if (!(r.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_MemoryEaten) is Hediff_MemoryEaten eaten)) return;
            r.health.RemoveHediff(eaten);
            Hediff pw = RZ_IFDefOf.RZ_Patchwork != null ? r.health.hediffSet.GetFirstHediffOfDef(RZ_IFDefOf.RZ_Patchwork) : null;
            if (pw != null) r.health.RemoveHediff(pw);
            PatchworkComponent.I?.phantoms.RemoveAll(e => e.reader == r);
            Find.LetterStack.ReceiveLetter("RZ_OwnBookLabel".Translate(), "RZ_OwnBook".Translate(r.Named("PAWN")), LetterDefOf.PositiveEvent, r);
        }

        /// <summary>When someone dies, note whether they knew anyone who is piecing themselves together; if they
        /// did, Od Lagna's library gets their book, and the reader is told.</summary>
        public static void OnDeath(Pawn dead, DamageInfo? dinfo)
        {
            PatchworkComponent c = PatchworkComponent.I;
            if (c == null || dead?.RaceProps?.Humanlike != true || RZ_IFDefOf.RZ_Patchwork == null) return;
            Pawn by = dinfo?.Instigator as Pawn;
            if (by != null)
            {
                Pawn who = by;
                if (ShaulaUtility.IsShaula(by) && by.health.hediffSet.GetFirstHediffOfDef(RZ_ShaulaDefOf.RZ_ShaulaNature) is Hediff_ShaulaNature n && n.master != null) who = n.master;
                if (Patching(who)) c.NoteKilled(Key(dead, who));
                // "Only murder becomes the answer."
                if (RZ_IFDefOf.RZ_MurderHabit != null && RZ_IFDefOf.RZ_OnlyAnswer != null && who.story?.traits?.HasTrait(RZ_IFDefOf.RZ_MurderHabit) == true)
                    who.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_IFDefOf.RZ_OnlyAnswer);
            }
            Pawn knewOne = null, saidNo = null;
            foreach (Pawn r in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                if (r == dead || !Patching(r)) continue;
                if (!KnewMe(dead, r))
                {
                    if (saidNo == null && c.AnsweredSet.Contains("n" + Key(dead, r))) saidNo = r;
                    continue;
                }
                c.NoteKnew(Key(dead, r));
                knewOne ??= r;
            }
            if (knewOne == null)
            {
                // "No, I don't." Then there was never anything of you in there.
                if (saidNo != null && PawnUtility.ShouldSendNotificationAbout(saidNo))
                    Messages.Message("RZ_PatchNoBook".Translate(dead.LabelShort.Named("WHO"), saidNo.Named("PAWN")), saidNo, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            if (dead.skills == null) return;
            if (DeadBookMemory.SoulGone(dead))
            {
                Messages.Message("RZ_PatchSoulGone".Translate(dead.LabelShort.Named("WHO"), knewOne.Named("PAWN")), knewOne, MessageTypeDefOf.NegativeEvent, false);
                return;
            }
            // Keep them: the book needs someone to have been, even after the body's long gone.
            Find.WorldPawns.ForcefullyKeptPawns.Add(dead);
            bool colonist = dead.Faction == Faction.OfPlayer || dead.HostFaction == Faction.OfPlayer;
            Thing book = TowerInterior.Book(dead.LabelShort, colonist ? DeadKind.Colonist : DeadKind.Relative, dead,
                dead.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Take(3).Select(s => (s.def, s.Level)));
            if (!Shelve(book, dead.LabelShort, knewOne))
            {
                c.pendingBooks.Add(book);
                Messages.Message("RZ_PatchBookPending".Translate(dead.LabelShort.Named("WHO"), knewOne.Named("PAWN")), knewOne, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        /// <summary>Is this dead person's book on a shelf somewhere, or still waiting to be written in?</summary>
        public static bool Shelved(Pawn dead) =>
            dead != null && RZ_TowerInDefOf.RZ_BookOfTheDead != null && Find.Maps.Any(m => m.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_BookOfTheDead).Any(b => b.TryGetComp<CompBookOfDead>()?.dead == dead));

        public static bool Pending(Pawn dead) => dead != null && PatchworkComponent.I?.pendingBooks.Any(b => b.TryGetComp<CompBookOfDead>()?.dead == dead) == true;

        private static Thing Shelf(out Map map)
        {
            map = null;
            ThingDef def = RZ_TaygetaDefOf.RZ_LibraryShelf;
            if (def == null) return null;
            foreach (Map m in Find.Maps)
            {
                List<Thing> shelves = m.listerThings.ThingsOfDef(def);
                if (shelves.Count == 0) continue;
                map = m;
                return shelves.RandomElement();
            }
            return null;
        }

        private static bool Shelve(Thing book, string who, Pawn reader)
        {
            Thing shelf = Shelf(out Map map);
            if (shelf == null) return false;
            // Od Lagna doesn't write anyone twice (the same person, that is: two people can share a name).
            Pawn dead = book.TryGetComp<CompBookOfDead>()?.dead;
            if (map.listerThings.ThingsOfDef(RZ_TowerInDefOf.RZ_BookOfTheDead).Any(b =>
                { CompBookOfDead o = b.TryGetComp<CompBookOfDead>(); return o != null && (dead != null ? o.dead == dead : o.who == who); }))
            { book.Destroy(); return true; }
            if (!Place(book, map, shelf)) return false;
            if (reader != null && PawnUtility.ShouldSendNotificationAbout(reader))
                Messages.Message("RZ_PatchBookShelved".Translate(who.Named("WHO"), reader.Named("PAWN")), book, MessageTypeDefOf.NeutralEvent);
            return true;
        }

        /// <summary>On a shelf with room; failing that, on any free spot of the library floor; failing that, anywhere near.</summary>
        private static bool Place(Thing book, Map map, Thing near)
        {
            ThingDef def = RZ_TaygetaDefOf.RZ_LibraryShelf;
            IEnumerable<Thing> all = map.listerThings.ThingsOfDef(def);
            if (RZ_FurnishDefOf.RZ_LibraryWallShelf != null) all = all.Concat(map.listerThings.ThingsOfDef(RZ_FurnishDefOf.RZ_LibraryWallShelf));
            foreach (Thing s in all.InRandomOrder())
            {
                if (s.Position.GetThingList(map).Count(t => t.def.category == ThingCategory.Item) >= 3) continue;
                if (GenPlace.TryPlaceThing(book, s.Position, map, ThingPlaceMode.Direct)) return true;
            }
            IntVec3 lib = TowerLayout.Center(TowerFloor.Taygeta);
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(lib, TowerLayout.Radius(TowerFloor.Taygeta), true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetFirstItem(map) != null) continue;
                if (GenPlace.TryPlaceThing(book, cell, map, ThingPlaceMode.Direct)) return true;
            }
            return GenPlace.TryPlaceThing(book, near.Position, map, ThingPlaceMode.Near);
        }

        public static void DrainPending(PatchworkComponent c)
        {
            if (Shelf(out _) == null) return;
            foreach (Thing b in c.pendingBooks.ToList())
            {
                c.pendingBooks.Remove(b);
                CompBookOfDead comp = b.TryGetComp<CompBookOfDead>();
                if (!Shelve(b, comp?.who, null)) { c.pendingBooks.Add(b); return; }
                if (b.Spawned) Messages.Message("RZ_PatchBookShelvedLate".Translate((comp?.who ?? "?").Named("WHO")), b, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        // ── Gizmos ──

        private static Texture2D askIcon, orderIcon, promiseIcon, registerIcon;
        private static Texture2D RegisterIcon => registerIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/NameRegister", false) ?? BaseContent.BadTex;
        private static Texture2D AskIcon => askIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/AskName", false) ?? BaseContent.BadTex;
        private static Texture2D OrderIcon => orderIcon ??= ContentFinder<Texture2D>.Get("ReZero/Spells/HeadSnipe", false) ?? BaseContent.BadTex;
        private static Texture2D PromiseIcon => promiseIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/LastToDie", false) ?? BaseContent.BadTex;

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (p == null || !p.Spawned || p.Dead || p.Downed || p.Faction != Faction.OfPlayerSilentFail) yield break;
            bool patching = Patching(p);
            if (patching && RZ_IFDefOf.RZ_AskName != null)
            {
                yield return new Command_Target
                {
                    defaultLabel = "RZ_AskName".Translate(),
                    defaultDesc = "RZ_AskNameDesc".Translate(),
                    icon = AskIcon,
                    targetingParams = new TargetingParameters { canTargetPawns = true, canTargetBuildings = false, canTargetLocations = false, validator = t => t.Thing is Pawn o && o != p && o.RaceProps.Humanlike && !o.Dead },
                    action = t =>
                    {
                        if (!(t.Thing is Pawn o)) return;
                        Job job = JobMaker.MakeJob(RZ_IFDefOf.RZ_AskName, o);
                        p.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    },
                };
            }
            if (patching || PatchworkComponent.I?.phantoms.Any(e => e.reader == p) == true)
                yield return new Command_Action
                {
                    defaultLabel = "RZ_Register".Translate(),
                    defaultDesc = "RZ_RegisterDesc".Translate(),
                    icon = RegisterIcon,
                    action = () => Find.WindowStack.Add(new Window_Register(p)),
                };
            Pawn shaula = ShaulaOf(p);
            if (shaula == null) yield break;
            yield return new Command_Target
            {
                defaultLabel = "RZ_OrderShaula".Translate(),
                defaultDesc = "RZ_OrderShaulaDesc".Translate(shaula.Named("SHAULA")),
                icon = OrderIcon,
                targetingParams = new TargetingParameters { canTargetPawns = true, canTargetBuildings = true, canTargetLocations = false, validator = t => t.Thing != null && t.Thing != shaula },
                action = t => Order(p, shaula, t),
            };
            PatchworkComponent c = PatchworkComponent.I;
            if (patching && c != null && !c.promised.Contains(shaula) && RZ_IFDefOf.RZ_LastToDie != null)
                yield return new Command_Action
                {
                    defaultLabel = "RZ_PromiseLast".Translate(),
                    defaultDesc = "RZ_PromiseLastDesc".Translate(shaula.Named("SHAULA")),
                    icon = PromiseIcon,
                    action = () =>
                    {
                        c.promised.Add(shaula);
                        shaula.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_IFDefOf.RZ_LastToDie, p);
                        if (shaula.Spawned)
                        {
                            MoteMaker.ThrowText(shaula.DrawPos + new Vector3(0f, 0f, 0.7f), shaula.Map, "RZ_ShaulaLastLine".Translate(), new Color(1f, 0.6f, 0.62f), 4f);
                            FleckMaker.ThrowMetaIcon(shaula.Position, shaula.Map, FleckDefOf.Heart);
                        }
                        Messages.Message("RZ_PromiseLastMsg".Translate(p.Named("PAWN"), shaula.Named("SHAULA")), shaula, MessageTypeDefOf.NeutralEvent, false);
                    },
                };
        }

        /// <summary>Her Master's Shaula, here, awake and able to shoot.</summary>
        public static Pawn ShaulaOf(Pawn master)
        {
            if (master?.Map == null || RZ_ShaulaDefOf.RZ_ShaulaNature == null) return null;
            foreach (Pawn s in master.Map.mapPawns.SpawnedPawnsInFaction(master.Faction))
            {
                if (s == master || s.Downed || s.abilities == null || !s.RaceProps.Humanlike) continue;
                if (s.health.hediffSet.GetFirstHediffOfDef(RZ_ShaulaDefOf.RZ_ShaulaNature) is Hediff_ShaulaNature n && n.master == master) return s;
            }
            return null;
        }

        /// <summary>"Shaula. That one." She doesn't ask why.</summary>
        public static void Order(Pawn master, Pawn shaula, LocalTargetInfo t)
        {
            Ability head = RZ_ShaulaDefOf.RZ_HeadSnipe != null ? shaula.abilities.GetAbility(RZ_ShaulaDefOf.RZ_HeadSnipe, true) : null;
            Ability snipe = RZ_ShaulaDefOf.RZ_HellsSnipeArt != null ? shaula.abilities.GetAbility(RZ_ShaulaDefOf.RZ_HellsSnipeArt, true) : null;
            Ability use = null;
            foreach (Ability a in new[] { t.Thing is Pawn ? head : null, snipe })
            {
                if (a == null || a.OnCooldown || !a.CanCast || !a.verb.ValidateTarget(t, false)) continue;
                if (!a.verb.CanHitTarget(t)) continue;
                use = a; break;
            }
            if (use == null) { Messages.Message("RZ_ShaulaCantReach".Translate(shaula.Named("SHAULA")), shaula, MessageTypeDefOf.RejectInput, false); return; }
            Job job = use.GetJob(t, t);
            if (job == null) return;
            shaula.jobs.StartJob(job, JobCondition.InterruptForced, null, true);
            MoteMaker.ThrowText(shaula.DrawPos + new Vector3(0f, 0f, 0.7f), shaula.Map, "RZ_ShaulaYesMaster".Translate(), new Color(1f, 0.72f, 0.62f), 2.5f);
        }

        /// <summary>"Hey, do you know my name?"</summary>
        public static void Ask(Pawn asker, Pawn target)
        {
            PatchworkComponent c = PatchworkComponent.I;
            if (c == null || target == null || target.Dead) return;
            bool yes = KnewMe(target, asker);
            c.NoteAnswer((yes ? "y" : "n") + Key(target, asker));
            Map map = asker.Map;
            if (map != null)
            {
                MoteMaker.ThrowText(asker.DrawPos + new Vector3(0f, 0f, 0.65f), map, "RZ_AskLine".Translate(), new Color(0.86f, 0.8f, 0.95f), 3f);
                MoteMaker.ThrowText(target.DrawPos + new Vector3(0f, 0f, 1.05f), map, (yes ? "RZ_AskYes" : "RZ_AskNo").Translate(asker.LabelShort), new Color(1f, 0.95f, 0.85f), 4f);
            }
            if (RZ_IFDefOf.RZ_AskedMyName != null) target.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_IFDefOf.RZ_AskedMyName, asker);
            ThoughtDef own = yes ? RZ_IFDefOf.RZ_TheyKnewMe : RZ_IFDefOf.RZ_NoOneKnows;
            if (own != null) asker.needs?.mood?.thoughts?.memories?.TryGainMemory(own);
            Messages.Message((yes ? "RZ_AskKnows" : "RZ_AskNotKnows").Translate(asker.Named("PAWN"), target.Named("TARGET")),
                new LookTargets(asker, target), MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>Has this pawn told the asker they know them?</summary>
        public static bool SaidYes(Pawn target, Pawn asker) => PatchworkComponent.I?.AnsweredSet.Contains("y" + Key(target, asker)) == true;
    }

    public class JobDriver_AskName : JobDriver
    {
        private Pawn Target => job.targetA.Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => Target == null || Target.Dead);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil wait = Toils_General.Wait(150, TargetIndex.A);
            wait.tickAction = () => { pawn.rotationTracker.FaceTarget(Target); };
            wait.WithProgressBarToilDelay(TargetIndex.A);
            yield return wait;
            yield return Toils_General.Do(() => Patchwork.Ask(pawn, Target));
        }
    }

    /// <summary>The patched-together self: as many pieces as books read, each someone else's idea of who they were.</summary>
    public class Hediff_Patchwork : HediffWithComps
    {
        public bool whitened;
        public int bashes;

        public override string LabelInBrackets => "RZ_PatchworkCount".Translate(Severity.ToString("0.#")).ToString();

        public override string TipStringExtra
        {
            get
            {
                string b = base.TipStringExtra;
                List<string> names = Patchwork.Pieces(pawn).ToList();
                if (names.Count == 0) return b;
                return (b.NullOrEmpty() ? "" : b + "\n") + "RZ_PatchworkPieces".Translate(string.Join(", ", names));
            }
        }

        public override bool ShouldRemove => false;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref whitened, "whitened");
            Scribe_Values.Look(ref bashes, "bashes");
        }
    }

    /// <summary>The dead aren't there. Nobody else sees anyone. The reader talks to them anyway: answers questions
    /// nobody asked, laughs at jokes nobody made, argues about mayonnaise with an empty patch of road. When a fight
    /// starts, they go quiet mid-sentence, as if everyone around them had frozen and faded.</summary>
    public static class DeadTalk
    {
        private static readonly Dictionary<Pawn, int> lastTalk = new Dictionary<Pawn, int>();
        private static readonly Dictionary<Pawn, bool> wasFighting = new Dictionary<Pawn, bool>();
        private static readonly Color Voice = new Color(0.9f, 0.88f, 0.95f);
        private const int Lines = 14;

        public static bool Fighting(Pawn r)
        {
            if (r.Drafted || r.InMentalState || r.Downed) return true;
            int now = Find.TickManager.TicksGame;
            Pawn_MindState m = r.mindState;
            return m != null && (now - m.lastAttackTargetTick < 900 || now - m.lastHarmTick < 900);
        }

        private static void Say(Pawn r, string text, float secs = 3.5f)
        {
            if (!r.Spawned) return;
            MoteMaker.ThrowText(r.DrawPos + new Vector3(0f, 0f, 0.75f), r.Map, text, Voice, secs);
            lastTalk[r] = Find.TickManager.TicksGame;
        }

        /// <summary>Straight after the book: the one just read is "there", and gets an apology.</summary>
        public static void After(Pawn r, string who)
        {
            if (!RZMod.Settings.patchworkPhantoms || r?.Spawned != true) return;
            Say(r, "RZ_DeadTalkRead".Translate(who.Named("NAME")), 5f);
        }

        public static void Speak(PatchworkComponent c)
        {
            if (!RZMod.Settings.patchworkPhantoms || c.phantoms.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            foreach (var group in c.phantoms.Where(e => e.reader != null && e.reader.Spawned && !e.reader.Dead).GroupBy(e => e.reader))
            {
                Pawn r = group.Key;
                bool fight = Fighting(r);
                wasFighting.TryGetValue(r, out bool before);
                wasFighting[r] = fight;
                lastTalk.TryGetValue(r, out int last);
                // Everyone stops, mid-word. Then there's no one.
                if (fight && !before && now - last < 2500) { Say(r, "RZ_DeadTalkFreeze".Translate(), 2.5f); continue; }
                if (fight || !r.Awake() || r.CurJobDef == JobDefOf.LayDown || !Rand.Chance(0.06f)) continue;
                PhantomEntry e = group.RandomElement();
                Say(r, ("RZ_DeadTalk_" + Rand.Range(0, Lines)).Translate(e.who.Named("NAME"), r.LabelShort.Named("PAWN")));
                if (RZ_IFDefOf.RZ_PhantomCompany != null) r.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_IFDefOf.RZ_PhantomCompany);
                Overheard(r);
            }
            if (lastTalk.Count > 64) { lastTalk.Clear(); wasFighting.Clear(); }
        }

        /// <summary>Anyone close enough to hear: they see someone talking to nobody. Shaula just teases her Master.</summary>
        private static void Overheard(Pawn r)
        {
            foreach (Pawn o in r.Map.mapPawns.AllPawnsSpawned)
            {
                if (o == r || !o.RaceProps.Humanlike || o.Dead || !o.Awake() || !o.Position.InHorDistOf(r.Position, 7f) || !GenSight.LineOfSight(r.Position, o.Position, r.Map)) continue;
                if (o.health.hediffSet.GetFirstHediffOfDef(RZ_ShaulaDefOf.RZ_ShaulaNature) is Hediff_ShaulaNature n && n.master == r)
                {
                    if (Rand.Chance(0.35f)) MoteMaker.ThrowText(o.DrawPos + new Vector3(0f, 0f, 0.75f), o.Map, ("RZ_ShaulaTease_" + Rand.Range(0, 3)).Translate(), new Color(1f, 0.75f, 0.68f), 3f);
                    continue;
                }
                if (RZ_IFDefOf.RZ_TalkingToNoOne != null) o.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_IFDefOf.RZ_TalkingToNoOne, r);
            }
        }
    }

    /// <summary>The register: everyone who knew "them", on one sheet of paper. A line through each one read.</summary>
    [StaticConstructorOnStartup]
    public class Window_Register : Window
    {
        private static readonly Texture2D Paper = ContentFinder<Texture2D>.Get("ReZero/UI/Register/Paper", false) ?? BaseContent.WhiteTex;
        private static readonly Color Ink = new Color(0.16f, 0.12f, 0.14f), InkRed = new Color(0.48f, 0.08f, 0.1f), InkFaint = new Color(0.36f, 0.3f, 0.28f);
        private readonly Pawn reader;
        private readonly List<(string name, int state, string note)> rows = new List<(string, int, string)>(); // 0 read, 1 dead unread, 2 alive (said yes)
        private int crossed;
        private Vector2 scroll;

        public override Vector2 InitialSize => new Vector2(520f, 700f);
        protected override float Margin => 0f;

        public Window_Register(Pawn reader)
        {
            this.reader = reader;
            doWindowBackground = false;
            drawShadow = false;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            closeOnCancel = true;
            Build();
        }

        private void Build()
        {
            PatchworkComponent c = PatchworkComponent.I;
            if (c == null) return;
            var seen = new HashSet<int>();
            foreach (PhantomEntry e in c.phantoms.Where(x => x.reader == reader))
            {
                rows.Add((e.who, 0, e.weight < 1f ? "RZ_RegisterThin".Translate().ToString() : null));
                if (e.dead != null) seen.Add(e.dead.thingIDNumber);
                crossed++;
            }
            string tail = ":" + reader.thingIDNumber;
            var dead = new Dictionary<int, Pawn>();
            foreach (Pawn d in Find.WorldPawns.AllPawnsDead) dead[d.thingIDNumber] = d;
            foreach (Map m in Find.Maps)
                foreach (Thing t in m.listerThings.ThingsInGroup(ThingRequestGroup.Corpse))
                    if (t is Corpse cp && cp.InnerPawn != null) dead[cp.InnerPawn.thingIDNumber] = cp.InnerPawn;
            foreach (string k in c.knew)
            {
                if (!k.EndsWith(tail) || !int.TryParse(k.Substring(0, k.Length - tail.Length), out int id) || seen.Contains(id)) continue;
                seen.Add(id);
                Pawn dp = dead.TryGetValue(id, out Pawn d) ? d : null;
                string where = dp == null ? null
                    : Patchwork.Shelved(dp) ? "RZ_RegisterOnShelf".Translate().ToString()
                    : Patchwork.Pending(dp) ? "RZ_RegisterPending".Translate().ToString()
                    : DeadBookMemory.SoulGone(dp) ? "RZ_RegisterSoulGone".Translate().ToString()
                    : "RZ_RegisterSearch".Translate().ToString();
                rows.Add((dp?.LabelShort ?? "RZ_RegisterUnknown".Translate().ToString(), 1, where));
            }
            var alive = new Dictionary<int, Pawn>();
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_Alive) alive[p.thingIDNumber] = p;
            foreach (string k in c.answered)
            {
                if (!k.StartsWith("y") || !k.EndsWith(tail) || !int.TryParse(k.Substring(1, k.Length - 1 - tail.Length), out int id) || seen.Contains(id)) continue;
                if (!alive.TryGetValue(id, out Pawn p)) continue;
                seen.Add(id);
                rows.Add((p.LabelShort, 2, p.Map == reader.Map ? null : "RZ_RegisterFar".Translate().ToString()));
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(inRect, Paper);
            Rect page = inRect.ContractedBy(48f, 40f);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Medium;
            GUI.color = Ink;
            Widgets.Label(new Rect(page.x, page.y, page.width, 36f), "RZ_RegisterTitle".Translate(reader.LabelShort));
            Text.Font = GameFont.Tiny;
            GUI.color = InkFaint;
            Widgets.Label(new Rect(page.x, page.y + 34f, page.width, 40f), "RZ_RegisterSub".Translate());
            Rect list = new Rect(page.x, page.y + 78f, page.width, page.height - 150f);
            const float rowH = 30f;
            Rect view = new Rect(0f, 0f, list.width - 16f, Mathf.Max(list.height, rows.Count * rowH));
            Widgets.BeginScrollView(list, ref scroll, view, false);
            for (int i = 0; i < rows.Count; i++)
            {
                var (name, state, note) = rows[i];
                Rect r = new Rect(0f, i * rowH, view.width, rowH);
                // Ruled line under each entry.
                GUI.color = new Color(0.55f, 0.6f, 0.72f, 0.35f);
                Widgets.DrawLineHorizontal(r.x, r.yMax - 3f, r.width);
                Text.Font = GameFont.Small;
                GUI.color = state == 0 ? InkFaint : Ink;
                string label = (i + 1) + ".  " + name;
                Widgets.Label(new Rect(r.x + 4f, r.y + 4f, r.width - 140f, rowH), label);
                if (state == 0)
                {
                    // A hasty quill stroke, a little crooked, through the whole name.
                    float w = Text.CalcSize(label).x + 10f;
                    float y = r.y + 15f + ((i * 7) % 5 - 2) * 0.4f;
                    Widgets.DrawLine(new Vector2(r.x, y + 1.5f), new Vector2(r.x + w, y - 1.5f), InkRed, 2f);
                }
                if (!note.NullOrEmpty())
                {
                    Text.Font = GameFont.Tiny;
                    GUI.color = state == 2 ? InkRed : InkFaint;
                    Text.Anchor = TextAnchor.MiddleRight;
                    Widgets.Label(new Rect(r.xMax - 140f, r.y, 136f, rowH), note);
                    Text.Anchor = TextAnchor.UpperLeft;
                }
            }
            Widgets.EndScrollView();
            Text.Font = GameFont.Small;
            GUI.color = InkRed;
            Widgets.Label(new Rect(page.x, page.yMax - 64f, page.width, 28f), "RZ_RegisterCount".Translate(crossed));
            GUI.color = InkFaint;
            Text.Font = GameFont.Tiny;
            Rect close = new Rect(page.xMax - 120f, page.yMax - 30f, 120f, 24f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(close, "RZ_RegisterClose".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            if (Mouse.IsOver(close)) Widgets.DrawLineHorizontal(close.x + 30f, close.yMax - 2f, close.width - 30f);
            if (Widgets.ButtonInvisible(close)) Close();
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }
    }
}
