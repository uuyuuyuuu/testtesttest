using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Factorless Authorities, and how they're inherited.
    //
    // An Authority is a door. A Witch Factor is one way through it, but not the only one: Al holds the Domain with no
    // factor behind it at all. Spend long enough close to someone who holds an Authority (share their blood, love
    // them, hang on their every word, or simply live beside them) and the door starts to open for you too. Not all
    // the way: half. And a half-open door passes on, more faintly, to the people close to you.
    //
    // Half-open isn't enough on its own. It takes a push: near death, or an emotion too big to hold. Then the door
    // gives, and what comes through is an Authority of your own, shaped by who you are and what your life has been
    // (what you're good at, what you love doing, what you've done and had done to you, and the sin you got it from).
    //
    // Sometimes it isn't an Authority that comes through, but the Witch Factor itself, choosing you. Echidna was
    // chosen by Greed like that, on the edge of death; it cost her the ability to love. It costs the same now.

    [DefOf]
    public static class RZ_FactorlessDefOf
    {
        public static HediffDef RZ_FactorlessAuthority;
        public static HediffDef RZ_HalfOpenDoor;
        public static HediffDef RZ_CostOfLove;
        public static HediffDef RZ_FL_Refusal, RZ_FL_Warded, RZ_FL_Stride, RZ_FL_Foresight, RZ_FL_Marked;
        static RZ_FactorlessDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_FactorlessDefOf));
    }

    public enum Archetype { Ruin, Ward, Mercy, Passage, Voice, Sight, Hunger }

    public enum Grade { Power, Speed, Range, Durability, Precision, Potential }

    public class DoorRecord : IExposable
    {
        public float open;
        public Pawn via;
        public string sin;
        public int lastRoll = -999999;
        public void ExposeData()
        {
            Scribe_Values.Look(ref open, "open");
            Scribe_References.Look(ref via, "via");
            Scribe_Values.Look(ref sin, "sin");
            Scribe_Values.Look(ref lastRoll, "lastRoll", -999999);
        }
    }

    public class Doors : GameComponent
    {
        public Dictionary<Pawn, DoorRecord> doors = new Dictionary<Pawn, DoorRecord>();
        private List<Pawn> k; private List<DoorRecord> v;
        private static TraitDef domainTrait;

        public Doors(Game g) { }
        public static Doors I => Current.Game?.GetComponent<Doors>();

        public static DoorRecord Of(Pawn p) => p != null && I != null && I.doors.TryGetValue(p, out DoorRecord r) ? r : null;

        // ───── who holds an Authority, and through what ─────

        public static string SourceSin(Pawn s)
        {
            if (s?.genes != null)
            {
                Gene_WitchFactor f = WitchFactorUtility.FactorsOf(s).FirstOrDefault();
                if (f?.Sin != null) return f.Sin.defName;
            }
            domainTrait ??= DefDatabase<TraitDef>.GetNamedSilentFail("RZ_Domain");
            if (domainTrait != null && s?.story?.traits?.HasTrait(domainTrait) == true) return "Domain";
            if (s?.health?.hediffSet?.GetFirstHediffOfDef(RZ_FactorlessDefOf.RZ_FactorlessAuthority) is Hediff_FactorlessAuthority a) return a.sin ?? "Factorless";
            return null;
        }

        public override void GameComponentTick()
        {
            if (!RZMod.Settings.factorless) return;
            int now = Find.TickManager.TicksGame;
            if (now % 2500 == 77) Accrue();
            if (now % 250 == 33) Awakenings(now);
        }

        /// <summary>An hour together: the door opens a little more for everyone close to an Authority.</summary>
        private void Accrue()
        {
            foreach (Map map in Find.Maps)
            {
                List<Pawn> all = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Dead).ToList();
                var sources = new List<(Pawn p, string sin, float w)>();
                foreach (Pawn p in all)
                {
                    string s = SourceSin(p);
                    if (s != null) sources.Add((p, s, 1f));
                    else if (doors.TryGetValue(p, out DoorRecord r) && r.open >= 0.6f) sources.Add((p, r.sin, 0.35f));   // a chain
                }
                if (sources.Count == 0) continue;
                foreach (Pawn p in all)
                {
                    if (p.Faction != Faction.OfPlayer && !p.IsPrisonerOfColony) continue;
                    if (SourceSin(p) != null) continue;
                    float best = 0f; Pawn bestVia = null; string bestSin = null; float total = 0f;
                    foreach (var (s, sin, w) in sources)
                    {
                        if (s == p) continue;
                        float r = 0.0002f;                                                     // time together
                        if (p.relations != null)
                        {
                            if (p.relations.FamilyByBlood.Contains(s)) r += 0.0015f;           // blood
                            if (p.relations.DirectRelations.Any(d => d.otherPawn == s && (d.def == PawnRelationDefOf.Lover || d.def == PawnRelationDefOf.Spouse || d.def == PawnRelationDefOf.Fiance || d.def == PawnRelationDefOf.Bond)))
                                r += 0.001f;                                                     // love, a bond, a contract
                            if (p.relations.OpinionOf(s) >= 60) r += 0.0007f;                  // influence
                        }
                        r *= w;
                        total += r;
                        if (r > best) { best = r; bestVia = s; bestSin = sin; }
                    }
                    if (total <= 0f) continue;
                    if (!doors.TryGetValue(p, out DoorRecord rec)) doors[p] = rec = new DoorRecord();
                    rec.open = Mathf.Min(1f, rec.open + total * RZMod.Settings.doorRate);
                    if (bestVia != null && (rec.via == null || best > 0.0008f)) { rec.via = bestVia; rec.sin = bestSin; }
                    Sync(p, rec);
                }
            }
        }

        /// <summary>The door shows once it's ajar.</summary>
        public static void Sync(Pawn p, DoorRecord rec)
        {
            if (RZ_FactorlessDefOf.RZ_HalfOpenDoor == null || p.health == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_FactorlessDefOf.RZ_HalfOpenDoor);
            if (p.health.hediffSet.HasHediff(RZ_FactorlessDefOf.RZ_FactorlessAuthority)) { if (h != null) p.health.RemoveHediff(h); return; }
            if (rec.open < 0.25f) return;
            if (h == null) h = p.health.AddHediff(RZ_FactorlessDefOf.RZ_HalfOpenDoor);
            h.Severity = rec.open;
        }

        /// <summary>A half-open door, and a push: near death, or something too big to feel.</summary>
        private void Awakenings(int now)
        {
            foreach (KeyValuePair<Pawn, DoorRecord> kv in doors.ToList())
            {
                Pawn p = kv.Key; DoorRecord r = kv.Value;
                if (p == null || p.Dead || !p.Spawned || r.open < 0.5f || now - r.lastRoll < GenDate.TicksPerDay * 2) continue;
                if (p.health.hediffSet.HasHediff(RZ_FactorlessDefOf.RZ_FactorlessAuthority)) continue;
                bool nearDeath = p.Downed && (p.health.summaryHealth.SummaryHealthPercent < 0.55f || p.health.hediffSet.BleedRateTotal > 0.3f);
                bool overwhelmed = p.InMentalState && p.MentalStateDef != null && p.MentalStateDef.IsExtreme;
                if (!nearDeath && !overwhelmed) continue;
                r.lastRoll = now;
                if (Rand.Chance(0.25f + r.open * 0.5f)) Awaken(p, r, nearDeath);
            }
        }

        public static void Awaken(Pawn p, DoorRecord r, bool nearDeath)
        {
            // Greed itself, choosing someone on the edge of death: at the price Echidna paid.
            if (nearDeath && r != null && r.open >= 0.9f && r.sin == "RZ_Greed" && Rand.Chance(0.3f))
            {
                SinDef greed = DefDatabase<SinDef>.GetNamedSilentFail("RZ_Greed");
                if (greed != null && !WitchFactorUtility.HasSin(p, greed) && WitchFactorUtility.ChooseVariant(p, greed) != null
                    && WitchFactorUtility.TryGrant(p, greed, null, out _, notify: false, chosen: true))
                {
                    CostOfLove(p);
                    Find.LetterStack.ReceiveLetter("RZ_ChosenByGreedLabel".Translate(), "RZ_ChosenByGreed".Translate(p.Named("PAWN")), LetterDefOf.ThreatSmall, p);
                    return;
                }
            }
            Hediff_FactorlessAuthority a = (Hediff_FactorlessAuthority)HediffMaker.MakeHediff(RZ_FactorlessDefOf.RZ_FactorlessAuthority, p);
            a.sin = r?.sin; a.via = r?.via; a.door = r?.open ?? 0.6f;
            p.health.AddHediff(a);
            Hediff door = p.health.hediffSet.GetFirstHediffOfDef(RZ_FactorlessDefOf.RZ_HalfOpenDoor);
            if (door != null) p.health.RemoveHediff(door);
            if (p.Spawned)
            {
                FxManager.Add(p.Map, new FxWaves { at = p.DrawPos, col = a.col, radius = 5f, count = 4, shade = true });
                FxManager.Add(p.Map, new FxSigil { at = FxAnchor.Of(p), col = a.col, radius = 1.6f, life = 2.5f });
                RZSfx.Play("Magic", p.Map, p.DrawPos);
            }
            Find.LetterStack.ReceiveLetter("RZ_AwakenedLabel".Translate(a.name), "RZ_Awakened".Translate(p.Named("PAWN"), a.name, a.SourceText(), nearDeath ? "RZ_AwakenNearDeath".Translate() : "RZ_AwakenEmotion".Translate()),
                LetterDefOf.PositiveEvent, p);
        }

        public static void CostOfLove(Pawn p)
        {
            if (p.relations != null)
                foreach (DirectPawnRelation r in p.relations.DirectRelations.Where(r => r.def == PawnRelationDefOf.Lover || r.def == PawnRelationDefOf.Fiance || r.def == PawnRelationDefOf.Spouse).ToList())
                    p.relations.RemoveDirectRelation(r);
            if (RZ_FactorlessDefOf.RZ_CostOfLove != null && !p.health.hediffSet.HasHediff(RZ_FactorlessDefOf.RZ_CostOfLove)) p.health.AddHediff(RZ_FactorlessDefOf.RZ_CostOfLove);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref doors, "doors", LookMode.Reference, LookMode.Deep, ref k, ref v);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { doors ??= new Dictionary<Pawn, DoorRecord>(); doors.RemoveAll(kv => kv.Key == null || kv.Value == null); }
        }
    }

    /// <summary>Whoever paid Echidna's price can't fall in love: nobody romances them, and they romance nobody.</summary>
    [HarmonyPatch(typeof(InteractionWorker_RomanceAttempt), nameof(InteractionWorker_RomanceAttempt.RandomSelectionWeight))]
    public static class Patch_CostOfLove
    {
        public static void Postfix(Pawn initiator, Pawn recipient, ref float __result)
        {
            HediffDef d = RZ_FactorlessDefOf.RZ_CostOfLove;
            if (d != null && __result > 0f && (initiator?.health?.hediffSet?.HasHediff(d) == true || recipient?.health?.hediffSet?.HasHediff(d) == true)) __result = 0f;
        }
    }

    // ───────────────────────── the Authority itself ─────────────────────────

    public class Hediff_FactorlessAuthority : HediffWithComps
    {
        public string name, sin;
        public Pawn via;
        public string viaName;
        public float door = 0.6f;
        public Color col = Color.white;
        public Archetype primary, secondary;
        public List<int> grades;            // 1 (E) to 5 (A), by Grade
        public List<string> techniques;     // AbilityDef names

        public override string LabelBase => name ?? base.LabelBase;

        public int G(Grade g) => grades != null && (int)g < grades.Count ? grades[(int)g] : 3;
        public float Mult(Grade g) => 0.6f + 0.2f * G(g);   // E 0.8 … A 1.6
        public static string Letter(int g) => "EDCBA".Substring(Mathf.Clamp(g, 1, 5) - 1, 1);

        public string SourceText()
        {
            string who = via?.LabelShort ?? viaName;
            string from = sin == "Domain" ? "RZ_FL_FromDomain".Translate().ToString()
                : sin == null || sin == "Factorless" ? "RZ_FL_FromNothing".Translate().ToString()
                : (DefDatabase<SinDef>.GetNamedSilentFail(sin)?.label ?? sin);
            return who.NullOrEmpty() ? "RZ_FL_Source".Translate(from).ToString() : "RZ_FL_SourceVia".Translate(from, who).ToString();
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            if (techniques == null) Compose();
            viaName ??= via?.LabelShort;
            Grant();
        }

        public void Grant()
        {
            if (pawn.abilities == null || techniques == null) return;
            foreach (string t in techniques)
            {
                AbilityDef d = DefDatabase<AbilityDef>.GetNamedSilentFail(t);
                if (d != null && pawn.abilities.GetAbility(d) == null) pawn.abilities.GainAbility(d);
            }
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.abilities == null || techniques == null) return;
            foreach (string t in techniques)
            {
                AbilityDef d = DefDatabase<AbilityDef>.GetNamedSilentFail(t);
                if (d != null) pawn.abilities.RemoveAbility(d);
            }
        }

        /// <summary>Read the person's life, the way a Gospel would, and write the Authority it gives them.</summary>
        public void Compose()
        {
            var pts = new Dictionary<Archetype, float>();
            foreach (Archetype a in System.Enum.GetValues(typeof(Archetype))) pts[a] = Rand.Range(0f, 4f);
            float Sk(SkillDef d)
            {
                SkillRecord s = pawn.skills?.GetSkill(d);
                if (s == null || s.TotallyDisabled) return 0f;
                return s.Level * (s.passion == Passion.Major ? 1.5f : s.passion == Passion.Minor ? 1.2f : 1f);
            }
            bool T(string def, int deg = 0)
            {
                TraitDef td = DefDatabase<TraitDef>.GetNamedSilentFail(def);
                return td != null && pawn.story?.traits?.HasTrait(td) == true && (deg == 0 || pawn.story.traits.DegreeOfTrait(td) == deg);
            }
            float kills = pawn.records?.GetValue(RecordDefOf.KillsHumanlikes) ?? 0f;
            float hurt = pawn.records?.GetValue(RecordDefOf.DamageTaken) ?? 0f;
            float mood = pawn.needs?.mood?.CurLevelPercentage ?? 0.5f;
            pts[Archetype.Ruin] += Sk(SkillDefOf.Melee) + Sk(SkillDefOf.Shooting) * 0.6f + Mathf.Min(kills, 40f) / 3f + (T("Bloodlust") ? 8 : 0) + (T("Psychopath") ? 5 : 0);
            pts[Archetype.Ward] += Sk(SkillDefOf.Construction) + Mathf.Min(hurt, 1500f) / 120f + (T("Tough") ? 8 : 0) + (T("Nerves", 2) ? 6 : 0);
            pts[Archetype.Mercy] += Sk(SkillDefOf.Medicine) * 1.4f + (T("Kind") ? 8 : 0);
            pts[Archetype.Passage] += Sk(SkillDefOf.Animals) * 0.8f + Sk(SkillDefOf.Plants) * 0.4f + (T("SpeedOffset", 1) ? 6 : 0) + (T("SpeedOffset", 2) ? 10 : 0);
            pts[Archetype.Voice] += Sk(SkillDefOf.Social) * 1.4f + (T("Beauty", 1) || T("Beauty", 2) ? 4 : 0);
            pts[Archetype.Sight] += Sk(SkillDefOf.Intellectual) * 1.3f + Sk(SkillDefOf.Shooting) * 0.4f + (T("TooSmart") ? 6 : 0);
            pts[Archetype.Hunger] += (T("Greedy") ? 8 : 0) + (T("Jealous") ? 8 : 0) + (T("Gourmand") ? 5 : 0) + (mood < 0.35f ? 6 : 0) + Sk(SkillDefOf.Cooking) * 0.5f;
            // The sin it came from leans it one way.
            switch (sin)
            {
                case "RZ_Wrath": pts[Archetype.Mercy] += 8; pts[Archetype.Ruin] += 4; break;
                case "RZ_Greed": pts[Archetype.Ward] += 10; break;
                case "RZ_Gluttony": pts[Archetype.Hunger] += 10; break;
                case "RZ_Sloth": pts[Archetype.Passage] += 6; pts[Archetype.Voice] += 4; break;
                case "RZ_Lust": pts[Archetype.Voice] += 10; break;
                case "RZ_Pride": pts[Archetype.Ruin] += 8; break;
                case "RZ_Envy": pts[Archetype.Ward] += 5; pts[Archetype.Hunger] += 5; break;
                case "RZ_Melancholy": pts[Archetype.Passage] += 8; pts[Archetype.Ruin] += 3; break;
                case "RZ_Vainglory": pts[Archetype.Sight] += 6; pts[Archetype.Voice] += 4; break;
                case "Domain": pts[Archetype.Ward] += 5; pts[Archetype.Sight] += 5; break;
            }
            List<Archetype> order = pts.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToList();
            primary = order[0]; secondary = order[1];
            techniques = new List<string>();
            foreach (string t in FactorlessCatalog.Pool(primary).InRandomOrder().Take(2)) techniques.Add(t);
            techniques.Add(FactorlessCatalog.Pool(secondary).RandomElement());

            // Grades, the way a Stand's would be read.
            float age = pawn.ageTracker?.AgeBiologicalYearsFloat ?? 30f;
            int Gr(float x) => Mathf.Clamp(Mathf.RoundToInt(x + Rand.Range(-0.6f, 0.6f)), 1, 5);
            grades = new List<int>
            {
                Gr(1.5f + pts[Archetype.Ruin] / 9f),
                Gr(1.5f + pts[Archetype.Passage] / 8f + Sk(SkillDefOf.Melee) / 20f),
                Gr(1.5f + pts[Archetype.Sight] / 9f + pts[Archetype.Voice] / 18f),
                Gr(1.5f + pts[Archetype.Ward] / 9f),
                Gr(1.5f + (Sk(SkillDefOf.Shooting) + Sk(SkillDefOf.Intellectual) + Sk(SkillDefOf.Crafting)) / 18f),
                Gr(1f + door * 2.5f + (age < 25f ? 1.5f : age < 40f ? 0.5f : 0f)),
            };
            name = "RZ_FL_Name".Translate(FactorlessCatalog.Nouns(primary).RandomElement()).ToString();
            SinDef sd = sin != null ? DefDatabase<SinDef>.GetNamedSilentFail(sin) : null;
            col = pawn.story?.favoriteColor != null ? pawn.story.favoriteColor.color : sd?.color ?? FactorlessCatalog.Colour(primary);
        }

        public override string TipStringExtra
        {
            get
            {
                var sb = new System.Text.StringBuilder(base.TipStringExtra);
                sb.AppendLine(SourceText());
                if (grades != null)
                    sb.AppendLine(string.Join("  ", System.Enum.GetValues(typeof(Grade)).Cast<Grade>().Select(g => ("RZ_FL_Grade_" + g).Translate() + " " + Letter(G(g)))));
                return sb.ToString().TrimEndNewlines();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref name, "name");
            Scribe_Values.Look(ref sin, "sin");
            Scribe_References.Look(ref via, "via");
            Scribe_Values.Look(ref viaName, "viaName");
            Scribe_Values.Look(ref door, "door", 0.6f);
            Scribe_Values.Look(ref col, "col", Color.white);
            Scribe_Values.Look(ref primary, "primary");
            Scribe_Values.Look(ref secondary, "secondary");
            Scribe_Collections.Look(ref grades, "grades", LookMode.Value);
            Scribe_Collections.Look(ref techniques, "techniques", LookMode.Value);
        }
    }

    public static class FactorlessCatalog
    {
        public static IEnumerable<string> Pool(Archetype a)
        {
            switch (a)
            {
                case Archetype.Ruin: return new[] { "RZ_FL_Sever", "RZ_FL_Crush", "RZ_FL_Unmake" };
                case Archetype.Ward: return new[] { "RZ_FL_Refuse", "RZ_FL_Bulwark", "RZ_FL_Stillness" };
                case Archetype.Mercy: return new[] { "RZ_FL_Tend", "RZ_FL_Return", "RZ_FL_Share" };
                case Archetype.Passage: return new[] { "RZ_FL_Step", "RZ_FL_Stride", "RZ_FL_Pull" };
                case Archetype.Voice: return new[] { "RZ_FL_Command", "RZ_FL_Rally", "RZ_FL_Hush" };
                case Archetype.Sight: return new[] { "RZ_FL_Foresight", "RZ_FL_Mark", "RZ_FL_Glimpse" };
                default: return new[] { "RZ_FL_Drain", "RZ_FL_Take", "RZ_FL_Famine" };
            }
        }

        public static string[] Nouns(Archetype a)
        {
            switch (a)
            {
                case Archetype.Ruin: return new[] { "Severance", "Ruin", "Shattering", "Breaking" };
                case Archetype.Ward: return new[] { "Refusal", "the Bulwark", "Stillness", "Keeping" };
                case Archetype.Mercy: return new[] { "Mercy", "Return", "Tending", "Mending" };
                case Archetype.Passage: return new[] { "Passage", "Wayfaring", "Crossing", "the Stride" };
                case Archetype.Voice: return new[] { "Command", "the Voice", "Accord", "Heralding" };
                case Archetype.Sight: return new[] { "Foresight", "Witness", "Watching", "the Glimpse" };
                default: return new[] { "Hunger", "Taking", "Debt", "Craving" };
            }
        }

        public static Color Colour(Archetype a)
        {
            switch (a)
            {
                case Archetype.Ruin: return new Color(0.85f, 0.25f, 0.2f);
                case Archetype.Ward: return new Color(0.75f, 0.7f, 0.55f);
                case Archetype.Mercy: return new Color(0.6f, 0.95f, 0.6f);
                case Archetype.Passage: return new Color(0.55f, 0.8f, 1f);
                case Archetype.Voice: return new Color(1f, 0.75f, 0.35f);
                case Archetype.Sight: return new Color(0.75f, 0.6f, 1f);
                default: return new Color(0.55f, 0.15f, 0.3f);
            }
        }
    }

    // ───────────────────────── techniques ─────────────────────────

    public class CompProperties_Factorless : CompProperties_AbilityEffect
    {
        public string tech;
        public float radius = 5.9f;
        public CompProperties_Factorless() => compClass = typeof(CompAbilityEffect_Factorless);
    }

    public class CompAbilityEffect_Factorless : CompAbilityEffect
    {
        public new CompProperties_Factorless Props => (CompProperties_Factorless)props;
        private Hediff_FactorlessAuthority A => parent.pawn.health.hediffSet.GetFirstHediffOfDef(RZ_FactorlessDefOf.RZ_FactorlessAuthority) as Hediff_FactorlessAuthority;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            switch (Props.tech)
            {
                case "Bulwark": case "Stillness": case "Return": case "Rally": case "Hush":
                    GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius * (A?.Mult(Grade.Range) ?? 1f)); break;
            }
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            switch (Props.tech)
            {
                case "Crush": case "Tend": case "Share": case "Pull": case "Command": case "Mark": case "Drain": case "Take": case "Famine":
                    if (target.Pawn == null || target.Pawn.Dead) return false; break;
                case "Unmake": if (target.Thing == null || !target.Thing.def.useHitPoints || target.Thing is Pawn) return false; break;
                case "Step": if (!target.Cell.InBounds(parent.pawn.Map) || !target.Cell.Standable(parent.pawn.Map)) return false; break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Hediff_FactorlessAuthority a = A;
            float pow = a?.Mult(Grade.Power) ?? 1f, rng = a?.Mult(Grade.Range) ?? 1f, dur = a?.Mult(Grade.Durability) ?? 1f, spd = a?.Mult(Grade.Speed) ?? 1f, prec = a?.Mult(Grade.Precision) ?? 1f;
            Color col = a?.col ?? Color.white;
            Pawn tp = target.Pawn;
            float r = Props.radius * rng;
            IEnumerable<Pawn> Near(bool hostile) => GenRadial.RadialDistinctThingsAround(c.Position, map, r, true).OfType<Pawn>().Where(p => p != c && !p.Dead && p.HostileTo(c) == hostile).ToList();
            void Hit(Pawn p, DamageDef d, float amt, float pen = 0.3f) => p.TakeDamage(new DamageInfo(d, amt, pen, -1f, c));
            void Buff(Pawn p, HediffDef h, float seconds)
            {
                if (h == null) return;
                Hediff x = p.health.hediffSet.GetFirstHediffOfDef(h) ?? p.health.AddHediff(h);
                HediffComp_Disappears dis = x.TryGetComp<HediffComp_Disappears>();
                if (dis != null) dis.ticksToDisappear = Mathf.RoundToInt(seconds * 60f);
            }
            switch (Props.tech)
            {
                // Ruin
                case "Sever":
                {
                    Vector3 dir = (target.Cell - c.Position).ToVector3(); dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) break;
                    dir.Normalize();
                    var hit = new HashSet<Pawn>();
                    for (float s = 1f; s <= 9f * rng; s += 0.5f)
                    {
                        IntVec3 cell = (c.Position.ToVector3Shifted() + dir * s).ToIntVec3();
                        if (!cell.InBounds(map)) break;
                        if (cell.GetFirstPawn(map) is Pawn p && p != c && p.HostileTo(c) && hit.Add(p)) Hit(p, DamageDefOf.Cut, 16f * pow, 0.5f);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = c.DrawPos + dir * 9f * rng, col = col, width = 0.25f, life = 0.4f, impact = false });
                    break;
                }
                case "Crush": Hit(tp, DamageDefOf.Blunt, 24f * pow, 0.4f); tp.stances?.stunner?.StunFor(Mathf.RoundToInt(60 * dur), c, false); Burst(map, tp.DrawPos, col, 0.9f); break;
                case "Unmake":
                    target.Thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 150f * pow, 1f, -1f, c));
                    Burst(map, target.Thing.DrawPos, col, 1.2f); break;
                // Ward
                case "Refuse": Buff(c, RZ_FactorlessDefOf.RZ_FL_Refusal, 10f * dur); Ring(map, c.DrawPos, col, 1.5f); break;
                case "Bulwark": foreach (Pawn p in Near(false).Append(c)) Buff(p, RZ_FactorlessDefOf.RZ_FL_Warded, 15f * dur); Ring(map, c.DrawPos, col, r); break;
                case "Stillness": foreach (Pawn p in Near(true)) p.stances?.stunner?.StunFor(Mathf.RoundToInt(120 * dur), c, false); Ring(map, c.DrawPos, col, r); break;
                // Mercy
                case "Tend": WrathUtility.Mend(tp, 30f * pow, 0); Burst(map, tp.DrawPos, col, 0.7f); break;
                case "Return": foreach (Pawn p in Near(false).Append(c)) WrathUtility.Mend(p, 12f * pow, 0); Ring(map, c.DrawPos, col, r); break;
                case "Share":
                    WrathUtility.Mend(tp, 70f * pow, 1);
                    c.health.AddHediff(HediffDefOf.BloodLoss).Severity = 0.2f;
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = c.DrawPos, to = tp.DrawPos, col = col, width = 0.2f, life = 0.6f, impact = false });
                    break;
                // Passage
                case "Step":
                    Burst(map, c.DrawPos, col, 0.6f);
                    c.Position = target.Cell; c.Notify_Teleported(false, true);
                    Burst(map, c.DrawPos, col, 0.6f); break;
                case "Stride": Buff(c, RZ_FactorlessDefOf.RZ_FL_Stride, 12f * spd); Ring(map, c.DrawPos, col, 1.5f); break;
                case "Pull":
                {
                    IntVec3 to = CellFinder.StandableCellNear(c.Position, map, 1.9f, x => x != c.Position && x.GetFirstPawn(map) == null);
                    if (to.IsValid) { Burst(map, tp.DrawPos, col, 0.5f); tp.Position = to; tp.Notify_Teleported(true, false); }
                    if (tp.HostileTo(c)) tp.stances?.stunner?.StunFor(Mathf.RoundToInt(45 * dur), c, false);
                    break;
                }
                // Voice
                case "Command":
                    if (tp.HostileTo(c) && tp.RaceProps.Humanlike) tp.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.PanicFlee, null, true);
                    else tp.stances?.stunner?.StunFor(Mathf.RoundToInt(90 * pow), c, false);
                    Ring(map, tp.DrawPos, col, 1.2f); break;
                case "Rally":
                    foreach (Pawn p in Near(false).Append(c))
                    {
                        if (p.InMentalState && !p.MentalStateDef.IsExtreme) p.MentalState.RecoverFromState();
                        if (p.needs?.mood != null) p.needs.mood.CurLevel = Mathf.Min(1f, p.needs.mood.CurLevel + 0.1f * pow);
                        if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Min(1f, p.needs.rest.CurLevel + 0.15f);
                    }
                    Ring(map, c.DrawPos, col, r); break;
                case "Hush": foreach (Pawn p in Near(true)) { p.stances?.stunner?.StunFor(Mathf.RoundToInt(70 * pow), c, false); p.jobs?.EndCurrentJob(Verse.AI.JobCondition.InterruptForced); } Ring(map, c.DrawPos, col, r); break;
                // Sight
                case "Foresight": Buff(c, RZ_FactorlessDefOf.RZ_FL_Foresight, 15f * prec); Ring(map, c.DrawPos, col, 1.5f); break;
                case "Mark": Buff(tp, RZ_FactorlessDefOf.RZ_FL_Marked, 20f * prec); Burst(map, tp.DrawPos, col, 0.5f); break;
                case "Glimpse":
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(target.Cell, Mathf.Min(14f * rng, 30f), true)) if (cell.InBounds(map)) map.fogGrid.Unfog(cell);
                    Ring(map, target.Cell.ToVector3Shifted(), col, 6f); break;
                // Hunger
                case "Drain":
                {
                    float amt = 12f * pow;
                    Hit(tp, DamageDefOf.Bite, amt, 0.6f);
                    WrathUtility.Mend(c, amt, 0);
                    if (FxManager.On) FxManager.Add(map, new FxBeam { from = tp.DrawPos, to = c.DrawPos, col = col, width = 0.18f, life = 0.5f, impact = false });
                    break;
                }
                case "Take":
                {
                    ThingWithComps eq = tp.equipment?.Primary;
                    if (eq != null && tp.equipment.TryDropEquipment(eq, out ThingWithComps dropped, tp.Position, false))
                    {
                        dropped.DeSpawn();
                        GenPlace.TryPlaceThing(dropped, c.Position, map, ThingPlaceMode.Near);
                        MoteMaker.ThrowText(c.DrawPos, map, "RZ_FL_Took".Translate(dropped.LabelShort), col, 2.5f);
                    }
                    break;
                }
                case "Famine":
                    if (tp.needs?.food != null) tp.needs.food.CurLevel = 0f;
                    if (c.needs?.food != null) c.needs.food.CurLevel = c.needs.food.MaxLevel;
                    Burst(map, tp.DrawPos, col, 0.6f); break;
            }
        }

        private static void Burst(Map map, Vector3 at, Color col, float r) { if (FxManager.On) FxManager.Add(map, new FxBurst { at = at, col = col, radius = r, sparks = 8 }); }
        private static void Ring(Map map, Vector3 at, Color col, float r) { if (FxManager.On) FxManager.Add(map, new FxWaves { at = at, col = col, radius = r, count = 2 }); }
    }

    // ───────────────────────── reading it: a page of a Gospel ─────────────────────────

    public static class FactorlessGizmos
    {
        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!(p.health?.hediffSet?.GetFirstHediffOfDef(RZ_FactorlessDefOf.RZ_FactorlessAuthority) is Hediff_FactorlessAuthority a)) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_FL_Read".Translate(),
                defaultDesc = "RZ_FL_ReadDesc".Translate(p.Named("PAWN"), a.name),
                icon = ContentFinder<Texture2D>.Get("ReZero/UI/GospelLeaf", false) ?? BaseContent.BadTex,
                action = () => Find.WindowStack.Add(new Window_AuthorityPage(p, a)),
            };
        }
    }

    /// <summary>
    /// The Authority written out like a leaf torn from a Gospel: yellowed paper, ink, a hand-drawn star of six grades,
    /// and the techniques underneath as if they were prophecies.
    /// </summary>
    [StaticConstructorOnStartup]
    public class Window_AuthorityPage : Window
    {
        private readonly Pawn pawn;
        private readonly Hediff_FactorlessAuthority a;
        private static readonly Texture2D Paper = ContentFinder<Texture2D>.Get("ReZero/UI/GospelPage", false);
        private static readonly Color Ink = new Color(0.17f, 0.11f, 0.07f), Faded = new Color(0.36f, 0.27f, 0.18f, 0.8f);

        public Window_AuthorityPage(Pawn p, Hediff_FactorlessAuthority a)
        {
            pawn = p; this.a = a;
            doCloseX = true; closeOnClickedOutside = true; absorbInputAroundWindow = true; drawShadow = true;
            doWindowBackground = false;
        }

        public override Vector2 InitialSize => new Vector2(520f, 680f);

        public override void DoWindowContents(Rect inRect)
        {
            Rect page = inRect.ExpandedBy(18f);
            if (Paper != null) GUI.DrawTexture(page, Paper, ScaleMode.StretchToFill);
            else Widgets.DrawBoxSolid(page, new Color(0.86f, 0.79f, 0.62f));
            Rect r = inRect.ContractedBy(30f);
            Color old = GUI.color;
            GUI.color = Ink;
            Text.Anchor = TextAnchor.UpperCenter;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(r.x, r.y, r.width, 34f), a.name);
            Text.Font = GameFont.Small;
            GUI.color = Faded;
            Widgets.Label(new Rect(r.x, r.y + 34f, r.width, 44f), pawn.LabelShortCap + " — " + a.SourceText());
            GUI.color = Ink;
            // The six-pointed star of grades.
            Vector2 c = new Vector2(r.center.x, r.y + 190f);
            float R = 92f;
            Grade[] gs = (Grade[])System.Enum.GetValues(typeof(Grade));
            Vector2 P(int i, float f) { float ang = -90f + i * 60f; return c + new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * R * f; }
            for (int ring = 1; ring <= 5; ring++)
                for (int i = 0; i < 6; i++) Widgets.DrawLine(P(i, ring / 5f), P((i + 1) % 6, ring / 5f), ring == 5 ? Ink : Faded, ring == 5 ? 2f : 1f);
            for (int i = 0; i < 6; i++) Widgets.DrawLine(c, P(i, 1f), Faded, 1f);
            Color fill = new Color(a.col.r * 0.7f, a.col.g * 0.5f, a.col.b * 0.4f, 1f);
            for (int i = 0; i < 6; i++) Widgets.DrawLine(P(i, a.G(gs[i]) / 5f), P((i + 1) % 6, a.G(gs[(i + 1) % 6]) / 5f), fill, 3f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 q = P(i, 1.28f);
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Ink;
                Widgets.Label(new Rect(q.x - 60f, q.y - 20f, 120f, 22f), ("RZ_FL_Grade_" + gs[i]).Translate());
                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(q.x - 30f, q.y - 1f, 60f, 26f), Hediff_FactorlessAuthority.Letter(a.G(gs[i])));
                Text.Font = GameFont.Small;
            }
            // The techniques, written underneath like prophecies.
            float y = r.y + 330f;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.DrawLineHorizontal(r.x + 40f, y - 8f, r.width - 80f, Faded);
            if (a.techniques != null)
                foreach (string t in a.techniques)
                {
                    AbilityDef d = DefDatabase<AbilityDef>.GetNamedSilentFail(t);
                    if (d == null) continue;
                    GUI.color = Ink;
                    Text.Font = GameFont.Medium;
                    Widgets.Label(new Rect(r.x, y, r.width, 28f), "❖ " + d.LabelCap);
                    Text.Font = GameFont.Small;
                    GUI.color = Faded;
                    float h = Text.CalcHeight(d.description, r.width - 16f);
                    Widgets.Label(new Rect(r.x + 16f, y + 28f, r.width - 16f, h), d.description);
                    y += 34f + h;
                }
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = old;
        }
    }
}
