param([switch]$DryRun, [switch]$AuthorizePush)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
foreach ($tool in @('git','gh')) { if (!(Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Install $tool first. See docs/GITHUB_SETUP.md." } }
& gh auth status; if ($LASTEXITCODE -ne 0) { throw 'Run gh auth login using browser authentication.' }
& ./set_version.ps1 -Check
$version = (Get-Content version.json -Raw | ConvertFrom-Json).version
$remote = & git remote get-url origin; if ($LASTEXITCODE -ne 0) { throw 'Configure the reviewed repository as origin first.' }
if ($remote -notmatch '^(?:https://github\.com/|git@github\.com:)([A-Za-z0-9_-]+)/([A-Za-z0-9_.-]+?)(?:\.git)?/?$') { throw 'Use a canonical github.com HTTPS or SSH origin without embedded credentials.' }
$repository = $Matches[1] + '/' + $Matches[2]
$dirty = & git status --porcelain; if ($dirty) { throw 'Review and commit local changes before pushing.' }
$repo = & gh repo view $repository --json nameWithOwner,visibility,url | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw 'Cannot read repository destination.' }
Write-Host "Destination: $($repo.url) | Visibility: $($repo.visibility) | Proposed tag: v$version | Publication: gated workflow"
$existing = & gh release view "v$version" --repo $repository --json url 2>$null
if ($LASTEXITCODE -eq 0) { Write-Host $existing; throw 'A release already exists. No release or tag will be overwritten.' }
$tag = & git tag --list "v$version"
if ($tag) { $tagCommit = & git rev-list -n 1 "v$version"; $head = & git rev-parse HEAD; if ($tagCommit -ne $head) { throw 'Existing tag points at another commit.' } }
if ($DryRun) { Write-Host 'Dry run: no tag, push or release action performed.'; return }
if (!$AuthorizePush) {
    $answer = Read-Host "Push this committed source and tag to $($repo.nameWithOwner) ($($repo.visibility)), then publish through the mandatory workflow? Type PUSH"
    if ($answer -cne 'PUSH') { throw 'Cancelled before any remote mutation.' }
}
if (!$tag) { & git tag -a "v$version" -m "Album Selector $version"; if ($LASTEXITCODE -ne 0) { throw 'Tag creation failed.' } }
& git push origin HEAD; if ($LASTEXITCODE -ne 0) { throw 'Source push failed.' }
& git push origin "v$version"; if ($LASTEXITCODE -ne 0) { throw 'Tag push failed.' }
& gh run list --repo $repository --workflow release.yml --limit 3
Write-Host "Watch the mandatory workflow and verify actual publication at $($repo.url)/releases. The workflow publishes only after required checks and asset verification; a queued run is not a published update."
