# Known limitations — 0.4.4 development desktop patch

**The complete production application requested by the user is not finished.** The local workflow is implemented and tested; an engineering installer does not establish full mandatory acceptance. Continue from docs/CONTINUATION.md.

## External and validation blockers
- No distributor OAuth client, live Google sign-in test or completed Google verification/security assessment. Drive tests use mocks.
- Computer Use rejected Album Selector access even after the user reported enabling it. Interactive inspection is blocked. Headless rendered XAML/virtualisation tests and hidden startup are separate recorded checks.
- No clean Windows environment without SDKs was available. Development-host installation is not clean-machine compatibility proof.
- Windows ARM64 packages are cross-built with PE architecture checks; execution remains untested. Native macOS/Linux builds and tests are unavailable on this host.
- Unsigned binaries. Inno Setup 7.1.1 reports Non-commercial use only; commercial tool rights and redistribution review are owner release gates.
- Small licensed photographic regression fixtures and generated derivatives are tested; there is no broad statistical ranking/recognition evaluation across real wedding/product/animal datasets.

## Mandatory functionality still incomplete
- HEIC/HEIF/AVIF/TIFF decoder coverage, RAW, full ICC/HDR validation and region decoding. Unsupported images show preview errors; extension scanning is broader than verified codec support.
- Public Drive image/folder links are implemented on desktop, including recursive resource keys, expired-thumbnail refresh and original export. A real app API key and public test link are still required for live validation; no real API key is bundled. A Desktop OAuth client has been configured only in local app data; live sign-in still needs user completion. Mobile has no public-link dialog yet. Google Shared Drive discovery, shortcut resolution, account collections, macOS Keychain/Linux Secret Service, offline caches and resumable transfers remain incomplete.
- DirectML and CPU inference are tested on the development host with real models; automatic per-model benchmarking, CPU-reference validation and failure recovery are implemented. NPU/CUDA/CoreML coverage, richer device/driver/power detection and adaptive resource budgets remain unvalidated or unfinished.
- Compact scene/subject logit embeddings, person/object detection, configurable quality weights, four modes and comparison are implemented. Eye/blink/expression models, specialised instance embeddings, incremental caches, pause/resume and group split/merge remain unfinished. Technical quality metrics are heuristics, not artistic judgements.
- Filesystem watchers, added/removed/renamed reconciliation, drag/drop and individual-file sources. Explicit source relocation preserves unchanged relative paths; automatic rename matching is absent.
- List/table views, Ctrl/Shift multi-focus, drag selection, configurable shortcuts, slideshow, synchronized pan, true full-resolution pixel inspection and complete onboarding/accessibility validation. Best Shot now has side-by-side display previews and shared zoom.
- Category merge/reorder/removal, mapping presets, all filter/sort combinations, window/sidebar preferences, advanced resource settings and localisation infrastructure.
- Export column/order/encoding/delimiter configuration, richer layout presets, combined guided outputs, editable destination trees, resume/retry controls and transfer-rate estimates remain incomplete. Original-photo exports now have batch AskOnce/KeepBoth/Skip/Overwrite/CompareHashes/AskIndividually policies, conflict defaults and presets, per-photo overrides and confirmed path previews. List outputs still refuse existing files.
- Previous TXT/CSV/XLSX selection import/compare, export history/bookmarks, richer statistics, structured diagnostic export and complete recovery tooling. The schema-1 to schema-2 analysis/override migration is implemented and tested.
- macOS ICNS/signing/notarisation, Linux AppImage/RPM, release signing and executed tagged-release CI.

## Performance and safety limits
The 10,000-record UI test asserts bounded realised photo tiles. Full records and interactive search/sort remain in memory; synthetic 50,000-record database timings do not prove scrolling/FPS or long-session memory stability. Installed empty-window working set measured 222.7 MiB, above the requested 100–200 MB target; further allocation profiling/optimisation is pending. Disk thumbnails have a fixed 1 GiB trim budget checked each 100 writes. Native decoding cannot be cancelled mid-call. The 200-megapixel ceiling still permits substantial memory use for non-sampling codecs; tighter per-codec budgets are needed.

Autosave debounces about 350 ms before a durable transaction. Power loss before that commit may lose the newest action. Normal shutdown/project switching protects pending changes. Undo is bounded to 50 frames/about 100,000 snapshots.

Original exports preserve encoded bytes/embedded metadata and last-modified times. Creation times, ACLs and filesystem streams are not preserved. Reparse checks/unique finalisation do not eliminate hostile concurrent local filesystem races. Archive allowlisting/forbidden-path checks are not a full secret scanner.
# Mobile/release extension limitations (0.3.0)

- Android has actual APK/AAB builds and API 36 x64 emulator checks for import, CPU analysis, persistence and exports; no physical device coverage. Development-key APKs are labelled. Distribution signing requires an external keystore. Mobile CPU inference is enabled; QNN/XNNPACK/CoreML and sustained power/thermal validation are not complete.
- Mobile imports copy system document-picker streams into app-private storage. Supported folder pickers are recursively enumerated and retain category paths. Persistent SAF grants/refresh, MediaStore/Photo Picker specialization, iOS native Photos original/Live Photo handling, security bookmarks/iCloud edge cases and revocation restoration need further adapters and device tests. Provider bytes are not certified as original camera representations.
- Mobile uses a shared phone/tablet view rather than desktop Window dialogs. Complete group split/merge/top-N editing, gesture/accessibility breadth, keyboard shortcuts, native sharing, contact sheet UI and all desktop parity remain unfinished. Themes follow Avalonia system/light/dark; native system-bar adaptation and all safe-area/device cases require validation.
- Android Google authorization uses native Play services with package/certificate registration; live account validation is pending. Access tokens are session-only and reacquired through the SDK. iOS Google authorization, native vault adapters and cloud metadata sync remain absent. Explicit review snapshots preserve matching IDs and existing reviews; they do not remap independently imported library IDs or implement automatic synchronization/encryption/conflict UI.
- Battery/thermal/memory are checked before Android analysis; continuous adaptive monitoring, checkpointed per-photo job resumption and background scheduling are incomplete. iOS lifecycle behavior and AOT/reflection/native providers need Mac/device validation.
- iOS source and simulator workflow are present, but no Mac, Xcode validation, simulator run, signed IPA, App Store/TestFlight artifact or production privacy audit was available on this Windows host. Apple signing scripts are unexecuted setup paths.
- Git is local only. CI/release workflow definitions have not run on GitHub. Native macOS/Linux packages, AppImage/RPM tool availability, native package installation, Windows ARM64 execution, signing automation, iOS release aggregation and remote smoke tests remain incomplete. Draft workflow failures block release aggregation. No stable release is claimed.
- Optional manual update metadata/checksum service is implemented and desktop settings expose checks when a distributor repository is configured. Automatic checks, installed-store detection and OS signature validation of downloaded updates remain incomplete; the app does not auto-install updates.

The earlier desktop limitations above still apply.


## Batch exports (0.4.0)
Native desktop folder copies and native mobile ZIPs use shared planned conflict handling. Browser/PWA UI and browser filesystem adapters are absent. Existing mobile provider folders cannot be enumerated or overwritten through this ZIP-only adapter. Native Linux/macOS/iOS filesystem and physical-device checks remain pending. Hostile concurrent filesystem mutation is not a security boundary. See docs/BATCH_COPY_CONFLICTS.md.

The 0.4.1 desktop patch explains unavailable Google Drive access inside the app and provides built-in help. This does not supply a distributor OAuth client or establish live Google approval/authentication. Mobile packages remain at the separately tested 0.4.0 milestone.

A virtualized desktop preview filmstrip, synchronized Keep checkbox and focus-safe keyboard navigation are implemented in 0.4.2. Gallery review updates retain unchanged rows/bitmaps. Native high-DPI interaction and broader accessibility checks remain pending.
