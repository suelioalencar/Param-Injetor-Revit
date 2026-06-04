# ============================================================
#  Deploy-Fast.ps1
#  Copia apenas a DLL para a pasta do plugin (sem reinstalar o .addin)
#  Use durante o desenvolvimento: Build ? rodar este script ? Add-In Manager ? Run
#  IMPORTANTE: o Add-In Manager deve estar no modo "Manual Load" (Load Once)
#              para conseguir recarregar a DLL sem reiniciar o Revit.
# ============================================================

$sourceDll  = "C:\Users\sueli\OneDrive\Profissional\PyRevit Plugins\SHARED INJETOR\SharedParamInjector\bin\Release\net48\win-x64\SharedParamInjector.dll"
$destDir    = "C:\ProgramData\Autodesk\Revit\Addins\2026\SharedParamInjector"

if (-not (Test-Path $sourceDll)) {
    Write-Error "DLL não encontrada. Compile o projeto em Release x64 primeiro."
    exit 1
}

Copy-Item -Path $sourceDll -Destination $destDir -Force
Write-Host "? DLL atualizada: $destDir\SharedParamInjector.dll"
Write-Host "  ? No Revit: Add-Ins ? Add-In Manager ? selecione o comando ? Run"
