param([string]$Version = '0.2.0')
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$installer = Join-Path $projectRoot 'release/AlbumSelector-Windows-x64-Setup.exe'
$installRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts/install-test'))
$artifacts = Join-Path $projectRoot 'artifacts'
if (!$installRoot.StartsWith($projectRoot + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe install test directory.' }
if (!(Test-Path -LiteralPath $installer)) { throw 'Build the installer first.' }
if (Test-Path -LiteralPath 'HKCU:\Software\Classes\AlbumSelector.Project') { throw 'An existing Album Selector registration was found. Test in a clean account to preserve it.' }
$arguments = @('/CURRENTUSER','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/NOICONS',('/DIR="' + $installRoot + '"'),('/LOG="' + (Join-Path $artifacts 'install-test.log') + '"'))
$process = Start-Process -FilePath $installer -ArgumentList $arguments -PassThru -WindowStyle Hidden
if (!$process.WaitForExit(60000)) { throw 'Installer test exceeded one minute; inspect the process before continuing.' }
if ($process.ExitCode -ne 0) { throw "Installer exited $($process.ExitCode)" }
try {
    $exe = Join-Path $installRoot 'AlbumSelector.exe'
    if (!(Test-Path -LiteralPath $exe)) { throw 'Installed executable missing.' }
    if (!(Test-Path -LiteralPath (Join-Path $installRoot 'coreclr.dll'))) { throw 'Installed self-contained runtime missing.' }
    $env:ALBUMSELECTOR_DATA = Join-Path $artifacts 'install-test-data'
    $app = Start-Process -FilePath $exe -ArgumentList '--benchmark-startup' -PassThru -WindowStyle Hidden
    if (!$app.WaitForExit(30000)) { $app.Kill(); throw 'Installed app did not complete startup benchmark.' }
    if ($app.ExitCode -ne 0) { throw "Installed app exited $($app.ExitCode)" }
    $startup = Join-Path $env:ALBUMSELECTOR_DATA 'startup-benchmark.json'
    if (!(Test-Path -LiteralPath $startup)) { throw 'Installed startup benchmark output is missing.' }
    Copy-Item -LiteralPath $startup -Destination (Join-Path $artifacts 'STARTUP_BENCHMARK.json') -Force
    @('Installer executed successfully on development host.', 'Installed self-contained executable launched and exited successfully.', 'Runtime benchmark: STARTUP_BENCHMARK.json', 'This host has .NET SDKs; clean-machine validation is still pending.', 'Interactive desktop inspection remains blocked by Computer Use app access.') | Set-Content -LiteralPath (Join-Path $artifacts 'INSTALL_REPORT.txt')
} finally {
    $uninstaller = Join-Path $installRoot 'unins000.exe'
    if (Test-Path -LiteralPath $uninstaller) {
        $uninstall = Start-Process -FilePath $uninstaller -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -WindowStyle Hidden
        if (!$uninstall.WaitForExit(60000)) { throw 'Test uninstall exceeded one minute.' }
        if ($uninstall.ExitCode -ne 0) { throw "Test uninstall exited $($uninstall.ExitCode)" }
    }
    Remove-Item Env:\ALBUMSELECTOR_DATA -ErrorAction SilentlyContinue
}
Write-Host 'Install, installed startup and uninstall tests completed on the development host.'
