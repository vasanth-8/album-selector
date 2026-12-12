#!/usr/bin/env bash
set -euo pipefail
RUNTIME=ios-arm64 bash "$(dirname "$0")/build_ios.sh" "$@"
