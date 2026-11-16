using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// The mod settings, in tabs: General, Authorities, Return by Death, Mana &amp; Magic, Blessings &amp; Curses,
    /// World and Items. Each tab is two columns in its own scroll view.
    /// </summary>
    public static class SettingsWindow
    {
        private enum Tab { General, Authorities, RBD, Magic, Gifts, World, Items }

        private static Tab tab = Tab.General;
        private static readonly Dictionary<Tab, Vector2> scroll = new Dictionary<Tab, Vector2>();
        private static readonly Dictionary<Tab, float> height = new Dictionary<Tab, float>();

        public static void Draw(Rect inRect, RZSettings s)
        {
            var tabs = new List<TabRecord>();
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                Tab tt = t;
                tabs.Add(new TabRecord(("RZ_Tab_" + t).Translate(), () => tab = tt, tab == tt));
            }
            Rect body = new Rect(inRect.x, inRect.y + 34f, inRect.width, inRect.height - 34f - 38f);
            Widgets.DrawMenuSection(body);
            TabDrawer.DrawTabs(body, tabs);

            Rect inner = body.ContractedBy(10f);
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 20f), ("RZ_TabDesc_" + tab).Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            inner.yMin += 22f;

            if (!scroll.ContainsKey(tab)) scroll[tab] = Vector2.zero;
            if (!height.ContainsKey(tab)) height[tab] = 1400f;
            Rect view = new Rect(0f, 0f, inner.width - 18f, height[tab]);
            Vector2 sp = scroll[tab];
            Widgets.BeginScrollView(inner, ref sp, view);
            scroll[tab] = sp;
            var l = new Listing_Standard { ColumnWidth = (view.width - 30f) / 2f };
            l.Begin(view);
            float h1, h2;
            switch (tab)
            {
                case Tab.General: General(l, s, out h1, out h2); break;
                case Tab.Authorities: Authorities(l, s, out h1, out h2); break;
                case Tab.RBD: RBD(l, s, out h1, out h2); break;
                case Tab.Magic: Magic(l, s, out h1, out h2); break;
                case Tab.Gifts: Gifts(l, s, out h1, out h2); break;
                case Tab.World: World(l, s, out h1, out h2); break;
                default: Items(l, s, out h1, out h2); break;
            }
            height[tab] = Mathf.Max(h1, h2) + 30f;
            l.End();
            Widgets.EndScrollView();

            Rect foot = new Rect(inRect.x, inRect.yMax - 32f, 220f, 30f);
            if (Widgets.ButtonText(foot, "RZ_Set_ResetAll".Translate()))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RZ_Set_ResetAllConfirm".Translate(), () => ResetAll(s), true));
        }

        private static void ResetAll(RZSettings s)
        {
            var fresh = new RZSettings();
            foreach (System.Reflection.FieldInfo f in typeof(RZSettings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                object v = f.GetValue(fresh);
                if (v is List<string> list) v = new List<string>(list);
                f.SetValue(s, v);
            }
        }

        // ── Pieces ──

        private static void Section(Listing_Standard l, string key)
        {
            l.Gap(6f);
            Text.Font = GameFont.Medium;
            l.Label(key.Translate());
            Text.Font = GameFont.Small;
            l.GapLine(6f);
        }

        private static string Desc(string key) => (key + "Desc").CanTranslate() ? (key + "Desc").Translate().ToString() : null;

        private static void Check(Listing_Standard l, string key, ref bool v) => l.CheckboxLabeled(key.Translate(), ref v, Desc(key));

        private static float Pct(Listing_Standard l, string key, float v, float min, float max, float step = 0.05f)
        {
            l.Label(key.Translate(v.ToStringPercent(step < 0.01f ? "0.0" : "0")), tooltip: Desc(key));
            return Mathf.Round(l.Slider(v, min, max) / step) * step;
        }

        private static float Num(Listing_Standard l, string key, float v, float min, float max, float step, string fmt = "0.#")
        {
            l.Label(key.Translate(v.ToString(fmt)), tooltip: Desc(key));
            return Mathf.Round(l.Slider(v, min, max) / step) * step;
        }

        private static int Int(Listing_Standard l, string key, int v, int min, int max)
        {
            l.Label(key.Translate(v), tooltip: Desc(key));
            return Mathf.RoundToInt(l.Slider(v, min, max));
        }

        private static void Choice<T>(Listing_Standard l, string key, string prefix, T current, Action<T> set)
        {
            if (l.ButtonTextLabeled(key.Translate(), (prefix + current).Translate()))
                Find.WindowStack.Add(new FloatMenu(Enum.GetValues(typeof(T)).Cast<T>().Select(v => new FloatMenuOption((prefix + v).Translate(), () => set(v))).ToList()));
        }

        private static void Split(Listing_Standard l, out float h1)
        {
            h1 = l.CurHeight;
            l.NewColumn();
        }

        // ── Tabs ──

        private static void General(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderDifficulty");
            s.difficulty = Pct(l, "RZ_Set_Difficulty", s.difficulty, 0.25f, 2f);
            s.cultStrength = Pct(l, "RZ_Set_CultStrength", s.cultStrength, 0.25f, 2f);
            Section(l, "RZ_Set_HeaderStrain");
            s.strainGainMultiplier = Pct(l, "RZ_Set_StrainGain", s.strainGainMultiplier, 0f, 3f);
            s.strainRecoveryMultiplier = Pct(l, "RZ_Set_StrainRecovery", s.strainRecoveryMultiplier, 0.1f, 5f);
            Check(l, "RZ_Set_Backlash", ref s.overflowBacklash);
            Check(l, "RZ_Set_MultiSin", ref s.allowMultipleSins);
            Check(l, "RZ_Set_Letters", ref s.lettersOnGrant);
            Section(l, "RZ_Set_HeaderCompat");
            Check(l, "RZ_Set_Compat", ref s.compatibility);
            if (s.compatibility)
            {
                s.compatThreshold = Num(l, "RZ_Set_CompatThreshold", s.compatThreshold, 0f, 8f, 0.5f);
                s.incompatStrainFactor = Pct(l, "RZ_Set_IncompatStrain", s.incompatStrainFactor, 1f, 3f);
                s.attunementRate = Pct(l, "RZ_Set_Attunement", s.attunementRate, 0f, 3f);
            }
            Split(l, out h1);
            Section(l, "RZ_Set_HeaderEffects");
            if (l.ButtonTextLabeled("RZ_Set_FxLevel".Translate(), ("RZ_Fx_" + s.fxLevel).Translate()))
                Find.WindowStack.Add(new FloatMenu(new[] { 2, 1, 0 }.Select(v => new FloatMenuOption(("RZ_Fx_" + v).Translate(), () => s.fxLevel = v)).ToList()));
            l.CheckboxLabeled("RZ_Set_Sfx".Translate(), ref s.sfx, "RZ_Set_SfxDesc".Translate());
            l.CheckboxLabeled("RZ_Set_SatchelOther".Translate(), ref s.satchelOtherMods, "RZ_Set_SatchelOtherDesc".Translate());
            Choice(l, "RZ_Set_HandVisibility", "RZ_Hands_", s.handVisibility, v => s.handVisibility = v);
            Section(l, "RZ_Set_HeaderEnemies");
            Check(l, "RZ_Set_EnemyMagic", ref s.enemyMagic);
            h2 = l.CurHeight;
        }

        private static void Authorities(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderSins");
            foreach (SinDef sin in SinDef.AllInOrder)
            {
                bool on = s.SinEnabled(sin);
                bool was = on;
                l.CheckboxLabeled(sin.LabelCap, ref on, "RZ_Set_SinToggleDesc".Translate(sin.label));
                if (on != was) { if (on) s.disabledSins.Remove(sin.defName); else s.disabledSins.Add(sin.defName); }
            }
            Section(l, "RZ_Set_HeaderGreed");
            s.littleKingMaxHosts = Int(l, "RZ_Set_MaxHosts", s.littleKingMaxHosts, 1, 20);
            s.secondShiftMinOpinion = Int(l, "RZ_Set_MinOpinion", s.secondShiftMinOpinion, -20, 80);
            Section(l, "RZ_Set_HeaderSloth");
            Check(l, "RZ_Set_HeirName", ref s.heirTakesName);
            Section(l, "RZ_Set_HeaderWrath");
            Check(l, "RZ_Set_WrathDisasters", ref s.wrathDisasters);
            Check(l, "RZ_Set_WrathCantHurt", ref s.wrathCantHurt);
            s.wrathDebtMultiplier = Pct(l, "RZ_Set_WrathDebt", s.wrathDebtMultiplier, 0f, 3f);
            s.wrathLocalShare = Pct(l, "RZ_Set_WrathLocal", s.wrathLocalShare, 0f, 1f);
            Split(l, out h1);
            Section(l, "RZ_Set_HeaderGluttony");
            Choice(l, "RZ_Set_EatPermanence", "RZ_Perm_", s.eatPermanence, v => { s.eatPermanence = v; GluttonyUtility.ApplyCurability(); });
            if (s.eatPermanence == EatPermanence.Fades) s.eatFadeDays = Num(l, "RZ_Set_EatFade", s.eatFadeDays, 1f, 60f, 1f, "0");
            Choice(l, "RZ_Set_OverwriteMode", "RZ_Overwrite_", s.overwriteMode, v => s.overwriteMode = v);
            if (s.overwriteMode == OverwriteMode.Soft) s.overwriteFadeDays = Num(l, "RZ_Set_OverwriteFade", s.overwriteFadeDays, 1f, 30f, 1f, "0");
            Check(l, "RZ_Set_OverwriteRename", ref s.overwriteRenames);
            s.overwriteRatio = Num(l, "RZ_Set_OverwriteRatio", s.overwriteRatio, 1f, 3f, 0.05f, "0.00");
            s.refuseRatio = Mathf.Max(s.overwriteRatio + 0.05f, Num(l, "RZ_Set_RefuseRatio", s.refuseRatio, 1.1f, 5f, 0.05f, "0.00"));
            s.aliasChance = Pct(l, "RZ_Set_AliasChance", s.aliasChance, 0f, 0.6f, 0.01f);
            s.daysToConfessName = Num(l, "RZ_Set_Confess", s.daysToConfessName, 0.5f, 10f, 0.5f);
            s.lunarSlots = Int(l, "RZ_Set_LunarSlots", s.lunarSlots, 1, 5);
            s.digestHours = Num(l, "RZ_Set_DigestHours", s.digestHours, 1f, 48f, 1f, "0");
            Check(l, "RZ_Set_DeathRestores", ref s.deathRestoresUndigested);
            Check(l, "RZ_Set_OvereatingDefect", ref s.overeatingDefection);
            Check(l, "RZ_Set_OvereatingLovers", ref s.overeatingPaintsLovers);
            h2 = l.CurHeight;
        }

        private static void RBD(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderRBD");
            Check(l, "RZ_Set_RBDEnabled", ref s.rbdEnabled);
            Check(l, "RZ_Set_RBDPermadeath", ref s.rbdInPermadeath);
            l.Label("RZ_Set_RBDCheckpoint".Translate(s.rbdCheckpointMinDays.ToString("0.#"), s.rbdCheckpointMaxDays.ToString("0.#")), tooltip: Desc("RZ_Set_RBDCheckpoint"));
            s.rbdCheckpointMinDays = Mathf.Round(l.Slider(s.rbdCheckpointMinDays, 0.25f, 10f) * 4f) / 4f;
            s.rbdCheckpointMaxDays = Mathf.Max(s.rbdCheckpointMinDays + 0.5f, Mathf.Round(l.Slider(s.rbdCheckpointMaxDays, 0.5f, 20f) * 4f) / 4f);
            s.rbdXpCarry = Pct(l, "RZ_Set_RBDXp", s.rbdXpCarry, 0f, 1f);
            Check(l, "RZ_Set_RBDFinishOff", ref s.rbdFinishOff);
            if (s.rbdFinishOff) s.rbdFinishOffChance = Pct(l, "RZ_Set_RBDFinishOffChance", s.rbdFinishOffChance, 0.05f, 1f);
            Check(l, "RZ_Set_RBDReplay", ref s.rbdReplay);
            Check(l, "RZ_Set_RBDSuppress", ref s.rbdSuppressNew);
            Check(l, "RZ_Set_RBDAbsorb", ref s.rbdAbsorb);
            Split(l, out h1);
            Section(l, "RZ_Set_HeaderRBDCost");
            s.rbdResetChance = Pct(l, "RZ_Set_RBDReset", s.rbdResetChance, 0f, 1f);
            s.rbdListenerDeath = Pct(l, "RZ_Set_RBDListener", s.rbdListenerDeath, 0f, 0.75f);
            s.rbdMiasmaPerDeath = Pct(l, "RZ_Set_RBDMiasma", s.rbdMiasmaPerDeath, 0f, 0.5f, 0.01f);
            Section(l, "RZ_Set_HeaderPresentation");
            Check(l, "RZ_Set_RBDCinematic", ref s.rbdCinematic);
            Check(l, "RZ_Set_RBDSounds", ref s.rbdSounds);
            Check(l, "RZ_Set_AbilitySounds", ref s.abilitySounds);
            h2 = l.CurHeight;
        }

        private static void Magic(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderMana");
            Check(l, "RZ_Set_Mana", ref s.mana);
            s.casterChance = Pct(l, "RZ_Set_CasterChance", s.casterChance, 0f, 1f, 0.01f);
            s.spiritUserChance = Pct(l, "RZ_Set_SpiritUserChance", s.spiritUserChance, 0f, 1f, 0.01f);
            s.manaRegenMultiplier = Pct(l, "RZ_Set_ManaRegen", s.manaRegenMultiplier, 0.1f, 5f);
            s.spellCostMultiplier = Pct(l, "RZ_Set_SpellCost", s.spellCostMultiplier, 0.1f, 3f);
            s.spellDamageMultiplier = Pct(l, "RZ_Set_SpellDamage", s.spellDamageMultiplier, 0.1f, 3f);
            s.practiceMultiplier = Pct(l, "RZ_Set_Practice", s.practiceMultiplier, 0.1f, 5f);
            Section(l, "RZ_Set_HeaderProgression");
            Check(l, "RZ_Set_Progression", ref s.progression);
            s.progressionXp = Pct(l, "RZ_Set_ProgressionXp", s.progressionXp, 0.1f, 5f);
            s.spellPointCost = Pct(l, "RZ_Set_SpellPointCost", s.spellPointCost, 0.5f, 3f);
            s.progressionStartPoints = Int(l, "RZ_Set_StartPoints", s.progressionStartPoints, 0, 6);
            Section(l, "RZ_Set_HeaderGate");
            Check(l, "RZ_Set_ManaPoisoning", ref s.manaPoisoning);
            Check(l, "RZ_Set_OdAging", ref s.odAging);
            Check(l, "RZ_Set_OdMemory", ref s.odMemory);
            if (s.odMemory) s.odMemoryDays = Num(l, "RZ_Set_OdMemoryDays", s.odMemoryDays, 0.5f, 15f, 0.5f);
            Check(l, "RZ_Set_ManaFlow", ref s.manaFlow);
            Section(l, "RZ_Set_HeaderOverflow");
            Check(l, "RZ_Set_Overflow", ref s.magicOverflow);
            if (s.magicOverflow) s.overflowChance = Pct(l, "RZ_Set_OverflowChance", s.overflowChance, 0.05f, 1f);
            Split(l, out h1);
            Section(l, "RZ_Set_HeaderSpellRules");
            Check(l, "RZ_Set_Silent", ref s.silentCasting);
            Check(l, "RZ_Set_Twofold", ref s.twofold);
            Check(l, "RZ_Set_Rewriting", ref s.rewriting);
            Check(l, "RZ_Set_YangVariance", ref s.yangVariance);
            Check(l, "RZ_Set_PsychoHeal", ref s.psychopathNoHealing);
            Section(l, "RZ_Set_HeaderAdvanced");
            Check(l, "RZ_Set_Compound", ref s.compoundMagic);
            Check(l, "RZ_Set_SpiritArts", ref s.spiritArts);
            Check(l, "RZ_Set_Forbidden", ref s.forbiddenArts);
            Check(l, "RZ_Set_SpiritBloom", ref s.spiritBloom);
            Check(l, "RZ_Set_NameSevers", ref s.nameSeversSpirits);
            Check(l, "RZ_Set_YinSeal", ref s.yinSeal);
            Check(l, "RZ_Set_FaJin", ref s.faJin);
            Check(l, "RZ_Set_SoulTranscription", ref s.soulTranscription);
            Section(l, "RZ_Set_HeaderFlow");
            Check(l, "RZ_Set_ColonyAutoCast", ref s.colonyAutoCast);
            Check(l, "RZ_Set_Flow", ref s.flowMethod);
            if (s.flowMethod)
            {
                s.flowMinMelee = Int(l, "RZ_Set_FlowMelee", s.flowMinMelee, 0, 20);
                s.flowSeconds = Int(l, "RZ_Set_FlowSeconds", s.flowSeconds, 10, 600);
                s.flowMasterSeconds = Int(l, "RZ_Set_FlowMasterSeconds", s.flowMasterSeconds, 10, 1800);
                Check(l, "RZ_Set_FlowAwaken", ref s.flowAwakening);
            }
            Section(l, "RZ_Set_HeaderIce");
            Check(l, "RZ_Set_IceFreezing", ref s.iceFreezing);
            Check(l, "RZ_Set_AbsZeroAllies", ref s.absoluteZeroSparesAllies);
            Check(l, "RZ_Set_EarthBrand", ref s.earthBrandArts);
            Check(l, "RZ_Set_IceBrand", ref s.iceBrandArts);
            if (s.iceBrandArts)
            {
                Check(l, "RZ_Set_IceBrandInvent", ref s.iceBrandInvent);
                s.iceSoldierMax = Int(l, "RZ_Set_IceSoldierMax", s.iceSoldierMax, 1, 12);
            }
            Check(l, "RZ_Set_HalfElfStigma", ref s.halfElfStigma);
            Section(l, "RZ_Set_HeaderShinobi");
            Check(l, "RZ_Set_Shinobi", ref s.shinobi);
            if (s.shinobi)
            {
                Check(l, "RZ_Set_ShinobiPromotion", ref s.shinobiPromotion);
                Check(l, "RZ_Set_ShinobiAssassins", ref s.shinobiAssassins);
            }
            Section(l, "RZ_Set_HeaderEaters");
            Check(l, "RZ_Set_SpiritEaters", ref s.spiritEaters);
            Check(l, "RZ_Set_Noh", ref s.noh);
            Section(l, "RZ_Set_HeaderReinhard");
            Check(l, "RZ_Set_Reinhard", ref s.reinhard);
            Check(l, "RZ_Set_SaintInherits", ref s.saintInherits);
            Section(l, "RZ_Set_HeaderHalibel");
            Check(l, "RZ_Set_Halibel", ref s.halibel);
            Check(l, "RZ_Set_Cecilus", ref s.cecilus);
            Check(l, "RZ_Set_MiscArts", ref s.miscArts);
            Section(l, "RZ_Set_HeaderUndead");
            Check(l, "RZ_Set_Undead", ref s.undead);
            Check(l, "RZ_Set_UndeadRaids", ref s.undeadRaids);
            Check(l, "RZ_Set_GreatDisaster", ref s.greatDisaster);
            Check(l, "RZ_Set_UndeadRise", ref s.undeadRise);
            Check(l, "RZ_Set_UndeadReform", ref s.undeadReform);
            Check(l, "RZ_Set_Parasites", ref s.parasites);
            Section(l, "RZ_Set_HeaderSpirits");
            Check(l, "RZ_Set_WildSpirits", ref s.wildSpirits);
            Check(l, "RZ_Set_EvilSpirits", ref s.evilSpirits);
            Check(l, "RZ_Set_LesserSpirits", ref s.lesserSpiritHealing);
            Check(l, "RZ_Set_OverContract", ref s.overContract);
            Section(l, "RZ_Set_HeaderInsects");
            Check(l, "RZ_Set_InsectCage", ref s.insectCage);
            if (s.insectCage)
            {
                Check(l, "RZ_Set_InsectCannibalism", ref s.insectCannibalism);
                Check(l, "RZ_Set_InsectAssassins", ref s.insectAssassins);
            }
            Section(l, "RZ_Set_HeaderOni");
            Check(l, "RZ_Set_Oni", ref s.oni);
            if (s.oni)
            {
                Check(l, "RZ_Set_OniFerocity", ref s.oniFerocity);
                Check(l, "RZ_Set_HornSevering", ref s.hornSevering);
                Check(l, "RZ_Set_HornInfusion", ref s.hornInfusion);
            }
            Check(l, "RZ_Set_RecognitionRobe", ref s.recognitionRobe);
            Check(l, "RZ_Set_Puck", ref s.puck);
            if (s.puck) Check(l, "RZ_Set_PuckBeast", ref s.puckBeast);
            if (s.puck && s.puckBeast)
            {
                Check(l, "RZ_Set_PuckBeastHostile", ref s.puckBeastHostile);
                s.puckBeastHours = Int(l, "RZ_Set_PuckBeastHours", s.puckBeastHours, 1, 48);
            }
            h2 = l.CurHeight;
        }

        private static void Gifts(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderDP");
            s.dpChance = Pct(l, "RZ_Set_DPChance", s.dpChance, 0f, 0.3f, 0.005f);
            Split(l, out h1);
            Check(l, "RZ_Set_DragonEye", ref s.dragonEyeAwakening);
            Check(l, "RZ_Set_CurseSharing", ref s.curseSharing);
            Section(l, "RZ_Set_HeaderCurses");
            s.curseChance = Pct(l, "RZ_Set_CurseChance", s.curseChance, 0f, 0.1f, 0.001f);
            h2 = l.CurHeight;
        }

        private static void World(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderCult");
            Check(l, "RZ_Set_WitchCult", ref s.witchCult);
            if (s.witchCult)
            {
                s.cultFrequency = Pct(l, "RZ_Set_CultFrequency", s.cultFrequency, 0.1f, 5f);
                Check(l, "RZ_Set_CultMiasma", ref s.cultCarriesMiasma);
                Check(l, "RZ_Set_CultLagmite", ref s.cultThrowsLagmite);
                Check(l, "RZ_Set_CultApparel", ref s.cultApparel);
            }
            Section(l, "RZ_Set_HeaderMiasma");
            Check(l, "RZ_Set_Miasma", ref s.miasma);
            if (s.miasma)
            {
                s.miasmaStrength = Pct(l, "RZ_Set_MiasmaStrength", s.miasmaStrength, 0.1f, 3f);
                Check(l, "RZ_Set_MiasmaBeasts", ref s.miasmaWitchbeasts);
            }
            Split(l, out h1);
            Section(l, "RZ_Set_HeaderBeasts");
            Check(l, "RZ_Set_Witchbeasts", ref s.witchbeasts);
            Check(l, "RZ_Set_Dragons", ref s.dragons);
            if (s.dragons)
            {
                s.possessCooldownDays = Num(l, "RZ_Set_PossessCooldown", s.possessCooldownDays, 0.5f, 60f, 0.5f);
                s.possessHours = Num(l, "RZ_Set_PossessHours", s.possessHours, 0.5f, 24f, 0.5f);
                Check(l, "RZ_Set_PossessStrain", ref s.possessStrain);
            }
            Check(l, "RZ_Set_Watchtower", ref s.watchtower);
            if (CECompat.Active)
            {
                Check(l, "RZ_Set_CECompat", ref s.ceCompat);
                if (s.ceCompat)
                {
                    s.ceSharpScale = Num(l, "RZ_Set_CESharp", s.ceSharpScale, 1f, 40f, 0.5f);
                    s.ceBluntScale = Num(l, "RZ_Set_CEBlunt", s.ceBluntScale, 1f, 100f, 1f);
                }
            }
            Check(l, "RZ_Set_TowerShaula", ref s.towerShaula);
            Check(l, "RZ_Set_BookCinematic", ref s.bookCinematic);
            s.patchworkPieces = Int(l, "RZ_Set_PatchworkPieces", s.patchworkPieces, 1, 20);
            Check(l, "RZ_Set_PatchworkPhantoms", ref s.patchworkPhantoms);
            Check(l, "RZ_Set_PurgeCoin", ref s.purgeCoin);
            Check(l, "RZ_Set_NatsukiNames", ref s.natsukiNames);
            s.lovelessDays = Int(l, "RZ_Set_LovelessDays", s.lovelessDays, 0, 30);
            Check(l, "RZ_Set_Sanctuary", ref s.sanctuary);
            Check(l, "RZ_Set_GreatSpirits", ref s.greatSpirits);
            bool traits = s.characterTraits;
            Check(l, "RZ_Set_CharacterTraits", ref s.characterTraits);
            if (traits != s.characterTraits) Personalities.ApplyCommonality();
            Check(l, "RZ_Set_SubaruExtras", ref s.subaruExtras);
            Check(l, "RZ_Set_Factorless", ref s.factorless);
            if (s.factorless) s.doorRate = Pct(l, "RZ_Set_DoorRate", s.doorRate, 0.25f, 4f);
            Check(l, "RZ_Set_Requests", ref s.requests);
            if (s.requests) s.requestFrequency = Pct(l, "RZ_Set_RequestFrequency", s.requestFrequency, 0.25f, 4f);
            Check(l, "RZ_Set_Renown", ref s.renown);
            Check(l, "RZ_Set_Arc8", ref s.arc8);
            if (s.arc8)
            {
                Check(l, "RZ_Set_Arc8Colossus", ref s.arc8Colossus);
                Check(l, "RZ_Set_Arc8StarCircle", ref s.arc8StarCircle);
            }
            Check(l, "RZ_Set_SideStories", ref s.sideStories);
            Check(l, "RZ_Set_RoyalSelection", ref s.royalSelection);
            Check(l, "RZ_Set_Kugelschreiber", ref s.kugelschreiber);
            bool blood = s.bloodlines;
            Check(l, "RZ_Set_Bloodlines", ref s.bloodlines);
            if (blood != s.bloodlines) Thrones.ApplyCommonality();
            Check(l, "RZ_Set_ImperialSelection", ref s.imperialSelection);
            Check(l, "RZ_Set_OlShamakOrbs", ref s.olShamakOrbs);
            Check(l, "RZ_Set_CultMembership", ref s.cultMembership);
            Check(l, "RZ_Set_GustekoExp", ref s.gusteko);
            Check(l, "RZ_Set_KararagiExp", ref s.kararagi);
            Check(l, "RZ_Set_VollachiaExp", ref s.vollachia);
            Check(l, "RZ_Set_Nations", ref s.nations);
            if (s.nations) Check(l, "RZ_Set_NationDrift", ref s.nationDrift);
            Check(l, "RZ_Set_AnimeCompat", ref s.animeCompat);
            bool ledger = s.ledgerButton;
            Check(l, "RZ_Set_LedgerButton", ref s.ledgerButton);
            if (ledger != s.ledgerButton) Ledger.ApplyVisibility();
            Check(l, "RZ_Set_FiveObstacles", ref s.fiveObstacles);
            if (s.fiveObstacles)
            {
                s.obstaclesDelayHours = Int(l, "RZ_Set_ObstaclesDelay", s.obstaclesDelayHours, 1, 24);
                s.obstaclesHours = Int(l, "RZ_Set_ObstaclesHours", s.obstaclesHours, 4, 72);
            }
            Check(l, "RZ_Set_Displacement", ref s.displacement);
            if (s.towerShaula) s.towerSnipeSeconds = Int(l, "RZ_Set_TowerSnipe", s.towerSnipeSeconds, 5, 90);
            if (s.watchtower) s.towerMiasma = Pct(l, "RZ_Set_TowerMiasma", s.towerMiasma, 0f, 3f);
            Check(l, "RZ_Set_DemihumansInFactions", ref s.demihumansInFactions);
            Check(l, "RZ_Set_WildWitchbeasts", ref s.wildWitchbeasts);
            s.witchbeastFrequency = Pct(l, "RZ_Set_BeastFrequency", s.witchbeastFrequency, 0.1f, 5f);
            s.rabbitCap = Int(l, "RZ_Set_RabbitCap", s.rabbitCap, 20, 300);
            Section(l, "RZ_Set_HeaderVisitors");
            Check(l, "RZ_Set_Shaula", ref s.shaula);
            if (s.shaula) s.shaulaSnipeSeconds = Int(l, "RZ_Set_ShaulaSnipe", s.shaulaSnipeSeconds, 1, 60);
            h2 = l.CurHeight;
        }

        private static void Items(Listing_Standard l, RZSettings s, out float h1, out float h2)
        {
            Section(l, "RZ_Set_HeaderFactorBoxes");
            s.boxTraderChance = Pct(l, "RZ_Set_BoxTrader", s.boxTraderChance, 0f, 1f, 0.01f);
            s.boxLootChance = Pct(l, "RZ_Set_BoxLoot", s.boxLootChance, 0f, 0.25f, 0.005f);
            Section(l, "RZ_Set_HeaderMeteors");
            s.meteorTraderChance = Pct(l, "RZ_Set_MeteorTrader", s.meteorTraderChance, 0f, 1f, 0.01f);
            s.meteorLootChance = Pct(l, "RZ_Set_MeteorLoot", s.meteorLootChance, 0f, 0.25f, 0.005f);
            Section(l, "RZ_Set_HeaderSwords");
            s.swordTraderChance = Pct(l, "RZ_Set_SwordTrader", s.swordTraderChance, 0f, 1f, 0.01f);
            s.swordLootChance = Pct(l, "RZ_Set_SwordLoot", s.swordLootChance, 0f, 0.1f, 0.005f);
            Split(l, out h1);
            Section(l, "RZ_Set_HeaderGrimoires");
            s.grimoireTraderChance = Pct(l, "RZ_Set_GrimoireTrader", s.grimoireTraderChance, 0f, 1f, 0.01f);
            s.grimoireLootChance = Pct(l, "RZ_Set_GrimoireLoot", s.grimoireLootChance, 0f, 0.25f, 0.005f);
            s.forbiddenGrimoireWeight = Pct(l, "RZ_Set_ForbiddenWeight", s.forbiddenGrimoireWeight, 0f, 1f, 0.01f);
            Section(l, "RZ_Set_HeaderManaGoods");
            Check(l, "RZ_Set_ManaTrade", ref s.manaTrade);
            h2 = l.CurHeight;
        }
    }
}
