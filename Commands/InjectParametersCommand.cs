using System;
using System.Collections.Generic;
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
    /// Comando principal: o usuário seleciona uma instância de família no projeto,
    /// escolhe quais Shared Parameters injetar (com Tipo ou Instância), e o plugin
    /// edita o FamilyDocument e recarrega a família no projeto.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class InjectParametersCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            UIDocument uiDoc = uiApp.ActiveUIDocument;
            Document doc = uiDoc.Document;

            try
            {
                // ── 1. Garante que temos o caminho do arquivo de Shared Parameters ──
                string sharedParamFile = ConfigDialog.LoadSavedPath();

                if (string.IsNullOrEmpty(sharedParamFile) || !System.IO.File.Exists(sharedParamFile))
                {
                    using var configDlg = new ConfigDialog(sharedParamFile);
                    if (configDlg.ShowDialog() != DialogResult.OK)
                        return Result.Cancelled;

                    sharedParamFile = configDlg.FilePath;
                    ConfigDialog.SavePath(sharedParamFile);
                }

                // ── 2. Obtém a família a partir da seleção ──
                Family? family = GetFamilyFromSelection(uiDoc, doc);
                if (family == null)
                    return Result.Cancelled;

                // Verifica se é uma System Family (não editável via API)
                if (!family.IsEditable)
                {
                    TaskDialog.Show("Não suportado",
                        $"A família '{family.Name}' é uma System Family e não pode ser editada via API.\n\n" +
                        "Este plugin funciona apenas com Component Families (.rfa).");
                    return Result.Failed;
                }

                // ── 3. Lê os parâmetros disponíveis no arquivo .txt ──
                var allParams = SharedParamFileParser.Parse(sharedParamFile);

                if (allParams.Count == 0)
                {
                    TaskDialog.Show("Arquivo vazio",
                        "Nenhum parâmetro encontrado no arquivo de Shared Parameters.");
                    return Result.Failed;
                }

                // ── 4. Exibe a UI de seleção ──
                using var selectionDlg = new ParameterSelectionDialog(family.Name, allParams);
                if (selectionDlg.ShowDialog() != DialogResult.OK)
                    return Result.Cancelled;

                var selectedParams = selectionDlg.SelectedEntries;

                // ── 5. Injeta os parâmetros ──
                // EditFamily() exige que NÃO haja transação aberta no projeto.
                // O método é chamado fora de qualquer Transaction do projeto — ok.
                string familyName = family.Name;
                string result = FamilyParamInjector.InjectParameters(
                    doc, family, selectedParams, sharedParamFile);

                // ── 6. Exibe resultado da injeção ──
                TaskDialog resultDlg = new TaskDialog("Resultado")
                {
                    MainContent = result,
                    CommonButtons = TaskDialogCommonButtons.Close
                };
                resultDlg.Show();

                // ── 7. Se a família tem conector elétrico, oferece associação ──
                // Precisamos reabrir o FamilyDocument para verificar (family foi invalidado)
                // Buscamos a família recarregada pelo nome
                Family? reloadedFamily = new FilteredElementCollector(doc)
                    .OfClass(typeof(Family))
                    .Cast<Family>()
                    .FirstOrDefault(f => f.Name == familyName);

                if (reloadedFamily != null && reloadedFamily.IsEditable)
                {
                    Document? familyDocCheck = null;
                    bool hasConnector = false;
                    ElectricalSystemType? currentSysType = null;
                    try
                    {
                        familyDocCheck = doc.EditFamily(reloadedFamily);
                        hasConnector = familyDocCheck != null &&
                                       ConnectorParamAssociator.HasElectricalConnector(familyDocCheck);
                        if (hasConnector && familyDocCheck != null)
                            currentSysType = ConnectorParamAssociator.ReadSystemType(familyDocCheck);
                    }
                    finally
                    {
                        familyDocCheck?.Close(false);
                    }

                    if (hasConnector)
                    {
                        var ask = TaskDialog.Show("Conector Elétrico Detectado",
                            "Esta família possui um conector elétrico.\n\n" +
                            "Deseja associar os parâmetros nativos do conector " +
                            "aos parâmetros compartilhados agora?",
                            TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No);

                        if (ask == TaskDialogResult.Yes)
                        {
                            using var connDlg = new ConnectorMappingDialog(familyName, allParams, currentSysType);
                            if (connDlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                            {
                                Family? famForAssoc = new FilteredElementCollector(doc)
                                    .OfClass(typeof(Family))
                                    .Cast<Family>()
                                    .FirstOrDefault(f => f.Name == familyName);

                                if (famForAssoc != null)
                                {
                                    string assocResult = ApplyConnectorAssociations(
                                        doc, famForAssoc, connDlg.SelectedMappings,
                                        sharedParamFile, connDlg.SelectedSystemType);

                                    TaskDialog.Show("Resultado — Conector Elétrico", assocResult);
                                }
                            }
                        }
                    }
                }

                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("Erro inesperado",
                    $"Ocorreu um erro:\n\n{ex.Message}\n\nDetalhes:\n{ex.StackTrace}");
                return Result.Failed;
            }
        }

        /// <summary>
        /// Abre o FamilyDocument, aplica as associações e recarrega a família.
        /// </summary>
        private static string ApplyConnectorAssociations(
            Document projectDoc,
            Family family,
            List<ConnectorMapping> mappings,
            string sharedParamsFilePath,
            Autodesk.Revit.DB.Electrical.ElectricalSystemType? newSystemType = null)
        {
            string familyName = family.Name;
            Document familyDoc = projectDoc.EditFamily(family);
            if (familyDoc == null)
                return "Não foi possível abrir o documento da família para associação.";

            string assocResult;
            try
            {
                assocResult = ConnectorParamAssociator.ApplyAssociations(
                    familyDoc, mappings, sharedParamsFilePath, newSystemType);
                familyDoc.LoadFamily(projectDoc, new FamilyLoadOptions());
            }
            finally
            {
                familyDoc.Close(false);
            }

            return $"Família: {familyName}\n" + assocResult;
        }

        /// <summary>
        /// Obtém a Family a partir da seleção atual ou pede ao usuário para clicar num elemento.
        /// </summary>
        private static Family? GetFamilyFromSelection(UIDocument uiDoc, Document doc)
        {
            // Tenta usar seleção atual primeiro
            var selectedIds = uiDoc.Selection.GetElementIds();
            FamilyInstance? instance = null;

            if (selectedIds.Count == 1)
            {
                var el = doc.GetElement(selectedIds.First());
                instance = el as FamilyInstance;
            }

            // Se não há seleção válida, pede para o usuário clicar
            if (instance == null)
            {
                try
                {
                    TaskDialog.Show("Selecione um elemento",
                        "Clique em OK e depois selecione UMA instância de família no modelo.\n\n" +
                        "Atenção: System Families (paredes, pisos, tetos) não são suportadas.");

                    var filter = new FamilyInstanceSelectionFilter();
                    var pickedRef = uiDoc.Selection.PickObject(
                        ObjectType.Element,
                        filter,
                        "Clique numa instância de família (componente)");

                    instance = doc.GetElement(pickedRef) as FamilyInstance;
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    return null;
                }
            }

            if (instance == null)
            {
                TaskDialog.Show("Seleção inválida",
                    "O elemento selecionado não é uma instância de família (FamilyInstance).\n" +
                    "Selecione um componente como mobiliário, equipamento, esquadria, etc.");
                return null;
            }

            return instance.Symbol.Family;
        }
    }

    /// <summary>
    /// Filtro de seleção: aceita apenas FamilyInstances.
    /// </summary>
    internal class FamilyInstanceSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) => elem is FamilyInstance;
        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
