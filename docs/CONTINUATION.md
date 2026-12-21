# Current handoff — authorized beta.2 release verification

## Authorization and target

The user's latest request authorizes verifying GitHub release/update behavior, writing proper release notes, building/storing the latest packages locally, then pushing source and publishing. Earlier local-only holds are superseded. Target **1.0.0-beta.2 / build1004 / beta** so beta.1 can detect a newer version. Do not republish or move the failed historical v1.0.0 tag. Do not install/uninstall over the user's desktop application for verification.

GitHub authentication was renewed as vasanth-8 using the OS keyring with repo/workflow scopes. origin is https://github.com/vasanth-8/album-selector and visibility was confirmed public. Do not print tokens. Normal Git may need the previously verified per-command HTTP1.1/16MiB upload-buffer workaround. No beta.2 source push/tag/release has happened at the time of this preparation; verify actual state instead of assuming publication.

## Credential cleanup completed

All11 previously identified desktop CI package artifacts containing the old bundled Desktop configuration were deleted through the API and each returned404 afterward. IDs/results are in ignored artifacts/BETA2_OLD_ARTIFACT_CLEANUP.json. This removes those downloads; it cannot revoke earlier downloaded copies. The encrypted GOOGLE_DESKTOP_OAUTH_JSON repository secret remains unused by the current workflow. Persistent Android signing secrets remain configured with expected public SHA-2567e5c2eb1c9742e4d7f007e4fddb715519bf1b282bd02c1cd9cc24f1415893ccb. Never rotate/generate a replacement Android key to conceal a signing failure.

Supplied Desktop/Android/iOS JSON/plist files remain outside source/packages. Windows developer config uses current-user DPAPI; token/native-platform limits are in GOOGLE_OAUTH_SETUP.md. Shared build guards apply to all product hosts/libraries, including resource aliases;20 archive cases and77 guard fixtures passed. Public native client identifiers/callback schemes cannot be confidential. iOS client metadata is validated, but native private Drive authorization/Keychain and Mac/device validation remain incomplete.

## Update verification and implementation

The new beta defaults to prerelease checks on fresh installs; explicit saved preferences remain respected. Beta.1 users must enable Include prereleases to detect beta.2. Startup and manual checks use the same release service; a new injectable-HTTP startup path permits tests of opt-out and saved-channel behavior. Downloads verify size/SHA-256; Windows rechecks before explicit installation and serializes verification against checking/downloading. Automatic checking does not mean unattended installation.

Focused updater tests passed (22 before adding a positive button/download UI test). Full384 tests passed before final formatting/build validation. New tests cover beta.1→beta.2 detection, excluding betas without opt-in, disabled startup making no request, channel preferences/opt-out persistence and real button-driven verified downloads on Windows without launching a fixture installer. Existing corruption, tamper, partial cleanup, version ordering, offline UI and project-transfer regressions remain included.

Use version-specific docs/releases/1.0.0-beta.2.md for the public release body; New-ReleaseManifest.ps1 selects it instead of publishing the whole historical changelog. Package manifests record source commit/dirty state and canonical slash-separated checksum paths.

## Required remaining sequence

1. Finish privacy/format/full checks and factual docs; commit all intended accumulated edits/new files without losing earlier work.
2. Build/store Windows installer/portable and Android universal locally from that committed source before pushing. Keep beta.1 and0.4.35 baseline. Do not use the full local Windows release action because its installer test replaces the installed app; CI can perform that on its isolated runner.
3. Push the tested source, run the full non-publishing package preflight, watch all platform jobs and fix actual failures. The previous build1002 preflight50393160564 passed all platforms, but is not proof for this commit. Download verified preflight packages locally.
4. Only after green preflight, push a new exact v1.0.0-beta.2 tag. The mandatory workflow builds/signs, stages a draft, verifies assets and publishes as a prerelease (not Latest stable). Do not weaken mandatory tests or rewrite public tags.
5. Verify the real public release, manifest/assets/hashes/signatures; test detection from actual beta.1/0.4.35 libraries, current-version no-update behavior, disabled beta channel, verified downloads and native Android retained-state upgrade where available. Do not claim a user-desktop installer upgrade, physical second PC or iOS production distribution unless actually tested.
6. Store final public packages locally and update evidence with actual commit/run/release URLs. No source push or queued workflow alone is a published update.

Current local beta.1 packages and retained upgrade baseline are under ignored release/. Cleanup removed98 obsolete/generated targets (28.286GiB logical) and preserved source, SDK/emulator userdata, credentials and keys. Temporary source verification and benchmark databases now self-clean; preserve that behavior.
