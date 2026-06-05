using System;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SharedParamInjector.Licensing;

namespace SharedParamInjector
{
    [Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                if (!LicenseService.InitializeLicense())
                    return Result.Cancelled;

                string tabName = "SL Tools";
                application.CreateRibbonTab(tabName);

                string dllPath = Assembly.GetExecutingAssembly().Location;

                // ── Painel: Parâmetros Compartilhados ─────────────────────────
                RibbonPanel panel = application.CreateRibbonPanel(tabName, "Parâmetros Compartilhados");

                var btnInject = new PushButtonData(
                    "InjectParams",
                    "Injetar\nParâmetros",
                    dllPath,
                    "SharedParamInjector.Commands.InjectParametersCommand")
                {
                    ToolTip = "Selecione uma família e injete parâmetros compartilhados nela.",
                    LongDescription =
                        "Abre o arquivo de Shared Parameters, permite escolher quais parâmetros " +
                        "adicionar à família selecionada e os injeta automaticamente."
                };

                var btnConnector = new PushButtonData(
                    "MapConnector",
                    "Conector\nElétrico",
                    dllPath,
                    "SharedParamInjector.Commands.MapConnectorCommand")
                {
                    ToolTip = "Associa parâmetros nativos do conector elétrico a parâmetros compartilhados.",
                    LongDescription =
                        "Para famílias elétricas, mapeia Tensão, Fator de Potência, Número de Polos " +
                        "e outros parâmetros nativos do conector ao parâmetro compartilhado correspondente."
                };

                var btnManage = new PushButtonData(
                    "ManageFamilyParams",
                    "Gerenciar\nParâmetros",
                    dllPath,
                    "SharedParamInjector.Commands.ManageFamilyParamsCommand")
                {
                    ToolTip = "Lista, renomeia e exclui parâmetros de família (não compartilhados)."
                };

                btnInject.LargeImage    = LoadIcon("icon_inject");
                btnConnector.LargeImage = LoadIcon("icon_connector");
                btnManage.LargeImage    = LoadIcon("icon_manage");

                panel.AddItem(btnInject);
                panel.AddSeparator();
                panel.AddItem(btnConnector);
                panel.AddSeparator();
                panel.AddItem(btnManage);

                // ── Painel: Exportar Pranchas ──────────────────────────────────
                RibbonPanel panelExport = application.CreateRibbonPanel(tabName, "Exportar Pranchas");

                var btnExport = new PushButtonData(
                    "ExportSheets",
                    "Exportar\nPranchas",
                    dllPath,
                    "SharedParamInjector.Commands.ExportSheetsCommand")
                {
                    ToolTip = "Exporta pranchas selecionadas para PDF ou DWG.",
                    LongDescription =
                        "Abre um diálogo para selecionar as pranchas do projeto e escolher " +
                        "o formato de saída (PDF ou DWG). Os arquivos são salvos na pasta informada."
                };

                btnExport.LargeImage = LoadIcon("icon_export_sheets");
                panelExport.AddItem(btnExport);

                // ── Painel: Tubulação Flexível ─────────────────────────────────
                RibbonPanel panelFlex = application.CreateRibbonPanel(tabName, "Tubulação Flexível");

                var btnFlexPipe = new PushButtonData(
                    "ConnectFlexPipe",
                    "Conectar\nFlexível",
                    dllPath,
                    "SharedParamInjector.Commands.ConnectFlexPipeCommand")
                {
                    ToolTip = "Conecta duas famílias com conectores de tubulação flexível.",
                    LongDescription =
                        "Selecione duas famílias que possuam conectores de tubulação flexível. " +
                        "O algoritmo avalia distância, direção e sentido de cada conector para " +
                        "determinar automaticamente o par ideal e criar o tubo flexível entre eles."
                };

                var btnFlexDefaults = new PushButtonData(
                    "FlexPipeDefaults",
                    "Padrões\nFlexível",
                    dllPath,
                    "SharedParamInjector.Commands.FlexPipeDefaultsCommand")
                {
                    ToolTip = "Define o tipo e diâmetro padrão da tubulação flexível.",
                    LongDescription =
                        "Configura os padrões de tipo e diâmetro usados automaticamente " +
                        "pelo comando Conectar Flexível."
                };

                btnFlexPipe.LargeImage     = LoadIcon("icon_flex_connect");
                btnFlexDefaults.LargeImage = LoadIcon("icon_flex_defaults");

                panelFlex.AddItem(btnFlexPipe);
                panelFlex.AddSeparator();
                panelFlex.AddItem(btnFlexDefaults);

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("SL Tools — Erro de inicialização", ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }

        private static BitmapImage LoadIcon(string name)
        {
            var asm = Assembly.GetExecutingAssembly();
            string resourceName = $"SharedParamInjector.Resources.{name}.png";
            using (Stream s = asm.GetManifestResourceStream(resourceName))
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
