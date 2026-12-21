$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$files = @(& git -C $root ls-files --cached --others --exclude-standard)
$privatePattern = [IO.File]::ReadAllText((Join-Path $root 'packaging/private-configuration-pattern.txt')).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate repository files.' }
$problems = @()
foreach ($relative in $files) {
    if ($relative -match $privatePattern) { $problems += "Private configuration path: $relative"; continue }
    if ($relative -match '^(?:artifacts|release|release-assets|TestResults)/|(^|/)(bin|obj)/|\.albumproject(?:$|\.)|(^|/)(oauth\.json|drive-public\.json|google-oauth-client\.bin|google-credentials\.bin|client_secret[^/]*\.json|credentials\.json|tokens?\.json|[^/]*\.secrets\.json|\.env(?:\..*)?)$|\.(pfx|p12|p8|pem|key|jks|keystore|mobileprovision)$') {
        $problems += "Private/generated path: $relative"; continue
    }
    $path = Join-Path $root $relative
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $file = Get-Item -LiteralPath $path -Force
    if ($file.Length -gt 50MB) { $problems += "Oversized source file: $relative" }
    if ($file.Extension -in @('.cs','.json','.yml','.yaml','.ps1','.sh','.md','.props','.targets','.xml','.plist','.config')) {
        $text = Get-Content -LiteralPath $path -Raw -Force
        if ($text -match 'GOCSPX-[A-Za-z0-9_-]{20,}|AIza[A-Za-z0-9_-]{30,}|github_pat_[A-Za-z0-9_]{30,}|gh[pousr]_[A-Za-z0-9]{30,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----') {
            $problems += "Possible secret in $relative (value not printed)"
        }
    }
}
if ($problems.Count) { $problems | Write-Output; throw 'Repository readiness failed. Review each item; never delete unrelated user work.' }
& (Join-Path $root 'set_version.ps1') -Check
if (!$?) { throw 'Version metadata mismatch.' }
Write-Host "Repository hygiene passed: $($files.Count) source/documentation files; generated outputs and private credentials excluded. This heuristic scan is not a guarantee that all sensitive content is absent."
