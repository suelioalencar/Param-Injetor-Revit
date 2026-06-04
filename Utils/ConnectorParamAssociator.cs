using System;
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using SharedParamInjector.Models;
using RevitApplication = Autodesk.Revit.ApplicationServices.Application;

namespace SharedParamInjector.Utils
{
    public static class ConnectorParamAssociator
    {
        public static bool HasElectricalConnector(Document familyDoc)
        {
            return new FilteredElementCollector(familyDoc)
                .OfClass(typeof(ConnectorElement))
                .Any();
        }

        public static ElectricalSystemType? ReadSystemType(Document familyDoc)
        {
            var connElem = new FilteredElementCollector(familyDoc)
                .OfClass(typeof(ConnectorElement))
                .FirstOrDefault();
            if (connElem == null) return null;

            var param = connElem.get_Parameter(BuiltInParameter.RBS_ELEC_CIRCUIT_TYPE);
            if (param == null) return null;

            return (ElectricalSystemType)param.AsInteger();
        }

        public static string ApplyAssociations(
            Document familyDoc,
            List<ConnectorMapping> mappings,
            string sharedParamsFilePath,
            ElectricalSystemType? newSystemType = null)
        {
            var results = new List<string>();
            int ok = 0, skipped = 0, errors = 0;

            RevitApplication app = familyDoc.Application;
            string originalFile = app.SharedParametersFilename;
            app.SharedParametersFilename = sharedParamsFilePath;

            try
            {
                DefinitionFile defFile = app.OpenSharedParameterFile();
                if (defFile == null)
                    throw new InvalidOperationException("Não foi possível abrir o arquivo de Shared Parameters.");

                var defsByGuid = new Dictionary<Guid, ExternalDefinition>();
                foreach (DefinitionGroup g in defFile.Groups)
                    foreach (Definition d in g.Definitions)
                        if (d is ExternalDefinition ed)
                            defsByGuid[ed.GUID] = ed;

                Element connElem = new FilteredElementCollector(familyDoc)
                    .OfClass(typeof(ConnectorElement))
                    .FirstOrDefault(e => e.get_Parameter(BuiltInParameter.RBS_ELEC_VOLTAGE) != null
                                     || e.get_Parameter(BuiltInParameter.RBS_ELEC_POWER_FACTOR) != null);

                if (connElem == null)
                {
                    connElem = new FilteredElementCollector(familyDoc)
                        .OfClass(typeof(ConnectorElement))
                        .FirstOrDefault();
                }

                if (connElem == null)
                    throw new InvalidOperationException("Nenhum conector elétrico encontrado no FamilyDocument.");

                FamilyManager famMan = familyDoc.FamilyManager;

                // ?? Transaction 1: altera o Tipo de Sistema (deve ser commitada antes das associações) ??
                if (newSystemType.HasValue)
                {
                    using (var tSys = new Transaction(familyDoc, "Alterar tipo de sistema do conector"))
                    {
                        tSys.Start();
                        var sysTypeParam = connElem.get_Parameter(BuiltInParameter.RBS_ELEC_CIRCUIT_TYPE);
                        if (sysTypeParam != null && !sysTypeParam.IsReadOnly)
                        {
                            sysTypeParam.Set((int)newSystemType.Value);
                            tSys.Commit();
                            results.Add("  ? Tipo de sistema alterado para: " + newSystemType.Value);
                        }
                        else
                        {
                            tSys.RollBack();
                            results.Add("  ? Tipo de sistema não pôde ser alterado (parâmetro somente leitura).");
                        }
                    }
                }

                // ?? Transaction 2: associa os parâmetros ??
                using (var t = new Transaction(familyDoc, "Associar parâmetros do conector elétrico"))
                {
                    t.Start();

                    foreach (var mapping in mappings)
                    {
                        if (mapping.SharedParam == null) { skipped++; continue; }

                        var entry = mapping.SharedParam;

                        try
                        {
                            FamilyParameter famParam = famMan.GetParameters()
                                .FirstOrDefault(p => p.IsShared && p.GUID == entry.Guid);

                            if (famParam == null)
                            {
                                if (!defsByGuid.TryGetValue(entry.Guid, out ExternalDefinition extDef))
                                {
                                    results.Add("  ? '" + entry.Name + "': definição não encontrada no arquivo.");
                                    errors++;
                                    continue;
                                }
                                famParam = famMan.AddParameter(extDef, GroupTypeId.Data, false);
                                results.Add("  + '" + entry.Name + "' adicionado à família.");
                            }

                            Parameter nativeParam = connElem.get_Parameter(mapping.BuiltInParam);
                            if (nativeParam == null)
                            {
                                results.Add("  ? '" + mapping.NativeLabel + "': parâmetro nativo não encontrado no conector.");
                                errors++;
                                continue;
                            }

                            famMan.AssociateElementParameterToFamilyParameter(nativeParam, famParam);
                            results.Add("  ? '" + mapping.NativeLabel + "' ? '" + entry.Name + "'");
                            ok++;
                        }
                        catch (Exception ex)
                        {
                            results.Add("  ? '" + mapping.NativeLabel + "': " + ex.Message);
                            errors++;
                        }
                    }

                    t.Commit();
                }
            }
            finally
            {
                app.SharedParametersFilename = originalFile;
            }

            return "Associados: " + ok + "  |  Ignorados: " + skipped + "  |  Erros: " + errors + "\n\n" +
                   string.Join("\n", results);
        }
    }
}
