$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('album-archive-tests-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
try {
    $cases = @(
        @{Name='oauth.json'; Content='{"installed":{"client_id":"fixture","client_secret":"fixture"}}'; Source=$false; Accept=$false},
        @{Name='oauth.json'; Content='{"installed":{"client_id":"fixture"}}'; Source=$true; Accept=$false},
        @{Name='oauth.json'; Content='{"installed":{"client_id":"fixture","refresh_token":"fixture"}}'; Source=$false; Accept=$false},
        @{Name='oauth.json'; Content='{"installed":{"client_id":"fixture"},"access_token":"fixture"}'; Source=$false; Accept=$false},
        @{Name='oauth.json'; Content='{"type":"service_account","private_key":"fixture"}'; Source=$false; Accept=$false},
        @{Name='nested/oauth.json'; Content='{"installed":{"client_id":"fixture"}}'; Source=$false; Accept=$false},
        @{Name='drive-public.json'; Content=('{"ApiKey":"AIza' + ('a' * 35) + '"}'); Source=$false; Accept=$false},
        @{Name='drive-public.json'; Content=('{"ApiKey":"AIza' + ('a' * 35) + '"}'); Source=$true; Accept=$false},
        @{Name='token.json'; Content='{}'; Source=$false; Accept=$false},
        @{Name='google-oauth-client.bin'; Content='ciphertext'; Source=$false; Accept=$false},
        @{Name='google-credentials.bin'; Content='ciphertext'; Source=$true; Accept=$false},
        @{Name='Payload/App.app/GoogleService-Info.plist'; Content='fixture'; Source=$false; Accept=$false},
        @{Name='client_fixture.apps.googleusercontent.com.plist'; Content='fixture'; Source=$true; Accept=$false},
        @{Name='base/assets/google-services.json'; Content='{}'; Source=$false; Accept=$false},
        @{Name='private/oauth-ios.plist'; Content='fixture'; Source=$false; Accept=$false},
        @{Name='client_fixture.json'; Content='{}'; Source=$false; Accept=$false},
        @{Name='Payload/App.app/Info.plist'; Content='fixture app metadata'; Source=$false; Accept=$true},
        @{Name='packaging/private-configuration-pattern.txt'; Content='fixture pattern'; Source=$true; Accept=$true},
        @{Name='../outside.txt'; Content='fixture'; Source=$false; Accept=$false},
        @{Name='docs/USER_GUIDE.md'; Content='fixture'; Source=$true; Accept=$true}
    )
    foreach ($case in $cases) {
        $path = Join-Path $scratch ([Guid]::NewGuid().ToString('N') + '.zip')
        $zip = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
        try {
            $writer = [IO.StreamWriter]::new($zip.CreateEntry($case.Name).Open())
            try { $writer.Write($case.Content) } finally { $writer.Dispose() }
        } finally { $zip.Dispose() }
        $accepted = $true
        try { & (Join-Path $PSScriptRoot 'Test-ReleaseArchive.ps1') -Path $path -SourceArchive:$case.Source }
        catch { $accepted = $false }
        if ($accepted -ne $case.Accept) { throw "Archive validation mismatch for $($case.Name), source=$($case.Source)" }
    }
    Write-Host "Passed $($cases.Count) archive safety cases."
} finally {
    # This is the exact fresh temporary directory created above, never a user path.
    if ([IO.Path]::GetFullPath($scratch).StartsWith([IO.Path]::GetFullPath([IO.Path]::GetTempPath()), [StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
}
