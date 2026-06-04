using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using SWF  = System.Windows.Forms;
using SD   = System.Drawing;

namespace SharedParamInjector.UI
{
    /// <summary>
    /// Diálogo para selecionar pranchas e exportar em PDF ou DWG.
    /// </summary>
    public class ExportSheetsDialog : SWF.Form
    {
        // ?? controles ??????????????????????????????????????????????????????????
        private SWF.CheckedListBox _listSheets   = null!;
        private SWF.RadioButton    _rdoPdf       = null!;
        private SWF.RadioButton    _rdoDwg       = null!;
        private SWF.TextBox        _txtOutputDir = null!;
        private SWF.Button         _btnBrowse    = null!;
        private SWF.Button         _btnSelAll    = null!;
        private SWF.Button         _btnSelNone   = null!;
        private SWF.Button         _btnExport    = null!;
        private SWF.Button         _btnCancel    = null!;
        private SWF.Label          _lblStatus    = null!;

        // ?? dados ??????????????????????????????????????????????????????????????
        private readonly Document        _doc;
        private readonly List<ViewSheet> _sheets;

        public ExportSheetsDialog(Document doc)
        {
            _doc    = doc;
            _sheets = CollectSheets(doc);
            BuildUI();
            PopulateList();
        }

        // ?? Propriedades públicas (resultado) ??????????????????????????????????
        public string          OutputDirectory { get; private set; } = string.Empty;
        public ExportFormat    SelectedFormat  { get; private set; } = ExportFormat.PDF;
        public List<ViewSheet> SelectedSheets  { get; private set; } = new List<ViewSheet>();

        // ?? coleta pranchas do documento ???????????????????????????????????????
        private static List<ViewSheet> CollectSheets(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Where(s => !s.IsPlaceholder)
                .OrderBy(s => s.SheetNumber)
                .ToList();
        }

        // ?? construção da UI ???????????????????????????????????????????????????
        private void BuildUI()
        {
            Text            = "Exportar Pranchas";
            Size            = new SD.Size(640, 560);
            MinimumSize     = new SD.Size(520, 460);
            FormBorderStyle = SWF.FormBorderStyle.Sizable;
            MaximizeBox     = false;
            StartPosition   = SWF.FormStartPosition.CenterScreen;
            Font            = new SD.Font("Segoe UI", 9f);

            // ?? Grupo: Pranchas ????????????????????????????????????????????????
            var grpSheets = new SWF.GroupBox
            {
                Text     = "Pranchas disponíveis",
                Location = new SD.Point(12, 10),
                Size     = new SD.Size(600, 300),
                Anchor   = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left |
                           SWF.AnchorStyles.Right | SWF.AnchorStyles.Bottom
            };

            _listSheets = new SWF.CheckedListBox
            {
                Location       = new SD.Point(10, 22),
                Size           = new SD.Size(580, 238),
                CheckOnClick   = true,
                IntegralHeight = false,
                Anchor         = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left |
                                 SWF.AnchorStyles.Right | SWF.AnchorStyles.Bottom
            };
            grpSheets.Controls.Add(_listSheets);

            _btnSelAll = new SWF.Button
            {
                Text     = "Selecionar tudo",
                Location = new SD.Point(12, 320),
                Size     = new SD.Size(120, 26),
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };
            _btnSelAll.Click += (s, e) => SetAllChecked(true);

            _btnSelNone = new SWF.Button
            {
                Text     = "Desmarcar tudo",
                Location = new SD.Point(142, 320),
                Size     = new SD.Size(120, 26),
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };
            _btnSelNone.Click += (s, e) => SetAllChecked(false);

            // ?? Grupo: Formato ?????????????????????????????????????????????????
            var grpFormat = new SWF.GroupBox
            {
                Text     = "Formato de exportação",
                Location = new SD.Point(12, 358),
                Size     = new SD.Size(200, 60),
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };

            _rdoPdf = new SWF.RadioButton
            {
                Text     = "PDF",
                Location = new SD.Point(15, 26),
                Size     = new SD.Size(70, 20),
                Checked  = true
            };

            _rdoDwg = new SWF.RadioButton
            {
                Text     = "DWG",
                Location = new SD.Point(100, 26),
                Size     = new SD.Size(70, 20)
            };

            grpFormat.Controls.Add(_rdoPdf);
            grpFormat.Controls.Add(_rdoDwg);

            // ?? Pasta de saída ?????????????????????????????????????????????????
            var lblDir = new SWF.Label
            {
                Text     = "Pasta de destino:",
                Location = new SD.Point(12, 430),
                AutoSize = true,
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };

            _txtOutputDir = new SWF.TextBox
            {
                Location = new SD.Point(12, 450),
                Width    = 510,
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left | SWF.AnchorStyles.Right
            };

            _btnBrowse = new SWF.Button
            {
                Text     = "...",
                Location = new SD.Point(530, 448),
                Size     = new SD.Size(82, 24),
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Right
            };
            _btnBrowse.Click += BtnBrowse_Click;

            // ?? Botões Exportar / Cancelar ?????????????????????????????????????
            _btnExport = new SWF.Button
            {
                Text     = "Exportar",
                Location = new SD.Point(450, 490),
                Size     = new SD.Size(80, 28),
                Anchor   = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Right
            };
            _btnExport.Click += BtnExport_Click;

            _btnCancel = new SWF.Button
            {
                Text         = "Cancelar",
                DialogResult = SWF.DialogResult.Cancel,
                Location     = new SD.Point(540, 490),
                Size         = new SD.Size(80, 28),
                Anchor       = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Right
            };

            _lblStatus = new SWF.Label
            {
                Location  = new SD.Point(12, 496),
                Size      = new SD.Size(400, 18),
                ForeColor = SD.Color.Gray,
                Anchor    = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };

            // ?? Adiciona controles ao formulário ???????????????????????????????
            Controls.AddRange(new SWF.Control[]
            {
                grpSheets,
                _btnSelAll, _btnSelNone,
                grpFormat,
                lblDir, _txtOutputDir, _btnBrowse,
                _btnExport, _btnCancel, _lblStatus
            });

            CancelButton = _btnCancel;
        }

        private void PopulateList()
        {
            _listSheets.Items.Clear();
            foreach (var sheet in _sheets)
                _listSheets.Items.Add($"{sheet.SheetNumber}  –  {sheet.Name}", true);

            UpdateStatus();
            _listSheets.ItemCheck += (s, e) => BeginInvoke(new Action(UpdateStatus));
        }

        private void UpdateStatus()
        {
            int total    = _listSheets.Items.Count;
            int checked_ = _listSheets.CheckedItems.Count;
            _lblStatus.Text = $"{checked_} de {total} pranchas selecionadas";
        }

        private void SetAllChecked(bool state)
        {
            for (int i = 0; i < _listSheets.Items.Count; i++)
                _listSheets.SetItemChecked(i, state);
        }

        // ?? eventos ????????????????????????????????????????????????????????????
        private void BtnBrowse_Click(object? sender, EventArgs e)
        {
            using var dlg = new SWF.FolderBrowserDialog
            {
                Description         = "Selecione a pasta de destino",
                SelectedPath        = _txtOutputDir.Text.Trim(),
                ShowNewFolderButton = true
            };

            if (dlg.ShowDialog() == SWF.DialogResult.OK)
                _txtOutputDir.Text = dlg.SelectedPath;
        }

        private void BtnExport_Click(object? sender, EventArgs e)
        {
            if (_listSheets.CheckedIndices.Count == 0)
            {
                SWF.MessageBox.Show("Selecione ao menos uma prancha.", "Exportar Pranchas",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            string outDir = _txtOutputDir.Text.Trim();
            if (string.IsNullOrEmpty(outDir))
            {
                SWF.MessageBox.Show("Informe a pasta de destino.", "Exportar Pranchas",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            if (!Directory.Exists(outDir))
            {
                try { Directory.CreateDirectory(outDir); }
                catch
                {
                    SWF.MessageBox.Show("Não foi possível criar a pasta de destino.", "Exportar Pranchas",
                        SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Error);
                    return;
                }
            }

            SelectedSheets  = _listSheets.CheckedIndices
                                         .Cast<int>()
                                         .Select(i => _sheets[i])
                                         .ToList();

            OutputDirectory = outDir;
            SelectedFormat  = _rdoPdf.Checked ? ExportFormat.PDF : ExportFormat.DWG;
            DialogResult    = SWF.DialogResult.OK;
            Close();
        }
    }

    public enum ExportFormat { PDF, DWG }
}
