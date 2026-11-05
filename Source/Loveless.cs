using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Arc 7. After the Watchtower, the shadow took Subaru (and Rem, and Louis) all the way to Vollachia, and the Witch
    // lost sight of him. Return by Death went wrong: the same ten seconds of despair, over and over, a bomb going off
    // and his eyes bursting, back to the same voices each time. "This isn't Return by Death." The way past it was
    // the eleventh second, and asking what everyone else would do. When she found him again she half-possessed
    // him, and shadows poured out of him with his feelings.

    [DefOf]
    public static class RZ_LovelessDefOf
    {
        public static HediffDef RZ_EveryoneHere;
        public static HediffDef RZ_WitchShadow;
        public static ThoughtDef RZ_NotReturnByDeath;
        public static ThoughtDef RZ_EveryoneHereThought;
        static RZ_LovelessDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_LovelessDefOf));
    }

    public static class Loveless
    {
        public static bool LostSight(RBDComponent c) => c != null && c.lostSightUntil >= 0 && Find.TickManager.TicksGame < c.lostSightUntil;

        /// <summary>Every 250 ticks: while the Witch can't see the holder, the moment danger arrives becomes the point
        /// they're thrown back to (and nothing later replaces it until they're past it). When she finds them again,
        /// she holds on too hard.</summary>
        public static void Tick(RBDComponent c, int now)
        {
            if (c.lostSightUntil < 0) return;
            Pawn h = RBDComponent.Holder();
            if (now >= c.lostSightUntil)
            {
                c.lostSightUntil = -1;
                c.anchorTick = -1;
                c.lovelessDeaths = 0;
                if (h != null) Found(h);
                if (RBDComponent.Enabled && h != null) c.WriteCheckpoint();
                return;
            }
            if (h == null || !h.Spawned || h.Downed) return;
            bool danger = Danger(h);
            if (c.anchorTick < 0)
            {
                // The moment it arrives, not the moment it lands: the point is taken while it's still a few steps off
                // (the save is written a frame later, and must not hold them already dead).
                if (!danger || !RBDComponent.Enabled || Closest(h) < 10f) return;
                c.anchorTick = now;
                c.lovelessDeaths = 0;
                c.WriteCheckpoint();
                if (h.Spawned) FleckMaker.ThrowLightningGlow(h.DrawPos, h.Map, 1.2f);
                return;
            }
            // Past the eleventh second: they lived well beyond the moment, and nothing's after them now.
            if (!danger && now - c.anchorTick > 2500)
            {
                c.anchorTick = -1;
                if (c.lovelessDeaths > 0) Messages.Message("RZ_LovelessReleased".Translate(h.Named("PAWN"), c.lovelessDeaths), h, MessageTypeDefOf.PositiveEvent, false);
                c.lovelessDeaths = 0;
            }
        }

        private static bool Danger(Pawn h)
        {
            Map map = h.Map;
            if (!GenHostility.AnyHostileActiveThreatToPlayer(map, false, false)) return false;
            foreach (Pawn o in map.mapPawns.AllPawnsSpawned)
                if (!o.Downed && o.HostileTo(h) && o.Position.InHorDistOf(h.Position, 45f)) return true;
            return false;
        }

        private static float Closest(Pawn h)
        {
            float best = 999f;
            foreach (Pawn o in h.Map.mapPawns.AllPawnsSpawned)
                if (!o.Downed && o.HostileTo(h)) best = Mathf.Min(best, o.Position.DistanceTo(h.Position));
            return best;
        }

        public static bool Applies(RBDComponent c) => LostSight(c) && c.anchorTick >= 0;

        /// <summary>After a loveless return: what it does to them, and once it's happened often enough, the thought
        /// that gets them through it.</summary>
        public static void OnReturn(Pawn h, LoopCarry c)
        {
            if (!c.loveless) return;
            if (RZ_LovelessDefOf.RZ_NotReturnByDeath != null) h.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_LovelessDefOf.RZ_NotReturnByDeath);
            Hediff t = RZ_RBDDefOf.RZ_LoopTrauma != null ? h.health.hediffSet.GetFirstHediffOfDef(RZ_RBDDefOf.RZ_LoopTrauma) : null;
            if (t != null) t.Severity += 0.06f;
            if (c.lovelessDeaths == 1)
                Find.LetterStack.ReceiveLetter("RZ_LovelessFirstLabel".Translate(), "RZ_LovelessFirst".Translate(h.Named("PAWN")), LetterDefOf.ThreatBig, h);
            if (c.lovelessDeaths >= 5 && c.lovelessDeaths % 5 == 0) EveryoneHere(h);
        }

        /// <summary>"If everyone else were here, what would they do?" The people they love answer, in their heads.</summary>
        public static void EveryoneHere(Pawn h)
        {
            if (RZ_LovelessDefOf.RZ_EveryoneHere != null)
            {
                Hediff old = h.health.hediffSet.GetFirstHediffOfDef(RZ_LovelessDefOf.RZ_EveryoneHere);
                if (old != null) h.health.RemoveHediff(old);
                h.health.AddHediff(RZ_LovelessDefOf.RZ_EveryoneHere);
            }
            if (RZ_LovelessDefOf.RZ_EveryoneHereThought != null) h.needs?.mood?.thoughts?.memories?.TryGainMemory(RZ_LovelessDefOf.RZ_EveryoneHereThought);
            List<Pawn> loved = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction
                .Where(o => o != h && o.RaceProps.Humanlike && h.relations != null && h.relations.OpinionOf(o) > 5)
                .OrderByDescending(o => h.relations.OpinionOf(o)).Take(6).ToList();
            var schedule = WitchFactorComponent.Instance;
            for (int i = 0; i < loved.Count; i++)
            {
                Pawn o = loved[i];
                string line = o.LabelShort + ": " + ("RZ_EveryoneLine_" + Rand.Range(0, 10)).Translate();
                System.Action say = () => { if (h.Spawned) MoteMaker.ThrowText(h.DrawPos + new Vector3(0f, 0f, 0.8f + 0.25f * (loved.IndexOf(o) % 3)), h.Map, line, new Color(1f, 0.95f, 0.8f), 4f); };
                if (schedule != null) schedule.After(60 + i * 90, say); else say();
            }
            Messages.Message("RZ_EveryoneHereMsg".Translate(h.Named("PAWN")), h, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>The Witch sees them again, and doesn't let go: shadows pour out of them with what they feel.</summary>
        public static void Found(Pawn h)
        {
            if (RZ_LovelessDefOf.RZ_WitchShadow != null)
            {
                Hediff old = h.health.hediffSet.GetFirstHediffOfDef(RZ_LovelessDefOf.RZ_WitchShadow);
                if (old != null) h.health.RemoveHediff(old);
                h.health.AddHediff(RZ_LovelessDefOf.RZ_WitchShadow);
            }
            if (h.Spawned && FxManager.On) FxManager.Add(h.Map, new FxShadowPool { at = h.DrawPos, radius = 3.5f });
            Find.LetterStack.ReceiveLetter("RZ_WitchFoundLabel".Translate(), "RZ_WitchFound".Translate(h.Named("PAWN")), LetterDefOf.ThreatSmall, h);
        }
    }

    /// <summary>The red screen of a loveless loop: no arms, no whisper. Just the same voices again.</summary>
    public class Window_LovelessLoop : Window
    {
        private readonly LoopCarry carry;
        private readonly float opened;
        private bool loading;

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;

        public Window_LovelessLoop(LoopCarry carry)
        {
            this.carry = carry;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnCancel = false;
            closeOnClickedOutside = false;
            forcePause = true;
            preventCameraMotion = true;
            layer = WindowLayer.Super;
            opened = Time.realtimeSinceStartup;
        }

        protected override void SetInitialSizeAndPosition() => windowRect = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);

        public override void DoWindowContents(Rect inRect)
        {
            float t = Time.realtimeSinceStartup - opened;
            float red = t < 0.25f ? t / 0.25f : Mathf.Max(0.55f, 1f - (t - 0.25f) * 0.4f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 14f);
            Widgets.DrawBoxSolid(inRect, new Color(0.45f * red * pulse, 0.02f, 0.03f, 1f));
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Medium;
            int lines = Mathf.Clamp(carry.lovelessDeaths, 1, 7);
            float y = inRect.height * 0.5f - lines * 16f;
            for (int i = 0; i < lines; i++)
            {
                float a = Mathf.Clamp01((t - 0.3f - i * 0.12f) / 0.3f);
                GUI.color = new Color(1f, 0.85f, 0.85f, a * (1f - i * 0.1f));
                Widgets.Label(new Rect(0f, y + i * 32f, inRect.width, 32f), "RZ_LovelessLine".Translate());
            }
            GUI.color = new Color(1f, 0.9f, 0.9f, Mathf.Clamp01((t - 1.3f) / 0.4f));
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, y + lines * 32f + 20f, inRect.width, 30f), "RZ_LovelessVoices".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (t > 2.4f && !loading)
            {
                loading = true;
                LoopMemory.pending = carry;
                Close();
                GameDataSaveLoader.LoadGame(carry.checkpointName);
            }
        }
    }

    /// <summary>The shadow that swallows people and puts them down somewhere else entirely, and the stranger jumps
    /// with no known cause (Chaosflame to Ginunhive).</summary>
    public static class Shadow
    {
        public static PlanetTile FarTile(PlanetTile from, float min, float max)
        {
            int count = Find.WorldGrid.TilesCount;
            for (int k = 0; k < 800; k++)
            {
                PlanetTile t = Rand.Range(0, count);
                if (!t.Valid || Find.World.Impassable(t) || Find.WorldObjects.AnyWorldObjectAt(t)) continue;
                if (Find.WorldGrid[t].PrimaryBiome?.canBuildBase != true) continue;
                float d = Find.WorldGrid.ApproxDistanceInTiles(from, t);
                if (d >= min && d <= max) return t;
            }
            return PlanetTile.Invalid;
        }

        /// <summary>Everyone listed is taken off the map at once and set down together, far away, as a caravan.</summary>
        public static Caravan Swallow(List<Pawn> pawns, string letterLabel, string letterText, bool shadow)
        {
            pawns = pawns.Where(p => p != null && p.Spawned && !p.Dead).Distinct().ToList();
            if (pawns.Count == 0) return null;
            Map map = pawns[0].Map;
            PlanetTile to = FarTile(map.Tile, 40f, 140f);
            if (!to.Valid) to = FarTile(map.Tile, 15f, 400f);
            if (!to.Valid) return null;
            foreach (Pawn p in pawns)
            {
                if (FxManager.On)
                {
                    if (shadow) FxManager.Add(map, new FxShadowPool { at = p.DrawPos, radius = 2.4f });
                    else FxManager.Add(map, new FxMist { at = p.DrawPos, radius = 1.6f, col = new Color(0.95f, 0.6f, 0.4f, 0.6f), puffs = 8, life = 1.4f });
                }
                p.jobs?.StopAll();
                if (p.Spawned) p.DeSpawn(DestroyMode.Vanish);
            }
            Caravan c = CaravanMaker.MakeCaravan(pawns, Faction.OfPlayer, to, true);
            Find.LetterStack.ReceiveLetter(letterLabel, letterText, LetterDefOf.ThreatBig, new LookTargets(c));
            return c;
        }

        /// <summary>The end of Arc 6: the shadow comes into the Green Room and takes the holder, the girl from the
        /// white world, and whoever is lying there without a name. The Witch loses sight of them.</summary>
        public static void SwallowAfterTower(Pawn holder, Pawn louis)
        {
            var taken = new List<Pawn> { holder };
            if (louis != null && louis.Spawned && louis.Map == holder.Map) taken.Add(louis);
            Pawn sleeper = holder.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(o => o != holder && RZ_GluttonyDefOf.RZ_NameEaten != null && o.health.hediffSet.HasHediff(RZ_GluttonyDefOf.RZ_NameEaten))
                           ?? holder.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(o => o != holder && o.Downed);
            if (sleeper != null) taken.Add(sleeper);
            string names = string.Join(", ", taken.Select(p => p.LabelShort));
            Caravan c = Swallow(taken, "RZ_ShadowTakesLabel".Translate(), "RZ_ShadowTakes".Translate(holder.Named("PAWN"), names.Named("NAMES"), RZMod.Settings.lovelessDays.Named("DAYS")), true);
            if (c == null) return;
            RBDComponent rbd = RBDComponent.Instance;
            if (rbd != null && RZMod.Settings.lovelessDays > 0)
            {
                rbd.lostSightUntil = Find.TickManager.TicksGame + RZMod.Settings.lovelessDays * GenDate.TicksPerDay;
                rbd.anchorTick = -1;
                rbd.lovelessDeaths = 0;
            }
        }
    }

    /// <summary>A Return by Death holder (and whoever's holding their hand) is suddenly somewhere else entirely.</summary>
    public class IncidentWorker_Displaced : IncidentWorker
    {
        private static Pawn Target(Map map) => map?.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => RBDComponent.IsHolder(p) && !p.Downed && !p.InMentalState);

        protected override bool CanFireNowSub(IncidentParms parms) => RZMod.Settings.displacement && Target(parms.target as Map) != null;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = parms.target as Map;
            Pawn h = Target(map);
            if (h == null) return false;
            var taken = new List<Pawn> { h };
            Pawn hand = map.mapPawns.FreeColonistsSpawned.Where(o => o != h && o.Position.InHorDistOf(h.Position, 2.2f))
                .OrderByDescending(o => CorridorState.I?.louis == o).FirstOrDefault();
            if (hand != null) taken.Add(hand);
            string text = hand != null ? "RZ_DisplacedTwo".Translate(h.Named("PAWN"), hand.Named("OTHER")) : "RZ_Displaced".Translate(h.Named("PAWN"));
            return Shadow.Swallow(taken, "RZ_DisplacedLabel".Translate(), text, false) != null;
        }
    }

    /// <summary>The Witch, half inside them: shadows come out of their body and do what they feel. Afraid or angry,
    /// they lash out at whoever's threatening them; in despair, at anyone near.</summary>
    public class Hediff_WitchShadow : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.Spawned || pawn.Downed || !pawn.IsHashIntervalTick(150, delta)) return;
            Map map = pawn.Map;
            float mood = pawn.needs?.mood?.CurLevel ?? 0.5f;
            Pawn target = map.mapPawns.AllPawnsSpawned
                .Where(o => !o.Downed && o.HostileTo(pawn) && o.Position.InHorDistOf(pawn.Position, 9f))
                .OrderBy(o => o.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
            if (target == null && mood < 0.15f && Rand.Chance(0.25f))
                target = map.mapPawns.AllPawnsSpawned.Where(o => o != pawn && !o.Downed && o.RaceProps.IsFlesh && o.Position.InHorDistOf(pawn.Position, 6f)).RandomElementWithFallback();
            if (target == null) return;
            Pawn self = pawn, victim = target;
            float reach = SlothUtility.ShowHand(self, victim, victim.DrawPos, 0, 1, 1.3f, 0f, false, HandStyle.Witch);
            if (FxManager.On) FxManager.Add(map, new FxShadowPool { at = self.DrawPos, radius = 1.4f, life = 1.2f });
            WitchFactorComponent.Instance?.After(SlothUtility.Ticks(reach), () =>
            {
                if (victim.Dead || !victim.Spawned || victim.Map != map) return;
                victim.TakeDamage(new DamageInfo(DamageDefOf.Crush, 11f, 0.4f, -1f, self));
            });
        }
    }
}
