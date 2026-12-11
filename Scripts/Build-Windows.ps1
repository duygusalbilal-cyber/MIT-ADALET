param([Parameter(Mandatory)][string]$EngineRoot)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'MIT.uproject'
$map = Join-Path $root 'Content/Maps/IlkIz.umap'
if (!(Test-Path -LiteralPath $map)) { throw 'IlkIz.umap eksik.' }
$uat = Join-Path $EngineRoot 'Engine/Build/BatchFiles/RunUAT.bat'
& $uat -WaitForUATMutex BuildCookRun "-project=$project" -platform=Win64 -clientconfig=Development -build -cook -stage -pak -archive "-archivedirectory=$root/BuildOutput/MIT-WINDOWS-GAME" -unattended -utf8output
if ($LASTEXITCODE -ne 0) { throw "BuildCookRun exit code: $LASTEXITCODE" }
