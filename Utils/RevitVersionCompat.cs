using System;
using Autodesk.Revit.DB;

namespace SharedParamInjector.Utils
{
    /// <summary>
    /// Abstração de compatibilidade entre Revit 2023 e Revit 2024+
    /// Encapsula diferenças de API entre versões.
    /// 
    /// Compilar com: -p:DefineConstants="REVIT_2023" ou "REVIT_2024"
    /// </summary>
    public static class RevitVersionCompat
    {
        /// <summary>
        /// Obtém o label localizado de um grupo de parâmetro.
        /// Revit 2023: usa BuiltInParameterGroup
        /// Revit 2024+: usa ForgeTypeId
        /// </summary>
        public static string GetGroupLabel(Definition def)
        {
            try
            {
#if REVIT_2023
                return LabelUtils.GetLabelForGroup((BuiltInParameterGroup)def.ParameterGroup);
#else
                return LabelUtils.GetLabelForGroup(def.GetGroupTypeId());
#endif
            }
            catch
            {
                return "Dados";
            }
        }

        /// <summary>
        /// Obtém a especificação/tipo de dados de um parâmetro.
        /// Revit 2023: retorna ParameterType (enum)
        /// Revit 2024+: retorna ForgeTypeId
        /// </summary>
        public static object GetParameterSpec(Definition def)
        {
#if REVIT_2023
            return def.ParameterType;
#else
            return def.GetDataType();
#endif
        }

        /// <summary>
        /// Resolve um ForgeTypeId (ou ElementId em 2023) para um GroupTypeId.
        /// Revit 2023: usa BuiltInParameterGroup enum
        /// Revit 2024+: usa GroupTypeId (que é ForgeTypeId)
        /// </summary>
        public static object ResolveGroupId(string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName))
            {
#if REVIT_2023
                return new ElementId(BuiltInParameterGroup.PG_DATA);
#else
                return GroupTypeId.Data;
#endif
            }

            string g = groupName.Trim().ToLowerInvariant();

#if REVIT_2023
            if (g.Contains("identidade")) return new ElementId(BuiltInParameterGroup.PG_IDENTITY_DATA);
            if (g.Contains("constru")) return new ElementId(BuiltInParameterGroup.PG_CONSTRUCTION);
            if (g.Contains("texto")) return new ElementId(BuiltInParameterGroup.PG_TEXT);
            if (g.Contains("dimens") || g.Contains("restri")) return new ElementId(BuiltInParameterGroup.PG_CONSTRAINTS);
            if (g.Contains("material")) return new ElementId(BuiltInParameterGroup.PG_MATERIALS);
            if (g.Contains("gráf") || g.Contains("graf")) return new ElementId(BuiltInParameterGroup.PG_GRAPHICS);

            return new ElementId(BuiltInParameterGroup.PG_DATA);
#else
            if (g.Contains("identidade")) return GroupTypeId.IdentityData;
            if (g.Contains("constru")) return GroupTypeId.Construction;
            if (g.Contains("texto")) return GroupTypeId.Text;
            if (g.Contains("dimens") || g.Contains("restri")) return GroupTypeId.Constraints;
            if (g.Contains("material")) return GroupTypeId.Materials;
            if (g.Contains("gráf") || g.Contains("graf")) return GroupTypeId.Graphics;

            return GroupTypeId.Data;
#endif
        }

        /// <summary>
        /// Obtém a UnitTypeId (ou DisplayUnitType em 2023) para conversão de unidades.
        /// </summary>
        public static object GetUnitTypeForSpec(Document doc, object spec)
        {
            try
            {
                var units = doc.GetUnits();

#if REVIT_2023
                if (spec is ParameterType paramType)
                {
                    return units.GetFormatOptions(paramType).GetDisplayUnitType();
                }
#else
                if (spec is ForgeTypeId forgeId)
                {
                    return units.GetFormatOptions(forgeId).GetUnitTypeId();
                }
#endif
            }
            catch { }

            return null;
        }

        /// <summary>
        /// Converte de valor interno (Revit) para valor de exibição (unidade local).
        /// </summary>
        public static double ConvertFromInternalUnits(double internalVal, object unitType)
        {
#if REVIT_2023
            if (unitType is DisplayUnitType displayUnit)
                return UnitUtils.ConvertFromInternalUnits(internalVal, displayUnit);
#else
            if (unitType is ForgeTypeId forgeUnit)
                return UnitUtils.ConvertFromInternalUnits(internalVal, forgeUnit);
#endif
            return internalVal;
        }

        /// <summary>
        /// Converte de valor de exibição (unidade local) para valor interno (Revit).
        /// </summary>
        public static double ConvertToInternalUnits(double displayVal, object unitType)
        {
#if REVIT_2023
            if (unitType is DisplayUnitType displayUnit)
                return UnitUtils.ConvertToInternalUnits(displayVal, displayUnit);
#else
            if (unitType is ForgeTypeId forgeUnit)
                return UnitUtils.ConvertToInternalUnits(displayVal, forgeUnit);
#endif
            return displayVal;
        }
    }
}
