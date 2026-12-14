# Build with the C# compiler shipped inside Windows (.NET Framework 4.x); nothing to install.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force "$root\bin" | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warnaserror `
    "/out:$root\bin\PrivacyScreen.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "$root\src\Program.cs" "$root\src\Overlay.cs" "$root\src\VirtualDisplay.cs"
exit $LASTEXITCODE
