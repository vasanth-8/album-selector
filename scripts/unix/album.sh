#!/usr/bin/env bash
set -euo pipefail
task="${1:-build}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
config="${CONFIGURATION:-Release}"
version="$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' version.json)"
build_number="$(sed -n 's/.*"buildNumber": *\([0-9]*\).*/\1/p' version.json)"
numeric_version="${version%%-*}"
# Escape the replacement tilde: Bash otherwise expands it to the user's home.
deb_version="${version/-/\~}"
case "$(uname -s)-$(uname -m)" in
  Darwin-arm64) rid=osx-arm64 ;; Darwin-x86_64) rid=osx-x64 ;;
  Linux-x86_64) rid=linux-x64 ;; Linux-aarch64) rid=linux-arm64 ;;
  *) echo "Unsupported build host" >&2; exit 1 ;;
esac
rid="${RUNTIME:-$rid}"
publish="$root/artifacts/publish/$rid"
case "$task" in
  setup)
    [[ "$(dotnet --version)" =~ ^10\.0\.4[0-9][0-9]$ ]] || { echo 'Install .NET SDK 10.0.405 compatible with global.json.' >&2; exit 1; }
    dotnet restore AlbumSelector.sln --locked-mode
    dotnet restore tools/AlbumSelector.Tools --locked-mode
    dotnet run --project tools/AlbumSelector.Tools -c "$config" -- assets "$root"
    bash "$0" download_models ;;
  download_models) dotnet run --project tools/AlbumSelector.Tools -c "$config" -- models "$root" ;;
  run) dotnet run --project src/AlbumSelector.App -c "$config" ;;
  test) dotnet test AlbumSelector.sln -c "$config" --logger trx --results-directory artifacts/test-results ;;
  build) dotnet publish src/AlbumSelector.App -c "$config" -r "$rid" --self-contained true -p:PublishTrimmed=false -o "$publish" ;;
  package)
    [[ -f "$publish/AlbumSelector" ]] || { echo 'Run build.sh first.' >&2; exit 1; }
    dotnet msbuild src/AlbumSelector.App/AlbumSelector.App.csproj -t:RejectPackagedGoogleCredentials "-p:TargetDir=$publish/" "-p:PublishDir=$publish/" --nologo
    mkdir -p release
    if [[ "$rid" == osx-* ]]; then
      app="$root/artifacts/Album Selector.app"
      mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
      cp -R "$publish/." "$app/Contents/MacOS/"
      cp packaging/macos/Info.plist "$app/Contents/Info.plist"
      /usr/libexec/PlistBuddy -c "Set :CFBundleShortVersionString $numeric_version" "$app/Contents/Info.plist"
      /usr/libexec/PlistBuddy -c "Set :CFBundleVersion $build_number" "$app/Contents/Info.plist"
      cp assets/album-selector.png "$app/Contents/Resources/album-selector.png"
      dotnet msbuild src/AlbumSelector.App/AlbumSelector.App.csproj -t:RejectPackagedGoogleCredentials "-p:TargetDir=$app/" "-p:PublishDir=$app/" --nologo
      hdiutil create -volname 'Album Selector' -srcfolder "$app" -ov -format UDZO "release/AlbumSelector-macOS-${rid#osx-}-v$version.dmg"
    else
      tar -czf "release/AlbumSelector-Linux-${rid#linux-}-v$version.tar.gz" -C "$publish" .
      if command -v dpkg-deb >/dev/null; then
        stage="$root/artifacts/deb-stage"
        mkdir -p "$stage/DEBIAN" "$stage/opt/album-selector" "$stage/usr/share/applications" "$stage/usr/share/icons/hicolor/256x256/apps"
        cp -R "$publish/." "$stage/opt/album-selector/"
        cp packaging/linux/control "$stage/DEBIAN/control"
        arch="${rid#linux-}"; [[ "$arch" != x64 ]] || arch=amd64
        sed -i "s/^Version:.*/Version: $deb_version/; s/^Architecture:.*/Architecture: $arch/" "$stage/DEBIAN/control"
        cp packaging/linux/album-selector.desktop "$stage/usr/share/applications/"
        cp assets/album-selector.png "$stage/usr/share/icons/hicolor/256x256/apps/album-selector.png"
        chmod 755 "$stage/opt/album-selector/AlbumSelector"
        dpkg-deb --root-owner-group --build "$stage" "release/AlbumSelector-Linux-$arch-v$version.deb"
      fi
      bash scripts/unix/linux-extras.sh "$rid" "$version" "$publish"
    fi ;;
  release) for step in setup test build package; do bash "$0" "$step"; done; bash "$0" checksums ;;
  checksums) (cd release; if command -v sha256sum >/dev/null; then find . -maxdepth 1 -type f ! -name SHA256SUMS.txt -exec sha256sum '{}' \; > SHA256SUMS.txt; else find . -maxdepth 1 -type f ! -name SHA256SUMS.txt -exec shasum -a 256 '{}' \; > SHA256SUMS.txt; fi) ;;
  verify_release) (cd release; if command -v sha256sum >/dev/null; then sha256sum -c SHA256SUMS.txt; else shasum -a 256 -c SHA256SUMS.txt; fi) ;;
  benchmark) dotnet run --project tools/AlbumSelector.Tools -c Release -- benchmark "$root" ;;
  clean) dotnet clean AlbumSelector.sln -c "$config" ;;
  *) echo "Unknown task: $task" >&2; exit 1 ;;
esac
