# Current handoff — 1.0.0 publication in progress

Read [AGENTS.md](../AGENTS.md). The user authorized a **public repository and release** and completed GitHub device authentication as `vasanth-8`. Do not ask again for that authorization. Never print tokens or signing keys.

## Repository and current release state

- Public repository exists: https://github.com/vasanth-8/album-selector . `origin` is configured and main was pushed at `fe13163bd7ff9fb4d4975257d41a049c5d498da6`.
- Original local/remote tag **v1.0.0** points to that commit. Its release run [50353803092](https://github.com/vasanth-8/album-selector/actions/runs/50353803092) failed before publication. Do not move/delete the tag or conceal its failed checks. There is no public release yet.
- First CI found a Linux hidden-file PowerShell issue, known upstream ONNX Runtime 1.24.1 native loading failure, and a retired macos-14 matrix label. Fixes in progress: force hidden-file reads in hygiene; upgrade CPU/DirectML to 1.24.3 with all lock graphs refreshed; use macos-15; support exact prefixed or plain version tags in the release workflow.
- Corrected public release should use new tag **1.0.0** (without v) after main CI passes. The updater and older 0.4.x metadata checks already accept it. Version stays 1.0.0, build increases to **1002**. Do not create the new tag until corrected source and checks are ready.

## Authentication and distributor configuration

GitHub CLI was downloaded/verified under ignored `artifacts/github-cli/bin/gh.exe`; it is authenticated using the OS credential store with repo/workflow scopes. Normal Git pushes initially failed on chunked HTTP upload. A safe per-command workaround succeeded: `git -c http.version=HTTP/1.1 -c http.postBuffer=16777216 push ...`. Do not put credentials in URLs or custom plaintext headers.

Repository Actions secrets were securely configured: ANDROID_KEYSTORE_BASE64, ANDROID_KEYSTORE_PASSWORD, ANDROID_KEY_ALIAS, ANDROID_KEY_PASSWORD, GOOGLE_DESKTOP_OAUTH_JSON. The Android key was verified to match the previously installed development APK certificate; the expected public SHA-256 is stored as repository variable ANDROID_SIGNER_SHA256. The desktop JSON was validated as distributor client config without user tokens. Never commit/expose/download secret values for logging. No public Drive API key was supplied to CI.

## Application and documentation

Unified Best choice; review/preview/source/export/cache/window/project fixes are committed along with the GitHub updater, embedded update-source.json, illustrated [product guide](PRODUCT_GUIDE.md), [release runbook](RELEASE_RUNBOOK.md), repository hygiene script and portable AGENTS/Claude/Copilot/Cursor instructions. Update downloads verify size/SHA-256; Windows installation is explicit and rechecks bytes. Other hosts save a package with replacement confirmation and file-extension protection. iOS uses platform distribution. Old 0.4.x needs one manual installer bootstrap.

## Existing evidence and next steps

The build1000 source passed 378 Windows tests/formatting, local Windows publish/installer/startup, native Android upgrade/state/update-panel checks and source/history heuristic hygiene. Local candidate files under release/v1.0.0 are not yet official published assets; some precede the corrected dependency/build1001 source. Never upload stale candidates as the new release. [Original verification](UPDATE_RELEASE_TEST_REPORT.md) is a recorded-build report, not a claim that remote CI succeeded.

CPU/DirectML and Windows/Android/macOS/Linux lock graphs were refreshed with explicit RuntimeIdentifier properties. All 378 Windows tests and formatting passed on build1001; hygiene/actionlint passed. Commit/push the CI/dependency fixes, observe Linux/macOS/Windows and mobile CI, fix actual failures without weakening tests. Once main is green, tag/push **1.0.0**, monitor the release workflow, verify actual public manifest/checksums/signatures, and test the public feed from an older version. Update this handoff with new commit/run/release URLs. Persistent Android signing is already configured; native iOS/macOS/Linux/physical-device limitations remain separate.

A non-publishing full package preflight is now available through release.yml manual dispatch (version=1.0.0, publish=false, ref=main). Run and fix this before creating plain 1.0.0; it avoids consuming another immutable tag while diagnosing native packaging. Publishing remains automatic for exact authorized tag pushes.

## Subsequent package preflight findings

Preflight 50356423936 passed Linux validation and built the consistently signed Android packages, but found additional native issues. Pending fixes now normalize only verified macOS /var,/tmp,/etc system aliases while preserving user-link/source overwrite guards; add an actual export/source/link regression; synchronise queued UI tests via dispatcher/user keyboard actions; inject an explicit missing Drive configuration in the unconfigured-UI test so distributor credentials do not invalidate the fixture. SkiaSharp/NativeAssets.Linux move to 3.119.4 (ARM64 fontconfig linkage fix). ONNX CPU pins to 1.23.2 and Windows DirectML to 1.24.3 because 1.24.3 no longer contains Intel macOS native binaries. iOS setup pins workload set10.0.401 for the runner's Xcode26.6 instead of installing the incompatible27.3 SDK. All379 Windows tests/formatting passed before the metadata-only build increment to1002. Commit/push these fixes and rerun the non-publishing preflight; do not create plain1.0.0 until it passes. Both original public v1.0.0 and the user publication authorization remain unchanged.


Preflight50390819623 confirms Linux x64 packaging and resolves the macOS source-guard/native-loader failures. A remaining review-sort regression assumed filesystem enumeration order; the test now chooses a.jpg explicitly while preserving its assertions and verifying tag membership identity. DirectML1.23.2 does not exist on NuGet (previous resolution substituted1.24.1); its explicit version is1.24.3, independently selected from CPU1.23.2. Updated lock graphs and full tests are required before the next preflight.

Further preflight results: Android and Linux x64 packages passed; Windows379 tests/install-startup-uninstall passed but archive validation rejected the intentionally bundled desktop OAuth client. Archive validation now distinguishes source from binary packages, permits only allowlisted installed-client/public-API schema in the binary root, and rejects user tokens/keys/config in source;11 synthetic archive safety cases pass. iOS workload restore itself now takes --version10.0.401 because its unversioned restore selected27.3 after a pinned install. All379 local tests/format passed with the corrected explicit DirectML version. Rerun full preflight before tagging.
The next iOS preflight passed workload selection and exposed invalid overrides on AvaloniaAppDelegate optional lifecycle members. Program.cs now exports the native applicationWillTerminate:/applicationDidEnterBackground: selectors explicitly, preserving cache cleanup/suspend behavior. Native CI must compile and launch this host before publication.
