param([Parameter(Mandatory=$true)][string]$Path, [switch]$SourceArchive)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$privatePattern = [IO.File]::ReadAllText((Join-Path $root 'packaging/private-configuration-pattern.txt')).Trim()
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
try {
    foreach ($entry in $zip.Entries) {
        $name = $entry.FullName.Replace('\', '/')
        if ($name -match $privatePattern) {
            throw "Google configuration or account credentials must not be distributed in archives: $name"
        }
        if ($name -match '(^|/)\.\.(/|$)|^/|^[A-Za-z]:') { throw 'Archive path traversal detected.' }
        if ($name -match '\.albumproject|\.(pfx|p12|p8|pem|key|jks|keystore|mobileprovision|user)$|(^|/)(tokens?\.json|credentials\.json|client_secret[^/]*\.json|\.env[^/]*)$') {
            throw "Private file in archive: $name"
        }
        $stream = $entry.Open()
        try { $stream.CopyTo([IO.Stream]::Null) } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
