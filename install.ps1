# Autostart at logon (current user, no admin) and (re)start now. -Uninstall removes it.
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$exe = "$PSScriptRoot\bin\PrivacyScreen.exe"
Get-Process PrivacyScreen -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process
if ($Uninstall) { if (Test-Path $exe) { Start-Process $exe --restore -Wait }; Remove-ItemProperty $run PrivacyScreen -ErrorAction SilentlyContinue; 'uninstalled'; return }
if (-not (Test-Path $exe)) { & "$PSScriptRoot\build.ps1" }
# Virtual display driver (ships with RustDesk); without it the app falls back to the black overlay.
$inf = 'C:\Program Files\RustDesk\usbmmidd_v2\usbmmIdd.inf'
if (-not (Get-CimInstance Win32_PnPEntity -Filter "Name='USB Mobile Monitor Virtual Display'") -and (Test-Path $inf)) {
    Start-Process $exe -Verb RunAs -Wait -ArgumentList '--install-driver', "`"$inf`""
}
Set-ItemProperty $run PrivacyScreen "`"$exe`""
Start-Process $exe
'installed'
