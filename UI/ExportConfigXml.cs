using System.Collections.Generic;
using System.Xml.Serialization;

namespace SharedParamInjector.UI
{
    [XmlRoot("ExportConfig")]
    public class ExportConfigXml
    {
        public string OutputDirectory { get; set; } = string.Empty;
        public bool ExportPdf       { get; set; } = true;
        public bool ExportDwg       { get; set; } = false;
        public bool SeparateFolders { get; set; } = true;

        public PdfConfigXml    Pdf    { get; set; } = new PdfConfigXml();
        public DwgConfigXml    Dwg    { get; set; } = new DwgConfigXml();
        public NamingConfigXml Naming { get; set; } = new NamingConfigXml();
    }

    public class PdfConfigXml
    {
        public string ExportQuality  { get; set; } = "DPI300";
        public string ColorDepth     { get; set; } = "Color";
        public string RasterQuality  { get; set; } = "High";
        public string PaperFormat    { get; set; } = "Default";
        public bool   FitToPage      { get; set; } = false;
        public int    ZoomPercentage { get; set; } = 100;
        public bool   HideScopeBoxes           { get; set; } = true;
        public bool   HideReferencePlane       { get; set; } = true;
        public bool   HideCropBoundaries       { get; set; } = true;
        public bool   HideUnreferencedViewTags { get; set; } = true;
    }

    public class DwgConfigXml
    {
        public string FileVersion    { get; set; } = "Default";
        public bool   MergedViews   { get; set; } = true;
        public bool   SharedCoords  { get; set; } = false;
        public bool   ExportingAreas { get; set; } = false;
        public string SetupName     { get; set; } = string.Empty;
    }

    public class NamingConfigXml
    {
        public string Prefix    { get; set; } = string.Empty;
        public string Suffix    { get; set; } = string.Empty;
        public string Separator { get; set; } = "-";

        [XmlArray("FieldKeys")]
        [XmlArrayItem("Key")]
        public List<string> FieldKeys { get; set; } = new List<string> { "core:number", "core:name" };
    }
}
