using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Harmony is applied from RZMod's constructor. Every patch here is small and fails soft:
    // a broken patch only logs a warning instead of taking other mods' gizmos or genepacks down with it.

    public static class RZHarmony
    {
        public const string Id = "sorryimoffline.rezero.authorities";

        public static void Apply()
        {
            var harmony = new Harmony(Id);
            foreach (System.Type t in typeof(RZHarmony).Assembly.GetTypes().Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Any()))
            {
                try { harmony.CreateClassProcessor(t).Patch(); }
                catch (System.Exception e) { Log.Warning($"[Re:Zero] Patch {t.Name} skipped: {e.Message}"); }
            }
        }
    }

    /// <summary>
    /// Witch Factors must never end up in a genepack. The vanilla extractor already skips archite genes, but
    /// modded extractors, gene banks, traders and "gene ripper" style tools may not. Every genepack goes through
    /// Genepack.Initialize, so filtering here covers them all, and xenogerms too since they are built from genepacks.
    /// </summary>
    [HarmonyPatch(typeof(Genepack), nameof(Genepack.Initialize))]
    public static class Patch_Genepack_Initialize
    {
        public static void Prefix(ref List<GeneDef> genes)
        {
            if (genes == null || !genes.Any(IsWitchFactor)) return;
            genes = genes.Where(g => !IsWitchFactor(g)).ToList();
        }

        private static bool IsWitchFactor(GeneDef g) => g != null && g.HasModExtension<WitchFactorExtension>();
    }

    /// <summary>Dev-mode button on every humanlike pawn: grant/remove factors and change strain without opening the debug menu.</summary>
    [StaticConstructorOnStartup]
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_Pawn_GetGizmos
    {
        private static readonly Texture2D Icon = ContentFinder<Texture2D>.Get("ReZero/UI/Seal");

        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            // Someone else's Authorities and spells aren't yours to use: hide their buttons on any pawn you don't
            // control (raiders, visitors, prisoners), god mode included. The AI still casts them; it doesn't go through buttons.
            bool foreign = __instance != null && (__instance.Faction != Faction.OfPlayerSilentFail || __instance.IsPrisoner);
            if (__result != null)
                foreach (Gizmo g in __result)
                {
                    if (foreign && g is Command_Ability ca && ca.Ability?.def?.defName?.StartsWith("RZ_") == true) continue;
                    yield return g;
                }
            if (__instance != null && __instance.IsPrisonerOfColony)
                foreach (Gizmo g in IFRoutes.PrisonerGizmos(__instance)) yield return g;
            if (!foreign && __instance != null)
            {
                foreach (Gizmo g in Patchwork.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in StartOver.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in TowerInterior.MaiaGizmos(__instance)) yield return g;
                foreach (Gizmo g in DreamWorld.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in TellOthers.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in FactorlessGizmos.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in IFRoutes.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in GreatSpirits.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in Subaru.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in Insignia.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in TreeFall.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in Arc8.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in IceSoldiers.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in Dragonkin.Gizmos(__instance)) yield return g;
                foreach (Gizmo g in Progression.Gizmos(__instance)) yield return g;
            }
            if (!Prefs.DevMode || __instance?.genes == null || !__instance.RaceProps.Humanlike) yield break;
            Pawn pawn = __instance;
            yield return new Command_Action
            {
                defaultLabel = "RZ_DevGizmo".Translate(),
                defaultDesc = "RZ_DevGizmoDesc".Translate(),
                icon = Icon,
                defaultIconColor = new Color(0.69f, 0.56f, 0.30f),
                action = () => RZDebugActions.OpenDevMenu(pawn, includeTools: true),
                Order = 9000f,
            };
        }
    }

    /// <summary>
    /// Eat Name: the nameless are unremembered. Nobody holds an opinion of them, and they drop out of everyone
    /// else's social tab. They themselves still remember everyone (canon: the forgotten still know who you are).
    /// </summary>
    [HarmonyPatch(typeof(Pawn_RelationsTracker), nameof(Pawn_RelationsTracker.OpinionOf))]
    public static class Patch_OpinionOf
    {
        public static void Postfix(Pawn other, ref int __result)
        {
            if (__result != 0 && other?.health?.hediffSet != null && other.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten))
                __result = 0;
        }
    }

    [HarmonyPatch(typeof(SocialCardUtility), nameof(SocialCardUtility.PawnsForSocialInfo))]
    public static class Patch_PawnsForSocialInfo
    {
        public static void Postfix(Pawn pawn, List<Pawn> __result)
        {
            __result?.RemoveAll(o => o != pawn && o?.health?.hediffSet != null && o.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten));
        }
    }

    /// <summary>Overeating: a social interaction aimed at a pitiable bearer (or kind words) counts as pity.</summary>
    [HarmonyPatch(typeof(Pawn_InteractionsTracker), nameof(Pawn_InteractionsTracker.TryInteractWith))]
    public static class Patch_TryInteractWith
    {
        private static InteractionDef kindWords;

        public static void Postfix(bool __result, Pawn ___pawn, Pawn recipient, InteractionDef intDef)
        {
            if (!__result || recipient == null || ___pawn == null || !Overeating.IsBearer(recipient)) return;
            kindWords ??= DefDatabase<InteractionDef>.GetNamedSilentFail("KindWords");
            try
            {
                if (intDef == kindWords || Overeating.Pitiable(recipient)) Overeating.Bite(___pawn, recipient, 0.03f);
            }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Overeating interaction hook failed: {e}", 0x52A0E); }
        }
    }

    /// <summary>Overeating: tending the bearer's wounds is pity too.</summary>
    [HarmonyPatch(typeof(TendUtility), nameof(TendUtility.DoTend))]
    public static class Patch_DoTend
    {
        public static void Postfix(Pawn doctor, Pawn patient)
        {
            if (doctor == null || patient == null || doctor == patient || !Overeating.IsBearer(patient)) return;
            try { Overeating.Bite(doctor, patient, 0.05f); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Overeating tend hook failed: {e}", 0x52A0F); }
        }
    }

    /// <summary>
    /// One hook for every Authority that changes incoming damage, in this order:
    ///   Lion's Heart (the body is outside time: nothing lands), Gospel (the first blow was foreseen),
    ///   Sloth's hands (catch bullets, parry blades), Overeating's followers (body shields), Second Shift,
    ///   then Wrath's soul links (pain shared across the link, and reflected back from the anchor) (willing colonists take part of the blow).
    /// Runs after shields and other mods have had their say; if they already absorbed it, nothing happens here.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    public static class Patch_Pawn_PreApplyDamage
    {
        public static void Postfix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (absorbed || __instance?.health?.hediffSet == null) return;
            HediffSet set = __instance.health.hediffSet;
            try
            {
                CECompat.ScaleArmorPenetration(ref dinfo);
                // Volcanica sees Farsale in the royal line, and will not hurt them, whoever is driving it.
                if (Farsale.Spares(__instance, dinfo)) { absorbed = true; return; }
                Farsale.Guard(__instance, dinfo);
                // An Enchanted Sword goes first: Reid, drawn, cuts what can't be cut, so nothing below gets a say.
                // Roswaal's black gloves can stop even a holy sword's edge.
                if (Roswaal.GlovesCatch(__instance, dinfo)) { absorbed = true; return; }
                // Pandemonium's throne takes the first blow aimed at whoever sits on it.
                if (IFRoutes.ThroneCatch(__instance, dinfo)) { absorbed = true; return; }
                if (Arsenal.CloakCatch(__instance, dinfo)) { absorbed = true; return; }
                // The undead: a corebug hit, an element they can't stand, the Yang Sword or the Fiend Sword.
                if (Undead.OnDamage(__instance, ref dinfo)) { absorbed = true; return; }
                // Minerva can't hurt a fly: her blows heal. Behind Carmilla's veil, people can't bring themselves to strike.
                Pandora.NoteHit(__instance, dinfo);
                if (Minerva.CantHurtAFly(__instance, dinfo) || Carmilla.Veiled(__instance, dinfo) || Pandora.Misdirect(__instance, dinfo)) { absorbed = true; return; }
                if (EnchantedSwords.PreHit(__instance, ref dinfo, ref absorbed)) return;
                // Reid cuts a spell in half, or lets a blow run out through his feet; Reinhard's Gate swallows magic.
                if (ReinhardArts.OnDamage(__instance, ref dinfo)) { absorbed = true; return; }
                // Halibel's afterimages, his finger, his log; Cecilus seeing the shot coming.
                if (Halibel.OnDamage(__instance, dinfo) || Cecilus.Intuition(__instance, dinfo) || Sphinx.Grip(__instance, dinfo)) { absorbed = true; return; }
                // Inside Ol Shamak's black orb, nothing from outside reaches them at all.
                if (MagicArts.OlShamakSealed(__instance) || SpiritKnight.Sealed(__instance)) { absorbed = true; return; }
                // EMM: nothing from outside reaches them at all. EMT: magic inside the field comes to nothing.
                if (!MagicArts.PiercingAuthority && RZ_BeatriceDefOf.RZ_EMM != null && set.HasHediff(RZ_BeatriceDefOf.RZ_EMM)) { absorbed = true; return; }
                if (NegationFields.Negates(__instance, dinfo)) { absorbed = true; return; }
                // An Evil Sealing Stone, or Ol Shamak: no Authority answers. Al Clauzeria's rainbow tears through them anyway.
                bool sealedAway = ManaFields.Sealed(__instance) || MagicArts.PiercingAuthority || ReinhardArts.CutsTheIntangible(dinfo) || Echidna.Charmed(dinfo);
                SpiritKnight.Boost(ref dinfo);
                MiscMagic.WeakenSpell(ref dinfo);
                Beasts4.PreHit(__instance, ref dinfo);
                GreatSpirits.PreHit(__instance, ref dinfo, ref absorbed);
                if (absorbed) return;
                Arc8.PreHit(__instance, ref dinfo, ref absorbed);
                if (absorbed) return;
                Legacy.PreHit(__instance, ref dinfo, ref absorbed);
                if (absorbed) return;
                MiscGear.PreHit(__instance, ref dinfo);
                Arsenal.PreHit(__instance, ref dinfo);
                RZTraits.PreHit(__instance, ref dinfo);
                AnimeCompat.PreHit(__instance, ref dinfo);
                Difficulty.PreHit(__instance, ref dinfo);
                Arc6.PreHit(__instance, ref dinfo);
                IFExtras.PreHit(__instance, ref dinfo);
                Lugunica.PreHit(__instance, ref dinfo);
                Pooka.PreHit(__instance, ref dinfo, ref absorbed);
                if (absorbed) return;
                SideStories.PreHit(__instance, ref dinfo, ref absorbed);
                if (absorbed) return;
                TowerInterior.PreHit(__instance, ref dinfo);
                Weaponkin.PreHit(__instance, ref dinfo);
                IFRoutes.CounterHit(__instance, ref dinfo);
                Dragons.Hide(__instance, ref dinfo, ReinhardArts.CutsTheIntangible(dinfo));
                if (Dragonkin.OnDamage(__instance, ref dinfo)) { absorbed = true; return; }
                if (Demihumans.ShieldBlock(__instance, dinfo)) { absorbed = true; return; }
                GlutTech.ScaleSpell(ref dinfo);
                SpiritKnight.ClaristaHit(ref dinfo);
                if (dinfo.Def != null && dinfo.Def.HasModExtension<MagicDamage>())
                {
                    float f = RZMod.Settings.spellDamageMultiplier * (ManaFields.AntiMana(__instance) ? 0.5f : 1f);
                    if (f != 1f) dinfo.SetAmount(dinfo.Amount * f);
                }
                if (!sealedAway && set.GetFirstHediff<Hediff_LionsHeart>() != null)
                {
                    absorbed = true;
                    if (__instance.Spawned) GreedFx.Nullified(__instance);
                    if (__instance.Spawned && Rand.Chance(0.5f))
                        MoteMaker.ThrowText(__instance.DrawPos, __instance.Map, "RZ_Untouched".Translate(), new Color(0.85f, 0.7f, 0.3f), 1.5f);
                    return;
                }
                Hediff_Gospel gospel = set.GetFirstHediff<Hediff_Gospel>();
                if (gospel != null && gospel.TryForesee(dinfo)) { absorbed = true; return; }
                if (Foresight.TryDodge(__instance, dinfo)) { absorbed = true; return; }
                if (DivineProtections.OnDamage(__instance, ref dinfo)) { absorbed = true; return; }
                if (GluttonyBeasts.Falter(__instance, dinfo)) { absorbed = true; return; }
                Hediff_HandCocoon cocoon = set.GetFirstHediff<Hediff_HandCocoon>();
                if (!sealedAway && cocoon != null && cocoon.TryAbsorb(dinfo)) { absorbed = true; return; }
                if (IceFields.Smothers(__instance, dinfo)) { absorbed = true; return; }
                if (Crusch.CutFormula(__instance, dinfo)) { absorbed = true; return; }
                if (Oni.SenseIntent(__instance, dinfo)) { absorbed = true; return; }
                if (Shinobi.Redirect(__instance, dinfo)) { absorbed = true; return; }
                if (SpiritEaters.Body(__instance, ref dinfo)) { absorbed = true; return; }
                Shinobi.HiddenStrike(__instance, ref dinfo);
                Oni.WindHit(__instance, ref dinfo);
                Hediff_HumaVeil huma = set.GetFirstHediff<Hediff_HumaVeil>();
                if (huma != null && huma.TryAbsorb(ref dinfo)) { absorbed = true; return; }
                if (MagicBarriers.Shields(__instance, dinfo)) { absorbed = true; return; }
                if (MagicDefense.TryRewrite(__instance, dinfo)) { absorbed = true; return; }
                if (!sealedAway && SlothUtility.TryCatch(__instance, dinfo)) { absorbed = true; return; }
                Hediff_ShadowVeil veil = set.GetFirstHediff<Hediff_ShadowVeil>();
                if (veil != null && veil.TryAbsorb(dinfo)) { absorbed = true; return; }
                if (Overeating.TryShield(__instance, dinfo)) { absorbed = true; return; }
                set.GetFirstHediff<Hediff_SecondShift>()?.Share(ref dinfo);
                WrathDamage.OnDamage(__instance, dinfo);
                CourtesanBears.OnHit(__instance, dinfo);
                Beasts4.OnHit(__instance, dinfo);
                MiscGear.OnHit(__instance, dinfo);
                Arsenal.OnHit(__instance, dinfo);
                Judgment.Retribution(__instance, dinfo);
                EnvyUtility.OnHurt(__instance, dinfo);
                WitchbeastDamage.OnDamage(__instance, ref dinfo);
                LesserBeastDamage.OnDamage(__instance, ref dinfo);
                Curses.OnDamage(__instance, ref dinfo);
                IceDamage.OnDamage(__instance, ref dinfo);
                Oni.BurnFlower(__instance, dinfo);
                Insects.BurnEgg(__instance, dinfo);
                Oni.MaybeSever(__instance, dinfo);
                Oni.FeelTwin(__instance);
                CompIceWeapon.OnHit(__instance, dinfo);
                Puck.OnHurt(__instance, dinfo);
                MagicPassives.MaybeAwaken(__instance);
            }
            catch (System.Exception e)
            {
                Log.ErrorOnce($"[Re:Zero] Damage hook failed: {e}", 0x52A0D);
            }
        }
    }

    // ───────────── Return by Death ─────────────

    /// <summary>Satella's checkpoints ride along with ordinary autosaves: written right behind them, under the same "Autosaving".</summary>
    [HarmonyPatch(typeof(Autosaver), nameof(Autosaver.DoAutosave))]
    public static class Patch_DoAutosave
    {
        public static void Postfix()
        {
            try { RBDComponent.Instance?.Notify_VanillaAutosave(); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Checkpoint on autosave failed: {e}", 0x52A10); }
        }
    }

    /// <summary>Record what happens in each loop (pinning raid seeds so a replay brings the same raid).</summary>
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    public static class Patch_IncidentTryExecute
    {
        public static void Prefix(IncidentParms parms)
        {
            if (parms != null && parms.pawnGroupMakerSeed == null && RBDComponent.Instance?.Active == true) parms.pawnGroupMakerSeed = Rand.Int;
        }

        public static void Postfix(IncidentWorker __instance, IncidentParms parms, bool __result)
        {
            if (!__result || parms == null || parms.quest != null) return;
            try { RBDComponent.Instance?.RecordIncident(__instance.def, parms); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Loop recording failed: {e}", 0x52A11); }
        }
    }

    /// <summary>While last loop's events are replaying, the storyteller doesn't add new ones (setting).</summary>
    [HarmonyPatch(typeof(Storyteller), nameof(Storyteller.TryFire))]
    public static class Patch_StorytellerTryFire
    {
        public static bool Prefix(FiringIncident fi, bool queued, ref bool __result)
        {
            var comp = RBDComponent.Instance;
            if (queued || fi?.source == null || comp == null || !RZMod.Settings.rbdSuppressNew) return true;
            if (Find.TickManager.TicksGame >= comp.replayUntil) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_PawnKill
    {
        public static void Postfix(Pawn __instance, DamageInfo? dinfo)
        {
            if (__instance == null || !__instance.Dead) return;
            Pawn p = __instance;
            // Each on its own, so one going wrong for an odd pawn can't stop the rest (the Books of the Dead among them).
            Run("Revival", () => Revival.Handle(p));   // Phoenix (Witch Factors already asked from their genes)
            Run("Curses", () => Curses.NotifyDeath(p));
            Run("DivineProtections", () => DivineProtections.OnDeath(p));
            Run("RBD", () => RBDHooks.Notify_PawnKilled(p, dinfo));
            Run("EnchantedSwords", () => EnchantedSwords.OnKill(p, dinfo));
            Run("Puck", () => Puck.OnDeath(p));
            Run("Roswaal", () => Roswaal.OnDeath(p));
            Run("Spirits", () => Spirits.OnDeath(p));
            Run("Undead", () => Undead.OnDeath(p, dinfo));
            Run("Echidna", () => Echidna.OnDeath(p));
            Run("CourtesanBears", () => CourtesanBears.OnDeath(p));
            Run("Dragons", () => Dragons.OnDeath(p));
            Run("Demihumans", () => Demihumans.OnKill(p, dinfo));
            Run("Stargazers", () => Stargazers.OnKill(p, dinfo));
            Run("Patchwork", () => Patchwork.OnDeath(p, dinfo));
            Run("Personalities", () => Personalities.OnKill(p, dinfo));
            Run("Requests", () => RequestsWorld.OnKill(p, dinfo));
            Run("Oaths", () => Oaths.OnKill(p, dinfo));
            Run("Traits90", () => RZTraits.OnKill(p, dinfo));
            Run("Lugunica", () => Lugunica.OnKill(p, dinfo));
            Run("Bloodlines", () => Bloodlines.OnKill(p));
            Run("Thrones", () => Thrones.OnKill(p, dinfo));
            Run("Persona2", () => Personalities2.OnKill(p, dinfo));
            Run("Persona3", () => Personalities3.OnKill(p, dinfo));
            Run("Nations", () => NationsComponent.OnKill(p, dinfo));
            Run("AnimeCompat", () => AnimeCompat.OnKill(p, dinfo));
        }

        private static void Run(string what, System.Action a)
        {
            try { a(); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Death hook ({what}) failed: {e}", ("RZDeath" + what).GetHashCode()); }
        }
    }

    /// <summary>Research déjà vu: the holder saw these finished last time round, and the work comes twice as fast.</summary>
    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.ResearchPerformed))]
    public static class Patch_ResearchPerformed
    {
        public static void Prefix(ref float amount, Pawn researcher)
        {
            var comp = RBDComponent.Instance;
            if (researcher == null || comp == null || comp.remembered.Count == 0) return;
            ResearchProjectDef proj = Find.ResearchManager.GetProject();
            if (proj != null && comp.remembered.Contains(proj) && RBDComponent.IsHolder(researcher)) amount *= 2f;
        }
    }

    /// <summary>A Return by Death holder carried off the map by kidnappers forces a loop.</summary>
    [HarmonyPatch(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap))]
    public static class Patch_Kidnap
    {
        public static void Prefix(Pawn __0, out (bool holder, Map map, IntVec3 cell) __state)
        {
            bool h = __0 != null && __0.Faction == Faction.OfPlayer && RBDComponent.IsHolder(__0);
            __state = (h, h ? __0.MapHeld : null, h ? __0.PositionHeld : IntVec3.Invalid);
        }

        public static void Postfix(Pawn __0, (bool holder, Map map, IntVec3 cell) __state)
        {
            if (__state.holder) RBDComponent.Instance?.OnHolderTaken(__0, __state.map, __state.cell);
        }
    }
}
