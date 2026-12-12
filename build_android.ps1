param([ValidateSet('Debug','Release')][string]$Configuration='Debug', [ValidateSet('arm64','x64','universal')][string]$Architecture='arm64', [string]$AndroidSdkDirectory=$env:ANDROID_HOME, [string]$JavaSdkDirectory=$env:JAVA_HOME, [switch]$Signed)
& "$PSScriptRoot/scripts/mobile/Invoke-AndroidBuild.ps1" -Action build @PSBoundParameters
if (!$?) { exit 1 }
