# Unified Best choice verification — 0.4.35 / build 435

Separate duplicate actions, badges and duplicate-only filters are removed from desktop and shared mobile UI. One Best choice recommendation covers content-aware similar groups and SHA-256 verified identical originals. Legacy duplicate metadata remains readable. Keep, favourite, ratings and recommendation are independent; originals are unchanged.

## Automated verification

All 366 tests and the whitespace check passed through `./test.ps1`. New coverage includes actual local models on portrait, animal and food fixtures; identical bytes across source/date boundaries; exact identities beyond the feature-anchor window; consistent ties and manual overrides; legacy duplicate-group markers after project reopening; unchanged selections; desktop/mobile inline marker interaction without replacing bitmaps; and mocked Drive staging with exactly one original download per photo. Existing human/non-human/mixed-content, grouping safeguards, exports, relinking and recent-project tests remain included.

## Native/package checks

- Windows x64 self-contained publish, installer and portable ZIP built. Packaged startup/restoration/maximize checks passed on the currently connected single monitor at 150% scale. Executable version 0.4.35.435; installer 0.4.35. No installed desktop application was replaced.
- Android universal Release APK built with the development certificate; package `com.albumselector.app`, code 435/name 0.4.35, ARM64 and x64, API 31 minimum/36 target. APK signature verified. Installed test APK SHA-256 matches the distributed file.
- Android API 36 x64 emulator opened a generated transferred project containing two identical synthetic originals and old duplicate-only metadata. Exactly one Best choice star appeared before reanalysis. A real folder-provider relink matched both files, preserving Keep/favourite/category/tags/rating. ObjectAndScene analysis completed with one group, no standalone photos and zero failures. Both quality scores were equal; the star explained the representative tie. No duplicate action or duplicate badge remained. After force-stop/relaunch, the single star and one Keep selection were retained.

The native fixture is a pair of generated solid-colour JPEGs: it verifies byte identity, UI/state and actual native inference execution, not recognition accuracy. The existing licensed photographic regressions do not establish general accuracy either. No live Drive authentication was exercised by these tests. Physical Android, iOS, macOS/Linux, clean-machine installation and new multi-monitor native transfers remain unverified for this build.

Evidence is generated under `artifacts/`: `V0435_TEST_REPORT.txt`, `TEST_REPORT.html`, `BEST35_ANDROID_NATIVE_REPORT.json`, native XML/screenshot files, `STARTUP_WINDOW_BOUNDS.json` and build logs. Versioned packages and checksums are in `release/v0.4.35`; these generated directories are not required in a fresh checkout.
