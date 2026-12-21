param(
    [ValidateSet('setup','build','run')][string]$Action = 'build',
    [ValidateSet('Debug','Release')][string]$Configuration = 'Debug',
    [ValidateSet('arm64','x64','universal')][string]$Architecture = 'arm64',
    [string]$AndroidSdkDirectory = $env:ANDROID_HOME,
    [string]$JavaSdkDirectory = $env:JAVA_HOME,
    [switch]$Signed
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Set-Location -LiteralPath $root
if (!$AndroidSdkDirectory) { $AndroidSdkDirectory = Join-Path $root 'artifacts/android-sdk' }
if (!$JavaSdkDirectory) {
    $java = Get-Command javac -ErrorAction Stop
    $JavaSdkDirectory = Split-Path (Split-Path $java.Source)
}
$project = 'src/AlbumSelector.Android/AlbumSelector.Android.csproj'
function Invoke-Dotnet { & dotnet @args; if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE)" } }
$common = @('-p:UseDirectML=false', '-p:ExternalMobileModels=true', "-p:AndroidSdkDirectory=$AndroidSdkDirectory", "-p:JavaSdkDirectory=$JavaSdkDirectory")
& ./set_version.ps1 -Check
if ($Action -eq 'setup') {
    Invoke-Dotnet workload restore $project
    Invoke-Dotnet build $project -t:InstallAndroidDependencies @common -p:AcceptAndroidSdkLicenses=True
    return
}
if (!(Test-Path -LiteralPath $AndroidSdkDirectory)) { throw 'Run setup_android.ps1 first.' }
$rid = @()
if ($Architecture -ne 'universal') { $rid = @("-p:RuntimeIdentifier=android-$Architecture") }
if ($Action -eq 'run') {
    Invoke-Dotnet build $project -c Debug @common @rid -t:Run
    return
}
$signing = @()
$secretDirectory = $null
if ($Signed) {
    foreach ($name in @('ANDROID_KEYSTORE_PATH','ANDROID_KEYSTORE_PASSWORD','ANDROID_KEY_ALIAS','ANDROID_KEY_PASSWORD')) {
        if (![Environment]::GetEnvironmentVariable($name)) { throw "Missing signing environment variable: $name" }
    }
    if ($Configuration -ne 'Release') { throw 'Release signing requires -Configuration Release.' }
    $secretDirectory = Join-Path $root ('artifacts/signing-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $secretDirectory | Out-Null
    if ($env:OS -eq 'Windows_NT') {
        & icacls $secretDirectory /inheritance:r /grant:r "$([Security.Principal.WindowsIdentity]::GetCurrent().Name):(OI)(CI)F" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Cannot restrict signing directory permissions.' }
    } else { & chmod 700 $secretDirectory; if ($LASTEXITCODE -ne 0) { throw 'Cannot restrict signing directory permissions.' } }
    [IO.File]::WriteAllText((Join-Path $secretDirectory 'store.txt'), $env:ANDROID_KEYSTORE_PASSWORD)
    [IO.File]::WriteAllText((Join-Path $secretDirectory 'key.txt'), $env:ANDROID_KEY_PASSWORD)
    $signing = @('-p:AndroidKeyStore=true', "-p:AndroidSigningKeyStore=$env:ANDROID_KEYSTORE_PATH",
        "-p:AndroidSigningStorePass=file:$(Join-Path $secretDirectory 'store.txt')", "-p:AndroidSigningKeyAlias=$env:ANDROID_KEY_ALIAS",
        "-p:AndroidSigningKeyPass=file:$(Join-Path $secretDirectory 'key.txt')")
}
try { Invoke-Dotnet publish $project -c $Configuration @common @rid @signing }
finally {
    if ($secretDirectory) {
        # Exact files only; never recursively delete a path derived from external input.
        foreach ($name in @('store.txt','key.txt')) { Remove-Item -LiteralPath (Join-Path $secretDirectory $name) -Force -ErrorAction SilentlyContinue }
        Remove-Item -LiteralPath $secretDirectory -Force -ErrorAction SilentlyContinue
    }
}
$version = (Get-Content version.json -Raw | ConvertFrom-Json).version
$output = Join-Path $root "artifacts/android/$Configuration-$Architecture"
New-Item -ItemType Directory -Force -Path $output | Out-Null
$binaryRoot = "src/AlbumSelector.Android/bin/$Configuration/net10.0-android"
if ($Architecture -ne 'universal') { $binaryRoot = Join-Path $binaryRoot "android-$Architecture" }
$packages = Get-ChildItem $binaryRoot -File -Recurse | Where-Object { $_.Extension -in @('.apk','.aab') }
if (!$packages) { throw 'Build produced no Android package.' }
foreach ($extension in @('.apk','.aab')) {
    $candidates = @($packages | Where-Object Extension -eq $extension | Sort-Object LastWriteTimeUtc -Descending)
    if (!$candidates.Count) { continue }
    # Installable APKs must use the signed output even when using the development certificate.
    if ($extension -eq '.apk') {
        $candidates = @($candidates | Where-Object BaseName -Like '*-Signed')
        if (!$candidates.Count) { throw 'Installable signed APK missing.' }
    }
    if ($Signed) { $candidates = @($candidates | Where-Object BaseName -Like '*-Signed'); if (!$candidates.Count) { throw 'Signed package missing.' } }
    if (!$Signed -and $Configuration -eq 'Release' -and $extension -eq '.aab') { $candidates = @($candidates | Where-Object BaseName -NotLike '*-Signed') }
    $channel = if ($Signed) { 'signed' } elseif ($extension -eq '.apk' -or $Configuration -eq 'Debug') { 'debug-signed' } else { 'unsigned' }
    $name = "AlbumSelector-Android-$Architecture-v$version-$channel$extension"
    & (Join-Path $root 'scripts/release/Test-ReleaseArchive.ps1') -Path $candidates[0].FullName
    if (!$?) { throw 'Android package privacy validation failed.' }
    Copy-Item -LiteralPath $candidates[0].FullName -Destination (Join-Path $output $name) -Force
    if ($extension -eq '.apk') {
        $signTool = Get-ChildItem (Join-Path $AndroidSdkDirectory 'build-tools') -Recurse -File | Where-Object Name -in @('apksigner','apksigner.bat') | Sort-Object FullName -Descending | Select-Object -First 1
        if (!$signTool) { throw 'Android apksigner is required to verify generated APKs.' }
        $verification = & $signTool.FullName verify --verbose --print-certs (Join-Path $output $name)
        if ($LASTEXITCODE -ne 0) { throw 'APK signature verification failed.' }
        $verification | Set-Content -LiteralPath (Join-Path $output 'SIGNATURE_REPORT.txt') -Encoding UTF8
    }
}
@("Version: $version", "Configuration: $Configuration", "Architecture: $Architecture", "Signed for distribution: $Signed",
    'Device and emulator validation must be recorded separately. AAB is for store submission, not direct installation.') | Set-Content (Join-Path $output 'BUILD_REPORT.txt')
Write-Host "Android output: $output"
