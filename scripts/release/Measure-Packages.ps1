$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Add-Type -AssemblyName System.IO.Compression.FileSystem
$measurements = @()
foreach ($rid in @('win-x64','win-arm64')) {
    $directory = Join-Path $root "artifacts/publish/$rid"
    if (!(Test-Path -LiteralPath $directory)) { continue }
    $files = Get-ChildItem -LiteralPath $directory -Recurse -File
    $measurements += @{ platform=$rid; installedApplicationBytes=($files | Measure-Object Length -Sum).Sum;
        modelBytes=($files | Where-Object Extension -eq '.onnx' | Measure-Object Length -Sum).Sum;
        nativeDllBytes=($files | Where-Object { $_.Extension -eq '.dll' -and $_.Name -notlike 'System.*' -and $_.Name -notlike 'Microsoft.*' -and $_.Name -notlike 'AlbumSelector*' -and $_.Name -notlike 'Avalonia*' } | Measure-Object Length -Sum).Sum;
        definition='Published application directory size, including self-contained runtime and models; excludes user data and uninstaller. DLL bucket is filename-based, not PE classification.' }
}
foreach ($apk in Get-ChildItem (Join-Path $root 'artifacts/android') -File -Recurse -Filter '*.apk') {
    $zip = [IO.Compression.ZipFile]::OpenRead($apk.FullName)
    try {
        $entries = $zip.Entries
        $measurements += @{ platform=$apk.Directory.Name; filename=$apk.Name; downloadBytes=$apk.Length;
            uncompressedPackageEntryBytes=($entries | Measure-Object Length -Sum).Sum;
            modelBytes=($entries | Where-Object FullName -Like 'assets/models/*.onnx' | Measure-Object Length -Sum).Sum;
            nativeLibraryEntryBytes=($entries | Where-Object FullName -Like 'lib/*' | Measure-Object Length -Sum).Sum;
            definition='ZIP entry sizes are not measured installed storage. Native extraction, private model copies, caches and project data add device storage; assembly stores may use .so wrappers.' }
    } finally { $zip.Dispose() }
}
$measurements | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $root 'artifacts/PACKAGE_SIZES.json') -Encoding UTF8
