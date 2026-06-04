# SharedParamInjector — Plugin Revit 2023

Plugin para injetar Shared Parameters em famílias carregadas diretamente do projeto.

---

## O que ele faz

1. Você clica num elemento de família no modelo (mobiliário, equipamento, esquadria, etc.)
2. Uma janela exibe todos os parâmetros do seu arquivo `.txt` de Shared Parameters com checkboxes
3. Para cada parâmetro você escolhe se é **Tipo** ou **Instância**
4. O plugin abre o FamilyDocument em segundo plano, injeta os parâmetros e recarrega a família no projeto
5. Um resumo mostra o que foi adicionado, pulado (já existia) ou com erro

---

## Pré-requisitos

- **Revit 2023** (x64)
- **.NET SDK 4.8** (já incluso no Windows com Revit)
- **Visual Studio 2022** ou **MSBuild** para compilar

---

## Como compilar

```bash
# Ajuste o caminho no .csproj se o Revit não estiver no local padrão:
# C:\Program Files\Autodesk\Revit 2023\

dotnet build SharedParamInjector.csproj -c Release
```

A DLL gerada ficará em `bin\Release\net48\SharedParamInjector.dll`.

---

## Como instalar

1. Copie `SharedParamInjector.dll` para uma pasta de sua escolha, por exemplo:
   ```
   C:\ProgramData\Autodesk\Revit\Addins\2023\SharedParamInjector\
   ```

2. Edite `SharedParamInjector.addin` e ajuste o `<Assembly>` com o caminho completo da DLL:
   ```xml
   <Assembly>C:\ProgramData\Autodesk\Revit\Addins\2023\SharedParamInjector\SharedParamInjector.dll</Assembly>
   ```

3. Copie o arquivo `.addin` para:
   ```
   C:\ProgramData\Autodesk\Revit\Addins\2023\
   ```

4. Abra o Revit 2023. O plugin aparece em **Add-Ins > External Tools > Injetar Parâmetros Compartilhados**.

---

## Primeira execução

Na primeira execução (ou se o arquivo não for encontrado), uma janela pedirá o caminho do seu arquivo de Shared Parameters (o `.txt`). O caminho é salvo em:
```
%AppData%\SharedParamInjector\config.txt
```

---

## Limitações conhecidas

- **System Families** (paredes, pisos, forros, telhados) não são editáveis via API — o plugin avisa e cancela.
- O Revit não permite chamar `EditFamily()` com uma transação aberta no projeto. O plugin gerencia isso automaticamente.
- Se a família estiver em uso em muitos locais, o recarregamento pode ser lento.
- Revit 2023 tem um bug com `GroupTypeId` via `ForgeTypeId` — o plugin usa `BuiltInParameterGroup.PG_GENERAL` como workaround correto para essa versão.

---

## Estrutura do projeto

```
SharedParamInjector/
├── Commands/
│   └── InjectParametersCommand.cs   ← Entry point do comando Revit
├── UI/
│   ├── ParameterSelectionDialog.cs  ← Janela com checkboxes
│   └── ConfigDialog.cs              ← Configuração do arquivo .txt
├── Utils/
│   ├── SharedParamFileParser.cs     ← Lê o arquivo de Shared Parameters
│   └── FamilyParamInjector.cs       ← Lógica de edição do FamilyDocument
├── Models/
│   └── SharedParamEntry.cs          ← Modelo de dados
├── SharedParamInjector.csproj
└── SharedParamInjector.addin
```
