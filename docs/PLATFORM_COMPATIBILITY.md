# Platform compatibility — 0.4.5 public Drive desktop patch

This matrix describes this repository's evidence, not all platforms supported by Avalonia. Update it only with executed results.

| Target | Source/build setup | Actual validation | Distribution |
|---|---|---|---|
| Windows x64 | Existing desktop application | 213-test regression suite and packaged startup; prior milestone CPU/DirectML and installer checks. Current installer execution blocked to preserve an existing registration | Unsigned EXE/portable ZIP; no public release |
| Windows ARM64 | Self-contained cross-publish and ARM64-targeted installer built on x64 | Application, CoreCLR and ONNX PE headers verified ARM64; no ARM64 execution | Unsigned cross-built setup/portable packages; native installer testing pending |
| macOS ARM64 / Intel | Desktop publish, app bundle, DMG, signing helper and native CI jobs | No local Mac or executed remote workflow | Unsigned until distributor signs/notarizes |
| Linux x64 / ARM64 | Publish, tar, DEB; optional AppImage/RPM tools | No native local host validation | System dependency and installation tests pending |
| Android ARM64 | .NET 10 Android, API 36 target; API 31 minimum; ARM64 APK/AAB build | Build and archive inspection; no physical device | Development key APK; unsigned AAB is not Play-ready |
| Android x64 | API 36 emulator using WHPX | Actual system-picker imports, repeated byte identity, CPU ONNX analysis, keep selection, force-stop and restart recovery passed; see ANDROID_TEST_REPORT.md | Universal development APK includes x64 and ARM64 |
| iOS / iPadOS ARM64 | Avalonia entry point and shared UI, minimum iOS 18 | Requires compatible macOS/Xcode/workload and Apple signing | No installable IPA produced here |
| iOS simulator | Build script and macOS CI job | Not executed on this Windows host | Simulator output cannot install on physical devices |

Minimums are packaging policies derived from the dependency support range; only the development Windows host and documented emulator were exercised. Android ARM32 is excluded to avoid shipping an unvalidated native dependency set.

Upstream references checked 2026-12-12: [Avalonia platform support](https://docs.avaloniaui.net/docs/supported-platforms), [.NET Android dependencies](https://learn.microsoft.com/en-us/dotnet/android/getting-started/installation/dependencies), [GitHub runner labels](https://docs.github.com/en/actions/reference/runners/github-hosted-runners). Mobile API and store requirements must be checked again before distribution.

The 0.4.1 patch produces desktop/source packages. Android artifacts remain at the separately tested 0.4.0 milestone. See DESKTOP_PATCH_VERIFICATION.md for layout/Drive-help evidence and current installer-test limits.

The 0.4.2 desktop preview/Keep patch has headless input, bitmap-stability and 10,000-record filmstrip coverage. See PREVIEW_REVIEW_VERIFICATION.md. No new mobile artifact is implied.

Desktop 0.4.3 individual-photo marking and Settings changes are covered by CURRENT_PHOTO_VERIFICATION.md. Existing-installation and native-platform validation limits remain unchanged.
