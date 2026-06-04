using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using SWF = System.Windows.Forms;

namespace SharedParamInjector.UI
{
    public class FlexPipeOptionsDialog : SWF.Form
    {
        private readonly List<FlexPipeType> _types;
        private readonly string _selectedTypeName;
        private SWF.ComboBox _cmbType = null!;
        private SWF.TextBox _txtDiameter = null!;
        private SWF.Button _btnOk = null!;
        private SWF.Button _btnCancel = null!;

        public ElementId SelectedTypeId { get; private set; } = ElementId.InvalidElementId;
        public double SelectedDiameterMm { get; private set; }
        public string SelectedTypeName { get; private set; } = string.Empty;

        public FlexPipeOptionsDialog(List<FlexPipeType> types, double defaultDiameterMm, string selectedTypeName = null)
        {
            _types = types;
            _selectedTypeName = selectedTypeName ?? string.Empty;
            SelectedDiameterMm = defaultDiameterMm;
            BuildUI();
            PopulateTypes();
        }

        private void BuildUI()
        {
            Text = "Conectar Tubulação Flexível";
            StartPosition = SWF.FormStartPosition.CenterScreen;
            FormBorderStyle = SWF.FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            Width = 440;
            Height = 210;
            Font = new Font("Segoe UI", 9f);

            var lblType = new SWF.Label
            {
                Text = "Tipo de tubulação:",
                Left = 16,
                Top = 22,
                Width = 130
            };

            _cmbType = new SWF.ComboBox
            {
                Left = 150,
                Top = 18,
                Width = 250,
                DropDownStyle = SWF.ComboBoxStyle.DropDownList
            };

            var lblDiameter = new SWF.Label
            {
                Text = "Diâmetro (mm):",
                Left = 16,
                Top = 62,
                Width = 130
            };

            _txtDiameter = new SWF.TextBox
            {
                Left = 150,
                Top = 58,
                Width = 120,
                Text = SelectedDiameterMm.ToString("0.##", CultureInfo.InvariantCulture)
            };

            _btnOk = new SWF.Button
            {
                Text = "OK",
                Left = 235,
                Top = 110,
                Width = 80
            };
            _btnOk.Click += BtnOk_Click;

            _btnCancel = new SWF.Button
            {
                Text = "Cancelar",
                Left = 320,
                Top = 110,
                Width = 80,
                DialogResult = SWF.DialogResult.Cancel
            };

            Controls.Add(lblType);
            Controls.Add(_cmbType);
            Controls.Add(lblDiameter);
            Controls.Add(_txtDiameter);
            Controls.Add(_btnOk);
            Controls.Add(_btnCancel);

            CancelButton = _btnCancel;
        }

        private void PopulateTypes()
        {
            _cmbType.Items.Clear();
            var ordered = _types.OrderBy(x => x.Name).ToList();
            foreach (var t in ordered)
                _cmbType.Items.Add(new TypeItem(t));

            if (_cmbType.Items.Count > 0)
            {
                int idx = 0;
                if (!string.IsNullOrWhiteSpace(_selectedTypeName))
                {
                    for (int i = 0; i < _cmbType.Items.Count; i++)
                    {
                        if (_cmbType.Items[i] is TypeItem ti &&
                            string.Equals(ti.Type.Name, _selectedTypeName, StringComparison.OrdinalIgnoreCase))
                        {
                            idx = i;
                            break;
                        }
                    }
                }

                _cmbType.SelectedIndex = idx;
            }
        }

        private void BtnOk_Click(object? sender, EventArgs e)
        {
            if (!double.TryParse(_txtDiameter.Text.Trim().Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double dmm) || dmm <= 0)
            {
                SWF.MessageBox.Show("Informe um diâmetro válido em mm.", "Conectar Tubulação Flexível",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            if (!(_cmbType.SelectedItem is TypeItem item))
            {
                SWF.MessageBox.Show("Selecione um tipo de tubulação.", "Conectar Tubulação Flexível",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            SelectedTypeId = item.Type.Id;
            SelectedTypeName = item.Type.Name;
            SelectedDiameterMm = dmm;
            DialogResult = SWF.DialogResult.OK;
        }

        private sealed class TypeItem
        {
            public FlexPipeType Type { get; }
            public TypeItem(FlexPipeType type) => Type = type;
            public override string ToString() => Type.Name;
        }
    }
}
