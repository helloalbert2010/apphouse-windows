@echo off
setlocal
set "apphouse_original=%CD%"
set "apphouse_script=%~dp0Uninstall.ps1"
rem Leave the batch context before uninstall deletes this command file.
(goto) 2>nul & (
    cd /d "%TEMP%" && "%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%apphouse_script%" %*
    if errorlevel 1 (
        echo(
        pause
        if exist "%apphouse_original%\." cd /d "%apphouse_original%"
        "%ComSpec%" /d /c exit 1
    ) else (
        echo(
        pause
        if exist "%apphouse_original%\." cd /d "%apphouse_original%"
        "%ComSpec%" /d /c exit 0
    )
)
