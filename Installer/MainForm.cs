using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SharedParamInjector.Installer
{
    public class MainForm : Form
    {
        private readonly CheckedListBox _chkVersions = new CheckedListBox();
        private readonly Button _btnInstall = new Button();
        private readonly TextBox _txtLog = new TextBox();
        private readonly Label _lblPayload = new Label();

        public MainForm()
        {
            Text = "Instalador - SharedParamInjector";
            Width = 760;
            Height = 540;
            StartPosition = FormStartPosition.CenterScreen;

            var lblDll = new Label
            {
                Text = "Pacote interno do plugin:",
                Left = 12,
                Top = 16,
                Width = 220
            };

            _lblPayload.Left = 12;
            _lblPayload.Top = 36;
            _lblPayload.Width = 718;
            _lblPayload.Text = "Verificando payload...";

            var lblVersions = new Label
            {
                Text = "Versões do Revit para instalar:",
                Left = 12,
                Top = 72,
                Width = 230
            };

            _chkVersions.Left = 12;
            _chkVersions.Top = 92;
            _chkVersions.Width = 220;
            _chkVersions.Height = 110;
            _chkVersions.Items.Add("2023", true);
            _chkVersions.Items.Add("2024", true);
            _chkVersions.Items.Add("2025", true);
            _chkVersions.Items.Add("2026", true);

            _btnInstall.Text = "Instalar";
            _btnInstall.Left = 12;
            _btnInstall.Top = 214;
            _btnInstall.Width = 220;
            _btnInstall.Height = 34;
            _btnInstall.Click += BtnInstall_Click;

            _txtLog.Left = 12;
            _txtLog.Top = 260;
            _txtLog.Width = 718;
            _txtLog.Height = 230;
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;

            Controls.Add(lblDll);
            Controls.Add(_lblPayload);
            Controls.Add(lblVersions);
            Controls.Add(_chkVersions);
            Controls.Add(_btnInstall);
            Controls.Add(_txtLog);

            string payload = TryGetBundledPayloadPath();
            string dll = TryGetBundledDllPath();
            _lblPayload.Text = File.Exists(payload)
                ? "Payload ofuscado encontrado no pacote: " + payload
                : (File.Exists(dll)
                    ? "DLL encontrada no pacote (sem ofuscação): " + dll
                    : "Payload/DLL não encontrados no pacote. Gere o instalador em Release.");
        }

        private static string TryGetBundledDllPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(baseDir, "SharedParamInjector.dll");
        }

        private static string TryGetBundledPayloadPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(baseDir, "SharedParamInjector.payload");
        }

        private void BtnInstall_Click(object sender, EventArgs e)
        {
            _txtLog.Clear();

            byte[] dllBytes = LoadBundledDllBytes();
            if (dllBytes == null || dllBytes.Length == 0)
            {
                Log("Payload/DLL não encontrados no pacote do instalador.");
                return;
            }

            List<string> versions = _chkVersions.CheckedItems.Cast<string>().ToList();
            if (versions.Count == 0)
            {
                Log("Selecione ao menos uma versão do Revit.");
                return;
            }

            try
            {
                foreach (var year in versions)
                    InstallForVersion(dllBytes, year);

                Log("Instalação concluída.");
                MessageBox.Show("Instalação concluída com sucesso.", "Instalador", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("Erro: " + ex.Message);
                MessageBox.Show("Falha na instalação: " + ex.Message, "Instalador", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InstallForVersion(byte[] dllBytes, string year)
        {
            string addinsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", "Revit", "Addins", year);
            string pluginDir = Path.Combine(addinsDir, "SharedParamInjector");
            Directory.CreateDirectory(pluginDir);

            string dllDest = Path.Combine(pluginDir, "SharedParamInjector.dll");
            File.WriteAllBytes(dllDest, dllBytes);
            Log($"[{year}] DLL copiada: {dllDest}");

            string addinPath = Path.Combine(addinsDir, "SharedParamInjector.addin");
            File.WriteAllText(addinPath, BuildAddinXml(dllDest), Encoding.UTF8);
            Log($"[{year}] .addin criado: {addinPath}");
        }

        private static string BuildAddinXml(string dllPath)
        {
            return $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                   "<RevitAddIns>\n" +
                   "  <AddIn Type=\"Application\">\n" +
                   "    <Name>Shared Param Injector</Name>\n" +
                   $"    <Assembly>{dllPath}</Assembly>\n" +
                   "    <FullClassName>SharedParamInjector.App</FullClassName>\n" +
                   "    <ClientId>c3d4e5f6-a7b8-9012-cdef-123456789012</ClientId>\n" +
                   "    <VendorId>SEU_VENDORID</VendorId>\n" +
                   "    <VendorDescription>SharedParamInjector</VendorDescription>\n" +
                   "  </AddIn>\n" +
                   "</RevitAddIns>";
        }

        private void Log(string text)
        {
            _txtLog.AppendText(text + Environment.NewLine);
        }

        private static byte[] LoadBundledDllBytes()
        {
            string payloadPath = TryGetBundledPayloadPath();
            if (File.Exists(payloadPath))
            {
                byte[] obf = File.ReadAllBytes(payloadPath);
                return XorObfuscate(obf);
            }

            string dllPath = TryGetBundledDllPath();
            if (File.Exists(dllPath))
                return File.ReadAllBytes(dllPath);

            return Array.Empty<byte>();
        }

        // Método básico de ofuscação simétrica (XOR) para payload em distribuição.
        private static byte[] XorObfuscate(byte[] input)
        {
            if (input == null) return Array.Empty<byte>();
            var output = new byte[input.Length];
            for (int i = 0; i < input.Length; i++)
                output[i] = (byte)(input[i] ^ (byte)(0x5A + (i % 251)));
            return output;
        }
    }
}
