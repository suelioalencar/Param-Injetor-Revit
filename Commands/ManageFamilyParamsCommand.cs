using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using SharedParamInjector.UI;
using SharedParamInjector.Utils;

namespace SharedParamInjector.Commands
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class ManageFamilyParamsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIDocument uiDoc = commandData.Application.ActiveUIDocument;
            Document doc = uiDoc.Document;

            try
            {
                // Seleciona instância de família
                FamilyInstance instance = null;
                var selectedIds = uiDoc.Selection.GetElementIds();
                if (selectedIds.Count == 1)
                    instance = doc.GetElement(selectedIds.First()) as FamilyInstance;

                if (instance == null)
                {
                    TaskDialog.Show("Gerenciar Parâmetros",
                        "Clique em OK e selecione uma instância de família no modelo.");
                    try
                    {
                        var pickedRef = uiDoc.Selection.PickObject(
                            ObjectType.Element, "Selecione uma instância de família");
                        instance = doc.GetElement(pickedRef) as FamilyInstance;
                    }
                    catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                    {
                        return Result.Cancelled;
                    }
                }

                if (instance == null)
                {
                    TaskDialog.Show("Erro", "O elemento selecionado não é uma instância de família.");
                    return Result.Failed;
                }

                Family family = instance.Symbol.Family;
                if (!family.IsEditable)
                {
                    TaskDialog.Show("Não suportado",
                        $"'{family.Name}' é uma System Family e não pode ser editada via API.");
                    return Result.Failed;
                }

                string familyName = family.Name;

                // carrega caminho do arquivo de shared params (opcional — habilita botões de atalho)
                string sharedParamFile = Utils.SharedParamPathHelper.LoadSavedPath();

                Document familyDoc = doc.EditFamily(family);
                if (familyDoc == null)
                {
                    TaskDialog.Show("Erro", "Não foi possível abrir o documento da família.");
                    return Result.Failed;
                }

                try
                {
                    using (var dlg = new FamilyParamManagerDialog(familyName, familyDoc, doc, sharedParamFile))
                    {
                        dlg.ShowDialog();
                    }
                }
                finally
                {
                    familyDoc.LoadFamily(doc, new FamilyLoadOptions());
                    familyDoc.Close(false);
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
                TaskDialog.Show("Erro inesperado", ex.Message + "\n\n" + ex.StackTrace);
                return Result.Failed;
            }
        }
    }
}
