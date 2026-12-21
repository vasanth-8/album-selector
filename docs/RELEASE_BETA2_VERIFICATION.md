# Beta.2 release and update verification

Album Selector **1.0.0-beta.2 / build 1004**, beta channel, was published on 2026-12-21 with the user's authorization. The tag is immutable; later documentation updates on main do not change its binaries.

## Published source and workflows

- Source/tag commit: `b271f6b53d02bc3e346d179b51f527b53c5d08ec`.
- [Full nonpublishing preflight — passed](https://github.com/vasanth-8/album-selector/actions/runs/50852223746).
- [Tag build and publication — passed](https://github.com/vasanth-8/album-selector/actions/runs/50854656345).
- [Public prerelease and release notes](https://github.com/vasanth-8/album-selector/releases/tag/v1.0.0-beta.2).

Both successful runs include regression/privacy validation, Windows x64 plus ARM64 cross-packages, Intel/Apple Silicon macOS, Linux x64/ARM64, persistent-signature Android arm64/universal, iOS simulator install/launch and package aggregation. Windows installer install/startup/uninstall ran on the isolated hosted runner, not over the user's installation.

Preflight exposed and fixed two packaging bugs before tagging: Bash expanded the Debian prerelease tilde into the home path, and a PowerShell helper dropped an unquoted MSBuild target argument. Actual generated Debian control metadata was checked for stable, beta and release-candidate versions; the corrected Windows helper compiled an installer locally. Superseded runs were cancelled; no test gate was disabled.

## Executed checks

- All 384 shared/desktop tests and whitespace verification passed locally and in release validation. Tests include actual update-button downloads, corruption/tamper handling, beta progression, saved-channel choices, startup opt-out and project/source transfer regressions.
- 20 archive privacy cases and 77 SDK-independent host/library privacy fixtures passed. Native host compilation is separately covered by the workflows above.
- Initial Windows installer/portable and Android universal candidates were built and stored locally before source push. These candidates record their own source commit; final public packages are separate.
- The public release was fetched without GitHub authentication: prerelease=true, draft=false, build=1004 and source commit match. All 15 manifest packages match GitHub asset sizes/SHA-256 digests; all 23 checksum entries match server digests across 24 assets. This is not a claim that every package was downloaded or executed locally.
- The actual published Windows x64 installer/portable ZIP, universal Android APK and source ZIP were downloaded and independently hashed. The published source archive passed privacy checks, locked restore and a full solution rebuild in a self-cleaning temporary workspace.
- Supplied Desktop/iOS client values were searched only in memory: absent from the scanned Windows publish files and published portable/source/APK entries. No values were logged. Shared product build guards and archive checks remain mandatory; the workflow does not inject Google credentials.

## Real public-feed updater checks

| Executed library/host | Observed result |
|---|---|
| Retained 0.4.35 service DLL | Detected beta.2 with prereleases enabled; matching versions and stable-only checks returned no update. Its UI still needs the documented first manual bootstrap upgrade. |
| Retained beta.1 service DLL | Detected beta.2; streamed the public Windows installer and universal APK through its actual verified downloader. Independent size/hash checks passed. Disabled startup returned no update. Its enabled startup check repeatedly reached the existing 15-second network timeout on this connection; successful real startup detection of a newer release is **not** claimed. |
| Local beta.2 service DLL | Actual startup method returned no newer version; startup opt-out, same-version and stable-only checks passed. Public Android universal fallback resolved correctly. This local library has the released service implementation; intervening commits changed packaging scripts only. |
| Native Android beta.2 UI | Actual App updates → Check for updates returned up to date against the published feed. |

Slow/offline connections can time out. Use App updates → Check for updates to retry; manual download/check results do not prove that a timed-out background check succeeded. Startup behavior for available releases also has deterministic mocked-HTTP coverage, distinct from these network results.

Beta.1 users must enable **Include prereleases**. Fresh beta.2 profiles default to prereleases; explicit saved opt-outs stay respected. Checking is automatic when enabled, installation is user-confirmed. Windows rechecks bytes before opening its installer. No installer was launched on the user's Windows account for this verification.

## Android upgrade and identity

The API 36 x64 emulator upgraded in place from version code 1000 to the local build 1004 without uninstalling, then installed the exact published APK using `adb install -r`. The installed base.apk SHA-256 matches the public download. Both photographs, one Keep selection, favourite, Wedding category, Family/Candid tags, four-star rating and Best choice marker remained present.

Package ID: `com.albumselector.app`; versionName: `1.0.0-beta.2`; versionCode: `1004`; universal architectures: arm64-v8a/x86_64. APK signature verification passed with the unchanged development certificate SHA-256 `7e5c2eb1c9742e4d7f007e4fddb715519bf1b282bd02c1cd9cc24f1415893ccb`. This is emulator evidence, not a physical-phone or Play Store certification.

## Local outputs and privacy

Final public Windows installer/portable ZIP, universal APK, source ZIP, notes, manifest, checksums and Android signature reports are in ignored `release/v1.0.0-beta.2/`. Earlier local candidates remain in `release/local-v1.0.0-beta.2-build1004/`; older beta.1/0.4.35 outputs were preserved. The optional 1.1 GB preflight download was stopped to avoid duplicating the complete platform set.

Detailed machine-local evidence is under ignored `artifacts/BETA2_*`; it is not required in a fresh clone. All 11 earlier identified credential-bearing desktop CI artifacts were deleted and verified 404. This cannot revoke previously downloaded copies. Supplied credential files remain external; protected developer configuration is account-bound. Public native OAuth identifiers cannot be confidential. Google consent remains in Testing and requires developer-added test users.

## Limits

Manual physical second-PC transfer/export, physical Android/Windows ARM64, representative mixed-DPI displays and live Google provisioning on other devices remain separate acceptance checks. Windows packages are unsigned; Android uses the preserved development certificate. iOS simulator success does not supply production signing, native private Drive authorization or Keychain integration; no production IPA is published. Broad photographic accuracy is not certified by these tests. See [known limitations](../KNOWN_LIMITATIONS.md).
