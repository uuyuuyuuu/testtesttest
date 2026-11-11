using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Julius Juukulius, Spirit Knight. His six quasi-spirits (Ia, Kua, Aro, Iku, In and Nes) cast in his place, so
    // he can call on any one of them (In's strength, Nes's weakening, Kua's healing, Aro's wind), clad his sword in all
    // of them (Clarista), weave two arts at once, and raise Al Clauzeria as a dome. If a contract is severed (the way
    // Gluttony's eating his name made his spirits forget him) and then renewed, the quasi-spirits bloom into true
    // spirits, and everything they do is stronger. With a second yin mage, he can seal someone the way the Witch of Envy
    // was sealed: unable to move, and unable to die, until a yin mage lets them out.

    [DefOf]
    public static class RZ_JuliusDefOf
    {
        public static HediffDef RZ_SpiritStrength;
        public static HediffDef RZ_SpiritWeakened;
        public static HediffDef RZ_ClaristaEdge;
        public static HediffDef RZ_YinSeal;
        static RZ_JuliusDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_JuliusDefOf));
    }

    public static class SpiritKnight
    {
        /// <summary>The caster of the spirit art being cast right now, if their spirits have bloomed (its damage is raised).</summary>
        public static Pawn Boosting;
        public static float BoostFactor = 1f;
        public const float BloomPower = 1.5f;
        public const float FullSpiritPower = 1.3f;

        /// <summary>Every in-game hour: a contract severed when the name is eaten, the bond deepening, and blooming.</summary>
        public static void Hourly(Hediff_Gate g)
        {
            Pawn p = g.pawn;
            bool nameless = RZ_GluttonyDefOf.RZ_NameEaten != null && p.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten);
            if (nameless && g.spirits.Count > 0 && RZMod.Settings.nameSeversSpirits)
            {
                g.formerSpirits = Mathf.Max(g.formerSpirits, g.spirits.Count);
                g.spirits.Clear();
                QuasiSpiritRenderer.Dirty();
                g.RefreshSpells(false);
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Find.LetterStack.ReceiveLetter("RZ_SpiritsForgetLabel".Translate(), "RZ_SpiritsForget".Translate(p.Named("PAWN")), LetterDefOf.NegativeEvent, p);
                return;
            }
            // Time together counts for true spirits as well (it's what lets one take human form).
            if (g.spirits.Count >= 3 || g.fullSpirits.Count > 0) g.spiritBond += 1f / 24f;
            if (g.bloomed || !RZMod.Settings.spiritBloom) return;
            // A severed contract renewed in full: the quasi-spirits come back as true spirits.
            bool renewed = g.formerSpirits >= 3 && !nameless && g.spirits.Count >= g.formerSpirits;
            // Or simply a very long time together, all six of them.
            bool grown = g.spirits.Count >= 6 && g.spiritBond >= 60f;
            if (renewed || grown) Bloom(g, renewed);
        }

        public static void Bloom(Hediff_Gate g, bool renewed)
        {
            g.bloomed = true;
            g.formerSpirits = 0;
            g.spiritsTiredUntil = 0;
            g.RefreshSpells(false);
            QuasiSpiritRenderer.Dirty();
            Pawn p = g.pawn;
            if (p.Spawned && FxManager.On)
                for (int i = 0; i < g.spirits.Count; i++)
                    FxManager.Add(p.Map, new FxWaves { at = p.DrawPos, col = ManaUtility.ColorOf(g.spirits[i]), radius = 2f + i * 0.6f, count = 1, delay = i * 0.1f });
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_SpiritsBloomLabel".Translate(), (renewed ? "RZ_SpiritsBloomRenewed" : "RZ_SpiritsBloomGrown").Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        public static void Boost(ref DamageInfo dinfo)
        {
            if (Boosting != null && dinfo.Instigator == Boosting) dinfo.SetAmount(dinfo.Amount * BoostFactor);
        }

        /// <summary>
        /// Clarista: blows from a blade clad in spirits carry each element's light, and with all six the blade cuts
        /// through almost anything.
        /// </summary>
        public static void ClaristaHit(ref DamageInfo dinfo)
        {
            if (!(dinfo.Instigator is Pawn by) || dinfo.Def == null || dinfo.Def.isRanged || dinfo.Def.isExplosive || dinfo.Def.HasModExtension<MagicDamage>()) return;
            Hediff edge = by.health?.hediffSet?.GetFirstHediffOfDef(RZ_JuliusDefOf.RZ_ClaristaEdge);
            if (edge == null) return;
            int spirits = ManaUtility.GateOf(by)?.spirits.Count ?? 0;
            dinfo.SetAmount(dinfo.Amount + 2.5f * spirits * (ManaUtility.GateOf(by)?.bloomed == true ? BloomPower : 1f));   // Clarista
            if (spirits >= 6) dinfo.SetIgnoreArmor(true);
        }

        /// <summary>A yin mage of the caster's side nearby: the second pair of hands some yin magic needs.</summary>
        public static Pawn YinPartner(Pawn c, float range)
        {
            if (!c.Spawned) return null;
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, c.Map, range, true).OfType<Pawn>())
            {
                if (p == c || p.Dead || p.Downed || p.Faction != c.Faction || p.InMentalState) continue;
                if (HasYin(p)) return p;
            }
            return null;
        }

        public static bool HasYin(Pawn p)
        {
            Hediff_Gate g = ManaUtility.GateOf(p);
            return g != null && !g.broken && (g.elements.Contains(ManaElement.Yin) || g.spirits.Contains(ManaElement.Yin));
        }

        public static bool Sealed(Pawn p) => RZ_JuliusDefOf.RZ_YinSeal != null && p?.health?.hediffSet?.HasHediff(RZ_JuliusDefOf.RZ_YinSeal) == true;
    }

    /// <summary>While a bloomed spirit-art user casts a spirit art, its hits land harder.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class Patch_AbilityActivate_SpiritBloom
    {
        public static void Prefix(Ability __instance, out (Pawn, float) __state)
        {
            __state = (SpiritKnight.Boosting, SpiritKnight.BoostFactor);
            Pawn p = __instance?.pawn;
            SpellInfo s = __instance?.def.GetModExtension<SpellInfo>();
            Hediff_Gate g = ManaUtility.GateOf(p);
            if (p == null || s == null || g == null) return;
            // Bloomed spirits strengthen every spirit art; a contracted full spirit, every spell of its element.
            float f = 1f;
            if (s.spirit && g.bloomed) f = SpiritKnight.BloomPower;
            if (g.fullSpirits.Contains(s.element)) f = Mathf.Max(f, SpiritKnight.FullSpiritPower);
            if (f <= 1f) return;
            SpiritKnight.Boosting = p;
            SpiritKnight.BoostFactor = f;
        }

        public static void Postfix((Pawn, float) __state)
        {
            SpiritKnight.Boosting = __state.Item1;
            SpiritKnight.BoostFactor = __state.Item2;
        }
    }

    public enum SpiritArt { Strength, Weaken, Gust, Clarista, Dome, Seal, Unseal, Wave }

    public class CompProperties_SpiritArt : CompProperties_AbilityEffect
    {
        public SpiritArt art;
        public float radius = 2.9f;
        public int durationTicks = 3600;
        public float partnerMana = 0.5f;
        public CompProperties_SpiritArt() => compClass = typeof(CompAbilityEffect_SpiritArt);
    }

    public class CompAbilityEffect_SpiritArt : CompAbilityEffect
    {
        public new CompProperties_SpiritArt Props => (CompProperties_SpiritArt)props;

        private bool Bloomed => ManaUtility.GateOf(parent.pawn)?.bloomed == true;

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.art == SpiritArt.Seal && !RZMod.Settings.yinSeal) { reason = "RZ_Disabled".Translate(); return true; }
            if (Props.art == SpiritArt.Seal && SpiritKnight.YinPartner(parent.pawn, 9.9f) == null) { reason = "RZ_YinSealNoPartner".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn t = target.Pawn;
            if (Props.art == SpiritArt.Unseal && !SpiritKnight.Sealed(t)) return false;
            if (Props.art == SpiritArt.Seal && (t == null || t == parent.pawn || SpiritKnight.Sealed(t) || t.Dead)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (Props.art == SpiritArt.Gust) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
            else if (Props.art == SpiritArt.Dome || Props.art == SpiritArt.Wave) GenDraw.DrawRadiusRing(parent.pawn.Position, DomeRadius);
        }

        private float DomeRadius => Props.art == SpiritArt.Dome && Bloomed ? Props.radius * 1.9f : Props.radius;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            Pawn t = target.Pawn;
            switch (Props.art)
            {
                case SpiritArt.Strength:
                case SpiritArt.Weaken:
                    if (t == null) return;
                    HediffDef def = Props.art == SpiritArt.Strength ? RZ_JuliusDefOf.RZ_SpiritStrength : RZ_JuliusDefOf.RZ_SpiritWeakened;
                    Hediff h = t.health.hediffSet.GetFirstHediffOfDef(def) ?? t.health.AddHediff(def);
                    h.Severity = Bloomed ? 1f : 0.5f;
                    h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    if (FxManager.On) FxManager.Add(map, new FxAura { pawn = t, col = ManaUtility.ColorOf(Props.art == SpiritArt.Strength ? ManaElement.Yang : ManaElement.Yin), size = 1f, motes = 10 });
                    break;
                case SpiritArt.Gust: Gust(c, map, target.Cell); break;
                case SpiritArt.Clarista:
                    Hediff e = c.health.hediffSet.GetFirstHediffOfDef(RZ_JuliusDefOf.RZ_ClaristaEdge) ?? c.health.AddHediff(RZ_JuliusDefOf.RZ_ClaristaEdge);
                    e.Severity = Mathf.Clamp01((ManaUtility.GateOf(c)?.spirits.Count ?? 0) / 6f);
                    e.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
                    break;
                case SpiritArt.Dome:
                    MagicBarriers.Of(map)?.Raise(c, c.Position, DomeRadius, Props.durationTicks);
                    ManaUtility.GateOf(c)?.TireSpirits(GenDate.TicksPerDay / 2);
                    break;
                case SpiritArt.Wave: Wave(c, map); break;
                case SpiritArt.Seal: Seal(c, t); break;
                case SpiritArt.Unseal:
                    Hediff s = t?.health.hediffSet.GetFirstHediffOfDef(RZ_JuliusDefOf.RZ_YinSeal);
                    if (s != null) t.health.RemoveHediff(s);
                    if (FxManager.On && t != null) FxManager.Add(map, new FxBurst { at = t.DrawPos, col = ManaUtility.ColorOf(ManaElement.Yin), radius = 1f, sparks = 14 });
                    break;
            }
        }

        /// <summary>Aro's wind: a burst that knocks everyone in the area back and churns up a blinding cloud of dust.</summary>
        private void Gust(Pawn c, Map map, IntVec3 at)
        {
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(at, map, Props.radius, true).OfType<Pawn>().ToList())
            {
                if (p.Dead || !p.HostileTo(c)) continue;
                SlothArts.Knockback(p, p.DrawPos - c.DrawPos, Bloomed ? 3 : 2, c);
                p.stances?.stunner?.StunFor(60, c, true, true, false);
            }
            GasUtility.AddGas(at, map, GasType.BlindSmoke, Props.radius);
            if (FxManager.On) FxManager.Add(map, new FxWaves { at = at.ToVector3Shifted(), col = ManaUtility.ColorOf(ManaElement.Wind), radius = Props.radius, count = 2 });
        }

        /// <summary>
        /// The shockwave of Al Clauzeria rolling out from the caster's own body: enemies thrown back, and any unseen
        /// hands clutching at them burned away.
        /// </summary>
        private void Wave(Pawn c, Map map)
        {
            foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c.Position, map, Props.radius, true).OfType<Pawn>().ToList())
            {
                if (p == c || p.Dead || !p.HostileTo(c)) continue;
                SlothArts.Knockback(p, p.DrawPos - c.DrawPos, 3, c);
                foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => h is Hediff_HandsManifest || h is Hediff_HandCocoon).ToList()) p.health.RemoveHediff(h);
            }
            if (FxManager.On)
                for (int i = 0; i < 6; i++)
                    FxManager.Add(map, new FxWaves { at = c.DrawPos, col = ManaUtility.ColorOf(MagicArts.Six[i]), radius = Props.radius * (0.7f + 0.06f * i), count = 1, delay = i * 0.04f });
        }

        private void Seal(Pawn c, Pawn t)
        {
            Pawn partner = SpiritKnight.YinPartner(c, 9.9f);
            Hediff_Gate pg = ManaUtility.GateOf(partner);
            if (pg?.Need != null)
            {
                if (pg.Need.CurLevel >= Props.partnerMana) pg.Need.CurLevel -= Props.partnerMana;
                else { float d = Props.partnerMana - pg.Need.CurLevel; pg.Need.CurLevel = 0f; pg.Overdraw(d); }
            }
            t.health.AddHediff(RZ_JuliusDefOf.RZ_YinSeal);
            if (t.Spawned && FxManager.On)
            {
                FxManager.Add(t.Map, new FxSigil { at = FxAnchor.Of(t), col = ManaUtility.ColorOf(ManaElement.Yin), radius = 1.2f, life = 2f });
                if (partner != null) FxManager.Add(t.Map, new FxBeam { from = FxAnchor.Of(partner), to = FxAnchor.Of(t), col = ManaUtility.ColorOf(ManaElement.Yin), width = 0.2f, life = 1f });
            }
            if (PawnUtility.ShouldSendNotificationAbout(t) || PawnUtility.ShouldSendNotificationAbout(c))
                Messages.Message("RZ_YinSealed".Translate(t.Named("PAWN")), t, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    /// <summary>
    /// The seal that held the Witch of Envy, in miniature. The one inside can't move and can't die: wounds don't
    /// bleed, sickness doesn't advance, hunger doesn't grow, blows don't land. They can still dimly sense the world
    /// outside. Only a yin mage can open it.
    /// </summary>
    public class Hediff_YinSeal : HediffWithComps
    {
        private Dictionary<Hediff, float> held;
        private float food = -1f, rest = -1f;

        private void Snapshot()
        {
            held = new Dictionary<Hediff, float>();
            foreach (Hediff h in pawn.health.hediffSet.hediffs) if (h != this) held[h] = h.Severity;
            food = pawn.needs?.food?.CurLevel ?? -1f;
            rest = pawn.needs?.rest?.CurLevel ?? -1f;
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            Snapshot();
            pawn.jobs?.StopAll();
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(30, delta)) return;
            if (held == null) Snapshot();
            List<Hediff> list = pawn.health.hediffSet.hediffs;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Hediff h = list[i];
                if (h == this) continue;
                if (held.TryGetValue(h, out float s)) { if (h.Severity > s) h.Severity = s; }
                else if (h.def.isBad && !(h is Hediff_Injury) && !(h is Hediff_MissingPart)) pawn.health.RemoveHediff(h);
            }
            if (food >= 0f && pawn.needs?.food != null) pawn.needs.food.CurLevel = Mathf.Max(pawn.needs.food.CurLevel, food);
            if (rest >= 0f && pawn.needs?.rest != null) pawn.needs.rest.CurLevel = Mathf.Max(pawn.needs.rest.CurLevel, rest);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref food, "food", -1f);
            Scribe_Values.Look(ref rest, "rest", -1f);
        }
    }

    public static class JuliusFx
    {
        /// <summary>The yin seal: a dark lattice of six-pointed light closed over the body. Clarista: the blade's rainbow.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            if (RZ_JuliusDefOf.RZ_YinSeal == null) return;
            HediffSet set = p.health.hediffSet;
            if (set.HasHediff(RZ_JuliusDefOf.RZ_YinSeal))
            {
                Color yin = ManaUtility.ColorOf(ManaElement.Yin);
                Vector3 c = p.DrawPos;
                d.Sprite(FxMats.Puff, new Color(0.06f, 0.02f, 0.1f, 0.55f), c, 1.8f, clock * 6f, 0.0026f);
                d.Band(FxMats.Runes, FxMath.A(yin, 0.8f), c, 0.8f, 0.18f, clock * 25f, 40, 2f, 0.0027f);
                d.Sprite(FxMats.Ring, FxMath.A(yin, 0.7f), c, 2.1f, -clock * 15f, 0.0027f);
            }
            Hediff edge = set.GetFirstHediffOfDef(RZ_JuliusDefOf.RZ_ClaristaEdge);
            if (edge != null && !d.Light)
            {
                Vector3 c = p.DrawPos + new Vector3(0.3f, 0f, -0.1f);
                for (int k = 0; k < 6; k++)
                {
                    if (k >= Mathf.RoundToInt(edge.Severity * 6f)) break;
                    float a = clock * 140f + k * 60f;
                    d.Sprite(FxMats.Glow, FxMath.A(ManaUtility.ColorOf(MagicArts.Six[k]), 0.8f), c + FxMath.Dir(a) * 0.22f, 0.18f, 0f, 0.0042f);
                }
                d.Sprite(FxMats.Glow, new Color(1f, 1f, 1f, 0.5f + 0.2f * Mathf.Sin(clock * 9f)), c, 0.35f, 0f, 0.0041f);
            }
        }
    }
}
