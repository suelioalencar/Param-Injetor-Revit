using System;
using System.IO;

namespace SharedParamInjector.Utils
{
    /// <summary>
    /// Persists the shared-parameter file path to %APPDATA%\SL Tools\sharedparam_path.txt.
    /// Replaces the removed ConfigDialog for this simplified build.
    /// </summary>
    internal static class SharedParamPathHelper
    {
        private static string SettingsFile =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SL Tools", "sharedparam_path.txt");

        public static string LoadSavedPath()
        {
            try
            {
                if (File.Exists(SettingsFile))
                    return File.ReadAllText(SettingsFile).Trim();
            }
            catch { }
            return string.Empty;
        }

        public static void SavePath(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(SettingsFile);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsFile, path);
            }
            catch { }
        }

        /// <summary>
        /// Prompts the user to browse for the shared-parameter file if not set.
        /// Returns the resolved path, or empty string if cancelled.
        /// </summary>
        public static string EnsurePath(string current)
        {
            if (!string.IsNullOrEmpty(current) && File.Exists(current))
                return current;

            using var dlg = new System.Windows.Forms.OpenFileDialog
            {
                Title  = "Selecione o arquivo de Parâmetros Compartilhados",
                Filter = "Shared Parameters|*.txt|Todos os arquivos|*.*"
            };

            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                SavePath(dlg.FileName);
                return dlg.FileName;
            }
            return string.Empty;
        }
    }
}
