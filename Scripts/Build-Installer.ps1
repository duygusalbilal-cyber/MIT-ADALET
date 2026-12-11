$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'BuildOutput'
$zip = Join-Path $output 'Project.zip'
$manifest = Join-Path $output 'Project.sha256'
$installer = Join-Path $output 'MIT-GAME-INSTALLER.exe'
if (!(Test-Path (Join-Path $root 'Content/Maps/IlkIz.umap'))) { throw 'Gerçek Unreal haritası gerekli.' }
New-Item -ItemType Directory -Force $output | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
$entries = @(Get-Item -LiteralPath (Join-Path $root 'MIT.uproject'))
foreach ($directory in @('Config','Content','Docs','Installer','Scripts','Source')) {
    $entries += Get-ChildItem -LiteralPath (Join-Path $root $directory) -Recurse -File
}
$archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    $hashes = foreach ($file in $entries) {
        $relative = $file.FullName.Substring($root.Length + 1).Replace('\','/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $relative) | Out-Null
        "{0}`t{1}" -f (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
    }
} finally {
    $archive.Dispose()
}
[IO.File]::WriteAllLines($manifest, [string[]]$hashes, [Text.UTF8Encoding]::new($false))

$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /target:winexe /platform:x64 /reference:System.IO.Compression.dll /reference:System.Windows.Forms.dll "/resource:$zip,project" "/resource:$manifest,manifest" "/out:$installer" (Join-Path $root 'Installer/Program.cs')
if ($LASTEXITCODE -ne 0) { throw "Kurucu derlenemedi: $LASTEXITCODE" }
