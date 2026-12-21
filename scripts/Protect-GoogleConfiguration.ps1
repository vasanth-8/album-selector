param([Parameter(Mandatory=$true)][string]$InputPath)
$ErrorActionPreference = 'Stop'
if (![OperatingSystem]::IsWindows()) { throw 'This provisioning tool requires Windows DPAPI. Other platform provisioning is pending.' }
$original = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $InputPath).Path)
try { $settings = $original | ConvertFrom-Json -AsHashtable }
catch { throw 'The Desktop configuration is not valid JSON. No credential content was logged.' }
$allowed = @('client_id','project_id','auth_uri','token_uri','auth_provider_x509_cert_url','client_secret','redirect_uris')
if ($settings.Count -ne 1 -or $settings['installed'] -isnot [System.Collections.IDictionary] -or !$settings['installed']['client_id'] -or
    @($settings['installed'].Keys | Where-Object { $_ -notin $allowed }).Count) {
    throw 'Use an original Desktop installed-client JSON, without account tokens or private keys.'
}
$directory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'AlbumSelector'
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$destination = Join-Path $directory 'google-oauth-client.bin'
$temporary = $destination + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
$plain = [Text.Encoding]::UTF8.GetBytes($original)
try {
    $cipher = [Security.Cryptography.ProtectedData]::Protect($plain,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    [IO.File]::WriteAllBytes($temporary,$cipher)
    $verified = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($temporary),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    try {
        if ([Convert]::ToBase64String($plain) -cne [Convert]::ToBase64String($verified)) { throw 'Protected configuration verification failed.' }
    } finally { [Security.Cryptography.CryptographicOperations]::ZeroMemory($verified) }
    [IO.File]::Move($temporary,$destination,$true)
    $legacy = Join-Path $directory 'oauth.json'
    if ([IO.Path]::GetFullPath($InputPath) -ne $legacy -and (Test-Path -LiteralPath $legacy) -and
        [IO.File]::ReadAllText($legacy) -ceq $original) {
        # Remove only an identical app-data copy, never the supplied original.
        Remove-Item -LiteralPath $legacy -Force
    }
    Write-Host 'Google Desktop configuration provisioned for this Windows account. The original input file was preserved. No credential values were logged.'
} finally {
    [Security.Cryptography.CryptographicOperations]::ZeroMemory($plain)
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
}
