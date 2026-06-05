# Guia de Implementação: Compatibilidade Revit 2023

## Passo 1: Criar Nova Branch de Compatibilidade

```powershell
git checkout -b feature/revit-2023-compat
```

## Passo 2: Modificar `SharedParamInjector.csproj`

Adicionar suporte multi-target:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
	<TargetFramework>net48</TargetFramework>
	<AssemblyName>SharedParamInjector</AssemblyName>
	<RootNamespace>SharedParamInjector</RootNamespace>
	<Nullable>enable</Nullable>
	<LangVersion>9</LangVersion>
	<Platforms>x64</Platforms>
	<PlatformTarget>x64</PlatformTarget>
	<UseWindowsForms>true</UseWindowsForms>
	<DisableWinExeOutputInference>true</DisableWinExeOutputInference>
	<OutputPath>bin\x64\Release\net48\</OutputPath>
	<AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
	<AppendRuntimeIdentifierToOutputPath>false</AppendRuntimeIdentifierToOutputPath>

	<!-- Padrão: Revit 2026 -->
	<DefineConstants>$(DefineConstants);REVIT_2026</DefineConstants>
  </PropertyGroup>

  <!-- Configuração para Revit 2023 (opcional) -->
  <PropertyGroup Condition="'$(RevitVersion)' == '2023'">
	<DefineConstants>$(DefineConstants);REVIT_2023</DefineConstants>
  </PropertyGroup>

  <ItemGroup>
	<Reference Include="System.Drawing" />
	<Reference Include="System.Management" />
	<Reference Include="PresentationCore">
	  <HintPath>C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\PresentationCore.dll</HintPath>
	</Reference>
	<Reference Include="WindowsBase">
	  <HintPath>C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\WindowsBase.dll</HintPath>
	</Reference>

	<!-- Referências Revit Condicionais -->
	<Reference Include="RevitAPI" Condition="'$(RevitVersion)' != '2023'">
	  <HintPath>C:\Program Files\Autodesk\Revit 2026\RevitAPI.dll</HintPath>
	  <Private>False</Private>
	</Reference>
	<Reference Include="RevitAPIUI" Condition="'$(RevitVersion)' != '2023'">
	  <HintPath>C:\Program Files\Autodesk\Revit 2026\RevitAPIUI.dll</HintPath>
	  <Private>False</Private>
	</Reference>

	<Reference Include="RevitAPI" Condition="'$(RevitVersion)' == '2023'">
	  <HintPath>C:\Program Files\Autodesk\Revit 2023\RevitAPI.dll</HintPath>
	  <Private>False</Private>
	</Reference>
	<Reference Include="RevitAPIUI" Condition="'$(RevitVersion)' == '2023'">
	  <HintPath>C:\Program Files\Autodesk\Revit 2023\RevitAPIUI.dll</HintPath>
	  <Private>False</Private>
	</Reference>
  </ItemGroup>

  <!-- Recursos -->
  <ItemGroup>
	<EmbeddedResource Include="Resources\icon_inject.png" />
	<EmbeddedResource Include="Resources\icon_connector.png" />
	<EmbeddedResource Include="Resources\icon_manage.png" />
  </ItemGroup>

  <!-- Excluir pasta Installer -->
  <ItemGroup>
	<Compile Remove="Installer\**\*.cs" />
	<EmbeddedResource Remove="Installer\**\*" />
	<None Remove="Installer\**\*" />
  </ItemGroup>
</Project>
```

### Build para ambas as versões:

```powershell
# Build para Revit 2026 (padrão)
dotnet build -c Debug

# Build para Revit 2023 (especificar propriedade)
dotnet build -c Debug -p:RevitVersion=2023
```

## Passo 3: Atualizar `FamilyParamManagerDialog.cs`

### 3.1 Importar compatibilidade

Adicionar no topo:
```csharp
using SharedParamInjector.Utils;
```

### 3.2 Atualizar método `LoadParams()`

Substituir (linha ~415):
```csharp
// ❌ ANTES
string group = LabelUtils.GetLabelForGroup(fp.Definition.GetGroupTypeId());

// ✅ DEPOIS
string group = RevitVersionCompat.GetGroupLabel(fp.Definition);
```

### 3.3 Atualizar `ToDisplayValue()`

Substituir (linha ~620-625):
```csharp
// ❌ ANTES
private static double ToDisplayValue(double internalVal, Definition def, Document doc)
{
	try
	{
		var spec = def.GetDataType();
		var unit = doc.GetUnits().GetFormatOptions(spec).GetUnitTypeId();
		return UnitUtils.ConvertFromInternalUnits(internalVal, unit);
	}
	catch { return internalVal; }
}

// ✅ DEPOIS
private static double ToDisplayValue(double internalVal, Definition def, Document doc)
{
	try
	{
		var spec = RevitVersionCompat.GetParameterSpec(def);
		var unit = RevitVersionCompat.GetUnitTypeForSpec(doc, spec);
		if (unit == null) return internalVal;
		return RevitVersionCompat.ConvertFromInternalUnits(internalVal, unit);
	}
	catch { return internalVal; }
}
```

### 3.4 Atualizar `ToInternalValue()`

Substituir (linha ~626-632):
```csharp
// ❌ ANTES
private static double ToInternalValue(double displayVal, Definition def, Document doc)
{
	try
	{
		var spec = def.GetDataType();
		var unit = doc.GetUnits().GetFormatOptions(spec).GetUnitTypeId();
		return UnitUtils.ConvertToInternalUnits(displayVal, unit);
	}
	catch { return displayVal; }
}

// ✅ DEPOIS
private static double ToInternalValue(double displayVal, Definition def, Document doc)
{
	try
	{
		var spec = RevitVersionCompat.GetParameterSpec(def);
		var unit = RevitVersionCompat.GetUnitTypeForSpec(doc, spec);
		if (unit == null) return displayVal;
		return RevitVersionCompat.ConvertToInternalUnits(displayVal, unit);
	}
	catch { return displayVal; }
}
```

### 3.5 Atualizar `GetGroupTypeIdFromLabel()`

Substituir (linha ~1300):
```csharp
// ❌ ANTES
private ForgeTypeId GetGroupTypeIdFromLabel(string label)
{
	return label switch { ... };
}

// ✅ DEPOIS
private object GetGroupTypeIdFromLabel(string label)
{
	return RevitVersionCompat.ResolveGroupId(label);
}
```

## Passo 4: Atualizar `FamilyParamInjector.cs`

### 4.1 Atualizar `ResolveGroupTypeId()`

Substituir (linha ~207):
```csharp
// ❌ ANTES
private static ForgeTypeId ResolveGroupTypeId(string groupName)
{
	if (string.IsNullOrWhiteSpace(groupName))
		return GroupTypeId.Data;

	string g = groupName.Trim().ToLowerInvariant();
	if (g.Contains("identidade")) return GroupTypeId.IdentityData;
	// ... etc
}

// ✅ DEPOIS
private static object ResolveGroupTypeId(string groupName)
{
	return RevitVersionCompat.ResolveGroupId(groupName);
}
```

### 4.2 Atualizar chamada de `AddParameter()`

No método `InjectParametersInOpenDoc()` (linha ~170), a chamada:
```csharp
// ✅ Continua igual (API é compatível em ambas versões)
FamilyParameter fp = famMan.AddParameter(extDef, (GroupTypeId)groupTypeId, entry.IsInstance);

// ⚠️ NOTA: Se compilar com REVIT_2023, fazer cast:
#if REVIT_2023
FamilyParameter fp = famMan.AddParameter(extDef, (ElementId)groupTypeId, entry.IsInstance);
#else
FamilyParameter fp = famMan.AddParameter(extDef, (GroupTypeId)groupTypeId, entry.IsInstance);
#endif
```

## Passo 5: Validar Compilação

```powershell
# Build para Revit 2026 (código atual)
cd "C:\Users\sueli\OneDrive\Profissional\PyRevit Plugins\Injetor de Parametros\Param_injetor"
dotnet build -c Debug

# Build para Revit 2023 (com compatibilidade)
dotnet build -c Debug -p:RevitVersion=2023
```

Se houver erros de compilação condicional, verificar:
1. Sintaxe `#if REVIT_2023 / #else / #endif`
2. Namespaces importados
3. Tipos de retorno nos casts

## Passo 6: Testes (Checklist)

### Testes Revit 2026 (Atual)
- [ ] Build sem erros
- [ ] Abrir diálogo de gerenciamento de parâmetros
- [ ] Listar grupos de parâmetro (nome deve estar correto)
- [ ] Editar escopo, fórmula e valor
- [ ] Mudar grupo de parâmetro
- [ ] Salvar alterações

### Testes Revit 2023 (Se implementado)
- [ ] Instalar Revit 2023 SDK em máquina de teste
- [ ] Build com `-p:RevitVersion=2023`
- [ ] Validar `.addin` aponta para Revit 2023
- [ ] Executar os mesmos testes acima em Revit 2023
- [ ] Verificar se conversão de unidades está correta
- [ ] Validar injeção de parâmetros compartilhados

## Passo 7: Criar Scripts de Build

### `build-revit-2026.ps1`
```powershell
# Build para Revit 2026
dotnet clean -c Debug
dotnet build -c Debug
Write-Host "Build Revit 2026 completo!" -ForegroundColor Green
```

### `build-revit-2023.ps1`
```powershell
# Build para Revit 2023
dotnet clean -c Debug
dotnet build -c Debug -p:RevitVersion=2023
Write-Host "Build Revit 2023 completo!" -ForegroundColor Green
```

## Passo 8: Atualizar Documentação

Criar `README_REVIT_VERSIONS.md`:
```markdown
# Suporte a Múltiplas Versões Revit

Este projeto suporta Revit 2023 e Revit 2026+

## Build
- **Revit 2026** (padrão): `dotnet build -c Debug`
- **Revit 2023**: `dotnet build -c Debug -p:RevitVersion=2023`

## Deploy
- Copiar DLL de `bin\x64\Release\net48\` para pasta de Addins Revit
- Atualizar caminho no `.addin` se necessário
```

## Checklist de Implementação

- [ ] Criar arquivo `Utils/RevitVersionCompat.cs`
- [ ] Modificar `SharedParamInjector.csproj` com condicionais
- [ ] Atualizar `FamilyParamManagerDialog.cs`:
  - [ ] `LoadParams()` → usar `RevitVersionCompat.GetGroupLabel()`
  - [ ] `ToDisplayValue()` → usar abstrações
  - [ ] `ToInternalValue()` → usar abstrações
  - [ ] `GetGroupTypeIdFromLabel()` → usar `RevitVersionCompat.ResolveGroupId()`
- [ ] Atualizar `FamilyParamInjector.cs`:
  - [ ] `ResolveGroupTypeId()` → usar `RevitVersionCompat.ResolveGroupId()`
  - [ ] `AddParameter()` → adicionar `#if REVIT_2023 / #else`
- [ ] Testar compilação:
  - [ ] `dotnet build -c Debug`
  - [ ] `dotnet build -c Debug -p:RevitVersion=2023`
- [ ] Executar testes funcionais em ambas versões
- [ ] Criar scripts de build (`.ps1`)
- [ ] Atualizar documentação

## Tempo Estimado

- Implementação: 2-3 horas
- Testes: 1-2 horas
- Documentação: 30 min

**Total**: 3,5-5,5 horas

## Suporte e Manutenção

Após implementação, para cada nova feature:
1. Sempre usar abstrações de `RevitVersionCompat`
2. Testar compilação em ambas versões
3. Não usar APIs específicas de versão sem `#if`
