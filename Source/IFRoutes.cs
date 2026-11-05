using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The other IF routes, lighter than Patching Together:
    //   Greed (Kasaneru):  a contract with the Witch of Greed. Tea every morning, and a save point you can move
    //                      yourself. Every loop the smile in the mirror gets a little more practised.
    //   Pride (Ayamatsu):  hundreds of deaths to the same enemies, and in the end a counter for everything.
    //   Wrath (Oboreru):   the Purge King's coin (heads they live, tails they don't), and Pandemonium's throne,
    //                      which took the Sword Saint's first blow.
    //   Sloth (Rem IF):    a quiet life in Kararagi with an oni, and two children called Rigel and Spica.

    public static class IFRoutes
    {
        private static Texture2D teaIcon, saveIcon, contractIcon, coinIcon;
        private static Texture2D TeaIcon => teaIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/DreamTea", false) ?? BaseContent.BadTex;
        private static Texture2D SaveIcon => saveIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/MoveSavePoint", false) ?? BaseContent.BadTex;
        private static Texture2D ContractIcon => contractIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/GreedContract", false) ?? BaseContent.BadTex;
        private static Texture2D CoinIcon => coinIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/PurgeCoin", false) ?? BaseContent.BadTex;

        // ───── Greed ─────

        private static int echidnaTick = -9999;
        private static bool echidnaNear;

        /// <summary>Is the Witch of Greed somewhere she could be talked to? Here and not hostile, or (once you've had
        /// tea with her) anywhere at all: the castle of dreams is a short walk from sleep.</summary>
        private static bool EchidnaReachable(Pawn holder)
        {
            int now = Find.TickManager.TicksGame;
            if (now - echidnaTick < 250 && now >= echidnaTick) return echidnaNear;
            echidnaTick = now;
            echidnaNear = false;
            if (RZ_EchidnaDefOf.RZ_WitchOfGreed == null) return false;
            bool hadTea = RZ_EchidnaDefOf.RZ_TeaParty != null && holder.needs?.mood?.thoughts?.memories?.GetFirstMemoryOfDef(RZ_EchidnaDefOf.RZ_TeaParty) != null;
            foreach (Pawn e in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (!Echidna.Is(e) || e == holder) continue;
                if (hadTea || (e.MapHeld == holder.MapHeld && !e.HostileTo(holder))) { echidnaNear = true; break; }
            }
            return echidnaNear;
        }

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!p.Spawned || p.Downed || RZ_IFDefOf.RZ_GreedContract == null) yield break;
            if (p.health.hediffSet.HasHediff(RZ_IFDefOf.RZ_GreedContract) || !RBDComponent.IsHolder(p) || !EchidnaReachable(p)) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_GreedContract".Translate(),
                defaultDesc = "RZ_GreedContractDesc".Translate(p.Named("PAWN")),
                icon = ContractIcon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_GreedContractConfirm".Translate(p.Named("PAWN")), () => Contract(p), true)),
            };
        }

        public static void Contract(Pawn p)
        {
            if (p.health.hediffSet.HasHediff(RZ_IFDefOf.RZ_GreedContract)) return;
            Hediff h = HediffMaker.MakeHediff(RZ_IFDefOf.RZ_GreedContract, p);
            h.Severity = 0.05f;
            p.health.AddHediff(h);
            if (RZ_EchidnaDefOf.RZ_TeaParty != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EchidnaDefOf.RZ_TeaParty);
            Find.LetterStack.ReceiveLetter("RZ_GreedContractLabel".Translate(), "RZ_GreedContractLetter".Translate(p.Named("PAWN")), LetterDefOf.NeutralEvent, p);
        }

        public static float SmileAfterDeath(Pawn holder)
        {
            Hediff h = RZ_IFDefOf.RZ_GreedContract != null ? holder?.health?.hediffSet?.GetFirstHediffOfDef(RZ_IFDefOf.RZ_GreedContract) : null;
            return h == null ? -1f : Mathf.Min(1f, h.Severity + 0.05f);
        }

        // ───── Pride ─────

        private static string KindKey(Pawn p) => p.kindDef != null ? "K:" + p.kindDef.defName : null;
        private static string FactionKey(Pawn p) => p.Faction != null ? "F:" + p.Faction.def.defName : null;

        /// <summary>Who killed them this time: next time round, they'll know how that kind fights.</summary>
        public static void CountDeath(Dictionary<string, int> counters, DamageInfo? dinfo)
        {
            if (!(dinfo?.Instigator is Pawn by) || by.RaceProps == null) return;
            foreach (string k in new[] { KindKey(by), FactionKey(by) })
            {
                if (k == null) continue;
                counters.TryGetValue(k, out int n);
                counters[k] = n + 1;
            }
        }

        public static float Counter(Dictionary<string, int> c, Pawn o)
        {
            string kk = KindKey(o), fk = FactionKey(o);
            int k = kk != null && c.TryGetValue(kk, out int a) ? a : 0;
            int f = fk != null && c.TryGetValue(fk, out int b) ? b : 0;
            return Mathf.Min(0.5f, 0.08f * k + 0.04f * f);
        }

        /// <summary>A counter for everything: hits from those who killed them before land softer, and theirs land harder.</summary>
        public static void CounterHit(Pawn victim, ref DamageInfo dinfo)
        {
            HediffDef d = RZ_IFDefOf.RZ_CounterForEverything;
            if (d == null || dinfo.Amount <= 0f || !(dinfo.Instigator is Pawn by) || by == victim) return;
            Dictionary<string, int> c = RBDComponent.Instance?.counters;
            if (c == null || c.Count == 0) return;
            if (victim.health.hediffSet.HasHediff(d))
            {
                float b = Counter(c, by);
                if (b > 0f) dinfo.SetAmount(dinfo.Amount * (1f - b));
            }
            else if (by.health?.hediffSet?.HasHediff(d) == true)
            {
                float b = Counter(c, victim);
                if (b > 0f) dinfo.SetAmount(dinfo.Amount * (1f + b));
            }
        }

        /// <summary>After a return: the counters learned, and the smile (both carried through death).</summary>
        public static void OnReturn(Pawn h, LoopCarry c)
        {
            if (c.counters != null && c.counters.Count > 0 && RZ_IFDefOf.RZ_CounterForEverything != null)
            {
                Hediff ce = h.health.hediffSet.GetFirstHediffOfDef(RZ_IFDefOf.RZ_CounterForEverything) ?? h.health.AddHediff(RZ_IFDefOf.RZ_CounterForEverything);
                ce.Severity = c.counters.Where(kv => kv.Key.StartsWith("K:")).Sum(kv => kv.Value);
            }
            if (c.smile >= 0f && RZ_IFDefOf.RZ_GreedContract != null)
            {
                // The contract was made with the soul, not the day: it comes back with them, and so does the smile.
                Hediff g = h.health.hediffSet.GetFirstHediffOfDef(RZ_IFDefOf.RZ_GreedContract) ?? h.health.AddHediff(RZ_IFDefOf.RZ_GreedContract);
                g.Severity = c.smile;
            }
        }

        // ───── Wrath ─────

        /// <summary>The Purge King, standing in the same room: the Return by Death holder.</summary>
        private static Pawn King(Map map)
        {
            if (map == null) return null;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                if (!p.Downed && !p.InMentalState && RBDComponent.IsHolder(p)) return p;
            return null;
        }

        public static IEnumerable<Gizmo> PrisonerGizmos(Pawn prisoner)
        {
            if (!prisoner.Spawned || !RZMod.Settings.purgeCoin) yield break;
            Pawn king = King(prisoner.Map);
            if (king == null) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_PurgeCoin".Translate(),
                defaultDesc = "RZ_PurgeCoinDesc".Translate(king.Named("KING"), prisoner.Named("PRISONER")),
                icon = CoinIcon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "RZ_PurgeCoinConfirm".Translate(king.Named("KING"), prisoner.Named("PRISONER")), () => Flip(king, prisoner), true)),
            };
        }

        public static void Flip(Pawn king, Pawn prisoner)
        {
            if (prisoner.Dead || !prisoner.IsPrisonerOfColony) return;
            bool heads = Rand.Bool;
            Map map = prisoner.Map;
            if (map != null)
            {
                MoteMaker.ThrowText(king.DrawPos + new Vector3(0f, 0f, 0.7f), map, (heads ? "RZ_CoinHeads" : "RZ_CoinTails").Translate(), new Color(1f, 0.86f, 0.45f), 3f);
                FleckMaker.ThrowLightningGlow(king.DrawPos + new Vector3(0f, 0f, 0.6f), map, 0.4f);
            }
            if (heads)
            {
                GenGuest.PrisonerRelease(prisoner);
                Messages.Message("RZ_CoinFree".Translate(king.Named("KING"), prisoner.Named("PRISONER")), prisoner, MessageTypeDefOf.NeutralEvent);
                return;
            }
            PatchworkComponent c = PatchworkComponent.I;
            if (c != null) c.purged++;
            ExecutionUtility.DoExecutionByCut(king, prisoner);
            Messages.Message("RZ_CoinDead".Translate(king.Named("KING"), prisoner.Named("PRISONER"), (c?.purged ?? 1).Named("N")), king, MessageTypeDefOf.NegativeEvent);
        }

        /// <summary>The throne at the heart of Pandemonium: the first blow aimed at whoever sits on it each day comes to nothing.</summary>
        public static bool ThroneCatch(Pawn victim, DamageInfo dinfo)
        {
            ThingDef def = RZ_IFDefOf.RZ_PandemoniumThrone;
            if (def == null || !victim.Spawned || dinfo.Amount <= 0f || dinfo.Def == null || !dinfo.Def.harmsHealth || dinfo.Instigator == null) return false;
            List<Thing> here = victim.Map.thingGrid.ThingsListAtFast(victim.Position);
            for (int i = 0; i < here.Count; i++)
                if (here[i] is Building_PandemoniumThrone t && t.TryCatch(victim)) return true;
            return false;
        }

        // ───── Sloth ─────

        /// <summary>The Natsuki children: the holder's and an oni's. The first son is Rigel, the first daughter Spica.</summary>
        public static void OnBirth(Pawn baby)
        {
            if (baby == null || !RZMod.Settings.natsukiNames || baby.relations == null) return;
            Pawn mother = baby.GetMother(), father = baby.GetFather();
            Pawn holder = mother != null && RBDComponent.IsHolder(mother) ? mother : father != null && RBDComponent.IsHolder(father) ? father : null;
            Pawn other = holder == mother ? father : mother;
            if (holder == null || other == null || !Oni.Is(other)) return;
            string first = baby.gender == Gender.Female ? "Spica" : "Rigel";
            IEnumerable<Pawn> siblings = (holder.relations?.Children ?? Enumerable.Empty<Pawn>()).Where(s => s != baby);
            if (siblings.Any(s => s.Name is NameTriple n && n.First == first)) return;
            string last = holder.Name is NameTriple hn ? hn.Last : (holder.Name?.ToStringShort ?? "Natsuki");
            baby.Name = new NameTriple(first, first, last);
            Messages.Message("RZ_NatsukiBaby".Translate(baby.Named("BABY"), holder.Named("PAWN"), other.Named("ONI")), baby, MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>The holder married to an oni, both here: a quiet life, and with children, the Natsuki household.</summary>
        public static int FamilyStage(Pawn p)
        {
            Pawn spouse = p?.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Spouse);
            if (spouse == null || spouse.Dead || spouse.MapHeld != p.MapHeld || p.MapHeld == null) return -1;
            bool pair = (Oni.Is(spouse) && RBDComponent.IsHolder(p)) || (Oni.Is(p) && RBDComponent.IsHolder(spouse));
            if (!pair) return -1;
            bool kids = p.relations.Children.Any(c => !c.Dead && c.relations.DirectRelations.Any(r => r.def == PawnRelationDefOf.Parent && r.otherPawn == spouse));
            return kids ? 1 : 0;
        }
    }

    public class ThoughtWorker_NatsukiFamily : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            int s = IFRoutes.FamilyStage(p);
            return s < 0 ? ThoughtState.Inactive : ThoughtState.ActiveAtStage(s);
        }
    }

    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.ApplyBirthOutcome))]
    public static class Patch_NatsukiBirth
    {
        public static void Postfix(Thing __result)
        {
            try { IFRoutes.OnBirth(__result as Pawn); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Naming the Natsuki child failed: {e}", 0x52A77); }
        }
    }

    /// <summary>A contract with the Witch of Greed: severity is how practised the smile in the mirror has become.</summary>
    public class Hediff_GreedContract : HediffWithComps
    {
        public int lastTea = -999999, lastMove = -999999;

        public override bool ShouldRemove => false;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> b = base.GetGizmos();
            if (b != null) foreach (Gizmo g in b) yield return g;
            if (!pawn.Spawned || pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            int now = Find.TickManager.TicksGame;
            var tea = new Command_Action
            {
                defaultLabel = "RZ_DreamTea".Translate(),
                defaultDesc = "RZ_DreamTeaDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/UI/DreamTea", false) ?? BaseContent.BadTex,
                action = () => Tea(now),
            };
            if (now - lastTea < GenDate.TicksPerDay) tea.Disable("RZ_DreamTeaTomorrow".Translate());
            else if (pawn.Downed) tea.Disable();
            yield return tea;
            if (!RBDComponent.Enabled || !RBDComponent.IsHolder(pawn)) yield break;
            var move = new Command_Action
            {
                defaultLabel = "RZ_MoveSavePoint".Translate(),
                defaultDesc = "RZ_MoveSavePointDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("ReZero/UI/MoveSavePoint", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    lastMove = Find.TickManager.TicksGame;
                    Severity = Mathf.Min(1f, Severity + 0.06f);
                    RBDComponent.Instance?.WriteCheckpoint();
                    Messages.Message("RZ_SavePointMoved".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, false);
                },
            };
            if (now - lastMove < GenDate.TicksPerDay * 3) move.Disable("RZ_MoveSavePointWait".Translate(((GenDate.TicksPerDay * 3 - (now - lastMove)) / (float)GenDate.TicksPerHour).ToString("0")));
            yield return move;
        }

        private void Tea(int now)
        {
            lastTea = now;
            Severity = Mathf.Min(1f, Severity + 0.01f);
            if (RZ_EchidnaDefOf.RZ_TeaParty != null) pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EchidnaDefOf.RZ_TeaParty);
            if (RZ_IFDefOf.RZ_EchidnaAdvice != null)
            {
                Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_IFDefOf.RZ_EchidnaAdvice);
                if (old != null) pawn.health.RemoveHediff(old);
                pawn.health.AddHediff(RZ_IFDefOf.RZ_EchidnaAdvice);
            }
            Find.LetterStack.ReceiveLetter("RZ_DreamTeaLabel".Translate(), ("RZ_GreedAdvice_" + Rand.Range(0, 6)).Translate(pawn.Named("PAWN")), LetterDefOf.NeutralEvent, pawn);
            if (FxManager.On && pawn.Spawned) FxManager.Add(pawn.Map, new FxMist { at = pawn.DrawPos, radius = 1f, col = new Color(0.9f, 0.9f, 0.96f, 0.5f), glow = true, life = 2.5f });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastTea, "lastTea", -999999);
            Scribe_Values.Look(ref lastMove, "lastMove", -999999);
        }
    }

    /// <summary>The counters learned across loops against whoever killed them.</summary>
    public class Hediff_CounterForEverything : HediffWithComps
    {
        public override bool ShouldRemove => false;
        public override string LabelInBrackets => "RZ_CountersKnown".Translate(Mathf.RoundToInt(Severity)).ToString();

        public override string TipStringExtra
        {
            get
            {
                string b = base.TipStringExtra;
                Dictionary<string, int> c = RBDComponent.Instance?.counters;
                if (c == null || c.Count == 0) return b;
                var lines = new List<string>();
                foreach (var kv in c.OrderByDescending(x => x.Value).Take(8))
                {
                    string name = kv.Key.Substring(2);
                    string label = kv.Key.StartsWith("K:") ? DefDatabase<PawnKindDef>.GetNamedSilentFail(name)?.label : DefDatabase<FactionDef>.GetNamedSilentFail(name)?.label;
                    lines.Add("  " + (label ?? name) + " ×" + kv.Value);
                }
                return (b.NullOrEmpty() ? "" : b + "\n") + "RZ_CountersList".Translate() + "\n" + string.Join("\n", lines);
            }
        }
    }

    public class Building_PandemoniumThrone : Building
    {
        private int readyAt;

        public bool Ready => Find.TickManager.TicksGame >= readyAt;

        public bool TryCatch(Pawn victim)
        {
            if (!Ready) return false;
            readyAt = Find.TickManager.TicksGame + GenDate.TicksPerDay;
            if (FxManager.On) FxManager.Add(Map, new FxWaves { at = DrawPos, col = new Color(0.55f, 0.08f, 0.12f), radius = 3.5f, count = 3, shade = true });
            FxManager.Shake(0.6f);
            Messages.Message("RZ_ThroneCaught".Translate(victim.Named("PAWN")), victim, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        public override string GetInspectString()
        {
            string b = base.GetInspectString();
            string s = Ready ? "RZ_ThroneReady".Translate().ToString() : "RZ_ThroneSpent".Translate(((readyAt - Find.TickManager.TicksGame) / (float)GenDate.TicksPerHour).ToString("0")).ToString();
            return b.NullOrEmpty() ? s : b + "\n" + s;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref readyAt, "readyAt");
        }
    }
}
