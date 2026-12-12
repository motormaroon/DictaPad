# Redraws DictaPad.ico from src\IconArt.cs. Run it only when the icon's look changes, then rebuild.
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$tool = Join-Path ([System.IO.Path]::GetTempPath()) 'DictaPad-MakeIcon.exe'
& $compiler /nologo /target:exe /platform:x64 /langversion:5 /warnaserror+ "/out:$tool" /reference:System.Drawing.dll `
    (Join-Path $PSScriptRoot 'tools\MakeIcon.cs') (Join-Path $PSScriptRoot 'src\IconArt.cs') (Join-Path $PSScriptRoot 'src\Native.cs')
if ($LASTEXITCODE -ne 0) { throw 'The icon tool did not build.' }
& $tool (Join-Path $PSScriptRoot 'DictaPad.ico')
if ($LASTEXITCODE -ne 0) { throw 'The icon was not written.' }
Remove-Item $tool
Write-Host 'Wrote DictaPad.ico'
