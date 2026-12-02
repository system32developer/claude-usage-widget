param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$iscc = (Get-ChildItem "$env:LOCALAPPDATA\Programs\Inno Setup 6", "${env:ProgramFiles(x86)}\Inno Setup 6" -Filter ISCC.exe -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
if (-not $iscc) { throw 'Inno Setup 6 not found (winget install JRSoftware.InnoSetup).' }
if (Test-Path publish) { Remove-Item publish -Recurse -Force }
dotnet publish src/ClaudeUsageWidget -c Release -r win-x64 --self-contained -p:Version=$Version -o publish
& $iscc "/DMyAppVersion=$Version" build/installer.iss
