# Release and in-app update runbook

## Completed authorization — beta.2 publication

Beta.2 has been published; see [executed verification](RELEASE_BETA2_VERIFICATION.md). The user authorized local builds/storage, then source push and beta publication after release/update verification. This completed authorization does not authorize arbitrary future releases. Prior local-only holds are superseded. Target1.0.0-beta.2/build1004/beta. Build and check Windows/Android locally before pushing; use the mandatory non-publishing preflight for all native platforms before creating the immutable beta tag. Keep the existing failed v1.0.0 tag unchanged.

GitHub login is renewed and the11 earlier credential-bearing desktop package artifacts were deleted/verified404. Credentials remain excluded from all new source/packages. See [handoff](CONTINUATION.md) for actual progress and [version notes](releases/1.0.0-beta.2.md) for the public release body.
## Local preparation order

1. Inspect `git status --short`, read the handoff/feature guides and preserve existing changes and older packages. Never uninstall the user's desktop application for verification.
2. Maintain version.json as the authority. `./set_version.ps1 -Version 1.0.0-beta.2 -BuildNumber 1004 -Channel beta` generates Version.props. A later changed version requires a higher build number. Do not relabel an older binary as the beta.
3. Keep credentials out of source and packages. Run `./scripts/release/Test-RepositoryReadiness.ps1` and `./scripts/release/Test-ReleaseArchive.Tests.ps1`. Desktop publish must reject supplied JSON, client ciphertext and token files. Do not restore CI credential injection. The current workflow does not consume existing encrypted Google configuration secrets.
4. For the developer Windows account, privately provision the original Desktop OAuth JSON with `./scripts/Protect-GoogleConfiguration.ps1 -InputPath '<private Desktop JSON path>'`. It writes account-bound DPAPI ciphertext, preserves the original and removes only an identical app-data JSON copy. Never package or transfer the resulting file. Other-platform provisioning is pending. See [Google configuration](GOOGLE_OAUTH_SETUP.md).
5. Run focused behavior tests, whitespace formatting and `./test.ps1`. Run Android and desktop restores/builds sequentially. Compile affected native hosts when available; remote preflight is authorized after local package verification.
6. Build Windows publish/installer/portable and the Android universal APK into a new versioned local beta folder. Preserve older outputs. Do not run the full Windows release command against the user's installed app: its hosted-runner installer test installs/uninstalls. Isolated packaged startup is sufficient before the user manually tests installation.
7. Check actual binary versions, APK version code/signature and final checksums. Scan final source/binary ZIPs and APK entries for credential files; inspect supplied client values only in memory if checking for accidental inclusion, never log them. Include a truthful manifest recording dirty source when local edits are uncommitted.
8. Update product documentation, platform evidence and [manual checklist](BETA_TESTING.md). Shared/headless tests and old CI reports do not establish physical-device parity or live Google sign-in. Deliver local file paths and proceed within the current explicit push/publication authorization once verification passes.

## Google Testing and native-client confidentiality

The developer's OAuth consent screen remains in Testing: only added Google Cloud test users may authorize Drive scopes, and the account must have permission to the requested photographs. These authorizations/refresh tokens expire after seven days. It is not a restriction to this particular computer. Android needs the matching package/certificate registration; a Desktop JSON is not an Android registration. Other-device/platform configuration will be supplied later; do not promise sign-in merely because a package compiles.

Windows DPAPI protects files at rest; it cannot make a native client secret inaccessible to the device owner or other processes running as the same account. Truly keeping a confidential credential off devices requires a separately designed server-side flow. Do not claim that embedding or obfuscation provides that protection. No such backend exists in this repository.

## Android upgrade identity

Keep application ID `com.albumselector.app` and increase version code. Existing development APK certificate SHA-256 is `7e5c2eb1c9742e4d7f007e4fddb715519bf1b282bd02c1cd9cc24f1415893ccb`. This public fingerprint is not a key. The persistent existing development key is required to upgrade those APKs; a replacement key cannot silently upgrade them. Preserve the owner's encrypted backup, never print key material and never tell users to uninstall private imported originals without backup.

For future authorized CI, configure ANDROID_KEYSTORE_BASE64, ANDROID_KEYSTORE_PASSWORD, ANDROID_KEY_ALIAS, ANDROID_KEY_PASSWORD and variable ANDROID_SIGNER_SHA256. They were configured previously; do not regenerate a key to conceal verification failures. A development certificate does not establish Play Store approval. Windows binaries remain unsigned; no Apple notarization/store approval is claimed.

## Authorized push/publication sequence

1. Recheck authorization, all changes, package evidence and intended visibility. Authenticate the owner with the normal GitHub CLI flow if needed; never expose tokens. Authentication was renewed for this authorized release task.
2. Confirm `update-source.json` matches `vasanth-8/album-selector`, review credentials/hygiene and commit all intended tracked and new source/docs. Do not force-push or discard user changes.
3. Push the approved source and run the non-publishing full package preflight (`gh workflow run release.yml --ref main -f version=1.0.0-beta.2 -F publish=false`). Fix mandatory failures without weakening tests. Watch the new commit's actual CI; older successful runs do not establish its result.
4. Once the approved source/preflight is green, create a new exact annotated beta tag `v1.0.0-beta.2` and push it only within the user's new authorization. Never move an existing public tag. The tag must match version.json; a source push alone does not publish updates.
5. The tag workflow runs all mandatory platform jobs, preserves Android identity, generates exact-version packages/manifest/checksums, uploads a draft and publishes only after asset verification. **Beta channel must publish as a prerelease, not Latest stable.** Stable clients exclude prereleases by default; testers enable Include beta releases when an approved beta feed actually exists.
6. Watch the workflow through publication. Verify public assets, manifest versions/architectures/source commit, hashes and signatures. Check the real old updater/feed and a retained-state Android upgrade separately. Never claim that queued CI or a draft is a published update.
7. Record the actual URLs/results in the handoff. Retain prior tags/builds. Future stable1.0.0 requires another deliberate version/build change and appropriate authorization.

## Installed-app update behavior

Old0.4.x only has manual GitHub metadata/release-page checks. It needs one manual installer upgrade to gain the new startup checker/downloader. Keep the Inno AppId/install paths unchanged. Project/settings data is outside the installation directory.

The1.0 implementation checks GitHub on startup unless disabled, offers newer compatible releases, downloads with bounded streaming and validates size/SHA-256. Windows installation is explicit and rechecks bytes. Android/non-Windows hosts save a verified package for OS installation. iOS uses Store/TestFlight distribution. Verify the public prerelease only after actual publication. Beta.1 users need Include prereleases enabled; fresh beta.2 profiles default to the beta feed while saved opt-outs remain respected.

## Build/runtime notes

Pass `-p:RuntimeIdentifier=RID` explicitly when refreshing runtime lock graphs; restore's `-r` can set plural RuntimeIdentifiers too early. Preserve CPU and DirectML lock variants. ONNX CPU1.23.2 retains Intel macOS natives, Windows DirectML1.24.3 is independently selected, SkiaSharp3.119.4 fixes Linux ARM64 linkage, and iOS workload restore10.0.401 matches Xcode26.6. Do not disable native validation or preload arbitrary libraries to conceal failures.

If an approved ordinary Git push fails on chunked HTTP transport, the earlier safe per-command workaround was `git -c http.version=HTTP/1.1 -c http.postBuffer=16777216 push ...`. Never expose credentials in custom headers/URLs or disable TLS verification. Use this transport workaround only within the user's authorized destination/scope.
