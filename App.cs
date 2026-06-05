using System;
using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;

namespace SharedParamInjector
{
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                string tabName = "SL Tools";
                application.CreateRibbonTab(tabName);

                string dllPath = Assembly.GetExecutingAssembly().Location;

                RibbonPanel panel = application.CreateRibbonPanel(tabName, "Parâmetros Compartilhados");

                var btnInject = new PushButtonData(
                    "InjectParams", "Injetar\nParâmetros", dllPath,
                    "SharedParamInjector.Commands.InjectParametersCommand")
                {
                    ToolTip = "Selecione uma família e injete parâmetros compartilhados nela."
                };

                var btnManage = new PushButtonData(
                    "ManageFamilyParams", "Gerenciar\nParâmetros", dllPath,
                    "SharedParamInjector.Commands.ManageFamilyParamsCommand")
                {
                    ToolTip = "Lista, renomeia e exclui parâmetros de família."
                };

                btnInject.LargeImage = LoadIcon("icon_inject");
                btnManage.LargeImage = LoadIcon("icon_manage");

                panel.AddItem(btnInject);
                panel.AddSeparator();
                panel.AddItem(btnManage);

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("SL Tools — Erro", ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;

        private static BitmapImage LoadIcon(string name)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(
                       $"SharedParamInjector.Resources.{name}.png"))
            {
                if (s == null) return null;
                var img = new BitmapImage();
                img.BeginInit();
                img.StreamSource = s;
                img.CacheOption  = BitmapCacheOption.OnLoad;
                img.EndInit();
                return img;
            }
        }
    }
}
