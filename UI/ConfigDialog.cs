using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SharedParamInjector.UI
{
    /// <summary>
    /// Janela para configurar (e persistir) o caminho do arquivo de Shared Parameters.
    /// O caminho é salvo em %AppData%\SharedParamInjector\config.txt.
    /// </summary>
    public class ConfigDialog : Form
    {
        private TextBox _txtPath = null!;
        private Button _btnBrowse = null!;
        private Button _btnOk = null!;
        private Button _btnCancel = null!;

        public string FilePath => _txtPath.Text.Trim();

        private static string ConfigDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SharedParamInjector");

        private static string ConfigFile => Path.Combine(ConfigDir, "config.txt");

        public static string LoadSavedPath()
        {
            if (File.Exists(ConfigFile))
                return File.ReadAllText(ConfigFile).Trim();
            return string.Empty;
        }

        public static void SavePath(string path)
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllText(ConfigFile, path);
        }

        public ConfigDialog(string currentPath)
        {
            Text = "Configurar Arquivo de Shared Parameters";
            Size = new Size(560, 160);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Text = "Caminho do arquivo Parâmetros_Compartilhados.txt:",
                Location = new Point(12, 14),
                AutoSize = true
            };

            _txtPath = new TextBox
            {
                Location = new Point(12, 36),
                Width = 420,
                Text = currentPath
            };

            _btnBrowse = new Button
            {
                Text = "...",
                Location = new Point(440, 34),
                Width = 88
            };
            _btnBrowse.Click += BtnBrowse_Click;

            _btnOk = new Button
            {
                Text = "Salvar",
                DialogResult = DialogResult.OK,
                Location = new Point(360, 80),
                Width = 80
            };
            _btnOk.Click += BtnOk_Click;

            _btnCancel = new Button
            {
                Text = "Cancelar",
                DialogResult = DialogResult.Cancel,
                Location = new Point(448, 80),
                Width = 80
            };

            Controls.AddRange(new Control[] { lbl, _txtPath, _btnBrowse, _btnOk, _btnCancel });
            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
        }

        private void BtnBrowse_Click(object? sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Selecionar arquivo de Shared Parameters",
                Filter = "Arquivos de texto (*.txt)|*.txt|Todos os arquivos (*.*)|*.*",
                FileName = _txtPath.Text
            };
            if (dlg.ShowDialog() == DialogResult.OK)
                _txtPath.Text = dlg.FileName;
        }

        private void BtnOk_Click(object? sender, EventArgs e)
        {
            if (!File.Exists(_txtPath.Text.Trim()))
            {
                MessageBox.Show(
                    "Arquivo não encontrado. Verifique o caminho informado.",
                    "Erro",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                DialogResult = DialogResult.None;
            }
        }
    }
}
