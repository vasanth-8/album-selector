param([string]$Archive, [switch]$KeepWorkspace)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (!$Archive) {
    $version = (Get-Content -LiteralPath (Join-Path $projectRoot 'version.json') -Raw | ConvertFrom-Json).version
    $Archive = Join-Path $projectRoot "release/v$version/AlbumSelector-Source-v$version.zip"
    if (!(Test-Path -LiteralPath $Archive)) { $Archive = Join-Path $projectRoot 'release/AlbumSelector-Source.zip' }
}
$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts'))
$target = [IO.Path]::GetFullPath((Join-Path $artifactRoot ('source-verification-' + [Guid]::NewGuid().ToString('N'))))
if (!$target.StartsWith($artifactRoot + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $target)) { throw 'Unsafe extraction target.' }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($archivePath,$target)
    Push-Location -LiteralPath $target
    try {
        & dotnet restore AlbumSelector.sln --locked-mode
        if ($LASTEXITCODE -ne 0) { throw 'Extracted source locked restore failed.' }
        & dotnet build AlbumSelector.sln -c Release --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Extracted source build failed.' }
    } finally { Pop-Location }
} finally {
    if (!$KeepWorkspace -and (Test-Path -LiteralPath $target)) {
        $resolved = [IO.Path]::GetFullPath((Get-Item -LiteralPath $target -Force).FullName)
        if (!$resolved.StartsWith($artifactRoot + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or
            (Split-Path $resolved -Leaf) -notmatch '^source-verification-[0-9a-f]{32}$' -or
            ((Get-Item -LiteralPath $resolved -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Unsafe verification cleanup target.' }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
@('Source ZIP extracted successfully into a temporary workspace.', 'Locked NuGet restore passed.', 'All projects in AlbumSelector.sln compiled from the extracted archive.', ('Verified source ZIP SHA-256: ' + (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash), "Workspace retained: $($KeepWorkspace.IsPresent)", 'This is a source rebuild check, not an additional executed test suite.') | Set-Content -LiteralPath (Join-Path $artifactRoot 'SOURCE_ARCHIVE_REPORT.txt')
Write-Host 'Extracted source archive restored and rebuilt successfully.'
