#!/usr/bin/env bash
set -euo pipefail
bash "$(dirname "$0")/scripts/unix/album.sh" package "$@"
