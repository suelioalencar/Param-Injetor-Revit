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
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class ExportSheetsCommand : IExternalCommand
    {
        // Persists overwrite decision across sheets in one run
        private static bool _overwriteAll = false;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            _overwriteAll = false;

            Document doc = commandData.Application.ActiveUIDocument.Document;

            try
            {
                using var dlg = new ExportSheetsDialog(doc);
                if (dlg.ShowDialog() != SWF.DialogResult.OK)
                    return Result.Cancelled;

                string baseOutputDir  = dlg.OutputDirectory;
                bool   exportPdf      = dlg.ExportPdf;
                bool   exportDwg      = dlg.ExportDwg;
                bool   separateFolders = dlg.SeparateFolders;
                List<ViewSheet> sheets = dlg.SelectedSheets;
                var pdf     = dlg.PdfSettings;
                var dwg     = dlg.DwgSettings;
                var naming  = dlg.NamingSettings;

                // Persist last used folder
                ExportSheetsDialog.SaveLastOutputDir(baseOutputDir);

                string pdfDir = separateFolders
                    ? EnsureDir(Path.Combine(baseOutputDir, "PDF"))
                    : baseOutputDir;

                string dwgDir = separateFolders
                    ? EnsureDir(Path.Combine(baseOutputDir, "DWG"))
                    : baseOutputDir;

                int  exportedPdf = 0;
                int  exportedDwg = 0;
                var  errors      = new List<string>();

                foreach (ViewSheet sheet in sheets)
                {
                    try
                    {
                        string fileName = SanitizeFileName(naming.BuildName(sheet));
                        if (string.IsNullOrWhiteSpace(fileName))
                            fileName = SanitizeFileName($"{sheet.SheetNumber}-{sheet.Name}");

                        if (exportPdf)
                        {
                            ExportToPdf(doc, sheet, pdfDir, fileName, pdf);
                            exportedPdf++;
                        }

                        if (exportDwg)
                        {
                            ExportToDwg(doc, sheet, dwgDir, fileName, dwg);
                            exportedDwg++;
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{sheet.SheetNumber} – {sheet.Name}: {ex.Message}");
                    }
                }

                string formatName = exportPdf && exportDwg ? "PDF e DWG" : exportPdf ? "PDF" : "DWG";
                string summary =
                    $"Formato(s): {formatName}\n" +
                    $"PDF: {exportedPdf} arquivo(s)\n" +
                    $"DWG: {exportedDwg} arquivo(s)\n\n" +
                    $"Pasta: {baseOutputDir}";

                if (errors.Count > 0)
                    summary += $"\n\nFalhas ({errors.Count}):\n" + string.Join("\n", errors);

                TaskDialog.Show("Exportar Pranchas", summary);
                return errors.Count == 0 ? Result.Succeeded : Result.Failed;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }

        // ─── PDF ──────────────────────────────────────────────────────────────
        private static void ExportToPdf(Document doc, ViewSheet sheet, string outputDir,
                                        string fileName, PdfExportSettings s)
        {
            var viewIds = new List<ElementId> { sheet.Id };

            string tempDir = Path.Combine(
                Path.GetTempPath(),
                "SLTools_pdf_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempDir);

            try
            {
                var options = new PDFExportOptions
                {
                    FileName        = fileName,
                    Combine         = false,
                    PaperFormat     = s.PaperFormat,
                    ZoomType        = s.ZoomType,
                    ZoomPercentage  = s.ZoomPercentage,
                    ExportQuality   = s.ExportQuality,
                    ColorDepth      = s.ColorDepth,
                    RasterQuality   = s.RasterQuality,
                    HideScopeBoxes  = s.HideScopeBoxes,
                    HideReferencePlane         = s.HideReferencePlane,
                    HideCropBoundaries         = s.HideCropBoundaries,
                    HideUnreferencedViewTags   = s.HideUnreferencedViewTags
                };

                doc.Export(tempDir, viewIds, options);

                FileInfo generated = null;
                for (int i = 0; i < 40; i++)
                {
                    generated = new DirectoryInfo(tempDir)
                        .GetFiles("*.pdf")
                        .OrderByDescending(f => f.LastWriteTimeUtc)
                        .FirstOrDefault();
                    if (generated != null) break;
                    System.Threading.Thread.Sleep(100);
                }

                if (generated == null)
                    throw new InvalidOperationException("Revit não gerou o arquivo PDF.");

                string destination = Path.Combine(outputDir, fileName + ".pdf");

                if (File.Exists(destination) && !_overwriteAll)
                {
                    var result = OverwriteDialog(fileName + ".pdf");
                    if (result == OverwriteChoice.Skip)      return;
                    if (result == OverwriteChoice.OverwriteAll) _overwriteAll = true;
                    // OverwriteOne or OverwriteAll → proceed
                }

                if (File.Exists(destination))
                    File.Delete(destination);

                File.Move(generated.FullName, destination);
            }
            finally
            {
                try { Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }

        // ─── DWG ──────────────────────────────────────────────────────────────
        private static void ExportToDwg(Document doc, ViewSheet sheet, string outputDir,
                                        string fileName, DwgExportSettings s)
        {
            var viewIds = new List<ElementId> { sheet.Id };

            DWGExportOptions options = !string.IsNullOrWhiteSpace(s.SetupName)
                ? DWGExportOptions.GetPredefinedOptions(doc, s.SetupName)
                : new DWGExportOptions();

            options.FileVersion    = s.FileVersion;
            options.ExportingAreas = s.ExportingAreas;
            options.MergedViews    = s.MergedViews;
            options.SharedCoords   = s.SharedCoords;

            doc.Export(outputDir, fileName, viewIds, options);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────
        private enum OverwriteChoice { OverwriteOne, OverwriteAll, Skip }

        private static OverwriteChoice OverwriteDialog(string displayName)
        {
            using var frm = new SWF.Form
            {
                Text            = "Arquivo existente",
                Size            = new System.Drawing.Size(420, 180),
                StartPosition   = SWF.FormStartPosition.CenterScreen,
                FormBorderStyle = SWF.FormBorderStyle.FixedDialog,
                MaximizeBox     = false, MinimizeBox = false
            };

            var lbl = new SWF.Label
            {
                Text     = $"O arquivo já existe:\n{displayName}\n\nDeseja substituir?",
                Location = new System.Drawing.Point(12, 12),
                Size     = new System.Drawing.Size(390, 60),
                AutoSize = false
            };

            var btnYes = new SWF.Button
            {
                Text     = "Substituir",
                Location = new System.Drawing.Point(12, 100),
                Size     = new System.Drawing.Size(110, 30)
            };
            var btnAll = new SWF.Button
            {
                Text     = "Substituir tudo",
                Location = new System.Drawing.Point(135, 100),
                Size     = new System.Drawing.Size(120, 30)
            };
            var btnNo = new SWF.Button
            {
                Text     = "Pular",
                Location = new System.Drawing.Point(270, 100),
                Size     = new System.Drawing.Size(80, 30)
            };

            var result = OverwriteChoice.Skip;
            btnYes.Click += (s, e) => { result = OverwriteChoice.OverwriteOne; frm.Close(); };
            btnAll.Click += (s, e) => { result = OverwriteChoice.OverwriteAll; frm.Close(); };
            btnNo.Click  += (s, e) => { result = OverwriteChoice.Skip;         frm.Close(); };

            frm.Controls.AddRange(new SWF.Control[] { lbl, btnYes, btnAll, btnNo });
            frm.ShowDialog();
            return result;
        }

        private static string EnsureDir(string path)
        {
            Directory.CreateDirectory(path);
            return path;
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
