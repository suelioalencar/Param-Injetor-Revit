# 🔍 Referência Rápida: Revit 2023 vs 2026 - Mapping de APIs

## TL;DR (Muito Longo; Não Leu)

**Status**: Código 2026 NÃO roda em 2023  
**Solução**: Arquivo `RevitVersionCompat.cs` fornecido  
**Tempo**: 4-6 horas para implementar  
**Complexidade**: Média (abstração com `#if`)  

---

## 🔄 Mapeamento de APIs

### ❌ Problema 1: Grupos de Parâmetro

```csharp
// ═══════════════════════════════════════════════════════════
// REVIT 2023
// ═══════════════════════════════════════════════════════════
BuiltInParameterGroup group = (BuiltInParameterGroup)3;  // PG_DATA
ElementId groupId = new ElementId(BuiltInParameterGroup.PG_IDENTITY_DATA);
string label = LabelUtils.GetLabelForGroup(BuiltInParameterGroup.PG_CONSTRUCTION);

// ═══════════════════════════════════════════════════════════
// REVIT 2024+
// ═══════════════════════════════════════════════════════════
ForgeTypeId groupId = GroupTypeId.Data;
ForgeTypeId groupId = GroupTypeId.IdentityData;
string label = LabelUtils.GetLabelForGroup(GroupTypeId.Construction);

// ═══════════════════════════════════════════════════════════
// SOLUÇÃO COM ABSTRAÇÃO
// ═══════════════════════════════════════════════════════════
public static string GetGroupLabel(Definition def)
{
#if REVIT_2023
	return LabelUtils.GetLabelForGroup((BuiltInParameterGroup)def.ParameterGroup);
#else
	return LabelUtils.GetLabelForGroup(def.GetGroupTypeId());
#endif
}
```

---

### ❌ Problema 2: Tipos de Parâmetro

```csharp
// ═══════════════════════════════════════════════════════════
// REVIT 2023
// ═══════════════════════════════════════════════════════════
ParameterType paramType = def.ParameterType;  // Enum obsoleto mas funciona
ParameterType.Length;
ParameterType.String;

// ═══════════════════════════════════════════════════════════
// REVIT 2024+
// ═══════════════════════════════════════════════════════════
ForgeTypeId spec = def.GetDataType();
SpecTypeId.Length;
SpecTypeId.String;

// ═══════════════════════════════════════════════════════════
// SOLUÇÃO COM ABSTRAÇÃO
// ═══════════════════════════════════════════════════════════
public static object GetParameterSpec(Definition def)
{
#if REVIT_2023
	return def.ParameterType;
#else
	return def.GetDataType();
#endif
}
```

---

### ❌ Problema 3: Conversão de Unidades

```csharp
// ═══════════════════════════════════════════════════════════
// REVIT 2023
// ═══════════════════════════════════════════════════════════
ParameterType paramType = def.ParameterType;
FormatOptions fmt = doc.GetUnits().GetFormatOptions(paramType);
DisplayUnitType unit = fmt.GetDisplayUnitType();
double value = UnitUtils.ConvertToInternalUnits(displayVal, unit);

// ═══════════════════════════════════════════════════════════
// REVIT 2024+
// ═══════════════════════════════════════════════════════════
ForgeTypeId spec = def.GetDataType();
FormatOptions fmt = doc.GetUnits().GetFormatOptions(spec);
UnitTypeId unit = fmt.GetUnitTypeId();
double value = UnitUtils.ConvertToInternalUnits(displayVal, unit);

// ═══════════════════════════════════════════════════════════
// SOLUÇÃO COM ABSTRAÇÃO
// ═══════════════════════════════════════════════════════════
public static double ConvertToInternalUnits(double displayVal, object unitType)
{
#if REVIT_2023
	if (unitType is DisplayUnitType displayUnit)
		return UnitUtils.ConvertToInternalUnits(displayVal, displayUnit);
#else
	if (unitType is ForgeTypeId forgeUnit)
		return UnitUtils.ConvertToInternalUnits(displayVal, forgeUnit);
#endif
	return displayVal;
}
```

---

### ❌ Problema 4: Métodos Removidos/Alterados

```csharp
// REVIT 2023 ✅
Definition.ParameterType          // ✅ Existe
LabelUtils.GetLabelForGroup(enum) // ✅ Existe

// REVIT 2024+ ✅
Definition.GetDataType()           // ✅ Novo
LabelUtils.GetLabelForGroup(ForgeTypeId)  // ✅ Assinatura mudou

// REVIT 2023 ❌
Definition.GetDataType()           // ❌ Não existe
LabelUtils.GetLabelForGroup(ForgeTypeId)  // ❌ Não suporta

// REVIT 2024+ ❌
Definition.ParameterType          // ⚠️ Ainda existe mas obsoleto
BuiltInParameterGroup             // ⚠️ Legado, não recomendado
```

---

## 📊 Tabela de Compatibilidade

| Tipo/Método | Revit 2023 | Revit 2024+ | Status |
|------------|-----------|-----------|--------|
| `ForgeTypeId` | ❌ | ✅ | Novo em 2024 |
| `GroupTypeId` | ❌ | ✅ | Novo em 2024 |
| `SpecTypeId` | ❌ | ✅ | Novo em 2024 |
| `ElementId` | ✅ | ✅ | Compatível |
| `BuiltInParameterGroup` | ✅ | ⚠️ | Obsoleto em 2024 |
| `ParameterType` enum | ✅ | ⚠️ | Obsoleto em 2024 |
| `DisplayUnitType` | ✅ | ❌ | Removido em 2024 |
| `UnitTypeId` | ❌ | ✅ | Novo em 2024 |
| `Definition.GetDataType()` | ❌ | ✅ | Novo em 2024 |
| `Definition.ParameterType` | ✅ | ⚠️ | Obsoleto em 2024 |
| `LabelUtils.GetLabelForGroup()` | ✅* | ✅ | *Assinatura diferente |

---

## 🔧 Quick Fix: O Que Mudar

### Se você está em Revit 2026 e quer suportar 2023:

#### Passo 1: Adicionar no `.csproj`
```xml
<DefineConstants>$(DefineConstants);REVIT_2026</DefineConstants>
<!-- e depois -->
<DefineConstants>$(DefineConstants);REVIT_2023</DefineConstants>
<!-- para build 2023 -->
```

#### Passo 2: Importar abstração
```csharp
using SharedParamInjector.Utils;  // RevitVersionCompat
```

#### Passo 3: Trocar chamadas diretas

```csharp
// ❌ ANTES (apenas funciona em 2026)
string group = LabelUtils.GetLabelForGroup(fp.Definition.GetGroupTypeId());

// ✅ DEPOIS (funciona em ambas)
string group = RevitVersionCompat.GetGroupLabel(fp.Definition);
```

---

## 🎯 Checklist Mínimo

- [ ] Copiar `RevitVersionCompat.cs`
- [ ] Adicionar using: `using SharedParamInjector.Utils;`
- [ ] Em `FamilyParamManagerDialog.cs`:
  - [ ] Linha ~415: `RevitVersionCompat.GetGroupLabel()`
  - [ ] Linha ~620: `RevitVersionCompat.GetParameterSpec()`
  - [ ] Linha ~625: `RevitVersionCompat.ConvertFromInternalUnits()`
  - [ ] Linha ~630: `RevitVersionCompat.ConvertToInternalUnits()`
- [ ] Em `FamilyParamInjector.cs`:
  - [ ] Linha ~207: `RevitVersionCompat.ResolveGroupId()`
- [ ] Atualizar `.csproj` com `DefineConstants`
- [ ] Testar build: `dotnet build -p:RevitVersion=2023`

---

## 💡 Dicas

### Build Múltiplo
```powershell
# Revit 2026 (padrão)
dotnet build -c Release

# Revit 2023 (com flag)
dotnet build -c Release -p:RevitVersion=2023
```

### Verificar Definições
```csharp
#if REVIT_2023
	// Código 2023
#elif REVIT_2024
	// Código 2024
#else
	// Código atual (2026)
#endif
```

### Debug
```csharp
System.Diagnostics.Debug.WriteLine(
#if REVIT_2023
	"Compilado para Revit 2023"
#else
	"Compilado para Revit 2026+"
#endif
);
```

---

## 🚨 Erros Comuns

### Erro 1: "ForgeTypeId não existe"
```
❌ Causa: Compilando com Revit 2023 sem abstração
✅ Solução: Usar RevitVersionCompat ou adicionar #if
```

### Erro 2: "GetDataType() não é membro de Definition"
```
❌ Causa: Chamada direta em 2023
✅ Solução: Usar RevitVersionCompat.GetParameterSpec()
```

### Erro 3: "DisplayUnitType não existe"
```
❌ Causa: Usando 2023 API em 2026+
✅ Solução: Usar UnitTypeId em 2026+
```

---

## 📚 Estrutura do Projeto com Dual Support

```
SharedParamInjector/
├── Utils/
│   ├── RevitVersionCompat.cs      ← Abstração (NOVO)
│   ├── FamilyParamInjector.cs     ← Usa abstração
│   └── ...
├── UI/
│   ├── FamilyParamManagerDialog.cs ← Usa abstração
│   └── ...
├── SharedParamInjector.csproj      ← DefineConstants
└── ...

Build:
  Debug/Release     → Revit 2026 (padrão)
  -p:RevitVersion=2023 → Revit 2023
```

---

## 🎓 Resumo Conceitual

```
ANTES (Revit 2026 apenas):
┌─────────────────┐
│   Seu Código    │
│  (usa ForgeId)  │
└────────┬────────┘
		 ↓
	❌ Falha em 2023

DEPOIS (Revit 2023 + 2026):
┌─────────────────┐
│   Seu Código    │
│  (genérico)     │
└────────┬────────┘
		 ↓
  RevitVersionCompat
	↙            ↖
 2023         2026+
(ElementId)  (ForgeId)
   ✅           ✅
```

---

**Versão**: 1.0  
**Atualizado**: 2024  
**Status**: Pronto para implementação
