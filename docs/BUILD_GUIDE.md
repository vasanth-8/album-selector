# Build and developer guide

Mobile and multi-platform release entry points are documented in MOBILE_BUILD_GUIDE.md, ANDROID_SETUP.md, IOS_SETUP.md and CROSS_PLATFORM_BUILD_GUIDE.md. version.json is authoritative; run set_version.ps1 after changing it, and use -Check in CI. The desktop solution includes the shared mobile UI through tests but does not require native mobile workloads. Build native hosts separately. Release filenames are versioned during Stage-Release; legacy single-platform scripts retain their existing local output paths for compatibility.

Use .NET SDK 10.0.405. global.json uses latestPatch, allowing patches in feature band 10.0.4xx while preventing a move to .NET 11. Avalonia desktop needs no optional workload. No Python, Node, Docker, Electron or web engine is required. Windows builds default to DirectML/CPU; other native builds use CPU. -p:UseDirectML=false explicitly selects the CPU-only dependency graph. Windows neutral/runtime lock files use packages.directml[.win-x64].lock.json; CPU graph lock files retain the previous names. After dependency updates, deliberately regenerate/review both variants before locked release builds.

## Windows
From the repository root, double-click the BAT wrappers, or use Windows PowerShell 5.1:

```powershell
.\setup.ps1
.\run.ps1
.\test.ps1
.\build.ps1
.\build_installer.ps1
.\release.ps1
.\verify_release.ps1
.\benchmark.ps1
.\download_models.ps1
.\clean.ps1
```

If the current process policy blocks unsigned local scripts, the BAT wrappers pass a process-local ExecutionPolicy Bypass argument. They never change a global policy. Review scripts before running them. Inno Setup is detected on PATH and in standard per-user/machine installation folders. No installer is downloaded or installed by setup.

Parameters: -Configuration Debug|Release, -Runtime win-x64|win-arm64; version defaults to version.json (read the current value from `version.json`). Windows x64 is executed locally; Windows ARM64 packages are cross-built with architecture verification and require native execution testing. Source-level architecture is shared; other platforms require their own validation. build publishes self-contained, without trimming, AOT, ReadyToRun or single-executable bundling; reliability is prioritised until compatibility/performance is measured. The installer itself is one EXE.

Locked NuGet restore is used by setup and Windows publishing. Platform-neutral CPU packages.lock.json files, Windows packages.directml.lock.json files and runtime-specific lock files are separate so publishing cannot invalidate a clean source restore. To deliberately update dependencies, edit Directory.Packages.props, run dotnet restore --force-evaluate and dotnet restore src/AlbumSelector.App -p:RuntimeIdentifier=win-x64 --force-evaluate, review both lock graphs, run all tests and audit again. Use the explicit RuntimeIdentifier property for runtime restore; restore's -r option sets RuntimeIdentifiers instead. Other RIDs require generated/reviewed lock graphs before locked publishing. Use `set_version.ps1 -Version <version> -BuildNumber <increasing-number>` to update central metadata and generate `Version.props`; do not hand-edit generated values or introduce independent script version defaults. Sign public binaries with an owner certificate in a secured environment and regenerate checksums after signing.

The release pipeline stops on failure, runs setup/tests/benchmarks, publishes, performs startup smoke testing, builds Inno, makes allowlisted source/portable archives, writes reports and checksums, and verifies archive streams. A passing pipeline validates those engineering steps, not every feature acceptance criterion. See IMPLEMENTATION_STATUS.md.

The smoke step launches the generated GUI executable in a hidden startup window, waits up to 30 seconds for its --smoke-test exit, and checks its exit code. It does not automate photo review or prove visual correctness. Installer compilation is separate from a clean-machine installation test.

## macOS and Linux
Use bash setup.sh, bash test.sh, bash build.sh and bash package.sh. Shell wrappers call scripts/unix/album.sh. Native hosts select osx-arm64/osx-x64/linux-x64/linux-arm64. macOS packaging uses hdiutil; Linux builds a tar archive and DEB if dpkg-deb is available. These paths are prepared but have not been run on this Windows development host. AppImage/RPM, macOS ICNS, signing/notarisation, and ARM64 native compatibility validation remain pending. Unsigned macOS apps may be restricted by Gatekeeper; release distributors must sign/notarise instead of instructing users to disable platform security.

Linux needs fontconfig, freetype, X11/ICE/SM and supported graphics libraries. Wayland and X11 runtime compatibility has not been validated. The provisional DEB targets Ubuntu 24.04-like amd64 hosts. Earlier source is public and the recorded build1002 non-publishing cross-platform preflight passed. Current beta changes remain local pending manual approval; no public release has been published. See CONTINUATION.md for build-specific evidence.

## Architecture
Core: observable photo review domain, source/store contracts, category mapping and natural sorting. Services: SQLite persistence, local source scanning, bounded image decoding/cache, export writers, duplicate hashing, OAuth/Drive and CPU inference. App: Avalonia compiled XAML, MVVM state, virtualised rows, recycled thumbnail controls, review/preview/export dialogs. Tools: asset/model preparation and reproducible synthetic database benchmarks. Tests: xUnit v3 and Avalonia headless tests.

Project schema version 3 has sources, photos and excluded_folders tables. Version-1 projects migrate transactionally by adding analysis JSON/manual recommendations, followed by the folder-exclusion migration to version 3. Category/tag normalization also runs when projects open. Photos retain source-relative identity and review fields; unique(source_id, relative_path) preserves selections during rescans. Indexes cover selected/order, source/path and category. WAL + synchronous FULL protect commits. Backups use SQLite's online backup API. Future schema versions are rejected instead of downgraded. Versions newer than schema 3 are rejected.

Cancelled operations do not modify original photographs. Directory enumeration skips reparse points and inaccessible/system entries. Cache keys include source/photo identity, size, modified time and thumbnail size. There is a fixed 1 GiB disk-cache budget and limited decoder workers. Full project records are currently held in memory; SQL paging, indexed interactive search and broader performance tuning remain future work.

Tests generate their own temporary images. artifacts/sample-photos contains synthetic geometry for development only and is excluded from release archives. Do not add private photos or real OAuth credentials to this repository.

## Disposable verification data

`Verify-SourceArchive.ps1` restores/builds a source ZIP in a fresh `artifacts/source-verification-*` directory and removes that workspace on success or failure. Use `-KeepWorkspace` only for an intentional diagnostic investigation. `-Archive` accepts a specific ZIP; otherwise the current versioned source ZIP is preferred. Its report records the archive checksum and whether the workspace was retained.

The engineering benchmark deletes only the randomly named synthetic database/WAL/SHM files it creates, after closing the store. Measured reports remain available. These cleanups do not touch photographs, current projects, credentials, SDKs or signing keys.
