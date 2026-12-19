[CmdletBinding()]
param([string]$TestRoot)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

function Get-PlainFile([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    if ($item -and ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint))) {
        throw "此位置需要普通文件：$Path"
    }
    return $item
}

try {
    if ($TestRoot) {
        $root = [IO.Path]::GetFullPath($TestRoot)
        $installDirectory = Join-Path $root 'Programs\AppHouse'
        $startMenu = Join-Path $root 'StartMenu'
    } else {
        $installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\AppHouse'
        $startMenu = [Environment]::GetFolderPath([Environment+SpecialFolder]::Programs)
    }

    $directory = Get-Item -LiteralPath $installDirectory -Force -ErrorAction SilentlyContinue
    if (-not $directory) {
        Write-Host '未找到 AppHouse 安装。'
        exit 0
    }
    if (-not $directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "安装位置需要普通文件夹：$installDirectory"
    }
    $appExe = Join-Path $installDirectory 'AppHouse.exe'
    $marker = Join-Path $installDirectory '.apphouse-install'
    $knownExe = Get-PlainFile $appExe
    if ($knownExe -and [Diagnostics.FileVersionInfo]::GetVersionInfo($appExe).ProductName -ne 'AppHouse') {
        throw "此路径下的程序无法识别：$appExe"
    }
    $knownMarker = Get-PlainFile $marker
    if (-not $knownExe -and -not ($knownMarker -and
            [IO.File]::ReadAllText($marker) -ceq 'AppHouse per-user installation')) {
        Write-Host '未找到 AppHouse 安装。'
        exit 0
    }
    if (Get-Process -Name AppHouse -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq $appExe }) {
        throw '请关闭正在运行的 AppHouse（可按 Esc），再重新运行卸载。'
    }

    . (Join-Path $PSScriptRoot 'Shortcut.ps1')
    $shortcuts = @((Join-Path $installDirectory 'AppHouse.lnk'))
    if ($startMenu) { $shortcuts += (Join-Path $startMenu 'AppHouse.lnk') }
    $remove = @($appExe)
    foreach ($path in $shortcuts) {
        if ((Get-PlainFile $path) -and [AppHouse.Setup.Shortcut]::ReadTarget($path) -ieq $appExe) {
            $remove += $path
        }
    }
    foreach ($name in @('AppHouse.ico', 'Uninstall.cmd', 'Uninstall.ps1', 'Shortcut.ps1')) {
        $path = Join-Path $installDirectory $name
        if (Get-PlainFile $path) { $remove += $path }
    }
    $remove += $marker
    foreach ($path in $remove) {
        if ([IO.File]::Exists($path)) { Remove-Item -LiteralPath $path -Force }
    }

    # Delete the installation folder only when empty, using a non-recursive call.
    if (-not (Get-ChildItem -LiteralPath $installDirectory -Force | Select-Object -First 1)) {
        try {
            [IO.Directory]::Delete($installDirectory, $false)
        } catch {
            Write-Host "空的安装文件夹仍被占用，可稍后手动删除。$installDirectory"
        }
    }

    Write-Host 'AppHouse 已卸载。你的应用快捷方式仍保留。' -ForegroundColor Green
    Write-Host '如果之前已将 AppHouse 添加到 Nexus，请从程序坞移除对应图标。'
    exit 0
} catch {
    Write-Host "卸载失败。$($_.Exception.Message)" -ForegroundColor Red
    if ($TestRoot) { Write-Host $_.ScriptStackTrace }
    exit 1
}
