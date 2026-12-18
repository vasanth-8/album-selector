param(
    [ValidateSet('setup','run','test','build','build_installer','release','clean','download_models','verify_release','benchmark','smoke')]
    [string]$Action = 'build',
    [string]$Runtime = 'win-x64',
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string]$Version = ''
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Set-Location -LiteralPath $projectRoot
if (!$Version) { $Version = (Get-Content -LiteralPath (Join-Path $projectRoot 'version.json') -Raw | ConvertFrom-Json).version }
& (Join-Path $projectRoot 'set_version.ps1') -Check
$artifactRoot = Join-Path $projectRoot 'artifacts'
$releaseRoot = Join-Path $projectRoot 'release'
$publishRoot = Join-Path $artifactRoot "publish/$Runtime"
New-Item -ItemType Directory -Force -Path $artifactRoot | Out-Null
function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}
function Find-Inno {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($base in @("$env:LOCALAPPDATA/Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles)) {
        if (!$base) { continue }
        foreach ($name in @('Inno Setup 7','Inno Setup 6')) {
            $candidate = Join-Path $base "$name/ISCC.exe"
            if (Test-Path -LiteralPath $candidate) { return $candidate }
        }
    }
    throw 'Inno Setup is not installed. Install it from https://jrsoftware.org/inno-setup/downloads, then run build_installer.bat.'
}
function Invoke-Step([string]$Step) {
    & $PSCommandPath -Action $Step -Runtime $Runtime -Configuration $Configuration -Version $Version
    if (!$?) { throw "Build step failed: $Step" }
}
function Write-Checksums {
    $lines = Get-ChildItem -LiteralPath $releaseRoot -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object {
        (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name
    }
    [IO.File]::WriteAllText((Join-Path $releaseRoot 'SHA256SUMS.txt'), (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))
}
Write-Host "Album Selector | $Action | $Configuration | $Runtime"
$logFile = Join-Path $artifactRoot ($Action + '-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff') + '.log')
Start-Transcript -LiteralPath $logFile -Append | Out-Null
try { switch ($Action) {
    'setup' {
        $sdk = (& dotnet --version).Trim()
        if ($LASTEXITCODE -ne 0 -or $sdk -notmatch '^10\.0\.4\d\d$') { throw "Expected SDK 10.0.4xx, found $sdk. See global.json." }
        Write-Host "SDK $sdk; architecture $env:PROCESSOR_ARCHITECTURE"
        Invoke-Dotnet restore AlbumSelector.sln --locked-mode
        Invoke-Dotnet restore tools/AlbumSelector.Tools/AlbumSelector.Tools.csproj --locked-mode
        Invoke-Dotnet restore src/AlbumSelector.App "-p:RuntimeIdentifier=$Runtime" --locked-mode
        Invoke-Dotnet run --project tools/AlbumSelector.Tools -c $Configuration -- assets $projectRoot
        Invoke-Step 'download_models'
        Write-Host 'Environment ready. No optional workloads or system-wide installations required.'
    }
    'download_models' { Invoke-Dotnet run --project tools/AlbumSelector.Tools -c $Configuration -- models $projectRoot }
    'run' { Invoke-Dotnet run --project src/AlbumSelector.App -c $Configuration }
    'test' {
        $results = Join-Path $artifactRoot 'test-results'
        New-Item -ItemType Directory -Force -Path $results | Out-Null
        Invoke-Dotnet test AlbumSelector.sln -c $Configuration --logger 'trx;LogFileName=results.trx' --results-directory $results
        Invoke-Dotnet format whitespace AlbumSelector.sln --verify-no-changes --no-restore
        [xml]$report = Get-Content -LiteralPath (Join-Path $results 'results.trx') -Raw
        $counts = $report.TestRun.ResultSummary.Counters
        $rows = $report.TestRun.Results.UnitTestResult | ForEach-Object {
            '<tr><td>' + [Net.WebUtility]::HtmlEncode($_.testName) + '</td><td>' + $_.outcome + '</td><td>' + $_.duration + '</td></tr>'
        }
        $html = '<!doctype html><html><meta charset="utf-8"><title>Album Selector test report</title><style>body{font:15px system-ui;margin:40px}td,th{padding:8px;border-bottom:1px solid #ddd}table{border-collapse:collapse}</style><h1>Executed tests</h1><p>Total: ' + $counts.total + '; passed: ' + $counts.passed + '; failed: ' + $counts.failed + '</p><p>Real Windows unit/integration and Avalonia headless tests. Google API cases use mocks; no live Google verification or photographic AI accuracy is implied.</p><table><tr><th>Test</th><th>Outcome</th><th>Duration</th></tr>' + ($rows -join '') + '</table></html>'
        $html | Set-Content -LiteralPath (Join-Path $artifactRoot 'TEST_REPORT.html') -Encoding UTF8
    }
    'build' {
        Invoke-Dotnet publish src/AlbumSelector.App -c $Configuration -r $Runtime --self-contained true '-p:RestoreLockedMode=true' '-p:PublishTrimmed=false' '-p:PublishSingleFile=false' "-p:Version=$Version" -o $publishRoot
        if (!(Test-Path -LiteralPath (Join-Path $publishRoot 'AlbumSelector.exe'))) { throw 'Published executable missing.' }
        if (!(Test-Path -LiteralPath (Join-Path $publishRoot 'coreclr.dll'))) { throw 'Self-contained runtime missing.' }
        $safePublish = [IO.Path]::GetFullPath($publishRoot)
        if (!$safePublish.StartsWith([IO.Path]::GetFullPath($artifactRoot) + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe publish directory.' }
        Get-ChildItem -LiteralPath $safePublish -File -Recurse | Where-Object { $_.Extension -in @('.pdb','.lib') } | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
    }
    'smoke' {
        $exe = Join-Path $publishRoot 'AlbumSelector.exe'
        if (!(Test-Path -LiteralPath $exe)) { throw 'Run build.bat first.' }
        $startedUtc = [DateTime]::UtcNow
        $process = Start-Process -FilePath $exe -ArgumentList '--smoke-test','--exercise-restoration' -PassThru -WindowStyle Hidden
        if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'Packaged application failed to exit its smoke test.' }
        if ($process.ExitCode -ne 0) { throw "Packaged application exited $($process.ExitCode)" }
        $dataDirectory = if ($env:ALBUMSELECTOR_DATA) { $env:ALBUMSELECTOR_DATA } else { Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'AlbumSelector' }
        $boundsReport = Join-Path $dataDirectory 'startup-window-bounds.json'
        if (!(Test-Path -LiteralPath $boundsReport) -or (Get-Item -LiteralPath $boundsReport).LastWriteTimeUtc -lt $startedUtc) { throw 'Fresh startup window bounds report missing.' }
        $bounds = Get-Content -LiteralPath $boundsReport -Raw | ConvertFrom-Json
        Copy-Item -LiteralPath $boundsReport -Destination (Join-Path $artifactRoot 'STARTUP_WINDOW_BOUNDS.json') -Force
        if (@($bounds.samples | Where-Object { $_.phase -like 'maximized*' -and (!$_.fillsWorkingArea -or $_.windowState -ne 'Maximized') }).Count) { throw 'Maximized main window does not fill its monitor working area.' }
        if (@($bounds.samples | Where-Object { $_.phase -eq 'movement-stability' -and $_.adjustmentsDuringMovement -ne 0 }).Count) { throw 'Application repositioned the window during continuous monitor movement.' }
        if (!$bounds.withinWorkingArea) { throw 'Main window extends outside its target monitor working area.' }
        @('Packaged application launched and exited successfully.', "Main window fits one monitor working area. Connected monitors: $($bounds.monitorCount); scaling: $($bounds.scaling).") | Set-Content -LiteralPath (Join-Path $artifactRoot 'SMOKE_REPORT.txt')
    }
    'build_installer' {
        if ($Runtime -notin @('win-x64','win-arm64')) { throw 'Windows installer requires win-x64 or win-arm64.' }
        if (!(Test-Path -LiteralPath (Join-Path $publishRoot 'AlbumSelector.exe'))) { throw 'Publish the application first using build.bat.' }
        $compiler = Find-Inno
        New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null
        & $compiler /Q "/DAppVersion=$Version" "/DNumericVersion=$($Version.Split('-')[0])" "/DAppArch=$($Runtime.Substring(4))" "/DPublishDir=$publishRoot" "/DReleaseDir=$releaseRoot" (Join-Path $projectRoot 'packaging/windows/AlbumSelector.iss')
        if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
        if (!(Test-Path -LiteralPath (Join-Path $releaseRoot "AlbumSelector-Windows-$($Runtime.Substring(4))-Setup.exe"))) { throw 'Installer output missing.' }
    }
    'benchmark' { Invoke-Dotnet run --project tools/AlbumSelector.Tools -c Release -- benchmark $projectRoot }
    'release' {
        if ($Runtime -ne 'win-x64') { throw 'Use scripts/windows/Build-Arm64.ps1 for cross-built ARM64 packages; native ARM64 startup/installation requires an ARM64 host.' }
        Invoke-Dotnet run --project tools/AlbumSelector.Tools -c Release -- notices $projectRoot
        Invoke-Dotnet run --project tools/AlbumSelector.Tools -c Release -- inferencebench $projectRoot
        Invoke-Dotnet run --project tools/AlbumSelector.Tools -c Release -- contentcheck $projectRoot
        Invoke-Dotnet run --project tools/AlbumSelector.Tools -c Release -- contentcheck $projectRoot auto
        foreach ($step in @('setup','test','benchmark','build','smoke','build_installer')) { Invoke-Step $step }
        & (Join-Path $PSScriptRoot 'Test-Installer.ps1') -Version $Version
        if (!$?) { throw 'Installation verification failed.' }
        New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null
        Add-Type -AssemblyName System.IO.Compression
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $portable = Join-Path $releaseRoot 'AlbumSelector-Windows-x64-Portable.zip'
        if (Test-Path -LiteralPath $portable) { Remove-Item -LiteralPath $portable }
        [IO.Compression.ZipFile]::CreateFromDirectory($publishRoot, $portable, [IO.Compression.CompressionLevel]::Optimal, $false)
        $sourceArchive = Join-Path $releaseRoot 'AlbumSelector-Source.zip'
        if (Test-Path -LiteralPath $sourceArchive) { Remove-Item -LiteralPath $sourceArchive }
        $zip = [IO.Compression.ZipFile]::Open($sourceArchive, [IO.Compression.ZipArchiveMode]::Create)
        try {
            $sourceDirs = @('src','tests','tools/AlbumSelector.Tools','assets','models','scripts','packaging','docs','.github','.cursor/rules')
            $files = @()
            foreach ($dir in $sourceDirs) {
                if (Test-Path -LiteralPath (Join-Path $projectRoot $dir)) { $files += Get-ChildItem -LiteralPath (Join-Path $projectRoot $dir) -Recurse -File }
            }
            $files += Get-ChildItem -LiteralPath $projectRoot -File | Where-Object { $_.Extension -in @('.md','.sln','.slnx','.props','.ps1','.bat','.sh') -or $_.Name -in @('version.json','update-source.json','global.json','LICENSE','.gitignore','.gitattributes','.editorconfig','NuGet.config') }
            foreach ($file in $files) {
                $relative = $file.FullName.Substring($projectRoot.Length + 1).Replace('\','/')
                if ($relative -match '(^|/)(bin|obj|\.git|\.vs)/|(^|/)(oauth\.json|\.env[^/]*|credentials\.json|tokens?\.json|client_secret[^/]*\.json|[^/]*\.secrets\.json|local\.settings\.json)$|\.albumproject|\.(pfx|p12|p8|pem|key|jks|keystore|mobileprovision|user|partial)$') { continue }
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        } finally { $zip.Dispose() }
        Get-ChildItem -LiteralPath (Join-Path $projectRoot 'docs') -File | Copy-Item -Destination $releaseRoot -Force
        foreach ($name in @('KNOWN_LIMITATIONS.md','IMPLEMENTATION_STATUS.md')) { Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination $releaseRoot -Force }
        foreach ($name in @('TEST_REPORT.html','BENCHMARK_REPORT.md','INFERENCE_REPORT.md','CONTENT_ANALYSIS_REPORT.md','ADAPTIVE_HARDWARE_REPORT.md')) { Copy-Item -LiteralPath (Join-Path $artifactRoot $name) -Destination $releaseRoot -Force }
        foreach ($name in @('INSTALL_REPORT.txt','STARTUP_BENCHMARK.json')) { if (Test-Path -LiteralPath (Join-Path $artifactRoot $name)) { Copy-Item -LiteralPath (Join-Path $artifactRoot $name) -Destination $releaseRoot -Force } }
        @("Album Selector $Version", "Generated: $([DateTime]::UtcNow.ToString('O'))", "SDK: $(& dotnet --version)", "Runtime: $Runtime", 'Self-contained: true', 'Trimmed: false', 'Signing: unsigned', 'Test results: TEST_REPORT.html', 'Packaged startup: passed', 'Clean machine installation: not validated', 'Full requested acceptance: incomplete; see KNOWN_LIMITATIONS.md') | Set-Content -LiteralPath (Join-Path $releaseRoot 'BUILD_REPORT.txt')
        Write-Checksums
        Invoke-Step 'verify_release'
    }
    'verify_release' {
        foreach ($required in @('AlbumSelector-Windows-x64-Setup.exe','AlbumSelector-Source.zip','AlbumSelector-Windows-x64-Portable.zip','SHA256SUMS.txt','BUILD_REPORT.txt','TEST_REPORT.html','BENCHMARK_REPORT.md','KNOWN_LIMITATIONS.md','USER_GUIDE.md','BUILD_GUIDE.md','GOOGLE_OAUTH_SETUP.md','HARDWARE_ACCELERATION_GUIDE.md','THIRD_PARTY_LICENSES.txt','RELEASE_NOTES.md')) {
            if (!(Test-Path -LiteralPath (Join-Path $releaseRoot $required))) { throw "Missing release deliverable: $required" }
        }
        foreach ($line in Get-Content -LiteralPath (Join-Path $releaseRoot 'SHA256SUMS.txt')) {
            if (!$line.Trim()) { continue }
            $parts = $line -split '  ', 2
            $actual = (Get-FileHash -LiteralPath (Join-Path $releaseRoot $parts[1]) -Algorithm SHA256).Hash
            if ($actual -ne $parts[0]) { throw "Checksum mismatch: $($parts[1])" }
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        foreach ($archive in @('AlbumSelector-Source.zip','AlbumSelector-Windows-x64-Portable.zip')) {
            $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $releaseRoot $archive))
            try {
                foreach ($entry in $zip.Entries) {
                    if ($entry.FullName -match '(^|/)oauth\.json$|\.albumproject|\.(pfx|p12|p8|key|jks|keystore|mobileprovision|user)$') { throw "Private file in archive: $($entry.FullName)" }
                    if ($entry.FullName -match '(^|/)\.\./') { throw 'Archive path traversal detected.' }
                    $stream = $entry.Open(); try { $stream.CopyTo([IO.Stream]::Null) } finally { $stream.Dispose() }
                }
            } finally { $zip.Dispose() }
        }
        Write-Host 'Release files, archive streams, and SHA-256 checksums verified. Feature acceptance remains separate.'
    }
    'clean' {
        # Only generated bin/obj directories inside the explicit source project roots are removed.
        foreach ($base in @('src','tests','tools/AlbumSelector.Tools')) {
            $resolvedBase = [IO.Path]::GetFullPath((Join-Path $projectRoot $base))
            $candidates = Get-ChildItem -LiteralPath $resolvedBase -Directory -Recurse | Where-Object { $_.Name -in @('bin','obj') }
            foreach ($candidate in $candidates) {
                $target = [IO.Path]::GetFullPath($candidate.FullName)
                if (!$target.StartsWith($resolvedBase + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe clean target.' }
                if (($candidate.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Clean refuses reparse points.' }
                if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
            }
        }
    }
} } finally { Stop-Transcript | Out-Null }
