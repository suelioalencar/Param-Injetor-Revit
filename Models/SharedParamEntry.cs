using System;

namespace SharedParamInjector.Models
{
    /// <summary>
    /// Representa uma entrada de parâmetro do arquivo .txt de Shared Parameters.
    /// </summary>
    public class SharedParamEntry
    {
        public Guid Guid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        // Preenchido pelo usuário na UI
        public bool IsSelected { get; set; } = false;
        public bool IsInstance { get; set; } = false; // false = Type, true = Instance
        public string GroupName { get; set; } = "Dados";
    }
}
