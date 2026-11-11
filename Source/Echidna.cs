using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ReZeroAuthorities
{
    // Echidna, the Witch of Greed, and her own Authority: the Memories of the World, the white Book of Wisdom of which
    // Beatrice's book (the Book of Wisdom variant) is only an imperfect copy. She can see any moment, past, present or
    // future, and knows it without having to learn it (which she finds dull). She held every element and knew every
    // spell there was, Ol Shamak and Al Shario included; she teleports, which next to nobody can; she pulls people's
    // souls into the Castle of Dreams for tea and rummages through (or seals away) their memories; her miasma makes
    // people retch and, let out in full, kills. She made Ryuzu copies with an artificial Od, forged meteors, created
    // artificial spirits (Puck, Beatrice), and once made a handkerchief that cut Satella's shadows. And when she dies,
    // her soul goes on in a Ryuzu copy, as it did when she became Omega. Physically, she is hopeless.

    [DefOf]
    public static class RZ_EchidnaDefOf
    {
        public static HediffDef RZ_WitchOfGreed;
        public static HediffDef RZ_MiasmaUnleashed;
        public static HediffDef RZ_Foreseen;
        public static HediffDef RZ_RyuzuCopy;
        public static HediffDef RZ_EchidnaCharm;
        public static ThoughtDef RZ_LearnedWithoutLearning;
        public static ThoughtDef RZ_TeaParty;
        static RZ_EchidnaDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_EchidnaDefOf));
    }

    public static class Echidna
    {
        public static bool Is(Pawn p) => RZ_EchidnaDefOf.RZ_WitchOfGreed != null && p?.health?.hediffSet?.HasHediff(RZ_EchidnaDefOf.RZ_WitchOfGreed) == true;
        public static bool IsRyuzu(Pawn p) => RZ_EchidnaDefOf.RZ_RyuzuCopy != null && p?.health?.hediffSet?.HasHediff(RZ_EchidnaDefOf.RZ_RyuzuCopy) == true;

        /// <summary>The Witch: every element, at the height of the art, and every spell there was, the lost and forbidden ones too.</summary>
        public static void MakeWitch(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null && ManaUtility.Eligible(p)) { ManaUtility.MakeCaster(p, 4); g = ManaUtility.GateOf(p); }
            if (g == null) return;
            g.aptitude = Mathf.Max(g.aptitude, 4);
            foreach (ManaElement e in MagicArts.Six) if (!g.elements.Contains(e)) g.elements.Add(e);
            foreach (ThingDef d in Grimoires.All)
                foreach (CompProperties_Grimoire c in d.comps.OfType<CompProperties_Grimoire>())
                    if (c.spell != null && !g.grimoires.Contains(c.spell)) g.grimoires.Add(c.spell);
            g.RefreshSpells(false);
        }

        /// <summary>
        /// What the Book of Wisdom does for its bearer: it doesn't hand them every spell, it makes them learn far faster.
        /// A Gate opened a step wider (or opened at all), and knowledge that arrives three times as quickly.
        /// </summary>
        public static void Boost(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null && ManaUtility.Eligible(p)) { ManaUtility.MakeCaster(p, 2); return; }
            if (g == null) return;
            g.aptitude = Mathf.Clamp(g.aptitude + 1, 1, 4);
            g.RefreshSpells(false);
        }

        /// <summary>Spell practice for the Book's bearer comes three times as fast.</summary>
        public static float PracticeFactor(Pawn p) => Is(p) ? 3f : 1f;

        /// <summary>Petra's handkerchief: something she made lets its holder cut what can't be cut (Satella's shadows, an Authority).</summary>
        public static bool Charmed(DamageInfo dinfo) =>
            RZ_EchidnaDefOf.RZ_EchidnaCharm != null && dinfo.Instigator is Pawn by && dinfo.Def != null && !dinfo.Def.isRanged
            && by.health?.hediffSet?.HasHediff(RZ_EchidnaDefOf.RZ_EchidnaCharm) == true;

        /// <summary>The Witch dies, and her soul goes on in a Ryuzu copy she made (Omega).</summary>
        public static void OnDeath(Pawn dead)
        {
            if (!Is(dead) || !RZMod.Settings.soulTranscription) return;
            Pawn vessel = PawnsFinder.AllMapsWorldAndTemporary_Alive.Where(IsRyuzu).Where(r => r != dead && r.RaceProps.Humanlike)
                .OrderBy(r => r.Faction == dead.Faction ? 0 : 1).ThenBy(r => r.MapHeld == dead.MapHeld ? 0 : 1).FirstOrDefault();
            if (vessel == null) return;
            Roswaal.Transcribe(dead, vessel);
            Hediff ry = vessel.health.hediffSet.GetFirstHediffOfDef(RZ_EchidnaDefOf.RZ_RyuzuCopy);
            if (ry != null) vessel.health.RemoveHediff(ry);
            Find.LetterStack.ReceiveLetter("RZ_OmegaLabel".Translate(), "RZ_Omega".Translate(dead.Named("PAWN")), LetterDefOf.NeutralEvent, vessel);
        }

        public static void Vomit(Pawn p)
        {
            if (!p.RaceProps.Humanlike || p.Downed || !p.Awake() || p.jobs == null || p.CurJobDef == JobDefOf.Vomit) return;
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Vomit), JobCondition.InterruptForced, null, true);
        }
    }

    /// <summary>The Witch of Greed: her Gate, her miasma (when she lets it out), and a body that can't do much of anything.</summary>
    public class Hediff_WitchOfGreed : HediffWithComps
    {
        public bool boosted;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            Pawn p = pawn;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (p.Dead || boosted) return;
                boosted = true;
                Echidna.Boost(p);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref boosted, "boosted");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) boosted = true;   // anyone who had it before already got the old gift
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || !pawn.IsHashIntervalTick(60, delta) || RZ_EchidnaDefOf.RZ_MiasmaUnleashed == null) return;
            if (!pawn.health.hediffSet.HasHediff(RZ_EchidnaDefOf.RZ_MiasmaUnleashed)) return;
            // Let out in full, her miasma: everyone near retches, then loses their mind, then dies. A Sage candidate feels nothing.
            foreach (Pawn o in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 9.9f, true).OfType<Pawn>().ToList())
            {
                if (o == pawn || o.Dead || o.Faction == pawn.Faction || MiasmaUtility.Susceptibility(o) <= 0f) continue;
                MiasmaUtility.Expose(o, 0.035f);
                if (Rand.Chance(0.12f)) Echidna.Vomit(o);
            }
        }
    }

    public enum EchidnaArt { WorldMemory, Teleport, CastleOfDreams, Miasma, MakeRyuzu, ForgeMeteor, ArtificialSpirit, Charm }

    public class CompProperties_EchidnaArt : CompProperties_AbilityEffect
    {
        public EchidnaArt art;
        public float mana;
        public float strain;
        public CompProperties_EchidnaArt() => compClass = typeof(CompAbilityEffect_EchidnaArt);
    }

    public class CompAbilityEffect_EchidnaArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_EchidnaArt Props => (CompProperties_EchidnaArt)props;
        public bool AISkip => Props.art != EchidnaArt.WorldMemory && Props.art != EchidnaArt.Miasma
                              || Props.art == EchidnaArt.Miasma && parent.pawn.health.hediffSet.HasHediff(RZ_EchidnaDefOf.RZ_MiasmaUnleashed);

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.mana > 0f && !MiscMagic.CanUse(parent.pawn, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            var parts = new List<string>();
            if (Props.mana > 0f) parts.Add("RZ_SpellCost".Translate((Props.mana * ManaMods.CostFactor(parent.pawn)).ToString("0.00"), (ManaUtility.GateOf(parent.pawn)?.Mana ?? 0f).ToString("0.00")));
            if (Props.strain > 0f) parts.Add("RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent()));
            return parts.Count == 0 ? null : string.Join("\n", parts);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn c = parent.pawn, t = target.Pawn;
            switch (Props.art)
            {
                case EchidnaArt.Teleport:
                    if (c.Map == null || !target.Cell.InBounds(c.Map) || !target.Cell.Standable(c.Map) || target.Cell.Fogged(c.Map)) return false;
                    break;
                case EchidnaArt.CastleOfDreams:
                    if (t == null || t == c || !t.RaceProps.Humanlike || t.Dead) return false;
                    break;
                case EchidnaArt.ArtificialSpirit:
                    if (t == null || t.Dead || ManaUtility.GateOf(t) == null || (t.Faction != c.Faction && t != c)) return false;
                    break;
                case EchidnaArt.Charm:
                    if (t == null || t.Dead || !t.RaceProps.Humanlike) return false;
                    break;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            if (Props.mana > 0f) MiscMagic.Pay(c, Props.mana, 12f);
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, GreedUtility.FactorGene(c, "RZ_Greed"));
            Pawn t = target.Pawn;
            bool player = c.IsColonistPlayerControlled;
            switch (Props.art)
            {
                case EchidnaArt.WorldMemory:
                    if (!player) { Future(c); break; }
                    Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                    {
                        new FloatMenuOption("RZ_WM_Past".Translate(), () => Past(c)),
                        new FloatMenuOption("RZ_WM_Present".Translate(), () => Present(c, map)),
                        new FloatMenuOption("RZ_WM_Future".Translate(), () => Future(c)),
                    }));
                    break;
                case EchidnaArt.Teleport:
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = c.DrawPos, col = new Color(0.85f, 0.85f, 0.95f), radius = 0.9f, life = 0.8f });
                    c.Position = target.Cell;
                    c.Notify_Teleported(true, false);
                    if (FxManager.On) FxManager.Add(map, new FxSigil { at = c.DrawPos, col = new Color(0.85f, 0.85f, 0.95f), radius = 0.9f, life = 0.8f });
                    break;
                case EchidnaArt.CastleOfDreams:
                    if (!player) { Rummage(c, t); break; }
                    Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                    {
                        new FloatMenuOption("RZ_DreamDraw".Translate(t.Named("PAWN")), () => { DreamWorld w = DreamWorld.I; if (w != null) { w.owner ??= c; w.Draw(t, c); } }),
                        new FloatMenuOption("RZ_TeaSeal".Translate(), () => Seal(c, t)),
                        new FloatMenuOption("RZ_TeaRummage".Translate(), () => Rummage(c, t)),
                    }));
                    break;
                case EchidnaArt.Miasma:
                {
                    Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_EchidnaDefOf.RZ_MiasmaUnleashed);
                    if (h != null) c.health.RemoveHediff(h); else c.health.AddHediff(RZ_EchidnaDefOf.RZ_MiasmaUnleashed);
                    break;
                }
                case EchidnaArt.MakeRyuzu: MakeRyuzu(c, map); break;
                case EchidnaArt.ForgeMeteor:
                {
                    void Forge(string def)
                    {
                        List<ThingDef> all = new[] { "RZ_ConversationMirror", "RZ_StarStaff", "RZ_BeastBracelet", "RZ_FireRing", "RZ_AmplifierTube", "RZ_SilverCup", "RZ_AffinityPearl", "RZ_MagicStone", "RZ_ConcealmentCloak", "RZ_SubservienceCollar" }
                            .Select(n => DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(d => d != null).ToList();
                        ThingDef d = def != null ? DefDatabase<ThingDef>.GetNamedSilentFail(def) : all.RandomElementWithFallback();
                        if (d == null) return;
                        Thing made = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                        GenPlace.TryPlaceThing(made, c.Position, map, ThingPlaceMode.Near);
                        Messages.Message("RZ_MeteorForged".Translate(c.Named("PAWN"), made.LabelShort), made, MessageTypeDefOf.PositiveEvent, false);
                    }
                    if (!player) { Forge(null); break; }
                    Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                    {
                        new FloatMenuOption("RZ_ForgeMirror".Translate(), () => Forge("RZ_ConversationMirror")),
                        new FloatMenuOption("RZ_ForgeStarStaff".Translate(), () => Forge("RZ_StarStaff")),
                        new FloatMenuOption("RZ_ForgeExperiment".Translate(), () => Forge(null)),
                    }));
                    break;
                }
                case EchidnaArt.ArtificialSpirit:
                {
                    Hediff_Gate g = ManaUtility.GateOf(t);
                    void Give(ManaElement e)
                    {
                        if (!g.spirits.Contains(e)) g.spirits.Add(e);
                        if (!g.fullSpirits.Contains(e)) g.fullSpirits.Add(e);
                        g.RefreshSpells(false);
                        QuasiSpiritRenderer.Dirty();
                        Spirits.Sync(t);
                        Find.LetterStack.ReceiveLetter("RZ_ArtificialSpiritLabel".Translate(), "RZ_ArtificialSpirit".Translate(c.Named("PAWN"), t.Named("TARGET"), ManaUtility.Label(e)), LetterDefOf.PositiveEvent, t);
                    }
                    List<ManaElement> open = MagicArts.Six.Where(e => !g.fullSpirits.Contains(e)).ToList();
                    if (open.Count == 0) break;
                    if (!player) { Give(open.RandomElement()); break; }
                    Find.WindowStack.Add(new FloatMenu(open.Select(e => new FloatMenuOption(ManaUtility.Label(e), () => Give(e))).ToList()));
                    break;
                }
                case EchidnaArt.Charm:
                {
                    Hediff h = t.health.hediffSet.GetFirstHediffOfDef(RZ_EchidnaDefOf.RZ_EchidnaCharm) ?? t.health.AddHediff(RZ_EchidnaDefOf.RZ_EchidnaCharm);
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxAura { pawn = t, col = new Color(0.9f, 0.95f, 1f), size = 1f, life = 1.4f });
                    break;
                }
            }
        }

        /// <summary>The past: know a skill without the learning (and miss the learning).</summary>
        private static void Past(Pawn c)
        {
            if (c.skills == null) return;
            Find.WindowStack.Add(new FloatMenu(c.skills.skills.Where(s => !s.TotallyDisabled).Select(s => new FloatMenuOption(s.def.skillLabel.CapitalizeFirst(), () =>
            {
                s.Learn(6000f, true);
                c.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EchidnaDefOf.RZ_LearnedWithoutLearning);
                Messages.Message("RZ_WM_PastDone".Translate(c.Named("PAWN"), s.def.skillLabel), c, MessageTypeDefOf.PositiveEvent, false);
            })).ToList()));
        }

        /// <summary>The present: everything on the map, hidden or not, the way it is right now.</summary>
        private static void Present(Pawn c, Map map)
        {
            map.fogGrid.ClearAllFog();
            Crusch.Unveil(c, 55f);
            foreach (Building_MagicCircle b in map.listerThings.ThingsOfDef(RZ_SphinxDefOf.RZ_MagicCircle).OfType<Building_MagicCircle>())
                if (!b.discovered) { b.discovered = true; b.DirtyMapMesh(map); }
            Messages.Message("RZ_WM_PresentDone".Translate(c.Named("PAWN")), c, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>The future: for a day, she has already seen every blow coming.</summary>
        private static void Future(Pawn c)
        {
            Hediff h = c.health.hediffSet.GetFirstHediffOfDef(RZ_EchidnaDefOf.RZ_Foreseen) ?? c.health.AddHediff(RZ_EchidnaDefOf.RZ_Foreseen);
            h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
        }

        /// <summary>Knowledge: whatever is being researched, the answer is already written somewhere in the world's memory.</summary>
        private static void Knowledge(Pawn c)
        {
            ResearchProjectDef proj = Find.ResearchManager.GetProject();
            if (proj == null || proj.IsFinished) { Messages.Message("RZ_BookNoProject".Translate(c.Named("PAWN")), c, MessageTypeDefOf.NeutralEvent, false); return; }
            float pts = 1500f + 60f * (c.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0);
            Find.ResearchManager.AddProgress(proj, pts, c);
            Messages.Message("RZ_BookResearch".Translate(c.Named("PAWN"), proj.LabelCap, pts.ToString("0")), c, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>Tea in the Castle of Dreams, and every painful memory sealed away.</summary>
        private static void Seal(Pawn c, Pawn t)
        {
            var mem = t.needs?.mood?.thoughts?.memories;
            int n = 0;
            if (mem != null)
                foreach (Thought_Memory m in mem.Memories.Where(m => m.MoodOffset() < 0f).ToList()) { mem.RemoveMemory(m); n++; }
            mem?.TryGainMemory(RZ_EchidnaDefOf.RZ_TeaParty);
            Messages.Message("RZ_TeaSealed".Translate(c.Named("PAWN"), t.Named("TARGET"), n), t, MessageTypeDefOf.PositiveEvent, false);
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxMist { at = t.DrawPos, radius = 0.9f, col = new Color(0.85f, 0.85f, 0.95f, 0.45f), glow = true, life = 2f });
        }

        /// <summary>Tea in the Castle of Dreams, while she goes through their memories.</summary>
        private static void Rummage(Pawn c, Pawn t)
        {
            SkillRecord best = t.skills?.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).FirstOrDefault();
            if (best != null && c.skills != null) c.skills.Learn(best.def, 3000f, true);
            t.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_EchidnaDefOf.RZ_TeaParty);
            Messages.Message("RZ_MemoriesScouredMsg".Translate(c.Named("PAWN"), t.Named("TARGET"), best?.def.label ?? "-"), new LookTargets(c, t), MessageTypeDefOf.PositiveEvent, false);
            if (t.Spawned && FxManager.On) FxManager.Add(t.Map, new FxMist { at = t.DrawPos, radius = 0.9f, col = new Color(0.85f, 0.85f, 0.95f, 0.45f), glow = true, life = 2f });
        }

        /// <summary>A Ryuzu copy: an artificial Od, a body made of mana, and enough sense to follow orders from birth.</summary>
        private static void MakeRyuzu(Pawn c, Map map)
        {
            PawnKindDef kind = c.Faction == Faction.OfPlayer ? PawnKindDefOf.Colonist : c.kindDef;
            Pawn r;
            try
            {
                r = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, c.Faction, PawnGenerationContext.NonPlayer, fixedGender: Gender.Female,
                    fixedBiologicalAge: 16f, fixedChronologicalAge: 16f, canGeneratePawnRelations: false, forceGenerateNewPawn: true,
                    forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
            }
            catch { return; }
            string[] names = { "Shima", "Bilma", "Theta", "Sigma", "Delta", "Lambda" };
            r.Name = new NameTriple("Ryuzu", "Ryuzu", names.RandomElement());
            if (r.story != null)
            {
                HairDef hair = DefDatabase<HairDef>.AllDefsListForReading.FirstOrDefault(h => h.defName.Contains("Long"));
                if (hair != null) r.story.hairDef = hair;
                r.story.HairColor = new Color(0.96f, 0.7f, 0.8f);
            }
            if (r.skills != null) foreach (SkillRecord s in r.skills.skills) { s.Level = Mathf.Min(s.Level, 4); s.passion = Passion.None; }
            r.health.AddHediff(RZ_EchidnaDefOf.RZ_RyuzuCopy);
            if (RZMod.Settings.characterTraits && r.story?.traits != null && RZ_Persona2DefOf.RZ_P_DiligentCopy != null && !r.story.traits.HasTrait(RZ_Persona2DefOf.RZ_P_DiligentCopy)) r.story.traits.GainTrait(new Trait(RZ_Persona2DefOf.RZ_P_DiligentCopy));
            PawnCopy.Spawn(r, c.Position, map, c);
            if (FxManager.On) FxManager.Add(map, new FxSigil { at = r.DrawPos, col = new Color(0.72f, 0.95f, 0.78f), radius = 1f, life = 1.4f });
            Find.LetterStack.ReceiveLetter("RZ_RyuzuLabel".Translate(), "RZ_Ryuzu".Translate(c.Named("PAWN"), r.Named("COPY")), LetterDefOf.PositiveEvent, r);
        }
    }
}

namespace ReZeroAuthorities
{
    public static class EchidnaFx
    {
        /// <summary>Her miasma, let out: a slow dark haze rolling off her.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (d.Light || RZ_EchidnaDefOf.RZ_MiasmaUnleashed == null || !p.health.hediffSet.HasHediff(RZ_EchidnaDefOf.RZ_MiasmaUnleashed)) return;
            for (int k = 0; k < 6; k++)
            {
                float ph = Mathf.Repeat(clock * 0.25f + k / 6f, 1f);
                Vector3 at = p.DrawPos + FxMath.Dir(k * 60f + clock * 8f) * (0.6f + ph * 4f);
                d.Sprite(FxMats.Puff, new Color(0.22f, 0.1f, 0.28f, 0.4f * (1f - ph)), at, 1.2f + ph * 2.4f, clock * 10f + k * 40f, -0.01f);
            }
        }
    }
}
