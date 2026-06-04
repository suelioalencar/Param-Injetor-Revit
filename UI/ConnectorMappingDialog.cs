using System;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB.Electrical;
using SharedParamInjector.Models;

namespace SharedParamInjector.UI
{
    /// <summary>
    /// Janela WinForms para mapear parâmetros nativos do conector elétrico
    /// a parâmetros compartilhados disponíveis no arquivo .txt.
    /// </summary>
    public class ConnectorMappingDialog : Form
    {
        // Parâmetros nativos do conector elétrico que suportam associação via API
        public static readonly IReadOnlyList<(string Label, Autodesk.Revit.DB.BuiltInParameter Bip)> NativeParams =
            new List<(string, Autodesk.Revit.DB.BuiltInParameter)>
            {
                ("Tensão",                 Autodesk.Revit.DB.BuiltInParameter.RBS_ELEC_VOLTAGE),
                ("Potência Aparente",      Autodesk.Revit.DB.BuiltInParameter.RBS_ELEC_APPARENT_LOAD),
                ("Fator de potência",      Autodesk.Revit.DB.BuiltInParameter.RBS_ELEC_POWER_FACTOR),
                ("Número de polos",        Autodesk.Revit.DB.BuiltInParameter.RBS_ELEC_NUMBER_OF_POLES),
                ("Classificação de carga", Autodesk.Revit.DB.BuiltInParameter.RBS_ELEC_LOAD_CLASSIFICATION),
            };

        private readonly List<SharedParamEntry> _sharedParams;
        private DataGridView _grid = null!;
        private Button _btnOk = null!;
        private Button _btnCancel = null!;
        private ComboBox _cmbSystemType = null!;

        public List<ConnectorMapping> SelectedMappings { get; private set; } = new();
        public ElectricalSystemType? SelectedSystemType { get; private set; }

        public ConnectorMappingDialog(string familyName, List<SharedParamEntry> sharedParams,
            ElectricalSystemType? currentSystemType = null)
        {
            _sharedParams = sharedParams;
            InitializeComponent(familyName, currentSystemType);
            PopulateGrid();
        }

        private void InitializeComponent(string familyName, ElectricalSystemType? currentSystemType)
        {
            Text = "Conector Elétrico — Associar Parâmetros";
            Size = new Size(750, 500);
            MinimumSize = new Size(620, 440);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.Sizable;

            // ?? Layout principal: TableLayoutPanel com linhas fixas ??
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));  // linha 0: família
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));  // linha 1: tipo de sistema
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));  // linha 2: instrução
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // linha 3: grid
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // linha 4: botões

            // Linha 0 — Nome da família
            var lblFamily = new Label
            {
                Text = "Família:  " + familyName,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 8, 0, 0)
            };
            layout.Controls.Add(lblFamily, 0, 0);

            // Linha 1 — Tipo de sistema
            var panelSysType = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(232, 244, 255)
            };
            var lblSysType = new Label
            {
                Text = "Tipo de sistema:",
                AutoSize = true,
                Location = new Point(10, 12),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            _cmbSystemType = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(130, 9),
                Width = 230
            };
            var sysTypes = new[]
            {
                ("Potência - Balanceada",     ElectricalSystemType.PowerBalanced),
                ("Potência - Não Balanceada", ElectricalSystemType.PowerUnBalanced),
                ("Circuito de Potência",      ElectricalSystemType.PowerCircuit),
            };
            foreach (var (lbl, val) in sysTypes)
                _cmbSystemType.Items.Add(new SysTypeItem(lbl, val));

            if (currentSystemType.HasValue)
                foreach (SysTypeItem item in _cmbSystemType.Items)
                    if (item.Value == currentSystemType.Value) { _cmbSystemType.SelectedItem = item; break; }
            if (_cmbSystemType.SelectedIndex < 0) _cmbSystemType.SelectedIndex = 0;

            panelSysType.Controls.Add(lblSysType);
            panelSysType.Controls.Add(_cmbSystemType);
            layout.Controls.Add(panelSysType, 0, 1);

            // Linha 2 — Instrução
            var lblInfo = new Label
            {
                Text = "Para cada parâmetro nativo do conector, escolha o parâmetro compartilhado correspondente.",
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                Padding = new Padding(10, 4, 0, 0)
            };
            layout.Controls.Add(lblInfo, 0, 2);

            // Linha 3 — Grid
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.LightGray,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EditMode = DataGridViewEditMode.EditOnEnter
            };
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colNative",
                HeaderText = "Parâmetro Nativo do Conector",
                ReadOnly = true,
                FillWeight = 40
            });
            var colShared = new DataGridViewComboBoxColumn
            {
                Name = "colShared",
                HeaderText = "Parâmetro Compartilhado",
                FillWeight = 60,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox,
                FlatStyle = FlatStyle.Flat
            };
            colShared.Items.Add("— não mapear —");
            foreach (var p in _sharedParams.OrderBy(p => p.Name))
                colShared.Items.Add(p.Name);
            _grid.Columns.Add(colShared);
            layout.Controls.Add(_grid, 0, 3);

            // Linha 4 — Botões
            var panelBottom = new Panel { Dock = DockStyle.Fill };
            _btnOk = new Button
            {
                Text = "Aplicar Associações",
                Width = 150,
                Height = 32,
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                Top = 8
            };
            _btnOk.Click += BtnOk_Click;
            _btnCancel = new Button
            {
                Text = "Cancelar",
                DialogResult = DialogResult.Cancel,
                Width = 90,
                Height = 32,
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                Top = 8
            };
            _btnOk.Left = panelBottom.Width - 260;
            _btnCancel.Left = panelBottom.Width - 100;
            _btnOk.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            _btnCancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            panelBottom.Controls.Add(_btnOk);
            panelBottom.Controls.Add(_btnCancel);
            layout.Controls.Add(panelBottom, 0, 4);

            Controls.Add(layout);
            CancelButton = _btnCancel;
        }

        // Mapeamento: fragmento do label nativo ? fragmento esperado no nome do shared param
        private static readonly (string NativeKw, string SharedKw)[] _autoMatch =
        {
            ("Tensão",        "tensão"),
            ("Aparente",       "potência aparente"),
            ("Fator",          "fator de pot"),
            ("polos",          "fases"),
        };

        private void PopulateGrid()
        {
            _grid.Rows.Clear();
            var byName = _sharedParams
                .OrderBy(p => p.Name)
                .ToList();

            foreach (var (label, _) in NativeParams)
            {
                // Tenta achar o melhor shared param para pré-selecionar
                string preselect = "— não mapear —";
                foreach (var (nativeKw, sharedKw) in _autoMatch)
                {
                    if (label.IndexOf(nativeKw, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var match = byName.FirstOrDefault(
                        p => p.Name.IndexOf(sharedKw, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (match != null) { preselect = match.Name; break; }
                }

                int i = _grid.Rows.Add(label, preselect);
                _grid.Rows[i].Cells["colShared"].Value = preselect;
            }
        }

        private void BtnOk_Click(object? sender, EventArgs e)
        {
            var byName = _sharedParams.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
            var mappings = new List<ConnectorMapping>();

            for (int i = 0; i < NativeParams.Count; i++)
            {
                var (label, bip) = NativeParams[i];
                string chosen = _grid.Rows[i].Cells["colShared"].Value?.ToString() ?? "";
                if (string.IsNullOrEmpty(chosen) || chosen == "— não mapear —")
                    continue;

                if (byName.TryGetValue(chosen, out var entry))
                    mappings.Add(new ConnectorMapping { NativeLabel = label, BuiltInParam = bip, SharedParam = entry });
            }

            if (mappings.Count == 0)
            {
                MessageBox.Show("Nenhuma associação foi definida.\nSelecione ao menos um parâmetro compartilhado.",
                    "Atenção", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SelectedMappings = mappings;
            if (_cmbSystemType.SelectedItem is SysTypeItem sti)
                SelectedSystemType = sti.Value;
            DialogResult = DialogResult.OK;
        }

        private sealed class SysTypeItem
        {
            public string Label { get; }
            public ElectricalSystemType Value { get; }
            public SysTypeItem(string label, ElectricalSystemType value) { Label = label; Value = value; }
            public override string ToString() => Label;
        }
    }
}
