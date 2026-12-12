# Builds what goes on a GitHub release into dist\:
#   DictaPad-<version>-portable.zip   DictaPad.exe, README.md and LICENSE, to run from any folder
#   DictaPad-Setup-<version>.exe      the installer
#   SHA256SUMS.txt                    checksums of both, which Help > Check for updates verifies
# The version is set once, in src\Program.cs. With -Publish it also creates the GitHub release
# v<version> with all three attached (needs gh, and the repository to exist).
param([switch]$Publish, [string]$InnoCompiler)
$ErrorActionPreference = 'Stop'

function Find-InnoCompiler {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $folders = @("${env:ProgramFiles(x86)}\Inno Setup 6", "$env:ProgramFiles\Inno Setup 6", "$env:LOCALAPPDATA\Programs\Inno Setup 6")
    foreach ($key in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
                     'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
                     'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1') {
        $location = (Get-ItemProperty $key -ErrorAction SilentlyContinue).InstallLocation
        if ($location) { $folders += $location }
    }
    foreach ($folder in $folders) {
        $path = Join-Path $folder 'ISCC.exe'
        if (Test-Path -LiteralPath $path) { return $path }
    }
    throw 'Inno Setup 6 was not found. Install it (winget install JRSoftware.InnoSetup) or pass -InnoCompiler with the path to ISCC.exe.'
}

& (Join-Path $PSScriptRoot 'build.ps1')
$exe = Join-Path $PSScriptRoot 'DictaPad.exe'

$test = Start-Process $exe -ArgumentList '--self-test' -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "The self-test failed; see $(Join-Path $PSScriptRoot 'DictaPad.self-test.txt')." }

$version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$zip = Join-Path $dist "DictaPad-$version-portable.zip"
Compress-Archive -Force -DestinationPath $zip -LiteralPath $exe, (Join-Path $PSScriptRoot 'README.md'), (Join-Path $PSScriptRoot 'LICENSE')

if (!$InnoCompiler) { $InnoCompiler = Find-InnoCompiler }
& $InnoCompiler /Qp (Join-Path $PSScriptRoot 'installer\DictaPad.iss')
if ($LASTEXITCODE -ne 0) { throw "The installer did not build (ISCC exit code $LASTEXITCODE)." }
$setup = Join-Path $dist "DictaPad-Setup-$version.exe"

# The sha256sum format: "<hash>  <file name>", one line each, LF endings.
$sums = Join-Path $dist 'SHA256SUMS.txt'
$lines = foreach ($file in $setup, $zip) {
    '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant(), (Split-Path $file -Leaf)
}
[System.IO.File]::WriteAllText($sums, ($lines -join "`n") + "`n")

Get-Item -LiteralPath $setup, $zip, $sums | Select-Object Name, Length

if ($Publish) {
    $tag = "v$version"
    $notes = @"
Two ways to get DictaPad $version. Both need Windows 10 (version 1703) or later and nothing else.

- **DictaPad-Setup-$version.exe**: installs for you alone, with no administrator prompt. Adds a Start menu entry and an uninstaller in Settings > Apps, and can start DictaPad when you sign in.
- **DictaPad-$version-portable.zip**: just the program. Unzip it anywhere and run DictaPad.exe.

Neither file is code-signed yet, so Windows SmartScreen may warn the first time: choose **More info**, then **Run anyway**.
"@
    gh release create $tag $setup $zip $sums --title "DictaPad $version" --notes $notes
    if ($LASTEXITCODE -ne 0) { throw 'gh release create failed.' }
}
