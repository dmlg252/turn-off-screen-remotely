# Build dist\PrivacyScreen.exe with the C# compiler shipped inside Windows; nothing to install.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warnaserror `
    "/out:$root\dist\PrivacyScreen.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "$root\src\*.cs"
exit $LASTEXITCODE
