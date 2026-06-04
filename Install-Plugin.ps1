# ============================================================
#  Install-Plugin.ps1
#  Instala o SharedParamInjector no Revit 2026
#  Execute como Administrador se necessário
# ============================================================

$projectRoot  = "C:\Users\sueli\OneDrive\Profissional\PyRevit Plugins\SHARED INJETOR\SharedParamInjector"
$sourceDir    = Join-Path $projectRoot "bin\Release\net48\win-x64"
$sourceDll    = Join-Path $sourceDir   "SharedParamInjector.dll"
$sourceAddin  = Join-Path $projectRoot "SharedParamInjector.addin"

$revitAddins  = "C:\ProgramData\Autodesk\Revit\Addins\2026"
$pluginDir    = Join-Path $revitAddins "SharedParamInjector"

# --- Verificações prévias ---------------------------------------------------

if (-not (Test-Path $sourceDll)) {
    Write-Error "DLL não encontrada em: $sourceDll`nCompile o projeto em Release x64 antes de executar este script."
    exit 1
}

if (-not (Test-Path $sourceAddin)) {
    Write-Error "Arquivo .addin não encontrado em: $sourceAddin"
    exit 1
}

# --- Passo 1: Criar pasta de destino ----------------------------------------

if (-not (Test-Path $pluginDir)) {
    New-Item -ItemType Directory -Path $pluginDir -Force | Out-Null
    Write-Host "? Pasta criada: $pluginDir"
} else {
    Write-Host "  Pasta já existe: $pluginDir"
}

# --- Passo 2: Copiar a DLL ---------------------------------------------------

Copy-Item -Path $sourceDll -Destination $pluginDir -Force
Write-Host "? DLL copiada para: $pluginDir\SharedParamInjector.dll"

# --- Passo 3: Copiar o .addin para a pasta do Revit --------------------------

$addinDest = Join-Path $revitAddins "SharedParamInjector.addin"
Copy-Item -Path $sourceAddin -Destination $addinDest -Force
Write-Host "? .addin copiado para: $addinDest"

# --- Concluído ---------------------------------------------------------------

Write-Host ""
Write-Host "============================================"
Write-Host " Plugin instalado com sucesso!"
Write-Host " Abra o Revit 2026 para usar o plugin."
Write-Host "============================================"
