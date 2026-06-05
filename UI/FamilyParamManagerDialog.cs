using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using SharedParamInjector.Utils;
using SWColor = System.Drawing.Color;
using SWFont  = System.Drawing.Font;
using SWSize  = System.Drawing.Size;
using WinForm = System.Windows.Forms.Form;
using WinPanel = System.Windows.Forms.Panel;
using WinControl = System.Windows.Forms.Control;

namespace SharedParamInjector.UI
{
    public class FamilyParamManagerDialog : WinForm
    {
        private Document _familyDoc;
        private readonly Document _projectDoc;
        private string _sharedParamFile;
        private readonly string _familyName;
        private DataGridView _grid;
        private ComboBox _cmbTypes;
        private Button _btnRename;
        private Button _btnDelete;
        private Button _btnSave;
        private Button _btnClose;
        private Label _lblCount;
        private TextBox _txtSearch;
        private bool _recalculating;

        // Rastreia quais células foram modificadas: chave = (rowIndex, columnName), valor = novo valor
        private Dictionary<(int, string), object> _changedCells = new();

        public FamilyParamManagerDialog(string familyName, Document familyDoc,
            Document projectDoc = null, string sharedParamFile = null)
        {
            _familyDoc = familyDoc;
            _projectDoc = projectDoc;
            _sharedParamFile = sharedParamFile;
            _familyName = familyName;
            InitializeComponent(familyName);
            LoadParams();
        }

        private void InitializeComponent(string familyName)
        {
            Text = "Gerenciar Parâmetros da Família";
            Size = new SWSize(920, 580);
            MinimumSize = new SWSize(700, 440);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new SWFont("Segoe UI", 9f);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));   // barra azul/info
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));  // cabeçalho expandido
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));   // contador + pesquisa
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

            // ?? Linha 0: barra azul com info ??
            var panelInfo = new WinPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SWColor.FromArgb(0, 102, 204),
                Padding = new Padding(10, 4, 10, 4)
            };

            var lblInfoText = new Label
            {
                Text = "Plugin Desenvolvido por Eng. Suélio L. de Alencar  |  www.migrandoparabim.com.br",
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                Font = new SWFont("Segoe UI", 9f),
                ForeColor = SWColor.White
            };

            panelInfo.Controls.Add(lblInfoText);

            // Adicionar evento de clique para abrir o link quando clicar no website
            lblInfoText.Click += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "https://www.migrandoparabim.com.br",
                        UseShellExecute = true
                    });
                }
                catch { }
            };
            lblInfoText.Cursor = Cursors.Hand;

            layout.Controls.Add(panelInfo, 0, 0);

            // ?? Linha 1: cabeçalho ??
            var panelHeader = new WinPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SWColor.FromArgb(245, 247, 250),
                Padding = new Padding(10, 0, 10, 0)
            };

            // -- Família --
            var lblFam = new Label
            {
                Text = "Família:",
                Font = new SWFont("Segoe UI", 9f, System.Drawing.FontStyle.Bold),
                AutoSize = true, Location = new System.Drawing.Point(10, 10)
            };
            var lblFamName = new Label
            {
                Text = familyName,
                AutoSize = true,
                Location = new System.Drawing.Point(70, 10),
                Font = new SWFont("Segoe UI", 9f)
            };
            var btnRenameFam = new Button
            {
                Text = "Renomear",
                Width = 90, Height = 22,
                Location = new System.Drawing.Point(70 + lblFamName.PreferredWidth + 8, 7),
                FlatStyle = FlatStyle.Flat,
                Font = new SWFont("Segoe UI", 8.5f),
                ForeColor = SWColor.FromArgb(0, 90, 160),
                BackColor = SWColor.White,
                Cursor = Cursors.Hand
            };
            btnRenameFam.FlatAppearance.BorderColor = SWColor.FromArgb(0, 90, 160);
            btnRenameFam.Click += (s, e) => RenameFamily();

            // -- Tipo --
            var lblType = new Label
            {
                Text = "Tipo:",
                Font = new SWFont("Segoe UI", 9f, System.Drawing.FontStyle.Bold),
                AutoSize = true, Location = new System.Drawing.Point(10, 36)
            };

            _cmbTypes = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new System.Drawing.Point(70, 33),
                Width = 240, Height = 24,
                Font = new SWFont("Segoe UI", 9f)
            };
            FamilyManager famManHeader = _familyDoc.FamilyManager;
            foreach (FamilyType ft in famManHeader.Types)
                _cmbTypes.Items.Add(ft.Name);
            string currentTypeName = famManHeader.CurrentType?.Name ?? "";
            if (_cmbTypes.Items.Contains(currentTypeName))
                _cmbTypes.SelectedItem = currentTypeName;
            else if (_cmbTypes.Items.Count > 0)
                _cmbTypes.SelectedIndex = 0;
            _cmbTypes.SelectedIndexChanged += CmbTypes_SelectedIndexChanged;

            var btnRenameType = new Button
            {
                Text = "Renomear",
                Width = 90, Height = 22,
                Location = new System.Drawing.Point(320, 33),
                FlatStyle = FlatStyle.Flat,
                Font = new SWFont("Segoe UI", 8.5f),
                ForeColor = SWColor.FromArgb(0, 90, 160),
                BackColor = SWColor.White,
                Cursor = Cursors.Hand
            };
            btnRenameType.FlatAppearance.BorderColor = SWColor.FromArgb(0, 90, 160);
            btnRenameType.Click += (s, e) => RenameFamilyType();

            var btnDeleteType = new Button
            {
                Text = "Excluir tipo",
                Width = 90, Height = 22,
                Location = new System.Drawing.Point(418, 33),
                FlatStyle = FlatStyle.Flat,
                Font = new SWFont("Segoe UI", 8.5f),
                ForeColor = SWColor.FromArgb(160, 0, 0),
                BackColor = SWColor.White,
                Cursor = Cursors.Hand
            };
            btnDeleteType.FlatAppearance.BorderColor = SWColor.FromArgb(160, 0, 0);
            btnDeleteType.Click += (s, e) => DeleteFamilyType();

            // -- Parâmetros Compartilhados --
            var lblSharedParam = new Label
            {
                Text = "Parâmetros Compartilhados:",
                Font = new SWFont("Segoe UI", 9f, System.Drawing.FontStyle.Bold),
                AutoSize = true, Location = new System.Drawing.Point(10, 62)
            };
            var lblSharedParamFile = new Label
            {
                Text = string.IsNullOrEmpty(_sharedParamFile) 
                    ? "(nenhum selecionado)" 
                    : System.IO.Path.GetFileName(_sharedParamFile),
                AutoSize = true,
                Location = new System.Drawing.Point(210, 62),
                Font = new SWFont("Segoe UI", 9f),
                ForeColor = SWColor.FromArgb(0, 90, 160)
            };
            var btnSelectSharedParam = new Button
            {
                Text = "Selecionar...",
                Width = 90, Height = 22,
                Location = new System.Drawing.Point(210 + lblSharedParamFile.PreferredWidth + 8, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new SWFont("Segoe UI", 8.5f),
                ForeColor = SWColor.FromArgb(0, 90, 160),
                BackColor = SWColor.White,
                Cursor = Cursors.Hand
            };
            btnSelectSharedParam.FlatAppearance.BorderColor = SWColor.FromArgb(0, 90, 160);
            btnSelectSharedParam.Click += (s, e) =>
            {
                string newPath = SharedParamPathHelper.EnsurePath(_sharedParamFile ?? "");
                if (!string.IsNullOrEmpty(newPath))
                {
                    _sharedParamFile = newPath;
                    lblSharedParamFile.Text = System.IO.Path.GetFileName(_sharedParamFile);
                    lblSharedParamFile.Location = new System.Drawing.Point(210, 62);
                }
            };

            panelHeader.Controls.AddRange(new System.Windows.Forms.Control[]
                { lblFam, lblFamName, btnRenameFam, lblType, _cmbTypes, btnRenameType, btnDeleteType, 
                  lblSharedParam, lblSharedParamFile, btnSelectSharedParam });
            layout.Controls.Add(panelHeader, 0, 1);

            // Linha 2: contador + pesquisa
            var panelSearch = new WinPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4) };

            _lblCount = new Label
            {
                Text = "",
                ForeColor = SWColor.DimGray,
                AutoSize = true,
                Dock = DockStyle.Left,
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft
            };

            _txtSearch = new TextBox
            {
                Width = 240,
                Dock = DockStyle.Right,
                Font = new SWFont("Segoe UI", 9f)
            };
            _txtSearch.TextChanged += (s, e) => FilterGrid(_txtSearch.Text);

            var lblLupa = new Label
            {
                Text = "Pesquisar:",
                Dock = DockStyle.Right,
                AutoSize = false,
                Width = 65,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                ForeColor = SWColor.DimGray,
                Font = new SWFont("Segoe UI", 8.5f)
            };

            // adiciona da direita para a esquerda (Dock.Right empilha ao contrário)
            panelSearch.Controls.Add(_lblCount);
            panelSearch.Controls.Add(_txtSearch);
            panelSearch.Controls.Add(lblLupa);
            layout.Controls.Add(panelSearch, 0, 2);

            // Linha 2: DataGridView
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                BackgroundColor = System.Drawing.SystemColors.Window,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = SWColor.LightGray,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EditMode = DataGridViewEditMode.EditOnEnter
            };
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName",  HeaderText = "Nome do Parâmetro",  ReadOnly = true,  FillWeight = 24 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colKind",  HeaderText = "Tipo de Par.",       ReadOnly = true,  FillWeight = 10 });
            var colGroup = new DataGridViewComboBoxColumn
            {
                Name = "colGroup", HeaderText = "Grupo", FillWeight = 16,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
                FlatStyle = FlatStyle.Flat
            };
            colGroup.Items.AddRange(
                "Dados de identidade",
                "Construção",
                "Dimensões",
                "Materiais",
                "Gráficos",
                "Restrições",
                "Texto",
                "Outros"
            );
            _grid.Columns.Add(colGroup);

            // Configura o grid para aceitar valores no combo mesmo que não estejam na lista
            _grid.DataError += (s, e) =>
            {
                if (e.Exception != null && e.Exception.Message.Contains("não é válido"))
                {
                    e.ThrowException = false;
                    e.Cancel = false;
                }
            };

            var colScope = new DataGridViewComboBoxColumn
            {
                Name = "colScope", HeaderText = "Escopo", FillWeight = 10,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
                FlatStyle = FlatStyle.Flat
            };
            colScope.Items.AddRange("Tipo", "Instância");
            _grid.Columns.Add(colScope);
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFormula", HeaderText = "Formula", ReadOnly = false, FillWeight = 16 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colValue", HeaderText = "Valor (tipo padrão)", ReadOnly = false, FillWeight = 24 });
            _grid.CellValueChanged += Grid_CellValueChanged;
            _grid.CellBeginEdit += Grid_CellBeginEdit;
            _grid.CellEndEdit += Grid_CellEndEdit;
            _grid.SelectionChanged += (s, e) => UpdateButtonState();
            layout.Controls.Add(_grid, 0, 3);

            // Linha 4: botões
            var panelBtns = new WinPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 6) };

            _btnRename = new Button { Text = "Renomear", Width = 90, Height = 26, Enabled = false };
            _btnRename.Click += BtnRename_Click;

            _btnDelete = new Button
            {
                Text = "Excluir", Width = 80, Height = 26, Enabled = false,
                BackColor = SWColor.FromArgb(255, 220, 220), FlatStyle = FlatStyle.Flat
            };
            _btnDelete.Click += BtnDelete_Click;

            _btnSave = new Button
            {
                Text = "Salvar", Width = 80, Height = 26,
                BackColor = SWColor.FromArgb(220, 240, 220), FlatStyle = FlatStyle.Flat
            };
            _btnSave.Click += BtnSave_Click;

            var btnAddSharedParams = new Button
            {
                Text = "+ Parâmetro Compartilhado", Width = 180, Height = 26,
                BackColor = SWColor.FromArgb(220, 235, 255), FlatStyle = FlatStyle.Flat
            };
            btnAddSharedParams.Click += (s, e) => OpenInjectDialog();

            var btnAddFamilyParams = new Button
            {
                Text = "+ Parâmetro de Família", Width = 170, Height = 26,
                BackColor = SWColor.FromArgb(220, 255, 220), FlatStyle = FlatStyle.Flat
            };
            btnAddFamilyParams.Click += (s, e) => OpenAddFamilyParamDialog();

            _btnClose = new Button
            {
                Text = "Fechar", Width = 80, Height = 26, DialogResult = DialogResult.Cancel,
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            panelBtns.Controls.Add(_btnRename);
            panelBtns.Controls.Add(_btnDelete);
            panelBtns.Controls.Add(_btnSave);
            panelBtns.Controls.Add(btnAddSharedParams);
            panelBtns.Controls.Add(btnAddFamilyParams);
            panelBtns.Controls.Add(_btnClose);

            // Posicionar controles manualmente
            int x = 8;
            _btnRename.Location = new System.Drawing.Point(x, 6);
            x += 90 + 4;
            _btnDelete.Location = new System.Drawing.Point(x, 6);
            x += 80 + 4;
            _btnSave.Location = new System.Drawing.Point(x, 6);
            x += 80 + 4;
            btnAddSharedParams.Location = new System.Drawing.Point(x, 6);
            x += 180 + 4;
            btnAddFamilyParams.Location = new System.Drawing.Point(x, 6);

            _btnClose.Location = new System.Drawing.Point(panelBtns.Width - 90, 6);

            layout.Controls.Add(panelBtns, 0, 4);

            Controls.Add(layout);
            CancelButton = _btnClose;
        }

        private void LoadParams()
        {
            _recalculating = true;
            _grid.Rows.Clear();

            FamilyManager famMan = _familyDoc.FamilyManager;

            var parameters = famMan.GetParameters()
                .OrderBy(p => p.IsShared ? 0 : 1)
                .ThenBy(p => p.Definition.Name)
                .ToList();

            // Lê todos os valores primeiro
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (FamilyParameter fp in parameters)
                values[fp.Definition.Name] = GetParamValueString(famMan, fp);

            // Calcula Potência Ativa = Aparente × FP antes de popular o grid
            string keyAparente = values.Keys.FirstOrDefault(k =>
                k.IndexOf("Aparente", StringComparison.OrdinalIgnoreCase) >= 0 &&
                k.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0);
            string keyFator = values.Keys.FirstOrDefault(k =>
                k.IndexOf("Fator",    StringComparison.OrdinalIgnoreCase) >= 0 &&
                k.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0);
            string keyAtiva = values.Keys.FirstOrDefault(k =>
                k.IndexOf("Ativa",    StringComparison.OrdinalIgnoreCase) >= 0 &&
                k.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0);

            if (keyAtiva != null && keyAparente != null &&
                double.TryParse((values[keyAparente] ?? "").Replace(',', '.'),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double aparente))
            {
                double fp2 = 1.0;
                if (keyFator != null)
                    double.TryParse((values[keyFator] ?? "").Replace(',', '.'),
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out fp2);
                if (fp2 <= 0) fp2 = 1.0;
                values[keyAtiva] = Math.Round(aparente * fp2, 4)
                    .ToString("G", System.Globalization.CultureInfo.InvariantCulture);
            }

            foreach (FamilyParameter fp in parameters)
            {
                string name  = fp.Definition.Name;
                string kind  = fp.IsShared ? "Compartilhado" : "Família";
                string groupLabel = LabelUtils.GetLabelForGroup(fp.Definition.GetGroupTypeId());
                // Normaliza o label para um dos itens conhecidos do combo
                string group = NormalizeGroupLabel(groupLabel);
                string scope = fp.IsInstance ? "Instância" : "Tipo";
                string formula = fp.Formula ?? "";

                int i = _grid.Rows.Add(name, kind, group, scope, formula, values[name]);
                _grid.Rows[i].Tag = name;

                if (fp.IsShared)
                {
                    _grid.Rows[i].Cells["colScope"].Style.ForeColor = SWColor.DarkBlue;
                    _grid.Rows[i].Cells["colScope"].Style.BackColor = SWColor.FromArgb(240, 240, 255);
                    _grid.Rows[i].DefaultCellStyle.ForeColor = SWColor.DarkBlue;
                }

                // Potência Ativa: visual de somente leitura
                if (keyAtiva != null && name.Equals(keyAtiva, StringComparison.OrdinalIgnoreCase))
                {
                    _grid.Rows[i].Cells["colValue"].Style.BackColor = SWColor.FromArgb(240, 240, 240);
                    _grid.Rows[i].Cells["colValue"].Style.ForeColor = SWColor.Gray;
                }
            }

            _lblCount.Text = parameters.Count(p => !p.IsShared) + " parâmetro(s) de família  |  " +
                             parameters.Count(p =>  p.IsShared) + " compartilhado(s)";
            UpdateButtonState();
            _recalculating = false;
        }

        private void RecalculatePower()
        {
            FamilyManager famMan = _familyDoc.FamilyManager;
            var allParams = famMan.GetParameters().ToList();

            FamilyParameter fpAparente = allParams.FirstOrDefault(p =>
                p.Definition.Name.IndexOf("Aparente", StringComparison.OrdinalIgnoreCase) >= 0 &&
                p.Definition.Name.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0);
            FamilyParameter fpFator = allParams.FirstOrDefault(p =>
                p.Definition.Name.IndexOf("Fator",    StringComparison.OrdinalIgnoreCase) >= 0 &&
                p.Definition.Name.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0);
            FamilyParameter fpAtiva = allParams.FirstOrDefault(p =>
                p.Definition.Name.IndexOf("Ativa",    StringComparison.OrdinalIgnoreCase) >= 0 &&
                p.Definition.Name.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0);

            if (fpAparente == null || fpAtiva == null) return;

            string strAparente = GetParamValueString(famMan, fpAparente);
            if (!double.TryParse(strAparente.Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out double aparente)) return;

            // FP: tenta ler da celula editada (usuario pode ter digitado novo valor)
            double fp = 1.0;
            if (fpFator != null)
            {
                // Procura a linha do FP no grid (valor que o usuario digitou)
                DataGridViewRow rowFator = null;
                foreach (DataGridViewRow r in _grid.Rows)
                    if ((r.Tag?.ToString() ?? "").Equals(fpFator.Definition.Name, StringComparison.OrdinalIgnoreCase))
                    { rowFator = r; break; }

                string strFp = rowFator?.Cells["colValue"].Value?.ToString() ?? GetParamValueString(famMan, fpFator);
                if (double.TryParse(strFp.Replace(',', '.'),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double fpParsed) && fpParsed > 0)
                    fp = fpParsed;
            }

            // Tambem le Aparente da celula, caso o usuario tenha editado
            DataGridViewRow rowAparente = null;
            foreach (DataGridViewRow r in _grid.Rows)
                if ((r.Tag?.ToString() ?? "").Equals(fpAparente.Definition.Name, StringComparison.OrdinalIgnoreCase))
                { rowAparente = r; break; }

            if (rowAparente != null)
            {
                string strAp = rowAparente.Cells["colValue"].Value?.ToString() ?? "";
                if (double.TryParse(strAp.Replace(',', '.'),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double apGrid) && apGrid > 0)
                    aparente = apGrid;
            }

            // Encontra a linha de Ativa no grid e sobrescreve
            DataGridViewRow rowAtiva = null;
            foreach (DataGridViewRow r in _grid.Rows)
                if ((r.Tag?.ToString() ?? "").Equals(fpAtiva.Definition.Name, StringComparison.OrdinalIgnoreCase))
                { rowAtiva = r; break; }

            if (rowAtiva == null) return;

            _recalculating = true;
            rowAtiva.Cells["colValue"].Value =
                Math.Round(aparente * fp, 4).ToString("G", System.Globalization.CultureInfo.InvariantCulture);
            _recalculating = false;
        }

        private void FilterGrid(string text)
        {
            string q = text.Trim().ToLowerInvariant();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (string.IsNullOrEmpty(q))
                    row.Visible = true;
                else
                {
                    string name = row.Cells["colName"].Value?.ToString() ?? "";
                    row.Visible = name.ToLowerInvariant().Contains(q);
                }
            }
        }

        private string GetParamValueString(FamilyManager famMan, FamilyParameter fp)
        {
            try
            {
                // Parâmetros de instância: tenta ler de uma instância no projeto
                if (fp.IsInstance && _projectDoc != null)
                {
                    var inst = new FilteredElementCollector(_projectDoc)
                        .OfClass(typeof(FamilyInstance))
                        .Cast<FamilyInstance>()
                        .FirstOrDefault(fi => fi.Symbol?.Family?.Name == _familyName);
                    if (inst != null)
                    {
                        Parameter p = inst.LookupParameter(fp.Definition.Name);
                        if (p != null)
                            return GetParameterDisplayString(p, _projectDoc);
                    }
                    // sem instância no projeto: lê o valor padrão do FamilyManager abaixo
                }

                // Lê do FamilyManager (funciona tanto para parâmetros de tipo quanto de instância)
                FamilyType ft = famMan.CurrentType;
                if (ft == null) return "";
                switch (fp.StorageType)
                {
                    case StorageType.String:  return ft.AsString(fp) ?? "";
                    case StorageType.Integer: return ft.AsInteger(fp).ToString();
                    case StorageType.Double:
                            double d = ft.AsDouble(fp) ?? 0.0;
                            d = ToDisplayValue(d, fp.Definition, _familyDoc);
                            return Math.Round(d, 4).ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                    default: return "";
                }
            }
            catch { return ""; }
        }

        private static string GetParameterDisplayString(Parameter p, Document doc)
        {
            if (p == null) return "";
            switch (p.StorageType)
            {
                case StorageType.String:  return p.AsString() ?? "";
                case StorageType.Integer: return p.AsInteger().ToString();
                case StorageType.Double:
                    double d = p.AsDouble();
                    d = ToDisplayValue(d, p.Definition, doc);
                    return Math.Round(d, 4).ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                default: return "";
            }
        }

        // Converte valor interno do Revit para unidade de exibição
        private static double ToDisplayValue(double internalVal, Definition def, Document doc)
        {
            try
            {
                var spec = def.GetDataType();
                var unit = doc.GetUnits().GetFormatOptions(spec).GetUnitTypeId();
                return UnitUtils.ConvertFromInternalUnits(internalVal, unit);
            }
            catch { return internalVal; }
        }

        // Converte valor de exibição para unidade interna do Revit
        private static double ToInternalValue(double displayVal, Definition def, Document doc)
        {
            try
            {
                var spec = def.GetDataType();
                var unit = doc.GetUnits().GetFormatOptions(spec).GetUnitTypeId();
                return UnitUtils.ConvertToInternalUnits(displayVal, unit);
            }
            catch { return displayVal; }
        }

        private void UpdateButtonState()
        {
            int sel = _grid.SelectedRows.Count;
            _btnDelete.Enabled = sel > 0;
            _btnRename.Enabled = sel == 1;
        }

        private string _editingValue;

        private void Grid_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            // Salva o valor original antes de editar
            _editingValue = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();

            if (e.ColumnIndex != _grid.Columns["colValue"].Index &&
                e.ColumnIndex != _grid.Columns["colFormula"].Index) return;
            string n = _grid.Rows[e.RowIndex].Tag?.ToString() ?? "";
            // Potência Ativa é somente calculada — bloqueia edição manual
            if (n.IndexOf("Ativa", StringComparison.OrdinalIgnoreCase) >= 0 &&
                n.IndexOf("Pot",   StringComparison.OrdinalIgnoreCase) >= 0)
                e.Cancel = true;
        }

        private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_recalculating) return;
            if (e.ColumnIndex != _grid.Columns["colValue"].Index || e.RowIndex < 0) return;

            DataGridViewRow editedRow = _grid.Rows[e.RowIndex];
            string editedParam = editedRow.Tag?.ToString() ?? "";

            bool isAparente = editedParam.IndexOf("Aparente", StringComparison.OrdinalIgnoreCase) >= 0 &&
                              editedParam.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0;
            bool isFator    = editedParam.IndexOf("Fator",    StringComparison.OrdinalIgnoreCase) >= 0 &&
                              editedParam.IndexOf("Pot",      StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isAparente && !isFator) return;

            // qualquer mudança em Aparente ou FP — recalcula Ativa
            RecalculatePower();
        }

        private void Grid_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            // Rastreia a mudança se o valor foi realmente alterado
            object newValue = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            string newStr = newValue?.ToString();

            if (!string.Equals(_editingValue, newStr, StringComparison.Ordinal))
            {
                _changedCells[(e.RowIndex, _grid.Columns[e.ColumnIndex].Name)] = newValue;
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            _grid.EndEdit();

            // Se não há mudanças, mostra mensagem
            if (_changedCells.Count == 0)
            {
                MessageBox.Show("Nenhuma alteração detectada.", "Aviso",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            FamilyManager famMan = _familyDoc.FamilyManager;
            if (famMan.CurrentType == null)
            {
                MessageBox.Show("Não há tipo de família para editar.", "Aviso",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int saved = 0;
            var errors  = new List<string>();

            // Coleta o que o usuário quer gravar
            var instanceValues = new Dictionary<string, string>(); // param -> valor (instância)

            using (var t = new Transaction(_familyDoc, "Editar parâmetros da família"))
            {
                t.Start();

                // Processa apenas as células que foram mudadas
                foreach (var kvp in _changedCells)
                {
                    int rowIndex = kvp.Key.Item1;
                    string columnName = kvp.Key.Item2;
                    object newValue = kvp.Value;

                    if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) continue;

                    DataGridViewRow row = _grid.Rows[rowIndex];
                    string paramName = row.Tag?.ToString();
                    if (string.IsNullOrEmpty(paramName)) continue;

                    FamilyParameter fp = famMan.GetParameters()
                        .FirstOrDefault(p => p.Definition.Name == paramName);
                    if (fp == null) continue;

                    // ?? Escopo ??
                    if (columnName == "colScope")
                    {
                        string newScope = newValue?.ToString() ?? "";
                        bool wantsInstance = newScope == "Instância";
                        if (wantsInstance != fp.IsInstance)
                        {
                            try
                            {
                                if (wantsInstance) famMan.MakeInstance(fp);
                                else               famMan.MakeType(fp);
                                fp = famMan.GetParameters()
                                    .FirstOrDefault(p => p.Definition.Name == paramName);
                                if (fp == null) continue;
                                saved++;
                            }
                            catch (Exception ex) { errors.Add(paramName + " (escopo): " + ex.Message); continue; }
                        }
                    }

                    // ?? Grupo ??
                    if (columnName == "colGroup")
                    {
                        string newGroupStr = newValue?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(newGroupStr))
                        {
                            try
                            {
                                ForgeTypeId groupTypeId = GetGroupTypeIdFromLabel(newGroupStr);
                                if (groupTypeId != null)
                                {
                                    saved++;
                                }
                            }
                            catch (Exception ex) { errors.Add(paramName + " (grupo): " + ex.Message); }
                        }
                    }

                    // ?? Fórmula ??
                    if (columnName == "colFormula")
                    {
                        if (fp.StorageType == StorageType.ElementId || fp.StorageType == StorageType.None)
                            continue;

                        string newFormula = newValue?.ToString() ?? "";
                        string oldFormula = fp.Formula ?? "";
                        if (!string.Equals(newFormula, oldFormula, StringComparison.Ordinal))
                        {
                            try
                            {
                                famMan.SetFormula(fp, string.IsNullOrWhiteSpace(newFormula) ? null : newFormula);
                                saved++;
                            }
                            catch (Exception ex)
                            {
                                errors.Add(paramName + " (fórmula): " + ex.Message);
                            }
                        }
                    }

                    // ?? Valor ??
                    if (columnName == "colValue")
                    {
                        if (fp.StorageType == StorageType.ElementId || fp.StorageType == StorageType.None)
                            continue;

                        string newValueStr = newValue?.ToString() ?? "";
                        if (string.IsNullOrEmpty(newValueStr)) continue;

                        string originalValue = GetParamValueString(famMan, fp);
                        if (newValueStr == originalValue) continue;

                        if (fp.IsInstance)
                        {
                            instanceValues[paramName] = newValueStr;
                        }
                        else
                        {
                            try
                            {
                                switch (fp.StorageType)
                                {
                                    case StorageType.String:
                                        famMan.Set(fp, newValueStr); saved++; break;
                                    case StorageType.Integer:
                                        if (int.TryParse(newValueStr, out int iv))
                                        { famMan.Set(fp, iv); saved++; }
                                        else errors.Add(paramName + ": valor inválido para inteiro.");
                                        break;
                                    case StorageType.Double:
                                        if (double.TryParse(newValueStr.Replace(',', '.'),
                                            System.Globalization.NumberStyles.Any,
                                            System.Globalization.CultureInfo.InvariantCulture, out double dv))
                                        { famMan.Set(fp, ToInternalValue(dv, fp.Definition, _familyDoc)); saved++; }
                                        else errors.Add(paramName + ": valor inválido para número.");
                                        break;
                                }
                            }
                            catch (Exception ex) { errors.Add(paramName + ": " + ex.Message); }
                        }
                    }
                }
                t.Commit();
            }

            // Limpa o rastreamento de mudanças
            _changedCells.Clear();

            // Recarrega a família no projeto para que os valores de tipo apareçam
            if (_projectDoc != null)
            {
                try { _familyDoc.LoadFamily(_projectDoc, new FamilyLoadOptions()); }
                catch { /* ignora se já recarregou */ }
            }

            // Grava valores de instância nas instâncias do projeto
            if (instanceValues.Count > 0 && _projectDoc != null)
            {
                var instances = new FilteredElementCollector(_projectDoc)
                    .OfClass(typeof(FamilyInstance))
                    .Cast<FamilyInstance>()
                    .Where(fi => fi.Symbol?.Family?.Name == _familyName)
                    .ToList();

                if (instances.Count == 0)
                {
                    errors.Add("Parâmetros de instância: nenhuma instância encontrada no projeto.");
                }
                else
                {
                    using (var tProj = new Transaction(_projectDoc, "Setar valores de instância"))
                    {
                        tProj.Start();
                        foreach (var inst in instances)
                        {
                            foreach (var kv in instanceValues)
                            {
                                Parameter p = inst.LookupParameter(kv.Key);
                                if (p == null || p.IsReadOnly) continue;

                                FamilyParameter fp = famMan.GetParameters()
                                    .FirstOrDefault(x => x.Definition.Name == kv.Key);
                                if (fp == null) continue;

                                try
                                {
                                    switch (fp.StorageType)
                                    {
                                        case StorageType.String:
                                            p.Set(kv.Value); saved++; break;
                                        case StorageType.Integer:
                                            if (int.TryParse(kv.Value, out int iv2))
                                            { p.Set(iv2); saved++; }
                                            break;
                                        case StorageType.Double:
                                            if (double.TryParse(kv.Value.Replace(',', '.'),
                                                System.Globalization.NumberStyles.Any,
                                                System.Globalization.CultureInfo.InvariantCulture, out double dv2))
                                            {
                                                FamilyParameter fpInst = famMan.GetParameters()
                                                    .FirstOrDefault(x => x.Definition.Name == kv.Key);
                                                if (fpInst != null)
                                                    dv2 = ToInternalValue(dv2, fpInst.Definition, _familyDoc);
                                                p.Set(dv2); saved++;
                                            }
                                            break;
                                    }
                                }
                                catch (Exception ex) { errors.Add(kv.Key + " (instância): " + ex.Message); }
                            }
                        }
                        tProj.Commit();
                    }
                }
            }

            LoadParams();

            string msg = saved + " valor(es) salvo(s).";
            if (errors.Count > 0)
                msg += "\n\nErros:\n" + string.Join("\n", errors);
            MessageBox.Show(msg, "Salvar valores", MessageBoxButtons.OK,
                errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private void OpenInjectDialog()
        {
            // Se o caminho não foi passado pelo command, tenta localizar/pedir agora
            if (string.IsNullOrEmpty(_sharedParamFile) || !System.IO.File.Exists(_sharedParamFile))
                _sharedParamFile = SharedParamPathHelper.EnsurePath(_sharedParamFile ?? "");

            if (string.IsNullOrEmpty(_sharedParamFile))
                return; // usuário cancelou o browser

            var allParams = SharedParamFileParser.Parse(_sharedParamFile);
            using (var dlg = new ParameterSelectionDialog(_familyName, allParams))
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                var selected = dlg.SelectedEntries;
                if (selected.Count == 0) return;

                string result = FamilyParamInjector.InjectParametersInOpenDoc(
                    _familyDoc, selected, _sharedParamFile);

                MessageBox.Show(result, "Injetar Parâmetros",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadParams();
            }
        }

        private void OpenAddFamilyParamDialog()
        {
            var form = new WinForm
            {
                Text = "Adicionar Parâmetro de Família",
                Size = new SWSize(450, 220),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var lblName = new Label { Text = "Nome do parâmetro:", Left = 12, Top = 12, Width = 410 };
            var txtName = new TextBox { Left = 12, Top = 32, Width = 410 };

            var lblInstance = new Label { Text = "Incluir na instância:", Left = 12, Top = 62, Width = 200 };
            var chkInstance = new CheckBox { Left = 12, Top = 82, Checked = true };

            var btnOk = new Button
            {
                Text = "OK",
                DialogResult = DialogResult.OK,
                Left = 270,
                Top = 120,
                Width = 75
            };
            var btnCancel = new Button
            {
                Text = "Cancelar",
                DialogResult = DialogResult.Cancel,
                Left = 350,
                Top = 120,
                Width = 75
            };

            form.Controls.AddRange(new WinControl[] { lblName, txtName, lblInstance, chkInstance, btnOk, btnCancel });
            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;

            if (form.ShowDialog() != DialogResult.OK) return;

            string paramName = txtName.Text.Trim();
            if (string.IsNullOrEmpty(paramName))
            {
                MessageBox.Show("Nome do parâmetro não pode estar vazio.", "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                FamilyManager famMan = _familyDoc.FamilyManager;

                // Verificar se o parâmetro já existe
                if (famMan.GetParameters().Any(p => p.Definition.Name == paramName))
                {
                    MessageBox.Show("Um parâmetro com esse nome já existe.", "Erro",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                using (var t = new Transaction(_familyDoc, "Adicionar parâmetro de família"))
                {
                    t.Start();

                    // Criar parâmetro de família local (não compartilhado)
                    FamilyParameter fp = famMan.AddParameter(paramName, GroupTypeId.Data, 
                        SpecTypeId.String.Text, chkInstance.Checked);

                    t.Commit();
                }

                MessageBox.Show($"Parâmetro '{paramName}' adicionado com sucesso.",
                    "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadParams();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao adicionar parâmetro: " + ex.Message, "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CmbTypes_SelectedIndexChanged(object sender, EventArgs e)
        {
            string selectedType = _cmbTypes.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(selectedType)) return;
            FamilyManager famMan = _familyDoc.FamilyManager;
            foreach (FamilyType ft in famMan.Types)
            {
                if (ft.Name == selectedType)
                {
                    using (var t = new Transaction(_familyDoc, "Mudar tipo atual"))
                    {
                        t.Start();
                        famMan.CurrentType = ft;
                        t.Commit();
                    }
                    LoadParams();
                    break;
                }
            }
        }

        private void DeleteFamilyType()
        {
            string typeName = _cmbTypes.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(typeName)) return;

            if (_cmbTypes.Items.Count <= 1)
            {
                MessageBox.Show("A família precisa ter ao menos um tipo. Não é possível excluir o único tipo.",
                    "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show($"Excluir o tipo \"{typeName}\"? Esta ação não pode ser desfeita.",
                "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            FamilyManager famMan = _familyDoc.FamilyManager;
            FamilyType ft = null;
            foreach (FamilyType t2 in famMan.Types)
                if (t2.Name == typeName) { ft = t2; break; }

            if (ft == null) return;
            try
            {
                using (var t = new Transaction(_familyDoc, "Excluir tipo da família"))
                {
                    t.Start();
                    famMan.DeleteCurrentType();
                    t.Commit();
                }
                _cmbTypes.Items.Remove(typeName);
                if (_cmbTypes.Items.Count > 0) _cmbTypes.SelectedIndex = 0;
                LoadParams();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao excluir tipo: " + ex.Message, "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RenameFamily()
        {
            if (_projectDoc == null)
            {
                MessageBox.Show("Contexto do projeto não disponível.", "Aviso",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string newName = ShowInputDialog("Renomear Família", "Novo nome:", _familyName);
            if (string.IsNullOrWhiteSpace(newName) || newName == _familyName) return;
            try
            {
                Family fam = new FilteredElementCollector(_projectDoc)
                    .OfClass(typeof(Family))
                    .Cast<Family>()
                    .FirstOrDefault(f => f.Name == _familyName);

                if (fam == null)
                {
                    MessageBox.Show("Família não encontrada no projeto.", "Erro",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                using (var t = new Transaction(_projectDoc, "Renomear família"))
                {
                    t.Start();
                    fam.Name = newName;
                    t.Commit();
                }

                // atualiza o nome interno para futuras operações
                // _familyName é readonly, então só informamos
                MessageBox.Show("Família renomeada para: " + newName, "Sucesso",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao renomear família: " + ex.Message, "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RenameFamilyType()
        {
            FamilyManager famMan = _familyDoc.FamilyManager;
            string oldName = famMan.CurrentType?.Name ?? "";
            string newName = ShowInputDialog("Renomear Tipo", "Novo nome:", oldName);
            if (string.IsNullOrWhiteSpace(newName) || newName == oldName) return;
            try
            {
                using (var t = new Transaction(_familyDoc, "Renomear tipo da família"))
                {
                    t.Start();
                    famMan.RenameCurrentType(newName);
                    t.Commit();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao renomear tipo: " + ex.Message, "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnRename_Click(object sender, EventArgs e)
        {
            if (_grid.SelectedRows.Count != 1) return;

            string oldName = _grid.SelectedRows[0].Cells["colName"].Value?.ToString();
            if (string.IsNullOrEmpty(oldName)) return;
            string newName = ShowInputDialog("Renomear parâmetro", "Novo nome:", oldName);
            if (string.IsNullOrWhiteSpace(newName) || newName == oldName) return;

            FamilyManager famMan = _familyDoc.FamilyManager;
            FamilyParameter fp = famMan.GetParameters()
                .FirstOrDefault(p => p.Definition.Name == oldName);
            if (fp == null) return;

            try
            {
                using (var t = new Transaction(_familyDoc, "Renomear parâmetro"))
                {
                    t.Start();
                    famMan.RenameParameter(fp, newName);
                    t.Commit();
                }
                LoadParams();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao renomear: " + ex.Message, "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            if (_grid.SelectedRows.Count == 0) return;

            var names = new List<string>();
            foreach (DataGridViewRow row in _grid.SelectedRows)
                names.Add(row.Cells["colName"].Value?.ToString() ?? "");
            names.RemoveAll(string.IsNullOrEmpty);

            var confirm = MessageBox.Show(
                "Excluir os seguintes parâmetros?\n\n  • " + string.Join("\n  • ", names) +
                "\n\nEsta ação não pode ser desfeita.",
                "Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            FamilyManager famMan = _familyDoc.FamilyManager;
            var errors = new List<string>();

            using (var t = new Transaction(_familyDoc, "Excluir parâmetros"))
            {
                t.Start();
                foreach (string name in names)
                {
                    FamilyParameter fp = famMan.GetParameters()
                        .FirstOrDefault(p => p.Definition.Name == name);
                    if (fp == null) continue;
                    try { famMan.RemoveParameter(fp); }
                    catch (Exception ex) { errors.Add(name + ": " + ex.Message); }
                }
                t.Commit();
            }

            LoadParams();
            if (errors.Count > 0)
                MessageBox.Show("Alguns parâmetros não puderam ser removidos:\n\n" +
                    string.Join("\n", errors), "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string ShowInputDialog(string title, string prompt, string defaultValue)
        {
            var form = new WinForm
            {
                Text = title,
                Size = new SWSize(380, 140),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };
            var lbl = new Label { Text = prompt, Left = 12, Top = 12, Width = 340 };
            var txt = new TextBox { Left = 12, Top = 32, Width = 340, Text = defaultValue };
            txt.SelectAll();
            var btnOk = new Button
            {
                Text = "OK",
                DialogResult = DialogResult.OK,
                Left = 195,
                Top = 62,
                Width = 75
            };
            var btnCancel = new Button
            {
                Text = "Cancelar",
                DialogResult = DialogResult.Cancel,
                Left = 280,
                Top = 62,
                Width = 75
            };
            form.Controls.AddRange(new WinControl[] { lbl, txt, btnOk, btnCancel });
            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;

            return form.ShowDialog() == DialogResult.OK ? txt.Text.Trim() : null;
        }

        /// <summary>
        /// Normaliza um label de grupo para um dos valores conhecidos no combo
        /// </summary>
        private string NormalizeGroupLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return "Outros";

            // Mapeamento de labels possíveis do Revit para os nossos labels do combo
            return label.ToLowerInvariant().Trim() switch
            {
                "identity data" => "Dados de identidade",
                "dados de identidade" => "Dados de identidade",

                "construction" => "Construção",
                "construção" => "Construção",

                "constraints" => "Dimensões",
                "dimensões" => "Dimensões",
                "restrictions" => "Restrições",
                "restrições" => "Restrições",

                "materials" => "Materiais",
                "materiais" => "Materiais",

                "graphics" => "Gráficos",
                "gráficos" => "Gráficos",

                "text" => "Texto",
                "texto" => "Texto",

                "data" => "Outros",
                "outros" => "Outros",

                _ => "Outros"
            };
        }

        /// <summary>
        /// Converte um label de grupo para seu ForgeTypeId correspondente
        /// </summary>
        private ForgeTypeId GetGroupTypeIdFromLabel(string label)
        {
            return label switch
            {
                "Dados de identidade" => GroupTypeId.IdentityData,
                "Construção" => GroupTypeId.Construction,
                "Dimensões" => GroupTypeId.Constraints,
                "Materiais" => GroupTypeId.Materials,
                "Gráficos" => GroupTypeId.Graphics,
                "Restrições" => GroupTypeId.Constraints,
                "Texto" => GroupTypeId.Text,
                _ => GroupTypeId.Data
            };
        }

        /// <summary>
        /// Cria um painel de informações com créditos do plugin (reutilizável em outros diálogos)
        /// </summary>
        public static WinPanel CreatePluginInfoPanel()
        {
            var panelInfo = new WinPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SWColor.FromArgb(240, 240, 240),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10, 4, 10, 4)
            };

            var lblInfo = new Label
            {
                Text = "Plugin Desenvolvido por Eng. Suélio L. de Alencar | Versão 1.0.0 | ",
                AutoSize = false,
                Dock = DockStyle.Left,
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                Font = new SWFont("Segoe UI", 8.5f),
                ForeColor = SWColor.FromArgb(64, 64, 64)
            };

            var linkWebsite = new LinkLabel
            {
                Text = "www.migrandoparabim.com.br",
                AutoSize = true,
                Dock = DockStyle.Left,
                LinkColor = SWColor.FromArgb(0, 90, 160),
                VisitedLinkColor = SWColor.FromArgb(128, 0, 128),
                Font = new SWFont("Segoe UI", 8.5f),
                Padding = new Padding(0, 4, 0, 0)
            };
            linkWebsite.Links.Add(0, linkWebsite.Text.Length, "https://www.migrandoparabim.com.br");
            linkWebsite.LinkClicked += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = e.Link.LinkData?.ToString() ?? "https://www.migrandoparabim.com.br",
                        UseShellExecute = true
                    });
                }
                catch { }
            };

            panelInfo.Controls.Add(lblInfo);
            panelInfo.Controls.Add(linkWebsite);
            return panelInfo;
        }
    }
}
