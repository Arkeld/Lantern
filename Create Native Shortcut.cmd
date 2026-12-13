@echo off
setlocal
set "LANTERN_DIR=%~dp0"
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; $dir=$env:LANTERN_DIR; $app=Join-Path $dir 'Lantern.exe'; $ico=Join-Path $dir 'Lantern.ico'; if(!(Test-Path -LiteralPath $app) -or !(Test-Path -LiteralPath $ico)){throw 'Run Build Lantern.cmd first.'}; $shell=New-Object -ComObject WScript.Shell; $path=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Lantern Native.lnk'; if(Test-Path -LiteralPath $path){if((Read-Host 'Replace the existing Lantern Native desktop shortcut? Type Y to replace') -ne 'Y'){exit 0}}; $link=$shell.CreateShortcut($path); $link.TargetPath=$app; $link.Arguments=''; $link.WorkingDirectory=$dir; $link.IconLocation=$ico+',0'; $link.Description='Lantern Native - Local media gallery'; $link.WindowStyle=1; $link.Save(); Write-Host ('Created '+$path)"
if errorlevel 1 pause
