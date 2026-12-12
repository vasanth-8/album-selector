$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
foreach ($action in @('setup','run','test','build','package','release','clean','download_models','verify_release','benchmark')) {
    $script = '#!/usr/bin/env bash' + "`n" + 'set -euo pipefail' + "`n" + 'root="$(cd "$(dirname "$0")" && pwd)"' + "`n" + 'exec bash "$root/scripts/unix/album.sh" ' + $action + ' "$@"' + "`n"
    [IO.File]::WriteAllText((Join-Path $projectRoot ($action + '.sh')), $script, (New-Object Text.UTF8Encoding($false)))
}
