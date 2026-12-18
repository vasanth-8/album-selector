param([Parameter(Mandatory=$true)][string]$Path, [switch]$SourceArchive)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
try {
    foreach ($entry in $zip.Entries) {
        $name = $entry.FullName.Replace('\', '/')
        if ($name -match '(^|/)\.\.(/|$)|^/|^[A-Za-z]:') { throw 'Archive path traversal detected.' }
        if ($name -match '\.albumproject|\.(pfx|p12|p8|pem|key|jks|keystore|mobileprovision|user)$|(^|/)(tokens?\.json|credentials\.json|client_secret[^/]*\.json|\.env[^/]*)$') {
            throw "Private file in archive: $name"
        }
        if ($name -match '(^|/)(oauth|drive-public)\.json$') {
            if ($SourceArchive -or $name -notin @('oauth.json','drive-public.json')) { throw "Distributor configuration is not permitted here: $name" }
            # Desktop OAuth client details are intentionally distributed to enable sign-in.
            # Permit only Google's installed-client schema; never user tokens or keys.
            if ($entry.Length -gt 65536) { throw 'Oversized distributor configuration.' }
            $reader = [IO.StreamReader]::new($entry.Open())
            try { $config = $reader.ReadToEnd() | ConvertFrom-Json -AsHashtable } finally { $reader.Dispose() }
            $allowed = @('client_id','project_id','auth_uri','token_uri','auth_provider_x509_cert_url','client_secret','redirect_uris')
            if ($name -eq 'drive-public.json') {
                if ($config -isnot [System.Collections.IDictionary] -or $config.Count -ne 1 -or
                    $config['ApiKey'] -isnot [string] -or $config['ApiKey'] -notmatch '^AIza[0-9A-Za-z_-]{35}$') {
                    throw 'Public Drive configuration must contain only a valid application API key.'
                }
            } elseif ($config -isnot [System.Collections.IDictionary] -or $config.Count -ne 1 -or
                $config['installed'] -isnot [System.Collections.IDictionary] -or !$config['installed']['client_id'] -or
                @($config['installed'].Keys | Where-Object { $_ -notin $allowed }).Count) {
                throw 'Distributor configuration must contain only an installed OAuth client, without user tokens or private keys.'
            }
        }
        $stream = $entry.Open()
        try { $stream.CopyTo([IO.Stream]::Null) } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
