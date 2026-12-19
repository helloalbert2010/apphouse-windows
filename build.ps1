$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$bin = Join-Path $root 'bin'
[void][System.IO.Directory]::CreateDirectory($bin)
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    "/out:$bin\AppHouse.exe", "/win32manifest:$root\app.manifest", "/win32icon:$root\AppHouse.ico",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Xaml.dll', '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll', "/r:$framework\WPF\WindowsBase.dll", "/r:$framework\WPF\PresentationCore.dll",
    "/r:$framework\WPF\PresentationFramework.dll", "/r:$framework\WPF\UIAutomationTypes.dll",
    "/r:$framework\WPF\UIAutomationProvider.dll")
$sources = Get-ChildItem -LiteralPath $root -Filter '*.cs' -File | Select-Object -ExpandProperty FullName
& $compiler @options @sources
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed ($LASTEXITCODE)" }
Copy-Item -LiteralPath "$root\AppHouse.ico" -Destination $bin -Force
Write-Output "$bin\AppHouse.exe"
