param([Parameter(Mandatory=$true)][string]$Directory)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$version = Get-Content (Join-Path $root 'version.json') -Raw | ConvertFrom-Json
$directoryPath = (Resolve-Path -LiteralPath $Directory).Path
$packages = @()
foreach ($file in Get-ChildItem -LiteralPath $directoryPath -File | Sort-Object Name) {
    if ($file.Extension -notin @('.exe','.zip','.dmg','.AppImage','.deb','.rpm','.apk','.aab','.ipa','.gz')) { continue }
    if ($file.Name -notmatch ('^AlbumSelector-(Windows|macOS|Linux|Android|iOS|Source)(?:-(x64|arm64|amd64|universal))?-v' + [regex]::Escape($version.version) + '(?=[.-])')) { throw "Unversioned or mismatched package: $($file.Name)" }
    $platform = $Matches[1]; $architecture = $Matches[2]; if (!$architecture) { $architecture = if ($platform -eq 'Source') { 'any' } else { 'arm64' } }
    if ($architecture -eq 'amd64') { $architecture = 'x64' }
    $minimum = switch ($platform) { Windows {'Windows 10 22H2 (unvalidated minimum)'} macOS {'macOS 14 (unvalidated)'} Linux {'glibc 2.35 (unvalidated)'} Android {'Android 12 / API 31'} iOS {'iOS 18 (unvalidated)'} default {'n/a'} }
    if ($platform -eq 'Windows' -and $architecture -eq 'arm64') { $minimum = 'Windows 11 22H2 (unvalidated minimum)' }
    $signing = if ($file.Name -match '-debug-signed') { 'debug key; development only' } elseif ($file.Name -match '-signed') { 'signature verification report required' } else { 'unsigned' }
    $packages += [ordered]@{ platform=$platform; architecture=$architecture; packageType=$file.Extension.TrimStart('.'); filename=$file.Name;
        size=$file.Length; sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); minimumOS=$minimum;
        signing=$signing; compatibility='built; consult platform report for runtime validation' }
}
if (!$packages.Count) { throw 'No versioned release packages found.' }
$commit = & git -C $root rev-parse HEAD 2>$null
if ($LASTEXITCODE -ne 0) { $commit = 'uncommitted' }
$dirty = @(& git -C $root status --porcelain).Count -gt 0
@{version=$version.version;buildNumber=$version.buildNumber;commit=$commit;workingTreeDirty=$dirty;channel=$version.channel;packages=$packages} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $directoryPath 'release-manifest.json') -Encoding UTF8
$versionNotes = Join-Path $root "docs/releases/$($version.version).md"
$notes = Get-Content -LiteralPath $(if (Test-Path -LiteralPath $versionNotes) { $versionNotes } else { Join-Path $root 'docs/RELEASE_NOTES.md' }) -Raw
$notes = [regex]::Replace($notes, '^# Album Selector[^\r\n]*', "# Album Selector $($version.version) — $($version.channel)")
$notes += "`n`n## Generated package inventory`n`nBuild $($version.buildNumber); source commit $commit. Published only after workflow validation.`n`n| Package | Bytes | Signing |`n|---|---:|---|`n"
foreach ($package in $packages) { $notes += "| $($package.filename) | $($package.size) | $($package.signing) |`n" }
$notes | Set-Content -LiteralPath (Join-Path $directoryPath 'RELEASE_NOTES.md') -Encoding UTF8
$lines = Get-ChildItem -LiteralPath $directoryPath -File -Recurse | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object FullName | ForEach-Object {
    $relative = $_.FullName.Substring($directoryPath.Length + 1).Replace([char]92,[char]47)
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $relative
}
[IO.File]::WriteAllText((Join-Path $directoryPath 'SHA256SUMS.txt'), (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))
Write-Host "Manifest and checksums: $directoryPath"
