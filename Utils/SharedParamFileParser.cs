using System;
using System.Collections.Generic;
using System.IO;
using SharedParamInjector.Models;

namespace SharedParamInjector.Utils
{
    /// <summary>
    /// Lê e interpreta o arquivo .txt de Shared Parameters do Revit.
    /// </summary>
    public static class SharedParamFileParser
    {
        /// <summary>
        /// Retorna a lista de parâmetros definidos no arquivo.
        /// </summary>
        public static List<SharedParamEntry> Parse(string filePath)
        {
            var entries = new List<SharedParamEntry>();

            if (!File.Exists(filePath))
                throw new FileNotFoundException($"Arquivo de Shared Parameters não encontrado:\n{filePath}");

            foreach (var line in File.ReadAllLines(filePath))
            {
                if (!line.StartsWith("PARAM\t"))
                    continue;

                // Formato: PARAM {GUID} {NAME} {DATATYPE} {DATACATEGORY} {GROUP} {VISIBLE} {DESCRIPTION} {USERMODIFIABLE} {HIDEWHENNOVALUE}
                var parts = line.Split('\t');
                if (parts.Length < 8)
                    continue;

                if (!Guid.TryParse(parts[1], out var guid))
                    continue;

                var description = parts[7];

                // Filtra a nota interna "[Limitação da API]" da descrição exibida
                if (description.StartsWith("[Limitação da API]"))
                    description = string.Empty;

                entries.Add(new SharedParamEntry
                {
                    Guid = guid,
                    Name = parts[2],
                    DataType = parts[3],
                    Description = description
                });
            }

            return entries;
        }
    }
}
