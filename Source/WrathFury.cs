using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // More of Minerva. Her Authority answers rage at a world where people get hurt, and she spends it with her fists:
    //  - Fist Barrage: dozens of punches in a second. Anyone it lands on is mended completely; an enemy is left
    //    reeling and knocked back, without a scratch.
    //  - Knock Out Cold: one punch that mends, and leaves them sleeping it off. A way to take someone alive unhurt.
    //  - Sky Punch: a punch thrown at the air. The shockwave rolls out in a line: mends friends, bowls enemies over,
    //    blows out fires and makes the buildings in its way whole again.
    //  - Mend the Land: punch the ground, and the ground is healed: pollution, blight, filth and broken things.
    //  - The World's Mana: pull mana out of the world on a scale that will cost someone, somewhere, dearly, and mend
    //    everyone on your side on the whole map.
    // The stronger her Authority grows, the more fists there are and the more each one mends.

    public enum FuryArt { FistBarrage, KnockOut, SkyPunch, MendLand, WorldsMana }

    public class CompProperties_WrathFury : CompProperties_AbilityEffect
    {
        public FuryArt art;
        public float strain = 0.1f;
        public float debt = 1f;
        public float radius = 8.9f;
        public float length = 12.9f;
        public CompProperties_WrathFury() => compClass = typeof(CompAbilityEffect_WrathFury);
    }

    public class CompAbilityEffect_WrathFury : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_WrathFury Props => (CompProperties_WrathFury)props;
        public bool AISkip => Props.art == FuryArt.MendLand || Props.art == FuryArt.WorldsMana;

        private int Level => WrathUtility.WrathGene(parent.pawn) is GeneDef g ? Progression.Of(parent.pawn, false)?.AuthLevel(g) ?? 1 : 1;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if ((Props.art == FuryArt.FistBarrage || Props.art == FuryArt.KnockOut) && (target.Pawn == null || target.Pawn.Dead)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Pawn c = parent.pawn;
            if (Props.art == FuryArt.MendLand) GenDraw.DrawRadiusRing(c.Position, Props.radius);
            else if (Props.art == FuryArt.SkyPunch && target.IsValid) GenDraw.DrawFieldEdges(Line(c, target.Cell).ToList());
        }

        public override string ExtraTooltipPart() => WrathUtility.DebtText() + "\n" + "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            Map map = c.Map;
            if (map == null) return;
            int lvl = Level;
            Color col = FistColor.Of(c);
            var wc = WrathComponent.Instance;
            switch (Props.art)
            {
                case FuryArt.FistBarrage:
                {
                    Pawn t = target.Pawn;
                    if (t == null) break;
                    WrathUtility.Mend(t, 999f, 3 + lvl / 4);
                    if (t.HostileTo(c))
                    {
                        t.stances?.stunner?.StunFor(150 + lvl * 10, c, false);
                        WrathFury.Knockback(t, c.Position, 2 + lvl / 6);
                    }
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_Mended".Translate(), new Color(1f, 0.7f, 0.35f), 2f);
                    if (FxManager.On) FxManager.Add(map, new FxFistBarrage { at = FxAnchor.Of(t), from = c.DrawPos, col = col, count = 18 + lvl * 2, silent = true });
                    break;
                }
                case FuryArt.KnockOut:
                {
                    Pawn t = target.Pawn;
                    if (t == null) break;
                    WrathUtility.Mend(t, 80f + lvl * 10f, 1 + lvl / 5);
                    if (!t.Downed && t.RaceProps.IsFlesh)
                    {
                        Hediff h = t.health.AddHediff(HediffDefOf.Anesthetic);
                        h.Severity = 1f;
                    }
                    MoteMaker.ThrowText(t.DrawPos, map, "RZ_KnockedOutCold".Translate(), new Color(1f, 0.7f, 0.35f), 2.5f);
                    if (FxManager.On) FxManager.Add(map, new FxFistBarrage { at = FxAnchor.Of(t), from = c.DrawPos, col = col, count = 3, duration = 0.3f, spread = 25f, silent = true });
                    break;
                }
                case FuryArt.SkyPunch:
                {
                    IntVec3 to = target.Cell;
                    Vector3 away = (to - c.Position).ToVector3(); away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = c.Rotation.FacingCell.ToVector3();
                    foreach (IntVec3 cell in Line(c, to))
                    {
                        foreach (Thing th in cell.GetThingList(map).ToList())
                        {
                            if (th is Pawn p && p != c && !p.Dead)
                            {
                                if (p.HostileTo(c))
                                {
                                    p.stances?.stunner?.StunFor(100 + lvl * 8, c, false);
                                    WrathFury.Knockback(p, c.Position, 3);
                                }
                                else { WrathUtility.Mend(p, 30f + lvl * 4f, 1); WrathUtility.Punch(p, "RZ_Mended".Translate()); }
                            }
                            else if (th is Fire) th.Destroy();
                            else if (th is Building b && (b.Faction == null || !b.Faction.HostileTo(c.Faction))) WrathUtility.Repair(b, 0.3f);
                        }
                    }
                    if (FxManager.On)
                    {
                        Vector3 end = c.DrawPos + away.normalized * Props.length;
                        FxManager.Add(map, new FxFistWave { from = c.DrawPos, to = end, col = col, width = 1.6f + lvl * 0.08f, silent = true });
                    }
                    RZSfx.Play("Shockwave", map, c.DrawPos);
                    break;
                }
                case FuryArt.MendLand:
                {
                    int cleaned = 0;
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(c.Position, Props.radius, true))
                    {
                        if (!cell.InBounds(map)) continue;
                        if (ModsConfig.BiotechActive && map.pollutionGrid != null && map.pollutionGrid.IsPolluted(cell)) { map.pollutionGrid.SetPolluted(cell, false); cleaned++; }
                        foreach (Thing th in cell.GetThingList(map).ToList())
                        {
                            if (th is Filth) { th.Destroy(); cleaned++; }
                            else if (th is Plant pl)
                            {
                                pl.Blight?.Destroy();
                                if (pl.HitPoints < pl.MaxHitPoints) pl.HitPoints = pl.MaxHitPoints;
                            }
                            else if (th is Building b && (b.Faction == null || !b.Faction.HostileTo(c.Faction))) WrathUtility.Repair(b, 1f);
                        }
                        if (Rand.Chance(0.12f)) FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(), map, 1.2f, Color.Lerp(col, new Color(0.75f, 1f, 0.65f), 0.5f));
                    }
                    if (FxManager.On)
                    {
                        FxManager.Add(map, new FxFistBarrage { at = (Vector3)(c.DrawPos + new Vector3(0f, 0f, -0.3f)), from = c.DrawPos + new Vector3(0f, 0f, 1f), col = col, count = 1, duration = 0.1f, spread = 0f, size = 0.8f, silent = true });
                        FxManager.Add(map, new FxQuakeCracks { at = c.DrawPos, radius = Props.radius });
                    }
                    if (cleaned > 0) MoteMaker.ThrowText(c.DrawPos, map, "RZ_LandMended".Translate(cleaned), new Color(0.75f, 1f, 0.65f), 3f);
                    break;
                }
                case FuryArt.WorldsMana:
                {
                    float delay = 0f;
                    foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && !p.HostileTo(c) && (p.Faction == c.Faction || p.IsPrisonerOfColony || p.HostFaction == c.Faction)).ToList())
                    {
                        WrathUtility.Mend(p, 50f + lvl * 5f, 1);
                        if (FxManager.On) FxManager.Add(map, new FxFistBarrage { at = FxAnchor.Of(p), from = p.DrawPos + new Vector3(0f, 0f, -1f), col = col, count = 4, duration = 0.35f, size = 0.45f, finisher = false, silent = true, delay = delay });
                        delay = Mathf.Min(delay + 0.05f, 2f);
                    }
                    if (FxManager.On) FxManager.Add(map, new FxManaInflow { at = FxAnchor.Of(c), count = 40, reach = 40f, life = 1.6f });
                    RZSfx.Play("BoomBig", map, c.DrawPos);
                    Messages.Message("RZ_WorldsManaTaken".Translate(c.Named("PAWN")), c, MessageTypeDefOf.CautionInput, false);
                    break;
                }
            }
            wc?.AddDebt(c, Props.debt);
            if (Props.strain > 0f) WitchFactorUtility.AddStrain(c, Props.strain, WrathUtility.WrathGene(c));
        }

        private IEnumerable<IntVec3> Line(Pawn c, IntVec3 to)
        {
            Vector3 dir = (to - c.Position).ToVector3(); dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) yield break;
            dir.Normalize();
            Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
            var seen = new HashSet<IntVec3>();
            for (float s = 1f; s <= Props.length; s += 0.5f)
                for (float w = -1f; w <= 1f; w += 0.5f)
                {
                    IntVec3 cell = (c.Position.ToVector3Shifted() + dir * s + perp * w).ToIntVec3();
                    if (cell.InBounds(c.Map) && seen.Add(cell)) yield return cell;
                }
        }
    }

    public static class WrathFury
    {
        /// <summary>Shove a pawn away from a point, as far as there's room (no damage: it's not an attack).</summary>
        public static void Knockback(Pawn p, IntVec3 from, int cells)
        {
            if (p == null || !p.Spawned || cells <= 0) return;
            Map map = p.Map;
            Vector3 dir = (p.Position - from).ToVector3(); dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            IntVec3 best = p.Position;
            for (int i = 1; i <= cells; i++)
            {
                IntVec3 c = (p.Position.ToVector3Shifted() + dir * i).ToIntVec3();
                if (!c.InBounds(map) || !c.Standable(map) || c.GetFirstPawn(map) != null) break;
                best = c;
            }
            if (best == p.Position) return;
            p.Position = best;
            p.Notify_Teleported(true, false);
            FleckMaker.ThrowDustPuffThick(best.ToVector3Shifted(), map, 1.2f, new Color(0.8f, 0.7f, 0.6f));
        }
    }
}
