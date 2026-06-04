using System;
using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using SharedParamInjector.Models;
using SharedParamInjector.UI;
using SharedParamInjector.Utils;

namespace SharedParamInjector.Commands
{
    /// <summary>
    /// Comando dedicado a associar parâmetros nativos do conector elétrico
    /// a parâmetros compartilhados, sem precisar reinjetar parâmetros.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class MapConnectorCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            UIDocument uiDoc = uiApp.ActiveUIDocument;
            Document doc = uiDoc.Document;

            try
            {
                // ?? 1. Arquivo de Shared Parameters ??
                string sharedParamFile = ConfigDialog.LoadSavedPath();
                if (string.IsNullOrEmpty(sharedParamFile) || !System.IO.File.Exists(sharedParamFile))
                {
                    using var configDlg = new ConfigDialog(sharedParamFile);
                    if (configDlg.ShowDialog() != DialogResult.OK)
                        return Result.Cancelled;
                    sharedParamFile = configDlg.FilePath;
                    ConfigDialog.SavePath(sharedParamFile);
                }

                // ?? 2. Seleciona a família ??
                Family? family = GetFamilyFromSelection(uiDoc, doc);
                if (family == null) return Result.Cancelled;

                if (!family.IsEditable)
                {
                    TaskDialog.Show("Não suportado",
                        $"'{family.Name}' é uma System Family e não pode ser editada via API.");
                    return Result.Failed;
                }

                string familyName = family.Name;

                // ?? 3. Verifica conector e lê Tipo de Sistema atual ??
                Document? familyDoc = doc.EditFamily(family);
                if (familyDoc == null)
                {
                    TaskDialog.Show("Erro", "Não foi possível abrir o documento da família.");
                    return Result.Failed;
                }

                bool hasConnector = ConnectorParamAssociator.HasElectricalConnector(familyDoc);
                ElectricalSystemType? currentSysType = ConnectorParamAssociator.ReadSystemType(familyDoc);
                familyDoc.Close(false);

                if (!hasConnector)
                {
                    TaskDialog.Show("Sem conector elétrico",
                        $"A família '{familyName}' não possui conector elétrico.\n\n" +
                        "Este comando é exclusivo para famílias elétricas com conector.");
                    return Result.Failed;
                }

                // ?? 4. Lê shared params e exibe UI de mapeamento ??
                var allParams = SharedParamFileParser.Parse(sharedParamFile);
                if (allParams.Count == 0)
                {
                    TaskDialog.Show("Arquivo vazio", "Nenhum parâmetro encontrado no arquivo de Shared Parameters.");
                    return Result.Failed;
                }

                using var dlg = new ConnectorMappingDialog(familyName, allParams, currentSysType);
                if (dlg.ShowDialog() != DialogResult.OK)
                    return Result.Cancelled;

                // ?? 5. Aplica associações ??
                Family? famForAssoc = new FilteredElementCollector(doc)
                    .OfClass(typeof(Family))
                    .Cast<Family>()
                    .FirstOrDefault(f => f.Name == familyName);

                if (famForAssoc == null)
                {
                    TaskDialog.Show("Erro", "Família não encontrada no projeto após abertura.");
                    return Result.Failed;
                }

                Document familyDocAssoc = doc.EditFamily(famForAssoc);
                string result;
                try
                {
                    result = ConnectorParamAssociator.ApplyAssociations(
                        familyDocAssoc, dlg.SelectedMappings, sharedParamFile, dlg.SelectedSystemType);
                    familyDocAssoc.LoadFamily(doc, new FamilyLoadOptions());
                }
                finally
                {
                    familyDocAssoc.Close(false);
                }

                TaskDialog.Show("Resultado — Conector Elétrico", $"Família: {familyName}\n{result}");
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("Erro inesperado", $"{ex.Message}\n\n{ex.StackTrace}");
                return Result.Failed;
            }
        }

        private static Family? GetFamilyFromSelection(UIDocument uiDoc, Document doc)
        {
            FamilyInstance? instance = null;
            var selectedIds = uiDoc.Selection.GetElementIds();
            if (selectedIds.Count == 1)
                instance = doc.GetElement(selectedIds.First()) as FamilyInstance;

            if (instance == null)
            {
                try
                {
                    TaskDialog.Show("Selecione uma família elétrica",
                        "Clique em OK e selecione uma instância de família elétrica no modelo.");
                    var pickedRef = uiDoc.Selection.PickObject(
                        ObjectType.Element,
                        new FamilyInstanceSelectionFilter(),
                        "Clique numa instância de família elétrica");
                    instance = doc.GetElement(pickedRef) as FamilyInstance;
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return null; }
            }

            return instance?.Symbol?.Family;
        }
    }
}
