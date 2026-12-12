# Installs the built installer into a temporary folder, checks the result, installs it again over
# itself (an upgrade), then uninstalls and checks everything is gone. Run release.ps1 first.
# Leaves any real DictaPad installation alone: it refuses to run if DictaPad is already installed.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = (Get-Item -LiteralPath (Join-Path $root 'DictaPad.exe')).VersionInfo.ProductVersion
$setup = Join-Path $root "dist\DictaPad-Setup-$version.exe"
if (!(Test-Path -LiteralPath $setup)) { throw "Build the installer first: .\release.ps1 ($setup is missing)." }

$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{72D33A79-2C93-4DB2-82C2-BE69BCA2C6BD}_is1'
if (Test-Path $uninstallKey) { throw 'DictaPad is installed on this PC; uninstall it before running this test.' }

$dir = Join-Path ([System.IO.Path]::GetTempPath()) ('DictaPad-install-test-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$failures = 0
function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "ok    $what" } else { Write-Host "FAIL  $what"; $script:failures++ }
}
function Run-Setup([string]$exe, [string[]]$arguments) {
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
    if (!$p.WaitForExit(120000)) { throw "$exe did not finish within 2 minutes." }
    return $p.ExitCode
}
# The silent install starts DictaPad (as an update would); close it again.
function Close-Installed {
    $installed = Join-Path $dir 'DictaPad.exe'
    if (Test-Path $installed) { Start-Process $installed -ArgumentList '--exit' -Wait }
}

$quiet = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/DIR=`"$dir`""

Check ((Run-Setup $setup $quiet) -eq 0) 'install exits with 0'
Start-Sleep -Seconds 2
Check (Test-Path (Join-Path $dir 'DictaPad.exe')) 'DictaPad.exe installed'
Check (Test-Path (Join-Path $dir 'unins000.exe')) 'uninstaller installed'
Check (Test-Path $uninstallKey) 'listed in Installed apps'
Check ((Get-ItemProperty $uninstallKey).DisplayVersion -eq $version) "listed as version $version"
Check ([bool](Get-Process DictaPad -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $dir 'DictaPad.exe') })) 'started after a silent install'
$run = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name DictaPad -ErrorAction SilentlyContinue).DictaPad
Check (-not $run -or $run -notlike "*$dir*") 'Start with Windows left off by default'

$test = Start-Process (Join-Path $dir 'DictaPad.exe') -ArgumentList '--self-test' -Wait -PassThru
Check ($test.ExitCode -eq 0) 'installed copy passes --self-test'
Remove-Item (Join-Path $dir 'DictaPad.self-test.txt') -ErrorAction SilentlyContinue

Check ((Run-Setup $setup $quiet) -eq 0) 'upgrade over a running copy exits with 0'
Start-Sleep -Seconds 2
Check (@(Get-Process DictaPad -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $dir 'DictaPad.exe') }).Count -eq 1) 'exactly one copy running after the upgrade'
Close-Installed

Check ((Run-Setup (Join-Path $dir 'unins000.exe') '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') -eq 0) 'uninstall exits with 0'
Start-Sleep -Seconds 3 # the uninstaller finishes removing itself after it exits
Check (!(Test-Path (Join-Path $dir 'DictaPad.exe'))) 'DictaPad.exe removed'
Check (!(Test-Path $uninstallKey)) 'removed from Installed apps'
Check (!(Get-Process DictaPad -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $dir 'DictaPad.exe') })) 'no installed copy left running'

Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
if ($failures -eq 0) { Write-Host "`nPASS"; exit 0 } else { Write-Host "`nFAIL: $failures check(s)"; exit 1 }
