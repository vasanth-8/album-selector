# Current handoff — beta.2 published

## Release state

The user authorized local builds, source push and beta publication. **1.0.0-beta.2 / build 1004** is now a public prerelease at [GitHub Releases](https://github.com/vasanth-8/album-selector/releases/tag/v1.0.0-beta.2). Tag/source commit: `b271f6b53d02bc3e346d179b51f527b53c5d08ec`. Do not rewrite this tag or the older failed v1.0.0 tag. A later release needs a deliberately higher version/build and its own authorization; this task does not authorize arbitrary future releases.

[Preflight 50852223746](https://github.com/vasanth-8/album-selector/actions/runs/50852223746) and [publishing run 50854656345](https://github.com/vasanth-8/album-selector/actions/runs/50854656345) passed all mandatory desktop/Android/iOS-simulator jobs. Earlier failures exposed Debian tilde expansion and PowerShell argument quoting; both were fixed before tagging without weakening tests.

Read [release verification](RELEASE_BETA2_VERIFICATION.md), [release notes](releases/1.0.0-beta.2.md), [runbook](RELEASE_RUNBOOK.md), [platform status](PLATFORM_FIX_STATUS.md) and [product guide](PRODUCT_GUIDE.md). Historical reports prove only their recorded builds.

## Verification and local outputs

384 tests/whitespace, 20 archive cases and 77 privacy guard fixtures passed. Public metadata for all 15 packages/24 assets matches manifest/server digests; selected public Windows installer/portable ZIP, universal APK and source ZIP were downloaded and independently hashed. Source ZIP restored/rebuilt. Actual beta.1 updater detection and verified Windows/APK downloads passed. Beta.2's actual startup method/current-version check and native Android manual check passed. Beta.1's enabled startup check timed out on this network: do not claim successful real automatic detection of a newer version. Deterministic startup tests are separate evidence.

Final downloads are in ignored `release/v1.0.0-beta.2/`; initial locally built installer/portable/APK candidates are in `release/local-v1.0.0-beta.2-build1004/`. They have different recorded build commits; use the final downloads for published-byte comparisons. The optional full preflight download was stopped because it duplicated more than 1 GB. Detailed ignored evidence: `artifacts/BETA2_*`.

The API 36 x64 emulator retained its two-photo/one-Keep project, favourite/category/tags/rating/recommendation through an in-place 1000→1004 upgrade and installation of the exact public APK. Installed APK hash/signature/version were checked. No user Windows installation was replaced; Windows installer tests ran on the hosted runner. Physical second-PC/phone, mixed-DPI and live Google-other-device checks remain pending.

## Updates and credential boundaries

Beta.1 users enable Include prereleases; fresh beta.2 profiles default on while saved opt-outs are preserved. Startup checks are automatic when enabled; installation is explicit, with verified downloads and a Windows recheck. Old 0.4.x needs one manual bootstrap upgrade. iOS uses Store/TestFlight distribution; no production IPA is published.

Raw supplied Desktop/Android/iOS configurations remain outside Git/packages. Developer Windows provisioning uses current-user DPAPI; native public identifiers remain inspectable. The workflow does not consume the existing encrypted GOOGLE_DESKTOP_OAUTH_JSON secret. All 11 identified older credential-bearing desktop CI package artifacts were deleted/verified 404; downloaded copies cannot be revoked. Google consent remains in Testing with developer-added test users; other-device provisioning and iOS private authorization/Keychain are not complete.

Preserve Android package `com.albumselector.app` and the existing signing key. Expected public certificate SHA-256: `7e5c2eb1c9742e4d7f007e4fddb715519bf1b282bd02c1cd9cc24f1415893ccb`. Never generate a replacement key to conceal an upgrade failure or print key/token material. GitHub CLI authentication uses the OS keyring and can expire; renew normally when actually needed. origin is the public vasanth-8/album-selector repository.

## Continuation rules

Preserve existing source edits and older outputs. Cache/benchmark/source-verification cleanup is bounded and self-cleaning; do not recreate obsolete source copies or emulator RAM snapshots. The prior approved cleanup removed 98 obsolete/generated targets, 28.286 GiB logical, while retaining SDK/emulator userdata, credentials and keys.

Follow AGENTS.md and the release runbook for future changes. Keep shared desktop/mobile behavior together, verify actual pointer/native/provider behavior separately, and record limitations candidly. Do not claim all devices work identically from headless or emulator results. Future cold-network startup reliability deserves separate measurement; never relabel a timed-out check as a successful auto-update.
