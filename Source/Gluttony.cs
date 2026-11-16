using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    [DefOf]
    public static class RZ_GluttonyDefOf
    {
        public static HediffDef RZ_NameEaten;
        public static HediffDef RZ_MemoryEaten;
        public static HediffDef RZ_Hollowed;
        public static HediffDef RZ_FalseNameSickness;
        public static HediffDef RZ_Overwritten;
        public static HediffDef RZ_LunarEclipse;
        public static HediffDef RZ_SolarEclipse;
        public static HediffDef RZ_IdentityStrain;
        public static HediffDef RZ_Feat_CarnivorousBeast;
        public static HediffDef RZ_Feat_Precision;
        public static HediffDef RZ_Feat_Gospel;
        public static HediffDef RZ_BeastVigor;
        public static AbilityDef RZ_Feat_Warp;
        public static AbilityDef RZ_Feat_UltimatePalm;
        public static ThoughtDef RZ_SharedTable;
        public static ThoughtDef RZ_SharedTableSocial;
        public static DamageDef RZ_UltimatePalm;
        public static ThoughtDef RZ_FavouriteMeal;
        static RZ_GluttonyDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_GluttonyDefOf));
    }

    // ───────────────────────── Stored memories ─────────────────────────

    /// <summary>One devoured person (or beast), as remembered by Gluttony. Shared by every Gluttony bearer.</summary>
    public class StoredMemory : IExposable
    {
        public int id;
        public int sourceId;
        public string name = "";
        public Name fullName;
        public Gender gender;
        public bool hasName, hasMemories, humanlike = true;
        public float potency = 1f, distinction;
        public string eatenBy = "";
        public int tickEaten;

        // Digestion: until a part is fully digested, spitting it out or the eater's death gives it back.
        // 1 = digested (also the default for older saves and for corpse meals, which have no one to give back to).
        public Pawn victim;
        public Pawn eater;
        public float nameDigestion = 1f;
        public float memoryDigestion = 1f;

        public bool NameUndigested => hasName && nameDigestion < 1f;
        public bool MemoryUndigested => hasMemories && memoryDigestion < 1f;
        public bool VictimRestorable => victim != null && !victim.Dead && !victim.Discarded;

        public List<SkillDef> skills = new List<SkillDef>();
        public List<int> levels = new List<int>();
        public List<Passion> passions = new List<Passion>();
        public List<TraitDef> traits = new List<TraitDef>();
        public List<int> traitDegrees = new List<int>();
        // Who the victim loved, and how much: their feelings came with the memories.
        public List<Pawn> loved = new List<Pawn>();
        public List<int> lovedOpinion = new List<int>();
        public BackstoryDef childhood, adulthood;

        // appearance (Solar Eclipse)
        public HairDef hair;
        public Color hairColor = Color.white;
        public HeadTypeDef head;
        public BodyTypeDef body;
        public Color skin = Color.white;
        public BeardDef beard;

        // feats absorbed from this person
        public List<AbilityDef> featAbilities = new List<AbilityDef>();
        public List<HediffDef> featHediffs = new List<HediffDef>();

        // what their Gate knew (borrowed by an Eclipse)
        public List<ManaElement> gateElements = new List<ManaElement>();
        public List<float> gatePractice = new List<float>();
        public int gateAptitude;

        public int EffectiveLevel(int i) => Mathf.Clamp(Mathf.RoundToInt(levels[i] * potency), 0, 20);

        public IEnumerable<string> Highlights()
        {
            for (int i = 0; i < skills.Count; i++)
                if (EffectiveLevel(i) >= 8) yield return $"{skills[i].skillLabel.CapitalizeFirst()} {EffectiveLevel(i)}";
        }

        public string FeatsLabel => string.Join(", ", featAbilities.Select(a => a.label).Concat(featHediffs.Select(h => h.label)));

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id");
            Scribe_Values.Look(ref sourceId, "sourceId");
            Scribe_Values.Look(ref name, "name");
            Scribe_Deep.Look(ref fullName, "fullName");
            Scribe_Values.Look(ref gender, "gender");
            Scribe_Values.Look(ref hasName, "hasName");
            Scribe_Values.Look(ref hasMemories, "hasMemories");
            Scribe_Values.Look(ref humanlike, "humanlike", true);
            Scribe_Values.Look(ref potency, "potency", 1f);
            Scribe_Values.Look(ref distinction, "distinction");
            Scribe_Values.Look(ref eatenBy, "eatenBy");
            Scribe_Values.Look(ref tickEaten, "tickEaten");
            Scribe_References.Look(ref victim, "victim", true);
            Scribe_References.Look(ref eater, "eater", true);
            Scribe_Values.Look(ref nameDigestion, "nameDigestion", 1f);
            Scribe_Values.Look(ref memoryDigestion, "memoryDigestion", 1f);
            Scribe_Collections.Look(ref skills, "skills", LookMode.Def);
            Scribe_Collections.Look(ref levels, "levels", LookMode.Value);
            Scribe_Collections.Look(ref passions, "passions", LookMode.Value);
            Scribe_Collections.Look(ref traits, "traits", LookMode.Def);
            Scribe_Collections.Look(ref traitDegrees, "traitDegrees", LookMode.Value);
            Scribe_Collections.Look(ref loved, "loved", LookMode.Reference);
            Scribe_Collections.Look(ref lovedOpinion, "lovedOpinion", LookMode.Value);
            Scribe_Defs.Look(ref childhood, "childhood");
            Scribe_Defs.Look(ref adulthood, "adulthood");
            Scribe_Defs.Look(ref hair, "hair");
            Scribe_Values.Look(ref hairColor, "hairColor", Color.white);
            Scribe_Defs.Look(ref head, "head");
            Scribe_Defs.Look(ref body, "body");
            Scribe_Values.Look(ref skin, "skin", Color.white);
            Scribe_Defs.Look(ref beard, "beard");
            Scribe_Collections.Look(ref featAbilities, "featAbilities", LookMode.Def);
            Scribe_Collections.Look(ref featHediffs, "featHediffs", LookMode.Def);
            Scribe_Collections.Look(ref gateElements, "gateElements", LookMode.Value);
            Scribe_Collections.Look(ref gatePractice, "gatePractice", LookMode.Value);
            Scribe_Values.Look(ref gateAptitude, "gateAptitude");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                gateElements ??= new List<ManaElement>(); gatePractice ??= new List<float>();
                if (gatePractice.Count != gateElements.Count) { gateElements.Clear(); gatePractice.Clear(); }
                skills ??= new List<SkillDef>(); levels ??= new List<int>(); passions ??= new List<Passion>();
                traits ??= new List<TraitDef>(); traitDegrees ??= new List<int>();
                loved ??= new List<Pawn>(); lovedOpinion ??= new List<int>();
                for (int i = Mathf.Min(loved.Count, lovedOpinion.Count) - 1; i >= 0; i--) if (loved[i] == null) { loved.RemoveAt(i); lovedOpinion.RemoveAt(i); }
                while (lovedOpinion.Count > loved.Count) lovedOpinion.RemoveAt(lovedOpinion.Count - 1);
                featAbilities ??= new List<AbilityDef>(); featHediffs ??= new List<HediffDef>();
                // Drop entries whose defs vanished (mod removed).
                for (int i = skills.Count - 1; i >= 0; i--)
                    if (skills[i] == null) { skills.RemoveAt(i); levels.RemoveAt(i); passions.RemoveAt(i); }
                for (int i = traits.Count - 1; i >= 0; i--)
                    if (traits[i] == null) { traits.RemoveAt(i); traitDegrees.RemoveAt(i); }
                featAbilities.RemoveAll(a => a == null);
                featHediffs.RemoveAll(h => h == null);
            }
        }
    }

    public class EclipseLoadout : IExposable
    {
        public Pawn pawn;
        public List<int> lunar = new List<int>();
        public int solar = -1;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Collections.Look(ref lunar, "lunar", LookMode.Value);
            Scribe_Values.Look(ref solar, "solar", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) lunar ??= new List<int>();
        }
    }

    /// <summary>The shared Memory Library, eclipse loadouts, and true-name knowledge.</summary>
    public class GluttonyComponent : GameComponent
    {
        public static GluttonyComponent Instance => Current.Game?.GetComponent<GluttonyComponent>();

        public List<StoredMemory> library = new List<StoredMemory>();
        public List<EclipseLoadout> loadouts = new List<EclipseLoadout>();
        public HashSet<int> revealedNames = new HashSet<int>();
        public Dictionary<int, int> prisonerTicks = new Dictionary<int, int>();
        private int nextId = 1;

        public GluttonyComponent(Game game) { }

        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(() =>
        {
            // Saves from before "hollowed" existed: re-check everyone whose name was eaten.
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                if (p.health?.hediffSet != null && p.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten)) GluttonyUtility.UpdateHollow(p);
        });

        public StoredMemory Get(int id) => library.FirstOrDefault(m => m.id == id);

        public EclipseLoadout LoadoutFor(Pawn p)
        {
            EclipseLoadout l = loadouts.FirstOrDefault(x => x.pawn == p);
            if (l == null) { l = new EclipseLoadout { pawn = p }; loadouts.Add(l); }
            return l;
        }

        public StoredMemory Upsert(Pawn victim)
        {
            StoredMemory m = library.FirstOrDefault(x => x.sourceId == victim.thingIDNumber);
            if (m == null) { m = new StoredMemory { id = nextId++, sourceId = victim.thingIDNumber }; library.Add(m); }
            return m;
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 == 31) Digest(250);
            // Prisoners eventually give up their true names.
            if (Find.TickManager.TicksGame % 2500 != 77) return;
            foreach (Map map in Find.Maps)
                foreach (Pawn p in map.mapPawns.PrisonersOfColonySpawned)
                {
                    if (!TrueNames.HasAlias(p)) continue;
                    prisonerTicks.TryGetValue(p.thingIDNumber, out int t);
                    t += 2500;
                    prisonerTicks[p.thingIDNumber] = t;
                    if (t >= RZMod.Settings.daysToConfessName * GenDate.TicksPerDay) TrueNames.Reveal(p, quiet: false);
                }
        }

        private void Digest(int ticks)
        {
            float step = ticks / (Mathf.Max(0.5f, RZMod.Settings.digestHours) * GenDate.TicksPerHour);
            foreach (StoredMemory m in library)
            {
                bool was = m.NameUndigested || m.MemoryUndigested;
                if (m.NameUndigested) m.nameDigestion = Mathf.Min(1f, m.nameDigestion + step);
                if (m.MemoryUndigested) m.memoryDigestion = Mathf.Min(1f, m.memoryDigestion + step);
                if (was && !m.NameUndigested && !m.MemoryUndigested && m.eater != null && m.eater.Faction == Faction.OfPlayerSilentFail)
                    Messages.Message("RZ_Digested".Translate(m.eater.Named("EATER"), m.name), m.eater, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        public void Forget(StoredMemory m)
        {
            library.Remove(m);
            foreach (EclipseLoadout l in loadouts)
            {
                l.lunar.Remove(m.id);
                if (l.solar == m.id) l.solar = -1;
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref library, "library", LookMode.Deep);
            Scribe_Collections.Look(ref loadouts, "loadouts", LookMode.Deep);
            Scribe_Collections.Look(ref revealedNames, "revealedNames", LookMode.Value);
            Scribe_Collections.Look(ref prisonerTicks, "prisonerTicks", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref nextId, "nextId", 1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                library ??= new List<StoredMemory>();
                loadouts ??= new List<EclipseLoadout>();
                loadouts.RemoveAll(l => l.pawn == null);
                revealedNames ??= new HashSet<int>();
                prisonerTicks ??= new Dictionary<int, int>();
            }
        }
    }

    // ───────────────────────── True names ─────────────────────────

    /// <summary>
    /// Some people go by an alias. Gluttony needs the TRUE name; using an alias fails and sickens the eater.
    /// Colonists are known. Others become known after imprisonment, or by reading them with the Book of Wisdom.
    /// </summary>
    public static class TrueNames
    {
        public static bool HasAlias(Pawn p) =>
            p != null && p.RaceProps.Humanlike && !(GluttonyComponent.Instance?.revealedNames.Contains(p.thingIDNumber) ?? false)
            && Rand.ValueSeeded(p.thingIDNumber * 7919 + 4111) < RZMod.Settings.aliasChance;

        public static bool Known(Pawn p) =>
            (!HasAlias(p) || (p.IsColonist && !p.IsSlave) || p.Faction == Faction.OfPlayerSilentFail && !p.IsSlave) && !Renamed(p);

        /// <summary>Od Lagna's registry holds the name given at birth. Marriage and adoption change the true name
        /// itself, and an eater going by the old one (or the new one, before it's known) grasps at nothing.</summary>
        public static bool Renamed(Pawn p)
        {
            if (p?.relations == null || !(p.Name is NameTriple n) || (GluttonyComponent.Instance?.revealedNames.Contains(p.thingIDNumber) ?? false)) return false;
            if (Arc9.NewName(p) || Legacy.Masked(p)) return true;   // ... or a mask woven with cognitive disruption   // a change of names: a makeshift adoption that Od Lagna honours
            Pawn spouse = p.relations.DirectRelations.FirstOrDefault(r => r.def == PawnRelationDefOf.Spouse)?.otherPawn;
            if (!(spouse?.Name is NameTriple sn) || sn.Last != n.Last) return false;
            Pawn parent = p.GetFather() ?? p.GetMother();
            return parent?.Name is NameTriple pn && pn.Last != n.Last;
        }

        /// <summary>Makes the true name known. Returns the alias they had been using, or null if there was none.</summary>
        public static string Reveal(Pawn p, bool quiet)
        {
            var comp = GluttonyComponent.Instance;
            if (comp == null || p?.Name == null) return null;
            bool aliased = HasAlias(p);
            comp.revealedNames.Add(p.thingIDNumber);
            if (!aliased) return null;
            string alias = p.Name.ToStringFull;
            Name real = PawnBioAndNameGenerator.GeneratePawnName(p, NameStyle.Full, null, false, p.genes?.Xenotype);
            if (real != null) p.Name = real;
            if (!quiet && PawnUtility.ShouldSendNotificationAbout(p))
                Messages.Message("RZ_TrueNameRevealed".Translate(alias, p.Name.ToStringFull), p, MessageTypeDefOf.NeutralEvent);
            return alias;
        }
    }

    // ───────────────────────── Utility ─────────────────────────

    [StaticConstructorOnStartup]
    public static class GluttonyUtility
    {
        private static readonly Texture2D LibraryIcon = ContentFinder<Texture2D>.Get("ReZero/UI/Library");

        static GluttonyUtility() => ApplyCurability();

        /// <summary>Settings decide whether a healer mech serum can undo eaten names, memories and overwrites.</summary>
        public static void ApplyCurability()
        {
            if (DefDatabase<HediffDef>.GetNamedSilentFail("RZ_NameEaten") == null) return;
            bool curable = RZMod.Settings.eatPermanence != EatPermanence.Permanent;
            RZ_GluttonyDefOf.RZ_NameEaten.everCurableByItem = curable;
            RZ_GluttonyDefOf.RZ_MemoryEaten.everCurableByItem = curable;
        }

        public static Command LibraryCommand(Pawn pawn) => new Command_Action
        {
            defaultLabel = "RZ_LibraryLabel".Translate(),
            defaultDesc = "RZ_LibraryDesc".Translate(GluttonyComponent.Instance?.library.Count ?? 0),
            icon = LibraryIcon,
            action = () => Find.WindowStack.Add(new Dialog_MemoryLibrary(pawn)),
        };

        public static Gene_WitchFactor GluttonyGene(Pawn p) =>
            WitchFactorUtility.FactorsOf(p).FirstOrDefault(f => f.Ext?.memoryLibrary == true);

        /// <summary>Rough measure of how much "self" a pawn has for Gluttony to push against.</summary>
        public static float Rating(Pawn p)
        {
            if (p == null) return 1f;
            if (!p.RaceProps.Humanlike) return Mathf.Max(1f, p.BodySize * 8f + (p.RaceProps.predator ? 6f : 0f));
            float r = 0f;
            if (p.skills != null)
            {
                r += p.skills.skills.Where(s => !s.TotallyDisabled).Select(s => s.Level).OrderByDescending(x => x).Take(4).Sum() * 0.5f;
                r += (p.skills.GetSkill(SkillDefOf.Melee).Level + p.skills.GetSkill(SkillDefOf.Shooting).Level) * 0.4f;
            }
            r += p.GetPsylinkLevel() * 3f;
            r += WitchFactorUtility.FactorsOf(p).Count() * 12f;
            r *= 0.6f + 0.4f * p.health.summaryHealth.SummaryHealthPercent;
            return Mathf.Max(1f, r);
        }

        /// <summary>How remarkable someone is: high skills, burning passions, many traits, psychic talent. ~0.3 bland, 1+ remarkable.</summary>
        public static float Distinction(Pawn p)
        {
            if (p == null || !p.RaceProps.Humanlike) return 0.2f;
            float d = 0f;
            if (p.skills != null)
                foreach (SkillRecord s in p.skills.skills)
                {
                    if (s.Level >= 14) d += 1f;
                    if (s.Level >= 18) d += 1f;
                    if (s.passion == Passion.Major) d += 0.4f;
                    else if (s.passion == Passion.Minor) d += 0.15f;
                }
            if (p.story?.traits != null)
                foreach (Trait t in p.story.traits.allTraits) d += t.Degree != 0 ? 0.6f : 0.4f;
            d += p.GetPsylinkLevel() * 0.5f;
            d += WitchFactorUtility.FactorsOf(p).Count() * 2f;
            return d / 6f;
        }

        public static float PotencyFor(WitchFactorExtension ext, Pawn victim)
        {
            if (ext == null) return 1f;
            if (ext.potencyFromDistinction) return Mathf.Clamp(Mathf.Pow(Distinction(victim), 1.6f), 0.05f, 1.5f);
            return ext.memoryPotency;
        }

        private static TraitDef T(string n) => DefDatabase<TraitDef>.GetNamedSilentFail(n);

        /// <summary>Which absorbable abilities a person's memory carries.</summary>
        public static void DeriveFeats(Pawn v, StoredMemory m)
        {
            m.featAbilities.Clear();
            m.featHediffs.Clear();
            if (!v.RaceProps.Humanlike)
            {
                if (v.RaceProps.predator) m.featHediffs.Add(RZ_GluttonyDefOf.RZ_Feat_CarnivorousBeast);
                return;
            }
            int melee = v.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
            int medicine = v.skills?.GetSkill(SkillDefOf.Medicine)?.Level ?? 0;
            var traits = v.story?.traits;
            bool brawler = traits != null && T("Brawler") != null && traits.HasTrait(T("Brawler"));
            bool bloodlust = traits != null && T("Bloodlust") != null && traits.HasTrait(T("Bloodlust"));
            bool nimble = traits != null && T("Nimble") != null && traits.HasTrait(T("Nimble"));
            bool skips = v.abilities?.AllAbilitiesForReading.Any(a => a.def.defName.Contains("Skip")) ?? false;

            if (v.GetPsylinkLevel() >= 2 || nimble || skips) m.featAbilities.Add(RZ_GluttonyDefOf.RZ_Feat_Warp);
            if (melee >= 14 || brawler) m.featAbilities.Add(RZ_GluttonyDefOf.RZ_Feat_UltimatePalm);
            if ((bloodlust || brawler) && melee >= 10) m.featHediffs.Add(RZ_GluttonyDefOf.RZ_Feat_CarnivorousBeast);
            if (medicine >= 12) m.featHediffs.Add(RZ_GluttonyDefOf.RZ_Feat_Precision);
            if (v.GetStatValue(StatDefOf.PsychicSensitivity) >= 1.4f) m.featHediffs.Add(RZ_GluttonyDefOf.RZ_Feat_Gospel);
        }

        /// <summary>Snapshot the victim into the shared library (merging with an earlier bite of the same person).</summary>
        public static StoredMemory Capture(Pawn victim, Pawn eater, bool name, bool memories, float potency)
        {
            var comp = GluttonyComponent.Instance;
            StoredMemory m = comp.Upsert(victim);
            m.name = victim.LabelShortCap;
            m.humanlike = victim.RaceProps.Humanlike;
            m.gender = victim.gender;
            m.eatenBy = eater.LabelShortCap;
            m.tickEaten = Find.TickManager.TicksGame;
            m.distinction = Distinction(victim);
            m.potency = Mathf.Max(m.potency * (m.hasMemories ? 1f : 0f), potency);
            if (name)
            {
                m.hasName = true;
                if (victim.Name != null) m.fullName = SlothUtility.CopyName(victim.Name);
                if (victim.story != null)
                {
                    m.hair = victim.story.hairDef;
                    m.hairColor = victim.story.HairColor;
                    m.head = victim.story.headType;
                    m.body = victim.story.bodyType;
                    m.skin = victim.story.SkinColor;
                }
                m.beard = victim.style?.beardDef;
            }
            if (memories)
            {
                m.hasMemories = true;
                m.skills.Clear(); m.levels.Clear(); m.passions.Clear();
                if (victim.skills != null)
                    foreach (SkillRecord s in victim.skills.skills)
                    {
                        m.skills.Add(s.def);
                        m.levels.Add(s.TotallyDisabled ? 0 : s.levelInt);
                        m.passions.Add(s.passion);
                    }
                m.traits.Clear(); m.traitDegrees.Clear();
                if (victim.story?.traits != null)
                    foreach (Trait t in victim.story.traits.allTraits.Where(t => t.sourceGene == null))
                    {
                        m.traits.Add(t.def);
                        m.traitDegrees.Add(t.Degree);
                    }
                GluttonyBonds.CaptureLoved(victim, m);
                m.childhood = victim.story?.Childhood;
                m.adulthood = victim.story?.Adulthood;
                DeriveFeats(victim, m);
                GlutTech.DeriveMore(victim, m);
                GlutTech.CaptureGate(victim, m);
            }
            return m;
        }

        /// <summary>
        /// Name and memories both gone: nothing is left to wake up, so the body sleeps without end.
        /// Losing just one leaves the person awake (forgotten, or an amnesiac). Deferred: called from hediff callbacks.
        /// </summary>
        public static void UpdateHollow(Pawn v)
        {
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (v == null || v.Dead || v.health?.hediffSet == null) return;
                bool both = v.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten) && v.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_MemoryEaten);
                Hediff hollow = v.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_Hollowed);
                if (both && hollow == null) v.health.AddHediff(RZ_GluttonyDefOf.RZ_Hollowed);
                else if (!both && hollow != null) v.health.RemoveHediff(hollow);
            });
        }

        /// <summary>
        /// Spit a name and/or memories back out. Undigested parts go back to their owner (if they're still alive);
        /// digested parts are simply thrown away. A memory with nothing left in it leaves the library.
        /// </summary>
        public static void SpitOut(StoredMemory m, bool name, bool memories, bool quiet = false)
        {
            var comp = GluttonyComponent.Instance;
            if (comp == null || m == null) return;
            bool restoredName = false, restoredMemories = false;
            if (name && m.hasName)
            {
                if (m.VictimRestorable)
                {
                    Hediff h = m.victim.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_NameEaten);
                    if (h != null) { m.victim.health.RemoveHediff(h); restoredName = true; }
                }
                m.hasName = false;
                m.fullName = null;
                m.nameDigestion = 1f;
                foreach (EclipseLoadout l in comp.loadouts) if (l.solar == m.id) l.solar = -1;
            }
            if (memories && m.hasMemories)
            {
                if (m.VictimRestorable)
                {
                    Hediff h = m.victim.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_MemoryEaten);
                    if (h != null) { m.victim.health.RemoveHediff(h); restoredMemories = true; }
                }
                m.hasMemories = false;
                m.skills.Clear(); m.levels.Clear(); m.passions.Clear();
                m.traits.Clear(); m.traitDegrees.Clear();
                m.featAbilities.Clear(); m.featHediffs.Clear();
                m.memoryDigestion = 1f;
                foreach (EclipseLoadout l in comp.loadouts) l.lunar.Remove(m.id);
            }
            if (memories && !restoredMemories && m.loved.Count > 0) GluttonyBonds.Manifest(m);
            if (!m.hasName && !m.hasMemories) comp.Forget(m);
            if (quiet) return;
            if (restoredName || restoredMemories)
                Messages.Message("RZ_SpatRestored".Translate(m.name), m.victim, MessageTypeDefOf.PositiveEvent);
            else
                Messages.Message("RZ_SpatDiscarded".Translate(m.name), MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>The eater died: everything they hadn't finished digesting comes back up.</summary>
        public static void Regurgitate(Pawn deadEater)
        {
            var comp = GluttonyComponent.Instance;
            if (comp == null || !RZMod.Settings.deathRestoresUndigested) return;
            var returned = new List<string>();
            foreach (StoredMemory m in comp.library.Where(x => x.eater == deadEater && (x.NameUndigested || x.MemoryUndigested)).ToList())
            {
                bool any = m.VictimRestorable;
                SpitOut(m, m.NameUndigested, m.MemoryUndigested, quiet: true);
                if (any) returned.Add(m.name);
            }
            if (returned.Count > 0)
                Find.LetterStack.ReceiveLetter("RZ_RegurgitatedLabel".Translate(),
                    "RZ_Regurgitated".Translate(deadEater.Named("EATER"), string.Join("\n  - ", returned)), LetterDefOf.PositiveEvent);
        }

        /// <summary>Each aspect has a favourite kind of meal. Eating one is a small treat.</summary>
        public static void TryFavouriteMeal(Pawn eater, Pawn prey, bool strangeMeal = false)
        {
            FavouritePrey fav = GluttonyGene(eater)?.Ext?.favouritePrey ?? FavouritePrey.None;
            if (fav == FavouritePrey.None || prey == null) return;
            bool hit = fav switch
            {
                FavouritePrey.Remarkable => prey.RaceProps.Humanlike && Distinction(prey) >= 1f,
                FavouritePrey.Strange => strangeMeal || !prey.RaceProps.Humanlike,
                FavouritePrey.Social => prey.RaceProps.Humanlike && ((prey.relations?.DirectRelations.Count ?? 0) >= 3 || (prey.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) >= 10),
                FavouritePrey.Large => prey.BodySize >= 2f,
                FavouritePrey.Devoted => Overeating.BiteOf(prey)?.bearer == eater,
                _ => false,
            };
            if (!hit || eater.needs?.mood?.thoughts?.memories == null) return;
            eater.needs.mood.thoughts.memories.TryGainMemory(ThoughtMaker.MakeThought(RZ_GluttonyDefOf.RZ_FavouriteMeal, (int)fav - 1));
        }

        public static void Feed(Pawn p, float amount)
        {
            if (p.needs?.food != null) p.needs.food.CurLevel = Mathf.Min(p.needs.food.MaxLevel, p.needs.food.CurLevel + amount * p.needs.food.MaxLevel);
        }

        /// <summary>Apply a memory's skills/passions/traits/backstory over a pawn. Used by Overwrite.</summary>
        public static void ImposeIdentity(Pawn p, StoredMemory m)
        {
            if (p.skills != null)
                for (int i = 0; i < m.skills.Count; i++)
                {
                    SkillRecord s = p.skills.GetSkill(m.skills[i]);
                    if (s == null) continue;
                    s.levelInt = m.levels[i];
                    s.passion = m.passions[i];
                }
            if (p.story?.traits != null)
            {
                foreach (Trait t in p.story.traits.allTraits.Where(t => t.sourceGene == null).ToList()) p.story.traits.RemoveTrait(t, true);
                for (int i = 0; i < m.traits.Count; i++)
                    if (!p.story.traits.HasTrait(m.traits[i])) p.story.traits.GainTrait(new Trait(m.traits[i], m.traitDegrees[i]), true);
            }
            if (p.story != null)
            {
                if (m.childhood != null) p.story.Childhood = m.childhood;
                if (m.adulthood != null) p.story.Adulthood = m.adulthood;
            }
            p.Notify_DisabledWorkTypesChanged();
        }
    }

    // ───────────────────────── Eating ─────────────────────────

    public class CompProperties_GluttonyEat : CompProperties_AbilityEffect
    {
        public bool eatName;
        public bool eatMemories;
        public float strain = 0.12f;
        public float nutrition = 0.3f;
        public CompProperties_GluttonyEat() => compClass = typeof(CompAbilityEffect_GluttonyEat);
    }

    public class CompAbilityEffect_GluttonyEat : CompAbilityEffect
    {
        public new CompProperties_GluttonyEat Props => (CompProperties_GluttonyEat)props;

        private Pawn Eater => parent.pawn;
        private float Ratio(Pawn victim) => GluttonyUtility.Rating(victim) / GluttonyUtility.Rating(Eater);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn v = target.Pawn;
            string why = null;
            if (v == null || v == Eater || v.Dead || !v.RaceProps.Humanlike) why = "RZ_InvalidTarget".Translate();
            else if (!(v.Downed || !v.Awake() || v.IsPrisonerOfColony || v.IsSlaveOfColony)) why = "RZ_EatNeedsHelpless".Translate();
            else if (Props.eatName && !Props.eatMemories && v.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten)) why = "RZ_AlreadyEatenName".Translate();
            else if (Props.eatMemories && !Props.eatName && v.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_MemoryEaten)) why = "RZ_AlreadyEatenMemory".Translate();
            else if (Ratio(v) > RZMod.Settings.refuseRatio) why = "RZ_TooVast".Translate(v.Named("VICTIM"));
            if (why != null)
            {
                if (throwMessages) Messages.Message(why, v, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
        {
            Pawn v = target.Pawn;
            if (v == null || !v.RaceProps.Humanlike) return null;
            float ratio = Ratio(v);
            string risk = ratio > RZMod.Settings.refuseRatio ? "RZ_RiskRefused".Translate().ToString()
                : ratio > RZMod.Settings.overwriteRatio ? "RZ_RiskOverwrite".Translate(OverwriteChance(ratio).ToStringPercent()).ToString()
                : "RZ_RiskSafe".Translate().ToString();
            return "RZ_EatHover".Translate(
                TrueNames.Known(v) ? "RZ_NameVerified".Translate() : "RZ_NameUnverified".Translate(),
                ratio.ToString("0.00"), risk,
                GluttonyUtility.PotencyFor(GluttonyUtility.GluttonyGene(Eater)?.Ext, v).ToStringPercent());
        }

        private static float OverwriteChance(float ratio) =>
            Mathf.Clamp01((ratio - RZMod.Settings.overwriteRatio) / Mathf.Max(0.05f, RZMod.Settings.refuseRatio - RZMod.Settings.overwriteRatio));

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn, eater = Eater;
            Gene_WitchFactor gene = GluttonyUtility.GluttonyGene(eater);
            WitchFactorUtility.AddStrain(eater, Props.strain, gene?.def);

            if (!TrueNames.Known(v))
            {
                // Bit into a false name.
                eater.health.AddHediff(RZ_GluttonyDefOf.RZ_FalseNameSickness);
                Messages.Message("RZ_FalseName".Translate(eater.Named("EATER"), v.Named("VICTIM")), eater, MessageTypeDefOf.NegativeEvent);
                return;
            }

            // Someone from another world: the name won't come loose, and what the eater tastes instead is death, over and over.
            if (RZMod.Settings.subaruExtras && RBDComponent.IsHolder(v) && Props.eatName)
            {
                eater.health.AddHediff(RZ_GluttonyDefOf.RZ_FalseNameSickness);
                Messages.Message("RZ_CantEatHim".Translate(eater.Named("EATER"), v.Named("VICTIM")), eater, MessageTypeDefOf.NegativeEvent);
                return;
            }
            float ratio = Ratio(v);
            float potency = GluttonyUtility.PotencyFor(gene?.Ext, v);
            StoredMemory m = GluttonyUtility.Capture(v, eater, Props.eatName, Props.eatMemories, potency);
            m.victim = v;
            m.eater = eater;
            if (Props.eatName) m.nameDigestion = 0f;
            if (Props.eatMemories) m.memoryDigestion = 0f;

            if (Props.eatMemories && !v.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_MemoryEaten))
            {
                var h = (Hediff_MemoryEaten)HediffMaker.MakeHediff(RZ_GluttonyDefOf.RZ_MemoryEaten, v);
                h.Strip(v);
                v.health.AddHediff(h);
                if (RZMod.Settings.subaruExtras && RBDComponent.IsHolder(v)) GluttonyBonds.Bewildered(eater, v);
            }
            if (Props.eatName && !v.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten))
            {
                var h = (Hediff_NameEaten)HediffMaker.MakeHediff(RZ_GluttonyDefOf.RZ_NameEaten, v);
                h.Erase(v);
                v.health.AddHediff(h);
            }
            GluttonyUtility.UpdateHollow(v);
            GluttonyUtility.TryFavouriteMeal(eater, v);
            GluttonyUtility.Feed(eater, Props.nutrition);
            Sfx.Play(RZ_SfxDefOf.RZ_Sfx_GluttonyEat, eater);
            // Eaten by Gluttony, an undead soul is gone for good.
            if (Undead.Of(v) is Hediff_Undead eatenDead) eatenDead.ended = true;
            // The bite, then the eater licks the name off their hand.
            if (Props.eatName && eater.Spawned) FxManager.Add(eater.Map, new FxNameLick { eater = eater, name = m.name, delay = 0.55f });

            string what = Props.eatName && Props.eatMemories ? "RZ_AteBoth" : Props.eatName ? "RZ_AteName" : "RZ_AteMemories";
            Find.LetterStack.ReceiveLetter("RZ_AteLabel".Translate(m.name),
                what.Translate(eater.Named("EATER"), m.name.Named("VICTIM"), potency.ToStringPercent().Named("POTENCY")),
                LetterDefOf.NeutralEvent, new LookTargets(eater, v));

            if (ratio > RZMod.Settings.overwriteRatio && Rand.Chance(OverwriteChance(ratio)) && Props.eatMemories)
                Hediff_Overwritten.Overwrite(eater, m);
            // A soul far too big for the stomach (a Sword Saint, the Heavenly Sword): it may well swallow the eater instead.
            else if (Props.eatMemories && GlutTech.BigSoul(v) && Rand.Chance(0.5f))
            {
                Messages.Message("RZ_SoulTooBig".Translate(eater.Named("EATER"), v.Named("VICTIM")), eater, MessageTypeDefOf.NegativeEvent);
                Hediff_Overwritten.Overwrite(eater, m);
            }
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    /// <summary>Name eaten: the victim falls into a sleep nobody remembers them from. Relations are kept here so a cure can restore them.</summary>
    public class Hediff_NameEaten : HediffWithComps
    {
        private List<Pawn> relFrom = new List<Pawn>();
        private List<Pawn> relTo = new List<Pawn>();
        private List<PawnRelationDef> relDefs = new List<PawnRelationDef>();

        public void Erase(Pawn victim)
        {
            GluttonyBonds.OnNameEaten(victim);
            // Relations held by the victim, and relations others hold toward the victim.
            foreach (DirectPawnRelation r in victim.relations.DirectRelations.ToList())
            {
                relFrom.Add(victim); relTo.Add(r.otherPawn); relDefs.Add(r.def);
                victim.relations.RemoveDirectRelation(r);
            }
            foreach (Pawn other in PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead)
            {
                if (other == victim || other.relations == null) continue;
                if (GluttonyBonds.Otherworlder(other)) continue;   // from another world: the name never comes loose for them
                foreach (DirectPawnRelation r in other.relations.DirectRelations.Where(r => r.otherPawn == victim).ToList())
                {
                    relFrom.Add(other); relTo.Add(victim); relDefs.Add(r.def);
                    other.relations.RemoveDirectRelation(r);
                }
                other.needs?.mood?.thoughts?.memories?.RemoveMemoriesWhereOtherPawnIs(victim);
            }
        }

        public override bool ShouldRemove =>
            base.ShouldRemove || RZMod.Settings.eatPermanence == EatPermanence.Fades && ageTicks > RZMod.Settings.eatFadeDays * GenDate.TicksPerDay;

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            // Nobody can hold on to a memory of the nameless: whatever people felt about them since slips away again.
            if (!pawn.IsHashIntervalTick(2500, delta) || pawn.MapHeld == null) return;
            foreach (Pawn other in pawn.MapHeld.mapPawns.AllPawnsSpawned)
                if (other != pawn && !GluttonyBonds.Otherworlder(other)) other.needs?.mood?.thoughts?.memories?.RemoveMemoriesWhereOtherPawnIs(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            GluttonyUtility.UpdateHollow(pawn);
            GluttonyBonds.OnNameReturned(pawn);
            for (int i = 0; i < relDefs.Count; i++)
            {
                Pawn a = relFrom[i], b = relTo[i];
                if (a == null || b == null || relDefs[i] == null || a.Discarded || b.Discarded || a.relations == null) continue;
                if (!a.relations.DirectRelationExists(relDefs[i], b)) a.relations.AddDirectRelation(relDefs[i], b);
            }
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Find.LetterStack.ReceiveLetter("RZ_NameReturnsLabel".Translate(), "RZ_NameReturns".Translate(pawn.Named("PAWN")), LetterDefOf.PositiveEvent, pawn);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref relFrom, "relFrom", LookMode.Reference);
            Scribe_Collections.Look(ref relTo, "relTo", LookMode.Reference);
            Scribe_Collections.Look(ref relDefs, "relDefs", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                relFrom ??= new List<Pawn>(); relTo ??= new List<Pawn>(); relDefs ??= new List<PawnRelationDef>();
            }
        }
    }

    /// <summary>Memories eaten: skills and passions wiped, thoughts gone. Originals kept for a cure.</summary>
    public class Hediff_MemoryEaten : HediffWithComps
    {
        private List<SkillDef> skills = new List<SkillDef>();
        private List<int> levels = new List<int>();
        private List<Passion> passions = new List<Passion>();

        public void Strip(Pawn victim)
        {
            if (victim.skills != null)
                foreach (SkillRecord s in victim.skills.skills)
                {
                    skills.Add(s.def); levels.Add(s.levelInt); passions.Add(s.passion);
                    s.levelInt = 0; s.xpSinceLastLevel = 0f; s.passion = Passion.None;
                }
            var mem = victim.needs?.mood?.thoughts?.memories;
            if (mem != null)
                foreach (Thought_Memory t in mem.Memories.ToList()) mem.RemoveMemory(t);
        }

        /// <summary>A piece put back (Patching Together): every skill comes back to that fraction of what it was.</summary>
        public void Restore(float f)
        {
            if (pawn.skills == null) return;
            for (int i = 0; i < skills.Count && i < levels.Count; i++)
            {
                SkillRecord s = skills[i] != null ? pawn.skills.GetSkill(skills[i]) : null;
                if (s == null) continue;
                int lv = Mathf.RoundToInt(levels[i] * Mathf.Clamp01(f));
                if (s.levelInt < lv) s.levelInt = lv;
                if (f >= 0.5f && i < passions.Count) s.passion = passions[i];
            }
        }

        public override bool ShouldRemove =>
            base.ShouldRemove || RZMod.Settings.eatPermanence == EatPermanence.Fades && ageTicks > RZMod.Settings.eatFadeDays * GenDate.TicksPerDay;

        public override void PostRemoved()
        {
            base.PostRemoved();
            GluttonyUtility.UpdateHollow(pawn);
            if (pawn.skills == null) return;
            for (int i = 0; i < skills.Count; i++)
            {
                SkillRecord s = skills[i] != null ? pawn.skills.GetSkill(skills[i]) : null;
                if (s == null) continue;
                s.levelInt = Mathf.Max(s.levelInt, levels[i]);
                s.passion = passions[i];
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref skills, "skills", LookMode.Def);
            Scribe_Collections.Look(ref levels, "levels", LookMode.Value);
            Scribe_Collections.Look(ref passions, "passions", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                skills ??= new List<SkillDef>(); levels ??= new List<int>(); passions ??= new List<Passion>();
            }
        }
    }

    /// <summary>The eater bit off more than they could chew: the victim's self is written over their own.</summary>
    public class Hediff_Overwritten : HediffWithComps
    {
        private StoredMemory original;
        private Name originalName;
        public string overwrittenBy;

        public static void Overwrite(Pawn eater, StoredMemory victim)
        {
            var h = (Hediff_Overwritten)HediffMaker.MakeHediff(RZ_GluttonyDefOf.RZ_Overwritten, eater);
            // Snapshot the eater as a memory-shaped record so we can put them back.
            h.original = new StoredMemory();
            if (eater.skills != null)
                foreach (SkillRecord s in eater.skills.skills)
                {
                    h.original.skills.Add(s.def); h.original.levels.Add(s.levelInt); h.original.passions.Add(s.passion);
                }
            if (eater.story?.traits != null)
                foreach (Trait t in eater.story.traits.allTraits.Where(t => t.sourceGene == null))
                {
                    h.original.traits.Add(t.def); h.original.traitDegrees.Add(t.Degree);
                }
            h.original.childhood = eater.story?.Childhood;
            h.original.adulthood = eater.story?.Adulthood;
            h.originalName = eater.Name != null ? SlothUtility.CopyName(eater.Name) : null;
            h.overwrittenBy = victim.name;

            GluttonyUtility.ImposeIdentity(eater, victim);
            if (RZMod.Settings.overwriteRenames && victim.fullName != null) eater.Name = SlothUtility.CopyName(victim.fullName);
            eater.health.AddHediff(h);
            Find.LetterStack.ReceiveLetter("RZ_OverwrittenLabel".Translate(),
                "RZ_Overwritten".Translate(eater.Named("EATER"), victim.name.Named("VICTIM")), LetterDefOf.ThreatSmall, eater);
        }

        public override bool ShouldRemove =>
            base.ShouldRemove || RZMod.Settings.overwriteMode == OverwriteMode.Soft && ageTicks > RZMod.Settings.overwriteFadeDays * GenDate.TicksPerDay;

        public override string LabelInBrackets => overwrittenBy;

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (original == null) return;
            GluttonyUtility.ImposeIdentity(pawn, original);
            if (originalName != null) pawn.Name = originalName;
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
                Messages.Message("RZ_OverwriteFades".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.PositiveEvent);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref original, "original");
            Scribe_Deep.Look(ref originalName, "originalName");
            Scribe_Values.Look(ref overwrittenBy, "overwrittenBy");
        }
    }

    // ───────────────────────── Eclipses ─────────────────────────

    public class CompProperties_Eclipse : CompProperties_AbilityEffect
    {
        public bool solar;
        public float strain = 0.15f;
        public float identityStrain = 0.45f;
        public CompProperties_Eclipse() => compClass = typeof(CompAbilityEffect_Eclipse);
    }

    public class CompAbilityEffect_Eclipse : CompAbilityEffect
    {
        public new CompProperties_Eclipse Props => (CompProperties_Eclipse)props;

        private List<StoredMemory> Selected(out string reason)
        {
            reason = null;
            var comp = GluttonyComponent.Instance;
            if (comp == null) { reason = "?"; return null; }
            EclipseLoadout l = comp.LoadoutFor(parent.pawn);
            if (Props.solar)
            {
                StoredMemory m = comp.Get(l.solar);
                if (m == null || !m.hasName) { reason = "RZ_NoSolarPrepared".Translate(); return null; }
                return new List<StoredMemory> { m };
            }
            var list = l.lunar.Select(comp.Get).Where(m => m != null && m.hasMemories).ToList();
            if (list.Count == 0) { reason = "RZ_NoLunarPrepared".Translate(); return null; }
            return list;
        }

        public override bool GizmoDisabled(out string reason)
        {
            Hediff_Eclipse on = parent.pawn.health.hediffSet.hediffs.OfType<Hediff_Eclipse>().FirstOrDefault();
            // Wearing someone already, a Solar Eclipse just changes whose face it is. Otherwise one eclipse at a time.
            if (on != null && !(Props.solar && on.solar)) { reason = "RZ_AlreadyActive".Translate(); return true; }
            if (Selected(out reason) == null) return true;
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            List<StoredMemory> mems = Selected(out _);
            if (mems == null) return;
            Gene_WitchFactor gene = GluttonyUtility.GluttonyGene(p);
            int slots = RZMod.Settings.lunarSlots + (gene?.Ext?.extraLunarSlots ?? 0);

            Hediff_Eclipse worn = p.health.hediffSet.hediffs.OfType<Hediff_Eclipse>().FirstOrDefault(x => x.solar);
            if (Props.solar && worn != null) p.health.RemoveHediff(worn);
            var h = (Hediff_Eclipse)HediffMaker.MakeHediff(Props.solar ? RZ_GluttonyDefOf.RZ_SolarEclipse : RZ_GluttonyDefOf.RZ_LunarEclipse, p);
            h.solar = Props.solar;
            h.memoryIds = mems.Take(Props.solar ? 1 : slots).Select(m => m.id).ToList();
            p.health.AddHediff(h);

            float strain = Props.strain * (Props.solar ? gene?.Ext?.solarStrainFactor ?? 1f : 1f);
            WitchFactorUtility.AddStrain(p, strain, gene?.def);
            // Rui, who never had a body of her own, wears faces freely; so does anyone who has learned to keep hold of
            // themselves inside one (Lye, after Ram nearly killed him). Everyone else loses a little of who they are.
            if (Props.solar && gene?.Ext?.freeSolar != true && !Eclipses.Anchored(p))
            {
                Hediff id = p.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_IdentityStrain);
                if (id == null) { id = HediffMaker.MakeHediff(RZ_GluttonyDefOf.RZ_IdentityStrain, p); id.Severity = Props.identityStrain; p.health.AddHediff(id); }
                else id.Severity += Props.identityStrain;
            }
            if (p.Spawned) FleckMaker.ThrowLightningGlow(p.DrawPos, p.Map, 2f);
        }

        public override string ExtraTooltipPart()
        {
            var mems = Selected(out string reason);
            string sel = mems == null ? reason : string.Join(", ", mems.Select(m => m.name));
            return "RZ_EclipsePrepared".Translate(sel) + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
        }
    }

    /// <summary>
    /// Lunar: borrow skills, passions, one trait and feats from prepared memories.
    /// Solar: the same for one memory, plus its name and face. Everything is put back when it ends;
    /// skill progress made during the eclipse is kept.
    /// </summary>
    public class Hediff_Eclipse : HediffWithComps
    {
        public bool solar;
        public List<int> memoryIds = new List<int>();

        private List<SkillDef> sk = new List<SkillDef>();
        private List<int> origLevel = new List<int>(), boostedLevel = new List<int>();
        private List<Passion> origPassion = new List<Passion>();
        private TraitDef borrowedTrait;
        private int borrowedDegree;
        private List<AbilityDef> grantedAbilities = new List<AbilityDef>();
        private List<HediffDef> grantedHediffs = new List<HediffDef>();
        // borrowed techniques: the traits that carry them, and what the Gate knew
        private List<TraitDef> techTraits = new List<TraitDef>();
        private List<int> techDegrees = new List<int>();
        private List<ManaElement> addedElements = new List<ManaElement>();
        private List<ManaElement> boostEl = new List<ManaElement>();
        private List<float> boostOrig = new List<float>(), boostTo = new List<float>();
        // solar
        private Name origName;
        private HairDef origHair;
        private Color origHairColor;
        private HeadTypeDef origHead;
        private BodyTypeDef origBody;
        private Color? origSkinOverride;
        private BeardDef origBeard;
        private bool appearanceTaken;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> baseGizmos = base.GetGizmos();
            if (baseGizmos != null) foreach (Gizmo g in baseGizmos) yield return g;
            if (pawn.Faction != Faction.OfPlayerSilentFail) yield break;
            yield return new Command_Action
            {
                defaultLabel = "RZ_EndEclipse".Translate(def.label),
                defaultDesc = "RZ_EndEclipseDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get(solar ? "ReZero/Abilities/SolarEclipse" : "ReZero/Abilities/LunarEclipse"),
                defaultIconColor = new Color(0.55f, 0.55f, 0.55f),
                action = () => { if (pawn.health.hediffSet.hediffs.Contains(this)) pawn.health.RemoveHediff(this); },
            };
        }

        public override string LabelInBrackets
        {
            get
            {
                var comp = GluttonyComponent.Instance;
                string who = comp == null ? null : string.Join(", ", memoryIds.Select(comp.Get).Where(m => m != null).Select(m => m.name));
                return held ? (who.NullOrEmpty() ? "" : who + ", ") + "RZ_EclipseHeld".Translate() : who;
            }
        }

        public bool held, nearDeath;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!solar || !pawn.IsHashIntervalTick(60, delta)) return;
            // Brought to the edge of death wearing someone else's face, and coming back from it as yourself:
            // after that, a Solar Eclipse no longer costs you who you are.
            if (pawn.Downed) nearDeath = true;
            else if (nearDeath) { nearDeath = false; Eclipses.Anchor(pawn); }
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            // At a high enough level of the Authority, an eclipse is held as long as the bearer likes.
            if (Eclipses.Held(pawn))
            {
                held = true;
                HediffComp_Disappears d = this.TryGetComp<HediffComp_Disappears>();
                if (d != null) d.ticksToDisappear = int.MaxValue / 2;
            }
            var comp = GluttonyComponent.Instance;
            List<StoredMemory> mems = memoryIds.Select(comp.Get).Where(m => m != null).ToList();
            if (pawn.skills != null)
                foreach (SkillRecord s in pawn.skills.skills)
                {
                    int best = s.levelInt;
                    Passion passion = s.passion;
                    foreach (StoredMemory m in mems.Where(m => m.hasMemories))
                    {
                        int i = m.skills.IndexOf(s.def);
                        if (i < 0) continue;
                        best = Mathf.Max(best, m.EffectiveLevel(i));
                        if (m.passions[i] > passion) passion = m.passions[i];
                    }
                    sk.Add(s.def); origLevel.Add(s.levelInt); origPassion.Add(s.passion); boostedLevel.Add(best);
                    s.levelInt = best;
                    s.passion = passion;
                }
            // One borrowed trait: the first that fits.
            if (pawn.story?.traits != null)
                foreach (StoredMemory m in mems)
                {
                    for (int i = 0; i < m.traits.Count && borrowedTrait == null; i++)
                    {
                        TraitDef td = m.traits[i];
                        if (pawn.story.traits.HasTrait(td) || td.HasModExtension<DivineProtectionExt>() || pawn.story.traits.allTraits.Any(t => td.ConflictsWith(t))) continue;
                        pawn.story.traits.GainTrait(new Trait(td, m.traitDegrees[i]), true);
                        borrowedTrait = td; borrowedDegree = m.traitDegrees[i];
                    }
                    if (borrowedTrait != null) break;
                }
            // Techniques: the arts their traits carried, and what their Gate knew. Never Divine Protections.
            if (pawn.story?.traits != null)
                foreach (StoredMemory m in mems.Where(m => m.hasMemories))
                    for (int i = 0; i < m.traits.Count; i++)
                    {
                        TraitDef td = m.traits[i];
                        if (!GlutTech.IsTechnique(td) || pawn.story.traits.HasTrait(td) || techTraits.Contains(td)) continue;
                        pawn.story.traits.GainTrait(new Trait(td, m.traitDegrees[i]), true);
                        techTraits.Add(td); techDegrees.Add(m.traitDegrees[i]);
                    }
            Hediff_Gate gate = ManaUtility.GateOf(pawn);
            if (gate != null && !gate.broken)
            {
                foreach (StoredMemory m in mems.Where(m => m.hasMemories && m.gateElements != null))
                    for (int i = 0; i < m.gateElements.Count && i < m.gatePractice.Count; i++)
                    {
                        ManaElement e = m.gateElements[i];
                        if (!gate.elements.Contains(e)) { gate.elements.Add(e); addedElements.Add(e); }
                        float theirs = m.gatePractice[i] * Mathf.Clamp(m.potency, 0f, 1.5f), own = gate.Practice(e);
                        if (theirs <= own) continue;
                        int k = boostEl.IndexOf(e);
                        if (k < 0) { boostEl.Add(e); boostOrig.Add(own); boostTo.Add(theirs); }
                        else boostTo[k] = theirs;
                        gate.practice[e] = theirs;
                    }
                if (addedElements.Count > 0 || boostEl.Count > 0) gate.RefreshSpells(false);
            }
            // Feats.
            foreach (AbilityDef a in mems.SelectMany(m => m.featAbilities).Distinct())
                if (pawn.abilities != null && pawn.abilities.GetAbility(a, true) == null) { pawn.abilities.GainAbility(a); grantedAbilities.Add(a); }
            // Adding other hediffs from inside our own PostAdd can upset the health tracker's loops: do it next tick.
            foreach (HediffDef hd in mems.SelectMany(m => m.featHediffs).Distinct())
                if (!pawn.health.hediffSet.HasHediff(hd)) grantedHediffs.Add(hd);
            Pawn self = pawn;
            var toAdd = grantedHediffs.ToList();
            WitchFactorComponent.Instance?.Defer(() =>
            {
                foreach (HediffDef hd in toAdd)
                    if (!self.Dead && !self.health.hediffSet.HasHediff(hd)) self.health.AddHediff(hd);
            });

            if (solar && mems.Count > 0) TakeAppearance(mems[0]);
            pawn.Notify_DisabledWorkTypesChanged();
        }

        private void TakeAppearance(StoredMemory m)
        {
            if (pawn.story == null) return;
            origName = pawn.Name != null ? SlothUtility.CopyName(pawn.Name) : null;
            origHair = pawn.story.hairDef; origHairColor = pawn.story.HairColor; origHead = pawn.story.headType;
            origBody = pawn.story.bodyType; origSkinOverride = pawn.story.skinColorOverride; origBeard = pawn.style?.beardDef;
            appearanceTaken = true;

            if (m.fullName != null) pawn.Name = SlothUtility.CopyName(m.fullName);
            if (m.hair != null) pawn.story.hairDef = m.hair;
            pawn.story.HairColor = m.hairColor;
            pawn.story.skinColorOverride = m.skin;
            // Head and body shapes are gendered; only borrow them when they fit.
            if (m.gender == pawn.gender)
            {
                if (m.head != null) pawn.story.headType = m.head;
                if (m.body != null) pawn.story.bodyType = m.body;
                if (pawn.style != null && m.beard != null) pawn.style.beardDef = m.beard;
            }
            RefreshLook();
        }

        private void RefreshLook()
        {
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            PortraitsCache.SetDirty(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn.skills != null)
                for (int i = 0; i < sk.Count; i++)
                {
                    SkillRecord s = sk[i] != null ? pawn.skills.GetSkill(sk[i]) : null;
                    if (s == null) continue;
                    // Keep any levels earned while borrowing; lose the borrowed ones.
                    s.levelInt = Mathf.Clamp(origLevel[i] + Mathf.Max(0, s.levelInt - boostedLevel[i]), 0, 20);
                    s.passion = origPassion[i];
                }
            if (borrowedTrait != null && pawn.story?.traits != null)
            {
                Trait t = pawn.story.traits.GetTrait(borrowedTrait, borrowedDegree);
                if (t != null) pawn.story.traits.RemoveTrait(t, true);
            }
            foreach (AbilityDef a in grantedAbilities) pawn.abilities?.RemoveAbility(a);
            if (pawn.story?.traits != null)
                for (int i = 0; i < techTraits.Count; i++)
                {
                    Trait t = techTraits[i] != null ? pawn.story.traits.GetTrait(techTraits[i]) : null;
                    if (t != null) pawn.story.traits.RemoveTrait(t, true);
                }
            Hediff_Gate gate = ManaUtility.GateOf(pawn);
            if (gate != null && (addedElements.Count > 0 || boostEl.Count > 0))
            {
                // Keep whatever practice was really gained while borrowing; give back the rest.
                for (int i = 0; i < boostEl.Count; i++) gate.practice[boostEl[i]] = boostOrig[i] + Mathf.Max(0f, gate.Practice(boostEl[i]) - boostTo[i]);
                foreach (ManaElement e in addedElements) gate.elements.Remove(e);
                gate.RefreshSpells(false);
            }
            Pawn self = pawn;
            var toRemove = grantedHediffs.ToList();
            WitchFactorComponent.Instance?.Defer(() =>
            {
                foreach (HediffDef hd in toRemove)
                {
                    Hediff h = self.health?.hediffSet?.GetFirstHediffOfDef(hd);
                    if (h != null) self.health.RemoveHediff(h);
                }
            });
            if (appearanceTaken && pawn.story != null)
            {
                if (origName != null) pawn.Name = origName;
                pawn.story.hairDef = origHair; pawn.story.HairColor = origHairColor; pawn.story.headType = origHead;
                pawn.story.bodyType = origBody; pawn.story.skinColorOverride = origSkinOverride;
                if (pawn.style != null) pawn.style.beardDef = origBeard;
                RefreshLook();
            }
            pawn.Notify_DisabledWorkTypesChanged();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref held, "held");
            Scribe_Values.Look(ref nearDeath, "nearDeath");
            Scribe_Values.Look(ref solar, "solar");
            Scribe_Collections.Look(ref memoryIds, "memoryIds", LookMode.Value);
            Scribe_Collections.Look(ref sk, "sk", LookMode.Def);
            Scribe_Collections.Look(ref origLevel, "origLevel", LookMode.Value);
            Scribe_Collections.Look(ref boostedLevel, "boostedLevel", LookMode.Value);
            Scribe_Collections.Look(ref origPassion, "origPassion", LookMode.Value);
            Scribe_Defs.Look(ref borrowedTrait, "borrowedTrait");
            Scribe_Values.Look(ref borrowedDegree, "borrowedDegree");
            Scribe_Collections.Look(ref grantedAbilities, "grantedAbilities", LookMode.Def);
            Scribe_Collections.Look(ref grantedHediffs, "grantedHediffs", LookMode.Def);
            Scribe_Collections.Look(ref techTraits, "techTraits", LookMode.Def);
            Scribe_Collections.Look(ref techDegrees, "techDegrees", LookMode.Value);
            Scribe_Collections.Look(ref addedElements, "addedElements", LookMode.Value);
            Scribe_Collections.Look(ref boostEl, "boostEl", LookMode.Value);
            Scribe_Collections.Look(ref boostOrig, "boostOrig", LookMode.Value);
            Scribe_Collections.Look(ref boostTo, "boostTo", LookMode.Value);
            Scribe_Values.Look(ref appearanceTaken, "appearanceTaken");
            Scribe_Deep.Look(ref origName, "origName");
            Scribe_Defs.Look(ref origHair, "origHair");
            Scribe_Values.Look(ref origHairColor, "origHairColor");
            Scribe_Defs.Look(ref origHead, "origHead");
            Scribe_Defs.Look(ref origBody, "origBody");
            Scribe_Values.Look(ref origSkinOverride, "origSkinOverride");
            Scribe_Defs.Look(ref origBeard, "origBeard");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                memoryIds ??= new List<int>(); sk ??= new List<SkillDef>(); origLevel ??= new List<int>();
                boostedLevel ??= new List<int>(); origPassion ??= new List<Passion>();
                grantedAbilities ??= new List<AbilityDef>(); grantedHediffs ??= new List<HediffDef>();
                grantedAbilities.RemoveAll(a => a == null); grantedHediffs.RemoveAll(h => h == null);
                techTraits ??= new List<TraitDef>(); techDegrees ??= new List<int>(); addedElements ??= new List<ManaElement>();
                boostEl ??= new List<ManaElement>(); boostOrig ??= new List<float>(); boostTo ??= new List<float>();
            }
        }
    }

    // ───────────────────────── Aspects ─────────────────────────

    public class CompProperties_Appraise : CompProperties_AbilityEffect
    {
        public CompProperties_Appraise() => compClass = typeof(CompAbilityEffect_Appraise);
    }

    /// <summary>Gourmet: taste someone from across the room. How remarkable are they, and would they be worth it?</summary>
    public class CompAbilityEffect_Appraise : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && target.Pawn.RaceProps.Humanlike && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn;
            float d = GluttonyUtility.Distinction(v);
            float potency = GluttonyUtility.PotencyFor(GluttonyUtility.GluttonyGene(parent.pawn)?.Ext, v);
            string verdict = (d >= 1.2f ? "RZ_TasteExquisite" : d >= 0.7f ? "RZ_TasteFine" : d >= 0.4f ? "RZ_TastePlain" : "RZ_TasteBland").Translate();
            Messages.Message("RZ_Appraisal".Translate(v.Named("VICTIM"), verdict, potency.ToStringPercent(),
                (GluttonyUtility.Rating(v) / GluttonyUtility.Rating(parent.pawn)).ToString("0.00"),
                TrueNames.Known(v) ? "RZ_NameVerified".Translate() : "RZ_NameUnverified".Translate()), v, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    public class CompProperties_BizarreFeast : CompProperties_AbilityEffect
    {
        public float strain = 0.08f;
        public float nutrition = 0.6f;
        public float humanPotency = 0.5f;
        public CompProperties_BizarreFeast() => compClass = typeof(CompAbilityEffect_BizarreFeast);
    }

    /// <summary>Bizarre Eating: corpses and beasts. People become weak memories; animals lend their strength for a day.</summary>
    public class CompAbilityEffect_BizarreFeast : CompAbilityEffect
    {
        public new CompProperties_BizarreFeast Props => (CompProperties_BizarreFeast)props;

        private static Pawn Meal(LocalTargetInfo t) =>
            t.Thing is Corpse c ? c.InnerPawn : t.Pawn != null && !t.Pawn.RaceProps.Humanlike && t.Pawn.Downed ? t.Pawn : null;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn meal = Meal(target);
            if (meal == null || meal.RaceProps.IsMechanoid)
            {
                if (throwMessages) Messages.Message("RZ_FeastTarget".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Pawn meal = Meal(target);
            Corpse corpse = target.Thing as Corpse;
            Gene_WitchFactor gene = GluttonyUtility.GluttonyGene(p);
            if (meal.RaceProps.Humanlike)
            {
                StoredMemory m = GluttonyUtility.Capture(meal, p, false, true, Props.humanPotency * (gene?.Ext?.memoryPotency ?? 1f));
                Messages.Message("RZ_FeastHuman".Translate(p.Named("EATER"), m.name), p, MessageTypeDefOf.NeutralEvent, false);
            }
            else
            {
                HediffDef buff = meal.RaceProps.predator ? RZ_GluttonyDefOf.RZ_Feat_CarnivorousBeast : RZ_GluttonyDefOf.RZ_BeastVigor;
                Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(buff);
                if (existing != null) p.health.RemoveHediff(existing);
                p.health.AddHediff(buff);
                Messages.Message("RZ_FeastBeast".Translate(p.Named("EATER"), meal.LabelShort, buff.label), p, MessageTypeDefOf.NeutralEvent, false);
                if (Witchbeasts.IsBeast(meal)) GluttonyBeasts.Devoured(p, meal);
            }
            GluttonyUtility.TryFavouriteMeal(p, meal, strangeMeal: true);
            GluttonyUtility.Feed(p, Props.nutrition);
            if (corpse != null) corpse.Destroy();
            else if (!meal.Dead)
            {
                meal.Kill(null);
                meal.Corpse?.Destroy();
            }
            WitchFactorUtility.AddStrain(p, Props.strain, gene?.def);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    public class CompProperties_SharedTable : CompProperties_AbilityEffect
    {
        public float radius = 7.9f;
        public float food = 0.25f;
        public float strain = 0.05f;
        public CompProperties_SharedTable() => compClass = typeof(CompAbilityEffect_SharedTable);
    }

    /// <summary>Satiation: everyone nearby is fed a little, cheered, and comes to like the bearer.</summary>
    public class CompAbilityEffect_SharedTable : CompAbilityEffect
    {
        public new CompProperties_SharedTable Props => (CompProperties_SharedTable)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn host = parent.pawn;
            if (!host.Spawned) return;
            var guests = host.Map.mapPawns.FreeColonistsSpawned.Where(c => c.Position.InHorDistOf(host.Position, Props.radius)).ToList();
            foreach (Pawn g in guests)
            {
                GluttonyUtility.Feed(g, Props.food);
                g.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GluttonyDefOf.RZ_SharedTable);
                if (g != host)
                {
                    g.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GluttonyDefOf.RZ_SharedTableSocial, host);
                    host.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_GluttonyDefOf.RZ_SharedTableSocial, g);
                }
            }
            WitchFactorUtility.AddStrain(host, Props.strain, GluttonyUtility.GluttonyGene(host)?.def);
            Messages.Message("RZ_SharedTableDone".Translate(host.Named("PAWN"), guests.Count), host, MessageTypeDefOf.PositiveEvent, false);
        }

        public override void DrawEffectPreview(LocalTargetInfo target) =>
            GenDraw.DrawRadiusRing(parent.pawn.Position, Props.radius);
    }

    // ───────────────────────── Feats ─────────────────────────

    public class CompProperties_Warp : CompProperties_AbilityEffect
    {
        public float strain = 0.05f;
        public CompProperties_Warp() => compClass = typeof(CompAbilityEffect_Warp);
    }

    /// <summary>A short blink to a visible-or-not cell.</summary>
    public class CompAbilityEffect_Warp : CompAbilityEffect
    {
        public new CompProperties_Warp Props => (CompProperties_Warp)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Map map = parent.pawn.Map;
            if (map == null || !target.Cell.IsValid || !target.Cell.InBounds(map) || !target.Cell.Standable(map) || target.Cell.Fogged(map))
            {
                if (throwMessages) Messages.Message("RZ_WarpInvalid".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn p = parent.pawn;
            Map map = p.Map;
            FleckMaker.ThrowDustPuffThick(p.DrawPos, map, 1.5f, new Color(0.5f, 0.1f, 0.12f));
            p.Position = target.Cell;
            p.Notify_Teleported(true, true);
            FleckMaker.ThrowDustPuffThick(p.DrawPos, map, 1.5f, new Color(0.5f, 0.1f, 0.12f));
            WitchFactorUtility.AddStrain(p, Props.strain, GluttonyUtility.GluttonyGene(p)?.def);
        }
    }

    public class CompProperties_UltimatePalm : CompProperties_AbilityEffect
    {
        public FloatRange damage = new FloatRange(16f, 24f);
        public float armorPenetration = 0.85f;
        public float strain = 0.08f;
        public CompProperties_UltimatePalm() => compClass = typeof(CompAbilityEffect_UltimatePalm);
    }

    /// <summary>A palm strike that passes through most armor and lands inside: it always hits an internal organ.</summary>
    public class CompAbilityEffect_UltimatePalm : CompAbilityEffect
    {
        public new CompProperties_UltimatePalm Props => (CompProperties_UltimatePalm)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.Pawn != null && !target.Pawn.Dead && target.Pawn != parent.pawn && base.Valid(target, throwMessages);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn v = target.Pawn;
            BodyPartRecord organ = v.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside)
                .Where(x => x.coverageAbs > 0f).RandomElementWithFallback();
            v.TakeDamage(new DamageInfo(RZ_GluttonyDefOf.RZ_UltimatePalm, Props.damage.RandomInRange, Props.armorPenetration, -1f, parent.pawn, organ));
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, GluttonyUtility.GluttonyGene(parent.pawn)?.def);
        }
    }

    /// <summary>Gospel: the first blow of a fight was foreseen. Recharges after a quiet hour.</summary>
    public class Hediff_Gospel : HediffWithComps
    {
        private int readyTick;

        public bool TryForesee(DamageInfo dinfo)
        {
            if (!dinfo.Def.ExternalViolenceFor(pawn) || Find.TickManager.TicksGame < readyTick) return false;
            readyTick = Find.TickManager.TicksGame + GenDate.TicksPerHour;
            if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "RZ_Foreseen".Translate(), new Color(0.9f, 0.85f, 0.6f), 2.5f);
            return true;
        }

        public override string LabelInBrackets => Find.TickManager.TicksGame >= readyTick ? "RZ_GospelReady".Translate().ToString() : null;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref readyTick, "readyTick");
        }
    }

    // ───────────────────────── Memory Library window ─────────────────────────
    // A ledger of the devoured: bone paper, oxblood rules, names struck through once their owners are forgotten.

    public class Dialog_MemoryLibrary : Window
    {
        private static readonly Color Bone = new Color(0.89f, 0.85f, 0.77f);
        private static readonly Color BoneDark = new Color(0.80f, 0.75f, 0.66f);
        private static readonly Color Oxblood = new Color(0.47f, 0.09f, 0.11f);
        private static readonly Color Ink = new Color(0.12f, 0.08f, 0.07f);
        private static readonly Color InkFaint = new Color(0.12f, 0.08f, 0.07f, 0.5f);
        private static readonly Color Gold = new Color(0.78f, 0.6f, 0.18f);

        private readonly Pawn pawn;
        private Vector2 scroll;

        public Dialog_MemoryLibrary(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true;
            doCloseButton = false;
            forcePause = true;
            absorbInputAroundWindow = true;
            doWindowBackground = false;
            drawShadow = true;
        }

        public override Vector2 InitialSize => new Vector2(860f, 640f);

        private int Slots => RZMod.Settings.lunarSlots + (GluttonyUtility.GluttonyGene(pawn)?.Ext?.extraLunarSlots ?? 0);

        public override void DoWindowContents(Rect inRect)
        {
            var comp = GluttonyComponent.Instance;
            EclipseLoadout loadout = comp.LoadoutFor(pawn);
            // Aspects without Eclipses (Devourer, Overeating) can read the ledger but not wear anything from it.
            bool canEclipse = pawn.abilities != null && (pawn.abilities.GetAbility(RZ_AspectDefOf.RZ_LunarEclipse, true) != null
                                                         || pawn.abilities.GetAbility(RZ_AspectDefOf.RZ_SolarEclipse, true) != null);

            Widgets.DrawBoxSolid(inRect, Bone);
            Widgets.DrawBoxSolid(new Rect(inRect.x, inRect.y, 6f, inRect.height), Oxblood);
            GUI.color = Oxblood; Widgets.DrawBox(inRect, 1); GUI.color = Color.white;

            Rect r = new Rect(inRect.x + 22f, inRect.y + 14f, inRect.width - 40f, inRect.height - 28f);
            GUI.color = Oxblood;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(r.x, r.y, r.width, 18f), "RZ_LibraryKicker".Translate().ToString().ToUpper());
            Text.Font = GameFont.Medium;
            GUI.color = Ink;
            Widgets.Label(new Rect(r.x, r.y + 16f, r.width, 34f), "RZ_LibraryTitle".Translate());
            Text.Font = GameFont.Small;
            GUI.color = InkFaint;
            Widgets.Label(new Rect(r.x, r.y + 48f, r.width, 22f), canEclipse
                ? "RZ_LibrarySub".Translate(pawn.LabelShort, loadout.lunar.Count, Slots, comp.Get(loadout.solar)?.name ?? "—")
                : "RZ_LibraryNoEclipse".Translate(pawn.LabelShort));
            if (canEclipse && (loadout.lunar.Count > 0 || loadout.solar >= 0)
                && Widgets.ButtonText(new Rect(r.xMax - 150f, r.y + 20f, 150f, 28f), "RZ_ClearPrepared".Translate()))
            {
                loadout.lunar.Clear();
                loadout.solar = -1;
            }
            float y = r.y + 76f;

            // Column header
            GUI.color = Oxblood;
            Widgets.DrawLineHorizontal(r.x, y, r.width);
            Text.Font = GameFont.Tiny;
            float[] cx = { 0f, 0.24f, 0.37f, 0.63f, 0.75f, 0.87f };
            string[] heads = { "RZ_ColName", "RZ_ColPotency", "RZ_ColKnowledge", "RZ_ColLunar", "RZ_ColSolar", "RZ_ColSpit" };
            for (int i = 0; i < heads.Length; i++) Widgets.Label(new Rect(r.x + r.width * cx[i], y + 3f, 200f, 18f), heads[i].Translate().ToString().ToUpper());
            y += 22f;
            Widgets.DrawLineHorizontal(r.x, y, r.width);
            Text.Font = GameFont.Small;

            Rect outRect = new Rect(r.x, y + 2f, r.width, r.yMax - y - 2f);
            const float rowH = 46f;
            List<StoredMemory> list = comp.library.OrderByDescending(m => m.tickEaten).ToList();
            Rect view = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(list.Count * rowH, outRect.height - 4f));
            Widgets.BeginScrollView(outRect, ref scroll, view);
            if (list.Count == 0)
            {
                GUI.color = InkFaint;
                Widgets.Label(new Rect(0f, 12f, view.width, 60f), "RZ_LibraryEmpty".Translate());
            }
            for (int i = 0; i < list.Count; i++)
            {
                StoredMemory m = list[i];
                Rect row = new Rect(0f, i * rowH, view.width, rowH);
                if (i % 2 == 1) Widgets.DrawBoxSolid(row, BoneDark);
                GUI.color = new Color(Oxblood.r, Oxblood.g, Oxblood.b, 0.25f);
                Widgets.DrawLineHorizontal(row.x, row.yMax - 1f, row.width);

                // Name, struck through when the name itself was eaten.
                GUI.color = Ink;
                Rect nameR = new Rect(row.x + 4f, row.y + 4f, row.width * 0.23f, 22f);
                Widgets.Label(nameR, m.name);
                if (m.hasName)
                {
                    GUI.color = Oxblood;
                    Widgets.DrawLineHorizontal(nameR.x, nameR.y + 11f, Mathf.Min(nameR.width, Text.CalcSize(m.name).x));
                }
                GUI.color = InkFaint;
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(row.x + 4f, row.y + 24f, row.width * 0.23f, 18f),
                    "RZ_EatenBy".Translate(m.eatenBy, (m.humanlike ? "" : "RZ_Beast".Translate().ToString())));

                // Potency
                GUI.color = Ink;
                Text.Font = GameFont.Small;
                Widgets.Label(new Rect(row.x + row.width * cx[1], row.y + 4f, 80f, 22f), m.potency.ToStringPercent());
                // Digestion bar: thin oxblood rule that fills as the meal settles.
                float dig = Mathf.Min(m.hasName ? m.nameDigestion : 1f, m.hasMemories ? m.memoryDigestion : 1f);
                Rect digR = new Rect(row.x + row.width * cx[1], row.y + 28f, row.width * 0.1f, 6f);
                GUI.color = InkFaint; Widgets.DrawBox(digR, 1);
                Widgets.DrawBoxSolid(new Rect(digR.x, digR.y, digR.width * dig, digR.height), dig >= 1f ? Ink : Oxblood);
                if (Mouse.IsOver(new Rect(digR.x, row.y, digR.width, rowH)))
                    TooltipHandler.TipRegion(new Rect(digR.x, row.y, digR.width, rowH), dig >= 1f ? "RZ_DigestDone".Translate() : "RZ_DigestTip".Translate(dig.ToStringPercent()));
                GUI.color = Ink;

                // Knowledge: notable skills + feats
                Text.Font = GameFont.Tiny;
                string skills = m.hasMemories ? string.Join(", ", m.Highlights().Take(4)) : "RZ_OnlyName".Translate().ToString();
                if (skills.NullOrEmpty()) skills = "RZ_NothingNotable".Translate();
                Widgets.Label(new Rect(row.x + row.width * cx[2], row.y + 4f, row.width * 0.30f, 20f), skills);
                if (m.featAbilities.Any() || m.featHediffs.Any())
                {
                    GUI.color = Oxblood;
                    Widgets.Label(new Rect(row.x + row.width * cx[2], row.y + 23f, row.width * 0.30f, 20f), "RZ_Feats".Translate(m.FeatsLabel));
                }
                Text.Font = GameFont.Small;

                // Lunar toggle
                bool lunarOn = loadout.lunar.Contains(m.id);
                bool canLunar = canEclipse && m.hasMemories && (lunarOn || loadout.lunar.Count < Slots);
                if (Toggle(new Rect(row.x + row.width * cx[3], row.y + 11f, 80f, 24f), "RZ_Lunar".Translate(), lunarOn, canLunar))
                {
                    if (lunarOn) loadout.lunar.Remove(m.id); else loadout.lunar.Add(m.id);
                }
                // Solar toggle
                bool solarOn = loadout.solar == m.id;
                if (Toggle(new Rect(row.x + row.width * cx[4], row.y + 11f, 80f, 24f), "RZ_Solar".Translate(), solarOn, canEclipse && m.hasName && m.humanlike))
                    loadout.solar = solarOn ? -1 : m.id;
                // Spit out
                if (Toggle(new Rect(row.x + row.width * cx[5], row.y + 11f, 80f, 24f), "RZ_Spit".Translate(), false, true))
                    Find.WindowStack.Add(new FloatMenu(SpitOptions(m)));
                if (!m.hasName && Mouse.IsOver(new Rect(row.x + row.width * cx[4], row.y, 100f, rowH)))
                    TooltipHandler.TipRegion(new Rect(row.x + row.width * cx[4], row.y, 100f, rowH), "RZ_SolarNeedsName".Translate());
            }
            Widgets.EndScrollView();
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static List<FloatMenuOption> SpitOptions(StoredMemory m)
        {
            var opts = new List<FloatMenuOption>();
            string Outcome(bool undigested) =>
                (undigested && m.VictimRestorable ? "RZ_SpitRestores" : "RZ_SpitDiscards").Translate().ToString();
            if (m.hasName)
                opts.Add(new FloatMenuOption("RZ_SpitName".Translate(Outcome(m.NameUndigested)), () => GluttonyUtility.SpitOut(m, true, false)));
            if (m.hasMemories)
                opts.Add(new FloatMenuOption("RZ_SpitMemories".Translate(Outcome(m.MemoryUndigested)), () => GluttonyUtility.SpitOut(m, false, true)));
            if (m.hasName && m.hasMemories)
                opts.Add(new FloatMenuOption("RZ_SpitAll".Translate(Outcome(m.NameUndigested || m.MemoryUndigested)), () => GluttonyUtility.SpitOut(m, true, true)));
            return opts;
        }

        /// <summary>Square ledger stamp: filled oxblood when on, outlined ink when off, faded when unavailable.</summary>
        private static bool Toggle(Rect r, string label, bool on, bool enabled)
        {
            Color c = on ? Oxblood : enabled ? Ink : InkFaint;
            if (on) Widgets.DrawBoxSolid(r, Oxblood);
            GUI.color = c;
            Widgets.DrawBox(r, 1);
            GUI.color = on ? Gold : c;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(r, label.ToUpper());
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            if (!enabled && !on) return false;
            if (Mouse.IsOver(r)) Widgets.DrawHighlight(r);
            return Widgets.ButtonInvisible(r);
        }
    }
}

namespace ReZeroAuthorities
{
    public static class Eclipses
    {
        /// <summary>From this level of the Gluttony Authority on, an eclipse is held until the bearer lets it go.</summary>
        public const int HeldLevel = 6;

        public static bool Held(Pawn p)
        {
            Gene_WitchFactor g = GluttonyUtility.GluttonyGene(p);
            return g != null && (Progression.Of(p, false)?.AuthLevel(g.def) ?? 1) >= HeldLevel;
        }

        public static HediffDef AnchoredDef => DefDatabase<HediffDef>.GetNamedSilentFail("RZ_AnchoredSelf");
        public static bool Anchored(Pawn p) => AnchoredDef != null && p.health.hediffSet.HasHediff(AnchoredDef);

        public static void Anchor(Pawn p)
        {
            if (AnchoredDef == null || Anchored(p) || GluttonyUtility.GluttonyGene(p)?.Ext?.freeSolar == true) return;
            p.health.AddHediff(AnchoredDef);
            Hediff id = p.health.hediffSet.GetFirstHediffOfDef(RZ_GluttonyDefOf.RZ_IdentityStrain);
            if (id != null) id.Severity *= 0.3f;
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_AnchoredLabel".Translate(), "RZ_Anchored".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }
    }
}
