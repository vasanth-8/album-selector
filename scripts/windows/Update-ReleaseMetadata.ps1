param([switch]$SkipArchive)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$releaseRoot = Join-Path $projectRoot 'release'
$artifactRoot = Join-Path $projectRoot 'artifacts'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (!$SkipArchive) {
    $source = Join-Path $releaseRoot 'AlbumSelector-Source.zip'
    $temporary = $source + '.partial'
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
    $archive = [IO.Compression.ZipFile]::Open($temporary,[IO.Compression.ZipArchiveMode]::Create)
    try {
        $files = @()
        foreach ($dir in @('src','tests','tools/AlbumSelector.Tools','assets','models','scripts','packaging','docs','.github','.cursor/rules')) {
            $files += Get-ChildItem -LiteralPath (Join-Path $projectRoot $dir) -Recurse -File
        }
        $files += Get-ChildItem -LiteralPath $projectRoot -File | Where-Object { $_.Extension -in @('.md','.sln','.slnx','.props','.ps1','.bat','.sh') -or $_.Name -in @('version.json','update-source.json','global.json','LICENSE','.gitignore','.gitattributes','.editorconfig','NuGet.config') }
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($projectRoot.Length + 1).Replace('\','/')
            if ($relative -match '(^|/)(bin|obj|\.git|\.vs)/|(^|/)(oauth\.json|drive-public\.json|\.env[^/]*|credentials\.json|tokens?\.json|client_secret[^/]*\.json|[^/]*\.secrets\.json|local\.settings\.json)$|\.albumproject|\.(pfx|p12|p8|pem|key|jks|keystore|mobileprovision|user|partial)$') { continue }
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
    Move-Item -LiteralPath $temporary -Destination $source -Force
}
Get-ChildItem -LiteralPath (Join-Path $projectRoot 'docs') -File | Copy-Item -Destination $releaseRoot -Force
foreach ($name in @('KNOWN_LIMITATIONS.md','IMPLEMENTATION_STATUS.md','DEVELOPMENT_CHECKLIST.md')) { Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination $releaseRoot -Force }
if (Test-Path -LiteralPath (Join-Path $artifactRoot 'SOURCE_ARCHIVE_REPORT.txt')) { Copy-Item -LiteralPath (Join-Path $artifactRoot 'SOURCE_ARCHIVE_REPORT.txt') -Destination $releaseRoot -Force }
if ((Test-Path -LiteralPath (Join-Path $artifactRoot 'INSTALL_REPORT.txt')) -and
    ((Get-Content -LiteralPath (Join-Path $artifactRoot 'INSTALL_REPORT.txt') -Raw) -match '(?m)^Installer executed successfully on development host\.')) {
    $buildReport = Join-Path $releaseRoot 'BUILD_REPORT.txt'
    $text = Get-Content -LiteralPath $buildReport -Raw
    if ($text -notmatch 'Development-host installation/startup/uninstall: passed') { Add-Content -LiteralPath $buildReport -Value 'Development-host installation/startup/uninstall: passed' }
}
$lines = Get-ChildItem -LiteralPath $releaseRoot -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object {
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name
}
[IO.File]::WriteAllText((Join-Path $releaseRoot 'SHA256SUMS.txt'), (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))
& (Join-Path $PSScriptRoot 'Invoke-AlbumBuild.ps1') -Action verify_release
if (!$?) { throw 'Release metadata verification failed.' }
