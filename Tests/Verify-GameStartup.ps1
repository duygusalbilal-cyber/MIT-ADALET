$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$package = Join-Path $root 'BuildOutput/MIT-WINDOWS-GAME'
$exe = Get-ChildItem $package -Filter '*MIT*.exe' -File -Recurse |
    Where-Object DirectoryName -Match '[\\/]Binaries[\\/]Win64$' | Select-Object -First 1
if (!$exe) { throw 'Packaged game executable missing.' }
$log = Join-Path $root 'BuildOutput/Startup.log'
if (Test-Path -LiteralPath $log) { Remove-Item -LiteralPath $log }
$process = Start-Process -FilePath $exe.FullName -WorkingDirectory $exe.DirectoryName -WindowStyle Hidden -PassThru -ArgumentList @(
    '-nullrhi', '-unattended', '-nosplash', '-nosound', ('-abslog="' + $log + '"'), '-log'
)
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    do {
        if ($process.HasExited) { throw "Game exited before map load: $($process.ExitCode)" }
        if ((Test-Path -LiteralPath $log) -and
            (Select-String -LiteralPath $log -Pattern 'Load map took .*IlkIz' -Quiet)) {
            Write-Output "Packaged executable loaded IlkIz. Log: $log"
            return
        }
        Start-Sleep -Seconds 2
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for IlkIz. Log: $log"
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id }
}
