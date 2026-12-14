# Autostart at logon (current user, no admin) and (re)start now. -Uninstall removes it.
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$exe = "$PSScriptRoot\bin\PrivacyScreen.exe"
Get-Process PrivacyScreen -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process
if ($Uninstall) { Remove-ItemProperty $run PrivacyScreen -ErrorAction SilentlyContinue; 'uninstalled'; return }
if (-not (Test-Path $exe)) { & "$PSScriptRoot\build.ps1" }
Set-ItemProperty $run PrivacyScreen "`"$exe`""
Start-Process $exe
'installed'
