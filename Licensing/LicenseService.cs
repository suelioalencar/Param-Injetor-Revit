using System;
using System.IO;
using System.Management;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SharedParamInjector.Licensing
{
    internal static class LicenseService
    {
        private const string ValidateUrl = "https://SEU-SERVIDOR.up.railway.app/validate";
        private static readonly string AppDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SL Tools");
        private static readonly string LicensePath = Path.Combine(AppDir, "license.key");
        private static readonly string LastValidPath = Path.Combine(AppDir, "last_valid.dat");

        public static bool InitializeLicense()
        {
            try
            {
                Directory.CreateDirectory(AppDir);

                string key = File.Exists(LicensePath) ? File.ReadAllText(LicensePath).Trim() : string.Empty;
                if (string.IsNullOrWhiteSpace(key))
                {
                    using var dlg = new LicenseActivationForm();
                    if (dlg.ShowDialog() != DialogResult.OK)
                        return false;

                    key = dlg.LicenseKey?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(key))
                        return false;

                    if (!ValidateWithServer(key, out string message))
                    {
                        MessageBox.Show(message, "Licença", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }

                    File.WriteAllText(LicensePath, key);
                    return true;
                }

                if (ValidateWithServer(key, out string msgOnline))
                    return true;

                if (GracePeriod())
                    return true;

                MessageBox.Show(msgOnline, "Licença", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha no sistema de licença: " + ex.Message,
                    "Licença", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        public static bool ValidateWithServer(string key, out string message)
        {
            message = "Licença inválida.";
            string hwid = GetHWID();

            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

                var serializer = new JavaScriptSerializer();
                string payload = serializer.Serialize(new { key = key, hwid = hwid });
                using var content = new StringContent(payload, Encoding.UTF8, "application/json");

                var resp = client.PostAsync(ValidateUrl, content).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                dynamic parsed = serializer.DeserializeObject(json);
                bool valid = false;

                if (parsed is System.Collections.Generic.Dictionary<string, object> dict)
                {
                    if (dict.ContainsKey("valid"))
                        valid = Convert.ToBoolean(dict["valid"]);

                    if (valid)
                    {
                        SaveLastValid();
                        message = dict.ContainsKey("message")
                            ? Convert.ToString(dict["message"])
                            : "Licença válida.";
                        return true;
                    }

                    message = dict.ContainsKey("message")
                        ? Convert.ToString(dict["message"])
                        : "Licença inválida.";
                }

                return false;
            }
            catch
            {
                if (GracePeriod())
                {
                    message = "Sem conexão com o servidor. Usando período de carência offline.";
                    return true;
                }

                message = "Falha de conexão com servidor de licença e período offline expirado.";
                return false;
            }
        }

        public static string GetHWID()
        {
            string cpu = ReadWmi("Win32_Processor", "ProcessorId");
            string board = ReadWmi("Win32_BaseBoard", "SerialNumber");
            string raw = (cpu + "|" + board).ToUpperInvariant();

            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("X2"));
            string hex = sb.ToString();
            return hex.Length >= 16 ? hex.Substring(0, 16) : hex;
        }

        public static bool GracePeriod()
        {
            try
            {
                if (!File.Exists(LastValidPath))
                    return false;

                string txt = File.ReadAllText(LastValidPath).Trim();
                if (!DateTime.TryParse(txt, out DateTime last))
                    return false;

                return (DateTime.UtcNow - last.ToUniversalTime()).TotalDays <= 7.0;
            }
            catch
            {
                return false;
            }
        }

        public static void SaveLastValid()
        {
            Directory.CreateDirectory(AppDir);
            File.WriteAllText(LastValidPath, DateTime.UtcNow.ToString("o"));
        }

        private static string ReadWmi(string klass, string prop)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher($"SELECT {prop} FROM {klass}");
                foreach (ManagementObject mo in searcher.Get())
                {
                    string val = mo[prop]?.ToString();
                    if (!string.IsNullOrWhiteSpace(val))
                        return val.Trim();
                }
            }
            catch { }
            return string.Empty;
        }
    }
}
