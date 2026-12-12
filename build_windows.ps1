param([string]$Runtime='win-x64')
& "$PSScriptRoot/build.ps1" -Runtime $Runtime
if (!$?) { exit 1 }
