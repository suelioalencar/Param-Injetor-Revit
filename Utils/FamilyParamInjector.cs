using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SharedParamInjector.Models;
using RevitApplication = Autodesk.Revit.ApplicationServices.Application;

namespace SharedParamInjector.Utils
{
    /// <summary>
    /// Responsável por abrir o FamilyDocument, adicionar os parâmetros
    /// compartilhados selecionados e recarregar a família no projeto.
    /// </summary>
    public static class FamilyParamInjector
    {
        /// <summary>
        /// Injeta parâmetros em um familyDoc já aberto, sem fechar nem recarregar.
        /// Usado quando o chamador já gerencia o ciclo de vida do familyDoc.
        /// </summary>
        public static string InjectParametersInOpenDoc(
            Document familyDoc,
            List<SharedParamEntry> selectedParams,
            string sharedParamsFilePath)
        {
            var results = new List<string>();
            int added = 0, skipped = 0, errors = 0;

            RevitApplication app = familyDoc.Application;
            string originalSharedParamsFile = app.SharedParametersFilename;
            app.SharedParametersFilename = sharedParamsFilePath;

            try
            {
                DefinitionFile defFile = app.OpenSharedParameterFile();
                if (defFile == null)
                    throw new InvalidOperationException("Não foi possível abrir o arquivo de Shared Parameters.");

                var definitionsByGuid = new Dictionary<Guid, ExternalDefinition>();
                foreach (DefinitionGroup group in defFile.Groups)
                    foreach (Definition def in group.Definitions)
                        if (def is ExternalDefinition extDef)
                            definitionsByGuid[extDef.GUID] = extDef;

                FamilyManager famMan = familyDoc.FamilyManager;
                var existingParamNames = new HashSet<string>(
                    famMan.GetParameters().Select(p => p.Definition.Name),
                    StringComparer.OrdinalIgnoreCase);

                using (var t = new Transaction(familyDoc, "Injetar Parâmetros Compartilhados"))
                {
                    t.Start();
                    foreach (var entry in selectedParams)
                    {
                        if (existingParamNames.Contains(entry.Name))
                        {
                            results.Add($"  ja existe: {entry.Name}");
                            skipped++;
                            continue;
                        }
                        if (!definitionsByGuid.TryGetValue(entry.Guid, out ExternalDefinition extDef))
                        {
                            results.Add($"  nao encontrado: {entry.Name}");
                            errors++;
                            continue;
                        }
                        try
                        {
                            famMan.AddParameter(extDef, ResolveGroupTypeId(entry.GroupName), entry.IsInstance);
                            results.Add($"  adicionado ({(entry.IsInstance ? "Instancia" : "Tipo")}): {entry.Name}");
                            added++;
                        }
                        catch (Exception ex)
                        {
                            results.Add($"  erro em '{entry.Name}': {ex.Message}");
                            errors++;
                        }
                    }
                    t.Commit();
                }
            }
            finally
            {
                app.SharedParametersFilename = originalSharedParamsFile;
            }

            return $"Adicionados: {added}  |  Ja existiam: {skipped}  |  Erros: {errors}\n\n" +
                   string.Join("\n", results);
        }

        /// <summary>
        /// Injeta os parâmetros selecionados na família e a recarrega no projeto.
        /// </summary>
        /// <param name="projectDoc">Documento do projeto aberto.</param>
        /// <param name="family">Família a ser editada.</param>
        /// <param name="selectedParams">Parâmetros escolhidos pelo usuário com suas configurações.</param>
        /// <param name="sharedParamsFilePath">Caminho para o arquivo .txt de Shared Parameters.</param>
        /// <returns>Resultado textual da operação.</returns>
        public static string InjectParameters(
            Document projectDoc,
            Family family,
            List<SharedParamEntry> selectedParams,
            string sharedParamsFilePath)
        {
            var results = new List<string>();
            int added = 0, skipped = 0, errors = 0;

            // Captura o nome antes de qualquer operação, pois o objeto Family
            // é invalidado pelo Revit após LoadFamily + Close
            string familyName = family.Name;

            // 1. Obtém o FamilyDocument (cópia independente para edição)
            Document familyDoc = projectDoc.EditFamily(family);

            if (familyDoc == null)
                throw new InvalidOperationException("Não foi possível abrir o documento da família para edição.");

            // 2. Salva e substitui o arquivo de Shared Parameters temporariamente
            RevitApplication app = familyDoc.Application;
            string originalSharedParamsFile = app.SharedParametersFilename;
            app.SharedParametersFilename = sharedParamsFilePath;

            try
            {
                DefinitionFile defFile = app.OpenSharedParameterFile();
                if (defFile == null)
                    throw new InvalidOperationException("Não foi possível abrir o arquivo de Shared Parameters.");

                // Monta dicionário de definições por GUID para lookup rápido
                var definitionsByGuid = new Dictionary<Guid, ExternalDefinition>();
                foreach (DefinitionGroup group in defFile.Groups)
                {
                    foreach (Definition def in group.Definitions)
                    {
                        if (def is ExternalDefinition extDef)
                            definitionsByGuid[extDef.GUID] = extDef;
                    }
                }

                FamilyManager famMan = familyDoc.FamilyManager;

                // Verifica quais parâmetros já existem na família (por nome)
                var existingParamNames = new HashSet<string>(
                    famMan.GetParameters().Select(p => p.Definition.Name),
                    StringComparer.OrdinalIgnoreCase);

                using (Transaction t = new Transaction(familyDoc, "Injetar Parâmetros Compartilhados"))
                {
                    t.Start();

                    foreach (var entry in selectedParams)
                    {
                        // Pula se já existe
                        if (existingParamNames.Contains(entry.Name))
                        {
                            results.Add($"  ⚠ Já existe: {entry.Name}");
                            skipped++;
                            continue;
                        }

                        if (!definitionsByGuid.TryGetValue(entry.Guid, out ExternalDefinition extDef))
                        {
                            results.Add($"  ✗ Não encontrado no arquivo: {entry.Name}");
                            errors++;
                            continue;
                        }

                        try
                        {
                            famMan.AddParameter(
                                extDef,
                                ResolveGroupTypeId(entry.GroupName),
                                entry.IsInstance);   // true = Instância, false = Tipo

                            results.Add($"  ✓ Adicionado ({(entry.IsInstance ? "Instância" : "Tipo")}): {entry.Name}");
                            added++;
                        }
                        catch (Exception ex)
                        {
                            results.Add($"  ✗ Erro em '{entry.Name}': {ex.Message}");
                            errors++;
                        }
                    }

                    t.Commit();
                }

                // 3. Recarrega a família no projeto
                familyDoc.LoadFamily(projectDoc, new FamilyLoadOptions());
            }
            finally
            {
                // Restaura o arquivo de Shared Parameters original, aconteça o que acontecer
                app.SharedParametersFilename = originalSharedParamsFile;
                familyDoc.Close(false); // fecha sem salvar (a família já foi recarregada no projeto)
            }

            var summary = $"Família: {familyName}\n" +
                          $"Adicionados: {added}  |  Já existiam: {skipped}  |  Erros: {errors}\n\n" +
                          "Detalhes:\n" +
                          string.Join("\n", results);

            return summary;
        }

        private static ForgeTypeId ResolveGroupTypeId(string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName))
                return GroupTypeId.Data;

            string g = groupName.Trim().ToLowerInvariant();
            if (g.Contains("identidade")) return GroupTypeId.IdentityData;
            if (g.Contains("constru")) return GroupTypeId.Construction;
            if (g.Contains("texto")) return GroupTypeId.Text;
            if (g.Contains("dimens")) return GroupTypeId.Constraints;
            if (g.Contains("material")) return GroupTypeId.Materials;
            if (g.Contains("gráf") || g.Contains("graf")) return GroupTypeId.Graphics;
            if (g.Contains("restri")) return GroupTypeId.Constraints;

            return GroupTypeId.Data;
        }
    }

    /// <summary>
    /// Implementação de IFamilyLoadOptions que sempre sobrescreve a família existente
    /// e mantém os valores de parâmetros existentes.
    /// </summary>
    internal class FamilyLoadOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            overwriteParameterValues = true; // sobrescreve com os novos valores
            return true;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse,
            out FamilySource source, out bool overwriteParameterValues)
        {
            source = FamilySource.Family;
            overwriteParameterValues = true;
            return true;
        }
    }
}
