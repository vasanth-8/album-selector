param([string]$AndroidSdkDirectory = $env:ANDROID_HOME, [string]$JavaSdkDirectory = $env:JAVA_HOME)
& "$PSScriptRoot/scripts/mobile/Invoke-AndroidBuild.ps1" -Action setup @PSBoundParameters
if (!$?) { exit 1 }
