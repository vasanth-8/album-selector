$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
& (Join-Path $root 'set_version.ps1') -Check
$version = (Get-Content (Join-Path $root 'version.json') -Raw | ConvertFrom-Json).version
$target = Join-Path $root "release/v$version"
New-Item -ItemType Directory -Force -Path $target | Out-Null
$names = @{
    'AlbumSelector-Windows-x64-Setup.exe'="AlbumSelector-Windows-x64-v$version-Setup.exe"
    'AlbumSelector-Windows-x64-Portable.zip'="AlbumSelector-Windows-x64-v$version-Portable.zip"
    'AlbumSelector-Windows-arm64-Setup.exe'="AlbumSelector-Windows-arm64-v$version-Setup.exe"
    'AlbumSelector-Windows-arm64-Portable.zip'="AlbumSelector-Windows-arm64-v$version-Portable.zip"
    'AlbumSelector-Source.zip'="AlbumSelector-Source-v$version.zip"
}
foreach ($name in $names.Keys) {
    $source = Join-Path $root "release/$name"
    if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $target $names[$name]) -Force }
}
$mobile = Join-Path $root 'artifacts/android'
if (Test-Path -LiteralPath $mobile) {
    Get-ChildItem -LiteralPath $mobile -File -Recurse | Where-Object { $_.Name -like "*-v$version-*" -and $_.Extension -in @('.apk','.aab') } | Copy-Item -Destination $target -Force
    foreach ($folder in Get-ChildItem -LiteralPath $mobile -Directory) {
        foreach ($report in @('BUILD_REPORT.txt','SIGNATURE_REPORT.txt')) {
            $path = Join-Path $folder.FullName $report
            if (Test-Path -LiteralPath $path) { Copy-Item -LiteralPath $path -Destination (Join-Path $target ("ANDROID_" + $folder.Name + '_' + $report)) -Force }
        }
    }
}
foreach ($name in @('BUILD_REPORT.txt','TEST_REPORT.html','BENCHMARK_REPORT.md','THIRD_PARTY_LICENSES.txt','SOURCE_ARCHIVE_REPORT.txt','INSTALL_REPORT.txt')) {
    $source = Join-Path $root "release/$name"; if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination $target -Force }
}
foreach ($name in @('ANDROID_TEST_REPORT.md','WINDOWS_ARM64_REPORT.txt','dependency-audit.json','PACKAGE_SIZES.json','CONFLICT_BATCH_BENCHMARK.json','CONFLICT_EXAMPLE_REPORT.json','CONFLICT_ANDROID_TEST_REPORT.md','DESKTOP_PATCH_VERIFICATION.md','PREVIEW_REVIEW_VERIFICATION.md','CURRENT_PHOTO_VERIFICATION.md','SIDEBAR_SCROLL_VERIFICATION.md','PUBLIC_DRIVE_VERIFICATION.md')) {
    $source = Join-Path $root "artifacts/$name"; if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination $target -Force }
}
foreach ($name in @('KNOWN_LIMITATIONS.md','PRIVACY.md','SECURITY.md','CHANGELOG.md')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $target -Force }
foreach ($name in @('PLATFORM_COMPATIBILITY.md','RELEASE_NOTES.md','RELEASE_CHECKLIST.md','BATCH_COPY_CONFLICTS.md')) { Copy-Item -LiteralPath (Join-Path $root "docs/$name") -Destination $target -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $target 'images') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'docs/images/conflict-review.png') -Destination (Join-Path $target 'images/conflict-review.png') -Force
Copy-Item -LiteralPath (Join-Path $root 'docs/images/android-conflict-review.png') -Destination (Join-Path $target 'images/android-conflict-review.png') -Force
foreach ($name in @('desktop-shell-fix.png','drive-setup-help.png','preview-photographs.png','preview-filmstrip.png','current-photo-focus.png','sidebar-single-scroll.png','public-drive-link.png','public-drive-setup.png')) {
    Copy-Item -LiteralPath (Join-Path $root "docs/images/$name") -Destination (Join-Path $target "images/$name") -Force
}
& (Join-Path $PSScriptRoot 'New-ReleaseManifest.ps1') -Directory $target
