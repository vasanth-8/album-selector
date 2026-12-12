#!/usr/bin/env bash
set -euo pipefail
[[ "$(uname -s)" == Darwin ]] || { echo 'iOS builds require macOS and compatible Xcode.' >&2; exit 1; }
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
task="${1:-build}"
rid="${RUNTIME:-iossimulator-arm64}"
project=src/AlbumSelector.iOS/AlbumSelector.iOS.csproj
case "$task" in
 setup) xcodebuild -version; dotnet workload restore "$project" ;;
 build|package)
  if [[ "$rid" == ios-arm64 ]]; then
    [[ -n "${APPLE_SIGNING_KEY:-}" && -n "${APPLE_PROVISIONING_PROFILE:-}" ]] || { echo 'Device archives require configured Apple signing. Use a simulator RID for development.' >&2; exit 1; }
    dotnet publish "$project" -c Release -r "$rid" -p:UseDirectML=false -p:ArchiveOnBuild=true -p:BuildIpa=true \
      "-p:CodesignKey=$APPLE_SIGNING_KEY" "-p:CodesignProvision=$APPLE_PROVISIONING_PROFILE"
  else
    dotnet build "$project" -c Debug -r "$rid" -p:UseDirectML=false -p:EnableCodeSigning=false
    mkdir -p artifacts/ios
    tar -czf artifacts/ios/AlbumSelector-iOS-Simulator-development.tar.gz -C "src/AlbumSelector.iOS/bin/Debug/net10.0-ios/$rid" .
  fi ;;
 run) dotnet build "$project" -c Debug -r "$rid" -p:UseDirectML=false -t:Run ;;
 *) echo 'Use setup, build, package or run.' >&2; exit 1 ;;
esac
