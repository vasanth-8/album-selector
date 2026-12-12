param([ValidateSet('arm64','x64')][string]$Architecture='x64', [string]$AndroidSdkDirectory=$env:ANDROID_HOME, [string]$JavaSdkDirectory=$env:JAVA_HOME)
& "$PSScriptRoot/scripts/mobile/Invoke-AndroidBuild.ps1" -Action run @PSBoundParameters
if (!$?) { exit 1 }
