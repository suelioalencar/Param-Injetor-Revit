using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SharedParamInjector.Models;

namespace SharedParamInjector.UI
{
    /// <summary>
    /// Janela WinForms para seleção de parâmetros a injetar.
    /// Exibe checkboxes para cada parâmetro e radio buttons Tipo/Instância por linha.
    /// </summary>
    public class ParameterSelectionDialog : Form
    {
        private readonly List<SharedParamEntry> _entries;
        private DataGridView _grid = null!;
        private Button _btnOk = null!;
        private Button _btnCancel = null!;
        private Button _btnSelectAll = null!;
        private Button _btnDeselectAll = null!;
        private Button _btnApplyLoads = null!;
        private Label _lblFamilyName = null!;
        private Label _lblCount = null!;

        public List<SharedParamEntry> SelectedEntries { get; private set; } = new();

        public ParameterSelectionDialog(string familyName, List<SharedParamEntry> entries)
        {
            _entries = entries;
            InitializeComponent(familyName);
            PopulateGrid();
        }

        private void InitializeComponent(string familyName)
        {
            Text = "Injetar Parâmetros Compartilhados";
            Size = new Size(680, 580);
            MinimumSize = new Size(580, 400);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.Sizable;

            // ── Label família ──
            _lblFamilyName = new Label
            {
                Text = $"Família selecionada:  {familyName}",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(8, 6, 0, 0)
            };

            // ── Label contador ──
            _lblCount = new Label
            {
                Text = $"{_entries.Count} parâmetros disponíveis no arquivo",
                Dock = DockStyle.Top,
                Height = 24,
                ForeColor = Color.Gray,
                Padding = new Padding(10, 0, 0, 0)
            };

            // ── Grid ──
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.LightGray,
            };

            // Coluna: Selecionar
            _grid.Columns.Add(new DataGridViewCheckBoxColumn
            {
                Name = "colSelect",
                HeaderText = "Adicionar",
                Width = 72,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                FillWeight = 1
            });

            // Coluna: Nome
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colName",
                HeaderText = "Nome do Parâmetro",
                ReadOnly = true,
                FillWeight = 45
            });

            // Coluna: Tipo de dado
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colDataType",
                HeaderText = "Tipo de Dado",
                ReadOnly = true,
                FillWeight = 18
            });

            // Coluna: Grupo de parâmetro
            var colGroup = new DataGridViewComboBoxColumn
            {
                Name = "colGroup",
                HeaderText = "Grupo",
                FillWeight = 20,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox
            };
            colGroup.Items.AddRange(
                "Dados",
                "Dados de identidade",
                "Texto",
                "Construção",
                "Dimensões",
                "Materiais e acabamentos",
                "Restrições",
                "Gráficos");
            _grid.Columns.Add(colGroup);

            // Coluna: Tipo ou Instância (ComboBox)
            var colScope = new DataGridViewComboBoxColumn
            {
                Name = "colScope",
                HeaderText = "Escopo",
                FillWeight = 17,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox
            };
            colScope.Items.AddRange("Tipo", "Instância");
            _grid.Columns.Add(colScope);

            _grid.CellValueChanged += Grid_CellValueChanged;
            _grid.CurrentCellDirtyStateChanged += Grid_CurrentCellDirtyStateChanged;

            // ── Painel de botões de seleção ──
            var panelActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 34,
                Padding = new Padding(6, 4, 0, 0),
                FlowDirection = FlowDirection.LeftToRight
            };

            _btnSelectAll   = new Button { Text = "Selecionar todos", AutoSize = true };
            _btnDeselectAll = new Button { Text = "Desmarcar todos",  AutoSize = true };
            _btnApplyLoads  = new Button { Text = "Aplicar cargas",   AutoSize = true };
            _btnSelectAll.Click   += (_, __) => SetAllChecked(true);
            _btnDeselectAll.Click += (_, __) => SetAllChecked(false);
            _btnApplyLoads.Click  += (_, __) => ApplyLoadPreset();
            panelActions.Controls.Add(_btnSelectAll);
            panelActions.Controls.Add(_btnDeselectAll);
            panelActions.Controls.Add(_btnApplyLoads);

            // ── Painel inferior OK / Cancelar ──
            var panelBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                Padding = new Padding(0, 6, 12, 0)
            };

            _btnOk = new Button
            {
                Text = "Injetar Parâmetros",
                DialogResult = DialogResult.OK,
                Width = 150,
                Height = 32,
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };
            _btnOk.Location = new Point(panelBottom.Width - 320, 6);
            _btnOk.Anchor = AnchorStyles.Right | AnchorStyles.Top;

            _btnCancel = new Button
            {
                Text = "Cancelar",
                DialogResult = DialogResult.Cancel,
                Width = 90,
                Height = 32,
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };
            _btnCancel.Location = new Point(panelBottom.Width - 100, 6);
            _btnCancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;

            panelBottom.Controls.Add(_btnOk);
            panelBottom.Controls.Add(_btnCancel);

            // ── Separador visual ──
            var sep = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.LightGray
            };

            // Monta hierarquia
            Controls.Add(_grid);
            Controls.Add(panelActions);
            Controls.Add(_lblCount);
            Controls.Add(_lblFamilyName);
            Controls.Add(sep);
            Controls.Add(panelBottom);

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
        }

        private void PopulateGrid()
        {
            _grid.Rows.Clear();
            foreach (var entry in _entries)
            {
                int rowIdx = _grid.Rows.Add(
                    false,              // colSelect
                    entry.Name,         // colName
                    entry.DataType,     // colDataType
                    "Dados",           // colGroup — padrão
                    "Instância"         // colScope — padrão = Instância
                );
                _grid.Rows[rowIdx].Tag = entry;
            }
        }

        private void Grid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
        {
            // Força commit imediato de checkbox e combobox
            if (_grid.IsCurrentCellDirty)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }

        private void Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            // Nenhuma ação extra necessária; lemos os valores no OK
        }

        // Nomes (ou fragmentos) dos parâmetros de carga elétrica a pré-selecionar
        private static readonly string[] LoadParamKeywords =
        {
            "Fator de Pot",   // Fator de Potência
            "Fase",           // Nº de Fases
            "Aparente",       // Potência Aparente (VA)
            "Ativa",          // Potência Ativa (W)
            "Tens",           // Tensão (V)
            "Tipo de Carga"   // Tipo de Carga
        };

        private void ApplyLoadPreset()
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                string name = row.Cells["colName"].Value?.ToString() ?? "";
                bool match = System.Array.Exists(
                    LoadParamKeywords,
                    kw => name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0);

                row.Cells["colSelect"].Value = match;
                if (match)
                    row.Cells["colScope"].Value = "Instância";
            }
            _grid.RefreshEdit();
        }

        private void SetAllChecked(bool value)
        {
            foreach (DataGridViewRow row in _grid.Rows)
                row.Cells["colSelect"].Value = value;
            _grid.RefreshEdit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);

            if (DialogResult != DialogResult.OK)
                return;

            SelectedEntries.Clear();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                bool isChecked = row.Cells["colSelect"].Value is true;
                if (!isChecked) continue;

                var entry = (SharedParamEntry)row.Tag!;
                string scope = row.Cells["colScope"].Value?.ToString() ?? "Tipo";
                string group = row.Cells["colGroup"].Value?.ToString() ?? "Dados";

                SelectedEntries.Add(new SharedParamEntry
                {
                    Guid = entry.Guid,
                    Name = entry.Name,
                    DataType = entry.DataType,
                    Description = entry.Description,
                    IsSelected = true,
                    IsInstance = scope == "Instância",
                    GroupName = group
                });
            }

            if (SelectedEntries.Count == 0)
            {
                MessageBox.Show(
                    "Nenhum parâmetro selecionado.\nMarque pelo menos um parâmetro para continuar.",
                    "Atenção",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        }
    }
}
