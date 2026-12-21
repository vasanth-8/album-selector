$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$scratch = Join-Path $temporaryRoot ('album-package-privacy-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
$checks = 0
try {
    foreach ($hostName in @('AlbumSelector.App','AlbumSelector.Android','AlbumSelector.iOS','AlbumSelector.Mobile','AlbumSelector.ExportUI','AlbumSelector.Services','AlbumSelector.Core')) {
        $cases = @('Content','None','EmbeddedResource','AvaloniaResource','AndroidAsset','AndroidResource','BundleResource','Link','LogicalName','Output','Clean')
        foreach ($case in $cases) {
            $directory = Join-Path $scratch ([Guid]::NewGuid().ToString('N'))
            $outputDirectory = Join-Path $directory 'output'
            New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
            $itemType = if ($case -in @('Link','LogicalName')) { 'Content' } else { $case }
            $input = Join-Path $directory 'client_fixture.plist'
            $items = ''
            if ($case -eq 'Clean') { $input = Join-Path $directory 'Info.plist'; $itemType = 'BundleResource' }
            elseif ($case -in @('Link','LogicalName')) { $input = Join-Path $directory 'ordinary.dat' }
            if ($case -eq 'Output') {
                $nested = Join-Path $outputDirectory 'Payload/App.app'
                New-Item -ItemType Directory -Path $nested -Force | Out-Null
                [IO.File]::WriteAllText((Join-Path $nested 'GoogleService-Info.plist'),'fixture')
            } else {
                [IO.File]::WriteAllText($input,'fixture')
                $encoded = [Security.SecurityElement]::Escape($input)
                $metadata = if ($case -in @('Link','LogicalName')) { "<$case>Resources/GoogleService-Info.plist</$case>" } else { '' }
                $items = "<ItemGroup><$itemType Include=`"$encoded`">$metadata</$itemType></ItemGroup>"
            }
            $import = [Security.SecurityElement]::Escape((Join-Path $root 'Directory.Build.targets'))
            $output = [Security.SecurityElement]::Escape($outputDirectory + [IO.Path]::DirectorySeparatorChar)
            $project = Join-Path $directory ($hostName + '.proj')
            [IO.File]::WriteAllText($project,"<Project><PropertyGroup><TargetDir>$output</TargetDir></PropertyGroup>$items<Import Project=`"$import`" /></Project>")
            $log = & dotnet msbuild $project -t:RejectPrivateConfigurationInputs,RejectPackagedGoogleCredentials --nologo -verbosity:quiet 2>&1
            $accepted = $LASTEXITCODE -eq 0
            if ($accepted -ne ($case -eq 'Clean')) { throw "Package privacy guard mismatch: $hostName / $case" }
            if (!$accepted -and ($log -join "`n") -notmatch 'Raw Google configuration|Build output contains raw Google') { throw "Unexpected build failure: $hostName / $case" }
            $checks++
        }
    }
    Write-Host "Passed $checks shared MSBuild privacy cases for desktop, Android, iOS and product libraries (SDK-independent fixtures, not native host compilation)."
} finally {
    $resolved = [IO.Path]::GetFullPath($scratch)
    if (!$resolved.StartsWith($temporaryRoot,[StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path $resolved -Leaf) -notmatch '^album-package-privacy-[0-9a-f]{32}$') { throw 'Unsafe privacy-test cleanup target.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
