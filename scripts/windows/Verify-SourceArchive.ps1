$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$archive = Join-Path $projectRoot 'release/AlbumSelector-Source.zip'
$target = [IO.Path]::GetFullPath((Join-Path $projectRoot ('artifacts/source-verification-' + [Guid]::NewGuid().ToString('N'))))
if (!$target.StartsWith($projectRoot + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe extraction target.' }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($archive,$target)
Push-Location -LiteralPath $target
try {
    & dotnet restore AlbumSelector.sln --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Extracted source locked restore failed.' }
    & dotnet build AlbumSelector.sln -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Extracted source build failed.' }
} finally { Pop-Location }
@('Source ZIP extracted successfully into a new workspace artifact directory.', 'Locked NuGet restore passed.', 'All application, service, core, test and tool projects compiled from the extracted archive.', ('Verified source ZIP SHA-256: ' + (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash), 'This is a source rebuild check, not an additional executed test suite.') | Set-Content -LiteralPath (Join-Path $projectRoot 'artifacts/SOURCE_ARCHIVE_REPORT.txt')
Write-Host 'Extracted source archive restored and rebuilt successfully.'
