using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using SharedParamInjector.UI;

namespace SharedParamInjector.Commands
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class FlexPipeDefaultsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var doc = commandData.Application.ActiveUIDocument.Document;

            var allFlexTypes = new FilteredElementCollector(doc)
                .OfClass(typeof(FlexPipeType))
                .Cast<FlexPipeType>()
                .ToList();

            if (allFlexTypes.Count == 0)
            {
                TaskDialog.Show("Tubulação Flexível", "Não há FlexPipeType carregado no projeto.");
                return Result.Failed;
            }

            using var dlg = new FlexPipeDefaultsDialog(allFlexTypes);
            return dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK
                ? Result.Succeeded
                : Result.Cancelled;
        }
    }
}
