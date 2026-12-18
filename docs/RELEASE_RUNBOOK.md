# Release and in-app update runbook

This is the ordered procedure for maintainers and AI tools. Read [AGENTS.md](../AGENTS.md), [continuation](CONTINUATION.md), [known limitations](../KNOWN_LIMITATIONS.md) and the working tree first. Never discard earlier user changes, delete old builds, commit credentials, overwrite a published tag, or install over the user's desktop app to test an installer.

## Current destination and first publication

Public repository: **vasanth-8/album-selector**. It is not sufficient to push code: the tag workflow must complete and publish assets. The repository has been created; package updates remain unavailable until its corrected release workflow succeeds and publishes the manifest/assets. `update-source.json` is embedded into shared Services for all native hosts. It must equal the actual GitHub repository. Public releases are intentional: app users need no GitHub login or embedded token.

The requested first release is **1.0.0**, corrected build **1002**, channel **stable**. This version label does not certify unfinished platform features. Read the compatibility/limitations reports before distribution.

## One-time GitHub setup

1. Install Git and GitHub CLI; authenticate as the repository owner with `gh auth login --hostname github.com --git-protocol https --web`. Never place a personal access token in code, screenshots, logs or chat.
2. Create an **empty public** repository named `album-selector` under `vasanth-8`. Do not initialise a second unrelated README/history. Example: `gh repo create vasanth-8/album-selector --public --source . --remote origin`. This command changes GitHub; use it only after the user authorizes public visibility.
3. Enable GitHub Actions. Default workflow permissions can remain read-only; the aggregate release job explicitly requests `contents: write`. Use a protected release environment if the owner wants manual publication approval; otherwise a pushed matching tag authorizes automatic publication after all jobs pass.
4. Configure the persistent Android signing secrets and variable below before pushing the release tag. Do not rely on hosted runners' random debug keys. All mandatory jobs must succeed before any release is published.
5. Configure distributor OAuth clients separately. Desktop credentials are not an Android client registration. Credentials and signing material are excluded by `.gitignore` and source-archive filters; workflows do not magically inherit files from a developer laptop. Optional repository secrets `GOOGLE_DESKTOP_OAUTH_JSON` and `GOOGLE_DRIVE_PUBLIC_JSON` are injected only into the ignored distributor configuration files for desktop binaries. Never use these secrets for user access/refresh tokens. Without distributor OAuth configuration, private Drive sign-in in CI-produced packages is not guaranteed. See [Google setup](GOOGLE_OAUTH_SETUP.md).

## Android update identity

The application ID stays `com.albumselector.app`; version codes must increase. Android only upgrades an installed APK signed by the same certificate. The previous locally distributed development APK used SHA-256 certificate fingerprint `7e5c2eb1c9742e4d7f007e4fddb715519bf1b282bd02c1cd9cc24f1415893ccb` (a public fingerprint, not a key).

To upgrade those installations in place, use that exact existing key through GitHub secrets. A new production key cannot upgrade them directly. Do not tell users to uninstall without backing up their projects/private imported originals. Decide the signing identity before the first public release and keep an encrypted offline backup.

Repository secrets:

- `ANDROID_KEYSTORE_BASE64`: base64 bytes of the chosen persistent keystore, set through GitHub's secret UI or a local pipe to `gh secret set`; never print or commit the bytes.
- `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`.

Repository variable: `ANDROID_SIGNER_SHA256`, lowercase hexadecimal fingerprint of that key's certificate. The workflow verifies every APK signature report against it and fails on a mismatch. `-signed` filenames mean signing was explicitly configured; they do not establish Play Store acceptance or a trusted code-signing authority. iOS uses App Store/TestFlight; it does not install GitHub IPAs from the updater.

## Exact tags and the initial failed attempt

The first pushed tag `v1.0.0` at fe13163 failed pre-publication CI. It remains immutable evidence. Corrected 1.0.0 uses a new plain `1.0.0` tag; the app/legacy update parser accepts both forms. Future releases normally use `vVERSION`. The workflow accepts only an exact `vVERSION` or `VERSION` tag matching version.json, and publishes that actual tag. Manual publishing must target the matching tag, not an unrelated branch. Manual dispatch defaults to a non-publishing package preflight and can target main. Never move an existing public tag to hide a failed run.

## Ordered release steps

1. Inspect `git status --short`, preserve all intended source changes and inspect the diff. Run `./scripts/release/Test-RepositoryReadiness.ps1`. Review screenshots and fixture licences. No real user photos, databases, tokens or keys belong in Git.
2. Set the version with `./set_version.ps1 -Version 1.0.0 -BuildNumber 1002 -Channel stable`. Future releases must use a higher build number, for example 1.0.1/build1003. Do not hand-edit `Version.props`.
3. Update current release notes, product guide and handoff. Keep verification dates/builds explicit; historical screenshots/reports do not verify the new binary.
4. Restore/setup dependencies and models. Run focused tests, `dotnet format whitespace AlbumSelector.sln --no-restore`, `./test.ps1`, and affected native-host builds. Run Android and Windows restores/builds sequentially in one checkout. Validate platform packages/versions/signatures and native behavior separately. See [build guide](BUILD_GUIDE.md).
5. Review and commit the intended source/doc files explicitly. Do not use a force push or blindly stage ignored artifacts. Include new untracked implementation files and `update-source.json`; an old commit alone will omit the accumulated local fixes.
6. Push the source branch, then create and push the corrected annotated tag: `git tag -a 1.0.0 -m "Album Selector 1.0.0"`, `git push origin main`, `git push origin 1.0.0`. Only do this after the user authorizes publication. If the tag already exists, stop and inspect; never move a public release tag to different code.
7. The **Build and publish tagged release** workflow validates version/tag/repository, runs shared tests, builds the desktop platform matrix and consistently signed Android packages, and runs the iOS simulator job. A failed mandatory job blocks publication. CI runner/build errors must be fixed rather than weakening the tests.
8. Aggregate only exact-version packages; generate `release-manifest.json`, `SHA256SUMS.txt`, and package inventory. Create a draft, upload all files, confirm the asset names exist, then publish. Stable channel goes to Latest; other channels are prereleases. A plain source push does not publish a release. A draft is invisible to the normal update feed.
9. Watch the run with `gh run list --workflow release.yml` and `gh run watch RUN_ID`. Verify `gh release view 1.0.0 --json isDraft,isPrerelease,assets,url`, the public GitHub release URL, manifest version/channel/architecture, exact hashes and signatures. Check a real previous installation against the published feed. A workflow YAML file or local build is not evidence that the remote release succeeded.
10. Record URLs, commit, run ID, package hashes and actual upgrade results in the handoff. Keep prior release files and tags. Never claim a pushed/published/installed update before verifying it.

## Installed-app upgrade behavior

Older 0.4.x builds have **Settings → optional GitHub repository → Check for updates manually**. Configure `vasanth-8/album-selector`; after 1.0.0 is public with its manifest, they can detect it and open the release downloads. Those binaries cannot acquire the new downloader/startup check remotely: the first upgrade must run the downloaded 1.0.0 installer. Keep Inno Setup AppId and installation paths unchanged so it upgrades the existing desktop app. Project/settings data lives outside the installation directory.

From 1.0.0, startup checks are enabled and configurable in **App updates**. A newer compatible release exposes an update button; offline failures do not block reviewing photos. Manual checking also works in Settings. Packages download on request, stream with bounded buffers and verify SHA-256 plus size. The Windows Install button rechecks the file and opens the normal installer; no silent installation or forced application exit occurs. On Android and other platforms, save the verified package and use the operating system installer. Portable users should use the portable asset from release notes. Android signing rules above still apply. iOS updates use its native distribution channels.

A 1.0.0 installation correctly reports no newer release when the newest public version is 1.0.0. Use a later version (or a controlled mocked feed in tests) to verify the upgrade prompt; do not republish 1.0.0 with different bytes or inflate the version temporarily.

## Failure recovery

Missing repository/404: create the correct public destination and confirm the embedded setting. No update: ensure the release is published, stable/non-prerelease, newer, and contains a matching manifest/package. Hash mismatch: discard the partial download and investigate the assets; never bypass verification. CI signing failure: configure the correct key, do not generate a replacement automatically. Partial draft upload: review/repair the draft without changing a published tag; complete publication deliberately. A bad published release should be followed by a higher version with a fix, retaining truthful history.

References: [GitHub releases](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository), [release API](https://docs.github.com/en/rest/releases/releases), [release CLI](https://cli.github.com/manual/gh_release_create).

If a normal first source push fails during a chunked HTTP upload despite verified CLI access, try a per-command upload buffer (`git -c http.version=HTTP/1.1 -c http.postBuffer=16777216 push ...`). Do not expose tokens in custom headers/URLs or disable TLS verification.

When deliberately refreshing runtime-specific lock graphs, pass `-p:RuntimeIdentifier=RID` explicitly. A restore using only `-r` can set the plural RuntimeIdentifiers early and overwrite a neutral lock path selected before the singular property exists. Refresh neutral CPU/DirectML graphs last and verify locked restore; do not delete/reuse the wrong variant to hide NU1004.

CI recovery references: [ONNX 1.24.1 Linux packaging defect](https://github.com/microsoft/onnxruntime/issues/27263), [retired macOS 14 runner](https://github.blog/changelog/2026-10-01-github-actions-macos-14-runner-image-retirement/). The initial 1.24.3 change was superseded by the native compatibility pins below.

Before creating a new immutable tag, run the full package preflight: `gh workflow run release.yml --ref main -f version=1.0.0 -F publish=false`. It runs the same mandatory platform jobs and produces a one-day validated package artifact, with no GitHub Release created. Fix any failures on main first. Then create the exact version tag; the normal tag event publishes only after its own checks succeed. Superseded branch test/mobile runs are cancelled automatically to avoid wasting runner capacity.

Later native preflight also required ONNX CPU 1.23.2 and Windows DirectML 1.24.3 (the1.24 series omits Intel macOS natives), SkiaSharp3.119.4 (Linux ARM64 linkage), and iOS workload set10.0.401 for Xcode26.6. Do not disable Xcode validation or patch/preload arbitrary system libraries to hide these problems. Existing export safety tests remain enabled; only verified macOS OS-owned root aliases are canonicalised, and user symlinks/source overwrites remain blocked.
