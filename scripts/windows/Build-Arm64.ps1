$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Set-Location -LiteralPath $root
& dotnet restore src/AlbumSelector.App '-p:RuntimeIdentifier=win-arm64'
if ($LASTEXITCODE -ne 0) { throw 'ARM64 runtime restore failed.' }
& "$root/build.ps1" -Runtime win-arm64
if (!$?) { throw 'ARM64 publish failed.' }
$publish = Join-Path $root 'artifacts/publish/win-arm64'
foreach ($name in @('AlbumSelector.exe','onnxruntime.dll','coreclr.dll')) {
    $file = Join-Path $publish $name
    $stream = [IO.File]::OpenRead($file)
    try {
        $reader = New-Object IO.BinaryReader($stream)
        $stream.Position = 60; $offset = $reader.ReadInt32(); $stream.Position = $offset + 4
        if ($reader.ReadUInt16() -ne 0xAA64) { throw "Unexpected PE architecture: $name" }
    } finally { $stream.Dispose() }
}
& "$root/build_installer.ps1" -Runtime win-arm64
if (!$?) { throw 'ARM64 installer compilation failed.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$portable = Join-Path $root 'release/AlbumSelector-Windows-arm64-Portable.zip'
if (Test-Path -LiteralPath $portable) { Remove-Item -LiteralPath $portable }
[IO.Compression.ZipFile]::CreateFromDirectory($publish, $portable, [IO.Compression.CompressionLevel]::Optimal, $false)
@('Windows ARM64 self-contained cross-publish succeeded on Windows x64.', 'Application host, ONNX Runtime and CoreCLR PE machine type verified ARM64 (0xAA64).',
    'ARM64-only installer compiled; no ARM64 startup, installer execution or physical device testing performed.', 'Signing: unsigned.') | Set-Content (Join-Path $root 'artifacts/WINDOWS_ARM64_REPORT.txt')
