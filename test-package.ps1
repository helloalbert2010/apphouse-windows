[CmdletBinding()]
param([string]$Archive)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
if (-not $Archive) { $Archive = & (Join-Path $PSScriptRoot 'package.ps1') }
$archiveFile = Get-Item -LiteralPath $Archive
$sha = ((Get-Content -LiteralPath ($archiveFile.FullName + '.sha256') -Raw).Trim() -split '\s+')[0]
if ((Get-FileHash -LiteralPath $archiveFile.FullName -Algorithm SHA256).Hash -ine $sha) {
    throw 'ZIP checksum mismatch'
}

$root = Join-Path ([IO.Path]::GetTempPath()) ('AppHouse test ' + [Guid]::NewGuid().ToString('N'))
$extract = Join-Path $root 'Extracted files'
$testRoot = Join-Path $root ('User ' + [char]0x6D4B + [char]0x8BD5 + [char]::ConvertFromUtf32(0x1F30E) + ' (&)')
$programs = Join-Path $testRoot 'Programs\AppHouse'
$start = Join-Path $testRoot 'StartMenu\AppHouse.lnk'
$app = Join-Path $programs 'AppHouse.exe'
$ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'

function Run-AppHouseScript([string]$Path) {
    & $ps -NoLogo -NoProfile -ExecutionPolicy Bypass -File $Path -TestRoot $testRoot
    if ($LASTEXITCODE -ne 0) { throw "Script failed: $Path" }
}

try {
    Expand-Archive -LiteralPath $archiveFile.FullName -DestinationPath $extract
    $expected = @('AppHouse.exe','AppHouse.ico','Install.cmd','Install.ps1','Uninstall.cmd','Uninstall.ps1','Shortcut.ps1','README.md')
    $actual = @(Get-ChildItem -LiteralPath $extract -Force | Select-Object -ExpandProperty Name)
    if (Compare-Object $expected $actual) { throw "Unexpected ZIP contents: $($actual -join ', ')" }
    . (Join-Path $extract 'Shortcut.ps1')

    $installer = Join-Path $extract 'Install.ps1'
    Run-AppHouseScript $installer
    if ((Get-FileHash -LiteralPath $app).Hash -ne (Get-FileHash -LiteralPath (Join-Path $extract 'AppHouse.exe')).Hash) {
        throw 'Installed app does not match the ZIP'
    }
    foreach ($linkPath in $start, (Join-Path $programs 'AppHouse.lnk')) {
        if (-not (Test-Path -LiteralPath $linkPath) -or [AppHouse.Setup.Shortcut]::ReadTarget($linkPath) -ine $app) {
            throw "Wrong shortcut target: $linkPath"
        }
    }
    $userData = Join-Path $testRoot 'AppHouse\Apps'
    [void][IO.Directory]::CreateDirectory($userData)
    $keep = Join-Path $userData 'Keep me.txt'
    [IO.File]::WriteAllText($keep,'unchanged')
    $keepOther = Join-Path $programs 'Unrelated file.txt'
    [IO.File]::WriteAllText($keepOther,'unchanged')
    Run-AppHouseScript $installer
    Run-AppHouseScript (Join-Path $programs 'Uninstall.ps1')
    foreach ($file in $app, $start, (Join-Path $programs 'AppHouse.lnk')) {
        if (Test-Path -LiteralPath $file) { throw "Uninstaller left a file: $file" }
    }
    foreach ($file in $keep, $keepOther) {
        if ([IO.File]::ReadAllText($file) -cne 'unchanged') { throw "User file changed: $file" }
    }
    Write-Output 'Package passed checksum, clean install, update, shortcut and uninstall checks.'
} finally {
    # Only remove the uniquely named test fixture under the system temporary folder.
    $normalized = [IO.Path]::GetFullPath($root)
    if ($normalized -eq $root -and (Split-Path -Leaf $normalized) -match '^AppHouse test [a-f0-9]{32}$' -and
            (Test-Path -LiteralPath $normalized -PathType Container)) {
        Remove-Item -LiteralPath $normalized -Recurse -Force
    }
}
