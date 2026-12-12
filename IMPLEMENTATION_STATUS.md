# Implementation status

Development in progress, now version 0.4.0. This is not a completed production release. A functional local workflow and content-aware Best Shot Finder are implemented. Full original acceptance remains incomplete; see KNOWN_LIMITATIONS.md and docs/CONTINUATION.md.

| Area | Status | Evidence / remaining work |
|---|---|---|
| SDK/tooling | Tested | .NET 10.0.405, Avalonia templates, per-user Inno Setup 7.1.1 |
| SQLite projects/autosave | Tested | WAL/FULL, review transactions, reopen/rescan persistence, online backup |
| Source relocation | Tested | Relative-path relocation preserves IDs/review |
| Nested local scans | Tested | Stable IDs; recursive scans skip reparse/system paths |
| Virtualised gallery | Tested | 10,000-record headless test bounds realised tiles |
| Image pipeline | Tested in part | JPEG/PNG/WebP, eight EXIF orientation cases, bounded workers/cache lifetime; other codecs pending |
| Review/selection | Tested | Shared state, filter/sort/reopen persistence, individual/bulk undo/redo |
| Organisation/search | Tested in part | Ratings/tags/categories, natural sort and common filters; richer editing pending |
| Filename/original export | Tested in part | CSV/TXT/JSON/PDF/XLSX, Open XML validation, copy bytes/timestamps/source protection; presets pending |
| Duplicate finder | Tested | Size candidates plus SHA-256; no deletion |
| Model inference | Tested | Four pinned models run on CPU and DirectML; licensed photographic fixtures and generated derivatives |
| Similar moments/ranking | Implemented and regression tested | Four modes; semantic scene/subject plus appearance/hash evidence, optional faces; broad accuracy evaluation pending |
| Quality and standalone images | Tested | Applicable metrics normalise to 100; no-face/unique preservation; model-free general assessment |
| Comparison and manual recommendations | Tested | Side-by-side previews/shared zoom, ranked groups, standalone comparison, undo and persisted overrides |
| Analysis persistence/migration | Tested | Transactional schema-1 to schema-2 migration; metric/content JSON and manual recommendations; embeddings not persisted |
| Google OAuth/Drive | Partial; mock-tested | Public desktop image/folder links with app API key, recursive resource keys, thumbnail refresh and persisted/exported public routing; private PKCE/state/loopback/DPAPI, folder pagination/retry. Real keys/client and live validation pending |
| Hardware | Tested in part | Windows DirectML/CPU, per-model validation/benchmark selection and simulated recovery; NPU/other hardware/platform coverage pending |
| Benchmarks | Tested in part | Synthetic 100/1k/10k/50k DB and model runs; full photo/UI profiling pending |
| Self-contained win-x64 | Tested | Runtime/native/model publish and hidden startup |
| Single EXE installer | Tested on development host | Install/startup/uninstall passed; clean machine pending; unsigned/non-commercial compiler warning |
| Release automation | Tested on 0.2 | 123 passing tests and whitespace checks; installer install/startup/uninstall and archive checks passed; final reports identify the packaged artifacts |
| Audit/notices | Tested in part | No NuGet vulnerability entries for updated graph; CPU/DirectML and model notices collected; rights review pending |
| Native visual inspection | Blocked | Computer Use access rejected; real XAML headless snapshot inspected |
| Cross-platform recipes | Implemented, untested natively | Shell packaging/CI prepared; no non-Windows release claim |
| Documentation | Implemented | User/build/OAuth/hardware/privacy/model/export/troubleshooting/continuation |

Windows builds now bundle DirectML and CPU; CPU-only builds remain supported. Actual local model runs selected DirectML after CPU-reference checks and representative timing. Azure is never used. ADAPTIVE_HARDWARE_REPORT.md records providers and comparisons; this is not per-operator GPU utilisation or a sustained throughput claim. No NPU/statistical ranking accuracy is claimed.

Measured installed empty-window startup was 1,711 ms (entry to Window.Opened; no cold-cache control). Idle working set 222.7 MiB, peak 229.8 MiB, two-second idle CPU 0.086% normalised across 18 logical processors. This exceeds the 100–200 MB working-set target; native/managed allocation profiling and reduction are still pending. It is not a large-photo-collection measurement. Runtime: .NET 10.0.16 bundled by the selected SDK publish.

## Approach
Four projects: Core (domain/contracts), Services (storage, imaging, export, cloud and analysis), App (Avalonia MVVM), and Tests. Core features work offline. Originals are read-only inputs. Derived images and analyses live outside source folders. Projects contain no OAuth tokens.

## Environment
Windows development host; SDK 10.0.405; Intel Core Ultra 5 125H (14 cores / 18 logical processors); Intel Arc Graphics, driver 32.0.101.8132. No installed optional .NET workloads. Avalonia templates already installed. Inno Setup not found in standard machine-wide location at initial inspection.

## Release gates
Live Google authentication requires a distributor desktop OAuth client and Google verification. macOS/Linux releases require suitable native runners. Model weights require provenance, redistribution review and evaluated inference. No GPU/NPU capability is claimed merely from detecting a GPU.
# Mobile and release extension — 0.3.0 development

Added native Android/iOS entry points alongside the preserved desktop solution. Shared mobile MVVM uses Core/Services for persistence, images, local analysis and exports. Android SDK 36 installed in workspace; JDK 21 and Android workload reused. Shared mobile layout, stream import/revocation/limits, snapshot conflict preservation, resource policy and update metadata checks have automated coverage. API 36 x64 emulator tests passed actual picker imports, repeated byte identity, human/non-human CPU inference, keep selection and force-stop/restart recovery. Evidence is in artifacts/ANDROID_TEST_REPORT.md; this does not establish full mobile acceptance.

Added central version/build metadata, Android packaging, iOS simulator/device build helpers, versioned release staging/manifests/checksums, native Unix package helpers and draft GitHub workflow. No remote is configured and no external publication is authorized or performed. Full production specification remains incomplete. See docs/PLATFORM_COMPATIBILITY.md and KNOWN_LIMITATIONS.md.


## Batch copy conflicts — 0.4.0
Implemented pre-copy conflict inventories, reserved destination names, consolidated review, per-photo overrides, explicit overwrite consent, automatic policies and optional individual prompting. Native folder and ZIP flows share naming/planning logic, preferences and conflict presets. Schema-2 manifests record confirmed and actual paths, hashes, status and runtime differences. CPU and DirectML full suites passed 181 tests, including 36 new conflict cases and headless native controls. The final unchanged-preview Confirm state and three-photo ZIP export were also exercised on the API 36 emulator. A 2,000-file batch and six-source synthetic flat/hierarchy/ZIP examples were generated and reopened for integrity and preview checks. Browser/PWA host and browser filesystem adapters remain absent; native iOS/macOS/Linux validation is pending.

## Desktop 0.4.1
Sidebar navigation/categories scroll, Settings/Help stay above the footer, task messages have their own footer row, and unconfigured Drive clicks open readable help and a local-folder action. The provider must still supply valid Google OAuth configuration. ShellLayoutTests exercise three sizes, the actual dialog/help flow and malformed setup data.

## Desktop 0.4.2 preview/review
MainViewModel now synchronizes rows and visible items incrementally, refreshes affected review filters/sorts, and preserves unchanged thumbnail controls. ViewerWindow has a dark toolbar, Keep/counter and lazy virtualized FilmstripTile controls. PreviewNavigationTests cover actual Keep mouse input, focus-safe keys, filtered removal/undo, bitmap stability and 10,000-record virtualization. Photo selection goal is a reference count. See PREVIEW_REVIEW_VERIFICATION.md.

Desktop 0.4.3: PhotoTile uses a separate current-photo ring/badge, and MainWindow coalesces current-photo scrolling. Settings has a version heading and lazy Technical information expander. CurrentPhotoTests exercise light/dark pointer behaviour, navigation/preview return and Settings. Full regression total: 200 passed.

Desktop 0.4.4: SourceFolders uses an ItemsPresenter template without its own ScrollViewer or height cap. The outer sidebar owns vertical scrolling. SidebarScrollTests verify a 1,000-folder effective viewport, mouse-wheel input and folder selection.
