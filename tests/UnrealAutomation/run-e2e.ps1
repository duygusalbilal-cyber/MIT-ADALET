# Gerçek Unreal Engine uçtan uca testi (yerel makinede).
# Örnek: .\tests\UnrealAutomation\run-e2e.ps1 -Engine "C:\Program Files\Epic Games\UE_5.9" -Work "D:\ForgeE2E"
param(
  [Parameter(Mandatory = $true)][string]$Engine,
  [string]$Work = "$env:TEMP\forge-e2e",
  [switch]$SkipPackage
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
dotnet build "$root\tests\Forge.Tests" -c Release
$args = @('--unreal-e2e', "--engine=$Engine", "--work=$Work", "--junit=$Work\unreal-e2e.xml")
if ($SkipPackage) { $args += '--skip-package' }
dotnet run --project "$root\tests\Forge.Tests" -c Release --no-build -- @args
Write-Host "Rapor: $Work\unreal-e2e.xml"
exit $LASTEXITCODE
