using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Progression. A colonist doesn't just have every spell and every Authority art from the start any more:
    //  - Mana level: the Gate deepens with use (every bit of mana spent) and with training at a mana training spot.
    //    Each level widens the Gate a little and gives a point to spend. Past level 10 the Gate can reach a rank
    //    higher than it was born to.
    //  - Spell trees, one per element (plus compound magic, spirit arts and the general arts): a spell has to be
    //    within the Gate's reach (aptitude, rank, enough practice in its element, as before) AND learned with points,
    //    one rank at a time. Al-rank spells still come from grimoires.
    //  - The Gate's own tree: passive refinements (a deeper Gate, steadier breath, thrift, an Od ward, wider reach).
    //  - Authority trees, one per Witch Factor: the first art comes with the Factor; the rest are learned with points
    //    the Authority gives as its bearer uses it and grows into it.
    // Only the player's colonists progress. Everyone else (raiders, cultists, visitors) still has everything, so
    // enemies stay as dangerous as ever. Colonists who already had abilities before this keep all of them.

    [DefOf]
    public static class RZ_ProgDefOf
    {
        public static HediffDef RZ_Progress;
        public static ThingDef RZ_ManaTrainingSpot;
        public static JobDef RZ_TrainManaJoy;
        public static JobDef RZ_TrainManaWork;
        static RZ_ProgDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_ProgDefOf));
    }

    public enum ManaPerk { DeepGate1, Breath1, Thrift1, DeepGate2, Breath2, QuickStudy, OdGuard, DeepGate3, Thrift2, WideGate, Unbound }

    public enum TreeKind { Gate, Element, Compound, Spirit, General, Authority, Martial }

    public class ProgNode
    {
        public AbilityDef ability;
        public ManaPerk perk;
        public bool isPerk;
        public int tier;
        public int cost;
        public bool grimoireOnly;    // Al-rank: learned from a grimoire, not with points
        public bool starter;         // comes with the Witch Factor
        public int minMelee;         // martial arts: the melee skill it takes
        public string Label => isPerk ? ("RZ_Perk_" + perk).Translate().ToString() : ability.LabelCap.ToString();
        public string Desc => isPerk ? ("RZ_PerkDesc_" + perk).Translate().ToString() : ability.description;
        public Texture2D Icon => isPerk ? Progression.PerkIcon : ability.uiIcon;
    }

    public class ProgTree
    {
        public TreeKind kind;
        public string label;
        public Color color;
        public ManaElement element;
        public Gene_WitchFactor factor;
        public List<ProgNode> nodes = new List<ProgNode>();
        public List<string> tierLabels = new List<string>();
    }

    /// <summary>A colonist's progress: mana level, points, and what they've learned. Hidden; lives on the pawn.</summary>
    public class Hediff_Progress : HediffWithComps
    {
        public int manaLevel = 1;
        public float manaXp;
        public int manaSpent;
        public List<AbilityDef> learned = new List<AbilityDef>();
        public List<ManaPerk> perks = new List<ManaPerk>();
        public Dictionary<GeneDef, int> authLevel = new Dictionary<GeneDef, int>();
        public Dictionary<GeneDef, float> authXp = new Dictionary<GeneDef, float>();
        public Dictionary<GeneDef, int> authSpent = new Dictionary<GeneDef, int>();
        public bool migrated, martialMigrated;
        public int martialSpent;

        public override bool Visible => false;

        /// <summary>Martial points: one for every four levels of melee skill.</summary>
        public int MartialPoints => Mathf.Max(0, (pawn.skills?.GetSkill(SkillDefOf.Melee) is SkillRecord s && !s.TotallyDisabled ? s.Level / 4 : 0) - martialSpent);

        public int StartingManaPoints => ManaUtility.GateOf(pawn) == null ? 0 : RZMod.Settings.progressionStartPoints + ((ManaUtility.GateOf(pawn)?.aptitude ?? 0) >= 4 ? 1 : 0);
        public int ManaPoints => Mathf.Max(0, StartingManaPoints + (manaLevel - 1) - manaSpent);
        public static int ManaXpFor(int level) => 100 + 50 * level;

        public int AuthLevel(GeneDef g) => authLevel.TryGetValue(g, out int l) ? l : 1;
        public float AuthXp(GeneDef g) => authXp.TryGetValue(g, out float x) ? x : 0f;
        public int AuthPoints(GeneDef g) => AuthLevel(g) - (authSpent.TryGetValue(g, out int s) ? s : 0);
        public static int AuthXpFor(int level) => 80 + 60 * level;

        private List<GeneDef> tmpK1, tmpK2, tmpK3; private List<int> tmpV1, tmpV3; private List<float> tmpV2;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref manaLevel, "manaLevel", 1);
            Scribe_Values.Look(ref manaXp, "manaXp");
            Scribe_Values.Look(ref manaSpent, "manaSpent");
            Scribe_Collections.Look(ref learned, "learned", LookMode.Def);
            Scribe_Collections.Look(ref perks, "perks", LookMode.Value);
            Scribe_Collections.Look(ref authLevel, "authLevel", LookMode.Def, LookMode.Value, ref tmpK1, ref tmpV1);
            Scribe_Collections.Look(ref authXp, "authXp", LookMode.Def, LookMode.Value, ref tmpK2, ref tmpV2);
            Scribe_Collections.Look(ref authSpent, "authSpent", LookMode.Def, LookMode.Value, ref tmpK3, ref tmpV3);
            Scribe_Values.Look(ref migrated, "migrated");
            Scribe_Values.Look(ref martialMigrated, "martialMigrated");
            Scribe_Values.Look(ref martialSpent, "martialSpent");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                learned ??= new List<AbilityDef>(); learned.RemoveAll(d => d == null);
                perks ??= new List<ManaPerk>();
                authLevel ??= new Dictionary<GeneDef, int>(); authXp ??= new Dictionary<GeneDef, float>(); authSpent ??= new Dictionary<GeneDef, int>();
            }
        }
    }

    public static class Progression
    {
        public static bool granting;
        private static Dictionary<AbilityDef, bool> nodeCache;
        public static Texture2D PerkIcon => perkIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/PerkSeal");
        private static Texture2D perkIcon, gizmoIcon;

        public static bool Enabled => RZMod.Settings.progression;

        public static bool Applies(Pawn p) => Enabled && p?.RaceProps?.Humanlike == true && p.Faction != null && p.Faction == Faction.OfPlayerSilentFail && RZ_ProgDefOf.RZ_Progress != null;

        /// <summary>Spells (other than grimoire-only and forbidden ones) and Witch Factor arts are learned through the trees.</summary>
        public static bool IsNode(AbilityDef def)
        {
            if (def == null) return false;
            nodeCache ??= new Dictionary<AbilityDef, bool>();
            if (nodeCache.TryGetValue(def, out bool v)) return v;
            SpellInfo s = def.GetModExtension<SpellInfo>();
            bool node = s != null ? true
                : DefDatabase<GeneDef>.AllDefsListForReading.Any(g => g.HasModExtension<WitchFactorExtension>() && g.abilities != null && g.abilities.Contains(def));
            nodeCache[def] = node;
            return node;
        }

        public static Hediff_Progress Of(Pawn p, bool create)
        {
            if (p?.health?.hediffSet == null || RZ_ProgDefOf.RZ_Progress == null) return null;
            var h = p.health.hediffSet.GetFirstHediff<Hediff_Progress>();
            if (h != null || !create) return h;
            h = (Hediff_Progress)HediffMaker.MakeHediff(RZ_ProgDefOf.RZ_Progress, p);
            // Whatever they already know, they keep.
            if (p.abilities != null)
                foreach (Ability a in p.abilities.abilities) if (IsNode(a.def)) h.learned.Add(a.def);
            h.migrated = true;
            p.health.AddHediff(h);
            return h;
        }

        // ───── Martial arts: the Flow Method, Fa Jin and the Distant Palm ─────

        public static IEnumerable<AbilityDef> MartialDefs()
        {
            if (RZ_MagicDefOf.RZ_FlowMethod != null) yield return RZ_MagicDefOf.RZ_FlowMethod;
            if (RZ_RoswaalDefOf.RZ_FaJin != null) yield return RZ_RoswaalDefOf.RZ_FaJin;
            if (RZ_RoswaalDefOf.RZ_DistantPalm != null) yield return RZ_RoswaalDefOf.RZ_DistantPalm;
            if (RZMod.Settings.sideStories && RZ_SideDefOf.RZ_RemendisStyle != null) yield return RZ_SideDefOf.RZ_RemendisStyle;
        }

        /// <summary>Has this colonist learned this martial art? Colonists who already had one before the tree existed keep it.</summary>
        public static bool MartialKnown(Pawn p, AbilityDef d)
        {
            Hediff_Progress h = Of(p, true);
            if (h == null) return false;
            if (!h.martialMigrated)
            {
                h.martialMigrated = true;
                foreach (AbilityDef m in MartialDefs())
                    if (p.abilities?.GetAbility(m, true) != null && !h.learned.Contains(m)) h.learned.Add(m);
            }
            return h.learned.Contains(d);
        }

        public static bool MartialAvailable(Pawn p) =>
            (RZMod.Settings.flowMethod || RZMod.Settings.faJin) && p.skills?.GetSkill(SkillDefOf.Melee) is SkillRecord s && !s.TotallyDisabled;

        private static ProgTree MartialTree(Pawn p)
        {
            var tr = new ProgTree { kind = TreeKind.Martial, label = "RZ_TreeMartial".Translate(), color = new Color(0.62f, 0.38f, 0.22f) };
            if (RZMod.Settings.flowMethod && RZ_MagicDefOf.RZ_FlowMethod != null)
                tr.nodes.Add(new ProgNode { ability = RZ_MagicDefOf.RZ_FlowMethod, tier = 0, cost = 1, minMelee = Mathf.Min(RZMod.Settings.flowMinMelee, 8) });
            if (RZMod.Settings.faJin && RZ_RoswaalDefOf.RZ_FaJin != null)
                tr.nodes.Add(new ProgNode { ability = RZ_RoswaalDefOf.RZ_FaJin, tier = 1, cost = 1, minMelee = 12 });
            if (RZMod.Settings.faJin && RZ_RoswaalDefOf.RZ_DistantPalm != null)
                tr.nodes.Add(new ProgNode { ability = RZ_RoswaalDefOf.RZ_DistantPalm, tier = 2, cost = 2, minMelee = 16 });
            if (RZMod.Settings.sideStories && RZ_SideDefOf.RZ_RemendisStyle != null)
                tr.nodes.Add(new ProgNode { ability = RZ_SideDefOf.RZ_RemendisStyle, tier = 1, cost = 1, minMelee = 12 });
            tr.tierLabels.AddRange(new[] { "RZ_MartialTier0".Translate().ToString(), "RZ_MartialTier1".Translate().ToString(), "RZ_MartialTier2".Translate().ToString() });
            return tr;
        }

        public static bool IsStarter(Pawn p, AbilityDef def)
        {
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p))
                if (f.def.abilities != null && f.def.abilities.Count > 0 && f.def.abilities[0] == def) return true;
            return false;
        }

        /// <summary>The gate on Pawn_AbilityTracker.GainAbility: a colonist only gets a tree ability once it's learned.</summary>
        /// <summary>Dev tools ("make like ...") hand out abilities directly: let them through, and count them as learned.</summary>
        public static int devGrant;

        public static void Dev(System.Action a)
        {
            devGrant++;
            try { a(); }
            finally { devGrant--; }
        }

        public static bool Blocks(Pawn p, AbilityDef def)
        {
            if (devGrant > 0 && Applies(p) && IsNode(def))
            {
                Hediff_Progress dh = Of(p, true);
                if (dh != null && !dh.learned.Contains(def)) dh.learned.Add(def);
                return false;
            }
            if (granting || !Applies(p) || !IsNode(def)) return false;
            Hediff_Progress h = Of(p, true);
            if (h == null || h.learned.Contains(def) || IsStarter(p, def)) return false;
            return true;
        }

        // ───── Experience ─────

        public static void ManaXp(Pawn p, float xp)
        {
            if (!Applies(p) || xp <= 0f) return;
            Hediff_Progress h = Of(p, true);
            if (h == null || h.manaLevel >= 25) return;
            h.manaXp += xp * RZMod.Settings.progressionXp * p.GetStatValue(StatDefOf.GlobalLearningFactor);
            while (h.manaLevel < 25 && h.manaXp >= Hediff_Progress.ManaXpFor(h.manaLevel))
            {
                h.manaXp -= Hediff_Progress.ManaXpFor(h.manaLevel);
                h.manaLevel++;
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Messages.Message("RZ_ManaLevelUp".Translate(p.Named("PAWN"), h.manaLevel), p, MessageTypeDefOf.PositiveEvent);
                if (p.Spawned && FxManager.On) FxManager.Add(p.Map, new FxSigil { at = FxAnchor.Of(p), radius = 1f, col = new Color(0.6f, 0.85f, 1f), life = 1.4f });
                if (h.manaLevel == 10) ManaUtility.GateOf(p)?.RefreshSpells(false);
            }
        }

        public static void AuthXp(Pawn p, GeneDef g, float xp)
        {
            if (!Applies(p) || g == null || xp <= 0f) return;
            Hediff_Progress h = Of(p, true);
            if (h == null) return;
            int lvl = h.AuthLevel(g);
            if (lvl >= 15) return;
            float x = h.AuthXp(g) + xp * RZMod.Settings.progressionXp;
            while (lvl < 15 && x >= Hediff_Progress.AuthXpFor(lvl))
            {
                x -= Hediff_Progress.AuthXpFor(lvl);
                lvl++;
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Messages.Message("RZ_AuthLevelUp".Translate(p.Named("PAWN"), g.GetModExtension<WitchFactorExtension>()?.authorityLabel ?? g.label, lvl), p, MessageTypeDefOf.PositiveEvent);
            }
            h.authLevel[g] = lvl;
            h.authXp[g] = x;
        }

        /// <summary>An hour at the training spot: the Gate deepens, the elements are practised, and an Authority is grown into.</summary>
        public static void Train(Pawn p, int delta, bool work)
        {
            float rate = (work ? 0.06f : 0.04f) * delta;
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g != null && !g.broken)
            {
                ManaXp(p, rate);
                if (g.elements.Count > 0)
                {
                    ManaElement e = g.elements[(Find.TickManager.TicksGame / 2500) % g.elements.Count];
                    g.practice[e] = g.Practice(e) + rate * 0.5f * RZMod.Settings.practiceMultiplier * PracticeFactor(p);
                }
                Need_Mana need = g.Need;
                if (need != null) need.CurLevel = Mathf.Min(g.Capacity, need.CurLevel + g.Capacity * 0.0004f * delta);
            }
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p)) AuthXp(p, f.def, rate * 0.25f);
            if (g != null && p.IsHashIntervalTick(2500, delta)) g.RefreshSpells(true);
        }

        public static bool CanTrain(Pawn p) => Applies(p) && (ManaUtility.GateOf(p) is Hediff_Gate g && !g.broken && (Of(p, false)?.manaLevel ?? 1) < 25 || WitchFactorUtility.FactorsOf(p).Any());

        // ───── Effects of the Gate's tree and mana level ─────

        private static bool Has(Pawn p, ManaPerk k) => Of(p, false)?.perks.Contains(k) == true;

        public static float CapacityFactor(Pawn p)
        {
            Hediff_Progress h = Of(p, false);
            if (h == null) return 1f;
            float f = 1f + 0.03f * (h.manaLevel - 1);
            if (h.perks.Contains(ManaPerk.DeepGate1)) f += 0.1f;
            if (h.perks.Contains(ManaPerk.DeepGate2)) f += 0.1f;
            if (h.perks.Contains(ManaPerk.DeepGate3)) f += 0.15f;
            if (h.perks.Contains(ManaPerk.Unbound)) f += 0.2f;
            return f;
        }

        public static float RegenFactor(Pawn p)
        {
            Hediff_Progress h = Of(p, false);
            if (h == null) return 1f;
            float f = 1f + 0.02f * (h.manaLevel - 1);
            if (h.perks.Contains(ManaPerk.Breath1)) f += 0.15f;
            if (h.perks.Contains(ManaPerk.Breath2)) f += 0.2f;
            if (h.perks.Contains(ManaPerk.Unbound)) f += 0.2f;
            return f;
        }

        public static float CostFactor(Pawn p)
        {
            Hediff_Progress h = Of(p, false);
            if (h == null) return 1f;
            return (h.perks.Contains(ManaPerk.Thrift1) ? 0.92f : 1f) * (h.perks.Contains(ManaPerk.Thrift2) ? 0.88f : 1f);
        }

        public static float PracticeFactor(Pawn p) => (Has(p, ManaPerk.QuickStudy) ? 1.3f : 1f) * Echidna.PracticeFactor(p);
        public static float OverdrawFactor(Pawn p) => Has(p, ManaPerk.OdGuard) ? 0.6f : 1f;

        /// <summary>Past mana level 10, or with a widened Gate, a colonist can reach one rank beyond what they were born to.</summary>
        public static int TierBonus(Pawn p)
        {
            Hediff_Progress h = Of(p, false);
            if (h == null) return 0;
            return (h.manaLevel >= 10 ? 1 : 0) + (h.perks.Contains(ManaPerk.WideGate) ? 1 : 0);
        }

        // ───── Trees ─────

        public static readonly ManaPerk[][] GateTiers =
        {
            new[] { ManaPerk.DeepGate1, ManaPerk.Breath1, ManaPerk.Thrift1 },
            new[] { ManaPerk.DeepGate2, ManaPerk.Breath2, ManaPerk.QuickStudy, ManaPerk.OdGuard },
            new[] { ManaPerk.DeepGate3, ManaPerk.Thrift2, ManaPerk.WideGate },
            new[] { ManaPerk.Unbound },
        };

        public static List<ProgTree> TreesFor(Pawn p)
        {
            var trees = new List<ProgTree>();
            Hediff_Gate gate = ManaUtility.GateOf(p);
            string[] ranks = { "RZ_Rank0".Translate(), "RZ_Rank1".Translate(), "RZ_Rank2".Translate(), "RZ_Rank3".Translate() };
            if (gate != null && !gate.broken)
            {
                var gt = new ProgTree { kind = TreeKind.Gate, label = "RZ_TreeGate".Translate(), color = new Color(0.45f, 0.62f, 0.85f) };
                for (int t = 0; t < GateTiers.Length; t++)
                {
                    gt.tierLabels.Add(("RZ_Circle" + (t + 1)).Translate());
                    foreach (ManaPerk k in GateTiers[t]) gt.nodes.Add(new ProgNode { isPerk = true, perk = k, tier = t, cost = t + 1 });
                }
                trees.Add(gt);
                var spells = DefDatabase<AbilityDef>.AllDefsListForReading.Where(d => d.GetModExtension<SpellInfo>() is SpellInfo s && !s.forbidden).ToList();
                var forbidden = DefDatabase<AbilityDef>.AllDefsListForReading.Where(d => d.GetModExtension<SpellInfo>() is SpellInfo s && s.forbidden).ToList();
                foreach (ManaElement e in gate.elements.OrderBy(x => (int)x))
                {
                    var tr = new ProgTree { kind = TreeKind.Element, element = e, label = ManaUtility.Label(e), color = ManaUtility.ColorOf(e) };
                    foreach (AbilityDef d in spells)
                    {
                        SpellInfo s = d.GetModExtension<SpellInfo>();
                        if (s.Compound || s.spirit || s.anyElement) continue;
                        if (s.element != e && (s.alsoElements == null || !s.alsoElements.Contains(e))) continue;
                        if (s.requiresDP != null && !DivineProtections.HasTrait(p, s.requiresDP)) continue;
                        tr.nodes.Add(SpellNode(d, s));
                    }
                    tr.tierLabels.AddRange(ranks);
                    if (tr.nodes.Count > 0) trees.Add(tr);
                }
                AddSpellTree(trees, p, spells, TreeKind.Compound, "RZ_TreeCompound".Translate(), new Color(0.7f, 0.55f, 0.85f), s => s.Compound && !s.spirit, ranks);
                AddSpellTree(trees, p, spells, TreeKind.Spirit, "RZ_TreeSpirit".Translate(), new Color(0.55f, 0.85f, 0.75f), s => s.spirit, ranks);
                AddSpellTree(trees, p, spells, TreeKind.General, "RZ_TreeGeneral".Translate(), new Color(0.65f, 0.6f, 0.5f), s => s.anyElement && !s.Compound && !s.spirit, ranks);
                // Forbidden arts: only the ones this Gate has a grimoire for, and only with the setting on.
                if (RZMod.Settings.forbiddenArts)
                    AddSpellTree(trees, p, forbidden.Where(d => gate.grimoires.Contains(d)).ToList(), TreeKind.General, "RZ_TreeForbidden".Translate(), new Color(0.45f, 0.2f, 0.3f), s => true, ranks);
            }
            if (MartialAvailable(p))
            {
                ProgTree mt = MartialTree(p);
                if (mt.nodes.Count > 0) trees.Add(mt);
            }
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p))
            {
                if (f.def.abilities == null || f.def.abilities.Count == 0) continue;
                var tr = new ProgTree { kind = TreeKind.Authority, factor = f, label = f.Ext?.authorityLabel ?? f.def.LabelCap.ToString(), color = f.Sin?.color ?? new Color(0.5f, 0.3f, 0.5f) };
                for (int i = 0; i < f.def.abilities.Count; i++)
                {
                    int tier = i == 0 ? 0 : 1 + (i - 1) / 3;
                    tr.nodes.Add(new ProgNode { ability = f.def.abilities[i], tier = tier, cost = i == 0 ? 0 : tier, starter = i == 0 });
                }
                int tiers = tr.nodes.Max(n => n.tier) + 1;
                for (int t = 0; t < tiers; t++) tr.tierLabels.Add(t == 0 ? "RZ_TierInnate".Translate().ToString() : ("RZ_Circle" + Mathf.Min(t, 6)).Translate().ToString());
                trees.Add(tr);
            }
            return trees;
        }

        // Every spell costs points: 1, 2, 4, then 6 for an Al-rank spell (which also needs its grimoire). Compound arts
        // cost one more, forbidden arts two more. All of it scaled by the setting.
        private static readonly int[] TierCost = { 1, 2, 4, 6 };

        private static ProgNode SpellNode(AbilityDef d, SpellInfo s)
        {
            int baseCost = TierCost[Mathf.Clamp(s.tier, 0, 3)] + (s.Compound ? 1 : 0) + (s.forbidden ? 2 : 0);
            int cost = Mathf.Max(1, Mathf.RoundToInt(baseCost * RZMod.Settings.spellPointCost));
            return new ProgNode { ability = d, tier = Mathf.Min(s.tier, 3), cost = cost, grimoireOnly = s.tier >= 3 || s.forbidden };
        }

        private static void AddSpellTree(List<ProgTree> trees, Pawn p, List<AbilityDef> spells, TreeKind kind, string label, Color col, System.Func<SpellInfo, bool> pick, string[] ranks)
        {
            var tr = new ProgTree { kind = kind, label = label, color = col };
            Hediff_Gate gate = ManaUtility.GateOf(p);
            foreach (AbilityDef d in spells)
            {
                SpellInfo s = d.GetModExtension<SpellInfo>();
                if (!pick(s)) continue;
                if (s.requiresDP != null && !DivineProtections.HasTrait(p, s.requiresDP)) continue;
                // Only show the compound arts and spirit arts this Gate could ever reach.
                if (kind == TreeKind.Compound && s.requires.Any(e => !gate.elements.Contains(e) && !gate.spirits.Contains(e))) continue;
                if (kind == TreeKind.Spirit && gate.spirits.Count == 0 && !gate.SpiritFriend) continue;
                tr.nodes.Add(SpellNode(d, s));
            }
            tr.tierLabels.AddRange(ranks);
            if (tr.nodes.Count > 0) trees.Add(tr);
        }

        // ───── State of a node ─────

        public enum NodeState { Learned, Open, Locked }

        public static NodeState StateOf(Pawn p, ProgTree tree, ProgNode n, out string reason)
        {
            reason = null;
            Hediff_Progress h = Of(p, true);
            if (h == null) { reason = "RZ_ProgOff".Translate(); return NodeState.Locked; }
            if (n.isPerk)
            {
                if (h.perks.Contains(n.perk)) return NodeState.Learned;
                int need = n.tier * 4 + 1;
                if (h.manaLevel < need) { reason = "RZ_NeedManaLevel".Translate(need); return NodeState.Locked; }
                if (n.tier > 0 && !tree.nodes.Any(o => o.tier == n.tier - 1 && h.perks.Contains(o.perk))) { reason = "RZ_NeedPrevCircle".Translate(); return NodeState.Locked; }
                if (h.ManaPoints < n.cost) { reason = "RZ_NeedPoints".Translate(n.cost); return NodeState.Locked; }
                return NodeState.Open;
            }
            bool has = p.abilities?.GetAbility(n.ability, true) != null;
            if (tree.kind == TreeKind.Martial)
            {
                if (MartialKnown(p, n.ability)) return NodeState.Learned;
                int melee = p.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
                // A body that learned the Flow Method on the edge of death can be taught it at any skill.
                bool awakened = n.ability == RZ_MagicDefOf.RZ_FlowMethod && RZ_MagicDefOf.RZ_FlowAwakened != null && p.health.hediffSet.HasHediff(RZ_MagicDefOf.RZ_FlowAwakened);
                if (melee < n.minMelee && !awakened) { reason = "RZ_NeedMelee".Translate(n.minMelee); return NodeState.Locked; }
                if (n.tier > 0 && !tree.nodes.Any(o => o.tier == n.tier - 1 && MartialKnown(p, o.ability))) { reason = "RZ_NeedPrevRank".Translate(); return NodeState.Locked; }
                if (h.MartialPoints < n.cost) { reason = "RZ_NeedPoints".Translate(n.cost); return NodeState.Locked; }
                return NodeState.Open;
            }
            if (tree.kind == TreeKind.Authority)
            {
                if (n.starter || h.learned.Contains(n.ability) || has) return NodeState.Learned;
                GeneDef g = tree.factor.def;
                int need = n.tier * 2 + 1;
                if (h.AuthLevel(g) < need) { reason = "RZ_NeedAuthLevel".Translate(need); return NodeState.Locked; }
                if (!tree.nodes.Any(o => o.tier == n.tier - 1 && (o.starter || h.learned.Contains(o.ability)))) { reason = "RZ_NeedPrevCircle".Translate(); return NodeState.Locked; }
                if (h.AuthPoints(g) < n.cost) { reason = "RZ_NeedPoints".Translate(n.cost); return NodeState.Locked; }
                return NodeState.Open;
            }
            // A spell.
            if (has || h.learned.Contains(n.ability)) return NodeState.Learned;
            Hediff_Gate gate = ManaUtility.GateOf(p);
            if (n.grimoireOnly && (gate == null || !gate.grimoires.Contains(n.ability))) { reason = "RZ_NeedGrimoire".Translate(); return NodeState.Locked; }
            SpellInfo s = n.ability.GetModExtension<SpellInfo>();
            if (gate == null || !gate.Knows(n.ability, s)) { reason = WhyNot(gate, s); return NodeState.Locked; }
            if (n.tier > 0 && !n.grimoireOnly && !tree.nodes.Any(o => o.tier == n.tier - 1 && p.abilities?.GetAbility(o.ability, true) != null)) { reason = "RZ_NeedPrevRank".Translate(); return NodeState.Locked; }
            if (h.ManaPoints < n.cost) { reason = "RZ_NeedPoints".Translate(n.cost); return NodeState.Locked; }
            return NodeState.Open;
        }

        private static string WhyNot(Hediff_Gate g, SpellInfo s)
        {
            if (g == null) return "RZ_NoGate".Translate();
            if (s.tier > g.MaxTier) return "RZ_NeedDeeperGate".Translate();
            if (s.tier < ManaUtility.PracticeFor.Length && g.Practice(s.PracticedElement(g)) < ManaUtility.PracticeFor[s.tier])
                return "RZ_NeedPractice".Translate(ManaUtility.Label(s.PracticedElement(g)), Mathf.FloorToInt(g.Practice(s.PracticedElement(g))), ManaUtility.PracticeFor[s.tier]);
            return "RZ_NotWithinReach".Translate();
        }

        public static bool Learn(Pawn p, ProgTree tree, ProgNode n)
        {
            if (StateOf(p, tree, n, out _) != NodeState.Open) return false;
            Hediff_Progress h = Of(p, true);
            if (n.isPerk)
            {
                h.perks.Add(n.perk);
                h.manaSpent += n.cost;
                if (n.perk == ManaPerk.WideGate) ManaUtility.GateOf(p)?.RefreshSpells(false);
            }
            else
            {
                if (!h.learned.Contains(n.ability)) h.learned.Add(n.ability);
                if (tree.kind == TreeKind.Authority) h.authSpent[tree.factor.def] = (h.authSpent.TryGetValue(tree.factor.def, out int s) ? s : 0) + n.cost;
                else if (tree.kind == TreeKind.Martial) h.martialSpent += n.cost;
                else h.manaSpent += n.cost;
                granting = true;
                try { if (p.abilities.GetAbility(n.ability, true) == null) p.abilities.GainAbility(n.ability); }
                finally { granting = false; }
            }
            if (p.Spawned && FxManager.On) FxManager.Add(p.Map, new FxSigil { at = FxAnchor.Of(p), radius = 0.9f, col = tree.color, life = 1.2f });
            return true;
        }

        // ───── Button ─────

        public static IEnumerable<Gizmo> Gizmos(Pawn p)
        {
            if (!p.IsColonistPlayerControlled || p.RaceProps?.Humanlike != true) yield break;
            bool gate = ManaUtility.GateOf(p) is Hediff_Gate g && !g.broken;
            bool trees = Applies(p) && (gate || WitchFactorUtility.FactorsOf(p).Any() || MartialAvailable(p));
            // Without trees to show, the book still holds the satchel: worth opening once there's a handful of abilities.
            if (!trees && (p.abilities?.abilities?.Count ?? 0) < 3) yield break;
            gizmoIcon ??= ContentFinder<Texture2D>.Get("ReZero/UI/Grimoire/GrimoireIcon");
            int pts = 0;
            if (trees)
            {
                Hediff_Progress h = Of(p, true);
                pts = (gate ? h.ManaPoints : 0) + WitchFactorUtility.FactorsOf(p).Sum(f => h.AuthPoints(f.def)) + (MartialAvailable(p) && MartialDefs().Any(d => !MartialKnown(p, d)) ? h.MartialPoints : 0);
            }
            yield return new Command_Action
            {
                defaultLabel = pts > 0 ? "RZ_GrimoireButtonPts".Translate(pts) : "RZ_GrimoireButton".Translate(),
                defaultDesc = "RZ_GrimoireButtonDesc".Translate(),
                icon = gizmoIcon,
                Order = -80f,
                action = () => Find.WindowStack.Add(new Window_Grimoire(p)),
            };
        }
    }

    // ───────────────────────── Patches ─────────────────────────

    [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.GainAbility))]
    public static class Patch_GainAbility_Progression
    {
        public static bool Prefix(Pawn_AbilityTracker __instance, AbilityDef def)
        {
            try { return !Progression.Blocks(__instance.pawn, def); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Progression gate failed: {e}", 0x52AC1); return true; }
        }
    }

    /// <summary>Using an Authority's art grows the bearer into it.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_Activate_AuthorityXp
    {
        public static void Postfix(Ability __instance, bool __result)
        {
            if (!__result || !Progression.Enabled) return;
            Pawn p = __instance?.pawn;
            if (!Progression.Applies(p)) return;
            Gene_WitchFactor f = WitchFactorUtility.FactorsOf(p).FirstOrDefault(x => x.def.abilities != null && x.def.abilities.Contains(__instance.def));
            if (f == null) return;
            float cd = __instance.def.cooldownTicksRange.max;
            Progression.AuthXp(p, f.def, 10f + Mathf.Clamp(cd / 300f, 0f, 30f));
        }
    }

    // ───────────────────────── Training ─────────────────────────

    /// <summary>Sit in the circle and breathe mana in and out: the Gate deepens, the elements are practised.</summary>
    public class JobDriver_TrainMana : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoCell(TargetThingA.Position, PathEndMode.OnCell);
            bool work = job.def == RZ_ProgDefOf.RZ_TrainManaWork;
            Toil t = ToilMaker.MakeToil("TrainMana");
            t.defaultCompleteMode = ToilCompleteMode.Delay;
            t.defaultDuration = job.def.joyDuration > 0 ? job.def.joyDuration : 2500;
            t.socialMode = RandomSocialMode.Off;
            t.tickIntervalAction = delta =>
            {
                Progression.Train(pawn, delta, work);
                if (!work) JoyUtility.JoyTickCheckEnd(pawn, delta, JoyTickFullJoyAction.EndJob, 1f, (Building)TargetThingA);
                if (pawn.IsHashIntervalTick(180, delta) && FxManager.On && pawn.Spawned)
                    FxManager.Add(pawn.Map, new FxWaves { at = pawn.DrawPos, col = new Color(0.55f, 0.8f, 1f, 0.6f), radius = 1.2f, count = 1 });
            };
            t.handlingFacing = true;
            yield return t;
        }
    }

    public class JoyGiver_ManaTraining : JoyGiver
    {
        public override Job TryGiveJob(Pawn pawn)
        {
            if (!Progression.CanTrain(pawn) || def.thingDefs.NullOrEmpty()) return null;
            Thing spot = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForDef(def.thingDefs[0]), PathEndMode.OnCell, TraverseParms.For(pawn), 60f,
                t => !t.IsForbidden(pawn) && pawn.CanReserve(t));
            return spot == null ? null : JobMaker.MakeJob(def.jobDef, spot);
        }
    }

    public class WorkGiver_ManaTraining : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(RZ_ProgDefOf.RZ_ManaTrainingSpot);
        public override PathEndMode PathEndMode => PathEndMode.OnCell;

        public override bool ShouldSkip(Pawn pawn, bool forced = false) => !Progression.CanTrain(pawn) || (!forced && (pawn.needs?.rest?.CurLevelPercentage ?? 1f) < 0.3f);

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false) => !t.IsForbidden(pawn) && pawn.CanReserve(t, 1, -1, null, forced);

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) => JobMaker.MakeJob(RZ_ProgDefOf.RZ_TrainManaWork, t);
    }
}
