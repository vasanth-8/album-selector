#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
bash "$root/release.sh"
if [[ "$(uname -s)" == Darwin ]]; then bash "$root/build_ios.sh"; fi
if command -v pwsh >/dev/null && [[ -n "${ANDROID_HOME:-}" ]]; then pwsh -File "$root/build_android.ps1" -Configuration Release -Architecture arm64; fi
echo 'Only host-compatible packages built. Windows and other native targets require CI runners.'
