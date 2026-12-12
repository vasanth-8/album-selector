param([switch]$SkipAndroid)
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw 'Use release_all.sh on macOS/Linux.' }
& "$PSScriptRoot/release.ps1"
if (!$?) { throw 'Windows release checks failed.' }
& "$PSScriptRoot/scripts/windows/Build-Arm64.ps1"
if (!$?) { throw 'Windows ARM64 cross-build failed.' }
if (!$SkipAndroid) {
    & "$PSScriptRoot/build_android.ps1" -Configuration Release -Architecture arm64
    if (!$?) { throw 'Android release build failed.' }
}
& "$PSScriptRoot/scripts/release/Stage-Release.ps1"
Write-Host 'macOS, Linux and iOS native validation require their corresponding CI runners. No remote workflow was triggered.'
