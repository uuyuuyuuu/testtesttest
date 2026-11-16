using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld.Planet;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // More dev tools. Debug actions → "Re:Zero Authorities", and the dev-mode Re:Zero button on a pawn (Magic, Items
    // and World submenus).

    public static class RZDevTools
    {
        private const string Cat = "Re:Zero Authorities";

        // ── Pawn menu ──

        public static IEnumerable<FloatMenuOption> PawnOptions(Pawn p)
        {
            yield return new FloatMenuOption("Magic...", () => Find.WindowStack.Add(DevMenu(MagicOptions(p).ToList())));
            yield return new FloatMenuOption("Conditions...", () => Find.WindowStack.Add(DevMenu(ConditionOptions(p).ToList())));
            yield return new FloatMenuOption("Divine Protection...", () => Find.WindowStack.Add(DevMenu(DivineProtections.All
                .Select(t => new FloatMenuOption(t.degreeDatas[0].label, () => DivineProtections.Give(p, t))).ToList())));
            yield return new FloatMenuOption("Reset every ability cooldown", () => ResetCooldowns(p));
            if (p.story?.traits != null && !SoulMarriage.Knows(p))
                yield return new FloatMenuOption("Teach the Soul Marriage technique", () => { p.story.traits.GainTrait(new Trait(RZ_SoulDefOf.RZ_SoulMarriageArt)); SoulMarriage.Sync(p); });
            yield return new FloatMenuOption("Emilia's ice...", () => Find.WindowStack.Add(DevMenu(IceOptions(p).ToList())));
            yield return new FloatMenuOption("Crusch...", () => Find.WindowStack.Add(DevMenu(CruschOptions(p).ToList())));
            yield return new FloatMenuOption("Julius...", () => Find.WindowStack.Add(DevMenu(JuliusOptions(p).ToList())));
            yield return new FloatMenuOption("Make like Beatrice (yin and water prodigy, master healer)", () =>
            {
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g == null) { MakeCaster(p, 4, false); g = ManaUtility.GateOf(p); }
                if (g == null) return;
                g.aptitude = 4;
                foreach (ManaElement e in new[] { ManaElement.Yin, ManaElement.Water }) { if (!g.elements.Contains(e)) g.elements.Add(e); g.practice[e] = Mathf.Max(g.Practice(e), 3000f); }
                if (g.Need != null) g.Need.CurLevel = g.Need.MaxLevel;
                g.RefreshSpells(true);
            });
            yield return new FloatMenuOption("Make like Roswaal (Sorcery, six-element prodigy, every Al spell, Soul Transcription, melee 17, black gloves)", () =>
            {
                if (!DivineProtections.HasTrait(p, RZ_RoswaalDefOf.RZ_DP_Sorcery)) DivineProtections.Give(p, RZ_RoswaalDefOf.RZ_DP_Sorcery);
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g == null) { MakeCaster(p, 4, true); g = ManaUtility.GateOf(p); }
                if (g == null) return;
                g.aptitude = 4;
                if (!g.quirks.Contains(GateQuirk.Wide)) g.quirks.Add(GateQuirk.Wide);
                foreach (ManaElement e in MagicArts.Six) { if (!g.elements.Contains(e)) g.elements.Add(e); g.practice[e] = Mathf.Max(g.Practice(e), 2000f); }
                LearnGrimoires(g);
                if (g.Need != null) g.Need.CurLevel = g.Need.MaxLevel;
                if (p.story?.traits != null && !p.story.traits.HasTrait(RZ_RoswaalDefOf.RZ_SoulTranscriber)) p.story.traits.GainTrait(new Trait(RZ_RoswaalDefOf.RZ_SoulTranscriber));
                SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
                if (melee != null && melee.Level < 17) melee.Level = 17;
                Roswaal.Sync(p);
                if (p.apparel != null && !p.apparel.WornApparel.Any(w => w.def == RZ_RoswaalDefOf.RZ_RoswaalGloves))
                    p.apparel.Wear((Apparel)ThingMaker.MakeThing(RZ_RoswaalDefOf.RZ_RoswaalGloves), false);
            });
            yield return new FloatMenuOption("Echidna...", () => Find.WindowStack.Add(DevMenu(new List<FloatMenuOption>
            {
                new FloatMenuOption("Give the Witch's Gate (all six elements, every spell)", () => Echidna.MakeWitch(p)),
                new FloatMenuOption("Make a Ryuzu copy beside this pawn", () =>
                {
                    AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail("RZ_MakeRyuzu");
                    if (a == null) return;
                    if (p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
                    p.abilities.GetAbility(a, true)?.CompOfType<CompAbilityEffect_EchidnaArt>()?.Apply(new LocalTargetInfo(p), LocalTargetInfo.Invalid);
                }),
            })));
            yield return new FloatMenuOption("Gluttony's techniques...", () => Find.WindowStack.Add(DevMenu(GlutTechOptions(p).ToList())));
            yield return new FloatMenuOption("The undead and Sphinx...", () => Find.WindowStack.Add(DevMenu(UndeadOptions(p).ToList())));
            yield return new FloatMenuOption("Faust, Sergei, Lilac and Shion...", () => Find.WindowStack.Add(DevMenu(MiscArtOptions(p).ToList())));
            yield return new FloatMenuOption("Halibel and Cecilus...", () => Find.WindowStack.Add(DevMenu(HalibelOptions(p).ToList())));
            yield return new FloatMenuOption("Reinhard and Reid...", () => Find.WindowStack.Add(DevMenu(ReinhardOptions(p).ToList())));
            yield return new FloatMenuOption("Chisha and Arakiya...", () => Find.WindowStack.Add(DevMenu(EaterOptions(p).ToList())));
            yield return new FloatMenuOption("Shinobi...", () => Find.WindowStack.Add(DevMenu(ShinobiOptions(p).ToList())));
            yield return new FloatMenuOption("Spirits...", () => Find.WindowStack.Add(DevMenu(SpiritOptions(p).ToList())));
            yield return new FloatMenuOption("Insect Cage...", () => Find.WindowStack.Add(DevMenu(InsectOptions(p).ToList())));
            yield return new FloatMenuOption("Ram and Rem...", () => Find.WindowStack.Add(DevMenu(OniOptions(p).ToList())));
            yield return new FloatMenuOption("Give a Book of Wisdom", () => GenPlace.TryPlaceThing(ThingMaker.MakeThing(ThingDef.Named("RZ_BookOfWisdom")), p.Position, p.Map, ThingPlaceMode.Near));
        }

        private static IEnumerable<FloatMenuOption> ReinhardOptions(Pawn p)
        {
            yield return new FloatMenuOption("Make like Reinhard (Sword Saint, excess mana circulation, Reid in hand)", () =>
            {
                DivineProtections.Give(p, RZ_DPDefOf.RZ_DP_SwordSaint);
                if (!p.story.traits.HasTrait(RZ_ReinhardDefOf.RZ_ExcessMana)) p.story.traits.GainTrait(new Trait(RZ_ReinhardDefOf.RZ_ExcessMana));
                GiveReid(p);
                ReinhardArts.Sync(p);
            });
            yield return new FloatMenuOption("Make like Reid (Sword Saint, heavenly sword)", () =>
            {
                DivineProtections.Give(p, RZ_DPDefOf.RZ_DP_SwordSaint);
                if (!p.story.traits.HasTrait(RZ_ReinhardDefOf.RZ_HeavenlySword)) p.story.traits.GainTrait(new Trait(RZ_ReinhardDefOf.RZ_HeavenlySword));
                ReinhardArts.Sync(p);
            });
            yield return new FloatMenuOption("Give Dragon Sword Reid", () => GiveReid(p));
            CompEnchantedSword w = EnchantedSwords.Wielded(p);
            if (w != null && w.Kind == SwordKind.Reid && !w.drawn) yield return new FloatMenuOption("Draw Reid now", () => EnchantedSwords.DrawReid(p, w));
            yield return new FloatMenuOption("Reset Sword Saint cooldowns", () =>
            {
                foreach (Ability a in p.abilities?.abilities ?? new List<Ability>()) if (a.def.defName.StartsWith("RZ_") && a.CompOfType<CompAbilityEffect_SaintArt>() != null) a.ResetCooldown();
            });
        }

        private static IEnumerable<FloatMenuOption> GlutTechOptions(Pawn p)
        {
            yield return new FloatMenuOption("Grant every borrowed technique (permanent, for testing)", () =>
            {
                foreach (AbilityDef a in new[] { RZ_GlutTechDefOf.RZ_Feat_FistKing, RZ_GlutTechDefOf.RZ_Feat_Serpent, RZ_GlutTechDefOf.RZ_Feat_Compactor, RZ_GlutTechDefOf.RZ_Feat_Balladeer,
                                                 RZ_GlutTechDefOf.RZ_Feat_TwilightMage, RZ_GlutTechDefOf.RZ_Feat_ManusMagister, RZ_GlutTechDefOf.RZ_Feat_BloodOni, RZ_GlutTechDefOf.RZ_Feat_Rainbows })
                    if (a != null && p.abilities.GetAbility(a, true) == null) p.abilities.GainAbility(a);
                foreach (HediffDef h in new[] { RZ_GlutTechDefOf.RZ_Feat_SnowVallum, RZ_GlutTechDefOf.RZ_Feat_Saintess })
                    if (h != null && !p.health.hediffSet.HasHediff(h)) p.health.AddHediff(h);
            });
            foreach (string n in new[] { "RZ_EclipsingBinary", "RZ_AstralEclipse", "RZ_EarthThrow", "RZ_RuiSplit", "RZ_RuiAttach", "RZ_ErasingBlast" })
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a != null && p.abilities.GetAbility(a, true) == null) yield return new FloatMenuOption("Grant " + a.label, () => p.abilities.GainAbility(a));
            }
            yield return new FloatMenuOption("Re-read what Gluttony knows about everyone eaten who is still alive (new techniques)", () =>
            {
                foreach (StoredMemory m in GluttonyComponent.Instance?.library ?? new List<StoredMemory>())
                    if (m.VictimRestorable) { GluttonyUtility.DeriveFeats(m.victim, m); GlutTech.DeriveMore(m.victim, m); GlutTech.CaptureGate(m.victim, m); }
            });
        }

        private static IEnumerable<FloatMenuOption> UndeadOptions(Pawn p)
        {
            yield return new FloatMenuOption("Make like Sphinx (alive: perfected Sacrament, Echidna's replica, all six elements, staff)", () => Sphinx.Make(p, false));
            yield return new FloatMenuOption("Make like Sphinx, undead (she re-forms while a copy stands)", () => Sphinx.Make(p, true));
            yield return new FloatMenuOption("Teach the incomplete Sacrament (corpse soldiers)", () =>
            {
                if (!p.story.traits.HasTrait(RZ_UndeadDefOf.RZ_ImmortalKing)) p.story.traits.GainTrait(new Trait(RZ_UndeadDefOf.RZ_ImmortalKing, 1));
                if (ManaUtility.GateOf(p) == null && ManaUtility.Eligible(p)) MakeCaster(p, 2, false);
                Undead.Sync(p);
            });
            yield return new FloatMenuOption("Raise every corpse within 15 cells as corpse soldiers", () =>
            {
                foreach (Corpse c in GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 14.9f, true).OfType<Corpse>().ToList()) Undead.Raise(c, p);
            });
            yield return new FloatMenuOption("Call every humanlike corpse within 15 cells into a zombie vessel", () =>
            {
                foreach (Corpse c in GenRadial.RadialDistinctThingsAround(p.Position, p.Map, 14.9f, true).OfType<Corpse>().Where(c => c.InnerPawn.RaceProps.Humanlike).ToList())
                    Undead.MakeZombie(c.InnerPawn, p, c.Position, p.Map);
            });
            yield return new FloatMenuOption("Turn this pawn into a zombie (corebug)", () =>
            {
                if (Undead.Is(p)) return;
                var u = (Hediff_Undead)HediffMaker.MakeHediff(RZ_UndeadDefOf.RZ_CorebugZombie, p);
                u.soul = Undead.NewSoul();
                u.corePart = p.health.hediffSet.GetNotMissingParts().Where(x => x.depth == BodyPartDepth.Outside && x.coverageAbs > 0f).RandomElementByWeightWithFallback(x => x.coverageAbs);
                p.health.AddHediff(u);
                p.needs?.AddOrRemoveNeedsAsAppropriate();
            });
            yield return new FloatMenuOption("Infect with parasites", () => Undead.Infect(p, Find.FactionManager.RandomEnemyFaction(false, false, true)));
            yield return new FloatMenuOption("Parasites take over now", () =>
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_UndeadDefOf.RZ_ParasiteInfection);
                if (h != null) p.health.RemoveHediff(h);
                Undead.Takeover(p, Find.FactionManager.RandomEnemyFaction(false, false, true));
            });
            foreach (string inc in new[] { "RZ_CorpseSoldierRaid", "RZ_GreatDisaster", "RZ_ContaminatedWater" })
            {
                IncidentDef d = DefDatabase<IncidentDef>.GetNamedSilentFail(inc);
                if (d == null) continue;
                yield return new FloatMenuOption("Fire incident: " + d.label, () =>
                {
                    IncidentParms parms = StorytellerUtility.DefaultParmsNow(d.category, p.Map);
                    parms.forced = true;
                    d.Worker.TryExecute(parms);
                });
            }
        }

        private static IEnumerable<FloatMenuOption> MiscArtOptions(Pawn p)
        {
            foreach ((string label, TraitDef t) in new[] { ("Teach the explosion technique (Faust)", RZ_MiscMagicDefOf.RZ_ExplosionFormulas), ("Give mana poisoning (Sergei)", RZ_MiscMagicDefOf.RZ_ManaPoisoner),
                                                          ("Teach dream arts (Lilac)", RZ_MiscMagicDefOf.RZ_DreamArts), ("Teach otherworldly magic (Shion)", RZ_MiscMagicDefOf.RZ_OtherworldMagic) })
            {
                TraitDef td = t;
                if (td == null || p.story.traits.HasTrait(td)) continue;
                yield return new FloatMenuOption(label, () =>
                {
                    p.story.traits.GainTrait(new Trait(td));
                    if (td != RZ_MiscMagicDefOf.RZ_ManaPoisoner && ManaUtility.GateOf(p) == null && ManaUtility.Eligible(p)) MakeCaster(p, 3, false);
                    MiscMagic.Sync(p);
                });
            }
        }

        private static IEnumerable<FloatMenuOption> HalibelOptions(Pawn p)
        {
            yield return new FloatMenuOption("Make like Halibel (jonin, shinobi master, killing curse)", () =>
            {
                if (Shinobi.Rank(p) < 3) Shinobi.SetRank(p, 3);
                if (!p.story.traits.HasTrait(RZ_HalibelDefOf.RZ_ShinobiMaster)) p.story.traits.GainTrait(new Trait(RZ_HalibelDefOf.RZ_ShinobiMaster));
                if (!Curses.IsArtist(p)) p.story.traits.GainTrait(new Trait(RZ_CurseDefOf.RZ_CurseArtist));
                Shinobi.Sync(p); Halibel.Sync(p);
            });
            yield return new FloatMenuOption("Make like Cecilus (blue lightning, Fiend Sword in hand)", () =>
            {
                if (!p.story.traits.HasTrait(RZ_CecilusDefOf.RZ_BlueLightning)) p.story.traits.GainTrait(new Trait(RZ_CecilusDefOf.RZ_BlueLightning));
                GiveSword(p, "RZ_FiendSwordMurasame");
                Cecilus.Sync(p); ReinhardArts.Sync(p);
            });
            yield return new FloatMenuOption("Give the Dream Sword", () => GiveSword(p, "RZ_DreamSwordMasayume"));
            yield return new FloatMenuOption("Max out Cecilus's concentration", () =>
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_CecilusDefOf.RZ_Concentration) ?? p.health.AddHediff(RZ_CecilusDefOf.RZ_Concentration);
                h.Severity = 1f;
            });
            yield return new FloatMenuOption("Make 3 clones now", () => Halibel.MakeClones(p, 3));
        }

        private static void GiveSword(Pawn p, string def)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(def);
            if (d == null || p.equipment == null) return;
            if (p.equipment.Primary != null) p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position);
            p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(d));
        }

        private static void GiveReid(Pawn p)
        {
            if (p.equipment == null || EnchantedSwords.Wielded(p)?.Kind == SwordKind.Reid) return;
            ThingWithComps sword = (ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("RZ_DragonSwordReid"));
            if (p.equipment.Primary != null) p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position);
            p.equipment.AddEquipment(sword);
        }

        private static IEnumerable<FloatMenuOption> EaterOptions(Pawn p)
        {
            if (!Noh.Knows(p)) yield return new FloatMenuOption("Teach Noh", () => { p.story.traits.GainTrait(new Trait(RZ_NohDefOf.RZ_NohArt)); Noh.Sync(p); });
            yield return new FloatMenuOption("Steal the colours of every humanlike on the map (up to the limit)", () =>
            {
                if (!Noh.Knows(p)) { p.story.traits.GainTrait(new Trait(RZ_NohDefOf.RZ_NohArt)); Noh.Sync(p); }
                Hediff_NohMasks h = Noh.Masks(p) ?? (Hediff_NohMasks)p.health.AddHediff(RZ_NohDefOf.RZ_NohMasks);
                foreach (Pawn o in p.Map.mapPawns.AllPawnsSpawned.Where(o => o != p && o.RaceProps.Humanlike).Take(Hediff_NohMasks.Max - h.masks.Count)) h.masks.Add(NohMask.Of(o));
            });
            yield return new FloatMenuOption("Make like Arakiya (spirit eater, every element eaten, a pillar, the wand)", () =>
            {
                if (!SpiritEaters.Is(p)) p.story.traits.GainTrait(new Trait(RZ_EaterDefOf.RZ_SpiritEater));
                foreach (ManaElement e in MagicArts.Six) SpiritEaters.Eat(p, e, 2f, 0f);
                Pawn pillar = p.Map?.mapPawns.FreeColonistsSpawned.Where(o => o != p).OrderBy(o => o.Position.DistanceToSquared(p.Position)).FirstOrDefault();
                if (pillar != null && p.health.hediffSet.GetFirstHediff<Hediff_Pillar>() == null)
                {
                    var h = (Hediff_Pillar)HediffMaker.MakeHediff(RZ_EaterDefOf.RZ_Pillar, p); h.pillar = pillar; p.health.AddHediff(h);
                }
                if (p.equipment != null && p.equipment.Primary?.def != RZ_EaterDefOf.RZ_EaterWand)
                {
                    if (p.equipment.Primary != null) p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position);
                    p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(RZ_EaterDefOf.RZ_EaterWand));
                }
                SpiritEaters.Sync(p);
            });
            if (!SpiritEaters.Is(p)) yield return new FloatMenuOption("Make a spirit eater", () => { p.story.traits.GainTrait(new Trait(RZ_EaterDefOf.RZ_SpiritEater)); SpiritEaters.Sync(p); });
            Hediff sat = p.health.hediffSet.GetFirstHediffOfDef(RZ_EaterDefOf.RZ_SpiritSaturation);
            if (sat != null) yield return new FloatMenuOption("Clear spirit saturation", () => p.health.RemoveHediff(sat));
        }

        private static IEnumerable<FloatMenuOption> ShinobiOptions(Pawn p)
        {
            for (int r = 1; r <= 3; r++)
            {
                int rr = r;
                yield return new FloatMenuOption("Make shinobi: " + ("RZ_ShinobiRank_" + r).Translate(), () => Shinobi.SetRank(p, rr));
            }
            yield return new FloatMenuOption("Make like Olbart (jonin, Infantilization, melee 18)", () =>
            {
                Shinobi.SetRank(p, 3);
                if (!p.story.traits.HasTrait(RZ_ShinobiDefOf.RZ_InfantilizationArt)) p.story.traits.GainTrait(new Trait(RZ_ShinobiDefOf.RZ_InfantilizationArt));
                SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
                if (melee != null && melee.Level < 18) melee.Level = 18;
                Shinobi.Sync(p);
            });
            if (Shinobi.Rank(p) > 0) yield return new FloatMenuOption("Remove shinobi rank", () => Shinobi.SetRank(p, 0));
            yield return new FloatMenuOption("Spawn a Book of Techniques", () => GenPlace.TryPlaceThing(ThingMaker.MakeThing(ThingDef.Named("RZ_BookOfTechniques")), p.Position, p.Map, ThingPlaceMode.Near));
            yield return new FloatMenuOption("Spawn 10 ration balls", () => { Thing t = ThingMaker.MakeThing(ThingDef.Named("RZ_RationBall")); t.stackCount = 10; GenPlace.TryPlaceThing(t, p.Position, p.Map, ThingPlaceMode.Near); });
            Hediff inf = p.health.hediffSet.GetFirstHediffOfDef(RZ_ShinobiDefOf.RZ_Infantilized);
            if (inf != null) yield return new FloatMenuOption("Undo infantilization", () => (inf as Hediff_Infantilized)?.Undo());
            yield return new FloatMenuOption("Send shinobi assassins now", () =>
            {
                IncidentDef inc = DefDatabase<IncidentDef>.GetNamedSilentFail("RZ_ShinobiAssassins");
                if (inc == null || p.Map == null) return;
                inc.Worker.TryExecute(StorytellerUtility.DefaultParmsNow(inc.category, p.Map));
            });
        }

        private static IEnumerable<FloatMenuOption> SpiritOptions(Pawn p)
        {
            foreach (ManaElement e in MagicArts.Six)
            {
                ManaElement ee = e;
                yield return new FloatMenuOption("Spawn a wild spirit: " + ManaUtility.Label(e), () =>
                    Spirits.Spawn(p.Map, CellFinder.StandableCellNear(p.Position, p.Map, 4f), Spirits.Wild(ee), ee, null, null, false, GenDate.TicksPerDay * 2));
            }
            yield return new FloatMenuOption("Spawn an evil spirit (hostile)", () =>
            {
                Pawn s = Spirits.Spawn(p.Map, CellFinder.StandableCellNear(p.Position, p.Map, 6f), RZ_SpiritsDefOf.RZ_EvilSpirit, ManaElement.Yin, null, null, true, GenDate.TicksPerDay * 2);
                s?.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
            });
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g != null)
                foreach (ManaElement e in MagicArts.Six.Where(x => !g.fullSpirits.Contains(x)))
                {
                    ManaElement ee = e;
                    yield return new FloatMenuOption("Contract a full spirit: " + ManaUtility.Label(e), () =>
                    {
                        if (!g.spirits.Contains(ee)) g.spirits.Add(ee);
                        g.fullSpirits.Add(ee);
                        g.RefreshSpells(false); QuasiSpiritRenderer.Dirty(); Spirits.Sync(p);
                    });
                }
            yield return new FloatMenuOption("Give a glintstone (anchor)", () => p.inventory?.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_ManaDepthDefOf.RZ_Glintstone)));
            yield return new FloatMenuOption("Give Zarestia's Light Sphere", () => p.inventory?.innerContainer.TryAdd(ThingMaker.MakeThing(RZ_SpiritsDefOf.RZ_LightSphereItem)));
            if (!p.health.hediffSet.HasHediff(RZ_SpiritsDefOf.RZ_Possessed)) yield return new FloatMenuOption("Possess this pawn", () => p.health.AddHediff(RZ_SpiritsDefOf.RZ_Possessed));
        }

        private static IEnumerable<FloatMenuOption> InsectOptions(Pawn p)
        {
            var all = (InsectKind[])System.Enum.GetValues(typeof(InsectKind));
            if (p.genes != null && !Insects.Tribe(p)) yield return new FloatMenuOption("Add Insect Cage blood", () => p.genes.AddGene(RZ_InsectDefOf.RZ_InsectCage, true));
            yield return new FloatMenuOption("Make like Kafma (tribe-born, every insect, the organ)", () =>
            {
                if (p.genes != null && !Insects.Tribe(p)) p.genes.AddGene(RZ_InsectDefOf.RZ_InsectCage, true);
                foreach (InsectKind k in all) Insects.Give(p, k);
            });
            yield return new FloatMenuOption("Make like Elcain (tribe-born sniper: mana-devouring insects, compound eyes)", () =>
            {
                if (p.genes != null && !Insects.Tribe(p)) p.genes.AddGene(RZ_InsectDefOf.RZ_InsectCage, true);
                Insects.Give(p, InsectKind.ManaDevourer); Insects.Give(p, InsectKind.CompoundEyes);
            });
            foreach (InsectKind k in all.Where(k => !Insects.Has(p, k)))
            {
                InsectKind kk = k;
                yield return new FloatMenuOption("Give insect: " + ("RZ_Insect_" + k).Translate(), () => Insects.Give(p, kk));
            }
            yield return new FloatMenuOption("Spawn an Abyss insect", () => GenPlace.TryPlaceThing(ThingMaker.MakeThing(RZ_InsectDefOf.RZ_AbyssInsect), p.Position, p.Map, ThingPlaceMode.Near));
            yield return new FloatMenuOption("Implant an insect egg in this pawn", () => p.health.AddHediff(RZ_InsectDefOf.RZ_InsectEgg));
            yield return new FloatMenuOption("Send Insect Cage assassins now", () =>
            {
                IncidentDef inc = DefDatabase<IncidentDef>.GetNamedSilentFail("RZ_InsectAssassins");
                if (inc == null || p.Map == null) return;
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(inc.category, p.Map);
                inc.Worker.TryExecute(parms);
            });
        }

        private static IEnumerable<FloatMenuOption> OniOptions(Pawn p)
        {
            void Caster(ManaElement e, int apt)
            {
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g == null) { MakeCaster(p, apt, false); g = ManaUtility.GateOf(p); }
                if (g == null) return;
                g.aptitude = Mathf.Max(g.aptitude, apt);
                if (!g.elements.Contains(e)) g.elements.Add(e);
                g.practice[e] = Mathf.Max(g.Practice(e), 1300f);
                g.RefreshSpells(true);
            }
            void Arm(ThingDef d)
            {
                if (p.equipment == null) return;
                if (p.equipment.Primary != null) p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position);
                p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null));
            }
            if (p.genes != null && !Oni.Is(p)) yield return new FloatMenuOption("Add oni blood", () => { p.genes.AddGene(RZ_OniDefOf.RZ_Oni, true); Oni.Sync(p); });
            yield return new FloatMenuOption("Make like Ram (oni, severed horn, wind mage, horn wand)", () =>
            {
                if (p.genes != null && !Oni.Is(p)) p.genes.AddGene(RZ_OniDefOf.RZ_Oni, true);
                if (!Oni.Severed(p)) Oni.SeverHorn(p);
                Caster(ManaElement.Wind, 3);
                Arm(RZ_OniDefOf.RZ_RamWand);
                Oni.Sync(p);
            });
            yield return new FloatMenuOption("Make like Rem (oni, water mage, morningstar)", () =>
            {
                if (p.genes != null && !Oni.Is(p)) p.genes.AddGene(RZ_OniDefOf.RZ_Oni, true);
                Caster(ManaElement.Water, 2);
                Arm(ThingDef.Named("RZ_Morningstar"));
                Oni.Sync(p);
            });
            if (Oni.Is(p) && !Oni.Severed(p)) yield return new FloatMenuOption("Sever the horn", () => Oni.SeverHorn(p));
            if (Oni.Severed(p)) yield return new FloatMenuOption("Restore the horn", () => { p.health.RemoveHediff(p.health.hediffSet.GetFirstHediffOfDef(RZ_OniDefOf.RZ_HornSevered)); Oni.Sync(p); });
            if (Oni.Severed(p)) yield return new FloatMenuOption("Infuse the stump with mana (as a master)", () => { Hediff_HornSevered h = p.health.hediffSet.GetFirstHediff<Hediff_HornSevered>(); h.lastInfused = Find.TickManager.TicksGame; h.Severity = 0.1f; });
            Pawn other = p.Map?.mapPawns.AllPawnsSpawned.Where(o => o != p && Oni.Is(o) && o.relations != null).OrderBy(o => o.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if (other != null && Oni.Twin(p) == null && p.relations != null)
                yield return new FloatMenuOption($"Make {other.LabelShort} this pawn's twin", () => { p.relations.AddDirectRelation(PawnRelationDefOf.Sibling, other); Oni.Sync(p); Oni.Sync(other); });
        }

        private static IEnumerable<FloatMenuOption> JuliusOptions(Pawn p)
        {
            yield return new FloatMenuOption("Make like Julius (Gathering Spirits, wind mage, all six spirits, melee 14)", () =>
            {
                if (!DivineProtections.HasTrait(p, RZ_DPDefOf.RZ_DP_GatheringSpirits)) DivineProtections.Give(p, RZ_DPDefOf.RZ_DP_GatheringSpirits);
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g == null) { MakeCaster(p, 3, false); g = ManaUtility.GateOf(p); }
                if (g == null) return;
                if (!g.elements.Contains(ManaElement.Wind)) g.elements.Add(ManaElement.Wind);
                g.spirits.Clear(); g.spirits.AddRange(MagicArts.Six); g.spiritsTiredUntil = 0;
                g.RefreshSpells(true); QuasiSpiritRenderer.Dirty();
                SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
                if (melee != null && melee.Level < 14) melee.Level = 14;
            });
            Hediff_Gate gate = ManaUtility.GateOf(p);
            if (gate == null) yield break;
            if (!gate.bloomed) yield return new FloatMenuOption("Bloom the spirits", () => SpiritKnight.Bloom(gate, true));
            else yield return new FloatMenuOption("Un-bloom the spirits", () => gate.bloomed = false);
            if (gate.spirits.Count > 0)
                yield return new FloatMenuOption("Sever the contracts (as if the name were eaten)", () =>
                {
                    gate.formerSpirits = Mathf.Max(gate.formerSpirits, gate.spirits.Count);
                    gate.spirits.Clear(); gate.RefreshSpells(false); QuasiSpiritRenderer.Dirty();
                });
            if (SpiritKnight.Sealed(p))
                yield return new FloatMenuOption("Break the yin seal", () => p.health.RemoveHediff(p.health.hediffSet.GetFirstHediffOfDef(RZ_JuliusDefOf.RZ_YinSeal)));
            else
                yield return new FloatMenuOption("Yin-seal this pawn", () => p.health.AddHediff(RZ_JuliusDefOf.RZ_YinSeal));
        }

        private static IEnumerable<FloatMenuOption> CruschOptions(Pawn p)
        {
            yield return new FloatMenuOption("Make like Crusch (Wind Reading, wind mage, Dragon Eye, melee 15)", () =>
            {
                if (!DivineProtections.HasTrait(p, RZ_DPDefOf.RZ_DP_WindReading)) DivineProtections.Give(p, RZ_DPDefOf.RZ_DP_WindReading);
                Hediff_Gate g = ManaUtility.GateOf(p);
                if (g == null) { MakeCaster(p, 3, false); g = ManaUtility.GateOf(p); }
                if (g != null)
                {
                    if (!g.elements.Contains(ManaElement.Wind)) g.elements.Add(ManaElement.Wind);
                    g.practice[ManaElement.Wind] = Mathf.Max(g.Practice(ManaElement.Wind), 1200f);
                    g.RefreshSpells(true);
                }
                SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
                if (melee != null && melee.Level < 15) melee.Level = 15;
                Crusch.AwakenEye(p, false);
            });
            if (!Crusch.HasEye(p)) yield return new FloatMenuOption("Give a dragon eye", () => Crusch.AwakenEye(p, true));
            yield return new FloatMenuOption("Curse with Dragon's Blood (60%)", () =>
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_DragonBloodCurse) ?? p.health.AddHediff(RZ_LustDefOf.RZ_DragonBloodCurse);
                h.Severity = 0.6f; Crusch.Sync(p);
            });
            Hediff curse = p.health.hediffSet.GetFirstHediffOfDef(RZ_LustDefOf.RZ_DragonBloodCurse);
            if (curse != null) yield return new FloatMenuOption("Lift the Dragon's Blood curse", () => p.health.RemoveHediff(curse));
        }

        private static IEnumerable<FloatMenuOption> IceOptions(Pawn p)
        {
            yield return new FloatMenuOption("Make like Emilia (half-elf, prodigy Gate of water and fire, Ice Brand Arts, Puck, robe)", () => MakeEmilia(p));
            if (p.story?.traits != null && !IceBrand.Knows(p))
                yield return new FloatMenuOption("Teach Ice Brand Arts", () => { p.story.traits.GainTrait(new Trait(RZ_IceDefOf.RZ_IceBrandArts)); IceBrand.Sync(p); });
            if (p.story?.traits != null && !EarthBrand.Knows(p))
                yield return new FloatMenuOption("Teach Earth Brand Arts (and give earth magic if missing)", () =>
                {
                    Hediff_Gate g = ManaUtility.GateOf(p);
                    if (g == null) { MakeCaster(p, 3, false); g = ManaUtility.GateOf(p); }
                    if (g != null && !g.elements.Contains(ManaElement.Earth)) { g.elements.Add(ManaElement.Earth); g.RefreshSpells(true); }
                    p.story.traits.GainTrait(new Trait(RZ_EarthDefOf.RZ_EarthBrandArts));
                    EarthBrand.Sync(p);
                });
            if (p.genes != null && !HalfElf.Is(p))
                yield return new FloatMenuOption("Add half-elf blood", () => p.genes.AddGene(RZ_IceDefOf.RZ_HalfElf, true));
            yield return new FloatMenuOption("Give Puck's crystal", () => GiveCrystal(p));
            yield return new FloatMenuOption("Spawn a recognition obstruction robe", () => GenPlace.TryPlaceThing(ThingMaker.MakeThing(RZ_IceDefOf.RZ_RecognitionRobe, GenStuff.DefaultStuffFor(RZ_IceDefOf.RZ_RecognitionRobe)), p.Position, p.Map, ThingPlaceMode.Near));
            yield return new FloatMenuOption("Freeze solid", () => IceMagic.FreezeSolid(p));
            yield return new FloatMenuOption("Thaw", () => IceMagic.Thaw(p));
            yield return new FloatMenuOption("Puck: wake up / stop sulking", () => { Hediff_Puck h = Puck.Of(p); if (h != null) { h.sulkUntil = 0; h.Severity = 1f; } });
        }

        internal static void GiveCrystal(Pawn p)
        {
            if (Puck.Crystal(p) == null)
            {
                // There's only one pendant: fetch it from wherever it is rather than make another.
                Thing have = PuckPendantWarden.All().FirstOrDefault();
                if (have != null)
                {
                    if (have.Spawned) have.DeSpawn();
                    else have.holdingOwner?.Remove(have);
                }
                p.inventory?.innerContainer.TryAdd(have ?? ThingMaker.MakeThing(RZ_IceDefOf.RZ_PuckCrystal));
            }
            Puck.Update(p);
        }

        internal static void MakeEmilia(Pawn p)
        {
            if (p.genes != null && !HalfElf.Is(p)) p.genes.AddGene(RZ_IceDefOf.RZ_HalfElf, true);
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) { MakeCaster(p, 4, false); g = ManaUtility.GateOf(p); }
            if (g != null)
            {
                g.aptitude = 4;
                if (!g.elements.Contains(ManaElement.Water)) g.elements.Add(ManaElement.Water);
                if (!g.elements.Contains(ManaElement.Fire)) g.elements.Add(ManaElement.Fire);
                g.practice[ManaElement.Water] = Mathf.Max(g.Practice(ManaElement.Water), 2000f);
                g.practice[ManaElement.Fire] = Mathf.Max(g.Practice(ManaElement.Fire), 1200f);
                if (g.Need != null) g.Need.CurLevel = g.Need.MaxLevel;
                g.RefreshSpells(true);
            }
            if (p.story?.traits != null && !IceBrand.Knows(p)) p.story.traits.GainTrait(new Trait(RZ_IceDefOf.RZ_IceBrandArts));
            IceBrand.Sync(p);
            GiveCrystal(p);
        }

        private static IEnumerable<FloatMenuOption> MagicOptions(Pawn p)
        {
            yield return new FloatMenuOption("Edit Gate (strength, elements, practice, quirks, spirits)...", () => Find.WindowStack.Add(new Dialog_GateEditor(p)));
            for (int apt = 1; apt <= 4; apt++)
            {
                int a = apt;
                yield return new FloatMenuOption($"Make caster: {ManaUtility.AptitudeKeys[a].Translate()}", () => MakeCaster(p, a, false));
            }
            yield return new FloatMenuOption("Make caster: prodigy with all six elements", () => MakeCaster(p, 4, true));
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) yield break;
            foreach (ManaElement e in MagicArts.Six.Where(x => !g.elements.Contains(x)))
                yield return new FloatMenuOption($"Add element: {ManaUtility.Label(e)}", () => { g.elements.Add(e); g.RefreshSpells(true); });
            yield return new FloatMenuOption("Fill mana", () => { if (g.Need != null) g.Need.CurLevel = g.Need.MaxLevel; });
            yield return new FloatMenuOption("Empty mana", () => { if (g.Need != null) g.Need.CurLevel = 0f; });
            yield return new FloatMenuOption("Max practice in every element (unlock El and Ul)", () => { foreach (ManaElement e in g.elements) g.practice[e] = 2000f; g.RefreshSpells(true); });
            yield return new FloatMenuOption("Learn every grimoire spell (Al, forbidden)", () => LearnGrimoires(g));
            yield return new FloatMenuOption("Contract all six quasi-spirits", () => { g.spirits.Clear(); g.spirits.AddRange(MagicArts.Six); g.spiritsTiredUntil = 0; g.RefreshSpells(true); QuasiSpiritRenderer.Dirty(); });
            yield return new FloatMenuOption("Rest quasi-spirits", () => g.spiritsTiredUntil = 0);
            yield return new FloatMenuOption(g.broken ? "Mend broken Gate" : "Break Gate", () => { if (g.broken) { g.broken = false; g.damage = 0f; } else g.Break(); });
            yield return new FloatMenuOption("Tear Gate +25%", () => g.damage = Mathf.Min(0.99f, g.damage + 0.25f));
            yield return new FloatMenuOption("Trigger magic overflow", () => Patch_Pawn_Kill_Overflow.Overflow(p, g, p));
        }

        private static IEnumerable<FloatMenuOption> ConditionOptions(Pawn p)
        {
            yield return new FloatMenuOption("Miasma +25%", () => { bool was = RZMod.Settings.miasma; RZMod.Settings.miasma = true; MiasmaUtility.Expose(p, 0.25f / Mathf.Max(0.01f, RZMod.Settings.miasmaStrength)); RZMod.Settings.miasma = was; });
            yield return new FloatMenuOption("Mana poisoning +25%", () => Bump(p, RZ_ManaDepthDefOf.RZ_ManaPoisoning, 0.25f));
            yield return new FloatMenuOption("Od drain +25%", () => Bump(p, RZ_ManaDefOf.RZ_OdDrain, 0.25f));
            yield return new FloatMenuOption("Hexcel", () => p.health.AddHediff(RZ_ManaDepthDefOf.RZ_Hexcel));
            yield return new FloatMenuOption("Seal in Ol Shamak (1 day)", () => p.health.AddHediff(RZ_MagicDefOf.RZ_OlShamakSeal));
            yield return new FloatMenuOption("Awaken the Flow Method", () =>
            {
                if (!p.health.hediffSet.HasHediff(RZ_MagicDefOf.RZ_FlowAwakened)) p.health.AddHediff(RZ_MagicDefOf.RZ_FlowAwakened);
                if (p.abilities?.GetAbility(RZ_MagicDefOf.RZ_FlowMethod, true) == null) p.abilities?.GainAbility(RZ_MagicDefOf.RZ_FlowMethod);
            });
            yield return new FloatMenuOption("Clear miasma, poisoning, Od drain and Hexcel", () =>
            {
                foreach (HediffDef d in new[] { RZ_MiasmaDefOf.RZ_MiasmaSickness, RZ_ManaDepthDefOf.RZ_ManaPoisoning, RZ_ManaDefOf.RZ_OdDrain, RZ_ManaDepthDefOf.RZ_Hexcel, RZ_MagicDefOf.RZ_OlShamakSeal })
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(d);
                    if (h != null) p.health.RemoveHediff(h);
                }
            });
        }

        private static void Bump(Pawn p, HediffDef def, float amount)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) { h = HediffMaker.MakeHediff(def, p); h.Severity = amount; p.health.AddHediff(h); }
            else h.Severity += amount;
        }

        /// <summary>A float menu whose every choice runs as a dev grant (abilities it hands out skip the progression gate).</summary>
        public static FloatMenu DevMenu(IEnumerable<FloatMenuOption> opts)
        {
            List<FloatMenuOption> list = opts.ToList();
            foreach (FloatMenuOption o in list)
            {
                System.Action a = o.action;
                if (a != null) o.action = () => Progression.Dev(a);
            }
            return new FloatMenu(list);
        }

        private static void MakeCaster(Pawn p, int aptitude, bool allSix)
        {
            Hediff_Gate old = ManaUtility.GateOf(p);
            if (old != null) p.health.RemoveHediff(old);
            Hediff dormant = p.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_GateDormant);
            if (dormant != null) p.health.RemoveHediff(dormant);
            ManaUtility.MakeCaster(p, aptitude);
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) return;
            g.aptitude = aptitude;
            if (allSix) { g.elements.Clear(); g.elements.AddRange(MagicArts.Six); }
            if (g.Need != null) g.Need.CurLevel = g.Need.MaxLevel;
            g.RefreshSpells(true);
        }

        private static void LearnGrimoires(Hediff_Gate g)
        {
            foreach (ThingDef d in Grimoires.All)
                foreach (CompProperties_Grimoire c in d.comps.OfType<CompProperties_Grimoire>())
                    if (c.spell != null && !g.grimoires.Contains(c.spell)) g.grimoires.Add(c.spell);
            g.RefreshSpells(true);
        }

        private static void ResetCooldowns(Pawn p)
        {
            if (p.abilities == null) return;
            foreach (Ability a in p.abilities.AllAbilitiesForReading) a.StartCooldown(0);
        }

        // ── Debug actions ──

        [DebugAction(Cat, "Magic: edit Gate...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugEditGate(Pawn p) => Find.WindowStack.Add(new Dialog_GateEditor(p));

        [DebugAction(Cat, "Magic: make prodigy (all six)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugProdigy(Pawn p) => Progression.Dev(() => DoProdigy(p));
        private static void DoProdigy(Pawn p) { if (ManaUtility.Eligible(p)) { MakeCaster(p, 4, true); Hediff_Gate g = ManaUtility.GateOf(p); if (g != null) { foreach (ManaElement e in g.elements) g.practice[e] = 2000f; LearnGrimoires(g); } } }

        [DebugAction(Cat, "Magic: fill mana", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugFillMana(Pawn p) { Need_Mana n = ManaUtility.GateOf(p)?.Need; if (n != null) n.CurLevel = n.MaxLevel; }

        [DebugAction(Cat, "Factorless: awaken an Authority", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugFactorless(Pawn p)
        {
            if (p?.health == null || !p.RaceProps.Humanlike) return;
            Hediff old = p.health.hediffSet.GetFirstHediffOfDef(RZ_FactorlessDefOf.RZ_FactorlessAuthority);
            if (old != null) p.health.RemoveHediff(old);
            Doors.Awaken(p, Doors.Of(p) ?? new DoorRecord { open = 0.7f }, true);
        }

        [DebugAction(Cat, "Factorless: open the door (90%)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugDoor(Pawn p)
        {
            Doors d = Doors.I;
            if (d == null || p == null) return;
            if (!d.doors.TryGetValue(p, out DoorRecord r)) d.doors[p] = r = new DoorRecord();
            r.open = 0.9f; r.lastRoll = -999999;
            Doors.Sync(p, r);
        }

        [DebugAction(Cat, "Reset ability cooldowns", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCooldowns(Pawn p) => ResetCooldowns(p);

        [DebugAction(Cat, "Add miasma +25%", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMiasma(Pawn p) => Bump(p, RZ_MiasmaDefOf.RZ_MiasmaSickness, 0.25f);

        [DebugAction(Cat, "Spawn mana goods", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugManaGoods()
        {
            foreach ((string n, int c) in new[] { ("RZ_MagicStone", 30), ("RZ_MagicCrystal", 10), ("RZ_Glintstone", 5), ("RZ_FireLagmite", 20), ("RZ_NightBanisher", 3), ("RZ_MiasmaStone", 1), ("RZ_BokkoFruit", 20), ("RZ_HexcelDrug", 5) })
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d == null) continue;
                Thing t = ThingMaker.MakeThing(d);
                t.stackCount = Mathf.Min(c, d.stackLimit);
                GenPlace.TryPlaceThing(t, UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
            }
        }

        [DebugAction(Cat, "Spawn every grimoire", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugGrimoires()
        {
            foreach (ThingDef d in Grimoires.All) GenPlace.TryPlaceThing(ThingMaker.MakeThing(d), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Cat, "Spawn Witch Cult apparel", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugApparel()
        {
            foreach (string n in new[] { "RZ_Apparel_CultRobe", "RZ_Apparel_CultHood" })
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d != null) GenPlace.TryPlaceThing(ThingMaker.MakeThing(d), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
            }
        }

        [DebugAction(Cat, "Spawn witchbeast...", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugWitchbeast()
        {
            IntVec3 at = UI.MouseCell();
            Map map = Find.CurrentMap;
            var opts = DefDatabase<PawnKindDef>.AllDefsListForReading
                .Where(k => k.race != null && k.race.HasModExtension<WitchbeastExtension>())
                .Select(k => new FloatMenuOption(k.LabelCap, () =>
                {
                    Pawn b = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, null));
                    GenSpawn.Spawn(b, at, map);
                    b.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                })).ToList();
            if (opts.Count > 0) Find.WindowStack.Add(DevMenu(opts));
        }

        [DebugAction(Cat, "Dragons: bring a dragon down here...", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugDragon()
        {
            IntVec3 at = UI.MouseCell();
            Map map = Find.CurrentMap;
            var opts = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => Dragons.Ext(d)?.trueDragon == true)
                .Select(d => new FloatMenuOption(d.LabelCap, () =>
                {
                    DragonWorld.Of?.slain.Remove(d);
                    Pawn h = Dragons.Husk(d, true);
                    if (h == null || h.Spawned || Dragons.InUse(h)) { Messages.Message("Already on a map or possessed.", MessageTypeDefOf.RejectInput, false); return; }
                    Dragons.Arrive(h, map, at);
                })).ToList();
            opts.Add(new FloatMenuOption("Flying dragon flock (manhunter)", () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_DragonKindDefOf.RZ_FlyingDragon, null));
                    GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(at, map, 4), map);
                    p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true);
                }
            }));
            opts.Add(new FloatMenuOption("Wild flying dragon", () => GenSpawn.Spawn(PawnGenerator.GeneratePawn(new PawnGenerationRequest(RZ_DragonKindDefOf.RZ_FlyingDragon, null)), at, map)));
            Find.WindowStack.Add(DevMenu(opts));
        }

        [DebugAction(Cat, "Dragons: break scales and halo", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugExpose(Pawn p)
        {
            Hediff_DragonHide h = Dragons.HideOf(p);
            if (h == null) return;
            h.scales = 0f; h.halo = 0f; h.exposedUntil = Find.TickManager.TicksGame + 1800;
        }

        [DebugAction(Cat, "Dragons: make dragonkin (Divine / Clind)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugKinDivine(Pawn p) => MakeKin(p, RZ_DragonDefOf.RZ_Lineage_Divine);

        [DebugAction(Cat, "Dragons: make dragonkin (Cloud / Madelyn)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugKinCloud(Pawn p) => MakeKin(p, RZ_DragonDefOf.RZ_Lineage_Cloud);

        private static void MakeKin(Pawn p, GeneDef lineage)
        {
            if (p.genes == null || lineage == null) return;
            foreach (Gene g in p.genes.GenesListForReading.Where(g => g.def.HasModExtension<DragonLineageExt>()).ToList()) p.genes.RemoveGene(g);
            p.genes.AddGene(lineage, true);
            if (!Dragonkin.Is(p)) p.genes.AddGene(RZ_DragonDefOf.RZ_Dragonkin, true);
        }

        [DebugAction(Cat, "Dragons: spawn dragon's blood (both kinds)", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugDragonBlood()
        {
            foreach (ThingDef d in new[] { RZ_DragonDefOf.RZ_DragonsBlood, RZ_DragonDefOf.RZ_RawDragonBlood, RZ_DragonDefOf.RZ_FlyingWingedBlade })
                if (d != null) GenPlace.TryPlaceThing(ThingMaker.MakeThing(d), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Cat, "Misc gear: spawn one of everything new (v0.51)", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMiscGear()
        {
            string[] names = { "RZ_DragonJewel", "RZ_SonicCrystal", "RZ_BattleCrazeRemedy", "RZ_MagicKnuckles", "RZ_WerewolfCloak", "RZ_GuiltyloweHide",
                "RZ_HolySwordAstrea", "RZ_TwinSwordsTrias", "RZ_DemonCleaver", "RZ_Onibami", "RZ_Sai", "RZ_GustekoCrossbow", "RZ_Kusarigama",
                "RZ_BloodHatchet", "RZ_PoisonDagger", "RZ_Guiltywhip", "RZ_MagicStoneCannon", "RZ_JiranmeDart" };
            foreach (string n in names)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d == null) continue;
                Thing t = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                GenPlace.TryPlaceThing(t, UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
            }
            ThingDef stone = DefDatabase<ThingDef>.GetNamedSilentFail("RZ_DragonHistoryStone");
            if (stone != null) GenPlace.TryPlaceThing(MinifyUtility.MakeMinified(ThingMaker.MakeThing(stone)), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Cat, "Misc gear: foretell (History Stone)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugForetell() => Prophecy.Foretell(Find.CurrentMap, true, null);

        [DebugAction(Cat, "Demi-humans: set xenotype...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugDemiXeno(Pawn p)
        {
            if (p.genes == null) return;
            var opts = DefDatabase<XenotypeDef>.AllDefsListForReading.Where(x => x.defName.StartsWith("RZ_X_") || x.defName == "RZ_DragonkinRace")
                .Select(x => new FloatMenuOption(x.LabelCap, () => p.genes.SetXenotype(x))).ToList();
            if (opts.Count > 0) Find.WindowStack.Add(DevMenu(opts));
        }

        [DebugAction(Cat, "Stargazer: make this pawn one", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMakeStargazer(Pawn p)
        {
            if (p.story?.traits != null && !Stargazers.Is(p)) p.story.traits.GainTrait(new Trait(RZ_MiscGearDefOf.RZ_Stargazer));
        }

        [DebugAction(Cat, "Stargazer: issue a commandment now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCommandment()
        {
            if (PawnsFinder.AllMaps_FreeColonistsSpawned.Any(x => Stargazers.CommandmentOf(x) != null)) { Messages.Message("A commandment is already standing.", MessageTypeDefOf.RejectInput, false); return; }
            Stargazers.Issue(Find.CurrentMap);
        }

        [DebugAction(Cat, "Arsenal: give the Domain (Al's Authority)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugDomain(Pawn p)
        {
            if (p.story?.traits != null && !p.story.traits.HasTrait(RZ_ArsenalDefOf.RZ_Domain)) p.story.traits.GainTrait(new Trait(RZ_ArsenalDefOf.RZ_Domain));
            Arsenal.Sync(p);
        }

        [DebugAction(Cat, "Arsenal: spawn one of everything new (v0.53)", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugArsenal()
        {
            foreach (string n in new[] { "RZ_Kukri", "RZ_WhiteBlade", "RZ_BlackBlade", "RZ_ThrowingNeedles", "RZ_WardedCloak", "RZ_SharpshooterSpear", "RZ_Urumi", "RZ_GrapplingCuffs",
                "RZ_BattleAxe", "RZ_ThrowingKnives", "RZ_GolemCore", "RZ_BloodHatchet", "RZ_PoisonDagger" })
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d == null) continue;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
            }
        }

        [DebugAction(Cat, "Progression: +5 mana levels", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugManaLevels(Pawn p)
        {
            Hediff_Progress h = Progression.Of(p, true);
            if (h == null) return;
            h.manaLevel = Mathf.Min(25, h.manaLevel + 5);
            ManaUtility.GateOf(p)?.RefreshSpells(false);
        }

        [DebugAction(Cat, "Progression: +3 Authority levels (every Factor)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugAuthLevels(Pawn p)
        {
            Hediff_Progress h = Progression.Of(p, true);
            if (h == null) return;
            foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p)) h.authLevel[f.def] = Mathf.Min(15, h.AuthLevel(f.def) + 3);
        }

        [DebugAction(Cat, "Progression: max out practice (all elements)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMaxPractice(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) return;
            foreach (ManaElement e in g.elements) g.practice[e] = Mathf.Max(g.Practice(e), 5000f);
            g.RefreshSpells(false);
        }

        [DebugAction(Cat, "Progression: reset this pawn (refund everything)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugResetProgress(Pawn p)
        {
            Hediff_Progress h = Progression.Of(p, false);
            if (h == null) return;
            foreach (AbilityDef d in h.learned.ToList()) if (p.abilities?.GetAbility(d, true) != null && !Progression.IsStarter(p, d)) p.abilities.RemoveAbility(d);
            h.learned.Clear(); h.perks.Clear(); h.manaSpent = 0; h.authSpent.Clear();
        }

        [DebugAction(Cat, "Puck: loose the Beast of the End here (rampaging)", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugBeast() => PuckArts.MakeBeast(Find.CurrentMap, UI.MouseCell(), null, null, GenDate.TicksPerHour * 2);

        [DebugAction(Cat, "Watchtower: make the mirage appear now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTowerAppear()
        {
            foreach (WorldObject o in Find.WorldObjects.AllWorldObjects.OfType<WorldObject_Watchtower>().Where(w => !w.HasMap).ToList()) o.Destroy();
            if (WatchtowerWorld.Of?.TryAppear() != true) Messages.Message("No desert tile found within reach.", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Cat, "Watchtower: go there now (selected or drafted colonists)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTowerGo()
        {
            WorldObject_Watchtower w = Find.WorldObjects.AllWorldObjects.OfType<WorldObject_Watchtower>().FirstOrDefault();
            if (w == null) { WatchtowerWorld.Of?.TryAppear(); w = Find.WorldObjects.AllWorldObjects.OfType<WorldObject_Watchtower>().FirstOrDefault(); }
            if (w == null) { Messages.Message("No desert tile found within reach.", MessageTypeDefOf.RejectInput, false); return; }
            Map from = Find.CurrentMap;
            List<Pawn> go = Find.Selector.SelectedPawns.Where(p => p.Faction == Faction.OfPlayer && p.Map == from).ToList();
            if (go.Count == 0) go = from.mapPawns.FreeColonistsSpawned.Where(p => p.Drafted).ToList();
            if (go.Count == 0) go = from.mapPawns.FreeColonistsSpawned.Take(1).ToList();
            if (go.Count == 0) return;
            LongEventHandler.QueueLongEvent(() =>
            {
                Map m = Watchtower.MapFor(w);
                foreach (Pawn p in go)
                {
                    p.DeSpawn();
                    GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(new IntVec3(TowerLayout.DunesCenter.x, 0, 30), m, 6), m);   // the dunes, before Sand Time
                }
                Current.Game.CurrentMap = m;
                CameraJumper.TryJump(go[0]);
            }, "GeneratingMap", false, null);
        }

        [DebugAction(Cat, "Watchtower: open a sandstorm rift now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTowerStorm()
        {
            AugriaMap a = AugriaMap.Of(Find.CurrentMap);
            if (a != null && a.active) { a.stormEnds = Find.TickManager.TicksGame + 2500; a.nextStorm = a.stormEnds + 9000; }
        }

        [DebugAction(Cat, "Watchtower: pass Taygeta (stars)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTaygeta() => TowerInterior.Of(Find.CurrentMap)?.PassTaygeta(Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault());

        [DebugAction(Cat, "Watchtower: pass Electra (Reid)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugElectra() => TowerInterior.Of(Find.CurrentMap)?.PassElectra(Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault());

        [DebugAction(Cat, "Watchtower: pass Maia (conquer the tower)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMaia()
        {
            TowerInterior t = TowerInterior.Of(Find.CurrentMap);
            if (t == null) { Messages.Message("Not a watchtower map.", MessageTypeDefOf.RejectInput, false); return; }
            Pawn p = Find.Selector.SelectedPawns.FirstOrDefault(x => x.IsColonist) ?? Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            t.Conquer(p);
        }

        [DebugAction(Cat, "Weaponkin: give this pawn metal arms, legs and tail", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugWeaponkin(Pawn p)
        {
            if (p.genes == null) return;
            foreach (GeneDef g in new[] { RZ_WeaponkinDefOf.RZ_Weaponkin, RZ_WeaponkinDefOf.RZ_WeaponkinArms, RZ_WeaponkinDefOf.RZ_WeaponkinLegs, RZ_WeaponkinDefOf.RZ_WeaponkinTail })
                if (g != null && !p.genes.HasActiveGene(g)) p.genes.AddGene(g, true);
            Demihumans.Sync(p);
        }

        [DebugAction(Cat, "Castle of Dreams: draw this pawn in (as its owner if none)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugDream(Pawn p)
        {
            DreamWorld w = DreamWorld.I;
            if (w == null) return;
            w.owner ??= p;
            w.Draw(p, w.owner);
        }

        [DebugAction(Cat, "Castle of Dreams: wake everyone", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugWakeDream() => DreamWorld.I?.WakeAll();

        [DebugAction(Cat, "Sphinx: seal the area under the mouse into a pocket", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugSeal()
        {
            Pawn by = Find.Selector.SelectedPawns.FirstOrDefault() ?? Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            DreamWorld.I?.SealLater(by, Find.CurrentMap, UI.MouseCell(), 5.9f);
        }

        [DebugAction(Cat, "Sphinx: put every sealed piece back", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugUnsealAll() { DreamWorld w = DreamWorld.I; if (w != null) foreach (SealedArea a in w.sealedAreas.ToList()) w.Unseal(a); }

        [DebugAction(Cat, "Watchtower: make this pawn administrator", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugConquer(Pawn p) => TowerInterior.Of(p.Map)?.Conquer(p);

        [DebugAction(Cat, "Watchtower: send pawn to floor...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugFloor(Pawn p)
        {
            if (TowerInterior.Of(p.Map)?.active != true) return;
            Find.WindowStack.Add(DevMenu(TowerLayout.All.Select(f => new FloatMenuOption(TowerLayout.Label(f), () => TowerInterior.Move(p, TowerInterior.Arrival(p.Map, f, null)))).ToList()));
        }

        [DebugAction(Cat, "Sand Palace: send pawn to...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugPalace(Pawn p)
        {
            if (TowerInterior.Of(p.Map)?.palace2 != true) { Messages.Message("This map has the old (pre-0.67) Sand Palace.", MessageTypeDefOf.RejectInput, false); return; }
            var opts = new List<FloatMenuOption>
            {
                new FloatMenuOption("the fork", () => TowerInterior.Move(p, PalaceGeo.Fork)),
                new FloatMenuOption("before the iron wall", () => TowerInterior.Move(p, new IntVec3(PalaceGeo.IronX - 2, 0, 20))),
                new FloatMenuOption("the hoard", () => TowerInterior.Move(p, new IntVec3(212, 0, 4))),
                new FloatMenuOption("the bottom of the pit", () => TowerInterior.Move(p, PalaceGeo.PitCenter)),
            };
            Find.WindowStack.Add(DevMenu(opts));
        }

        [DebugAction(Cat, "IF: eat this pawn's memories (Patching Together)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugEatMemories(Pawn p)
        {
            if (RZ_GluttonyDefOf.RZ_MemoryEaten == null || p.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_MemoryEaten)) return;
            var h = (Hediff_MemoryEaten)HediffMaker.MakeHediff(RZ_GluttonyDefOf.RZ_MemoryEaten, p);
            h.Strip(p);
            p.health.AddHediff(h);
        }

        [DebugAction(Cat, "Misc: Blight Dragon (Valgren) now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugValgren() => FireSpirit("RZ_BlightDragon");

        [DebugAction(Cat, "Misc: Insignia thief now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugInsigniaThief() => FireSpirit("RZ_InsigniaThiefIncident");

        [DebugAction(Cat, "Subaru: from zero now", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugFromZero(Pawn p)
        {
            SubaruWorld w = SubaruWorld.Of;
            if (w == null || p.needs?.mood == null) return;
            w.lastFromZero = -999999;
            p.needs.mood.CurLevel = 0.05f;
            Subaru.Sync(p);
        }

        [DebugAction(Cat, "Subaru: reset cooldowns (speech, radio, cry, say it)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugSubaruCooldowns()
        {
            SubaruWorld w = SubaruWorld.Of;
            if (w == null) return;
            w.lastSpeech = -999999; w.lastRadioDay = -1; w.lastCry.Clear(); w.lastSayIt.Clear(); w.phoneGiven = false;
        }

        private static void FireSpirit(string inc)
        {
            IncidentDef d = DefDatabase<IncidentDef>.GetNamedSilentFail(inc);
            if (d == null) return;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(d.category, Find.CurrentMap);
            parms.forced = true;
            if (!d.Worker.TryExecute(parms)) Messages.Message("Couldn't fire " + inc + " here.", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Cat, "Great Spirits: the Stone arrives", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugStone() => FireSpirit("RZ_StoneArrives");

        [DebugAction(Cat, "Great Spirits: the Mother visits", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMother() => FireSpirit("RZ_MotherVisits");

        [DebugAction(Cat, "Great Spirits: the Arbitrator hunts (pick quarry)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugArbitrator(Pawn p)
        {
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w != null) w.melakueraGone = false;
            GreatSpirits.Arbitrator(p.Map, p);
        }

        [DebugAction(Cat, "Great Spirits: the Shinigami Disaster", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugZarestia()
        {
            Map map = Find.CurrentMap;
            GreatSpiritWorld w = GreatSpiritWorld.Of;
            if (w != null) { w.zarestiaCalm = false; w.zarestiaReturnAt = -1; }
            if (GreatSpirits.SphereItem(map) == null && GreatSpirits.SphereHolder(map) == null && RZ_SpiritsDefOf.RZ_LightSphereItem != null)
            {
                Pawn c = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
                IntVec3 at = c?.Position ?? map.Center;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(RZ_SpiritsDefOf.RZ_LightSphereItem), at, map, ThingPlaceMode.Near);
            }
            GreatSpirits.Zarestia(map);
        }

        [DebugAction(Cat, "Sanctuary: appear now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugSanctuary()
        {
            SanctuaryWorld w = SanctuaryWorld.Of;
            if (w == null) return;
            if (Find.WorldObjects.AllWorldObjects.Any(o => o is WorldObject_Sanctuary)) { Messages.Message("The Sanctuary is already on the map.", MessageTypeDefOf.RejectInput, false); return; }
            w.appeared = false;
            if (!w.TryAppear()) Messages.Message("No tile found.", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Cat, "Sanctuary: pass a trial", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTrial(Pawn p)
        {
            SanctuaryMap s = SanctuaryMap.Of(p.Map);
            if (s == null || !s.active) { Messages.Message("Not the Sanctuary.", MessageTypeDefOf.RejectInput, false); return; }
            s.revoked.Remove(p.thingIDNumber);
            s.TrialPassed(p);
        }

        [DebugAction(Cat, "Sanctuary: open trial now", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTrialOpen(Pawn p)
        {
            SanctuaryMap s = SanctuaryMap.Of(p.Map);
            if (s == null || !s.active) { Messages.Message("Not the Sanctuary.", MessageTypeDefOf.RejectInput, false); return; }
            SanctuaryTrials.Open(p, s);
        }

        [DebugAction(Cat, "Five obstacles: begin now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCrisis()
        {
            TowerCrisis c = TowerCrisis.Of(Find.CurrentMap);
            if (c == null || TowerInterior.Of(Find.CurrentMap)?.active != true) { Messages.Message("Not a Watchtower map.", MessageTypeDefOf.RejectInput, false); return; }
            c.done = false; c.startedAt = -1;
            c.scheduledAt = Find.TickManager.TicksGame;
        }

        [DebugAction(Cat, "White world: send pawn there", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugWhiteWorld(Pawn p) { if (TowerInterior.Of(p.Map)?.active == true) WhiteRoom.Enter(p); }

        [DebugAction(Cat, "White world: Louis comes out (infant)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugLouis() { if (CorridorState.I != null) CorridorState.I.louis = LouisPawn.Spawn(Find.CurrentMap); }

        [DebugAction(Cat, "Loveless: the shadow takes the holder now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugShadow()
        {
            Pawn h = Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(RBDComponent.IsHolder);
            if (h != null) Shadow.SwallowAfterTower(h, CorridorState.I?.louis);
        }

        [DebugAction(Cat, "Loveless: the Witch loses sight (1 day)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugLoseSight()
        {
            RBDComponent c = RBDComponent.Instance;
            if (c == null) return;
            c.lostSightUntil = Find.TickManager.TicksGame + GenDate.TicksPerDay;
            c.anchorTick = -1;
            c.lovelessDeaths = 0;
        }

        [DebugAction(Cat, "Loveless: everyone's here (pawn)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugEveryone(Pawn p) => Loveless.EveryoneHere(p);

        [DebugAction(Cat, "Loveless: the Witch finds them (pawn)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugFound(Pawn p) => Loveless.Found(p);

        [DebugAction(Cat, "IF: contract with Greed", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugGreedContract(Pawn p) => IFRoutes.Contract(p);

        [DebugAction(Cat, "Drop a star (Al Shario) here", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugStar()
        {
            Map map = Find.CurrentMap;
            IntVec3 c = UI.MouseCell();
            if (FxManager.On) FxManager.Add(map, new FxFallingStar { at = c.ToVector3Shifted(), life = 2.6f });
            WitchFactorComponent.Instance?.After(150, () => { if (Find.Maps.Contains(map)) GenExplosion.DoExplosion(c, map, 7.9f, DamageDefOf.Bomb, null, 90); });
        }

        [DebugAction(Cat, "Night Banisher here", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugBanisher() => GenSpawn.Spawn(RZ_LagmiteDefOf.RZ_NightBanisherLight, UI.MouseCell(), Find.CurrentMap);

        [DebugAction(Cat, "Requests: post one...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugRequest()
        {
            var opts = new List<FloatMenuOption>();
            foreach (RequestKind k in System.Enum.GetValues(typeof(RequestKind)))
            {
                RequestKind kk = k;
                opts.Add(new FloatMenuOption(k.ToString(), () => RequestsWorld.I?.Offer(kk)));
            }
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        [DebugAction(Cat, "Requests: complete every accepted one", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugRequestDone()
        {
            foreach (var (q, r) in RequestsWorld.Open().Where(x => x.q.State == QuestState.Ongoing).ToList())
            {
                if (r.kind == RequestKind.Envoy) r.deadline = Find.TickManager.TicksGame;
                else r.have = r.need;
                if (r.kind == RequestKind.Delivery) { r.need = 0; RequestsWorld.HandOver(q, r); }
            }
        }

        [DebugAction(Cat, "Arc 8: Giant Magic Crystal Soldier (hostile)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugColossus() => Arc8.SpawnColossus(Find.CurrentMap, Find.FactionManager.RandomEnemyFaction(false, false, true), null);

        [DebugAction(Cat, "Arc 8: lay the five-pointed star", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugStarCircle()
        {
            Faction f = Find.FactionManager.RandomEnemyFaction(false, false, true);
            Pawn witch = Find.CurrentMap.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.Faction == f) ?? Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            StarCircle.Lay(Find.CurrentMap, f, witch);
        }

        [DebugAction(Cat, "Arc 8: make this pawn an Empire's dead...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugElite(Pawn p)
        {
            var opts = new List<FloatMenuOption>();
            foreach (string k in new[] { "Eugard", "Balleroy", "Rowan" }) { string kk = k; opts.Add(new FloatMenuOption(k, () => Arc8.MakeElite(p, kk, p.Faction, p.Map))); }
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        [DebugAction(Cat, "Arc 8: grant Star Eating", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugStarEating(Pawn p) { if (RZ_Arc8DefOf.RZ_StarEating != null) p.abilities?.GainAbility(RZ_Arc8DefOf.RZ_StarEating); }

        [DebugAction(Cat, "Arc 8: give 3 poison capsules", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCapsules(Pawn p) { Thing t = ThingMaker.MakeThing(RZ_Arc8DefOf.RZ_PoisonCapsule); t.stackCount = 3; p.inventory?.innerContainer.TryAdd(t); }

        [DebugAction(Cat, "Side stories: fire an event...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugSideEvent()
        {
            var opts = new List<FloatMenuOption>();
            foreach (string d in new[] { "RZ_BelovedChildrenRaid", "RZ_SixTonguesDefectors", "RZ_WitchHuntIncident", "RZ_OmegaPartyVisit", "RZ_DragonInsigniaIncident", "RZ_DragonProphecyIncident", "RZ_SacramentIncident", "RZ_ReplacementDollIncident", "RZ_SixTonguesBirdIncident", "RZ_TigaAndPookaIncident" })
            {
                string dd = d;
                opts.Add(new FloatMenuOption(dd, () =>
                {
                    IncidentDef inc = DefDatabase<IncidentDef>.GetNamedSilentFail(dd);
                    if (inc == null) return;
                    IncidentParms parms = StorytellerUtility.DefaultParmsNow(inc.category, Find.CurrentMap);
                    parms.forced = true;
                    if (!inc.Worker.TryExecute(parms)) Messages.Message("Could not fire " + dd + " here.", MessageTypeDefOf.RejectInput, false);
                }));
            }
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        [DebugAction(Cat, "Kugelschreiber: make the castle appear", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugKugel() { if (!(KugelWorld.I?.Appear(true) ?? false)) Messages.Message("No tile found.", MessageTypeDefOf.RejectInput, false); }

        [DebugAction(Cat, "Royal Selection: +20% deeds", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugDeeds() { if (RoyalSelectionWorld.I is RoyalSelectionWorld w) w.deeds = Mathf.Min(0.5f, w.deeds + 0.2f); }

        [DebugAction(Cat, "Royal Selection: hold the Dragon Ceremony now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugCeremony() { if (RoyalSelectionWorld.I is RoyalSelectionWorld w && w.announced && !w.over) w.ceremony = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Witch Cult: offer the colony a Gospel now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugGospelOffer() => CultWorld.I?.Offer();

        [DebugAction(Cat, "Witch Cult: open the Gospel", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugGospel() => Find.WindowStack.Add(new Dialog_Gospel());

        [DebugAction(Cat, "Witch Cult: +20 devotion", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugDevotion() { if (CultWorld.I is CultWorld w) w.devotion = Mathf.Min(100f, w.devotion + 20f); }

        [DebugAction(Cat, "Witch Cult: new instruction now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugInstruction() { if (CultWorld.I is CultWorld w && w.member) { w.current = null; w.nextInstruction = Find.TickManager.TicksGame; } }

        [DebugAction(Cat, "Witch Cult: cult politics now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugPolitics() { if (CultWorld.I is CultWorld w && w.member) w.nextPolitics = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Witch Cult: make this pawn a Witch", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugWitch(Pawn p) { if (Witches.CanAscend(p, out string why)) Witches.Ascend(p); else Messages.Message(why.Translate(), MessageTypeDefOf.RejectInput, false); }

        [DebugAction(Cat, "Arc 9: seal this pawn in an Ol Shamak orb", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugOrb(Pawn p) => Arc9.Seal(null, p);

        [DebugAction(Cat, "Arc 9: teach the Steel Thread Technique (+21 rings)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugThreads(Pawn p)
        {
            if (!Arc9.ThreadMaster(p)) p.health.AddHediff(RZ_Arc9DefOf.RZ_ThreadTechnique);
            Thing r = ThingMaker.MakeThing(RZ_Arc9DefOf.RZ_ThreadRing); r.stackCount = 21;
            p.inventory?.innerContainer.TryAdd(r);
            Shinobi.Sync(p);
        }

        [DebugAction(Cat, "Thrones: open the Register of Thrones", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugRegister() => Find.WindowStack.Add(new Dialog_Register(0));

        [DebugAction(Cat, "Thrones: announce the Royal Selection now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugAnnounce() { if (RoyalSelectionWorld.I is RoyalSelectionWorld w && !w.announced) w.Announce(); }

        [DebugAction(Cat, "Thrones: begin the Imperial Selection now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugImperial() { if (ImperialSelectionWorld.I is ImperialSelectionWorld w && ImperialSelectionWorld.Empire != null) w.Begin(); }

        [DebugAction(Cat, "Thrones: an heir falls (Imperial Selection)", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugCull() { if (ImperialSelectionWorld.I is ImperialSelectionWorld w && w.Active) w.nextCull = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Thrones: send the rival heirs' assassins now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugAssassins() { if (ImperialSelectionWorld.I is ImperialSelectionWorld w && w.entrant != null) w.nextAssassins = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Thrones: League of Cities votes now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugLeague() { if (LeagueWorld.I is LeagueWorld w && w.election > 0) w.election = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Thrones: Odglass looks for a Holy King now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugOdglass() { if (HolyKingdomWorld.I is HolyKingdomWorld w) w.nextLook = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Thrones: send the Featherrun Sisters now", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugFeatherrun() { if (HolyKingdomWorld.I is HolyKingdomWorld w) w.nextFeatherrun = Find.TickManager.TicksGame; }

        [DebugAction(Cat, "Bloodlines: give royal blood", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugRoyal(Pawn p) => SideStories.Trait(p, RZ_BloodDefOf.RZ_T_RoyalBlood);

        [DebugAction(Cat, "Bloodlines: give imperial blood", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugImperialBlood(Pawn p) { SideStories.Trait(p, RZ_BloodDefOf.RZ_T_ImperialBlood); Bloodlines.Sync(p); }

        [DebugAction(Cat, "Bloodlines: the Yang Sword chooses this pawn", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugYangChoose(Pawn p)
        {
            SideStories.Trait(p, RZ_BloodDefOf.RZ_T_ImperialBlood);
            Bloodlines.Sync(p);
            if (!Bloodlines.Chosen(p)) p.health.AddHediff(RZ_BloodDefOf.RZ_YangChosen);
            Bloodlines.Manifest(p);
        }

        [DebugAction(Cat, "Vollachia: make this pawn a Divine General", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugGeneral(Pawn p)
        {
            if (p.health.hediffSet.HasHediff(RZ_ThroneDefOf.RZ_DivineGeneral)) return;
            var h = (Hediff_DivineGeneral)HediffMaker.MakeHediff(RZ_ThroneDefOf.RZ_DivineGeneral, p);
            h.seat = Rand.RangeInclusive(1, 9);
            p.health.AddHediff(h);
        }

        [DebugAction(Cat, "Side stories: give this pawn an evil eye...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugEye(Pawn p)
        {
            var opts = new List<FloatMenuOption>();
            string[] names = { "Binding", "All-Seeing", "Withering", "Bewitchment", "Magic Absorption", "Pride", "Vainglory", "Avarice", "Marking", "Pride + Vainglory" };
            for (int i = 0; i < names.Length; i++) { int ii = i; opts.Add(new FloatMenuOption(names[i], () => SideStories.GiveEye(p, ii))); }
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        [DebugAction(Cat, "Side stories: make this pawn a Beloved Child...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugChild(Pawn p)
        {
            var opts = new List<FloatMenuOption>();
            foreach (string k in new[] { "Clarissa", "Reborn", "Tornel", "Bellaris", "Tiga", "Sithonia" })
            {
                string kk = k;
                opts.Add(new FloatMenuOption(kk, () =>
                {
                    Pawn tmp = IncidentWorker_BelovedChildren.MakeChild(kk, p.Faction);
                    if (tmp == null) return;
                    foreach (Ability a in tmp.abilities?.abilities ?? new List<Ability>()) p.abilities?.GainAbility(a.def);
                    foreach (Hediff h in tmp.health.hediffSet.hediffs.Where(h => h.def == RZ_SideDefOf.RZ_CurseDoll).ToList()) p.health.AddHediff(h.def);
                    foreach (Trait t in tmp.story?.traits?.allTraits ?? new List<Trait>()) if (t.def == RZ_SideDefOf.RZ_DP_Insensitivity) SideStories.Trait(p, t.def);
                    tmp.Discard(true);
                }));
            }
            opts.Add(new FloatMenuOption("Temple Knight (Silver Blessing)", () => SideStories.MakeTempleKnight(p)));
            opts.Add(new FloatMenuOption("Itinerant Preacher (seal + steel gloves)", () => SideStories.MakePreacher(p)));
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        [DebugAction(Cat, "Legacies: a true spirit takes human form beside this pawn...", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugPrincess(Pawn p)
        {
            if (ManaUtility.GateOf(p) == null) ManaUtility.MakeCaster(p, 3);
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) return;
            var opts = new List<FloatMenuOption>();
            foreach (ManaElement e in new[] { ManaElement.Fire, ManaElement.Water, ManaElement.Wind, ManaElement.Earth, ManaElement.Yin, ManaElement.Yang })
            {
                ManaElement ee = e;
                opts.Add(new FloatMenuOption(ManaUtility.Label(ee), () =>
                {
                    if (!g.fullSpirits.Contains(ee)) g.fullSpirits.Add(ee);
                    g.spiritBond = Mathf.Max(g.spiritBond, SpiritPrincesses.BondDays);
                    SpiritPrincesses.Sync(p);
                    SpiritPrincesses.Manifest(p, ee);
                }));
            }
            Find.WindowStack.Add(RZDevTools.DevMenu(opts));
        }

        [DebugAction(Cat, "Legacies: Ezzo Cadner comes for a title", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugEzzo() => FireSpirit("RZ_EzzoChallenge");

        [DebugAction(Cat, "Legacies: Libre Fermi's corpse attacks", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugLibre() => FireSpirit("RZ_LibreCorpse");

        [DebugAction(Cat, "Legacies: spawn a Gate organ", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugGateOrgan() => GenPlace.TryPlaceThing(ThingMaker.MakeThing(RZ_OrganDefOf.RZ_GateOrgan), UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);

        [DebugAction(Cat, "Legacies: cut out this pawn's Gate (no surgery)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugExtractGate(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null) return;
            Thing organ = ThingMaker.MakeThing(RZ_OrganDefOf.RZ_GateOrgan);
            organ.TryGetComp<CompGateOrgan>()?.CopyFrom(g, p);
            GateOrgans.Strip(p, g);
            p.health.AddHediff(RZ_OrganDefOf.RZ_GateExtracted);
            GenPlace.TryPlaceThing(organ, p.Position, p.Map, ThingPlaceMode.Near);
        }

        [DebugAction(Cat, "Renown +10", allowedGameStates = AllowedGameStates.Playing)]
        private static void DebugRenown() => RequestsWorld.I?.Gain(10, "dev");

        [DebugAction(Cat, "Spawn 10 witchbeast horns", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugHorns()
        {
            Thing t = ThingMaker.MakeThing(RZ_TraitDefOf90.RZ_WitchbeastHorn);
            t.stackCount = 10;
            GenPlace.TryPlaceThing(t, UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }
    }
}
