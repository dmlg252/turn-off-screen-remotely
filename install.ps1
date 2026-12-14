# Autostart at logon (current user, no admin) and (re)start now. -Uninstall removes it.
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$exe = "$PSScriptRoot\bin\PrivacyScreen.exe"
Get-Process PrivacyScreen -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process
if ($Uninstall) { if (Test-Path $exe) { Start-Process $exe --restore -Wait }; Remove-ItemProperty $run PrivacyScreen -ErrorAction SilentlyContinue; 'uninstalled'; return }
if (-not (Test-Path $exe)) { & "$PSScriptRoot\build.ps1" }
# Without the Parsec virtual display driver the app falls back to the black overlay.
if (-not (Get-CimInstance Win32_PnPEntity -Filter "Name='Parsec Virtual Display Adapter'")) {
    Write-Warning 'Parsec VDD missing: install https://builds.parsec.app/vdd/parsec-vdd-0.45.0.0.exe'
}
Set-ItemProperty $run PrivacyScreen "`"$exe`""
Start-Process $exe
'installed'
