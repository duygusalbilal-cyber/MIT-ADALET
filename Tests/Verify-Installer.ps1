$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$target = Join-Path ([IO.Path]::GetTempPath()) ('mit-test-' + [guid]::NewGuid().ToString('N'))
$installer = Join-Path $root 'BuildOutput/MIT-GAME-INSTALLER.exe'
$arguments = @('--test', ('"' + $target + '"'))
$process = Start-Process -FilePath $installer -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Installer exit code: $($process.ExitCode)" }

$manifest = Join-Path $root 'BuildOutput/Project.sha256'
foreach ($line in Get-Content -LiteralPath $manifest -Encoding UTF8) {
    $sha, $relative = $line -split "`t", 2
    $actual = (Get-FileHash -LiteralPath (Join-Path $target $relative) -Algorithm SHA256).Hash
    if ($actual -ine $sha) { throw "SHA-256 mismatch: $relative" }
}
$second = Start-Process -FilePath $installer -ArgumentList $arguments -Wait -PassThru
if ($second.ExitCode -eq 0) { throw 'Installer overwrote an existing installation.' }
if (!(Test-Path -LiteralPath (Join-Path $target 'MIT-install.log'))) { throw 'Installation log missing.' }
Write-Output "Installer verified in $target"
