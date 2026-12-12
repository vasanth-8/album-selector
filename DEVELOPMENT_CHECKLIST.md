# Development checklist

Mobile/release extension:

- [x] Preserve desktop solution; reuse Core/Services from shared mobile MVVM.
- [x] Native Android/iOS entry points, adaptive phone/tablet views and theme selection.
- [x] Bounded stream imports, metadata snapshot conflict preservation and lifecycle cancellation.
- [x] Android SDK/JDK inspection, actual APK/AAB builds and native library/signing inspection.
- [x] Central version/build metadata, draft release staging/manifests and GitHub setup documentation.
- [x] Local Git initialized without remote push or public publication.
- [x] Android emulator picker import, stable repeated byte imports, human/non-human local inference, keep selection, force-stop/restart recovery; remaining workflows tracked separately.
- [ ] Complete native mobile OAuth/storage/share adapters and desktop/mobile parity.
- [ ] Validate iOS on Mac, native Unix packages, signing, physical devices and remote workflows.
- [ ] Complete all mandatory acceptance before stable publication.

Status is maintained in IMPLEMENTATION_STATUS.md. A release is not complete until all mandatory acceptance criteria have been validated.

- [x] Read full request and inspect empty workspace
- [x] Verify .NET 10.0.405, templates and hardware
- [x] Preserve SDK latestPatch policy
- [x] Implement domain, safe local scanning, SQLite projects and autosave
- [x] Implement virtualised gallery, preview and selection workflows
- [x] Implement common categories/search/filters, undo and fixed shortcuts (full scope pending)
- [x] Implement basic filename/original exports with source protection (full presets pending)
- [x] Implement duplicate detection
- [x] Implement initial Google OAuth/folder integration and mock tests (live/full workflows pending)
- [x] Implement four content-aware modes, scene/subject representations, weighted quality, standalone review, comparison and persistent overrides
- [x] Pin/verify model licences/checksums; execute small licensed photographic regression set (broad accuracy evaluation pending)
- [x] Implement/test local-provider validation, timing/selection and CPU recovery; real DirectML execution on development host
- [x] Run 123 unit/integration/headless UI tests successfully
- [ ] Inspect running desktop application
- [x] Record measured synthetic database/model throughput and empty-window resources
- [x] Publish and smoke test Windows x64
- [x] Generate Inno installer; test install/startup/uninstall on development host
- [x] Generate source/portable archives, notices, documentation and verified checksums
- [ ] Prepare and validate platform packaging/CI
- [ ] Validate all acceptance criteria; document external blockers

Unchecked mandatory areas remain release blockers, with explanations in KNOWN_LIMITATIONS.md. GPU/NPU, full codecs/Drive/AI evaluation, complete UX breadth, native platform testing and clean-machine acceptance are unfinished. The installed compiler reports non-commercial use only. No public release is claimed.

## Batch filename conflicts — 0.4.0
- [x] Preflight selected/existing destination collisions and reserve proposed paths.
- [x] Consolidated batch preview, Apply to All, individual overrides and explicit overwrite consent.
- [x] Automatic policies, optional individual prompts, naming templates, defaults and named conflict presets.
- [x] Runtime conflict handling, hash verification, cancellation reports and original/actual filenames in manifests.
- [x] Shared native desktop/mobile controls and planned ZIP exports.
- [x] Real generated exports, dialog tests and 2,000-file conflict tests.
- [ ] Browser/PWA host and browser filesystem adapter.
- [ ] Native macOS/Linux/iOS and physical-device validation.

## 0.4.1 desktop usability patch
- [x] Scroll navigation/categories within the sidebar; keep Settings/Help outside that scroll area.
- [x] Put task status on its own footer row and constrain splitters.
- [x] Explain missing/invalid provider Google Drive configuration in-app, with local-folder and built-in-help actions.
- [x] Test layout bounds at 1040×640, 1280×720 and 1440×900; exercise actual Drive/help button flow.
- [ ] Supply and live-validate app-owned Google OAuth configuration (external provider requirement).

## Desktop 0.4.2 preview and review
- [x] Preserve unchanged gallery row/tile/bitmap instances when Keep changes.
- [x] Refresh only affected filters/sorts and remove row-wide highlight pulses.
- [x] Add readable preview navigation, synchronized Keep, photo counter and lazy virtualized filmstrip.
- [x] Route keyboard input before child focus navigation; keep current preview in view.
- [x] Verify actual mouse/key events, filtered removal/undo, photographic renders and 10,000-record virtualization.
- [x] Explain the photo selection goal as guidance rather than a cap.

## Desktop 0.4.3
- [x] Plain Settings name, visible version and lazy collapsed technical details.
- [x] Individual current-photo highlight distinct from Keep.
- [x] Mouse, checkbox and keyboard current-state synchronization.
- [x] Auto-scroll on navigation/preview return with bounded tile realization.
- [x] Verify light/dark behaviour and retain prior preview/Keep regression coverage.

## Desktop 0.4.4
- [x] Remove the nested folder scrollbar without hiding or truncating the folder list.
- [x] Retain folder virtualization, filtering and wheel input through one sidebar scroll surface.
- [x] Verify 1,000 folders, bottom category access and fixed Settings/Help links.

## Desktop 0.4.5

- [x] Add a public image/folder link paste dialog independent of OAuth configuration.
- [x] Use API-key requests, pagination and resource keys without touching the OAuth credential store.
- [x] Preserve public access through SQLite project reopen and export snapshots; verify original bytes.
- [x] Refresh expired public thumbnails and report permissions without OAuth fallback.
- [x] Allow session keys, optional local persistence and key replacement; exclude key configuration from Git/source archives.
- [ ] Validate live Google requests with a real app API key and public test link; neither is supplied.

## Desktop 0.4.6

- [x] Use Open Drive link for either public or private image/folder URLs; keep optional connection settings collapsed.
- [x] Check linked-item metadata before listing, then retry with OAuth on authentication-related access failures.
- [x] Use OAuth directly if no public API key exists; avoid login for API configuration/quota failures.
- [x] Accept downloaded Desktop OAuth JSON, reject Web clients and malformed configuration with readable messages.
- [x] Configure the supplied Desktop credentials in per-user app data, outside source and release packages.
- [ ] Complete live Google sign-in with the user's browser and verify a real Drive link.
