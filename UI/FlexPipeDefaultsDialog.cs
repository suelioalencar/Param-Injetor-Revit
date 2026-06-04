using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB.Plumbing;
using SWF = System.Windows.Forms;

namespace SharedParamInjector.UI
{
    public class FlexPipeDefaultsDialog : SWF.Form
    {
        private readonly List<FlexPipeType> _types;
        private SWF.ComboBox _cmbType = null!;
        private SWF.TextBox _txtDiameter = null!;
        private SWF.Button _btnOk = null!;
        private SWF.Button _btnCancel = null!;

        public string SelectedTypeName { get; private set; } = string.Empty;
        public double SelectedDiameterMm { get; private set; } = 5.0;

        private static string ConfigDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SharedParamInjector");

        private static string DefaultsFile => Path.Combine(ConfigDir, "flexpipe_defaults.txt");

        public static (string TypeName, double DiameterMm) LoadDefaults()
        {
            try
            {
                if (!File.Exists(DefaultsFile)) return (string.Empty, 5.0);

                string[] lines = File.ReadAllLines(DefaultsFile);
                string typeName = lines.Length > 0 ? (lines[0] ?? string.Empty).Trim() : string.Empty;
                double diameter = 5.0;
                if (lines.Length > 1)
                    double.TryParse(lines[1], NumberStyles.Float, CultureInfo.InvariantCulture, out diameter);

                if (diameter <= 0) diameter = 5.0;
                return (typeName, diameter);
            }
            catch
            {
                return (string.Empty, 5.0);
            }
        }

        public static void SaveDefaults(string typeName, double diameterMm)
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllLines(DefaultsFile, new[]
            {
                typeName ?? string.Empty,
                diameterMm.ToString("0.###", CultureInfo.InvariantCulture)
            });
        }

        public FlexPipeDefaultsDialog(List<FlexPipeType> types)
        {
            _types = types.OrderBy(t => t.Name).ToList();
            BuildUI();
            Populate();
        }

        private void BuildUI()
        {
            Text = "Padrões - Tubulação Flexível";
            StartPosition = SWF.FormStartPosition.CenterScreen;
            FormBorderStyle = SWF.FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            Width = 460;
            Height = 220;
            Font = new Font("Segoe UI", 9f);

            var lblType = new SWF.Label { Text = "Tipo padrão:", Left = 16, Top = 22, Width = 120 };
            _cmbType = new SWF.ComboBox
            {
                Left = 140,
                Top = 18,
                Width = 290,
                DropDownStyle = SWF.ComboBoxStyle.DropDownList
            };

            var lblDiameter = new SWF.Label { Text = "Diâmetro padrão (mm):", Left = 16, Top = 62, Width = 120 };
            _txtDiameter = new SWF.TextBox { Left = 140, Top = 58, Width = 120 };

            _btnOk = new SWF.Button { Text = "Salvar", Left = 260, Top = 120, Width = 80 };
            _btnOk.Click += BtnOk_Click;

            _btnCancel = new SWF.Button
            {
                Text = "Cancelar",
                Left = 350,
                Top = 120,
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

        private void Populate()
        {
            _cmbType.Items.Clear();
            foreach (var t in _types)
                _cmbType.Items.Add(new TypeItem(t));

            var saved = LoadDefaults();
            _txtDiameter.Text = saved.DiameterMm.ToString("0.##", CultureInfo.InvariantCulture);

            int idx = 0;
            if (!string.IsNullOrWhiteSpace(saved.TypeName))
            {
                for (int i = 0; i < _cmbType.Items.Count; i++)
                {
                    if (_cmbType.Items[i] is TypeItem ti &&
                        string.Equals(ti.Type.Name, saved.TypeName, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
            }

            if (_cmbType.Items.Count > 0)
                _cmbType.SelectedIndex = idx;
        }

        private void BtnOk_Click(object sender, EventArgs e)
        {
            if (!(_cmbType.SelectedItem is TypeItem item))
            {
                SWF.MessageBox.Show("Selecione o tipo padrão.", "Padrões - Tubulação Flexível",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            if (!double.TryParse(_txtDiameter.Text.Trim().Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double dmm) || dmm <= 0)
            {
                SWF.MessageBox.Show("Informe um diâmetro válido em mm.", "Padrões - Tubulação Flexível",
                    SWF.MessageBoxButtons.OK, SWF.MessageBoxIcon.Warning);
                return;
            }

            SelectedTypeName = item.Type.Name;
            SelectedDiameterMm = dmm;
            SaveDefaults(SelectedTypeName, SelectedDiameterMm);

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
