param([string]$Runtime = 'win-x64', [string]$Configuration = 'Release', [string]$Version = '')
& "$PSScriptRoot/scripts/windows/Invoke-AlbumBuild.ps1" -Action build_installer -Runtime $Runtime -Configuration $Configuration -Version $Version
if (!$?) { exit 1 }

