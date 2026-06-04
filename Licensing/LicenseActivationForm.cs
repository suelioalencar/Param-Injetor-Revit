using System;
using System.Drawing;
using System.Windows.Forms;

namespace SharedParamInjector.Licensing
{
    internal class LicenseActivationForm : Form
    {
        private TextBox _txtKey;
        private Label _lblFeedback;

        public string LicenseKey { get; private set; } = string.Empty;

        public LicenseActivationForm()
        {
            Text = "Ativação de Licença";
            Width = 560;
            Height = 210;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Text = "Cole sua chave de licença:",
                Left = 14,
                Top = 16,
                Width = 300
            };

            _txtKey = new TextBox
            {
                Left = 14,
                Top = 40,
                Width = 520
            };

            var btnActivate = new Button
            {
                Text = "Ativar",
                Left = 360,
                Top = 76,
                Width = 84
            };
            btnActivate.Click += BtnActivate_Click;

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Left = 450,
                Top = 76,
                Width = 84,
                DialogResult = DialogResult.Cancel
            };

            _lblFeedback = new Label
            {
                Left = 14,
                Top = 116,
                Width = 520,
                Height = 30,
                ForeColor = Color.DimGray
            };

            Controls.Add(lbl);
            Controls.Add(_txtKey);
            Controls.Add(btnActivate);
            Controls.Add(btnCancel);
            Controls.Add(_lblFeedback);

            CancelButton = btnCancel;
        }

        private void BtnActivate_Click(object sender, EventArgs e)
        {
            string key = _txtKey.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(key))
            {
                _lblFeedback.ForeColor = Color.DarkRed;
                _lblFeedback.Text = "Informe uma chave de licença.";
                return;
            }

            if (LicenseService.ValidateWithServer(key, out string message))
            {
                _lblFeedback.ForeColor = Color.DarkGreen;
                _lblFeedback.Text = string.IsNullOrWhiteSpace(message) ? "Ativado com sucesso." : message;
                LicenseKey = key;
                DialogResult = DialogResult.OK;
                return;
            }

            _lblFeedback.ForeColor = Color.DarkRed;
            _lblFeedback.Text = string.IsNullOrWhiteSpace(message)
                ? "Falha na ativação."
                : message;
        }
    }
}
