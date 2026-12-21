# Album Selector 1.0.0-beta.2 — GitHub update release

See the [version-specific release notes](releases/1.0.0-beta.2.md) for installation, update-channel behavior, privacy, features and limits. Build1004; beta prerelease. Current authorization includes local builds, source push and publication after verification.

## Earlier recorded releases

# Album Selector 1.0.0-beta.1 — Local manual-test beta

- Prepare build1003 locally; no push, tag or publication until manual testing and explicit approval.
- Exclude supplied Google client plist/JSON and account credentials from all native host resource inputs and package outputs; privately provision Windows client configuration with current-user DPAPI and retain legacy read compatibility.
- Document Google Cloud Testing/test-user restriction, seven-day consent expiry, pending other-device configuration and native-client confidentiality limits.
- Preserve existing review, Drive, preview, safe export and project features. See [beta verification and checklist](BETA_TESTING.md).

## Previous recorded preparation

# Album Selector 1.0.0 — Release candidate preparation

- Consolidate accumulated desktop/mobile review, source/relink, preview, label, safe-export, Best choice, autosave/Recent and window/cache fixes into the first planned public release.
- Add in-app GitHub update checks on startup and manually, verified package downloads and explicit Windows installer launch. Legacy 0.4.x uses a first manual installer upgrade. iOS stays on platform distribution.
- Embed the planned update repository and automate matching-tag build/test/package/manifest publication, with persistent Android signing checks.
- Add an illustrated product manual, clean documentation index, ordered AI/maintainer release runbook and repository hygiene check.
- Publication/signing/live-upgrade and final 1.0.0 validation are not implied by these notes; see CONTINUATION.md and KNOWN_LIMITATIONS.md.

## Historical recorded builds

# Album Selector 0.4.35 — One Best choice workflow

- Remove the separate duplicate action, badge and filter on desktop/mobile.
- Recommend one photograph from similar shots or verified identical originals directly in normal gallery thumbnails.
- Hash equal-size originals during the same analysis; Drive hashing reuses the staged download.
- Deterministic representative for equal copies, manual overrides, saved-project compatibility and unchanged Keep/favourite/unique-photo state.
- General quality mode retains its standalone scoring behavior. All 366 automated tests and formatting checks passed. Windows installer/portable and the Android universal development APK were built and version/signature checked. Native Android API 36 x64 relinked two synthetic identical originals, ran ObjectAndScene analysis (one group, zero failures), showed exactly one star with no duplicate badge/action, retained one Keep selection and restored the star/reviews after restart. The installed APK hash matches the distributed package. Windows packaged startup/restoration/maximize checks passed on the currently connected single monitor at 150% scale. Physical devices, iOS, macOS/Linux, clean-machine installation and broad photographic accuracy are not certified.

# Album Selector 0.4.34 — Visible recents and desktop save-copy prompt

- Add Recent beside desktop Open and Recent projects to the mobile header. The existing menu entries use the same actions.
- Include the mobile autosaved workspace, persist recently opened order, and keep automatically generated backups out of discovery unless deliberately opened.
- Desktop application exit asks Save project copy, Close — autosaved locally, or Cancel. The Settings preference defaults on. Mobile keeps reliable autosave because the OS may terminate it without a close callback.
- Transferable copies preserve current reviews and photo IDs, use a temporary database snapshot and atomic commit, require replacement consent, and protect source photographs/current projects.
- All 360 tests and formatting checks passed. Native Android recents reopened autosaved and transferred reviews, with selected-original ZIP hash verification. Native Windows host lifecycle checks verified Cancel/Close-autosaved through programmatic button events. Transfer-copy creation and overwrite consent were exercised through SQLite/filesystem tests. Physical devices, iOS and manual Windows save-picker validation remain pending. Mobile source relink verification from 0.4.33 remains included.

# Album Selector 0.4.33 — Mobile saved-source relinking

- Native verification additionally fixed bounded phone confirmation/export layouts, stale thumbnail errors after recovery, hash-sensitive thumbnail invalidation, and UI control/DataContext reads in background ZIP planning.


- Add Relink source folder to mobile Sources and More > Sources and filters. Keep the saved source/photo identities instead of importing a new duplicate library.
- Preview matched, missing and ambiguous relative paths. Stream matched originals into private durable storage; verify sizes and known hashes; save a project backup and update paths atomically without changing review columns.
- Preserve Keep, favourites, category, tags, ratings, analysis and selection order. Unmatched rows stay unchanged. Cancellation, mismatched content and stale rows leave original mappings intact and clean the operation's staging files.
- Warn after project restoration when local originals are unavailable. Drive sources retain their separate sign-in/reconnect flow. Native folder providers must support subtree selection; no physical-device or iOS certification is implied.
- Focused tests cover content-URI streams, reopen and selected-original ZIP bytes, ambiguity/partial matches, content mismatch, cancellation after copying starts and transaction rollback. All 356 tests and formatting checks passed. Android API 36 x64 native testing verified folder grants, 2 matched photos, persisted reviews after restart and a kept-only ZIP whose SHA-256 matched the original. The installed APK hash matches the final package. Phone confirmation/export wrapping, stale thumbnail errors and UI-thread-safe ZIP planning are covered; physical devices and iOS remain pending.

# Album Selector 0.4.31 — Saved-project transfer verification and inline markers

- Keep the existing saved-project/export workflow. A new regression test reopens a transferred project with unavailable old source paths, relocates its root, preserves review identity/state, exports only the kept original, verifies copied/source bytes and manifest creation, and confirms the new root survives reopening.
- This is a same-host simulation of a moved source; a physical second-device run is not claimed. Choose the equivalent source root through Settings > Relocate selected sidebar source, preserving relative subfolders. Mobile native folder relinking is not implemented; desktop paths are not mobile document grants.
- Remove Duplicate Finder and Best Shot Finder from the desktop left sidebar. Keep analysis and optional comparison in the compact Analyse menu above the gallery; results remain on normal thumbnails.
- Desktop and mobile recommendation/duplicate markers are compact star and duplicate icons with tooltips/accessibility names. Ordinary review selection and row stability remain independent.
- All 347 automated tests and formatting checks passed; Windows installer/portable and Android universal development APK built; native Windows monitor/startup checks and package versions/signatures verified. Physical second-device transfer, native mobile relinking/device UI, iOS, other native desktop and clean-machine verification remain pending.

# Album Selector 0.4.30 — View imported folder locations

- Desktop Sources & Folders includes Imported folders / locations. Mobile exposes it from Sources and More > Sources and filters.
- The shared dialog lists imported source names, preselects the current source where available, displays the full stored local path/device URI/Drive link in selectable text, and provides Copy location.
- Mobile distinguishes app-managed imported copies from original folder locations; unavailable original locations are explained. Empty internal import containers are omitted.
- Focused headless tests cover desktop opening/selection/copy, narrow/empty layouts, and saved mobile source location persistence. All 345 automated tests and formatting checks passed; Windows installer/portable and Android universal development APK were built; Windows native startup/monitor checks and package version/signature checks passed. Physical mobile, iOS, other native desktop and clean-machine verification remain pending.

# Album Selector 0.4.29 — Temporary caches and exit cleanup

- Store disposable caches in process-isolated sessions under the system temporary directory (`%TEMP%\AlbumSelector\Cache` on Windows); projects, settings and imported originals stay persistent.
- Clear the session on normal desktop exit and process exit. The next launch removes abandoned sessions while respecting other running instances. No immediate cleanup is guaranteed after forced termination.
- Mobile backgrounding clears generated images without deleting pending export/share staging. Native exit callbacks are best effort; mobile operating systems do not promise termination callbacks.
- Clear recognized generated JPEGs from legacy cache directories; preserve unrelated files, projects and originals. Keep the 30-day expiry and periodic 1 GiB size eviction during a session.
- Added tests for isolated sessions, multiple live instances, abandoned-session recovery, legacy migration, mobile staging preservation, expiry and regeneration. All 342 automated tests and formatting checks passed. Published Windows native exit checks removed seeded temporary/legacy images and preserved persistent data; monitor geometry checks passed. Windows installer/portable and Android universal development APK were built, with version and signature verified. Physical mobile, iOS, other native desktop and clean-machine validation remain pending.

# Album Selector 0.4.28 — Preview defaults and Organise order

- HD previews are off by default on desktop and shared mobile. New settings and older settings missing the HD preference use standard 1,280-pixel previews. Explicit saved enabled/disabled choices remain respected.
- Desktop/mobile Organise editors now put Tags above Rating, keeping Category first. Thumbnail metadata remains compact on one line.
- HD remains available from Settings; current HD/standard switching, cache separation and image decoding behavior are retained. The six preview tests passed, including new desktop/mobile defaults and legacy preference coverage.
- All 334 automated tests and formatting checks passed, including rendered desktop/mobile field order and the standard progressive Drive preview/original-dimension distinction.
- All previous mixed-DPI transfer, maximized placement, export, Drive, tagging and AI handoff changes remain included.

# Earlier: Album Selector 0.4.27 — Stable mixed-DPI monitor transfers

- Replace immediate move/DPI placement writes with a coalesced 250 ms reconciliation. Native Windows move/resize loops are detected and left alone until they finish. Startup keeps its origin-based monitor choice; subsequent movement follows the actual OS-selected monitor, avoiding title-origin/DPI disagreement.
- Restored bounds are adjusted once without installing persistent native maximum-track limits. Redundant size/position writes are skipped; maximize/fullscreen also release layout minimums so the OS can use smaller work areas.
- If an already-maximized Windows window retains stale DPI placement after transfer, correct its native outer rectangle to the current work area using measured invisible-border insets. The window stays maximized, without restore/maximize toggles or focus/Z-order changes.
- The old code was reproduced making 25 app-initiated corrections in a 31-position movement burst and leaving direct maximized transfers offset. The corrected native test records zero corrections during that burst and full visible maximized work-area frames in both transfer directions.
- All 332 automated tests and formatting checks passed. Native geometry/event measurements are not a frame-by-frame visual flicker guarantee; native non-Windows/mobile validation remains separate.

# Earlier: Album Selector 0.4.26 — Maximize fills the working area

- Release normal/restored maximum-size constraints before the OS maximizes or enters fullscreen. Reapply monitor-safe normal-size limits after restoring. Shared desktop main/popup window behavior remains device-independent.
- Use the actual window monitor in maximized/fullscreen mode; invisible Windows resize borders can cross a monitor boundary and must not select a neighboring display from the frame origin.
- Native Windows smoke validation now measures real frame rectangles, checks the visible maximized DWM frame fills the work area, and exercises maximize/restore, minimize/restore and movement/maximizing on additional connected monitors. A small contained window no longer passes as correctly maximized.
- The issue was reproduced before the fix at 1860 × 1054 in a 1920 × 1128 working area. The new regression tests failed before the change. All 328 automated tests and formatting checks passed after it.
- All earlier startup bounds, compact layouts, exports, Drive, preview and AI handoff changes are retained. Native validation of other desktop/mobile hosts remains separate.

# Earlier: Album Selector 0.4.25 — Main window stays within one monitor

- Apply working-area/DPI-aware bounds to the main workspace as well as popup windows. Oversized saved window sizes are constrained to one monitor, including taskbar/decorations; restored windows no longer extend onto an adjacent display.
- Choose the main window target from its title-bar origin, so an oversized restored window does not switch monitors merely because it overlaps another display. The gallery and sidebars keep their independent scrolling and bounded virtualization.
- Use platform desktop positioning scale, monitor/work-area/DPI change tracking and a bounded scrollable fallback for very small logical work areas. No device-specific resolution or monitor layout is hard-coded.
- All 325 automated tests and formatting checks passed. Add regression tests for oversized saved sizes, 100–300%/fractional scales, portrait/high-resolution displays, taskbars and negative monitor coordinates. Packaged startup now writes a fresh monitor/frame report and fails its smoke check if the main window extends outside its target working area.
- All earlier popup, tag/category, export, Drive, preview and AI handoff changes remain included. See the versioned test/build reports for executed verification.

# Earlier: Album Selector 0.4.24 — Popup sizing and AI handoff

- All application-owned desktop popup types now share working-area/DPI-aware size and position limits, including category management, conflict review, Settings, Help, Drive links, exports, analysis settings, comparison and photo preview. Taskbars and window decoration space are reserved; minimum sizes can shrink for small displays, with scrollable content keeping controls reachable. Limits update on monitor/scaling changes.
- Category management opens at a smaller preferred size. Mobile shared flyouts use available host bounds instead of minimum sizes that can exceed the display.
- Complex image grids retain bounded layout so preview/filmstrip virtualization continues to work. Form text reflows within the available width instead of forcing horizontal overflow.
- Added portable AGENTS.md guidance, Claude/Copilot/Cursor entry points, refreshed continuation/status/limitations documentation and included Cursor rules in source-archive selection. No custom AI skill/plugin installation is required.
- All 314 automated tests and formatting checks passed. Native mobile UI, real scaled-monitor visual inspection and clean-machine installer validation remain pending; see the versioned build reports.

# Earlier: Album Selector 0.4.23 — Tags, favourites and readable folder names

- Thumbnail hearts toggle favourites. Ratings and automatically coloured tag chips share one compact row. Click tags to filter; tag dropdowns and rating/selection/favourite filters can be combined.
- Categories and tags save in Title Case, with case-insensitive matching and repeated-tag removal. Existing project labels normalize on opening. Multiple tags and full tag text are preserved.
- Removed manual colour and Rejected controls. Unselected photographs remain available; legacy review data stays compatible.
- Desktop folder tooltips now show full root names and nested paths, wrapping long text.
- Desktop/mobile search fields include a clear button. Sort direction changes between ↑ Asc and ↓ Desc, with an explicit tooltip; mobile numeric sorts now follow the same ascending/descending convention as desktop.
- Build/test entry points use the central version file. Android packaging explicitly chooses signed APK output, including development-certificate builds.
- All 307 automated tests passed, including mouse/touch clear and sort controls, combined case-insensitive filters, legacy SQLite label normalization, favourites and full folder tooltip bindings. Formatting checks passed.
- All previous HD preview, inline Finder recommendation, category management, folder and export changes remain included. Native mobile UI validation remains pending.

# Earlier: Album Selector 0.4.22 — Inline results, HD previews and photo organisation

- Best Shot Finder leaves recommendations on All photographs thumbnails instead of automatically opening a separate result window. Exact duplicate markers remain inline. Comparison is available explicitly from the Best Shot Finder context menu.
- HD photo previews are enabled by default in Settings: original-derived, up to 4,096 pixels (2,560 on memory-constrained runtimes). Turn HD off for 1,280-pixel previews. Preview decode work is serialized, image/cache sizes are bounded, adjacent Drive prefetch remains limited, and standard/HD cache entries are separate. Comparison now uses original-derived Drive previews too. Smaller originals are never upscaled to manufacture detail.
- Category is the first field under Organise. Clickable stars replace the numeric rating spinner; clicking the current star clears the rating. Ratings, tags and colour labels appear directly on gallery cards and update with edits.
- Rename / remove categories applies to all matching photos in the current project, including hidden folders. Renaming to an existing category merges the labels. Removal clears assignments without deleting photographs; undo and project persistence are supported.
- All 301 automated tests passed, including real preview dimensions and mode switching, desktop/mobile persistence, main-gallery badges, rating toggles, thumbnail metadata and global category actions. Native mobile UI validation remains pending.

## Earlier: 0.4.21 — Folder remove icon alignment

The desktop folder-tree remove button now uses a centered vector cross with a transparent resting background. Its fixed action column stays clear of folder labels and the sidebar scrollbar. Geometry and actual mouse-click tests cover root/nested folders, long labels, narrow/wide sidebars and light/dark themes; removal confirmation still targets the clicked folder and preserves originals. Rendered sidebar checks are included as headless Avalonia images. Previous category click/touch, Add/search and export fixes remain included.

All 295 automated tests passed, and the packaged Windows app passed its startup check. Native mobile UI validation remains pending.

## Earlier: 0.4.20 — Category selection and chevron alignment

Clicking or tapping a category suggestion now replaces the typed search text and assigns the full category name. The custom focus handler that rebuilt the suggestion list during pointer selection has been removed. The dropdown uses a centered vector chevron instead of a text glyph; Add text is centered too. Regression tests use real pointer clicks/touch taps in both category modes and the actual desktop/mobile workspace, plus light/dark chevron geometry checks. All earlier category search, Add/Enter, scrollbar and export fixes remain included. Native mobile UI validation remains pending.

All 293 automated tests passed. The packaged Windows app also passed its startup check.

## Earlier: 0.4.19 — Category search and quick add

Category fields on desktop and mobile now show matching suggestions automatically while typing, and support browsing all names with the arrow. A new-name Add action and Enter shortcut assign new categories from the same field. Search drafts are separate from the assigned photo category, preventing partial searches from being saved. Desktop bulk entry still accepts a new name directly through Assign to selected. Inline hints explain each action. Previous scrollbar and export fixes remain included. Native mobile validation remains pending.

All 287 automated tests passed. Interaction tests include typing/filtering, browse-all, keyboard selection, clicking inline Add while matching suggestions remain open, Enter for new names, switching photos during a search, project persistence and scrollbar geometry.

## Earlier: 0.4.18 — Scrollbars stay clear of fields

The desktop Sources/categories sidebar and Photo details panel now reserve space for vertical scrollbars, with an extra gap before field edges. The mobile details panel uses the same non-overlay behavior. Expanded scrollbar geometry is checked against actual fields and buttons in dark/light desktop layouts and a narrow mobile window. All earlier category, export and folder fixes are retained. Native mobile validation remains pending.

All 285 automated tests passed, including both sidebar geometry checks and existing folder navigation/removal tests.

## Earlier: 0.4.17 — Choose or type categories

Desktop photo details, desktop bulk category assignment, and mobile photo details now use a shared editable category dropdown. Suggestions come from categories assigned in the current project; typing a new category remains supported. Inline hints explain automatic photo saving and the bulk Assign to selected action. Switching projects refreshes the choices. Includes the 0.4.16 export replacement fix.

All 282 automated tests passed. Native validation of this mobile update remains pending.

## Earlier: 0.4.16 — Replace existing exports

Filename lists and PDF contact sheets now honor the Save dialog's replacement confirmation. Existing output is replaced only after generation completes; cancellation or generation failure retains the previous output. Original-photograph destinations remain protected. The service defaults to refusing replacement unless explicitly authorized. Mobile filename exports truncate seekable provider streams so shorter replacements do not retain old trailing bytes; snapshot and ZIP outputs also reset seekable streams. Provider confirmation and truncation capabilities vary.

Validation: all 280 automated tests passed, including real CSV/TXT/JSON/XLSX/PDF replacement, PDF contact sheets, cancellation, failure preservation, source-photo protection and seekable provider stream truncation. Native testing of the mobile update remains pending.

## Earlier: 0.4.15 — Folder removal and overlapping imports

- Desktop folder/subfolder removal: hover ×, right-click menu and explicit button. Mobile: folder picker and Sources and filters. Confirmation includes affected and selected-photo counts; a project backup is saved. Original files are untouched and excluded subfolders stay excluded on refresh.
- Importing overlapping parent/child folders reuses existing photo entries and keeps selections, ratings and tags in either import order. Separate original files with identical content remain separate. Android hierarchical document-tree paths use the same overlap logic.
- Detailed filename exports populate Category independently of a flat copy layout. Parent-folder categorization includes the imported folder name for root-level photos. Help includes an example.
- Validation: 272 automated tests passed; packaged Windows startup passed. Windows x64 setup/portable and Android universal APK are rebuilt. Android new-feature native validation and native Apple/Linux validation remain pending. Opaque mobile provider IDs cannot reveal folder ancestry.

## Earlier: 0.4.6 — Drive links with automatic sign-in

Choose **Open Drive link**, paste a photograph or folder sharing link, and continue. Album Selector first tries public access when an app API key is configured. Authentication-related access errors switch to Google OAuth, then retry the same link. Without a public API key, the flow uses OAuth directly. Optional API-key controls are collapsed under Connection settings.

Google's original downloaded Desktop OAuth JSON is supported. The app prefers oauth.json in its per-user app-data folder, then checks the executable folder. Credentials are kept outside projects, manifests and release packages. Public and authenticated image/folder imports preserve resource keys. Permission, API configuration, quota and cancellation cases are covered by automated tests; API-key configuration/quota failures do not cause pointless sign-in attempts.

This builds on the public import implementation: paginated recursive traversal, expired-thumbnail refresh, saved-project review and original-byte exports through the batch conflict planner. Linked-item metadata is checked before listing so an inaccessible folder is not silently mistaken for an empty album.

Windows x64 and ARM64 packages are unsigned development builds. ARM64 packages are cross-built, with native validation pending. Existing installed projects are left untouched during packaging. Android artifacts remain at mobile milestone 0.4.0. No new mobile/macOS/Linux package or public release is claimed. See PLATFORM_COMPATIBILITY.md and KNOWN_LIMITATIONS.md.

Live sign-in still requires user completion in Google and appropriate API/consent-screen configuration. Automated HTTP-handler tests do not establish Google approval or successful live authentication.
