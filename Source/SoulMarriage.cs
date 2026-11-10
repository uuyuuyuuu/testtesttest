using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // The Soul Marriage Technique (Yorna, Priscilla): a lost art of the old world. The user divides their own Od and
    // gives it to someone they love who loves them back. That person grows terribly strong, heals in moments, and
    // shrugs off wounds that should kill them, a painless flame burning in their eyes. The user's own strength rises
    // and falls with their self-love and conviction. Beloved articles take killing blows in the user's place; anything
    // under the technique can be bent to the user's will or made to explode.

    [DefOf]
    public static class RZ_SoulDefOf
    {
        public static TraitDef RZ_SoulMarriageArt;
        public static HediffDef RZ_SoulBond;
        public static HediffDef RZ_SoulSelf;
        public static AbilityDef RZ_SoulMarriage;
        public static AbilityDef RZ_BelovedArticle;
        public static AbilityDef RZ_SoulDetonation;
        public static AbilityDef RZ_SoulReshape;
        static RZ_SoulDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_SoulDefOf));
    }

    public static class SoulMarriage
    {
        public const int MaxBonds = 6, MaxArticles = 5;
        private static readonly AbilityDef[] Arts = { RZ_SoulDefOf.RZ_SoulMarriage, RZ_SoulDefOf.RZ_BelovedArticle, RZ_SoulDefOf.RZ_SoulDetonation, RZ_SoulDefOf.RZ_SoulReshape };

        public static bool Knows(Pawn p) => RZ_SoulDefOf.RZ_SoulMarriageArt != null && p?.story?.traits?.HasTrait(RZ_SoulDefOf.RZ_SoulMarriageArt) == true;

        /// <summary>Do they love each other? Lovers, spouses and the betrothed always do; otherwise both must think highly of the other. A bonded animal counts.</summary>
        public static bool Loves(Pawn a, Pawn b)
        {
            if (a == null || b == null || a == b || a.relations == null || b.relations == null) return false;
            if (a.relations.DirectRelationExists(PawnRelationDefOf.Lover, b) || a.relations.DirectRelationExists(PawnRelationDefOf.Spouse, b)
                || a.relations.DirectRelationExists(PawnRelationDefOf.Fiance, b) || a.relations.DirectRelationExists(PawnRelationDefOf.Bond, b)
                || b.relations.DirectRelationExists(PawnRelationDefOf.Bond, a)) return true;
            if (!a.RaceProps.Humanlike || !b.RaceProps.Humanlike) return false;
            return a.relations.OpinionOf(b) >= 40 && b.relations.OpinionOf(a) >= 40;
        }

        /// <summary>How strongly they love each other, 0..1.</summary>
        public static float Depth(Pawn a, Pawn b)
        {
            if (!a.RaceProps.Humanlike || !b.RaceProps.Humanlike) return 0.8f;
            float low = Mathf.Min(a.relations.OpinionOf(b), b.relations.OpinionOf(a));
            bool lovers = a.relations.DirectRelationExists(PawnRelationDefOf.Lover, b) || a.relations.DirectRelationExists(PawnRelationDefOf.Spouse, b) || a.relations.DirectRelationExists(PawnRelationDefOf.Fiance, b);
            return Mathf.Clamp01((low - 20f) / 80f + (lovers ? 0.3f : 0f));
        }

        /// <summary>Self-love and the conviction that what they do is right: read from their mood.</summary>
        public static float Conviction(Pawn p) => p?.needs?.mood?.CurLevel ?? 0.5f;

        public static List<Hediff_SoulBond> BondsOf(Pawn caster)
        {
            var list = new List<Hediff_SoulBond>();
            foreach (Pawn p in PawnCache.MapsAndCaravans)
                if (p.health?.hediffSet?.GetFirstHediff<Hediff_SoulBond>() is Hediff_SoulBond b && b.caster == caster) list.Add(b);
            return list;
        }

        /// <summary>Keep a pawn's technique in step with their trait: the abilities, and the self-love that powers them.</summary>
        public static void Sync(Pawn p)
        {
            bool knows = Knows(p);
            foreach (AbilityDef a in Arts)
            {
                if (a == null || p.abilities == null) continue;
                bool has = p.abilities.GetAbility(a, true) != null;
                if (knows && !has) p.abilities.GainAbility(a);
                else if (!knows && has) p.abilities.RemoveAbility(a);
            }
            Hediff self = p.health.hediffSet.GetFirstHediffOfDef(RZ_SoulDefOf.RZ_SoulSelf);
            if (knows && self == null) p.health.AddHediff(RZ_SoulDefOf.RZ_SoulSelf);
            else if (!knows && self != null) p.health.RemoveHediff(self);
        }

        // ── Not dying ──

        /// <summary>
        /// A killing blow on someone the technique protects. A beloved article breaks in their place; a bonded person's
        /// share of Od heals them (once a day); the user can spend one of their bonds. True if they were saved.
        /// </summary>
        public static bool TrySave(Pawn p)
        {
            SoulMarriageComponent comp = SoulMarriageComponent.Instance;
            Thing article = comp?.ArticleOf(p);
            string how = null;
            if (article != null)
            {
                how = "RZ_SoulSavedArticle".Translate(p.Named("PAWN"), article.LabelShort);
                comp.Remove(p, article);
                if (!article.Destroyed) article.Destroy(DestroyMode.Vanish);
            }
            else if (p.health.hediffSet.GetFirstHediff<Hediff_SoulBond>() is Hediff_SoulBond bond && bond.CanSave)
            {
                bond.lastSaved = Find.TickManager.TicksGame;
                how = "RZ_SoulSavedBond".Translate(p.Named("PAWN"), bond.caster.Named("CASTER"));
            }
            else if (Knows(p))
            {
                Hediff_SoulBond spent = BondsOf(p).RandomElementWithFallback();
                if (spent == null) return false;
                how = "RZ_SoulSavedSacrifice".Translate(p.Named("PAWN"), spent.pawn.Named("OTHER"));
                spent.pawn.health.RemoveHediff(spent);
            }
            if (how == null) return false;
            Revive(p);
            if (p.health.ShouldBeDead()) return false;   // something the technique can't mend; let it be
            if (p.Spawned)
            {
                MoteMaker.ThrowText(p.DrawPos, p.Map, "RZ_SoulSaved".Translate(), new Color(1f, 0.6f, 0.45f), 3f);
                if (FxManager.On) FxManager.Add(p.Map, new FxBurst { at = FxAnchor.Of(p), col = new Color(1f, 0.55f, 0.4f), radius = 1.2f, sparks = 20 });
            }
            if (PawnUtility.ShouldSendNotificationAbout(p)) Messages.Message(how, p, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        /// <summary>Mend what was about to kill them: vital parts back, every wound closed, blood steadied.</summary>
        public static void Revive(Pawn p)
        {
            HediffSet set = p.health.hediffSet;
            foreach (Hediff_MissingPart m in set.hediffs.OfType<Hediff_MissingPart>().ToList())
            {
                BodyPartRecord part = m.Part;
                if (part == null || set.PartIsMissing(part.parent ?? part)) continue;
                bool vital = part == p.RaceProps.body.corePart || part.def.tags.Any(t => t == BodyPartTagDefOf.BloodPumpingSource || t == BodyPartTagDefOf.BreathingSource
                             || t == BodyPartTagDefOf.ConsciousnessSource || t == BodyPartTagDefOf.BreathingPathway || t == BodyPartTagDefOf.EatingSource)
                             || part.def.defName == "Neck" || part.def.defName == "Head";
                if (vital) p.health.RestorePart(part);
            }
            foreach (Hediff_Injury inj in set.hediffs.OfType<Hediff_Injury>().ToList()) inj.Heal(inj.Severity);
            Hediff blood = set.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
            if (blood != null) blood.Severity = Mathf.Min(blood.Severity, 0.2f);
        }

        // ── The environment ──

        public static bool Owns(Pawn caster, Thing t) => t != null && !t.Destroyed && (t.Faction == caster.Faction || SoulMarriageComponent.Instance?.IsArticle(caster, t) == true);
    }

    /// <summary>A share of someone's Od, given in love. Strength, swift healing, and a painless flame in the eyes.</summary>
    public class Hediff_SoulBond : HediffWithComps
    {
        public Pawn caster;
        public int lastSaved = -GenDate.TicksPerDay;
        private int coldTicks;

        public bool CanSave => caster != null && !caster.Dead && Find.TickManager.TicksGame - lastSaved >= GenDate.TicksPerDay;

        public override string LabelInBrackets => caster?.LabelShort;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            Refresh();
        }

        private void Refresh()
        {
            if (caster == null) return;
            Severity = Mathf.Clamp(0.25f + 0.6f * SoulMarriage.Depth(pawn, caster) * Mathf.Lerp(0.5f, 1.2f, SoulMarriage.Conviction(caster)), 0.05f, 1f);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            if (caster == null || caster.Destroyed || caster.Dead) { pawn.health.RemoveHediff(this); return; }
            // Love has to go both ways, and keep going.
            if (!SoulMarriage.Loves(pawn, caster)) { if ((coldTicks += 250) > GenDate.TicksPerDay) { pawn.health.RemoveHediff(this); return; } }
            else coldTicks = 0;
            Refresh();
            // Heals in moments: every wound closes fast.
            float left = 3f * Severity;
            foreach (Hediff_Injury inj in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).OrderByDescending(h => h.Severity).ToList())
            {
                if (left <= 0f) break;
                float amt = Mathf.Min(left, inj.Severity);
                inj.Heal(amt);
                left -= amt;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref lastSaved, "lastSaved", -GenDate.TicksPerDay);
            Scribe_Values.Look(ref coldTicks, "coldTicks");
        }
    }

    /// <summary>The user's own power under the technique: it rises with self-love and conviction, and collapses with doubt.</summary>
    public class Hediff_SoulSelf : HediffWithComps
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta)) Severity = Mathf.Clamp(SoulMarriage.Conviction(pawn), 0.01f, 1f);
        }
    }

    // ───────────────────────── Abilities ─────────────────────────

    public class CompProperties_SoulArt : CompProperties_AbilityEffect
    {
        public string art;   // Marry, Article, Detonate, Reshape
        public CompProperties_SoulArt() => compClass = typeof(CompAbilityEffect_SoulArt);
    }

    public class CompAbilityEffect_SoulArt : CompAbilityEffect
    {
        public new CompProperties_SoulArt Props => (CompProperties_SoulArt)props;
        private Pawn Caster => parent.pawn;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            string why = null;
            switch (Props.art)
            {
                case "Marry":
                {
                    Pawn t = target.Pawn;
                    if (t == null || t == Caster || t.Dead) why = "RZ_InvalidTarget".Translate();
                    else if (!(t.health.hediffSet.GetFirstHediff<Hediff_SoulBond>() is Hediff_SoulBond b && b.caster == Caster))
                    {
                        if (!SoulMarriage.Loves(Caster, t)) why = "RZ_SoulNeedsLove".Translate(t.Named("PAWN"));
                        else if (t.health.hediffSet.GetFirstHediff<Hediff_SoulBond>() != null) why = "RZ_SoulAlreadyBound".Translate(t.Named("PAWN"));
                        else if (SoulMarriage.BondsOf(Caster).Count >= SoulMarriage.MaxBonds) why = "RZ_SoulTooMany".Translate(SoulMarriage.MaxBonds);
                    }
                    break;
                }
                case "Detonate":
                case "Reshape":
                {
                    Thing t = target.Thing;
                    if (t == null || t is Pawn || !SoulMarriage.Owns(Caster, t) || (Props.art == "Reshape" && !(t is Building)))
                        why = "RZ_SoulNotYours".Translate();
                    break;
                }
            }
            if (why != null)
            {
                if (throwMessages) Messages.Message(why, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            switch (Props.art)
            {
                case "Marry": Marry(target.Pawn); break;
                case "Article": ChooseArticle(); break;
                case "Detonate": Detonate(target.Thing); break;
                case "Reshape": Reshape(target.Thing); break;
            }
        }

        private void Marry(Pawn t)
        {
            if (t.health.hediffSet.GetFirstHediff<Hediff_SoulBond>() is Hediff_SoulBond old && old.caster == Caster)
            {
                t.health.RemoveHediff(old);
                Messages.Message("RZ_SoulReleased2".Translate(Caster.Named("PAWN"), t.Named("OTHER")), t, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            var h = (Hediff_SoulBond)HediffMaker.MakeHediff(RZ_SoulDefOf.RZ_SoulBond, t);
            h.caster = Caster;
            t.health.AddHediff(h);
            if (FxManager.On && t.Spawned) FxManager.Add(t.Map, new FxBeam { from = FxAnchor.Of(Caster), to = FxAnchor.Of(t), col = new Color(1f, 0.55f, 0.4f), width = 0.15f, life = 1.2f, chain = true, impact = false });
            Messages.Message("RZ_SoulBound".Translate(Caster.Named("PAWN"), t.Named("OTHER")), t, MessageTypeDefOf.PositiveEvent, false);
        }

        private void ChooseArticle()
        {
            SoulMarriageComponent comp = SoulMarriageComponent.Instance;
            if (comp == null) return;
            var things = new List<Thing>();
            if (Caster.apparel != null) things.AddRange(Caster.apparel.WornApparel);
            if (Caster.equipment?.Primary != null) things.Add(Caster.equipment.Primary);
            if (Caster.inventory != null) things.AddRange(Caster.inventory.innerContainer);
            var opts = things.Where(t => !comp.IsArticle(Caster, t)).Select(t => new FloatMenuOption(t.LabelCap, () =>
            {
                if (comp.CountOf(Caster) >= SoulMarriage.MaxArticles) { Messages.Message("RZ_SoulTooManyArticles".Translate(SoulMarriage.MaxArticles), MessageTypeDefOf.RejectInput, false); return; }
                comp.Add(Caster, t);
                Messages.Message("RZ_SoulArticle".Translate(Caster.Named("PAWN"), t.LabelShort), Caster, MessageTypeDefOf.PositiveEvent, false);
            })).ToList();
            if (opts.Count == 0) { Messages.Message("RZ_SoulNoArticles".Translate(), MessageTypeDefOf.RejectInput, false); return; }
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        /// <summary>Anything under the technique can be made to explode. It doesn't survive it.</summary>
        private void Detonate(Thing t)
        {
            Map map = t.MapHeld;
            if (map == null) return;
            IntVec3 at = t.PositionHeld;
            float size = t.def.size.x * t.def.size.z;
            float r = Mathf.Min(6.9f, 2.4f + Mathf.Sqrt(size) * 0.9f);
            SoulMarriageComponent.Instance?.Remove(Caster, t);
            if (!t.Destroyed) t.Destroy(DestroyMode.Vanish);
            GenExplosion.DoExplosion(at, map, r, DamageDefOf.Bomb, Caster, Mathf.RoundToInt(30 + 8 * Mathf.Sqrt(size)));
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = at.ToVector3Shifted(), col = new Color(1f, 0.5f, 0.35f), radius = r * 0.6f, sparks = 24 });
        }

        /// <summary>Bend a building of your own to your will: it tears itself apart and hurls itself at the enemy.</summary>
        private void Reshape(Thing t)
        {
            Map map = t.Map;
            if (map == null) return;
            Vector3 from = t.DrawPos;
            IntVec3 at = t.Position;
            List<Pawn> foes = GenRadial.RadialDistinctThingsAround(at, map, 14.9f, true).OfType<Pawn>()
                .Where(p => !p.Dead && p.HostileTo(Caster)).OrderBy(p => p.Position.DistanceToSquared(at)).Take(4).ToList();
            t.Destroy(DestroyMode.KillFinalize);
            foreach (Pawn p in foes)
            {
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 22f, 0.4f, -1f, Caster));
                if (!p.Dead) p.stances?.stunner?.StunFor(120, Caster, true, true, false);
                if (FxManager.On) FxManager.Add(map, new FxBeam { from = (FxAnchor)from, to = FxAnchor.Of(p), col = new Color(0.75f, 0.55f, 0.4f), width = 0.35f, life = 0.35f, impact = true });
            }
            if (FxManager.On) FxManager.Add(map, new FxBurst { at = from, col = new Color(1f, 0.6f, 0.4f), radius = 1.2f, smoke = new Color(0.4f, 0.32f, 0.25f, 0.7f) });
            FxManager.Shake(1.2f);
        }

        public override string ExtraTooltipPart()
        {
            switch (Props.art)
            {
                case "Marry": return "RZ_SoulBondsNow".Translate(SoulMarriage.BondsOf(Caster).Count, SoulMarriage.MaxBonds);
                case "Article": return "RZ_SoulArticlesNow".Translate(SoulMarriageComponent.Instance?.CountOf(Caster) ?? 0, SoulMarriage.MaxArticles);
                default: return null;
            }
        }
    }

    // ───────────────────────── Beloved articles ─────────────────────────

    public class SoulMarriageComponent : GameComponent
    {
        private class Entry : IExposable
        {
            public Pawn owner;
            public Thing thing;
            public void ExposeData()
            {
                Scribe_References.Look(ref owner, "owner");
                Scribe_References.Look(ref thing, "thing");
            }
        }

        public static SoulMarriageComponent Instance => Current.Game?.GetComponent<SoulMarriageComponent>();
        private List<Entry> entries = new List<Entry>();

        public SoulMarriageComponent(Game game) { }

        private void Clean() => entries.RemoveAll(e => e.owner == null || e.thing == null || e.thing.Destroyed || e.owner.Destroyed);

        public bool IsArticle(Pawn owner, Thing t) => entries.Any(e => e.owner == owner && e.thing == t);
        public int CountOf(Pawn owner) { Clean(); return entries.Count(e => e.owner == owner); }
        public void Add(Pawn owner, Thing t) { if (!IsArticle(owner, t)) entries.Add(new Entry { owner = owner, thing = t }); }
        public void Remove(Pawn owner, Thing t) => entries.RemoveAll(e => e.owner == owner && e.thing == t);
        public Thing ArticleOf(Pawn owner) { Clean(); return entries.FirstOrDefault(e => e.owner == owner)?.thing; }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref entries, "articles", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { entries ??= new List<Entry>(); Clean(); }
        }
    }

    /// <summary>The technique turns a killing blow aside (a beloved article breaks, or a share of Od heals them).</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill_SoulMarriage
    {
        [HarmonyPriority(Priority.High)]
        public static bool Prefix(Pawn __instance, DamageInfo? dinfo, Hediff exactCulprit)
        {
            if (__instance == null || __instance.Dead || __instance.health?.hediffSet == null) return true;
            // Inside a yin seal, nobody dies.
            if (SpiritKnight.Sealed(__instance)) return false;
            // A clone doesn't die: it comes apart.
            if (Undead.InterceptDeath(__instance)) return false;
            // The Bowel Hunter's stock of lives.
            if ((dinfo.HasValue || exactCulprit != null) && Arc4.TryRegenerate(__instance)) return false;
            if (Halibel.IsClone(__instance)) { Pawn k = __instance; WitchFactorComponent.Instance?.Defer(() => Halibel.Vanish(k)); return false; }
            // Inside Al's Domain, death resets time for him: any death with a cause (a blow, a wound, an illness, a failing
            // heart). Only a bare forced kill, with no cause at all, gets through.
            if (dinfo.HasValue || exactCulprit != null)
            {
                try { if (DomainAuthority.TryRewind(__instance)) return false; }
                catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Domain rewind failed: {e}", 0x52AB1); }
            }
            // Already dying inside the Domain, with the reset a tick away: the health system's own re-checks don't get to finish him.
            else if (DomainAuthority.Of(__instance)?.rewindPending == true) return false;
            if (!(dinfo.HasValue || exactCulprit is Hediff_Injury || exactCulprit?.def == HediffDefOf.BloodLoss)) return true;
            bool candidate = SoulMarriage.Knows(__instance) || __instance.health.hediffSet.HasHediff(RZ_SoulDefOf.RZ_SoulBond);
            if (!candidate) return true;
            try { return !SoulMarriage.TrySave(__instance); }
            catch (System.Exception e) { Log.ErrorOnce($"[Re:Zero] Soul Marriage save failed: {e}", 0x52AA0); return true; }
        }
    }

    public static class SoulMarriageFx
    {
        /// <summary>The proof of the technique: a painless flame burning in the eyes.</summary>
        public static void Ambient(FxDraw d, Pawn p, float clock)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(RZ_SoulDefOf.RZ_SoulBond) ?? p.health.hediffSet.GetFirstHediffOfDef(RZ_SoulDefOf.RZ_SoulSelf);
            if (h == null || h.Severity < 0.45f || !p.RaceProps.Humanlike || p.Rotation == Rot4.North) return;
            Vector3 head = p.DrawPos + Vector3.forward * 0.3f;
            Vector3[] eyes = p.Rotation == Rot4.South ? new[] { head + Vector3.right * 0.075f, head - Vector3.right * 0.075f }
                           : new[] { head + Vector3.right * (p.Rotation == Rot4.East ? 0.1f : -0.1f) };
            float a = Mathf.Clamp01((h.Severity - 0.45f) * 3f);
            for (int i = 0; i < eyes.Length; i++)
                for (int k = 0; k < 3; k++)
                {
                    float ph = Mathf.Repeat(clock * 2.4f + k / 3f + i * 0.17f, 1f);
                    Vector3 at = eyes[i] + Vector3.forward * ph * 0.14f + Vector3.right * FxMath.Noise(clock * 7f + k, p.thingIDNumber + i) * 0.02f;
                    d.Sprite(FxMats.PuffGlow, FxMath.A(Color.Lerp(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.35f, 0.25f), ph), a * (1f - ph)), at, 0.1f * (1f - ph * 0.5f), clock * 300f, 0.004f);
                }
        }
    }
}
