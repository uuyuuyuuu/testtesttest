using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReZeroAuthorities
{
    // ───────────────────────── Strain recovery ─────────────────────────

    public class HediffCompProperties_StrainRecovery : HediffCompProperties
    {
        public float recoveryPerDay = 0.25f;
        public HediffCompProperties_StrainRecovery() => compClass = typeof(HediffComp_StrainRecovery);
    }

    public class HediffComp_StrainRecovery : HediffComp
    {
        public HediffCompProperties_StrainRecovery Props => (HediffCompProperties_StrainRecovery)props;

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            severityAdjustment -= Props.recoveryPerDay * RZMod.Settings.strainRecoveryMultiplier * delta / GenDate.TicksPerDay;
        }

        public override string CompTipStringExtra =>
            "RZ_StrainRecovers".Translate((Props.recoveryPerDay * RZMod.Settings.strainRecoveryMultiplier).ToStringPercent());
    }

    // ───────────────────────── Ability cost comp ─────────────────────────

    /// <summary>Add to any AbilityDef: &lt;li Class="ReZeroAuthorities.CompProperties_AbilityAuthorityStrain"&gt;&lt;strain&gt;0.2&lt;/strain&gt;&lt;/li&gt;</summary>
    public class CompProperties_AbilityAuthorityStrain : CompProperties_AbilityEffect
    {
        public float strain = 0.1f;
        public GeneDef variant;   // optional: whose strainGainFactor applies
        public CompProperties_AbilityAuthorityStrain() => compClass = typeof(CompAbilityEffect_AuthorityStrain);
    }

    public class CompAbilityEffect_AuthorityStrain : CompAbilityEffect
    {
        public new CompProperties_AbilityAuthorityStrain Props => (CompProperties_AbilityAuthorityStrain)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            WitchFactorUtility.AddStrain(parent.pawn, Props.strain, Props.variant);
        }

        public override string ExtraTooltipPart() => "RZ_AbilityStrainCost".Translate(Props.strain.ToStringPercent());
    }

    // ───────────────────────── Gizmo ─────────────────────────
    // Styled as a strip torn from a Witch Cult gospel: black leather binding, gilt rule, a vellum
    // page that fills with ink as strain builds, and a wax seal per sin carried.

    [StaticConstructorOnStartup]
    public class Gizmo_AuthorityStrain : Gizmo
    {
        private static readonly Color Leather = new Color(0.075f, 0.06f, 0.055f);
        private static readonly Color Gilt = new Color(0.69f, 0.56f, 0.30f);
        private static readonly Color GiltDim = new Color(0.69f, 0.56f, 0.30f, 0.35f);
        private static readonly Color Vellum = new Color(0.82f, 0.76f, 0.63f);
        private static readonly Color Ink = new Color(0.10f, 0.07f, 0.06f);
        private static readonly Color InkDanger = new Color(0.38f, 0.05f, 0.05f);
        private static readonly Texture2D SealTex = ContentFinder<Texture2D>.Get("ReZero/UI/Seal");
        private const int Ticks = 10;

        private readonly Pawn pawn;

        public Gizmo_AuthorityStrain(Pawn pawn)
        {
            this.pawn = pawn;
            Order = -90f;
        }

        public override float GetWidth(float maxWidth) => 148f;

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect r = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Widgets.DrawBoxSolid(r, Leather);
            GUI.color = Gilt;
            Widgets.DrawBox(r, 1);
            GUI.color = GiltDim;
            Widgets.DrawBox(r.ContractedBy(3f), 1);
            GUI.color = Color.white;

            float strain = WitchFactorUtility.GetStrain(pawn);
            Rect inner = r.ContractedBy(7f);

            // Header: seals, then title in gilt small caps.
            var factors = WitchFactorUtility.FactorsOf(pawn).ToList();
            float x = inner.x;
            foreach (Gene_WitchFactor f in factors)
            {
                GUI.color = f.Sin?.color ?? Color.white;
                GUI.DrawTexture(new Rect(x, inner.y + 1f, 14f, 14f), SealTex);
                x += 16f;
            }
            GUI.color = Gilt;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(x + 2f, inner.y, inner.xMax - x, 18f), "RZ_GizmoTitle".Translate().ToString().ToUpper());

            // Vellum page with ten ink tallies.
            Rect page = new Rect(inner.x, inner.y + 20f, inner.width, 18f);
            Widgets.DrawBoxSolid(page, Vellum);
            float slot = (page.width - 4f) / Ticks;
            int filled = Mathf.CeilToInt(strain * Ticks - 0.001f);
            for (int i = 0; i < Ticks; i++)
            {
                Rect t = new Rect(page.x + 2f + i * slot + 1f, page.y + 3f, slot - 2f, page.height - 6f);
                if (i < filled) Widgets.DrawBoxSolid(t, i >= 7 ? InkDanger : Ink);
                else { GUI.color = new Color(Ink.r, Ink.g, Ink.b, 0.18f); Widgets.DrawBox(t, 1); }
            }

            // Footer: percentage + current stage name.
            GUI.color = strain >= 0.75f ? new Color(0.85f, 0.35f, 0.3f) : Vellum;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(RZ_DefOf.RZ_AuthorityStrain);
            string stage = h?.CurStage?.label ?? "RZ_GizmoClear".Translate().ToString();
            Widgets.Label(new Rect(inner.x, page.yMax + 2f, inner.width, 16f), $"{strain.ToStringPercent()}  ·  {stage}");

            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            if (Mouse.IsOver(r))
            {
                Widgets.DrawHighlight(r);
                string sins = string.Join("\n", factors.Select(f => $"  • {f.Sin?.LabelCap}: {f.Ext?.authorityLabel}"));
                TooltipHandler.TipRegion(r, "RZ_GizmoTip".Translate(sins, strain.ToStringPercent()));
            }
            return new GizmoResult(GizmoState.Clear);
        }
    }
}
