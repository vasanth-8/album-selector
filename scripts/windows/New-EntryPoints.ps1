$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
foreach ($action in @('setup','run','test','build','build_installer','release','clean','download_models','verify_release','benchmark')) {
    $ps = 'param([string]$Runtime = ''win-x64'', [string]$Configuration = ''Release'', [string]$Version = ''0.2.0'')' + "`r`n" + '& "$PSScriptRoot/scripts/windows/Invoke-AlbumBuild.ps1" -Action ' + $action + ' -Runtime $Runtime -Configuration $Configuration -Version $Version' + "`r`n" + 'if (!$?) { exit 1 }' + "`r`n"
    Set-Content -LiteralPath (Join-Path $projectRoot ($action + '.ps1')) -Value $ps -Encoding UTF8
    $bat = '@echo off' + "`r`n" + 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0' + $action + '.ps1" %*' + "`r`n" + 'if errorlevel 1 (echo Operation failed. & pause & exit /b 1)' + "`r`n"
    Set-Content -LiteralPath (Join-Path $projectRoot ($action + '.bat')) -Value $bat -Encoding ASCII
}
