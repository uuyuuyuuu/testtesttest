using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace ReZeroAuthorities
{
    // Natsuki Subaru, beyond Return by Death: the boy from another world. Mostly this belongs to whoever holds Return by
    // Death (some of it to anyone who "carries it alone"):
    //  - A dead phone from home, that still tells the time, and how long it's been since the last save point.
    //  - Radio calisthenics every morning. The children love it. The adults are mortified.
    //  - The speech: "I'm the weakest person here..." The whole colony, steadied.
    //  - The Pleiades Battalion's war cry: with Cor Leonis, the cry of everyone drafted is shared out among them.
    //  - Saying it on purpose: the Witch squeezes the heart, the scent floods out, and every witchbeast comes running.
    //  - Nobody else gets to sit inside him: anyone who possesses him is torn out by the Witch's shadow.
    //  - From zero: at the very bottom, someone who loves him tells him what they see in him.
    //  - Cor Leonis feels a friend's light flicker, however far away they are.
    //  - The stars, which he knows by heart. Mayonnaise. Sewing stuffed animals. Natsumi Schwartz, the most convincing
    //    dancer in Vollachia. Parents he never said goodbye to. Cultists who look at him and see Pride.

    [DefOf]
    public static class RZ_SubaruDefOf
    {
        public static ThingDef RZ_Apparel_NatsumiDress, RZ_Mayonnaise, RZ_PandaPlush, RZ_DeadPhone;
        public static HediffDef RZ_InCharacter, RZ_BattalionCry, RZ_CarryingTheBattalion, RZ_ScentSurge;
        public static ThoughtDef RZ_RadioCalisthenics, RZ_RadioCalisthenicsKid, RZ_TheSpeech, RZ_FromZero, RZ_ToldThemTheyreAHero, RZ_TasteOfHome;
        static RZ_SubaruDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SubaruDefOf));
    }

    public class SubaruWorld : WorldComponent
    {
        public bool phoneGiven;
        public int lastRadioDay = -1, lastSpeech = -999999, lastFromZero = -999999;
        public Dictionary<int, int> lastCry = new Dictionary<int, int>(), lastSayIt = new Dictionary<int, int>();
        public HashSet<int> knownDown = new HashSet<int>();

        public SubaruWorld(World world) : base(world) { }
        public static SubaruWorld Of => Find.World?.GetComponent<SubaruWorld>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref phoneGiven, "phoneGiven");
            Scribe_Values.Look(ref lastRadioDay, "lastRadioDay", -1);
            Scribe_Values.Look(ref lastSpeech, "lastSpeech", -999999);
            Scribe_Values.Look(ref lastFromZero, "lastFromZero", -999999);
            Scribe_Collections.Look(ref lastCry, "lastCry", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref lastSayIt, "lastSayIt", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                lastCry ??= new Dictionary<int, int>(); lastSayIt ??= new Dictionary<int, int>();
            }
        }
    }

    public static class Subaru
    {
        public static readonly Color Orange = new Color(1f, 0.6f, 0.25f), Star = new Color(1f, 0.85f, 0.5f);

        public static bool Holder(Pawn p) => RBDComponent.IsHolder(p);
        public static bool Kind(Pawn p) => Holder(p) || Personalities.Has(p, RZ_PersonaDefOf.RZ_P_CarriesItAlone);
        public static bool HasCorLeonis(Pawn p) => p.abilities?.abilities.Any(a => a.def.defName == "RZ_SecondShift") == true;

        private static int Now => Find.TickManager.TicksGame;

        public static bool Wears(Pawn p, ThingDef d) => d != null && p.apparel != null && p.apparel.WornApparel.Any(a => a.def == d);

        /// <summary>Every ten seconds, for each colonist.</summary>
        public static void Sync(Pawn p)
        {
            if (!RZMod.Settings.subaruExtras || !p.Spawned || p.Dead) return;
            // Natsumi Schwartz: whoever puts on the dress becomes her.
            HediffDef ic = RZ_SubaruDefOf.RZ_InCharacter;
            if (ic != null)
            {
                bool wear = Wears(p, RZ_SubaruDefOf.RZ_Apparel_NatsumiDress);
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(ic);
                if (wear && h == null) p.health.AddHediff(ic);
                else if (!wear && h != null) p.health.RemoveHediff(h);
            }
            Nicknames(p);
            if (!Holder(p)) return;
            SubaruWorld w = SubaruWorld.Of;
            if (w == null) return;
            if (!w.phoneGiven && RZ_SubaruDefOf.RZ_DeadPhone != null && p.inventory != null)
            {
                w.phoneGiven = true;
                p.inventory.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_SubaruDefOf.RZ_DeadPhone));
                Find.LetterStack.ReceiveLetter("RZ_PhoneLabel".Translate(), "RZ_Phone".Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, p);
            }
            // She doesn't share. Anyone who climbs inside is torn back out by the shadow.
            if (RZ_SpiritsDefOf.RZ_Possessed != null && p.health.hediffSet.GetFirstHediffOfDef(RZ_SpiritsDefOf.RZ_Possessed) is Hediff pos)
            {
                p.health.RemoveHediff(pos);
                SlothUtility.ShowCrush(p.Map, p.Position, 1.6f);
                WitchFactorUtility.WitchsGrip(p);
                Find.LetterStack.ReceiveLetter("RZ_SheDoesntShareLabel".Translate(), "RZ_SheDoesntShare".Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, p);
            }
            FromZero(p, w);
            if (HasCorLeonis(p)) LightsFlicker(p, w);
            // The Witch Cult looks at him and sees the empty seat.
            Faction cult = WitchCultDefs.Get();
            if (cult != null && Rand.Chance(0.05f))
            {
                Pawn c = p.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(x => x.Faction == cult && !x.Downed && x.RaceProps.Humanlike && x.Position.InHorDistOf(p.Position, 18f));
                if (c != null) MoteMaker.ThrowText(c.DrawPos + new Vector3(0f, 0f, 0.6f), c.Map, ("RZ_PrideWhisper_" + Rand.RangeInclusive(0, 2)).Translate(), new Color(0.75f, 0.6f, 0.95f), 3f);
            }
        }

        /// <summary>What the people around him call him, depending on who they are.</summary>
        private static void Nicknames(Pawn p)
        {
            if (!Rand.Chance(0.02f) || p.story?.traits == null) return;
            Pawn h = p.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(x => x != p && Holder(x) && x.Position.InHorDistOf(p.Position, 9f));
            if (h == null) return;
            string nick = h.Name is NameTriple t ? t.Nick : h.LabelShort;
            string said = null;
            if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_OwnPace)) said = Barusu(nick) + ".";
            else if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_Shield)) said = "RZ_Nick_Captain".Translate();
            else if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_LeadingActor)) said = "RZ_Nick_Boss".Translate();
            else if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_Devoted)) said = "RZ_Nick_Master".Translate();
            else if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_Atoning)) said = nick + "-kun!";
            else if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_NumbToDeath)) said = "RZ_Nick_Brother".Translate();
            else if (Personalities.Has(p, RZ_PersonaDefOf.RZ_P_ThatPerson)) said = "RZ_Nick_Betty".Translate(nick);
            if (said != null) MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.6f), p.Map, said, new Color(0.95f, 0.9f, 0.8f), 2.6f);
        }

        /// <summary>The way Ram says it: the name turned around. "Subaru" becomes "Barusu".</summary>
        public static string Barusu(string name)
        {
            if (name.NullOrEmpty()) return name;
            if (name == "Subaru") return "Barusu";
            int cut = Mathf.Max(1, name.Length / 2);
            string r = name.Substring(cut) + name.Substring(0, cut).ToLowerInvariant();
            return char.ToUpperInvariant(r[0]) + r.Substring(1);
        }

        /// <summary>
        /// At the very bottom (mood almost gone, or breaking), if there's someone here who loves him: they tell him
        /// everything they love about him, and that he's their hero. Once a season.
        /// </summary>
        private static void FromZero(Pawn p, SubaruWorld w)
        {
            if (Now - w.lastFromZero < 30 * GenDate.TicksPerDay || p.needs?.mood == null) return;
            bool bottom = p.needs.mood.CurLevel < 0.12f || (p.InMentalState && p.MentalStateDef.category != MentalStateCategory.Aggro && p.needs.mood.CurLevel < 0.25f);
            if (!bottom) return;
            Pawn who = p.Map.mapPawns.FreeColonistsSpawned.Where(x => x != p && !x.Downed && x.relations != null && x.relations.OpinionOf(p) >= 60)
                .OrderByDescending(x => x.relations.OpinionOf(p)).FirstOrDefault();
            if (who == null) return;
            w.lastFromZero = Now;
            if (p.InMentalState) p.mindState.mentalStateHandler.CurState.RecoverFromState();
            if (RZ_SubaruDefOf.RZ_FromZero != null) p.needs.mood.thoughts.memories.TryGainMemory(RZ_SubaruDefOf.RZ_FromZero, who);
            if (RZ_SubaruDefOf.RZ_ToldThemTheyreAHero != null) who.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SubaruDefOf.RZ_ToldThemTheyreAHero, p);
            Find.LetterStack.ReceiveLetter("RZ_FromZeroLabel".Translate(), "RZ_FromZeroText".Translate(p.Named("PAWN"), who.Named("WHO")), LetterDefOf.PositiveEvent, new LookTargets(p, who));
        }

        /// <summary>Cor Leonis: every ally a small white light. When one far away goes dark, he feels it.</summary>
        private static void LightsFlicker(Pawn p, SubaruWorld w)
        {
            foreach (Pawn a in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                if (a == p) continue;
                bool down = a.Downed;
                if (!down) { w.knownDown.Remove(a.thingIDNumber); continue; }
                if (!w.knownDown.Add(a.thingIDNumber)) continue;
                if (a.MapHeld == p.Map) continue;
                if (a.relations == null || a.relations.OpinionOf(p) < 0) continue;   // it only works both ways
                Messages.Message("RZ_LightFlickers".Translate(p.Named("PAWN"), a.Named("ALLY")), a, MessageTypeDefOf.NegativeEvent, false);
            }
        }

        // ───────── Gizmos ─────────

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!RZMod.Settings.subaruExtras || !p.Spawned || !p.IsColonistPlayerControlled || p.Downed) yield break;
            SubaruWorld w = SubaruWorld.Of;
            if (w == null) yield break;
            bool holder = Holder(p);
            if (Kind(p))
            {
                int hour = GenLocalDate.HourOfDay(p.Map);
                var radio = new Command_Action
                {
                    defaultLabel = "RZ_Radio".Translate(),
                    defaultDesc = "RZ_RadioDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("ReZero/UI/RadioCalisthenics"),
                    action = () => Radio(p, w),
                };
                if (hour < 5 || hour > 10) radio.Disable("RZ_RadioMorning".Translate());
                else if (w.lastRadioDay == GenDate.DaysPassed) radio.Disable("RZ_RadioDone".Translate());
                yield return radio;
                var speech = new Command_Action
                {
                    defaultLabel = "RZ_SpeechCmd".Translate(),
                    defaultDesc = "RZ_SpeechDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("ReZero/UI/Speech"),
                    action = () => Speech(p, w),
                };
                int left = w.lastSpeech + 15 * GenDate.TicksPerDay - Now;
                if (left > 0) speech.Disable("RZ_SpeechCooldown".Translate(left.ToStringTicksToPeriod()));
                else if (p.Map.mapPawns.FreeColonistsSpawnedCount < 3) speech.Disable("RZ_SpeechNobody".Translate());
                yield return speech;
            }
            if (!holder) yield break;
            if (HasCorLeonis(p))
            {
                var cry = new Command_Action
                {
                    defaultLabel = "RZ_CryCmd".Translate(),
                    defaultDesc = "RZ_CryDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("ReZero/UI/BattalionCry"),
                    action = () => Cry(p, w),
                };
                if (w.lastCry.TryGetValue(p.thingIDNumber, out int lc) && Now - lc < 2 * GenDate.TicksPerDay)
                    cry.Disable("RZ_CryCooldown".Translate((lc + 2 * GenDate.TicksPerDay - Now).ToStringTicksToPeriod()));
                else if (DraftedNear(p).Count() < 2) cry.Disable("RZ_CryNobody".Translate());
                yield return cry;
            }
            var say = new Command_Action
            {
                defaultLabel = "RZ_SayItCmd".Translate(),
                defaultDesc = "RZ_SayItDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/UI/SayIt"),
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_SayItConfirm".Translate(p.Named("PAWN")), () => SayIt(p, w), true)),
            };
            if (w.lastSayIt.TryGetValue(p.thingIDNumber, out int ls) && Now - ls < GenDate.TicksPerDay)
                say.Disable("RZ_SayItCooldown".Translate((ls + GenDate.TicksPerDay - Now).ToStringTicksToPeriod()));
            yield return say;
            if (RZ_SubaruDefOf.RZ_DeadPhone != null && p.inventory?.innerContainer.Any(t => t.def == RZ_SubaruDefOf.RZ_DeadPhone) == true)
                yield return new Command_Action
                {
                    defaultLabel = "RZ_CheckTime".Translate(),
                    defaultDesc = "RZ_CheckTimeDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("ReZero/UI/CheckTime"),
                    action = () => CheckTime(p),
                };
        }

        private static IEnumerable<Pawn> DraftedNear(Pawn p) =>
            p.Map.mapPawns.FreeColonistsSpawned.Where(x => x != p && x.Drafted && !x.Downed && x.Position.InHorDistOf(p.Position, 22f));

        /// <summary>"Radio calisthenics, exercise number one!" Everybody up, arms over your heads.</summary>
        public static void Radio(Pawn leader, SubaruWorld w)
        {
            w.lastRadioDay = GenDate.DaysPassed;
            int n = 0;
            MoteMaker.ThrowText(leader.DrawPos + new Vector3(0f, 0f, 0.8f), leader.Map, "RZ_RadioMote".Translate(), Orange, 3.5f);
            foreach (Pawn c in leader.Map.mapPawns.FreeColonistsSpawned.ToList())
            {
                if (c.Downed || c.Drafted || c.InMentalState || !c.Awake() || !c.Position.InHorDistOf(leader.Position, 25f)) continue;
                n++;
                c.needs?.joy?.GainJoy(0.12f, JoyKindDefOf.Social);
                if (c == leader) continue;
                if (c.DevelopmentalStage.Juvenile())
                {
                    if (RZ_SubaruDefOf.RZ_RadioCalisthenicsKid != null) c.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SubaruDefOf.RZ_RadioCalisthenicsKid);
                }
                else if (RZ_SubaruDefOf.RZ_RadioCalisthenics != null)
                    c.needs?.mood?.thoughts?.memories?.TryGainMemory(ThoughtMaker.MakeThought(RZ_SubaruDefOf.RZ_RadioCalisthenics, Rand.Chance(0.3f) ? 1 : 0));
                if (Rand.Chance(0.25f)) MoteMaker.ThrowText(c.DrawPos, c.Map, ("RZ_RadioLine_" + Rand.RangeInclusive(0, 4)).Translate(), new Color(0.95f, 0.9f, 0.8f), 2.6f);
            }
            Messages.Message("RZ_RadioDoneMsg".Translate(leader.Named("PAWN"), n), leader, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>He tells everyone the truth: he's the weakest one here. And then why that doesn't matter.</summary>
        public static void Speech(Pawn p, SubaruWorld w)
        {
            w.lastSpeech = Now;
            var heard = new List<Pawn>();
            foreach (Pawn c in p.Map.mapPawns.FreeColonistsSpawned)
            {
                if (c == p || !c.Awake() || RZ_SubaruDefOf.RZ_TheSpeech == null) continue;
                c.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SubaruDefOf.RZ_TheSpeech, p);
                heard.Add(c);
            }
            if (FxManager.On) FxManager.Add(p.Map, new FxWaves { at = p.DrawPos, col = Star, radius = 6f, count = 3 });
            Find.LetterStack.ReceiveLetter("RZ_SpeechLabel".Translate(), "RZ_SpeechText".Translate(p.Named("PAWN"), heard.Count), LetterDefOf.PositiveEvent, p);
        }

        /// <summary>The Pleiades Battalion's cry, gathered by Cor Leonis and shared out among everyone who raised it.</summary>
        public static void Cry(Pawn p, SubaruWorld w)
        {
            w.lastCry[p.thingIDNumber] = Now;
            List<Pawn> them = DraftedNear(p).ToList();
            foreach (Pawn c in them)
            {
                Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_SubaruDefOf.RZ_BattalionCry) ?? c.health.AddHediff(RZ_SubaruDefOf.RZ_BattalionCry);
                if (h.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears d) d.ticksToDisappear = GenDate.TicksPerHour;
                MoteMaker.ThrowText(c.DrawPos, c.Map, ("RZ_CryLine_" + Rand.RangeInclusive(0, 3)).Translate(), Star, 2.4f);
                // Magical Shroud Excitation: the cry forces mana through bodies that never learned to move it. Some of them remember how.
                if (c != p && RZ_MagicDefOf.RZ_FlowAwakened != null && !c.health.hediffSet.HasHediff(RZ_MagicDefOf.RZ_FlowAwakened)
                    && (RZ_MagicDefOf.RZ_FlowMethod == null || c.abilities?.GetAbility(RZ_MagicDefOf.RZ_FlowMethod, true) == null) && Rand.Chance(0.12f))
                {
                    c.health.AddHediff(RZ_MagicDefOf.RZ_FlowAwakened);
                    Messages.Message("RZ_ShroudExcitation".Translate(c.Named("PAWN")), c, MessageTypeDefOf.PositiveEvent);
                }
            }
            if (RZ_SubaruDefOf.RZ_CarryingTheBattalion != null)
            {
                Hediff b = p.health.hediffSet.GetFirstHediffOfDef(RZ_SubaruDefOf.RZ_CarryingTheBattalion) ?? p.health.AddHediff(RZ_SubaruDefOf.RZ_CarryingTheBattalion);
                b.Severity = Mathf.Clamp(them.Count * 0.08f, 0.1f, 0.8f);
            }
            if (FxManager.On) FxManager.Add(p.Map, new FxWaves { at = p.DrawPos, col = Star, radius = 10f, count = 4 });
            MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.9f), p.Map, "RZ_CryMote".Translate(), Star, 3.5f);
        }

        /// <summary>
        /// Saying it on purpose: time stops, the heart is squeezed, and the Witch's scent floods out. Every witchbeast
        /// on the map comes for him, which is the point, if you've planned where they'll come.
        /// </summary>
        public static void SayIt(Pawn p, SubaruWorld w)
        {
            w.lastSayIt[p.thingIDNumber] = Now;
            if (RZMod.Settings.rbdSounds) RZ_RBDDefOf.RZ_RBD_CallOfTheWitch?.PlayOneShotOnCamera(p.Map);
            SlothUtility.ShowCrush(p.Map, p.Position, 1.4f);
            WitchFactorUtility.WitchsGrip(p);
            p.stances?.stunner?.StunFor(150, null, false, true);
            if (RZ_SubaruDefOf.RZ_ScentSurge != null)
            {
                Hediff s = p.health.hediffSet.GetFirstHediffOfDef(RZ_SubaruDefOf.RZ_ScentSurge) ?? p.health.AddHediff(RZ_SubaruDefOf.RZ_ScentSurge);
                if (s.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears d) d.ticksToDisappear = GenDate.TicksPerHour;
            }
            int n = Lure(p);
            Messages.Message("RZ_SayItDone".Translate(p.Named("PAWN"), n), p, MessageTypeDefOf.ThreatSmall, false);
        }

        /// <summary>Every wild witchbeast on the map smells him and comes. Ones someone controls stay put.</summary>
        public static int Lure(Pawn p)
        {
            int n = 0;
            foreach (Pawn b in p.Map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (!Witchbeasts.IsBeast(b) || b.Downed || b.Dead || b.Faction == Faction.OfPlayer || (b.Faction != null && !b.HostileTo(Faction.OfPlayer))) continue;
                if (!b.InMentalState && b.Faction == null) b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, null, true);
                if (b.CanReach(p, PathEndMode.Touch, Danger.Deadly))
                {
                    Job j = JobMaker.MakeJob(JobDefOf.AttackMelee, p);
                    j.expiryInterval = 1200;
                    j.checkOverrideOnExpire = true;
                    b.jobs.StartJob(j, JobCondition.InterruptForced);
                    n++;
                }
            }
            return n;
        }

        public static void CheckTime(Pawn p)
        {
            Map map = p.Map;
            int hour = GenLocalDate.HourOfDay(map);
            int minute = (int)(GenLocalDate.DayPercent(map) * 24f * 60f) % 60;
            string text = "RZ_TimeIs".Translate($"{hour:00}:{minute:00}");
            RBDComponent r = RBDComponent.Instance;
            if (Holder(p) && r != null && r.Active)
                text += "\n\n" + "RZ_TimeSinceSave".Translate(((Now - r.checkpointTick) / (float)GenDate.TicksPerHour).ToString("0.0"));
            if (Rand.Chance(0.15f)) text += "\n\n" + "RZ_TimeRingtone".Translate();
            Messages.Message(text, p, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    // ───────── Thoughts, food, things ─────────

    /// <summary>A plush in their room, the kind somebody sewed by hand.</summary>
    public class ThoughtWorker_PlushInRoom : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (RZ_SubaruDefOf.RZ_PandaPlush == null || p.ownership?.OwnedBed == null || !p.ownership.OwnedBed.Spawned) return false;
            Room room = p.ownership.OwnedBed.GetRoom();
            if (room == null || room.PsychologicallyOutdoors) return false;
            foreach (Thing t in room.ContainedAndAdjacentThings)
                if (t.def == RZ_SubaruDefOf.RZ_PandaPlush)
                    return ThoughtState.ActiveAtStage(p.DevelopmentalStage.Juvenile() ? 1 : 0);
            return false;
        }
    }

    /// <summary>Skygazing: he knows these stars (they're named after him, nearly); anyone with him gets the stories.</summary>
    public class ThoughtWorker_Stars : ThoughtWorker
    {
        private static JobDef skygaze;

        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            skygaze ??= DefDatabase<JobDef>.GetNamedSilentFail("Skygaze");
            if (skygaze == null || !p.Spawned || p.CurJobDef != skygaze || !RZMod.Settings.subaruExtras) return false;
            if (Subaru.Holder(p)) return ThoughtState.ActiveAtStage(0);
            bool teller = p.Map.mapPawns.FreeColonistsSpawned.Any(x => x != p && Subaru.Holder(x) && x.Position.InHorDistOf(p.Position, 15f));
            return teller ? ThoughtState.ActiveAtStage(1) : false;
        }
    }

    /// <summary>He never said goodbye to his mother. Until the tomb gives him the chance.</summary>
    public class ThoughtWorker_NeverSaidGoodbye : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!RZMod.Settings.subaruExtras || !Subaru.Holder(p)) return false;
            SanctuaryWorld s = SanctuaryWorld.Of;
            bool said = s != null && s.stage.TryGetValue(p.thingIDNumber, out int st) && st >= 1;
            return ThoughtState.ActiveAtStage(said ? 1 : 0);
        }
    }

    /// <summary>Mayonnaise. For one person here, it tastes like home.</summary>
    public class IngestionOutcomeDoer_TasteOfHome : IngestionOutcomeDoer
    {
        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            if (Subaru.Holder(pawn) && RZ_SubaruDefOf.RZ_TasteOfHome != null) pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_SubaruDefOf.RZ_TasteOfHome);
            if (RZTraits.Has(pawn, RZ_TraitDefOf90.RZ_T_MayoDevotee) && RZ_TraitDefOf90.RZ_T_MayoBliss != null) pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_TraitDefOf90.RZ_T_MayoBliss);
        }
    }

    /// <summary>Carrying the whole battalion's cry: it's heavier the more people raised it.</summary>
    public class Hediff_CarryingBattalion : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta)) Severity -= 0.25f * 250f / GenDate.TicksPerHour;
        }
    }
}
