<#
.SYNOPSIS
  Crea l'installer di ErgoSpeed Next: test, pubblicazione con .NET incluso, Inno Setup.
.DESCRIPTION
  Risultato in artifacts\installer\ErgoSpeedNext-<versione>-setup.exe. La versione è quella di Directory.Build.props.
  Serve Inno Setup 6 (winget install JRSoftware.InnoSetup).
.PARAMETER SenzaTest
  Salta i test (solo per prove ripetute dell'installer).
#>
param([switch]$SenzaTest)
$ErrorActionPreference = 'Stop'

$radice = Split-Path $PSScriptRoot -Parent
[xml]$props = Get-Content (Join-Path $radice 'Directory.Build.props')
$versione = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
if (-not $versione) { throw "Version non trovata in Directory.Build.props" }

$iscc = @(
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 non trovato. Installarlo con: winget install JRSoftware.InnoSetup" }

if (-not $SenzaTest) {
    dotnet test (Join-Path $radice 'ErgoSpeed.slnx')
    if ($LASTEXITCODE -ne 0) { throw "Test non superati: installer non creato" }
}

$pubblicazione = Join-Path $radice 'artifacts\pubblicazione'
if (Test-Path $pubblicazione) { Remove-Item -Recurse -Force $pubblicazione }
dotnet publish (Join-Path $radice 'src\ErgoSpeed.App') -c Release -r win-x64 --self-contained -o $pubblicazione
if ($LASTEXITCODE -ne 0) { throw "Pubblicazione non riuscita" }
if (-not (Test-Path (Join-Path $pubblicazione 'coreclr.dll'))) { throw "La pubblicazione non contiene il runtime .NET" }

& $iscc "/DVersione=$versione" (Join-Path $radice 'installer\ErgoSpeedNext.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup non riuscito" }

$setup = Join-Path $radice "artifacts\installer\ErgoSpeedNext-$versione-setup.exe"
Write-Host "Installer creato: $setup ($([math]::Round((Get-Item $setup).Length / 1MB)) MB)"
