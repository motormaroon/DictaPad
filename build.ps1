# Builds DictaPad.exe from src\*.cs with the C# compiler that ships with Windows (no SDK needed).
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'DictaPad.exe'
if (Get-Process DictaPad -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
    throw 'Exit DictaPad from its tray menu before rebuilding.'
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon = if (Test-Path (Join-Path $PSScriptRoot 'DictaPad.ico')) { "/win32icon:$(Join-Path $PSScriptRoot 'DictaPad.ico')" } else { $null }
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /langversion:5 "/out:$exe" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll $icon $sources
if ($LASTEXITCODE -ne 0) { throw 'DictaPad build failed.' }
