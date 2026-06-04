using System;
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
        private readonly string _sharedParamFile;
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
                RowCount = 4
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));  // cabeçalho
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));   // contador + pesquisa
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));

            // ?? Linha 0: cabeçalho ??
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

            panelHeader.Controls.AddRange(new System.Windows.Forms.Control[]
                { lblFam, lblFamName, btnRenameFam, lblType, _cmbTypes, btnRenameType, btnDeleteType });
            layout.Controls.Add(panelHeader, 0, 0);

            // Linha 1: contador + pesquisa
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
            layout.Controls.Add(panelSearch, 0, 1);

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
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colGroup", HeaderText = "Grupo",             ReadOnly = true,  FillWeight = 16 });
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
            _grid.SelectionChanged += (s, e) => UpdateButtonState();
            layout.Controls.Add(_grid, 0, 2);

            // Linha 3: botões
            var panelBtns = new WinPanel { Dock = DockStyle.Fill };

            _btnRename = new Button { Text = "Renomear",           Width = 100, Height = 32, Top = 9, Left = 10,  Enabled = false };
            _btnRename.Click += BtnRename_Click;

            _btnDelete = new Button
            {
                Text = "Excluir selecionados", Width = 160, Height = 32, Top = 9, Left = 120, Enabled = false,
                BackColor = SWColor.FromArgb(255, 220, 220), FlatStyle = FlatStyle.Flat
            };
            _btnDelete.Click += BtnDelete_Click;

            _btnSave = new Button
            {
                Text = "Salvar valores", Width = 120, Height = 32, Top = 9, Left = 292,
                BackColor = SWColor.FromArgb(220, 240, 220), FlatStyle = FlatStyle.Flat
            };
            _btnSave.Click += BtnSave_Click;

            var btnAddParams = new Button
            {
                Text = "+ Adicionar Parâmetros", Width = 160, Height = 32, Top = 9, Left = 424,
                BackColor = SWColor.FromArgb(220, 235, 255), FlatStyle = FlatStyle.Flat
            };
            btnAddParams.Click += (s, e) => OpenInjectDialog();

            var btnLinkConnector = new Button
            {
                Text = "Vincular Conector", Width = 150, Height = 32, Top = 9, Left = 594,
                BackColor = SWColor.FromArgb(255, 245, 220), FlatStyle = FlatStyle.Flat
            };
            btnLinkConnector.Click += (s, e) => OpenConnectorDialog();

            _btnClose = new Button
            {
                Text = "Fechar", Width = 90, Height = 32, Top = 9,
                Anchor = AnchorStyles.Right | AnchorStyles.Top, DialogResult = DialogResult.Cancel
            };
            _btnClose.Left = panelBtns.Width - 100;
            _btnClose.Anchor = AnchorStyles.Right | AnchorStyles.Top;

            panelBtns.Controls.Add(_btnRename);
            panelBtns.Controls.Add(_btnDelete);
            panelBtns.Controls.Add(_btnSave);
            panelBtns.Controls.Add(btnAddParams);
            panelBtns.Controls.Add(btnLinkConnector);
            panelBtns.Controls.Add(_btnClose);
            layout.Controls.Add(panelBtns, 0, 3);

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
                string group = LabelUtils.GetLabelForGroup(fp.Definition.GetGroupTypeId());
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

        private void Grid_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            if (e.ColumnIndex != _grid.Columns["colValue"].Index &&
                e.ColumnIndex != _grid.Columns["colFormula"].Index) return;
            string n = _grid.Rows[e.RowIndex].Tag?.ToString() ?? "";
            // Pot?ncia Ativa ? somente calculada ? bloqueia edi??o manual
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

            // qualquer mudança em Aparente ou FP ? recalcula Ativa
            RecalculatePower();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            _grid.EndEdit();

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
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    string paramName = row.Tag?.ToString();
                    if (string.IsNullOrEmpty(paramName)) continue;

                    FamilyParameter fp = famMan.GetParameters()
                        .FirstOrDefault(p => p.Definition.Name == paramName);
                    if (fp == null) continue;

                    // ?? Escopo ??
                    string newScope   = row.Cells["colScope"].Value?.ToString() ?? "";
                    bool wantsInstance = newScope == "Instância";
                    if (wantsInstance != fp.IsInstance)
                    {
                        try
                        {
                            if (wantsInstance) famMan.MakeInstance(fp);
                            else               famMan.MakeType(fp);
                            // fp pode estar invalidado após MakeInstance/MakeType — rebusca
                            fp = famMan.GetParameters()
                                .FirstOrDefault(p => p.Definition.Name == paramName);
                            if (fp == null) continue;
                            saved++;
                        }
                        catch (Exception ex) { errors.Add(paramName + " (escopo): " + ex.Message); continue; }
                    }

                    // ?? Valor ??
                    if (fp.StorageType == StorageType.ElementId || fp.StorageType == StorageType.None)
                        continue;

                    // ?? Fórmula ??
                    string newFormula = row.Cells["colFormula"].Value?.ToString() ?? "";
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

                    string newValue = row.Cells["colValue"].Value?.ToString() ?? "";
                    if (string.IsNullOrEmpty(newValue)) continue;

                    string originalValue = GetParamValueString(famMan, fp);
                    if (newValue == originalValue) continue;

                    if (fp.IsInstance)
                    {
                        // Instância: não pode usar famMan.Set() — agenda para gravar no projeto
                        instanceValues[paramName] = newValue;
                    }
                    else
                    {
                        // Tipo: grava normalmente no familyDoc
                        try
                        {
                            switch (fp.StorageType)
                            {
                                case StorageType.String:
                                    famMan.Set(fp, newValue); saved++; break;
                                case StorageType.Integer:
                                    if (int.TryParse(newValue, out int iv))
                                    { famMan.Set(fp, iv); saved++; }
                                    else errors.Add(paramName + ": valor inválido para inteiro.");
                                    break;
                                case StorageType.Double:
                                    if (double.TryParse(newValue.Replace(',', '.'),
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
                t.Commit();
            }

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
            if (string.IsNullOrEmpty(_sharedParamFile))
            {
                MessageBox.Show("Caminho do arquivo de parâmetros compartilhados não disponível.",
                    "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var allParams = SharedParamFileParser.Parse(_sharedParamFile);
            using (var dlg = new ParameterSelectionDialog(_familyName, allParams))
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                var selected = dlg.SelectedEntries;
                if (selected.Count == 0) return;

                // Usa o overload que trabalha no familyDoc já aberto,
                // sem fazer EditFamily/LoadFamily — evita invalidar _familyDoc.
                string result = FamilyParamInjector.InjectParametersInOpenDoc(
                    _familyDoc, selected, _sharedParamFile);

                MessageBox.Show(result, "Injetar Parâmetros",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadParams();
            }
        }

        private void OpenConnectorDialog()
        {
            if (_projectDoc == null || string.IsNullOrEmpty(_sharedParamFile))
            {
                MessageBox.Show("Contexto do projeto não disponível.\nAbra pelo comando 'Conector Elétrico'.",
                    "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var allParams = SharedParamFileParser.Parse(_sharedParamFile);
            var currentSysType = ConnectorParamAssociator.ReadSystemType(_familyDoc);
            using (var dlg = new ConnectorMappingDialog(_familyName, allParams, currentSysType))
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                string result = ConnectorParamAssociator.ApplyAssociations(
                    _familyDoc, dlg.SelectedMappings, _sharedParamFile, dlg.SelectedSystemType);
                MessageBox.Show(result, "Vincular Conector",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadParams();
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
    }
}
