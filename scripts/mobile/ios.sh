#!/usr/bin/env bash
set -euo pipefail
[[ "$(uname -s)" == Darwin ]] || { echo 'iOS builds require macOS and compatible Xcode.' >&2; exit 1; }
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
task="${1:-build}"
rid="${RUNTIME:-iossimulator-arm64}"
project=src/AlbumSelector.iOS/AlbumSelector.iOS.csproj
case "$task" in
 setup)
  xcodebuild -version
  # Pin the workload set supporting the runner's Xcode 26.6, rather than silently
  # installing a newer iOS SDK which requires an unavailable Xcode release.
  # Pin restore itself: an unversioned restore can select the SDK's newer set,
  # even immediately after a versioned workload install.
  dotnet workload restore "$project" --version "${IOS_WORKLOAD_VERSION:-10.0.401}"
  ;;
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
