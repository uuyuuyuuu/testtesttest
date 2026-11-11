using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // ───────────────────────── Farsale's blood ─────────────────────────
    //
    // Volcanica doesn't see the royal line as people: it sees Farsale. Even filled with Aldebaran's mind, it simply would
    // not hurt Felt, and would not let her come to harm. Anyone of royal blood is safe from the Divine Dragon (its
    // breath, its claws, whoever is driving it), and anyone who hurts them near it answers to it.

    public static class Farsale
    {
        public static bool IsVolcanica(Pawn p) =>
            p != null && RZ_DragonDefOf.RZ_Volcanica != null && (p.def == RZ_DragonDefOf.RZ_Volcanica || Possession.Of(p)?.husk?.def == RZ_DragonDefOf.RZ_Volcanica);

        private static readonly Dictionary<int, int> lastGuard = new Dictionary<int, int>();

        /// <summary>The Divine Dragon's blows pass a royal by. Returns true when the hit should come to nothing.</summary>
        public static bool Spares(Pawn victim, DamageInfo dinfo)
        {
            if (!Bloodlines.On || !(dinfo.Instigator is Pawn att) || !Bloodlines.Royal(victim) || !IsVolcanica(att)) return false;
            if (victim.Spawned) RZSfx.Play("Shield", victim.Map, victim.DrawPos, 0f, 0.6f);
            if (victim.Spawned && Rand.Chance(0.25f)) MoteMaker.ThrowText(victim.DrawPos, victim.Map, "RZ_Farsale".Translate(), new Color(0.65f, 0.88f, 1f), 3f);
            return true;
        }

        /// <summary>Someone hurts a royal where the Divine Dragon can see: it turns on them.</summary>
        public static void Guard(Pawn victim, DamageInfo dinfo)
        {
            if (!Bloodlines.On || !victim.Spawned || !Bloodlines.Royal(victim) || !(dinfo.Instigator is Pawn att) || att == victim || IsVolcanica(att) || !att.Spawned) return;
            Pawn dragon = victim.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => IsVolcanica(p) && !p.Downed && !p.Dead && p.Position.InHorDistOf(victim.Position, 45f));
            if (dragon == null) return;
            int now = Find.TickManager.TicksGame;
            if (lastGuard.TryGetValue(dragon.thingIDNumber, out int t) && now - t < 300) return;
            lastGuard[dragon.thingIDNumber] = now;
            Pawn a = att;
            WitchFactorComponent.Instance?.Defer(() =>
            {
                if (a.Dead || !a.Spawned || dragon.Dead || !dragon.Spawned) return;
                a.TakeDamage(new DamageInfo(DamageDefOf.Burn, 30f, 1f, -1f, dragon));
                if (!a.Dead) a.stances?.stunner?.StunFor(120, dragon, true, true, false);
                if (FxManager.On) FxManager.Add(a.Map, new FxBeam { from = dragon.DrawPos, to = a.DrawPos, col = new Color(0.8f, 0.95f, 1f), width = 0.35f, life = 0.5f, impact = true });
                MoteMaker.ThrowText(dragon.DrawPos, dragon.Map, "RZ_FarsaleGuard".Translate(), new Color(0.65f, 0.88f, 1f), 3f);
            });
        }
    }

    // ───────────────────────── spirits in human form ─────────────────────────
    //
    // Julius's six quasi-spirits grew, over centuries, into great spirits who took human shape and his family's name: the
    // Six Spirit Princesses. A true spirit long enough with its contractor can do the same: it steps out of its crystal as a
    // girl with its element's colour in her hair, takes its contractor's family name, never ages, and carries its element
    // the way only a spirit can. Should the contractor die, she lives on as a great spirit.

    [DefOf]
    public static class RZ_LegacyDefOf
    {
        public static HediffDef RZ_SpiritPrincess, RZ_MagicRewriting;
        public static AbilityDef RZ_SpiritHumanForm;
        static RZ_LegacyDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_LegacyDefOf));
    }

    public static class SpiritPrincesses
    {
        public const float BondDays = 45f;

        private static readonly Dictionary<ManaElement, string> SpiritNames = new Dictionary<ManaElement, string>
        {
            { ManaElement.Fire, "Ia" }, { ManaElement.Water, "Aro" }, { ManaElement.Wind, "Nes" },
            { ManaElement.Earth, "Kua" }, { ManaElement.Yin, "In" }, { ManaElement.Yang, "Yang" },
        };

        private static readonly string[] Given = { "Lumera", "Selphia", "Ariane", "Maribel", "Odette", "Ciel", "Rosalie", "Elfriede", "Lisette", "Noa" };

        public static Color Hair(ManaElement e)
        {
            switch (e)
            {
                case ManaElement.Fire: return new Color(0.85f, 0.2f, 0.18f);
                case ManaElement.Water: return new Color(0.3f, 0.5f, 0.95f);
                case ManaElement.Wind: return new Color(0.35f, 0.8f, 0.4f);
                case ManaElement.Earth: return new Color(0.85f, 0.7f, 0.25f);
                case ManaElement.Yin: return new Color(0.5f, 0.25f, 0.65f);
                default: return new Color(0.95f, 0.95f, 0.98f);
            }
        }

        private static List<Hediff_SpiritPrincess> all = new List<Hediff_SpiritPrincess>();
        private static int allAt = -9999;

        /// <summary>The spirits in human form contracted to someone (the world is searched at most once every two seconds).</summary>
        public static IEnumerable<Hediff_SpiritPrincess> Of(Pawn contractor)
        {
            int now = Find.TickManager.TicksGame;
            if (now - allAt >= 120 || now < allAt)
            {
                allAt = now;
                all = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.Select(p => p.health?.hediffSet?.GetFirstHediff<Hediff_SpiritPrincess>()).Where(h => h != null).ToList();
            }
            return all.Where(h => h.contractor == contractor && h.pawn != null && !h.pawn.Dead);
        }

        /// <summary>The contractor's true spirits that have been with them long enough, and haven't taken human form yet.</summary>
        public static List<ManaElement> Ready(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (g == null || g.fullSpirits.Count == 0 || g.spiritBond < BondDays) return new List<ManaElement>();
            var taken = new HashSet<ManaElement>(Of(p).Select(h => h.element));
            return g.fullSpirits.Where(e => !taken.Contains(e)).Distinct().ToList();
        }

        public static void Sync(Pawn p)
        {
            AbilityDef a = RZ_LegacyDefOf.RZ_SpiritHumanForm;
            if (a == null || p.abilities == null || !p.IsColonist) return;
            bool want = RZMod.Settings.wildSpirits && ManaUtility.GateOf(p)?.fullSpirits.Count > 0;
            bool has = p.abilities.GetAbility(a, true) != null;
            if (want && !has) p.abilities.GainAbility(a);
            else if (!want && has) p.abilities.RemoveAbility(a);
        }

        public static Pawn Manifest(Pawn contractor, ManaElement e)
        {
            Map map = contractor.MapHeld;
            if (map == null) return null;
            Pawn s = SideStories.Generate(PawnKindDefOf.Colonist, contractor.Faction, Gender.Female, Rand.Range(15f, 18f), false);
            if (s == null) return null;
            string spirit = SpiritNames.TryGetValue(e, out string n) ? n : e.ToString();
            string family = contractor.Name is NameTriple ct ? ct.Last : contractor.LabelShort;
            s.Name = new NameTriple(Given.RandomElement(), spirit, family);
            SideStories.Hair(s, Hair(e));
            // She is her element: a Gate of nothing else, as deep as a Gate goes.
            Hediff_Gate old = ManaUtility.GateOf(s);
            if (old != null) s.health.RemoveHediff(old);
            Hediff dormant = s.health.hediffSet.GetFirstHediffOfDef(RZ_ManaDefOf.RZ_GateDormant);
            if (dormant != null) s.health.RemoveHediff(dormant);
            ManaUtility.MakeCaster(s, 4);
            Hediff_Gate g = ManaUtility.GateOf(s);
            if (g != null)
            {
                g.elements.Clear();
                g.elements.Add(e);
                g.practice[e] = 2500f;
                if (!g.quirks.Contains(GateQuirk.SpiritTouched)) g.quirks.Add(GateQuirk.SpiritTouched);
                g.RefreshSpells(false);
            }
            var h = (Hediff_SpiritPrincess)HediffMaker.MakeHediff(RZ_LegacyDefOf.RZ_SpiritPrincess, s);
            h.element = e;
            h.contractor = contractor;
            h.age = s.ageTracker.AgeBiologicalTicks;
            s.health.AddHediff(h);
            IntVec3 at = CellFinder.StandableCellNear(contractor.PositionHeld, map, 2f);
            GenSpawn.Spawn(s, at.IsValid ? at : contractor.PositionHeld, map);
            RZSfx.Play("Spirit", map, s.DrawPos);
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = s.DrawPos, col = Hair(e), radius = 1.6f, sparks = 22, silent = true });
            Find.LetterStack.ReceiveLetter("RZ_PrincessLabel".Translate(), "RZ_Princess".Translate(contractor.Named("PAWN"), s.Name.ToStringFull, ManaUtility.Label(e)), LetterDefOf.PositiveEvent, s);
            allAt = -9999;   // she counts at once
            return s;
        }
    }

    public class CompProperties_SpiritHumanForm : CompProperties_AbilityEffect
    {
        public CompProperties_SpiritHumanForm() => compClass = typeof(CompAbilityEffect_SpiritHumanForm);
    }

    public class CompAbilityEffect_SpiritHumanForm : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Hediff_Gate g = ManaUtility.GateOf(parent.pawn);
            if (g != null && g.spiritBond < SpiritPrincesses.BondDays)
            {
                reason = "RZ_PrincessNotYet".Translate(g.spiritBond.ToString("0"), SpiritPrincesses.BondDays.ToString("0"));
                return true;
            }
            if (SpiritPrincesses.Ready(parent.pawn).Count == 0) { reason = "RZ_PrincessNone".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            var ready = SpiritPrincesses.Ready(parent.pawn);
            if (ready.Count == 0) return;
            if (ready.Count == 1) { SpiritPrincesses.Manifest(parent.pawn, ready[0]); return; }
            Pawn c = parent.pawn;
            Find.WindowStack.Add(new FloatMenu(ready.Select(e => new FloatMenuOption(ManaUtility.Label(e).CapitalizeFirst(), () => SpiritPrincesses.Manifest(c, e))).ToList()));
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;
    }

    /// <summary>A spirit in human form: she doesn't age, sickness doesn't take, and she outlives her contractor as a great spirit.</summary>
    public class Hediff_SpiritPrincess : HediffWithComps
    {
        public ManaElement element;
        public Pawn contractor;
        public long age;

        public override string LabelInBrackets => ManaUtility.Label(element) + (contractor != null ? ", " + contractor.LabelShort : "");

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(2500, delta)) return;
            if (age > 0 && pawn.ageTracker.AgeBiologicalTicks > age) pawn.ageTracker.AgeBiologicalTicks = age;
            // With her contractor gone, she is a great spirit in her own right.
            if (Severity < 1f && contractor != null && contractor.Dead)
            {
                Severity = 1f;
                if (PawnUtility.ShouldSendNotificationAbout(pawn))
                    Find.LetterStack.ReceiveLetter("RZ_PrincessGreatLabel".Translate(), "RZ_PrincessGreat".Translate(pawn.Named("PAWN"), contractor.LabelShort), LetterDefOf.NeutralEvent, pawn);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref element, "element");
            Scribe_References.Look(ref contractor, "contractor", true);
            Scribe_Values.Look(ref age, "age");
        }
    }
}
