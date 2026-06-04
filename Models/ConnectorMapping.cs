using System;

namespace SharedParamInjector.Models
{
    /// <summary>
    /// Representa o mapeamento entre um parâmetro nativo do conector elétrico
    /// e um parâmetro compartilhado escolhido pelo usuário.
    /// </summary>
    public class ConnectorMapping
    {
        /// <summary>Nome legível exibido na UI (ex: "Tensão").</summary>
        public string NativeLabel { get; set; } = string.Empty;

        /// <summary>BuiltInParameter do parâmetro nativo no conector elétrico.</summary>
        public Autodesk.Revit.DB.BuiltInParameter BuiltInParam { get; set; }

        /// <summary>Parâmetro compartilhado escolhido. Null = não mapear.</summary>
        public SharedParamEntry? SharedParam { get; set; }
    }
}
