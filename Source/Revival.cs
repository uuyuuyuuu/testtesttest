using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// Factors that won't let their bearer stay dead: Envy's immortality (the shadows drag the body back after a while,
    /// rarely) and Vainglory's rewrite (the death simply didn't happen, if conditions favor the bearer).
    /// A bearer about to come back keeps every Witch Factor: nothing is released, inherited or absorbed.
    /// </summary>
    public static class Revival
    {
        public static bool CanRevive(Gene_WitchFactor f)
        {
            WitchFactorExtension e = f?.Ext;
            if (e == null || e.reviveDelayTicks <= 0 || f.pawn == null) return false;
            if (Find.TickManager.TicksGame - f.lastReviveTick < e.reviveCooldownDays * GenDate.TicksPerDay) return false;
            return WitchFactorUtility.GetStrain(f.pawn) <= e.reviveMaxStrain;
        }

        /// <summary>Called first thing when a bearer dies. True if they will come back (and so nothing else should happen).</summary>
        public static bool Handle(Pawn p)
        {
            RevivalComponent comp = RevivalComponent.Instance;
            if (comp == null || p == null) return false;
            if (comp.IsPending(p)) return true;
            // A soul burned by a broken oath never returns to Od Lagna, and never comes back at all.
            if (EnchantedSwords.SoulCut(p)) return false;
            // A curse doll can't die while its target lives.
            if (p.health.hediffSet.GetFirstHediff<Hediff_CurseDoll>() is Hediff_CurseDoll doll && !doll.Stable && doll.target != null && !doll.target.Dead)
            {
                comp.ScheduleDoll(p);
                return true;
            }
            Gene_WitchFactor g = WitchFactorUtility.FactorsOf(p).FirstOrDefault(CanRevive);
            if (g != null) { comp.Schedule(p, g); return true; }
            // The Phoenix's protection: once in a lifetime, they rise again.
            if ((DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_Phoenix) && !p.health.hediffSet.HasHediff(RZ_DPDefOf.RZ_PhoenixSpent))
                || (DivineProtections.Has(p, RZ_DP2DefOf.RZ_DP_PhoenixNext) && !p.health.hediffSet.HasHediff(RZ_DP2DefOf.RZ_PhoenixNextSpent)))
            {
                comp.SchedulePhoenix(p, false);
                return true;
            }
            // Indomitability wakes at the moment of death: they get back up (every 20 days at most).
            if (DivineProtections.Has(p, RZ_DPDefOf.RZ_DP_Indomitability) && !p.health.hediffSet.HasHediff(RZ_DPDefOf.RZ_IndomitableSpent))
            {
                comp.SchedulePhoenix(p, true);
                return true;
            }
            return false;
        }

        /// <summary>How long until this bearer's revival is ready again, for the gene's stats.</summary>
        public static string Status(Gene_WitchFactor f)
        {
            int left = (int)(f.Ext.reviveCooldownDays * GenDate.TicksPerDay) - (Find.TickManager.TicksGame - f.lastReviveTick);
            return left <= 0 ? "RZ_ReviveReady".Translate().ToString() : "RZ_ReviveIn".Translate(left.ToStringTicksToPeriod()).ToString();
        }
    }

    public class RevivalComponent : GameComponent
    {
        private class Entry : IExposable
        {
            public Pawn pawn;
            public int tick;
            public GeneDef source;
            public bool phoenix;
            public bool indomitable;
            public bool doll;

            public void ExposeData()
            {
                Scribe_References.Look(ref pawn, "pawn", true);
                Scribe_Values.Look(ref tick, "tick");
                Scribe_Defs.Look(ref source, "source");
                Scribe_Values.Look(ref phoenix, "phoenix");
                Scribe_Values.Look(ref indomitable, "indomitable");
                Scribe_Values.Look(ref doll, "doll");
            }
        }

        private List<Entry> pending = new List<Entry>();

        public static RevivalComponent Instance => Current.Game?.GetComponent<RevivalComponent>();

        public RevivalComponent(Game game) { }

        public bool IsPending(Pawn p) => pending.Any(e => e.pawn == p);

        public void Schedule(Pawn p, Gene_WitchFactor g)
        {
            pending.Add(new Entry { pawn = p, tick = Find.TickManager.TicksGame + g.Ext.reviveDelayTicks, source = g.def });
            if (g.Ext.reviveDelayTicks > 120 && PawnUtility.ShouldSendNotificationAbout(p))
                Messages.Message("RZ_ReviveStirring".Translate(p.Named("PAWN"), g.Sin.label.Named("SIN")), new TargetInfo(p.PositionHeld, p.MapHeld), MessageTypeDefOf.NeutralEvent);
        }

        public void ScheduleDoll(Pawn p)
        {
            pending.Add(new Entry { pawn = p, tick = Find.TickManager.TicksGame + 600, doll = true });
        }

        public void SchedulePhoenix(Pawn p, bool indomitable)
        {
            pending.Add(new Entry { pawn = p, tick = Find.TickManager.TicksGame + (indomitable ? 60 : 240), phoenix = !indomitable, indomitable = indomitable });
        }

        public override void GameComponentTick()
        {
            if (pending.Count == 0 || Find.TickManager.TicksGame % 15 != 0) return;
            int now = Find.TickManager.TicksGame;
            foreach (Entry e in pending.Where(x => x.tick <= now).ToList())
            {
                pending.Remove(e);
                try { Revive(e); }
                catch (System.Exception ex) { Log.Error($"[Re:Zero] Revival failed: {ex}"); }
            }
            // Shadows gather over the body while it waits.
            foreach (Entry e in pending)
            {
                Corpse c = e.pawn?.Corpse;
                if (c != null && c.Spawned && Rand.Chance(0.5f))
                    FleckMaker.ThrowDustPuffThick(c.DrawPos + new Vector3(Rand.Range(-0.4f, 0.4f), 0f, Rand.Range(-0.4f, 0.4f)), c.Map, Rand.Range(0.8f, 1.6f), new Color(0.05f, 0.03f, 0.08f));
            }
        }

        private static void Revive(Entry e)
        {
            Pawn p = e.pawn;
            if (p == null || !p.Dead) return;
            Corpse c = p.Corpse;
            if (c == null || c.Destroyed)
            {
                Log.Message($"[Re:Zero] {p.LabelShort} could not come back: nothing left of the body.");
                return;
            }
            Map map = c.MapHeld;
            if (!ResurrectionUtility.TryResurrect(p, null)) return;
            if (e.doll)
            {
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Messages.Message("RZ_DollRose".Translate(p.Named("PAWN")), p, MessageTypeDefOf.NeutralEvent);
                return;
            }
            if (e.indomitable)
            {
                p.health.AddHediff(RZ_DPDefOf.RZ_IndomitableSpent);
                p.health.AddHediff(RZ_DPDefOf.RZ_Indomitable);
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Find.LetterStack.ReceiveLetter("RZ_RevivedLabel".Translate(p.LabelShortCap), "RZ_RevivedIndomitable".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
                return;
            }
            if (e.phoenix)
            {
                // Phoenix: Next comes back ("Next Next"…) after a season; the plain Phoenix never does.
                p.health.AddHediff(DivineProtections.HasTrait(p, RZ_DP2DefOf.RZ_DP_PhoenixNext) ? RZ_DP2DefOf.RZ_PhoenixNextSpent : RZ_DPDefOf.RZ_PhoenixSpent);
                if (p.Spawned)
                    for (int i = 0; i < 12; i++)
                        FleckMaker.ThrowFireGlow(p.DrawPos + new Vector3(Rand.Range(-1f, 1f), 0f, Rand.Range(-1f, 1f)), map, Rand.Range(1f, 2f));
                if (PawnUtility.ShouldSendNotificationAbout(p))
                    Find.LetterStack.ReceiveLetter("RZ_RevivedLabel".Translate(p.LabelShortCap), "RZ_RevivedPhoenix".Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
                return;
            }
            Gene_WitchFactor g = WitchFactorUtility.FactorsOf(p).FirstOrDefault(f => f.def == e.source) ?? WitchFactorUtility.FactorsOf(p).FirstOrDefault();
            if (g != null)
            {
                g.lastReviveTick = Find.TickManager.TicksGame;
                if (g.Ext.reviveStrain > 0f) WitchFactorUtility.AddStrain(p, g.Ext.reviveStrain);
            }
            if (p.Spawned)
                for (int i = 0; i < 10; i++)
                    FleckMaker.ThrowDustPuffThick(p.DrawPos + new Vector3(Rand.Range(-1f, 1f), 0f, Rand.Range(-1f, 1f)), map, Rand.Range(1f, 2.2f),
                        e.source?.GetModExtension<WitchFactorExtension>()?.sin?.color ?? Color.black);
            // Pandora's death simply didn't happen: not a scratch. Capella grows back whole, even from just her head.
            string sin = e.source?.GetModExtension<WitchFactorExtension>()?.sin?.defName;
            if (sin == "RZ_Vainglory" || sin == "RZ_Lust")
            {
                WrathUtility.Mend(p, 9999f, 12);
                if (p.Spawned && FxManager.On)
                {
                    if (sin == "RZ_Vainglory") FxManager.Add(p.Map, new FxRewrite { at = FxAnchor.Of(p), size = 1.6f });
                    else FxManager.Add(p.Map, new FxFleshRipple { at = FxAnchor.Of(p), size = 1.6f });
                }
            }
            if (PawnUtility.ShouldSendNotificationAbout(p))
                Find.LetterStack.ReceiveLetter("RZ_RevivedLabel".Translate(p.LabelShortCap),
                    (g?.Ext?.reviveText ?? "RZ_Revived").Translate(p.Named("PAWN")), LetterDefOf.PositiveEvent, p);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref pending, "pending", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                pending ??= new List<Entry>();
                pending.RemoveAll(x => x.pawn == null);
            }
        }
    }
}
