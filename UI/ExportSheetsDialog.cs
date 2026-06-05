using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
using Autodesk.Revit.DB;
using SD = System.Drawing;
using SWF = System.Windows.Forms;

namespace SharedParamInjector.UI
{
    public class ExportSheetsDialog : SWF.Form
    {
        private readonly Document _doc;
        private readonly List<ViewSheet> _sheets;
        private readonly string _addinDir;

        private SWF.TabControl _tabs = null!;

        private SWF.CheckedListBox _listSheets = null!;
        private SWF.CheckBox _chkFormatPdf = null!;
        private SWF.CheckBox _chkFormatDwg = null!;
        private SWF.TextBox _txtOutputDir = null!;
        private SWF.Button _btnBrowse = null!;
        private SWF.CheckBox _chkSeparateFolders = null!;
        private SWF.Label _lblStatus = null!;

        private SWF.ComboBox _cmbPdfExportQuality = null!;
        private SWF.ComboBox _cmbPdfColorDepth = null!;
        private SWF.ComboBox _cmbPdfRasterQuality = null!;
        private SWF.ComboBox _cmbPdfPaperFormat = null!;
        private SWF.RadioButton _rdoPdfFitToPage = null!;
        private SWF.RadioButton _rdoPdfZoom = null!;
        private SWF.NumericUpDown _numPdfZoom = null!;
        private SWF.CheckBox _chkHideScopeBoxes = null!;
        private SWF.CheckBox _chkHideReferencePlane = null!;
        private SWF.CheckBox _chkHideCropBoundaries = null!;
        private SWF.CheckBox _chkHideUnrefTags = null!;

        private SWF.ComboBox _cmbDwgVersion = null!;
        private SWF.ComboBox _cmbDwgSetup = null!;
        private SWF.CheckBox _chkDwgMergedViews = null!;
        private SWF.CheckBox _chkDwgSharedCoords = null!;
        private SWF.CheckBox _chkDwgExportAreas = null!;

        private SWF.ListBox _lstAvailableParams = null!;
        private SWF.ListBox _lstNameParams = null!;
        private SWF.TextBox _txtPrefix = null!;
        private SWF.TextBox _txtSuffix = null!;
        private SWF.TextBox _txtSeparator = null!;
        private SWF.Label _lblPreview = null!;

        public string OutputDirectory { get; private set; } = string.Empty;
        public ExportFormat SelectedFormat { get; private set; } = ExportFormat.PDF;
        public bool ExportPdf { get; private set; } = true;
        public bool ExportDwg { get; private set; } = false;
        public bool SeparateFolders { get; private set; } = true;
        public List<ViewSheet> SelectedSheets { get; private set; } = new List<ViewSheet>();
        public PdfExportSettings PdfSettings { get; private set; } = PdfExportSettings.CreateDefault();
        public DwgExportSettings DwgSettings { get; private set; } = DwgExportSettings.CreateDefault();
        public ExportNamingSettings NamingSettings { get; private set; } = ExportNamingSettings.CreateDefault();

        private readonly List<NameFieldItem> _availableNameFields = new List<NameFieldItem>();
        private readonly List<NameFieldItem> _selectedNameFields = new List<NameFieldItem>();

        public ExportSheetsDialog(Document doc)
        {
            _doc = doc;
            _sheets = CollectSheets(doc);
            _addinDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;

            BuildNameFields();
            BuildUI();
            PopulateSheets();
            PopulateNameLists();
            LoadDefaults();
            UpdatePreview();
        }

        private static List<ViewSheet> CollectSheets(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Where(s => !s.IsPlaceholder)
                .OrderBy(s => s.SheetNumber)
                .ToList();
        }

        private void BuildNameFields()
        {
            _availableNameFields.Clear();
            _availableNameFields.Add(new NameFieldItem("core:number", "Número da folha"));
            _availableNameFields.Add(new NameFieldItem("core:name", "Nome da folha"));

            var paramNames = _sheets
                .SelectMany(s => s.Parameters.Cast<Parameter>())
                .Select(p => p.Definition?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n)
                .ToList();

            foreach (string n in paramNames)
            {
                if (n.Equals("Número da folha", StringComparison.OrdinalIgnoreCase) ||
                    n.Equals("Nome da folha", StringComparison.OrdinalIgnoreCase))
                    continue;

                _availableNameFields.Add(new NameFieldItem("param:" + n, n));
            }
        }

        private void BuildUI()
        {
            Text = "Exportar Pranchas";
            Size = new SD.Size(920, 700);
            MinimumSize = new SD.Size(820, 620);
            StartPosition = SWF.FormStartPosition.CenterScreen;
            Font = new SD.Font("Segoe UI", 9f);

            _tabs = new SWF.TabControl
            {
                Dock = SWF.DockStyle.Top,
                Height = 600
            };

            var pageSelection = new SWF.TabPage("Seleção");
            var pagePdf = new SWF.TabPage("Opções PDF");
            var pageDwg = new SWF.TabPage("Opções DWG");
            var pageName = new SWF.TabPage("Nome do Arquivo");

            BuildSelectionPage(pageSelection);
            BuildPdfPage(pagePdf);
            BuildDwgPage(pageDwg);
            BuildNamingPage(pageName);

            _tabs.TabPages.Add(pageSelection);
            _tabs.TabPages.Add(pagePdf);
            _tabs.TabPages.Add(pageDwg);
            _tabs.TabPages.Add(pageName);

            var btnExport = new SWF.Button
            {
                Text = "Exportar",
                Size = new SD.Size(100, 30),
                Location = new SD.Point(690, 612),
                Anchor = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Right
            };
            btnExport.Click += BtnExport_Click;

            var btnCancel = new SWF.Button
            {
                Text = "Cancelar",
                DialogResult = SWF.DialogResult.Cancel,
                Size = new SD.Size(100, 30),
                Location = new SD.Point(800, 612),
                Anchor = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Right
            };

            var btnSaveConfig = new SWF.Button
            {
                Text = "Salvar config",
                Size = new SD.Size(130, 30),
                Location = new SD.Point(12, 612),
                Anchor = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };
            btnSaveConfig.Click += BtnSaveConfig_Click;

            var btnLoadConfig = new SWF.Button
            {
                Text = "Carregar config",
                Size = new SD.Size(140, 30),
                Location = new SD.Point(155, 612),
                Anchor = SWF.AnchorStyles.Bottom | SWF.AnchorStyles.Left
            };
            btnLoadConfig.Click += BtnLoadConfig_Click;

            Controls.Add(_tabs);
            Controls.Add(btnSaveConfig);
            Controls.Add(btnLoadConfig);
            Controls.Add(btnExport);
            Controls.Add(btnCancel);
            CancelButton = btnCancel;
        }

        private void BuildSelectionPage(SWF.TabPage page)
        {
            var grpSheets = new SWF.GroupBox
            {
                Text = "Pranchas",
                Location = new SD.Point(10, 10),
                Size = new SD.Size(875, 355),
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left | SWF.AnchorStyles.Right
            };

            _listSheets = new SWF.CheckedListBox
            {
                Location = new SD.Point(12, 25),
                Size = new SD.Size(850, 320),
                CheckOnClick = true,
                IntegralHeight = false,
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left | SWF.AnchorStyles.Right
            };
            _listSheets.ItemCheck += ListSheets_ItemCheck;
            grpSheets.Controls.Add(_listSheets);

            var btnAll = new SWF.Button
            {
                Text = "Selecionar tudo",
                Location = new SD.Point(12, 375),
                Size = new SD.Size(130, 28),
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left
            };
            btnAll.Click += (s, e) => SetAllChecked(true);

            var btnNone = new SWF.Button
            {
                Text = "Desmarcar tudo",
                Location = new SD.Point(150, 375),
                Size = new SD.Size(130, 28),
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left
            };
            btnNone.Click += (s, e) => SetAllChecked(false);

            _lblStatus = new SWF.Label
            {
                Location = new SD.Point(300, 381),
                Size = new SD.Size(450, 20),
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left | SWF.AnchorStyles.Right
            };

            var grpFormat = new SWF.GroupBox
            {
                Text = "Formato",
                Location = new SD.Point(10, 410),
                Size = new SD.Size(190, 70)
            };

            _chkFormatPdf = new SWF.CheckBox { Text = "PDF", Checked = true, Location = new SD.Point(18, 30), AutoSize = true };
            _chkFormatDwg = new SWF.CheckBox { Text = "DWG", Location = new SD.Point(95, 30), AutoSize = true };
            grpFormat.Controls.Add(_chkFormatPdf);
            grpFormat.Controls.Add(_chkFormatDwg);

            _chkSeparateFolders = new SWF.CheckBox
            {
                Text = "Subpastas separadas (PDF / DWG)",
                Location = new SD.Point(10, 488),
                AutoSize = true,
                Checked = true
            };

            var lblDir = new SWF.Label
            {
                Text = "Pasta de destino:",
                Location = new SD.Point(220, 416),
                AutoSize = true
            };

            _txtOutputDir = new SWF.TextBox
            {
                Location = new SD.Point(220, 438),
                Size = new SD.Size(575, 24),
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Left | SWF.AnchorStyles.Right
            };

            _btnBrowse = new SWF.Button
            {
                Text = "...",
                Location = new SD.Point(805, 437),
                Size = new SD.Size(36, 25),
                Anchor = SWF.AnchorStyles.Top | SWF.AnchorStyles.Right
            };
            _btnBrowse.Click += BtnBrowse_Click;

            page.Controls.Add(grpSheets);
            page.Controls.Add(grpFormat);
            page.Controls.Add(_chkSeparateFolders);
            page.Controls.Add(lblDir);
            page.Controls.Add(_txtOutputDir);
            page.Controls.Add(_btnBrowse);
            page.Controls.Add(btnAll);
            page.Controls.Add(btnNone);
            page.Controls.Add(_lblStatus);

            page.Resize += (s, e) => LayoutSelectionDestinationRow(page);
            LayoutSelectionDestinationRow(page);
        }

        private void LayoutSelectionDestinationRow(SWF.TabPage page)
        {
            if (_txtOutputDir == null || _btnBrowse == null)
                return;

            const int rightMargin = 20;
            const int gap = 8;

            _btnBrowse.Left = Math.Max(260, page.ClientSize.Width - rightMargin - _btnBrowse.Width);
            _txtOutputDir.Width = Math.Max(220, _btnBrowse.Left - gap - _txtOutputDir.Left);
        }

        private void BuildPdfPage(SWF.TabPage page)
        {
            var lbl1 = new SWF.Label { Text = "Qualidade de exportação:", Location = new SD.Point(20, 25), AutoSize = true };
            var lbl2 = new SWF.Label { Text = "Cor:", Location = new SD.Point(20, 65), AutoSize = true };
            var lbl3 = new SWF.Label { Text = "Qualidade raster:", Location = new SD.Point(20, 105), AutoSize = true };
            var lbl4 = new SWF.Label { Text = "Formato de papel:", Location = new SD.Point(20, 145), AutoSize = true };

            _cmbPdfExportQuality = BuildEnumCombo<PDFExportQualityType>(new SD.Point(220, 20));
            _cmbPdfColorDepth = BuildEnumCombo<ColorDepthType>(new SD.Point(220, 60));
            _cmbPdfRasterQuality = BuildEnumCombo<RasterQualityType>(new SD.Point(220, 100));
            _cmbPdfPaperFormat = BuildEnumCombo<ExportPaperFormat>(new SD.Point(220, 140));

            var grpZoom = new SWF.GroupBox
            {
                Text = "Zoom",
                Location = new SD.Point(20, 190),
                Size = new SD.Size(420, 100)
            };

            _rdoPdfFitToPage = new SWF.RadioButton { Text = "Ajustar à folha", Location = new SD.Point(20, 28), AutoSize = true };
            _rdoPdfZoom = new SWF.RadioButton { Text = "Zoom (%):", Location = new SD.Point(20, 58), Checked = true, AutoSize = true };
            _numPdfZoom = new SWF.NumericUpDown { Location = new SD.Point(120, 56), Width = 80, Minimum = 10, Maximum = 500, Value = 100 };

            grpZoom.Controls.Add(_rdoPdfFitToPage);
            grpZoom.Controls.Add(_rdoPdfZoom);
            grpZoom.Controls.Add(_numPdfZoom);

            var grpOpts = new SWF.GroupBox
            {
                Text = "Ocultar elementos",
                Location = new SD.Point(470, 20),
                Size = new SD.Size(390, 270)
            };

            _chkHideScopeBoxes = new SWF.CheckBox { Text = "Ocultar Scope Boxes", Location = new SD.Point(20, 35), AutoSize = true, Checked = true };
            _chkHideReferencePlane = new SWF.CheckBox { Text = "Ocultar Planos de Referência", Location = new SD.Point(20, 70), AutoSize = true, Checked = true };
            _chkHideCropBoundaries = new SWF.CheckBox { Text = "Ocultar Limites de Recorte", Location = new SD.Point(20, 105), AutoSize = true, Checked = true };
            _chkHideUnrefTags = new SWF.CheckBox { Text = "Ocultar Tags não referenciadas", Location = new SD.Point(20, 140), AutoSize = true, Checked = true };

            grpOpts.Controls.Add(_chkHideScopeBoxes);
            grpOpts.Controls.Add(_chkHideReferencePlane);
            grpOpts.Controls.Add(_chkHideCropBoundaries);
            grpOpts.Controls.Add(_chkHideUnrefTags);

            page.Controls.Add(lbl1);
            page.Controls.Add(_cmbPdfExportQuality);
            page.Controls.Add(lbl2);
            page.Controls.Add(_cmbPdfColorDepth);
            page.Controls.Add(lbl3);
            page.Controls.Add(_cmbPdfRasterQuality);
            page.Controls.Add(lbl4);
            page.Controls.Add(_cmbPdfPaperFormat);
            page.Controls.Add(grpZoom);
            page.Controls.Add(grpOpts);
        }

        private void BuildDwgPage(SWF.TabPage page)
        {
            var lblSetup = new SWF.Label { Text = "Configuração DWG:", Location = new SD.Point(20, 30), AutoSize = true };
            _cmbDwgSetup = new SWF.ComboBox
            {
                Location = new SD.Point(160, 25),
                Size = new SD.Size(320, 24),
                DropDownStyle = SWF.ComboBoxStyle.DropDownList
            };

            var lblVersion = new SWF.Label { Text = "Versão AutoCAD:", Location = new SD.Point(20, 30), AutoSize = true };
            _cmbDwgVersion = BuildEnumCombo<ACADVersion>(new SD.Point(160, 65));
            lblVersion.Location = new SD.Point(20, 70);

            _chkDwgMergedViews = new SWF.CheckBox
            {
                Text = "Mesclar vistas em uma única folha",
                Location = new SD.Point(20, 120),
                AutoSize = true,
                Checked = true
            };

            _chkDwgSharedCoords = new SWF.CheckBox
            {
                Text = "Usar coordenadas compartilhadas",
                Location = new SD.Point(20, 155),
                AutoSize = true
            };

            _chkDwgExportAreas = new SWF.CheckBox
            {
                Text = "Exportar áreas",
                Location = new SD.Point(20, 190),
                AutoSize = true
            };

            page.Controls.Add(lblSetup);
            page.Controls.Add(_cmbDwgSetup);
            page.Controls.Add(lblVersion);
            page.Controls.Add(_cmbDwgVersion);
            page.Controls.Add(_chkDwgMergedViews);
            page.Controls.Add(_chkDwgSharedCoords);
            page.Controls.Add(_chkDwgExportAreas);
        }

        private void BuildNamingPage(SWF.TabPage page)
        {
            var lblAvailable = new SWF.Label { Text = "Parâmetros disponíveis", Location = new SD.Point(20, 20), AutoSize = true };
            var lblSelected = new SWF.Label { Text = "Estrutura do nome", Location = new SD.Point(470, 20), AutoSize = true };

            _lstAvailableParams = new SWF.ListBox
            {
                Location = new SD.Point(20, 45),
                Size = new SD.Size(340, 360)
            };

            _lstNameParams = new SWF.ListBox
            {
                Location = new SD.Point(470, 45),
                Size = new SD.Size(390, 360)
            };

            var btnAdd = new SWF.Button { Text = ">", Location = new SD.Point(380, 140), Size = new SD.Size(70, 30) };
            var btnRemove = new SWF.Button { Text = "<", Location = new SD.Point(380, 180), Size = new SD.Size(70, 30) };
            var btnUp = new SWF.Button { Text = "Subir", Location = new SD.Point(470, 415), Size = new SD.Size(90, 30) };
            var btnDown = new SWF.Button { Text = "Descer", Location = new SD.Point(570, 415), Size = new SD.Size(90, 30) };

            btnAdd.Click += (s, e) => AddSelectedNameField();
            btnRemove.Click += (s, e) => RemoveSelectedNameField();
            btnUp.Click += (s, e) => MoveSelectedNameField(-1);
            btnDown.Click += (s, e) => MoveSelectedNameField(1);

            var lblPrefix = new SWF.Label { Text = "Prefixo:", Location = new SD.Point(20, 430), AutoSize = true };
            var lblSeparator = new SWF.Label { Text = "Separador:", Location = new SD.Point(280, 430), AutoSize = true };
            var lblSuffix = new SWF.Label { Text = "Sufixo:", Location = new SD.Point(680, 430), AutoSize = true };

            _txtPrefix = new SWF.TextBox { Location = new SD.Point(80, 426), Width = 180 };
            _txtSeparator = new SWF.TextBox { Location = new SD.Point(355, 426), Width = 100, Text = "-" };
            _txtSuffix = new SWF.TextBox { Location = new SD.Point(730, 426), Width = 130 };

            _txtPrefix.TextChanged += (s, e) => UpdatePreview();
            _txtSeparator.TextChanged += (s, e) => UpdatePreview();
            _txtSuffix.TextChanged += (s, e) => UpdatePreview();

            _lblPreview = new SWF.Label
            {
                Location = new SD.Point(20, 470),
                Size = new SD.Size(840, 30),
                BorderStyle = SWF.BorderStyle.FixedSingle,
                TextAlign = SD.ContentAlignment.MiddleLeft
            };

            page.Controls.Add(lblAvailable);
            page.Controls.Add(lblSelected);
            page.Controls.Add(_lstAvailableParams);
            page.Controls.Add(_lstNameParams);
            page.Controls.Add(btnAdd);
            page.Controls.Add(btnRemove);
            page.Controls.Add(btnUp);
            page.Controls.Add(btnDown);
            page.Controls.Add(lblPrefix);
            page.Controls.Add(_txtPrefix);
            page.Controls.Add(lblSeparator);
            page.Controls.Add(_txtSeparator);
            page.Controls.Add(lblSuffix);
            page.Controls.Add(_txtSuffix);
            page.Controls.Add(_lblPreview);
        }

        private SWF.ComboBox BuildEnumCombo<TEnum>(SD.Point location) where TEnum : struct
        {
            var combo = new SWF.ComboBox
            {
                Location = location,
                Size = new SD.Size(220, 24),
                DropDownStyle = SWF.ComboBoxStyle.DropDownList
            };

            foreach (var v in Enum.GetValues(typeof(TEnum)).Cast<TEnum>())
                combo.Items.Add(v);

            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;

            return combo;
        }

        private void PopulateSheets()
        {
            _listSheets.Items.Clear();
            foreach (var s in _sheets)
                _listSheets.Items.Add($"{s.SheetNumber} — {s.Name}", true);
            UpdateStatus();
        }

        private void PopulateNameLists()
        {
            _lstAvailableParams.Items.Clear();
            foreach (var field in _availableNameFields)
                _lstAvailableParams.Items.Add(field);

            _selectedNameFields.Clear();
            RefreshSelectedNameList();
        }

        private void RefreshSelectedNameList()
        {
            _lstNameParams.Items.Clear();
            foreach (var f in _selectedNameFields)
                _lstNameParams.Items.Add(f);
            UpdatePreview();
        }

        private void AddSelectedNameField()
        {
            if (!(_lstAvailableParams.SelectedItem is NameFieldItem item))
                return;

            _selectedNameFields.Add(item);
            RefreshSelectedNameList();
        }

        private void RemoveSelectedNameField()
        {
            int idx = _lstNameParams.SelectedIndex;
            if (idx < 0 || idx >= _selectedNameFields.Count)
                return;

            _selectedNameFields.RemoveAt(idx);
            RefreshSelectedNameList();
        }

        private void MoveSelectedNameField(int delta)
        {
            int idx = _lstNameParams.SelectedIndex;
            int newIdx = idx + delta;
            if (idx < 0 || newIdx < 0 || newIdx >= _selectedNameFields.Count)
                return;

            var tmp = _selectedNameFields[idx];
            _selectedNameFields[idx] = _selectedNameFields[newIdx];
            _selectedNameFields[newIdx] = tmp;
            RefreshSelectedNameList();
            _lstNameParams.SelectedIndex = newIdx;
        }

        private void UpdatePreview()
        {
            ViewSheet sample = null;

            if (_listSheets != null && _listSheets.CheckedIndices.Count > 0)
            {
                int i = _listSheets.CheckedIndices[0];
                if (i >= 0 && i < _sheets.Count)
                    sample = _sheets[i];
            }

            sample ??= _sheets.FirstOrDefault();
            if (sample == null)
            {
                _lblPreview.Text = "Preview: (sem pranchas)";
                return;
            }

            var settings = BuildNamingSettingsFromUi();
            _lblPreview.Text = "Preview: " + settings.BuildName(sample);
        }

        private void SetAllChecked(bool state)
        {
            for (int i = 0; i < _listSheets.Items.Count; i++)
                _listSheets.SetItemChecked(i, state);
            UpdateStatus();
            UpdatePreview();
        }

        private void UpdateStatus()
        {
            int total = _listSheets.Items.Count;
            int selected = _listSheets.CheckedItems.Count;
            _lblStatus.Text = $"{selected} de {total} pranchas selecionadas";
        }

        private void ListSheets_ItemCheck(object sender, SWF.ItemCheckEventArgs e)
        {
            int selected = _listSheets.CheckedItems.Count;

            if (e.NewValue == SWF.CheckState.Checked && e.CurrentValue != SWF.CheckState.Checked)
                selected++;
            else if (e.NewValue == SWF.CheckState.Unchecked && e.CurrentValue == SWF.CheckState.Checked)
                selected--;

            int total = _listSheets.Items.Count;
            _lblStatus.Text = $"{selected} de {total} pranchas selecionadas";
            UpdatePreview();
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            using var dlg = new SWF.FolderBrowserDialog
            {
                Description = "Selecione a pasta de destino",
                SelectedPath = _txtOutputDir.Text.Trim(),
                ShowNewFolderButton = true
            };

            if (dlg.ShowDialog() == SWF.DialogResult.OK)
                _txtOutputDir.Text = dlg.SelectedPath;
        }

        private void LoadDefaults()
        {
            _cmbPdfExportQuality.SelectedItem = PDFExportQualityType.DPI300;
            _cmbPdfColorDepth.SelectedItem = ColorDepthType.Color;
            _cmbPdfRasterQuality.SelectedItem = RasterQualityType.High;
            _cmbPdfPaperFormat.SelectedItem = ExportPaperFormat.Default;

            LoadDwgSetups();
            _cmbDwgVersion.SelectedItem = ACADVersion.Default;

            // Restore last used folder
            string lastDir = LoadLastOutputDir();
            if (!string.IsNullOrWhiteSpace(lastDir) && Directory.Exists(lastDir))
                _txtOutputDir.Text = lastDir;

            // Auto-load default config if it exists alongside the addin;
            // otherwise seed the naming structure with the built-in defaults.
            string defaultCfg = DefaultConfigPath;
            if (File.Exists(defaultCfg))
            {
                ExportConfigXml cfg = XmlLoad(defaultCfg);
                if (cfg != null) { ApplyConfigToUi(cfg); return; }
            }

            // No saved config — apply built-in naming defaults
            _selectedNameFields.Add(_availableNameFields.First(f => f.Key == "core:number"));
            _selectedNameFields.Add(_availableNameFields.First(f => f.Key == "core:name"));
            RefreshSelectedNameList();
        }

        private void LoadDwgSetups()
        {
            _cmbDwgSetup.Items.Clear();

            _cmbDwgSetup.Items.Add("<Nenhuma>");

            try
            {
                var names = BaseExportOptions.GetPredefinedSetupNames(_doc);
                foreach (string n in names)
                {
                    if (!string.IsNullOrWhiteSpace(n))
                        _cmbDwgSetup.Items.Add(n);
                }
            }
            catch
            {
                // Ignora se API/versão não disponibilizar setups
            }

            _cmbDwgSetup.SelectedIndex = 0;
        }

        private void BtnExport_Click(object sender, EventArgs e)
        {
            if (_listSheets.CheckedIndices.Count == 0)
            {
                SWF.MessageBox.Show("Selecione ao menos uma prancha.", "Exportar Pranchas",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            if (!_chkFormatPdf.Checked && !_chkFormatDwg.Checked)
            {
                SWF.MessageBox.Show("Selecione ao menos um formato (PDF e/ou DWG).", "Exportar Pranchas",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            string outDir = _txtOutputDir.Text.Trim();
            if (string.IsNullOrWhiteSpace(outDir))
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

            SelectedSheets = _listSheets.CheckedIndices.Cast<int>().Select(i => _sheets[i]).ToList();
            ExportPdf = _chkFormatPdf.Checked;
            ExportDwg = _chkFormatDwg.Checked;
            SeparateFolders = _chkSeparateFolders.Checked;
            SelectedFormat = ExportPdf ? ExportFormat.PDF : ExportFormat.DWG;
            OutputDirectory = outDir;

            PdfSettings = new PdfExportSettings
            {
                ExportQuality = (PDFExportQualityType)_cmbPdfExportQuality.SelectedItem,
                ColorDepth = (ColorDepthType)_cmbPdfColorDepth.SelectedItem,
                RasterQuality = (RasterQualityType)_cmbPdfRasterQuality.SelectedItem,
                PaperFormat = (ExportPaperFormat)_cmbPdfPaperFormat.SelectedItem,
                ZoomType = _rdoPdfFitToPage.Checked ? ZoomType.FitToPage : ZoomType.Zoom,
                ZoomPercentage = (int)_numPdfZoom.Value,
                HideScopeBoxes = _chkHideScopeBoxes.Checked,
                HideReferencePlane = _chkHideReferencePlane.Checked,
                HideCropBoundaries = _chkHideCropBoundaries.Checked,
                HideUnreferencedViewTags = _chkHideUnrefTags.Checked
            };

            DwgSettings = new DwgExportSettings
            {
                FileVersion = (ACADVersion)_cmbDwgVersion.SelectedItem,
                MergedViews = _chkDwgMergedViews.Checked,
                SharedCoords = _chkDwgSharedCoords.Checked,
                ExportingAreas = _chkDwgExportAreas.Checked,
                SetupName = _cmbDwgSetup.SelectedIndex > 0 ? Convert.ToString(_cmbDwgSetup.SelectedItem) : string.Empty
            };

            NamingSettings = BuildNamingSettingsFromUi();

            DialogResult = SWF.DialogResult.OK;
            Close();
        }

        private ExportNamingSettings BuildNamingSettingsFromUi()
        {
            return new ExportNamingSettings
            {
                Prefix = _txtPrefix.Text ?? string.Empty,
                Suffix = _txtSuffix.Text ?? string.Empty,
                Separator = string.IsNullOrEmpty(_txtSeparator.Text) ? "-" : _txtSeparator.Text,
                FieldKeys = _selectedNameFields.Select(f => f.Key).ToList()
            };
        }

        // ─── Config save / load ───────────────────────────────────────────────

        private string DefaultConfigPath =>
            Path.Combine(_addinDir, "ExportSheetsConfig.xml");

        private void BtnSaveConfig_Click(object sender, EventArgs e)
        {
            using var dlg = new SWF.SaveFileDialog
            {
                Title            = "Salvar configurações de exportação",
                Filter           = "Arquivo XML|*.xml",
                DefaultExt       = "xml",
                FileName         = "ExportSheetsConfig",
                InitialDirectory = _addinDir
            };

            if (dlg.ShowDialog() != SWF.DialogResult.OK) return;

            ExportConfigXml cfg = BuildConfigFromUi();
            if (XmlSave(cfg, dlg.FileName))
                SWF.MessageBox.Show($"Configurações salvas em:\n{dlg.FileName}",
                    "Salvar config", SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Information);
            else
                SWF.MessageBox.Show("Não foi possível salvar o arquivo.",
                    "Salvar config", SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Error);
        }

        private void BtnLoadConfig_Click(object sender, EventArgs e)
        {
            using var dlg = new SWF.OpenFileDialog
            {
                Title            = "Carregar configurações de exportação",
                Filter           = "Arquivo XML|*.xml",
                DefaultExt       = "xml",
                InitialDirectory = _addinDir
            };

            if (dlg.ShowDialog() != SWF.DialogResult.OK) return;

            ExportConfigXml cfg = XmlLoad(dlg.FileName);
            if (cfg == null)
            {
                SWF.MessageBox.Show("Não foi possível ler o arquivo de configuração.",
                    "Carregar config", SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Error);
                return;
            }

            ApplyConfigToUi(cfg);
        }

        private ExportConfigXml BuildConfigFromUi()
        {
            return new ExportConfigXml
            {
                OutputDirectory = _txtOutputDir.Text.Trim(),
                ExportPdf       = _chkFormatPdf.Checked,
                ExportDwg       = _chkFormatDwg.Checked,
                SeparateFolders = _chkSeparateFolders.Checked,

                Pdf = new PdfConfigXml
                {
                    ExportQuality            = _cmbPdfExportQuality.SelectedItem?.ToString() ?? "DPI300",
                    ColorDepth               = _cmbPdfColorDepth.SelectedItem?.ToString() ?? "Color",
                    RasterQuality            = _cmbPdfRasterQuality.SelectedItem?.ToString() ?? "High",
                    PaperFormat              = _cmbPdfPaperFormat.SelectedItem?.ToString() ?? "Default",
                    FitToPage                = _rdoPdfFitToPage.Checked,
                    ZoomPercentage           = (int)_numPdfZoom.Value,
                    HideScopeBoxes           = _chkHideScopeBoxes.Checked,
                    HideReferencePlane       = _chkHideReferencePlane.Checked,
                    HideCropBoundaries       = _chkHideCropBoundaries.Checked,
                    HideUnreferencedViewTags = _chkHideUnrefTags.Checked
                },

                Dwg = new DwgConfigXml
                {
                    FileVersion    = _cmbDwgVersion.SelectedItem?.ToString() ?? "Default",
                    MergedViews    = _chkDwgMergedViews.Checked,
                    SharedCoords   = _chkDwgSharedCoords.Checked,
                    ExportingAreas = _chkDwgExportAreas.Checked,
                    SetupName      = _cmbDwgSetup.SelectedIndex > 0
                        ? Convert.ToString(_cmbDwgSetup.SelectedItem) ?? string.Empty
                        : string.Empty
                },

                Naming = new NamingConfigXml
                {
                    Prefix    = _txtPrefix.Text ?? string.Empty,
                    Suffix    = _txtSuffix.Text ?? string.Empty,
                    Separator = string.IsNullOrEmpty(_txtSeparator.Text) ? "-" : _txtSeparator.Text,
                    FieldKeys = _selectedNameFields.Select(f => f.Key).Distinct().ToList()
                }
            };
        }

        private void ApplyConfigToUi(ExportConfigXml cfg)
        {
            if (!string.IsNullOrWhiteSpace(cfg.OutputDirectory))
                _txtOutputDir.Text = cfg.OutputDirectory;
            _chkFormatPdf.Checked       = cfg.ExportPdf;
            _chkFormatDwg.Checked       = cfg.ExportDwg;
            _chkSeparateFolders.Checked = cfg.SeparateFolders;

            SelectComboByString(_cmbPdfExportQuality, cfg.Pdf.ExportQuality);
            SelectComboByString(_cmbPdfColorDepth,    cfg.Pdf.ColorDepth);
            SelectComboByString(_cmbPdfRasterQuality, cfg.Pdf.RasterQuality);
            SelectComboByString(_cmbPdfPaperFormat,   cfg.Pdf.PaperFormat);
            _rdoPdfFitToPage.Checked = cfg.Pdf.FitToPage;
            _rdoPdfZoom.Checked      = !cfg.Pdf.FitToPage;
            _numPdfZoom.Value = Math.Max(_numPdfZoom.Minimum,
                                Math.Min(_numPdfZoom.Maximum, cfg.Pdf.ZoomPercentage));
            _chkHideScopeBoxes.Checked           = cfg.Pdf.HideScopeBoxes;
            _chkHideReferencePlane.Checked       = cfg.Pdf.HideReferencePlane;
            _chkHideCropBoundaries.Checked       = cfg.Pdf.HideCropBoundaries;
            _chkHideUnrefTags.Checked            = cfg.Pdf.HideUnreferencedViewTags;

            SelectComboByString(_cmbDwgVersion, cfg.Dwg.FileVersion);
            _chkDwgMergedViews.Checked   = cfg.Dwg.MergedViews;
            _chkDwgSharedCoords.Checked  = cfg.Dwg.SharedCoords;
            _chkDwgExportAreas.Checked   = cfg.Dwg.ExportingAreas;
            if (!string.IsNullOrWhiteSpace(cfg.Dwg.SetupName))
            {
                int idx = _cmbDwgSetup.FindStringExact(cfg.Dwg.SetupName);
                if (idx >= 0) _cmbDwgSetup.SelectedIndex = idx;
            }
            else { _cmbDwgSetup.SelectedIndex = 0; }

            _txtPrefix.Text    = cfg.Naming.Prefix;
            _txtSuffix.Text    = cfg.Naming.Suffix;
            _txtSeparator.Text = cfg.Naming.Separator;

            _selectedNameFields.Clear();
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (string key in cfg.Naming.FieldKeys)
            {
                if (!seen.Add(key)) continue;          // ignora duplicatas
                var field = _availableNameFields.FirstOrDefault(f => f.Key == key);
                if (field != null) _selectedNameFields.Add(field);
            }
            RefreshSelectedNameList();
        }

        private static void SelectComboByString(SWF.ComboBox combo, string value)
        {
            foreach (var item in combo.Items)
            {
                if (item.ToString() == value)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
        }

        private static bool XmlSave(ExportConfigXml cfg, string path)
        {
            try
            {
                var xs = new XmlSerializer(typeof(ExportConfigXml));
                using var writer = new StreamWriter(path, append: false, System.Text.Encoding.UTF8);
                xs.Serialize(writer, cfg);
                return true;
            }
            catch { return false; }
        }

        private static ExportConfigXml XmlLoad(string path)
        {
            try
            {
                var xs = new XmlSerializer(typeof(ExportConfigXml));
                using var reader = new StreamReader(path, System.Text.Encoding.UTF8);
                return (ExportConfigXml)xs.Deserialize(reader);
            }
            catch { return null; }
        }

        // ─── Folder persistence ───────────────────────────────────────────────
        private static string SettingsFilePath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SL Tools",
                "last_export_dir.txt");

        public static void SaveLastOutputDir(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(SettingsFilePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsFilePath, path);
            }
            catch { }
        }

        private static string LoadLastOutputDir()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                    return File.ReadAllText(SettingsFilePath).Trim();
            }
            catch { }
            return string.Empty;
        }
    }

    public enum ExportFormat
    {
        PDF,
        DWG
    }

    public class PdfExportSettings
    {
        public PDFExportQualityType ExportQuality { get; set; }
        public ColorDepthType ColorDepth { get; set; }
        public RasterQualityType RasterQuality { get; set; }
        public ExportPaperFormat PaperFormat { get; set; }
        public ZoomType ZoomType { get; set; }
        public int ZoomPercentage { get; set; }
        public bool HideScopeBoxes { get; set; }
        public bool HideReferencePlane { get; set; }
        public bool HideCropBoundaries { get; set; }
        public bool HideUnreferencedViewTags { get; set; }

        public static PdfExportSettings CreateDefault()
        {
            return new PdfExportSettings
            {
                ExportQuality = PDFExportQualityType.DPI300,
                ColorDepth = ColorDepthType.Color,
                RasterQuality = RasterQualityType.High,
                PaperFormat = ExportPaperFormat.Default,
                ZoomType = ZoomType.Zoom,
                ZoomPercentage = 100,
                HideScopeBoxes = true,
                HideReferencePlane = true,
                HideCropBoundaries = true,
                HideUnreferencedViewTags = true
            };
        }
    }

    public class DwgExportSettings
    {
        public ACADVersion FileVersion { get; set; }
        public bool MergedViews { get; set; }
        public bool SharedCoords { get; set; }
        public bool ExportingAreas { get; set; }
        public string SetupName { get; set; } = string.Empty;

        public static DwgExportSettings CreateDefault()
        {
            return new DwgExportSettings
            {
                FileVersion = ACADVersion.Default,
                MergedViews = true,
                SharedCoords = false,
                ExportingAreas = false,
                SetupName = string.Empty
            };
        }
    }

    public class ExportNamingSettings
    {
        public string Prefix { get; set; } = string.Empty;
        public string Suffix { get; set; } = string.Empty;
        public string Separator { get; set; } = "-";
        public List<string> FieldKeys { get; set; } = new List<string>();

        public static ExportNamingSettings CreateDefault()
        {
            return new ExportNamingSettings
            {
                Prefix = string.Empty,
                Suffix = string.Empty,
                Separator = "-",
                FieldKeys = new List<string> { "core:number", "core:name" }
            };
        }

        public string BuildName(ViewSheet sheet)
        {
            var parts = new List<string>();
            foreach (string key in FieldKeys)
            {
                string value = GetValue(sheet, key);
                if (!string.IsNullOrWhiteSpace(value))
                    parts.Add(value.Trim());
            }

            string core = parts.Count > 0 ? string.Join(Separator, parts) : (sheet.SheetNumber + Separator + sheet.Name);
            return (Prefix ?? string.Empty) + core + (Suffix ?? string.Empty);
        }

        private static string GetValue(ViewSheet sheet, string key)
        {
            if (key == "core:number") return sheet.SheetNumber ?? string.Empty;
            if (key == "core:name") return sheet.Name ?? string.Empty;

            if (!key.StartsWith("param:", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            string paramName = key.Substring("param:".Length);
            var p = sheet.Parameters.Cast<Parameter>()
                .FirstOrDefault(x => x.Definition != null &&
                                     string.Equals(x.Definition.Name, paramName, StringComparison.OrdinalIgnoreCase));
            if (p == null)
                return string.Empty;

            string s = p.AsString();
            if (!string.IsNullOrWhiteSpace(s)) return s;

            s = p.AsValueString();
            if (!string.IsNullOrWhiteSpace(s)) return s;

            if (p.StorageType == StorageType.Integer) return p.AsInteger().ToString();
            if (p.StorageType == StorageType.Double) return p.AsDouble().ToString("0.###");

            return string.Empty;
        }
    }

    internal class NameFieldItem
    {
        public string Key { get; }
        public string Display { get; }

        public NameFieldItem(string key, string display)
        {
            Key = key;
            Display = display;
        }

        public override string ToString() => Display;
    }
}
