[CmdletBinding()]
param()

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
$exe = & (Join-Path $PSScriptRoot 'build.ps1')
$icon = Join-Path (Split-Path -Parent $exe) 'AppHouse.ico'
$version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
$archiveName = "AppHouse-$version-win-x64.zip"
$dist = Join-Path $PSScriptRoot 'dist'
[void][IO.Directory]::CreateDirectory($dist)
$stage = Join-Path ([IO.Path]::GetTempPath()) ('AppHouse-package-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$files = @($exe,$icon,(Join-Path $PSScriptRoot 'README.md'))
foreach ($entry in 'Install.cmd','Install.ps1','Uninstall.cmd','Uninstall.ps1','Shortcut.ps1') {
    $files += Join-Path $PSScriptRoot ('public\' + $entry)
}
try {
    Copy-Item -LiteralPath $files -Destination $stage
    $zip = Join-Path $dist $archiveName
    Compress-Archive -LiteralPath @(Get-ChildItem -LiteralPath $stage -File |
        Select-Object -ExpandProperty FullName) -DestinationPath $zip -Force
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $archiveName" | Set-Content -LiteralPath "$zip.sha256" -Encoding ASCII
    Write-Output $zip
} finally {
    foreach ($file in Get-ChildItem -LiteralPath $stage -File) { [IO.File]::Delete($file.FullName) }
    [IO.Directory]::Delete($stage)
}
