using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SharedParamInjector.UI;
using SWF = System.Windows.Forms;

namespace SharedParamInjector.Commands
{
    /// <summary>
    /// Exporta pranchas selecionadas para PDF ou DWG usando a Revit API.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class ExportSheetsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            Document doc = commandData.Application.ActiveUIDocument.Document;

            try
            {
                using var dlg = new ExportSheetsDialog(doc);
                if (dlg.ShowDialog() != SWF.DialogResult.OK)
                    return Result.Cancelled;

                string          outputDir = dlg.OutputDirectory;
                ExportFormat    format    = dlg.SelectedFormat;
                List<ViewSheet> sheets    = dlg.SelectedSheets;

                int    exported = 0;
                var    errors   = new List<string>();

                foreach (ViewSheet sheet in sheets)
                {
                    try
                    {
                        if (format == ExportFormat.PDF)
                            ExportToPdf(doc, sheet, outputDir);
                        else
                            ExportToDwg(doc, sheet, outputDir);

                        exported++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{sheet.SheetNumber} – {sheet.Name}: {ex.Message}");
                    }
                }

                // ?? relatório final ????????????????????????????????????????????
                string formatName = format == ExportFormat.PDF ? "PDF" : "DWG";
                string summary    = $"{exported} prancha(s) exportada(s) como {formatName}.\n\nPasta: {outputDir}";

                if (errors.Count > 0)
                    summary += $"\n\n? Falhas ({errors.Count}):\n" + string.Join("\n", errors);

                TaskDialog.Show("Exportar Pranchas", summary);

                return errors.Count == 0 ? Result.Succeeded : Result.Failed;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }

        // ?? PDF ????????????????????????????????????????????????????????????????
        private static void ExportToPdf(Document doc, ViewSheet sheet, string outputDir)
        {
            var viewIds = new List<ElementId> { sheet.Id };

            var options = new PDFExportOptions
            {
                FileName           = SanitizeFileName($"{sheet.SheetNumber}_{sheet.Name}"),
                Combine            = false,
                PaperFormat        = ExportPaperFormat.Default,
                ZoomType           = ZoomType.Zoom,
                ZoomPercentage     = 100,
                ExportQuality      = PDFExportQualityType.DPI300,
                ColorDepth         = ColorDepthType.Color,
                RasterQuality      = RasterQualityType.High,
                HideScopeBoxes     = true,
                HideReferencePlane = true,
                HideCropBoundaries = true,
                HideUnreferencedViewTags = true,
            };

            doc.Export(outputDir, viewIds, options);
        }

        // ?? DWG ????????????????????????????????????????????????????????????????
        private static void ExportToDwg(Document doc, ViewSheet sheet, string outputDir)
        {
            var viewIds = new List<ElementId> { sheet.Id };

            var options = new DWGExportOptions
            {
                FileVersion       = ACADVersion.Default,
                ExportingAreas    = false,
                MergedViews       = true,
                SharedCoords      = false,
            };

            string fileName = SanitizeFileName($"{sheet.SheetNumber}_{sheet.Name}");
            doc.Export(outputDir, fileName, viewIds, options);
        }

        // ?? utilidade ??????????????????????????????????????????????????????????
        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
