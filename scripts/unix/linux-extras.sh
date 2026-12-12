#!/usr/bin/env bash
set -euo pipefail
rid="${1:?runtime}"; version="${2:?version}"; publish="${3:?publish directory}"
root="$(pwd)"; arch="${rid#linux-}"
stage="$root/artifacts/linux-packages/$rid/$version"
mkdir -p "$stage/AppDir/opt/album-selector" "$stage/AppDir/usr/share/icons/hicolor/256x256/apps"
cp -R "$publish/." "$stage/AppDir/opt/album-selector/"
cp assets/album-selector.png "$stage/AppDir/album-selector.png"
cp packaging/linux/album-selector.desktop "$stage/AppDir/album-selector.desktop"
sed -i 's|^Exec=.*|Exec=AlbumSelector|' "$stage/AppDir/album-selector.desktop"
cat > "$stage/AppDir/AppRun" <<'EOF'
#!/bin/sh
exec "$(dirname "$(readlink -f "$0")")/opt/album-selector/AlbumSelector" "$@"
EOF
chmod 755 "$stage/AppDir/AppRun" "$stage/AppDir/opt/album-selector/AlbumSelector"
if command -v appimagetool >/dev/null; then
  appimage_arch=x86_64; [[ "$arch" != arm64 ]] || appimage_arch=aarch64
  ARCH="$appimage_arch" appimagetool "$stage/AppDir" "$root/release/AlbumSelector-Linux-$arch-v$version.AppImage"
else echo 'AppImage blocked: install a verified native appimagetool; no placeholder produced.'; fi
if command -v rpmbuild >/dev/null; then
  mkdir -p "$stage/rpm/SPECS" "$stage/rpm/BUILD" "$stage/rpm/RPMS" "$stage/rpm/SOURCES" "$stage/rpm/SRPMS" "$stage/rpm/BUILDROOT"
  rpm_arch=x86_64; [[ "$arch" != arm64 ]] || rpm_arch=aarch64
  core_version="${version%%-*}"
  rpm_release=1
  if [[ "$version" == *-* ]]; then
    build_number="$(sed -n 's/.*"buildNumber": *\([0-9]*\).*/\1/p' version.json)"
    rpm_release="0.$build_number.${version#*-}"
    rpm_release="${rpm_release//-/_}"
  fi
  cat > "$stage/rpm/SPECS/album-selector.spec" <<EOF
Name: album-selector
Version: $core_version
Release: $rpm_release
Summary: Local-first photograph review
License: LicenseRef-Proprietary
BuildArch: $rpm_arch
AutoReqProv: no
Requires: fontconfig, freetype, libX11, libICE, libSM
%description
Photo selection, local quality analysis and original-byte exports.
%install
mkdir -p %{buildroot}/opt/album-selector %{buildroot}/usr/share/applications %{buildroot}/usr/share/icons/hicolor/256x256/apps
cp -a "$publish/." %{buildroot}/opt/album-selector/
cp "$root/packaging/linux/album-selector.desktop" %{buildroot}/usr/share/applications/
cp "$root/assets/album-selector.png" %{buildroot}/usr/share/icons/hicolor/256x256/apps/album-selector.png
%files
/opt/album-selector
/usr/share/applications/album-selector.desktop
/usr/share/icons/hicolor/256x256/apps/album-selector.png
EOF
  rpmbuild -bb --define "_topdir $stage/rpm" "$stage/rpm/SPECS/album-selector.spec"
  find "$stage/rpm/RPMS" -name '*.rpm' -exec cp '{}' "$root/release/AlbumSelector-Linux-$arch-v$version.rpm" \;
else echo 'RPM blocked: rpmbuild unavailable; no placeholder produced.'; fi
