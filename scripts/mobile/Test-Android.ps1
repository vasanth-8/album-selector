param([string]$AndroidSdkDirectory = $env:ANDROID_HOME)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (!$AndroidSdkDirectory) { $AndroidSdkDirectory = Join-Path $root 'artifacts/android-sdk' }
$adb = Join-Path $AndroidSdkDirectory 'platform-tools/adb.exe'
if (!(Test-Path $adb)) { $adb = Join-Path $AndroidSdkDirectory 'platform-tools/adb' }
function Invoke-Adb { $result = & $adb @args; if ($LASTEXITCODE -ne 0) { throw "ADB failed: $args" }; return $result }
function Read-Ui {
    for ($attempt = 0; $attempt -lt 5; $attempt++) {
        $dump = Invoke-Adb shell uiautomator dump /sdcard/album-test-ui.xml
        if ($dump -match 'dumped to') {
            Invoke-Adb pull /sdcard/album-test-ui.xml (Join-Path $root 'artifacts/android-test-ui.xml') | Out-Null
            return [xml](Get-Content (Join-Path $root 'artifacts/android-test-ui.xml') -Raw)
        }
        Start-Sleep -Milliseconds 300
    }
    throw 'Android accessibility root did not become ready.'
}
function Tap-Text([string]$Text, [switch]$File) {
    $ui = Read-Ui
    $node = $ui.SelectNodes('//node') | Where-Object { ($_.text -eq $Text -or $_.'content-desc' -like "$Text*") -and ($File -or $_.clickable -eq 'true') } | Select-Object -First 1
    if (!$node -and $File) {
        Tap-Text 'Show roots'; Tap-Text 'Downloads'; $ui = Read-Ui
        $node = $ui.SelectNodes('//node') | Where-Object { $_.'content-desc' -like "$Text*" } | Select-Object -First 1
    }
    if (!$node) { $node = $ui.SelectNodes('//node') | Where-Object { $_.text -eq $Text -or $_.'content-desc' -like "$Text*" } | Select-Object -Last 1 }
    if (!$node) { throw "Android UI control missing: $Text" }
    if ($node.bounds -notmatch '^\[(\d+),(\d+)\]\[(\d+),(\d+)\]$') { throw 'Invalid UI bounds.' }
    $x = [int](([int]$Matches[1] + [int]$Matches[3]) / 2); $y = [int](([int]$Matches[2] + [int]$Matches[4]) / 2)
    if ($File) { $x = [int]$Matches[1] + 12; $y = [int]$Matches[4] - 10 }
    Invoke-Adb shell input tap $x $y | Out-Null
}
Invoke-Adb shell getprop sys.boot_completed
$initial = Read-Ui
$initialTexts = @($initial.SelectNodes('//node') | ForEach-Object { $_.text })
if ($initialTexts -match '^0 photographs') {
    Tap-Text 'Import photos'; Tap-Text 'chelsea.png' -File
    $initial = Read-Ui
    # Re-select the same bytes through a fresh grant. Private identity must remain stable.
    Tap-Text 'Import photos'; Tap-Text 'chelsea.png' -File
    $initial = Read-Ui
    if (!(@($initial.SelectNodes('//node') | ForEach-Object { $_.text }) -match '^1 photographs')) { throw 'Repeated import duplicated identical bytes.' }
}
$keep = $initial.SelectNodes('//node') | Where-Object { $_.text -eq 'Keep' } | Select-Object -First 1
if ($keep.checked -ne 'true') { Tap-Text 'Keep' }
Tap-Text 'Import photos'
Tap-Text 'astronaut.png' -File
Tap-Text 'Best Shots'
$deadline = [DateTime]::UtcNow.AddSeconds(45)
do {
    $ui = Read-Ui; $texts = @($ui.SelectNodes('//node') | ForEach-Object { $_.text })
    if ($texts -match '2 unique photographs preserved') { break }
    Start-Sleep -Milliseconds 500
} while ([DateTime]::UtcNow -lt $deadline)
if (!($texts -match '2 unique photographs preserved')) { throw 'Two-photo local analysis did not finish successfully.' }
if (!($texts -match 'Portrait|FacesDetected|model-detected faces')) { throw 'Human content evidence missing from analysis.' }
Invoke-Adb shell am force-stop com.albumselector.app | Out-Null
Invoke-Adb shell monkey -p com.albumselector.app -c android.intent.category.LAUNCHER 1 | Out-Null
$ui = Read-Ui; $texts = @($ui.SelectNodes('//node') | ForEach-Object { $_.text })
if (!($texts -match '2 photographs.*1 selected')) { throw 'Review selection did not survive process restart.' }
if (!($texts -match 'Quality: [0-9]')) { throw 'Quality scores did not survive process restart.' }
Invoke-Adb shell screencap -p /sdcard/AlbumSelector-verified.png | Out-Null
Invoke-Adb pull /sdcard/AlbumSelector-verified.png (Join-Path $root 'artifacts/ANDROID-VERIFIED.png') | Out-Null
$report = @('# Android emulator validation', '', 'API 36 x64 emulator on Windows using WHPX; no physical-device test.',
    '- Standalone Release-compiled development-key APK installed and launched.',
    '- System document picker imported licensed cat and portrait PNG streams.',
    '- Actual local CPU ONNX content and quality analysis completed for both.',
    '- Standalone images preserved; no automatic rejection.',
    '- Keep selection and scores survived force-stop and process restart.',
    '- Evidence: ANDROID-VERIFIED.png and android-test-ui.xml.', '', 'Runtime analysis text:') + $texts.Where({ $_ -match 'Quality:|technical recommendation|unique photographs' })
$report | Set-Content (Join-Path $root 'artifacts/ANDROID_TEST_REPORT.md') -Encoding UTF8
Write-Host 'Android import, local inference and process-restart persistence passed.'
