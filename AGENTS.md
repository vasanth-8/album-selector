# Working on Album Selector

**Current release authorization (2026-12-21): the user authorized verifying GitHub updates/releases, building and storing the latest packages locally, then pushing source and publishing the beta. Completed: 1.0.0-beta.2/build 1004 is published; see docs/RELEASE_BETA2_VERIFICATION.md. Future releases need new authorization; do not rewrite existing public tags or overwrite the user's installed app for testing. Never bundle supplied Google plist/JSON or protected client/token files. Public native OAuth identifiers are inspectable. Prior local-only publication holds are superseded by this authorization.**

These instructions apply to the whole repository. Read this file before changing code. The user's current instructions take precedence. Tools that do not discover `AGENTS.md` automatically should read it explicitly.

## Start here

1. Inspect `git status --short` and preserve existing edits, including untracked files. Do not assume the working tree has been committed or reset unrelated work.
2. Read [README.md](README.md) and [docs/CONTINUATION.md](docs/CONTINUATION.md) for the current handoff.
3. Consult [docs/PLATFORM_FIX_STATUS.md](docs/PLATFORM_FIX_STATUS.md), [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md) and [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md). Historical release notes and old reports describe their recorded build, not necessarily the current implementation.
4. Read the relevant feature guide and existing tests before editing. Verify behavior in code; do not implement a request only by changing documentation or adding disconnected controls.

## Architecture

| Location | Responsibility |
|---|---|
| `src/AlbumSelector.Core` | Observable photo/domain models, label normalization, category mapping and source/store contracts |
| `src/AlbumSelector.Services` | SQLite, local/Drive imports, image caches, analysis, export planning/execution and review snapshots |
| `src/AlbumSelector.ExportUI` | Shared category, rating, favourite, tag and export controls |
| `src/AlbumSelector.App` | Desktop Avalonia UI; `MainViewModel`, `PhotoTile`, `ViewerWindow` and folder sidebar |
| `src/AlbumSelector.Mobile` | Shared phone/tablet UI and `MobileWorkspace` |
| `src/AlbumSelector.Android`, `src/AlbumSelector.iOS` | Native hosts and platform adapters |
| `tests/AlbumSelector.Tests` | xUnit and Avalonia headless interaction/integration tests |
| `tools/AlbumSelector.Tools`, `scripts`, `packaging` | Models/assets, benchmarks, builds and distribution |

Keep domain and service behavior shared. When a feature changes, inspect both desktop and mobile callers; platform storage/authentication capabilities still differ. A shared implementation does not prove native platform parity.

## Behavior to preserve

- Original photographs are read-only inputs. Folder removal excludes photographs from the project; it never deletes source files. Retain project/review identity and selections during rescans, overlapping imports and repeated Drive links.
- An unselected photograph remains available. Do not auto-reject unique photographs or images without detectable humans/faces. Best Shot scores use applicable metrics, redistribute weights and normalize to 100.
- Best choice markers belong on normal gallery thumbnails. Exact copies join the Best choice workflow; do not expose a separate Duplicate Finder, duplicate badge or duplicate-only filter. Analysis must not force a separate results section. Optional comparison remains available.
- Keep, favourite, current/viewing, rating and recommendation are separate states. Ordinary review changes must preserve rows, scroll position and existing bitmaps; do not clear/rebuild the gallery to toggle Keep.
- Categories and tags use the shared `PhotoLabels`/`PhotoTags` rules: Title Case persistence, case-insensitive matching, multiple deduplicated tags and stable tag colours. Preserve legacy review data even when old controls are no longer exposed.
- Preview loading shows a thumbnail first where available, then the requested original-derived preview. Preserve HD/standard settings, cursor-centered zoom, pan, navigation and filmstrip behavior. Keep decoding/cache/prefetch work bounded.
- Original exports use a confirmed conflict plan with reserved names, safe runtime handling and a truthful manifest. Never silently overwrite sources or destinations. Filename/contact-sheet replacement must honor the explicit Save-dialog replacement decision.
- UI fields must stay clear of scrollbars; icon hit areas and tooltips must remain usable in narrow layouts and light/dark themes. The desktop main window and popup windows use shared `ScreenAwareWindow` (or `Dialogs.Create`/`CopyConflictDialogs`) so DPI, taskbars and working-area limits are respected. Keep form content scrollable and complex image grids bounded when resizing. Normal main-window layouts retain independent virtualized gallery/sidebar scrolling. Very small logical work areas use a bounded scrollable workspace; never give the gallery an infinite measure. Use desktop positioning scale rather than rendering scale, and re-fit after monitor/work-area changes. Do not install persistent maximum-track limits for restored fitting. Coalesce move/DPI events and wait for native move/resize completion; use the origin monitor only at startup, then the actual monitor. Native checks must cover already-maximized transfers, movement correction counts and full work-area frames. See [window placement](docs/WINDOW_PLACEMENT.md).

## Build and verification

Run commands from the repository root. `global.json` pins the SDK; dependencies are centralized in `Directory.Packages.props`. Preserve CPU/DirectML and runtime-specific NuGet lock graphs.

```powershell
./setup.ps1                                  # First-time restore, assets and models
./test.ps1                                   # Full shared/desktop tests and whitespace verification
./build.ps1                                  # Self-contained Windows publish
./scripts/windows/Invoke-AlbumBuild.ps1 -Action smoke
./build_installer.ps1                        # Requires the completed publish and Inno Setup
./build_android.ps1 -Configuration Release -Architecture universal
./set_version.ps1 -Check
```

For focused work: `dotnet test tests/AlbumSelector.Tests -c Release --filter 'FullyQualifiedName~RelevantTests'`. Format with `dotnet format whitespace AlbumSelector.sln --no-restore` before the full check when needed. Use meaningful behavior tests for state, persistence, filesystem/export safety and actual pointer/touch actions; do not weaken assertions to conceal failures.

`AlbumSelector.sln` includes shared mobile code but not native mobile host validation. Android needs its workload, SDK and JDK 21; use `-AndroidSdkDirectory` and `-JavaSdkDirectory` when necessary. iOS needs Mac/Xcode. See [docs/BUILD_GUIDE.md](docs/BUILD_GUIDE.md), [docs/MOBILE_BUILD_GUIDE.md](docs/MOBILE_BUILD_GUIDE.md) and [docs/CROSS_PLATFORM_BUILD_GUIDE.md](docs/CROSS_PLATFORM_BUILD_GUIDE.md). macOS/Linux development uses `bash setup.sh` and `bash test.sh`.

For documentation-only changes, validate paths/links and factual claims; an application rebuild is unnecessary. For runtime changes, run focused tests, then the full required checks. Compile affected native hosts when the task requires packages. Distinguish headless UI tests, mocked APIs, startup smoke checks, emulator tests, physical-device tests and clean-machine installer tests in reports.

## Required release order

For release/update tasks read [docs/RELEASE_RUNBOOK.md](docs/RELEASE_RUNBOOK.md) and [docs/PRODUCT_GUIDE.md](docs/PRODUCT_GUIDE.md). Verify repository/auth/public visibility, preserve the persistent Android signing identity, run hygiene/tests/native checks, commit all intended source including new files, push source and matching authorized tag, watch CI, then verify published assets/manifest/checksums and an old-app upgrade. A source push or draft is not a published update; do not claim it is. `update-source.json` must match the actual repository. Old 0.4.x needs a manual bootstrap upgrade. Never rewrite an existing public tag or generate a replacement Android key to conceal signing failures.

## Versions, releases and credentials

- `version.json` is authoritative; generate `Version.props` with `set_version.ps1`. Increase the build number when changing release versions. Do not hand-edit generated version metadata.
- `artifacts/` and `release/` are generated, ignored local outputs, not guaranteed to exist in a fresh checkout. Do not cite an older report as verification of a new build. Verify binary/package versions, APK signatures and final checksums when distributing updated builds.
- Preserve older release files unless the user explicitly approves their deletion. Do not uninstall/replace the user's installed application merely to validate an installer. Do not publish releases or push changes without authorization.
- Never commit real photographs, project databases, OAuth credentials/tokens, signing keys or personal absolute paths. Use existing configuration and secure credential adapters. Do not print secrets in logs. Desktop OAuth credentials are not Android OAuth registration.
- Keep changes scoped and update the handoff, platform status and release notes when runtime behavior or verification changes. Record remaining limitations honestly; local models and synthetic tests do not establish broad photographic accuracy.

## Feature references

- [Best Shot Finder](docs/BEST_SHOT_FINDER.md), [models](docs/MODELS.md), [hardware](docs/HARDWARE_ACCELERATION_GUIDE.md)
- [Export formats](docs/EXPORT_FORMATS.md), [batch conflicts](docs/BATCH_COPY_CONFLICTS.md)
- [Google OAuth](docs/GOOGLE_OAUTH_SETUP.md), [signing](docs/SIGNING_GUIDE.md)
- [User guide](docs/USER_GUIDE.md), [contributing](CONTRIBUTING.md), [release checklist](docs/RELEASE_CHECKLIST.md)

No custom AI skill installation is required. Prefer these portable repository instructions and existing scripts; do not depend on another agent's local plugins, conversation history or machine-specific credentials.
