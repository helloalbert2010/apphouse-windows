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

function Install-PackageFile([string]$Source, [string]$Destination) {
    $temporary = Join-Path $installDirectory ([Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::Copy($Source, $temporary)
        if ([IO.File]::Exists($Destination)) {
            [IO.File]::Replace($temporary, $Destination, [NullString]::Value, $true)
        } else {
            [IO.File]::Move($temporary, $Destination)
        }
    } finally {
        if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
    }
}

try {
    if ($env:PROCESSOR_ARCHITECTURE -ne 'AMD64' -and $env:PROCESSOR_ARCHITEW6432 -ne 'AMD64') {
        throw '此安装包适用于 x64 版 Windows。'
    }

    if ($TestRoot) {
        $root = [IO.Path]::GetFullPath($TestRoot)
        $installDirectory = Join-Path $root 'Programs\AppHouse'
        $startMenu = Join-Path $root 'StartMenu'
    } else {
        $installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\AppHouse'
        $startMenu = [Environment]::GetFolderPath([Environment+SpecialFolder]::Programs)
        if (-not $startMenu) { throw '无法找到当前用户的开始菜单文件夹。' }
    }

    $files = @('AppHouse.exe', 'AppHouse.ico', 'Uninstall.ps1', 'Uninstall.cmd')
    foreach ($name in $files) {
        if (-not (Get-PlainFile (Join-Path $PSScriptRoot $name))) {
            throw "安装包中缺少 $name。请先解压整个 ZIP，再运行 Install.cmd。"
        }
    }
    $sourceExe = Join-Path $PSScriptRoot 'AppHouse.exe'
    if ([Diagnostics.FileVersionInfo]::GetVersionInfo($sourceExe).ProductName -ne 'AppHouse') {
        throw '安装包中的 AppHouse.exe 无法识别。请重新下载完整的 ZIP。'
    }

    $existingDirectory = Get-Item -LiteralPath $installDirectory -Force -ErrorAction SilentlyContinue
    if ($existingDirectory -and (-not $existingDirectory.PSIsContainer -or
            ($existingDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint))) {
        throw "安装位置需要普通文件夹：$installDirectory"
    }
    foreach ($name in $files + '.apphouse-install') {
        [void](Get-PlainFile (Join-Path $installDirectory $name))
    }
    $appExe = Join-Path $installDirectory 'AppHouse.exe'
    if ([IO.File]::Exists($appExe) -and
            [Diagnostics.FileVersionInfo]::GetVersionInfo($appExe).ProductName -ne 'AppHouse') {
        throw "安装位置已有无法识别的程序：$appExe"
    }
    if (Get-Process -Name AppHouse -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq $appExe }) {
        throw '请关闭正在运行的 AppHouse（可按 Esc），再重新运行安装。'
    }

    $shell = New-Object -ComObject WScript.Shell
    $shortcuts = @((Join-Path $installDirectory 'AppHouse.lnk'), (Join-Path $startMenu 'AppHouse.lnk'))
    foreach ($path in $shortcuts) {
        if ((Get-PlainFile $path) -and $shell.CreateShortcut($path).TargetPath -ine $appExe) {
            throw "发现同名快捷方式占用安装位置。请先移动或重命名该快捷方式：$path"
        }
    }

    [void][IO.Directory]::CreateDirectory($installDirectory)
    [void][IO.Directory]::CreateDirectory($startMenu)
    foreach ($name in $files) {
        Install-PackageFile (Join-Path $PSScriptRoot $name) (Join-Path $installDirectory $name)
    }
    [IO.File]::WriteAllText((Join-Path $installDirectory '.apphouse-install'), 'AppHouse per-user installation')
    foreach ($path in $shortcuts) {
        $shortcut = $shell.CreateShortcut($path)
        $shortcut.TargetPath = $appExe
        $shortcut.Arguments = ''
        $shortcut.IconLocation = (Join-Path $installDirectory 'AppHouse.ico') + ',0'
        $shortcut.WorkingDirectory = $installDirectory
        $shortcut.Description = 'AppHouse'
        $shortcut.Save()
    }

    Write-Host 'AppHouse 安装完成。请从开始菜单搜索 AppHouse。' -ForegroundColor Green
    Write-Host '如需添加到 Nexus，可将此快捷方式拖入程序坞。'
    Write-Host $shortcuts[0]
    exit 0
} catch {
    Write-Host "安装失败。$($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
