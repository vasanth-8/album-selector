**Current release:** beta.2/build 1004 is published. Full native preflight and tag workflows passed; see [release verification](RELEASE_BETA2_VERIFICATION.md), [handoff](CONTINUATION.md) and [notes](releases/1.0.0-beta.2.md). Real beta.1 manual downloads passed; its enabled startup check timed out on this connection. Physical-device/other-account acceptance remains distinct.

**Historical beta.1 hold (superseded):** 1.0.0-beta.1/build1003 stays local until manual approval. Supplied credential files are excluded from packages. Windows developer provisioning uses DPAPI; other-device configuration is pending. Google sign-in requires developer-added Google Cloud test users while consent is in Testing. See [beta evidence](BETA_TESTING.md).

# Platform implementation and evidence

Shared service changes apply to desktop and shared mobile callers, but do not prove every OS adapter works. This table describes 1.0.0 preparation. See [handoff](CONTINUATION.md) for final package/publication state.

| Feature | Desktop | Android/shared mobile | iOS |
|---|---|---|---|
| Review, labels, filters and inline Best choice | Shared/core + desktop controls; headless tests | Shared/core + mobile controls; headless tests, native Android 0.4.35 sample | Shared UI compiles separately; physical native validation pending |
| Local source/project movement | Desktop relocate + filesystem integration tests | Provider folder relink, verified durable copies, reviews retained; native Android 0.4.33–35 evidence | Native storage/grant edge cases pending |
| Preview | Standard/HD, zoom/pan, filmstrip/prefetch | Shared mobile preview/swipe/filmstrip | Native touch/graphics validation pending |
| Drive | Public API + desktop browser OAuth when distributor configured | Native Android AuthorizationClient with package/certificate registration | Private native auth adapter incomplete |
| Export | Filename/contact sheet/original-folder planner | Filename/review exports + originals ZIP, same conflict services where applicable | Provider/share constraints and native validation pending |
| Updates | GitHub check/download; explicit Windows installer launch; other desktop packages saved | GitHub check/download; APK saved for Android installer, same signer required | Store/TestFlight distribution only |
| Windows geometry | Shared screen-aware windows; old mixed-DPI tests and current single-monitor startup smoke | Adaptive mobile layout | Native device layouts unverified |

0.4.35 evidence: 366 tests; native API36 x64 generated-copy analysis (one star, unchanged Keep), source relink/reopen; Windows packaged startup/restoration/maximize on one connected monitor at 150%. These are recorded-build results. 1.0.0 additionally passed 378 tests/format checks, compiled the universal Android host and verified an API36 x64 in-place upgrade with retained reviews and recoverable update-feed 404. See [its report](UPDATE_RELEASE_TEST_REPORT.md). Other native hosts require their own checks; no physical-device, clean-machine installer, new multi-monitor transfer or all-platform certification is implied. iOS/macOS/Linux CI failures, if any, block the all-platform release workflow until resolved.

Known gaps are consolidated in [KNOWN_LIMITATIONS.md](../KNOWN_LIMITATIONS.md). Historical reports and screenshots remain evidence of their recorded versions, not a second current feature list.


iOS client registration data was received and validated privately; raw configuration is excluded by shared host guards and archive checks. All380 tests,20 archive cases and77 guard fixture cases passed locally. Guard fixtures do not prove native iOS compilation/authentication; the adapter, Keychain and device tests remain pending. Public client/callback identifiers remain inspectable by design.
