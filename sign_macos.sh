#!/usr/bin/env bash
set -euo pipefail
: "${APPLE_SIGNING_IDENTITY:?Set the installed Developer ID Application identity}"
app="${1:?Pass the generated .app path}"
[[ "$(uname -s)" == Darwin && -d "$app/Contents/MacOS" ]] || exit 1
# Sign nested Mach-O components before the bundle. No secrets are read from source files.
while IFS= read -r -d '' file; do
  if file "$file" | grep -q 'Mach-O'; then codesign --force --options runtime --timestamp --sign "$APPLE_SIGNING_IDENTITY" "$file"; fi
done < <(find "$app/Contents" -type f -print0)
codesign --force --options runtime --timestamp --sign "$APPLE_SIGNING_IDENTITY" "$app"
codesign --verify --deep --strict --verbose=2 "$app"
echo 'Code signed. Notarization is a separate required distributor step; see docs/APPLE_SIGNING_GUIDE.md.'
