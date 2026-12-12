#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
exec bash "$root/scripts/unix/album.sh" verify_release "$@"
