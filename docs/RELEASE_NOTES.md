# Album Selector 0.3.0 — development

This version extends the working desktop app with a shared Avalonia mobile workspace and native Android/iOS entry points. It is not a stable release of the full requested specification.

New: phone/tablet layouts, system/light/dark themes, virtualized mobile thumbnails, stream-based private photo imports, SQLite review saves, the shared four-mode Best Shot pipeline, ranking and recommendations, manual overrides, comparison/zoom, configurable quality weights, selected-filename exports and original ZIP exports. Explicit review snapshots omit paths, tokens, originals and face data. Android resource checks gate analysis using battery, thermal and memory conditions.

Build/release improvements: version.json with increasing build numbers, Android APK/AAB scripts, native macOS/iOS/Linux build entry points, optional AppImage/RPM packaging, security/privacy documentation, a manual GitHub update checker and draft-only release workflow. No public repository, source push, workflow run or public release is implied by the presence of workflows.

Windows EXE installs per user; portable ZIP runs after complete extraction. Windows builds remain unsigned. Android ARM64 is recommended for modern compatible phones; universal also includes x64 for emulators. APKs labelled debug-signed use a development identity. Unsigned AABs require signing and are intended for Play submission, not direct installation. Production Android signing can use externally supplied credentials.

macOS DMG, Linux DEB/AppImage/RPM and Apple device artifacts require suitable native build/test environments and signing. iOS distribution requires TestFlight/App Store or another permitted signed route; no unrestricted IPA installation is offered.

Testing evidence and actual package availability are in PLATFORM_COMPATIBILITY.md and generated BUILD_REPORT/TEST_REPORT files. Desktop CPU/DirectML evidence is retained; mobile GPU/NPU is not enabled without validation. Full mobile OAuth, native Photos/Files edge cases, automatic project sync, production signing, broad device coverage and outstanding desktop requirements remain blockers. See KNOWN_LIMITATIONS.md. Review metadata should be backed up before uninstalling a mobile development build.
