using RimWorld;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>Whose clothes these are, and who would feel right in them: a trait (a Divine Protection), a gene, a sin,
    /// Return by Death, or Zarestia's Light Sphere.</summary>
    public class ApparelBond : DefModExtension
    {
        public TraitDef trait;
        public GeneDef gene;
        public string sin;
        public bool rbd, sphere;

        public bool Fits(Pawn p)
        {
            if (trait != null && p.story?.traits?.HasTrait(trait) == true) return true;
            if (gene != null && p.genes?.HasActiveGene(gene) == true) return true;
            if (rbd && RBDComponent.IsHolder(p)) return true;
            if (sphere && Spirits.HoldsSphere(p)) return true;
            if (!sin.NullOrEmpty())
                foreach (Gene_WitchFactor f in WitchFactorUtility.FactorsOf(p)) if (f.Sin?.defName == sin) return true;
            return false;
        }
    }

    /// <summary>Wearing the clothes of someone you're like: Reinhard's coat on a Sword Saint, Roy's rags on a glutton.</summary>
    public class ThoughtWorker_DressedTheRole : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p.apparel == null) return false;
            var worn = p.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                ApparelBond b = worn[i].def.GetModExtension<ApparelBond>();
                if (b != null && b.Fits(p)) return true;
            }
            return false;
        }
    }
}
