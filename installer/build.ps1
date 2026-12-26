# Builds the app and wraps it in an installer. Needs the .NET SDK and WiX 6.
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; Set-Location $root
$out = Join-Path $env:TEMP 'SpectraPenBuild'
dotnet publish src -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $out -v q
if ($LASTEXITCODE) { throw 'App build failed' }
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /r:System.Windows.Forms.dll "/out:$out\CloseApp.exe" installer\CloseApp.cs
if ($LASTEXITCODE) { throw 'Helper build failed' }
wix build installer\SpectraPen.wxs -arch x64 -d "Exe=$out\SpectraPen.exe" -d "CloseExe=$out\CloseApp.exe" -pdbtype none -o SpectraPen-Setup.msi
if ($LASTEXITCODE) { throw 'Installer build failed' }
Copy-Item "$out\SpectraPen.exe" SpectraPen.exe -Force
Remove-Item src\bin, src\obj -Recurse -Force
