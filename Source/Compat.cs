using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ReZeroAuthorities
{
    /// <summary>
    /// Combat Extended reads a hit's armour penetration as millimetres (sharp) or megapascals (blunt), straight off the
    /// DamageInfo. This mod's arts and spells are written on vanilla's 0-2 scale, which under CE would bounce off a flak
    /// vest. So when CE is loaded, this mod's own hits (its damage types, and abilities' hits with no weapon or body part
    /// behind them) are scaled up to CE's numbers. Weapons and natural attacks are left to CE.
    /// </summary>
    public static class CECompat
    {
        private static bool? active;
        public static bool Active => active ??= ModsConfig.ActiveModsInLoadOrder.Any(m =>
            m.PackageIdPlayerFacing.ToLowerInvariant().Contains("combatextended") || m.Name.Contains("Combat Extended"));

        private static readonly FieldInfo ApField = AccessTools.Field(typeof(DamageInfo), "armorPenetrationInt");

        public static void ScaleArmorPenetration(ref DamageInfo dinfo)
        {
            if (!Active || !RZMod.Settings.ceCompat || ApField == null || dinfo.Def == null) return;
            float ap = dinfo.ArmorPenetrationInt;
            if (ap <= 0f || ap > 6f) return;   // already on CE's scale
            bool ours = dinfo.Def.defName.StartsWith("RZ_");
            if (!ours)
            {
                if (!(dinfo.Instigator is Pawn by) || dinfo.Weapon != null || dinfo.WeaponBodyPartGroup != null || dinfo.WeaponLinkedHediff != null) return;
                ours = by.abilities?.abilities?.Any(a => a.def.defName.StartsWith("RZ_")) == true || by.def.defName.StartsWith("RZ_");
            }
            if (!ours) return;
            bool sharp = dinfo.Def.armorCategory == DamageArmorCategoryDefOf.Sharp;
            float scaled = sharp ? 2f + ap * RZMod.Settings.ceSharpScale : 8f + ap * RZMod.Settings.ceBluntScale;
            object boxed = dinfo;
            ApField.SetValue(boxed, scaled);
            dinfo = (DamageInfo)boxed;
        }
    }
}
