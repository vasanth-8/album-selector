# 1.0.0 / build 1000 verification

## Automated checks

`./test.ps1` passed all **378** tests and whitespace verification on Windows. Updater tests exercise old 0.4.35 detecting stable 1.0.0 via mocked GitHub metadata; newest-version ordering; draft/prerelease/development exclusion; invalid/path-traversing package metadata; verified streamed file download; hash mismatch and partial-file cleanup; existing-file protection; post-download tampering detection; preference persistence; iOS avoiding external update requests; and headless offline update UI recovery. Current product UI screenshots are reproducible through UpdateUiTests. Existing review/import/Drive/export/analysis/project/geometry regressions remain included.

GitHub workflow files passed **actionlint**. PowerShell scripts passed parser validation. The repository hygiene scan found no included generated/private paths or recognised credential/key patterns; this heuristic is not an exhaustive secret audit. New documentation/image links were validated locally. No personal library was used for product screenshots.

## Android native upgrade

A universal local Release APK, versionName 1.0.0/versionCode1000, upgraded the emulator's existing 0.4.35 installation through `adb install -r`. API36 x64 retained its generated two-photo project, one Keep selection, favourite, category/tags/rating and one Best choice star; thumbnails remained available. The native App updates panel showed version1.0.0 and the configured repository. Its real GitHub request returned a recoverable 404 because the planned repository does not yet exist; closing the panel preserved reviews. Native analysis was invoked again on the generated sample. The installed APK hash matched the final local file. APK signature was verified and matches the previously used development identity. ARM64 is packaged, but physical ARM64 hardware was not exercised.

This verifies a same-certificate native APK upgrade and application state, not a completed published-feed/in-app installer upgrade. A live release cannot be tested before a repository and published manifest exist. iOS/macOS/Linux/physical devices and clean-machine desktop upgrading are not certified by this report.

## Windows and publication

Windows self-contained executable 1.0.0.1000, installer 1.0.0 and portable ZIP built successfully. Packaged startup/restoration/maximize passed on one connected monitor at 150%. Local candidate manifest/package checksums were verified; candidate manifests record source commit and working-tree state; local files are not claimed as already published official assets. Current-tree hygiene and 587 historical text blobs were scanned with zero recognised key/private-path findings. The installed desktop app is not replaced to test the installer. Windows in-app installer launching is user-explicit; service tests verify the bytes, but a real published-feed/installer upgrade remains pending.

At the time of preparation, there was no configured Git remote/repository. GitHub device authentication timed out and public/private visibility approval was still pending. Therefore **no source push, tag push, GitHub Actions run or GitHub release publication is claimed**. Before any public release, configure owner authentication, repository visibility and persistent Android signing secrets/expected fingerprint, then follow [RELEASE_RUNBOOK.md](RELEASE_RUNBOOK.md). Optional distributor Google configuration must be supplied separately for CI packages.

Generated evidence: `artifacts/V1000_TEST_REPORT.txt`, `TEST_REPORT.html`, `V1000_UPDATE_FOCUSED.txt`, `V1000_WORKFLOW_LINT.txt`, `V1000_ANDROID_NATIVE_REPORT.json`, native UI XML/PNG, build/signature reports and `STARTUP_WINDOW_BOUNDS.json`. Generated local packages/checksums are under `release/v1.0.0`; they are ignored by Git. These paths are not promises that a fresh checkout includes built binaries.
