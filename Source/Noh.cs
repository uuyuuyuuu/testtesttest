using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // Chisha Gold's Noh. He lost his own "colour" to Arakiya, and from then on could steal someone else's: wear the
    // "mask" of them and take on their exact form, with about eighty per cent of their abilities. A mask can only be
    // torn off once; then it's dust, and the colours have to be stolen again. Through Olbart's mask he used
    // Infantilization, and sealed his targets' memories as he did it.

    [DefOf]
    public static class RZ_NohDefOf
    {
        public static TraitDef RZ_NohArt;
        public static HediffDef RZ_NohMasks;
        public static HediffDef RZ_NohWorn;
        static RZ_NohDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(RZ_NohDefOf));
    }

    /// <summary>Someone's colours: their looks, their skills, and the traits their techniques come from.</summary>
    public class NohMask : IExposable
    {
        public string name;
        public Name fullName;
        public Gender gender;
        public HairDef hair;
        public Color hairColor;
        public Color skin;
        public HeadTypeDef head;
        public BodyTypeDef body;
        public BeardDef beard;
        public Dictionary<SkillDef, int> skills = new Dictionary<SkillDef, int>();
        public List<TraitDef> traits = new List<TraitDef>();
        public List<int> degrees = new List<int>();

        /// <summary>Traits that carry a technique: Divine Protections, and this mod's arts.</summary>
        public static bool Technique(TraitDef t) => t.HasModExtension<DivineProtectionExt>() || t.defName == "RZ_Shinobi" || t.defName == "RZ_InfantilizationArt"
            || t.defName == "RZ_SoulMarriageArt" || t.defName == "RZ_IceBrandArts" || t.defName == "RZ_SpiritEater";

        public static NohMask Of(Pawn p)
        {
            var m = new NohMask { name = p.LabelShort, fullName = p.Name, gender = p.gender };
            if (p.story != null)
            {
                m.hair = p.story.hairDef; m.hairColor = p.story.HairColor; m.skin = p.story.SkinColor;
                m.head = p.story.headType; m.body = p.story.bodyType;
                foreach (Trait t in p.story.traits.allTraits.Where(t => Technique(t.def))) { m.traits.Add(t.def); m.degrees.Add(t.Degree); }
            }
            m.beard = p.style?.beardDef;
            if (p.skills != null) foreach (SkillRecord s in p.skills.skills) m.skills[s.def] = s.Level;
            return m;
        }

        /// <summary>Put these colours on someone (whose own body type and head only change if the gender matches).</summary>
        public void Apply(Pawn p)
        {
            if (p.story != null)
            {
                p.story.hairDef = hair ?? p.story.hairDef;
                p.story.HairColor = hairColor;
                p.story.skinColorOverride = skin;
                if (gender == p.gender)
                {
                    if (head != null) p.story.headType = head;
                    if (body != null) p.story.bodyType = body;
                    if (p.style != null) p.style.beardDef = beard;
                }
            }
            LustUtility.Refresh(p);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref name, "name");
            Scribe_Deep.Look(ref fullName, "fullName");
            Scribe_Values.Look(ref gender, "gender");
            Scribe_Defs.Look(ref hair, "hair");
            Scribe_Values.Look(ref hairColor, "hairColor");
            Scribe_Values.Look(ref skin, "skin");
            Scribe_Defs.Look(ref head, "head");
            Scribe_Defs.Look(ref body, "body");
            Scribe_Defs.Look(ref beard, "beard");
            Scribe_Collections.Look(ref skills, "skills", LookMode.Def, LookMode.Value);
            Scribe_Collections.Look(ref traits, "traits", LookMode.Def);
            Scribe_Collections.Look(ref degrees, "degrees", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                skills ??= new Dictionary<SkillDef, int>();
                traits ??= new List<TraitDef>();
                degrees ??= new List<int>();
            }
        }
    }

    /// <summary>The masks a Noh user has stolen, waiting to be worn.</summary>
    public class Hediff_NohMasks : HediffWithComps
    {
        public List<NohMask> masks = new List<NohMask>();
        public const int Max = 6;

        public override string LabelInBrackets => masks.Count.ToString();

        public override string TipStringExtra => base.TipStringExtra + "\n" + string.Join(", ", masks.Select(m => m.name));

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref masks, "masks", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) masks ??= new List<NohMask>();
        }
    }

    /// <summary>
    /// A mask being worn: the body has twisted itself into someone else's, with four-fifths of their skill and their
    /// techniques. Tearing it off gives back the wearer's own (empty) colours and turns the mask to dust.
    /// </summary>
    public class Hediff_NohWorn : HediffWithComps
    {
        public NohMask worn;
        public NohMask own;
        public Dictionary<SkillDef, int> ownSkills = new Dictionary<SkillDef, int>();
        public List<TraitDef> added = new List<TraitDef>();

        public override string LabelInBrackets => worn?.name;

        public void Wear(NohMask mask)
        {
            worn = mask;
            own = NohMask.Of(pawn);
            if (pawn.skills != null)
                foreach (SkillRecord s in pawn.skills.skills)
                {
                    ownSkills[s.def] = s.Level;
                    if (mask.skills.TryGetValue(s.def, out int lv)) s.Level = Mathf.Max(s.Level, Mathf.RoundToInt(lv * 0.8f));
                }
            for (int i = 0; i < mask.traits.Count; i++)
            {
                TraitDef t = mask.traits[i];
                if (t == null || pawn.story?.traits == null || pawn.story.traits.HasTrait(t)) continue;
                pawn.story.traits.GainTrait(new Trait(t, mask.degrees.Count > i ? mask.degrees[i] : 0, true), true);
                added.Add(t);
            }
            DivineProtections.EnsureExtras(pawn);
            Shinobi.Sync(pawn); SoulMarriage.Sync(pawn); IceBrand.Sync(pawn);
            mask.Apply(pawn);
            if (mask.fullName != null) pawn.Name = mask.fullName;
        }

        public void TearOff()
        {
            if (pawn.skills != null)
                foreach (SkillRecord s in pawn.skills.skills)
                    if (ownSkills.TryGetValue(s.def, out int lv)) s.Level = lv;
            foreach (TraitDef t in added)
            {
                Trait tr = pawn.story?.traits?.GetTrait(t);
                if (tr == null) continue;
                if (t.HasModExtension<DivineProtectionExt>()) DivineProtections.Remove(pawn, tr);
                else pawn.story.traits.RemoveTrait(tr);
            }
            added.Clear();
            Shinobi.Sync(pawn); SoulMarriage.Sync(pawn); IceBrand.Sync(pawn);
            own?.Apply(pawn);
            if (own?.fullName != null) pawn.Name = own.fullName;
            if (pawn.Spawned && FxManager.On) FxManager.Add(pawn.Map, new FxMist { at = pawn.DrawPos, radius = 1f, col = new Color(0.75f, 0.72f, 0.65f, 0.6f), life = 1.2f });
            pawn.health.RemoveHediff(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref worn, "worn");
            Scribe_Deep.Look(ref own, "own");
            Scribe_Collections.Look(ref ownSkills, "ownSkills", LookMode.Def, LookMode.Value);
            Scribe_Collections.Look(ref added, "added", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ownSkills ??= new Dictionary<SkillDef, int>();
                added ??= new List<TraitDef>();
            }
        }
    }

    public static class Noh
    {
        public static bool Knows(Pawn p) => RZMod.Settings.noh && RZ_NohDefOf.RZ_NohArt != null && p?.story?.traits?.HasTrait(RZ_NohDefOf.RZ_NohArt) == true;
        public static Hediff_NohWorn Worn(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_NohWorn>();
        public static Hediff_NohMasks Masks(Pawn p) => p?.health?.hediffSet?.GetFirstHediff<Hediff_NohMasks>();

        public static void Sync(Pawn p)
        {
            if (p.abilities == null) return;
            bool k = Knows(p);
            foreach (string n in new[] { "RZ_StealColors", "RZ_WearMask", "RZ_TearMask" })
            {
                AbilityDef a = DefDatabase<AbilityDef>.GetNamedSilentFail(n);
                if (a == null) continue;
                bool has = p.abilities.GetAbility(a, true) != null;
                if (k && !has) p.abilities.GainAbility(a);
                else if (!k && has) p.abilities.RemoveAbility(a);
            }
        }
    }

    public enum NohArt { Steal, Wear, Tear }

    public class CompProperties_NohArt : CompProperties_AbilityEffect
    {
        public NohArt art;
        public CompProperties_NohArt() => compClass = typeof(CompAbilityEffect_NohArt);
    }

    public class CompAbilityEffect_NohArt : CompAbilityEffect, IAIGuard
    {
        public new CompProperties_NohArt Props => (CompProperties_NohArt)props;
        public bool AISkip => true;

        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent.pawn;
            if (Props.art == NohArt.Wear && (Noh.Masks(p)?.masks.Count ?? 0) == 0) { reason = "RZ_NoMasks".Translate(); return true; }
            if (Props.art == NohArt.Wear && Noh.Worn(p) != null) { reason = "RZ_MaskAlreadyOn".Translate(); return true; }
            if (Props.art == NohArt.Tear && Noh.Worn(p) == null) { reason = "RZ_NoMaskOn".Translate(); return true; }
            if (Props.art == NohArt.Steal && (Noh.Masks(p)?.masks.Count ?? 0) >= Hediff_NohMasks.Max) { reason = "RZ_TooManyMasks".Translate(); return true; }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.art == NohArt.Steal && (target.Pawn == null || target.Pawn == parent.pawn || !target.Pawn.RaceProps.Humanlike)) return false;
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn c = parent.pawn;
            switch (Props.art)
            {
                case NohArt.Steal:
                {
                    Hediff_NohMasks h = Noh.Masks(c) ?? (Hediff_NohMasks)c.health.AddHediff(RZ_NohDefOf.RZ_NohMasks);
                    Pawn t = target.Pawn;
                    h.masks.RemoveAll(m => m.name == t.LabelShort);
                    h.masks.Add(NohMask.Of(t));
                    Messages.Message("RZ_ColorsStolen".Translate(c.Named("PAWN"), t.Named("TARGET")), c, MessageTypeDefOf.NeutralEvent, false);
                    break;
                }
                case NohArt.Wear:
                {
                    Hediff_NohMasks h = Noh.Masks(c);
                    if (h == null) return;
                    void Put(NohMask m)
                    {
                        if (Noh.Worn(c) != null) return;
                        var w = (Hediff_NohWorn)c.health.AddHediff(RZ_NohDefOf.RZ_NohWorn);
                        w.Wear(m);
                        h.masks.Remove(m);   // once worn, this mask can only come off as dust
                        if (c.Spawned && FxManager.On) FxManager.Add(c.Map, new FxBurst { at = c.DrawPos, col = new Color(0.8f, 0.75f, 0.6f), radius = 0.8f, sparks = 10, smoke = new Color(0.5f, 0.4f, 0.35f, 0.5f) });
                    }
                    if (!c.IsColonistPlayerControlled) { Put(h.masks.RandomElement()); return; }
                    Find.WindowStack.Add(new FloatMenu(h.masks.Select(m => new FloatMenuOption(m.name, () => Put(m))).ToList()));
                    break;
                }
                case NohArt.Tear:
                    Noh.Worn(c)?.TearOff();
                    break;
            }
        }
    }
}
