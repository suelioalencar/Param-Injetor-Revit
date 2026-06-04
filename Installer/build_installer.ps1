Param(
	[string]$Configuration = "Release",
	[string]$Version = "1.0.0",
	[string]$ConfuserCliPath = ".\tools\ConfuserEx\Confuser.CLI.exe",
	[string]$WixBinPath = ""
)

$ErrorActionPreference = "Stop"

function Write-Step([string]$msg) {
	Write-Host "`n=== $msg ===" -ForegroundColor Cyan
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Resolve-Path (Join-Path $root "..")
Set-Location $root

Write-Step "1) Compilar plugin"
dotnet build .\SharedParamInjector.csproj -c $Configuration

Write-Step "2) Ofuscar com ConfuserEx"
if (-not (Test-Path $ConfuserCliPath)) {
	throw "Confuser.CLI não encontrado em: $ConfuserCliPath"
}
if (Test-Path .\Confused) { Remove-Item .\Confused -Recurse -Force }
& $ConfuserCliPath -n .\Obfuscation\confuserEx_config.crproj

$obfCandidates = @(
	".\Confused\SharedParamInjector.dll",
	".\bin\x64\Release\Confused\SharedParamInjector.dll",
	".\Obfuscation\Confused\SharedParamInjector.dll"
)

$obfDll = $obfCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $obfDll) {
	throw "DLL ofuscada não gerada. Locais verificados: $($obfCandidates -join ', ')"
}

if (-not (Test-Path .\Confused)) { New-Item -ItemType Directory -Path .\Confused | Out-Null }
Copy-Item -Path $obfDll -Destination .\Confused\SharedParamInjector.dll -Force

Write-Step "3) Gerar MSI (WiX)"
$wxs = ".\Installer\Wix\SLToolsSetup.wxs"
$wixObj = ".\Installer\Wix\SLToolsSetup.wixobj"
$msi = ".\Installer\Wix\SLTools_v$Version.msi"
$exe = ".\Installer\Wix\Setup_SLTools_v$Version.exe"

$candleExe = $null
$lightExe = $null
$wixExe = $null

if (-not [string]::IsNullOrWhiteSpace($WixBinPath)) {
	$c = Join-Path $WixBinPath "candle.exe"
	$l = Join-Path $WixBinPath "light.exe"
	$w = Join-Path $WixBinPath "wix.exe"
	if ((Test-Path $c) -and (Test-Path $l)) { $candleExe = $c; $lightExe = $l }
	elseif (Test-Path $w) { $wixExe = $w }
}

if (-not $candleExe -and -not $wixExe) {
	$candidateBins = @(
		"C:\Program Files (x86)\WiX Toolset v3.14\bin",
		"C:\Program Files\WiX Toolset v3.14\bin",
		"C:\Program Files (x86)\WiX Toolset v3.11\bin",
		"C:\Program Files\WiX Toolset v3.11\bin",
		"C:\Program Files\WiX Toolset v4\bin",
		"C:\Program Files (x86)\WiX Toolset v4\bin"
	)

	foreach ($bin in $candidateBins) {
		$c = Join-Path $bin "candle.exe"
		$l = Join-Path $bin "light.exe"
		$w = Join-Path $bin "wix.exe"
		if ((Test-Path $c) -and (Test-Path $l)) { $candleExe = $c; $lightExe = $l; break }
		if (Test-Path $w) { $wixExe = $w; break }
	}
}

if (-not $candleExe -and -not $wixExe) {
	$cmdCandle = (Get-Command candle.exe -ErrorAction SilentlyContinue)
	$cmdLight = (Get-Command light.exe -ErrorAction SilentlyContinue)
	$cmdWix = (Get-Command wix.exe -ErrorAction SilentlyContinue)
	if ($cmdCandle -and $cmdLight) { $candleExe = $cmdCandle.Source; $lightExe = $cmdLight.Source }
	elseif ($cmdWix) { $wixExe = $cmdWix.Source }
}

if ($candleExe -and $lightExe) {
	& $candleExe -ext WixUIExtension -ext WixUtilExtension -out $wixObj $wxs
	& $lightExe  -ext WixUIExtension -ext WixUtilExtension -sice:ICE38 -sice:ICE64 -sice:ICE91 -out $msi $wixObj
}
elseif ($wixExe) {
	& $wixExe build "$wxs" -ext WixToolset.UI.wixext -ext WixToolset.Util.wixext -o "$msi"
}
else {
	throw "WiX não encontrado. Instale WiX v3 (candle/light) ou WiX v4 (wix.exe), ou informe -WixBinPath."
}

if (-not (Test-Path $msi)) {
	throw "MSI não gerado: $msi"
}

Write-Step "4) Gerar Setup EXE único (IExpress)"
$msiName = "SLTools_v$Version.msi"
$msiSourceDir = (Resolve-Path ".\Installer\Wix").Path
$setupTarget = (Resolve-Path ".\Installer\Wix").Path + "\Setup_SLTools_v$Version.exe"

$sed = @"
[Version]
Class=IEXPRESS
SEDVersion=3

[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=1
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=I
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName=$setupTarget
FriendlyName=SL Tools Setup
AppLaunched=msiexec /i ""$msiName"" /qn
PostInstallCmd=<None>
AdminQuietInstCmd=msiexec /i ""$msiName"" /qn
UserQuietInstCmd=msiexec /i ""$msiName"" /qn
SourceFiles=SourceFiles

[SourceFiles]
SourceFiles0=$msiSourceDir\

[SourceFiles0]
%FILE0%= 

[Strings]
FILE0=$msiName
"@

$sedPath = ".\Installer\Wix\package.sed"
Set-Content -Path $sedPath -Value $sed -Encoding ASCII

$iexpress = "$env:WINDIR\System32\iexpress.exe"
if (-not (Test-Path $iexpress)) { throw "IExpress não encontrado." }
& $iexpress /N $sedPath

if (-not (Test-Path $exe)) {
	throw "Setup EXE não gerado: $exe"
}

Write-Step "Concluído"
Write-Host "Setup final: $exe" -ForegroundColor Green
