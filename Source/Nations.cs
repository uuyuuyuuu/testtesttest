using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    public enum Nation { None, Lugunica, Vollachia, Kararagi, Gusteko, Shudraq }

    /// <summary>
    /// The Four Great Nations. Built at startup as copies of the vanilla outlander factions (so pawn groups, traders and
    /// balance keep up with vanilla), then re-dressed: swords, spears and bows instead of guns, their own names, colours,
    /// leaders, towns and people, and a little of what makes each one itself.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class NationDefs
    {
        public static readonly Dictionary<Nation, FactionDef> Defs = new Dictionary<Nation, FactionDef>();
        private static readonly Dictionary<PawnKindDef, Nation> kindNation = new Dictionary<PawnKindDef, Nation>();
        private static readonly Dictionary<PawnKindDef, string> kindRole = new Dictionary<PawnKindDef, string>();

        public static Nation Of(Faction f)
        {
            if (f?.def == null) return Nation.None;
            foreach (var kv in Defs) if (kv.Value == f.def) return kv.Key;
            return Nation.None;
        }

        public static Nation Of(Pawn p) => p?.kindDef != null && kindNation.TryGetValue(p.kindDef, out Nation n) ? n : Of(p?.Faction);
        public static string Role(Pawn p) => p?.kindDef != null && kindRole.TryGetValue(p.kindDef, out string r) ? r : null;
        public static IEnumerable<PawnKindDef> KindsOf(Nation n, params string[] roles) =>
            kindNation.Where(kv => kv.Value == n && (roles.Length == 0 || kindRole.TryGetValue(kv.Key, out string r) && roles.Contains(r))).Select(kv => kv.Key);
        public static Faction Get(Nation n) => Defs.TryGetValue(n, out FactionDef d) ? Find.FactionManager?.FirstFactionOfDef(d) : null;

        static NationDefs()
        {
            try { Build(); }
            catch (System.Exception e) { Log.Error("[Re:Zero] Building the Four Great Nations failed: " + e); }
        }

        // ───────────── cloning ─────────────

        private static T Clone<T>(T src, string defName, string label, string description) where T : Def
        {
            var c = (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(src, null);
            c.defName = defName;
            c.label = label;
            c.description = description;
            Traverse.Create(c).Field("cachedLabelCap").SetValue(default(TaggedString));
            c.generated = true;
            c.shortHash = 0;
            return c;
        }

        private static void Register<T>(T def) where T : Def, new()
        {
            if (DefDatabase<T>.GetNamedSilentFail(def.defName) != null) return;
            DefDatabase<T>.Add(def);
            try
            {
                var taken = new HashSet<ushort>(DefDatabase<T>.AllDefsListForReading.Where(d => d != def).Select(d => d.shortHash));
                AccessTools.Method(typeof(ShortHashGiver), "GiveShortHash").Invoke(null, new object[] { def, typeof(T), taken });
            }
            catch (System.Exception e) { Log.Warning("[Re:Zero] Short hash for " + def.defName + ": " + e.Message); }
        }

        // ───────────── what a medieval world carries ─────────────

        private static List<string> meleeTags, rangedTags, apparelTags;

        private static void Gear()
        {
            var melee = new HashSet<string>();
            var ranged = new HashSet<string>();
            var apparel = new HashSet<string> { "IndustrialBasic" };
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (d.techLevel > TechLevel.Medieval || d.techLevel == TechLevel.Undefined) continue;
                if (d.defName.StartsWith("RZ_")) continue;   // the mod's own named weapons and outfits are not for anyone to buy
                if (d.IsWeapon && d.weaponTags != null)
                {
                    if (d.IsMeleeWeapon) foreach (string t in d.weaponTags) melee.Add(t);
                    else if (d.IsRangedWeapon) foreach (string t in d.weaponTags) ranged.Add(t);
                }
                if (d.IsApparel && d.apparel?.tags != null)
                    foreach (string t in d.apparel.tags) apparel.Add(t);
            }
            ranged.ExceptWith(melee);
            apparel.Remove("Neolithic");   // a medieval realm, not a tribe
            meleeTags = melee.Count > 0 ? melee.ToList() : new List<string> { "MedievalMeleeDecent", "MedievalMeleeAdvanced", "NeolithicMeleeBasic" };
            rangedTags = ranged.Count > 0 ? ranged.ToList() : new List<string> { "NeolithicRangedBasic", "NeolithicRangedDecent" };
            apparelTags = apparel.ToList();
        }

        private struct NationInfo
        {
            public Nation n;
            public string defName, label, adjective, leader, desc, pawn, pawns, iconPath, namer;
            public string[] baseFactions, cultures;
            public Color c1, c2, apparel;
            public bool rough, tribal;
        }

        private static readonly NationInfo[] Infos =
        {
            new NationInfo {
                n = Nation.Lugunica, defName = "RZ_Nation_Lugunica", label = "the Dragon Kingdom of Lugunica", adjective = "Lugunican",
                leader = "elder of the council", pawn = "Lugunican", pawns = "Lugunicans", iconPath = "World/ReZero/Nations/Lugunica", cultures = new[] { "Rustican", "Astropolitan" }, namer = "RZ_NamerSettlement_Lugunica",
                baseFactions = new[] { "OutlanderCivil" },
                c1 = new Color(0.62f, 0.12f, 0.12f), c2 = new Color(0.78f, 0.62f, 0.25f), apparel = new Color(0.22f, 0.32f, 0.55f),
                desc = "A feudal monarchy held together by ancient institutions and a four-hundred-year covenant with the Divine Dragon Volcanica. Nobles rule; commoners rarely rise. The royal family has died out, and the Council of Elders is choosing a new ruler through the Royal Selection. Demi-humans and half-elves still meet old prejudice here, though it has eased.\n\nIts knights fight with sword, spear and spell. Its people want witchbeasts thinned and the Witch Cult gone, and they pay for both.",
            },
            new NationInfo {
                n = Nation.Vollachia, defName = "RZ_Nation_Vollachia", label = "the Sacred Vollachian Empire", adjective = "Vollachian",
                leader = "emperor", pawn = "Vollachian", pawns = "Vollachians", iconPath = "World/ReZero/Nations/Vollachia", cultures = new[] { "Rustican", "Corunan" }, namer = "RZ_NamerSettlement_Vollachia",
                baseFactions = new[] { "OutlanderRough", "OutlanderCivil" }, rough = true,
                c1 = new Color(0.16f, 0.16f, 0.18f), c2 = new Color(0.58f, 0.1f, 0.12f), apparel = new Color(0.3f, 0.12f, 0.12f),
                desc = "A militaristic empire where strength and pride are everything, and birth counts for nothing. Might makes right: diplomacy and succession alike come down to violence, and every change of emperor brings a civil war that its people consider simply part of being Vollachian.\n\nThe Empire respects strength above all. Beat its soldiers in battle and its opinion of you rises.",
            },
            new NationInfo {
                n = Nation.Kararagi, defName = "RZ_Nation_Kararagi", label = "the Kararagi City-States", adjective = "Kararagi",
                leader = "head of the trading houses", pawn = "Kararagian", pawns = "Kararagians", iconPath = "World/ReZero/Nations/Kararagi", cultures = new[] { "Sophian", "Rustican" }, namer = "RZ_NamerSettlement_Kararagi",
                baseFactions = new[] { "OutlanderCivil" },
                c1 = new Color(0.85f, 0.6f, 0.18f), c2 = new Color(0.55f, 0.25f, 0.12f), apparel = new Color(0.62f, 0.42f, 0.2f),
                desc = "A league of merchant cities with no central authority, built from the nations Alec Hoshin conquered four hundred years ago. Commerce is king, with no restrictions and every implication: mercenaries are hired freely, and street children can be sold to the mines. Its people speak with a lilting accent, eat food that would look familiar to anyone from Japan, and haggle over everything.\n\nIts caravans are many and well-stocked, and its requests pay in hard silver.",
            },
            new NationInfo {
                n = Nation.Gusteko, defName = "RZ_Nation_Gusteko", label = "the Holy Kingdom of Gusteko", adjective = "Gustekan",
                leader = "pontiff", pawn = "Gustekan", pawns = "Gustekans", iconPath = "World/ReZero/Nations/Gusteko", cultures = new[] { "Rustican", "Corunan" }, namer = "RZ_NamerSettlement_Gusteko",
                baseFactions = new[] { "OutlanderCivil" },
                c1 = new Color(0.82f, 0.88f, 0.95f), c2 = new Color(0.35f, 0.55f, 0.78f), apparel = new Color(0.85f, 0.88f, 0.92f),
                desc = "A barren, snow-covered theocracy run by the Gustekan Church, which worships the spirits of the world. On the surface it outlaws slavery and racial prejudice. In truth prejudice is common, slavery is an unspoken secret, and the Church is violent towards anyone it calls a heretic: elves, half-elves, and the black-haired most of all.\n\nGusteko sits on the largest deposits of magic ore in the world, and many of its faithful are bound to spirits.",
            },
            new NationInfo {
                n = Nation.Shudraq, defName = "RZ_Shudraq", label = "the People of Shudraq", adjective = "Shudraqian",
                leader = "chief", pawn = "Shudraqian", pawns = "Shudraqians", iconPath = "World/ReZero/Nations/Shudraq", cultures = new[] { "Corunan" }, namer = "RZ_NamerSettlement_Shudraq",
                baseFactions = new[] { "TribeCivil", "TribeRough" }, tribal = true,
                c1 = new Color(0.55f, 0.35f, 0.2f), c2 = new Color(0.2f, 0.45f, 0.25f), apparel = new Color(0.45f, 0.32f, 0.2f),
                desc = "A forest tribe of the Vollachian Empire's far south, in the Buddheim Jungle: women warriors with great bows, painted skin, and enormous pride. They value commitment above everything, and test outsiders with the Lifeblood Ritual: hunting the forest's greatest danger together. Their chief, Mizelda, rules with her sister Taritta at her side.\n\nThey owe their loyalty to whoever passes the ritual, and to the Imperial bloodline that once made a promise to them.",
            },
        };

        // Base pawn kind defName -> role key, and its label in each nation (Lugunica, Vollachia, Kararagi, Gusteko).
        private static readonly Dictionary<string, (string role, string[] labels)> Roles = new Dictionary<string, (string, string[])>
        {
            { "Villager", ("commoner", new[] { "commoner", "imperial subject", "townsperson", "pilgrim" }) },
            { "Town_Guard", ("guard", new[] { "royal guard", "imperial soldier", "Iron Fang mercenary", "church knight" }) },
            { "Town_Trader", ("trader", new[] { "merchant", "imperial quartermaster", "trading-house merchant", "Church almoner" }) },
            { "Town_Councilman", ("noble", new[] { "noble", "Vollachian general", "merchant prince", "cardinal" }) },
            { "Mercenary_Slasher", ("blade", new[] { "knight", "imperial swordsman", "ronin blade", "inquisitor" }) },
            { "Mercenary_Gunner", ("mage", new[] { "court mage", "imperial sorcerer", "hired mage", "spirit priest" }) },
            { "Mercenary_Sniper", ("archer", new[] { "longbowman", "imperial archer", "Iron Fang archer", "Church archer" }) },
            { "Mercenary_Heavy", ("heavy", new[] { "heavy knight", "imperial ironclad", "Iron Fang brute", "templar" }) },
            { "Mercenary_Elite", ("elite", new[] { "Royal Guard captain", "Nine Divine General's retainer", "Iron Fang captain", "holy knight" }) },
            { "Grenadier_Destructive", ("mage", new[] { "fire mage", "imperial fire-caster", "fire-stone thrower", "flame priest" }) },
            { "Grenadier_EMP", ("mage", new[] { "battle mage", "imperial battle-caster", "hired caster", "spirit priest" }) },
            { "Grenadier_Smoke", ("mage", new[] { "mist mage", "imperial mist-caster", "smoke caster", "spirit priest" }) },
            { "PirateBoss", ("elite", new[] { "Royal Guard captain", "Nine Divine General", "Iron Fang captain", "holy knight" }) },
        };

        private static void Build()
        {
            Gear();
            foreach (NationInfo info in Infos)
            {
                FactionDef src = info.baseFactions.Select(n => DefDatabase<FactionDef>.GetNamedSilentFail(n)).FirstOrDefault(d => d != null) ?? FactionDefOf.OutlanderCivil;
                if (src == null) continue;
                var cloned = new Dictionary<PawnKindDef, PawnKindDef>();
                PawnKindDef Map(PawnKindDef k)
                {
                    if (k == null || k.RaceProps == null || !k.RaceProps.Humanlike) return k;   // pack animals stay as they are
                    if (cloned.TryGetValue(k, out PawnKindDef c)) return c;
                    c = KindFor(info, k);
                    cloned[k] = c;
                    return c;
                }

                FactionDef f = Clone(src, info.defName, info.label, info.desc);
                f.modExtensions = null;
                f.fixedName = null;
                f.factionNameMaker = DefDatabase<RulePackDef>.GetNamedSilentFail(info.namer.Replace("Settlement", "Faction")) ?? src.factionNameMaker;
                f.settlementNameMaker = DefDatabase<RulePackDef>.GetNamedSilentFail(info.namer) ?? src.settlementNameMaker;
                f.fixedName = info.label.CapitalizeFirst();
                f.leaderTitle = info.leader;
                f.leaderTitleFemale = null;
                f.pawnSingular = info.pawn;
                f.pawnsPlural = info.pawns;
                f.techLevel = info.tribal ? TechLevel.Neolithic : TechLevel.Medieval;
                f.canSiege = false;   // nobody here digs sandbag forts and mortar pits
                f.categoryTag = "RZ_GreatNation";
                f.colorSpectrum = new List<Color> { info.c1, info.c2 };
                if (ContentFinder<Texture2D>.Get(info.iconPath, false) != null) f.factionIconPath = info.iconPath;
                Traverse.Create(f).Field("factionIcon").SetValue(null);
                f.hidden = false;
                f.permanentEnemy = false;
                f.naturalEnemy = info.rough;
                f.requiredCountAtGameStart = RZMod.Settings.nations ? 1 : 0;
                f.startingCountAtWorldCreation = RZMod.Settings.nations ? 1 : 0;
                f.maxConfigurableAtWorldCreation = 1;
                f.displayInFactionSelection = true;
                f.canMakeRandomly = false;
                f.xenotypeSet = null;
                f.requiredMemes = null;
                // Pin a vanilla culture, so a nation never draws some other mod's culture (and its naming rules) at random.
                List<CultureDef> cultures = info.cultures.Select(c => DefDatabase<CultureDef>.GetNamedSilentFail(c)).Where(c => c != null).ToList();
                f.allowedCultures = cultures.Count > 0 ? cultures : src.allowedCultures;
                if (info.n == Nation.Gusteko)
                    // Snowy, but not the ice sheet: towns need some kind of summer.
                    f.minSettlementTemperatureChanceCurve = new SimpleCurve { new CurvePoint(-50f, 0f), new CurvePoint(-38f, 0.05f), new CurvePoint(-28f, 1f), new CurvePoint(-2f, 1f), new CurvePoint(6f, 0.25f), new CurvePoint(20f, 0.03f) };
                if (info.n == Nation.Shudraq)
                    f.minSettlementTemperatureChanceCurve = new SimpleCurve { new CurvePoint(-10f, 0f), new CurvePoint(5f, 0.6f), new CurvePoint(15f, 1f) };
                if (info.n == Nation.Kararagi)
                    f.minSettlementTemperatureChanceCurve = new SimpleCurve { new CurvePoint(-20f, 0.05f), new CurvePoint(0f, 0.6f), new CurvePoint(10f, 1f) };

                f.basicMemberKind = Map(src.basicMemberKind ?? PawnKindDefOf.Villager);
                if (src.fixedLeaderKinds != null) f.fixedLeaderKinds = src.fixedLeaderKinds.Select(Map).ToList();
                if (src.pawnGroupMakers != null)
                    f.pawnGroupMakers = src.pawnGroupMakers.Select(g => new PawnGroupMaker
                    {
                        kindDef = g.kindDef,
                        commonality = g.commonality,
                        options = g.options?.Select(o => new PawnGenOption { kind = Map(o.kind), selectionWeight = o.selectionWeight }).ToList() ?? new List<PawnGenOption>(),
                        traders = g.traders?.Select(o => new PawnGenOption { kind = Map(o.kind), selectionWeight = o.selectionWeight }).ToList() ?? new List<PawnGenOption>(),
                        carriers = g.carriers?.Select(o => new PawnGenOption { kind = Map(o.kind), selectionWeight = o.selectionWeight }).ToList() ?? new List<PawnGenOption>(),
                        guards = g.guards?.Select(o => new PawnGenOption { kind = Map(o.kind), selectionWeight = o.selectionWeight }).ToList() ?? new List<PawnGenOption>(),
                    }).ToList();
                // Vollachia rules the sky: its raids bring flying dragons, tamed for war.
                PawnKindDef flyer = DefDatabase<PawnKindDef>.GetNamedSilentFail("RZ_FlyingDragon");
                if (info.n == Nation.Vollachia && flyer != null && f.pawnGroupMakers != null)
                    foreach (PawnGroupMaker g in f.pawnGroupMakers.Where(g => g.kindDef == PawnGroupKindDefOf.Combat))
                        g.options.Add(new PawnGenOption { kind = flyer, selectionWeight = 1.2f });
                f.caravanTraderKinds = src.caravanTraderKinds?.Select(t => Trader(info, t)).ToList() ?? new List<TraderKindDef>();
                f.visitorTraderKinds = src.visitorTraderKinds?.Select(t => Trader(info, t)).ToList() ?? new List<TraderKindDef>();
                f.baseTraderKinds = src.baseTraderKinds?.Select(t => Trader(info, t)).ToList() ?? new List<TraderKindDef>();
                Defs[info.n] = f;
                Register(f);
            }
        }

        private static PawnKindDef KindFor(NationInfo info, PawnKindDef k)
        {
            Roles.TryGetValue(k.defName, out var role);
            string label = role.labels != null && (int)info.n - 1 < role.labels.Length ? role.labels[(int)info.n - 1] : info.adjective + " " + k.label;
            if (role.role == "commoner" || role.role == "trader" || role.role == "blade" && info.n == Nation.Lugunica)
                label = info.adjective + " " + label;
            PawnKindDef c = Clone(k, k.defName + "_" + info.n, label, k.description);
            c.modExtensions = null;
            bool ranged = k.weaponTags != null && k.weaponTags.Any(t => !meleeTags.Contains(t)) && role.role != "blade" && role.role != "heavy";
            if (role.role == "mage") ranged = true;
            c.weaponTags = new List<string>(ranged ? rangedTags : meleeTags);
            c.apparelTags = new List<string>(apparelTags);
            if (info.tribal)
            {
                // The Shudraq: a tribe of women warriors, bows first, in their own tribal dress.
                c.apparelTags.Add("Neolithic");
                c.fixedGender = Gender.Female;
                if (!ranged && role.role == null && k.weaponTags != null) c.weaponTags = new List<string>(k.weaponTags);
            }
            c.apparelColor = info.apparel;
            c.techHediffsChance = 0f;
            c.techHediffsTags = null;
            c.techHediffsRequired = null;
            c.apparelRequired = null;
            c.weaponMoney = new FloatRange(Mathf.Max(80f, k.weaponMoney.min), Mathf.Max(200f, k.weaponMoney.max));
            c.label = label;
            c.labelPlural = null;
            Traverse.Create(c).Field("cachedLabelCap").SetValue(default(TaggedString));
            Register(c);
            kindNation[c] = info.n;
            kindRole[c] = role.role ?? "commoner";
            return c;
        }

        private static readonly Dictionary<TraderKindDef, TraderKindDef> traderCache = new Dictionary<TraderKindDef, TraderKindDef>();

        private static TraderKindDef Trader(NationInfo info, TraderKindDef t)
        {
            if (t == null) return null;
            TraderKindDef c = Clone(t, t.defName + "_" + info.n, t.label, t.description);
            c.stockGenerators = new List<StockGenerator>(t.stockGenerators ?? new List<StockGenerator>());
            void Stock(string def, IntRange n)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(def);
                if (d == null) return;
                var g = new StockGenerator_SingleDef { countRange = n };
                Traverse.Create(g).Field("thingDef").SetValue(d);
                c.stockGenerators.Add(g);
            }
            // Everyone pays for witchbeast horns.
            Stock("RZ_WitchbeastHorn", new IntRange(0, 0));
            switch (info.n)
            {
                case Nation.Gusteko:
                    Stock("RZ_MagicStone", new IntRange(15, 45));
                    Stock("RZ_MagicCrystal", new IntRange(2, 6));
                    Stock("RZ_SteelGloves", new IntRange(0, 2));
                    Stock("RZ_MuskrimPowder", new IntRange(2, 8));
                    break;
                case Nation.Kararagi:
                    Stock("RZ_Mayonnaise", new IntRange(0, 6));
                    Stock("RZ_TartarSauce", new IntRange(0, 6));
                    Stock("RZ_MagicStone", new IntRange(5, 15));
                    Stock("RZ_Grimoire_Fire", new IntRange(0, 1));
                    Stock("RZ_Grimoire_Wind", new IntRange(0, 1));
                    Stock("RZ_Daisukiyaki", new IntRange(2, 8));
                    Stock("RZ_Sai", new IntRange(0, 2));
                    Stock("RZ_GateOrgan", new IntRange(0, 1));   // in Kararagi, anything is for sale
                    break;
                case Nation.Lugunica:
                    Stock("RZ_Grimoire_Water", new IntRange(0, 1));
                    Stock("RZ_NightBanishingStone", new IntRange(0, 2));
                    Stock("RZ_AncestralBone", new IntRange(0, 1));
                    Stock("RZ_MagicStone", new IntRange(5, 12));
                    break;
                case Nation.Vollachia:
                    Stock("RZ_Grimoire_Earth", new IntRange(0, 1));
                    Stock("RZ_BlueDragonSword", new IntRange(0, 1));
                    Stock("RZ_Liuyedao", new IntRange(1, 3));
                    Stock("RZ_LamiaFan", new IntRange(0, 1));
                    Stock("RZ_DragonBoneFlute", new IntRange(0, 1));
                    Stock("RZ_LionKnightMace", new IntRange(0, 1));
                    Stock("RZ_PruningShears", new IntRange(0, 2));
                    Stock("RZ_ThreadRing", new IntRange(0, 5));   // from the shinobi village
                    break;
            }
            Register(c);
            return c;
        }

        // ───────────── people ─────────────

        /// <summary>
        /// A medieval world's people don't carry shield belts, flak vests or rifles, whatever another mod's tags let the
        /// generator hand them. Anything past medieval comes off; plain industrial clothing (shirts, trousers, dusters) stays.
        /// Ranged guns are swapped for a bow, other modern weapons for a blade. The mod's own named gear is left alone.
        /// </summary>
        public static void Medievalize(Pawn p)
        {
            try
            {
                if (p.apparel != null)
                    foreach (Apparel a in p.apparel.WornApparel.ToList())
                        if (TooModern(a.def)) p.apparel.Remove(a);
                if (p.inventory != null)
                    foreach (Thing t in p.inventory.innerContainer.ToList())
                        if ((t.def.IsWeapon || t.def.IsApparel) && TooModern(t.def)) t.Destroy();
                ThingWithComps w = p.equipment?.Primary;
                if (w != null && TooModern(w.def))
                {
                    bool ranged = w.def.IsRangedWeapon;
                    p.equipment.DestroyAllEquipment();
                    ThingDef rep = ranged ? Replacement(rangedTags) : null;
                    rep ??= Replacement(meleeTags);
                    if (rep != null) p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(rep, GenStuff.RandomStuffFor(rep)));
                }
            }
            catch (System.Exception e) { Log.ErrorOnce("[Re:Zero] Medievalising a nation's pawn: " + e.Message, 0x52CA9); }
        }

        private static readonly Dictionary<ThingDef, bool> modern = new Dictionary<ThingDef, bool>();

        public static bool TooModern(ThingDef d)
        {
            if (d == null || d.defName.StartsWith("RZ_")) return false;
            if (modern.TryGetValue(d, out bool m)) return m;
            m = d.techLevel >= TechLevel.Spacer
                || d.comps != null && d.comps.Any(c => c.compClass != null && (c.compClass.Name.Contains("Shield") || c.compClass.Name.Contains("Reloadable") && d.IsApparel))
                || d.techLevel == TechLevel.Industrial && (d.IsWeapon
                    || d.IsApparel && (d.apparel?.tags == null || !d.apparel.tags.Contains("IndustrialBasic") || d.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp) > 0.25f));
            modern[d] = m;
            return m;
        }

        private static ThingDef Replacement(List<string> tags)
        {
            if (tags == null) return null;
            return DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.IsWeapon && d.weaponTags != null && !d.defName.StartsWith("RZ_")
                    && d.techLevel <= TechLevel.Medieval && d.techLevel != TechLevel.Undefined && d.weaponTags.Any(tags.Contains) && d.tradeability != Tradeability.None)
                .RandomElementWithFallback();
        }

        /// <summary>Who a nation's people are, beyond their gear: casters, spirit contracts, divine protections, temperament.</summary>
        public static void Flavor(Pawn p)
        {
            Nation n = Of(p);
            if (n == Nation.None || p.RaceProps?.Humanlike != true) return;
            Medievalize(p);
            string role = Role(p) ?? "commoner";
            bool fighter = role != "commoner" && role != "trader" || n == Nation.Shudraq && role != "trader";
            float caster = role == "mage" ? 0.9f : role == "elite" || role == "noble" ? 0.25f : fighter ? 0.04f : 0f;
            if (n == Nation.Gusteko && (role == "mage" || role == "elite")) caster += 0.1f;
            if (RZMod.Settings.mana && Rand.Chance(caster) && ManaUtility.Eligible(p)) ManaUtility.MakeCaster(p, role == "mage" || role == "elite" ? 2 : 1);

            if (p.skills != null && fighter)
            {
                SkillRecord melee = p.skills.GetSkill(SkillDefOf.Melee);
                if (melee != null && !melee.TotallyDisabled)
                {
                    int bonus = n == Nation.Vollachia ? 5 : role == "elite" ? 4 : role == "blade" || role == "heavy" ? 2 : 0;
                    melee.Level = Mathf.Min(20, melee.Level + bonus);
                }
                // The Shudraq live by the great bow.
                SkillRecord shoot = n == Nation.Shudraq ? p.skills.GetSkill(SkillDefOf.Shooting) : null;
                if (shoot != null && !shoot.TotallyDisabled) shoot.Level = Mathf.Min(20, shoot.Level + 5);
            }
            if (p.story?.traits != null && p.story.traits.allTraits.Count < 4)
            {
                TraitDef t = null;
                switch (n)
                {
                    case Nation.Lugunica: if (fighter && Rand.Chance(0.35f)) t = RZ_TraitDefOf90.RZ_T_Knightly; break;
                    case Nation.Kararagi: if (Rand.Chance(role == "trader" || role == "noble" ? 0.7f : 0.2f)) t = RZ_TraitDefOf90.RZ_T_KararagiMerchant; break;
                    case Nation.Gusteko: if (Rand.Chance(0.3f)) t = Rand.Bool ? RZ_TraitDefOf90.RZ_T_WitchFearing : RZ_TraitDefOf90.RZ_T_OdSensitive; break;
                    case Nation.Vollachia: if (fighter && Rand.Chance(0.2f)) t = RZ_TraitDefOf90.RZ_T_BeastHunter; break;
                    case Nation.Shudraq: if (Rand.Chance(0.3f)) t = RZ_TraitDefOf90.RZ_T_BeastHunter; break;
                }
                if (t != null && !p.story.traits.HasTrait(t) && !p.story.traits.allTraits.Any(x => x.def.ConflictsWith(t)))
                    p.story.traits.GainTrait(new Trait(t));
            }
            // Gusteko's faithful are bound to spirits.
            if (n == Nation.Gusteko && Rand.Chance(role == "mage" || role == "elite" ? 0.6f : 0.15f))
            {
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g != null && g.elements.Count > 0 && g.SpiritUser)
                {
                    ManaElement e = g.elements.RandomElement();
                    if (!g.spirits.Contains(e)) g.spirits.Add(e);
                    g.RefreshSpells(false);
                }
            }
            // The occasional Divine Protection among the realm's knights and generals.
            if ((role == "elite" || role == "noble") && Rand.Chance(0.25f)) DivineProtections.Roll(p);
            Bloodlines.Roll(p, n, role);
            SideStories.NationFlavor(p, n, role, fighter);
        }
    }

    /// <summary>Medieval towns are walled with timber and stone, not sandbags and turrets.</summary>
    [HarmonyPatch(typeof(RimWorld.BaseGen.SymbolResolver_Settlement), nameof(RimWorld.BaseGen.SymbolResolver_Settlement.Resolve))]
    public static class Patch_NationSettlementDefense
    {
        public static void Prefix(ref RimWorld.BaseGen.ResolveParams rp)
        {
            if (NationDefs.Of(rp.faction) == Nation.None) return;
            rp.edgeDefenseWidth = 0;
            rp.edgeDefenseTurretsCount = 0;
            rp.edgeDefenseMortarsCount = 0;
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_NationPawns
    {
        public static void Postfix(Pawn __result)
        {
            if (__result == null || NationDefs.Defs.Count == 0) return;
            try { NationDefs.Flavor(__result); }
            catch (System.Exception e) { Log.ErrorOnce("[Re:Zero] Nation flavour failed: " + e, 0x52C92); }
        }
    }

    /// <summary>
    /// The nations in a running world: added to saves made before they existed, and the way each of them feels about the
    /// colony shifting with what it does.
    /// </summary>
    public class NationsComponent : GameComponent
    {
        private int vollachiaRespect;

        public NationsComponent(Game game) { }
        public static NationsComponent I => Current.Game?.GetComponent<NationsComponent>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref vollachiaRespect, "vollachiaRespect");
        }

        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(() => { Ensure(); Relocate(); });

        /// <summary>A town needs at least one month warm enough to grow anything. (Some world-map mods also choke on tiles without one.)</summary>
        public static bool Livable(PlanetTile t)
        {
            try { return GenTemperature.TwelfthsInAverageTemperatureRange(t, 6f, 42f).Count > 0; }
            catch { return true; }
        }

        /// <summary>Earlier versions could put Gustekan towns on the ice sheet. Move any such town to somewhere with a summer.</summary>
        private static void Relocate()
        {
            if (Find.World == null) return;
            foreach (Settlement s in Find.WorldObjects.Settlements.ToList())
            {
                if (s.HasMap || NationDefs.Of(s.Faction) == Nation.None || Livable(s.Tile)) continue;
                try
                {
                    PlanetTile tile = TileFinder.RandomSettlementTileFor(s.Faction, false, Livable);
                    if (!tile.Valid) continue;
                    Settlement n = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
                    n.SetFaction(s.Faction);
                    n.Tile = tile;
                    n.Name = s.Name;
                    s.Destroy();
                    Find.WorldObjects.Add(n);
                }
                catch (System.Exception e) { Log.Warning("[Re:Zero] Could not move " + s.Label + ": " + e.Message); }
            }
        }
        public override void StartedNewGame() => LongEventHandler.ExecuteWhenFinished(Ensure);

        private static void Ensure()
        {
            if (!RZMod.Settings.nations || Find.World == null) return;
            foreach (var kv in NationDefs.Defs)
            {
                if (Find.FactionManager.FirstFactionOfDef(kv.Value) != null) continue;
                try
                {
                    Faction f = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(kv.Value));
                    Find.FactionManager.Add(f);
                    int towns = Rand.RangeInclusive(3, 5);
                    for (int i = 0; i < towns; i++)
                    {
                        PlanetTile tile = TileFinder.RandomSettlementTileFor(f, false, Livable);
                        if (!tile.Valid) continue;
                        Settlement s = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
                        s.SetFaction(f);
                        s.Tile = tile;
                        s.Name = SettlementNameGenerator.GenerateSettlementName(s, kv.Value.settlementNameMaker);
                        Find.WorldObjects.Add(s);
                    }
                    Log.Message("[Re:Zero] Added " + f.Name + " to this world.");
                }
                catch (System.Exception e) { Log.Warning("[Re:Zero] Could not add " + kv.Value.label + " to this world: " + e.Message); }
            }
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % GenDate.TicksPerDay != 4321 || !RZMod.Settings.nations || !RZMod.Settings.nationDrift) return;
            try { Daily(); }
            catch (System.Exception e) { Log.ErrorOnce("[Re:Zero] Nation drift failed: " + e, 0x52C93); }
        }

        /// <summary>
        /// Lugunica warms to a colony sheltering a Royal Selection candidate; Gusteko's Church cools on one that shelters
        /// heretics (half-elves and the black-haired), though never below open contempt on that alone.
        /// </summary>
        private static void Daily()
        {
            List<Pawn> col = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.ToList();
            Faction lug = NationDefs.Get(Nation.Lugunica), gus = NationDefs.Get(Nation.Gusteko);
            if (lug != null && !lug.HostileTo(Faction.OfPlayer) && col.Any(Insignia.Chosen) && lug.GoodwillWith(Faction.OfPlayer) < 75)
                lug.TryAffectGoodwillWith(Faction.OfPlayer, 1, false, false);
            if (gus != null && gus.GoodwillWith(Faction.OfPlayer) > -40 && col.Any(Gusteko.Heretic))
                gus.TryAffectGoodwillWith(Faction.OfPlayer, -1, false, false);
        }

        /// <summary>Vollachia respects strength: every soldier the colony beats raises the Empire's opinion of it, a little.</summary>
        public static void OnKill(Pawn victim, DamageInfo? dinfo)
        {
            if (!RZMod.Settings.nations || NationDefs.Of(victim) != Nation.Vollachia) return;
            if (!(dinfo?.Instigator is Pawn k) || k.Faction != Faction.OfPlayer) return;
            NationsComponent c = I;
            Faction v = NationDefs.Get(Nation.Vollachia);
            if (c == null || v == null || c.vollachiaRespect >= 40) return;
            c.vollachiaRespect++;
            v.TryAffectGoodwillWith(Faction.OfPlayer, 1, false, false);
            if (c.vollachiaRespect % 10 == 0) Messages.Message("RZ_Nation_VollachiaRespect".Translate(v.Name), MessageTypeDefOf.PositiveEvent, false);
        }
    }

    public static class Gusteko
    {
        public static bool Heretic(Pawn p)
        {
            if (p?.story == null) return false;
            if (HalfElf.Is(p)) return true;
            if (p.genes?.Xenotype != null && p.genes.Xenotype.defName.ToLowerInvariant().Contains("elf")) return true;
            Color.RGBToHSV(p.story.HairColor, out _, out _, out float v);
            return v < 0.16f;
        }
    }

    /// <summary>A Gustekan looks at a half-elf or someone with black hair and sees a heretic.</summary>
    public class ThoughtWorker_GustekanHeresy : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!RZMod.Settings.nations || !p.RaceProps.Humanlike || !other.RaceProps.Humanlike) return false;
            if (NationDefs.Of(p) != Nation.Gusteko || NationDefs.Of(other) == Nation.Gusteko) return false;
            return Gusteko.Heretic(other);
        }
    }
}
