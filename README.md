# Album Selector

<img src="assets/album-selector.png" width="84" alt="Album Selector logo" />

Album Selector is a local-first application for reviewing photographs, choosing album selections, organising them into categories, and exporting filenames or copies of the originals. The preserved desktop app now shares Core/Services with an Avalonia phone/tablet workspace and Android/iOS entry points.

Built with **C#, .NET 10, Avalonia UI, SQLite, SkiaSharp, and local ONNX inference**. Original photographs are never edited or deleted.

**Status: development build 0.4.13.** The complete production specification remains in progress. Android packages are built locally; iOS requires Mac/Xcode and native validation. See [platform fix status](docs/PLATFORM_FIX_STATUS.md), [platform compatibility](docs/PLATFORM_COMPATIBILITY.md), [implementation status](IMPLEMENTATION_STATUS.md) and [known limitations](KNOWN_LIMITATIONS.md).

## Mobile and downloads

No public GitHub repository or Releases URL has been configured. The Windows folder-selection patch is in `release/v0.4.13/`; the current Android package remains in `release/v0.4.12/`. Generated assets are excluded from Git.

| Platform | Availability |
|---|---|
| Windows x64 | Unsigned development Setup EXE and portable ZIP |
| Windows ARM64 | Cross-built unsigned setup/portable packages; native ARM64 validation pending |
| macOS Apple Silicon / Intel | Native DMG scripts and CI; native validation pending |
| Linux x64 / ARM64 | tar/DEB scripts and optional AppImage/RPM tools; native validation pending |
| Android ARM64 | Included in the universal APK for Android 12+ |
| Android universal | ARM64 + x64 development APK; emulator evidence recorded separately |
| Android AAB | Unsigned store-input artifact; not directly installable |
| iPhone / iPad | Mac/Xcode, complete native adapters and Apple signing required; no installable IPA |

Mobile includes Drive links, native Android Google authorization, virtualized thumbnails, private file/folder imports, autosaved reviews, bulk selection/undo, filters/sorting, four analysis modes, inline recommendation/duplicate badges, shared preview zoom/pan/filmstrips, comparison, weights, themes, filename exports, original ZIP exports and review snapshots. Android OAuth requires package/certificate registration; live sign-in validation is pending. iOS authorization, native sharing, full Photos/Files edge cases and automatic sync remain incomplete. See [Google setup](docs/GOOGLE_OAUTH_SETUP.md).

```powershell
./setup_android.ps1 -JavaSdkDirectory 'C:\path\to\jdk-21'
./build_android.ps1 -Configuration Release -Architecture arm64
./build_android.ps1 -Configuration Release -Architecture universal
```

Android Studio is optional. iOS requires a Mac: `bash setup_ios.sh`, then `bash build_ios.sh`. [Mobile builds](docs/MOBILE_BUILD_GUIDE.md) · [cross-platform guide](docs/CROSS_PLATFORM_BUILD_GUIDE.md) · [signing](docs/SIGNING_GUIDE.md).

`version.json` is authoritative. `set_version.ps1` generates checked platform metadata and requires increasing build numbers. `publish_github.ps1 -DryRun` inspects a configured destination; pushes require authorization and releases default to drafts. [GitHub setup](docs/GITHUB_SETUP.md) · [draft releases](docs/GITHUB_RELEASE_GUIDE.md) · [release history](CHANGELOG.md).

## Actual UI renders

These are actual compiled Avalonia renders from automated tests, separate from emulator/device evidence. Best Shot uses licensed test fixtures.

![Best Shot comparison](docs/images/best-shot.png)
![Mobile light theme](docs/images/mobile-light.png)
![Mobile dark theme](docs/images/mobile-dark.png)

Actual Android API 36 emulator capture, using licensed cat and portrait fixtures:

![Android emulator](docs/images/android-emulator.png)

## Features

- Import multiple local folders and browse nested folders.
- Review photographs in a virtualised gallery with cached thumbnails and a large zoomable preview.
- Keep selections, favourites, rejection flags, ratings, categories, and tags in SQLite projects with autosave.
- Search, filter, sort filenames naturally, and undo or redo review changes.
- Back up projects and reconnect moved source folders by relative path.
- Find exact duplicates with SHA-256 content hashes.
- Export selected filenames as CSV, TXT, JSON, XLSX, or PDF, including category worksheets and local PDF contact sheets.
- Plan selected-original exports before copying, resolve conflicts in one batch dialog, apply per-photo overrides, and export verified copies with an accurate manifest. [Batch conflict guide](docs/BATCH_COPY_CONFLICTS.md).
- Analyse human, non-human, mixed and standalone photographs with four Best Shot modes, configurable weights, explanations, ranked groups, side-by-side review and persistent manual recommendations.

JPEG, PNG, WebP, and all eight EXIF orientation cases have synthetic test coverage. Other scanned extensions do not imply verified decoder support. Best Shot has actual CPU/DirectML checks and a small licensed photographic regression set; broad accuracy, complete Google Drive integration, NPU coverage and native macOS/Linux validation remain unfinished. See the [Best Shot guide](docs/BEST_SHOT_FINDER.md).

## Install on Windows

For a generated release, run:

```text
release/AlbumSelector-Windows-x64-Setup.exe
```

Launch **Album Selector** from the Start menu. The installer includes the .NET runtime; end users do not need an SDK or development tools. Alternatively, extract the complete `release/AlbumSelector-Windows-x64-Portable.zip` and run `AlbumSelector.exe` inside it.

Local photo review works without a Google account or internet connection. This development installer is unsigned. Read the [installation guide](docs/INSTALLATION.md) for validation and distribution limitations.

## Run from source

### Prerequisites

- .NET SDK **10.0.405**, selected by `global.json` with `latestPatch` roll-forward.
- Internet access for the initial NuGet and checksum-verified model downloads.
- Inno Setup for building the Windows installer.

Desktop builds need no optional .NET workload, Python, Node.js, Electron, or embedded browser. Mobile hosts require their platform workloads and SDKs. Desktop setup checks existing tools and does not install system software.

From the project root on Windows:

```powershell
.\setup.bat
.\run.bat
```

The BAT entry points can also be double-clicked. Equivalent `.ps1` scripts accept build parameters; see the [build guide](docs/BUILD_GUIDE.md).

For macOS/Linux development:

```bash
bash setup.sh
bash run.sh
```

Native macOS/Linux packaging recipes are prepared but have not been validated on their target platforms.

## Build and test commands

Run these commands from the repository root:

| Windows entry point | Purpose |
|---|---|
| `setup.bat` | Validate the SDK, restore locked dependencies, prepare icons, and verify models |
| `run.bat` | Launch the application from source |
| `test.bat` | Run automated tests and whitespace checks; generate an HTML report |
| `build.bat` | Publish a self-contained Windows x64 application |
| `build_installer.bat` | Compile the single-file installer from published output |
| `release.bat` | Run the local release pipeline, installation checks, archives, and checksums |
| `verify_release.bat` | Verify required release files, archive streams, and SHA-256 checksums |
| `download_models.bat` | Download and verify the pinned local models |
| `benchmark.bat` | Measure synthetic database import, reopen, search, and sorting |
| `clean.bat` | Remove generated project `bin` and `obj` directories |

Published application files are under `artifacts/publish/win-x64/`. Release packages and documentation are under `release/`. These generated directories are excluded from source control.

The regression suite covers desktop workflows, content analysis, SQLite migration, overrides, comparison, bounded mobile stream imports, permission failures, snapshot conflicts, resource policy, optional update checks and mobile layouts. Generated reports identify exact run counts and packaged artifacts. Prior 0.2 validation passed 123 tests in DirectML and CPU configurations. These checks do not establish clean-machine compatibility, live Google authentication, physical mobile-device coverage or statistical AI accuracy.

## Basic workflow

1. Create a project or add a local photograph folder.
2. Click a thumbnail to inspect it, or double-click for a larger preview.
3. Check **Keep**, or press **Space**, to select a photograph. Use arrow keys to navigate.
4. Assign categories, ratings, and tags as needed. Wait for **Saved** before disconnecting a project drive.
5. Choose **Export selection**, review category mappings, and export a filename list or copies of the originals.

Original copies retain their encoded contents and embedded metadata. Existing destination files receive unique suffixes; filename-list exports require a new output filename. See the [export format guide](docs/EXPORT_FORMATS.md) for supported behaviour.

## Project structure

```text
src/AlbumSelector.Core/       Photo domain, contracts, categories, natural sorting
src/AlbumSelector.Services/   Storage, imaging, exports, Drive, analysis, hardware
src/AlbumSelector.App/        Avalonia desktop interface and view models
src/AlbumSelector.Mobile/     Shared phone/tablet MVVM and Avalonia views
src/AlbumSelector.Android/    Native Android host
src/AlbumSelector.iOS/        Native iPhone/iPad host (Mac validation required)
tests/AlbumSelector.Tests/    Unit, integration, and headless UI tests
tools/AlbumSelector.Tools/   Assets, models, licence notices, benchmarks
models/                     Model manifest, downloaded weights, licences
scripts/                    Windows and Unix build automation
packaging/                  Windows, macOS, and Linux packaging definitions
docs/                       User and developer documentation
.github/workflows/          Prepared cross-platform CI workflow
```

## Privacy and optional Google Drive

Photo analysis runs locally. There is no mandatory account, subscription, paid AI API, or analytics service. Project files contain review data and source references, not OAuth tokens. Windows token persistence uses per-user DPAPI; other platforms currently use session-only authentication.

Google Drive is optional. **Open Drive link** accepts photograph or folder links, tries public access when an app API key is available and falls back to Google sign-in when required. Without a public API key it uses OAuth directly. Google's downloaded Desktop OAuth JSON is supported in the local app-data folder or beside the executable. The optional Connection settings section manages public API keys. Drive tests use mock HTTP handlers, including authentication fallback, project reopen and original-byte export; live Google validation is pending. See the [Drive setup guide](docs/GOOGLE_OAUTH_SETUP.md) and [privacy documentation](docs/PRIVACY.md).

## Documentation and licences

- [User guide and keyboard shortcuts](docs/USER_GUIDE.md)
- [Build guide, architecture, and database schema](docs/BUILD_GUIDE.md)
- [Hardware and inference](docs/HARDWARE_ACCELERATION_GUIDE.md)
- [Best Shot modes, quality scoring, comparison and verification](docs/BEST_SHOT_FINDER.md)
- [Model provenance and limitations](docs/MODELS.md)
- [Dependency decisions](docs/DEPENDENCIES.md)
- [Third-party licence notices](docs/THIRD_PARTY_LICENSES.txt)
- [Troubleshooting](docs/TROUBLESHOOTING.md)
- [Release notes](docs/RELEASE_NOTES.md)
- [Development checklist](DEVELOPMENT_CHECKLIST.md)
- [Continuation guide](docs/CONTINUATION.md)

The original application code has no public open-source licence selected; see [LICENSE](LICENSE). Dependencies and model weights retain their respective licences. Commercial distribution also requires review of the installed Inno compiler's licence configuration. CI definitions are prepared locally; no public source or release upload has been performed.

Desktop 0.4.1 fixes sidebar/footer overflow and provides built-in Help & shortcuts, including a readable Google Drive setup explanation. End users do not need a Markdown reader. Google Drive sign-in still needs configuration supplied by the app provider.

Desktop 0.4.2 fixes Keep flicker and adds a readable large-preview toolbar, synchronized Keep checkbox and virtualized bottom filmstrip. Photo selection goal is guidance only. See [preview verification](docs/PREVIEW_REVIEW_VERIFICATION.md).

Desktop 0.4.3 adds an individual blue Viewing marker and keeps the current photo in view. Settings is labelled plainly, shows the app version, and keeps technical details collapsed. See [current-photo verification](docs/CURRENT_PHOTO_VERIFICATION.md).

Desktop 0.4.11 consolidates sidebar navigation, folders and categories under one scrollbar while keeping Settings and Help fixed. Folder items remain virtualized.


The 0.4.11 patch supplies Windows x64 and a development-signed universal Android APK. Shared export controls and native Android export/restart/CPU analysis were verified. It does not establish full platform parity; see [platform fix status](docs/PLATFORM_FIX_STATUS.md) and [verification](docs/EXPORT_PARITY_VERIFICATION.md).
