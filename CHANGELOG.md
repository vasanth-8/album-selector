# 1.0.0 — First public release preparation

Shared in-app GitHub updates (startup/manual checks, verified downloads, explicit installation), persistent signing requirements, automatic tag-driven release publication, repository hygiene and illustrated product/release documentation. Accumulated review/preview/source/export/Best choice/project fixes are preserved. Publication and native validation are recorded separately in docs/CONTINUATION.md.

# Album Selector 0.4.35 — One Best choice workflow

- Remove the separate duplicate action, badge and filter on desktop/mobile.
- Recommend one photograph from similar shots or verified identical originals directly in normal gallery thumbnails.
- Hash equal-size originals during the same analysis; Drive hashing reuses the staged download.
- Deterministic representative for equal copies, manual overrides, saved-project compatibility and unchanged Keep/favourite/unique-photo state.
- General quality mode retains its standalone scoring behavior. All 366 automated tests and formatting checks passed. Windows installer/portable and the Android universal development APK were built and version/signature checked. Native Android API 36 x64 relinked two synthetic identical originals, ran ObjectAndScene analysis (one group, zero failures), showed exactly one star with no duplicate badge/action, retained one Keep selection and restored the star/reviews after restart. The installed APK hash matches the distributed package. Windows packaged startup/restoration/maximize checks passed on the currently connected single monitor at 150% scale. Physical devices, iOS, macOS/Linux, clean-machine installation and broad photographic accuracy are not certified.

# Changelog

## 0.4.34 — recents and desktop exit prompt

- Expose recent/autosaved projects directly on desktop and mobile; persist mobile recent order and omit discovered automatic backup files.
- Ask on desktop application exit to save a transferable project copy, close with local autosave retained, or cancel; preserve active project/source data and explicit replacement consent.


## 0.4.33 — mobile source relinking

- Reconnect moved local originals through the mobile folder picker, preserving saved photo IDs and reviews rather than adding duplicate sources/photos.
- Preview missing/ambiguous matches, verify streamed originals, back up and atomically rebind paths; roll back on cancellation or changed content.


## 0.4.31 — project transfer verification and thumbnail icons

- Verify existing desktop source relocation through saved-project reopen and original export, preserving IDs and review data when source roots change.
- Remove left-sidebar analysis entries, retain Analyse above the gallery, and use compact best-choice/duplicate thumbnail icons on desktop and mobile.


## 0.4.30 — imported folder locations

- View and copy full imported source paths and Drive links from desktop and mobile, with persisted source locations and explicit mobile app-managed/import-location labels.


## 0.4.29 — disposable temporary caches

- Move cache files into isolated system-temp sessions, clear on normal exit, and recover abandoned sessions on next launch without disrupting another live instance.
- Clear generated images on mobile backgrounding while preserving pending export/share staging. Clean recognized legacy cache images; retain persistent project/import data.
- Retain automatic 30-day expiry and size eviction for long sessions.

## 0.4.28 — HD preview defaults off

- Fresh desktop/mobile settings and legacy settings without the HD field use standard previews. Preserve explicit saved preferences and the Settings toggle.
- Move Tags above Rating in both desktop/mobile Organise editors, retaining Category first and compact thumbnail metadata.

## 0.4.27 — mixed-DPI movement stability

- Coalesce placement until movement settles, respect native move/resize loops, and follow the actual monitor after initial placement. Remove persistent restored max-track limits.
- Correct stale maximized native placement without toggling window state. Native movement corrections dropped from 25 to 0 in the repeated transfer test; both maximized transfer directions fill the work area. All 332 tests passed.

## 0.4.26 — maximize/fullscreen constraints

- Remove restored-size caps during maximize/fullscreen and restore them in normal mode. Select the actual monitor for maximized windows.
- Verify real visible maximized bounds fill the monitor working area, with native restore and additional-monitor checks. All 328 automated tests passed.

## 0.4.25 — constrain the main window to one display

- Fit the restored main workspace to its launch monitor at the current DPI, reserving taskbar/title-bar space. Preserve independent gallery/sidebar scrolling.
- Choose the monitor from the title-bar origin and add a native startup frame/monitor report to the packaged smoke check.

## 0.4.24 — popup bounds and AI handoff

- Fit all custom desktop popup windows to the current monitor working area with DPI/taskbar/decorations accounted for. Keep forms scrollable and preview grids bounded; use a smaller category-manager default. Shared mobile flyouts respect available host bounds.
- Add AGENTS.md and thin Claude/Copilot/Cursor entry points. Refresh continuation, implementation/limitations and build guidance; include Cursor rules in source-archive selection.
- All 314 automated tests and formatting checks passed. Native device/scaled-monitor visual validation remains separate. See docs/RELEASE_NOTES.md for 0.4.15–0.4.23 changes retained in this build and generated versioned reports for package verification.

## 0.4.14 — shared folder filtering across platform apps

- Use the same Core folder scope in desktop and mobile: source identity plus complete relative path, including descendants without matching sibling-name prefixes.
- Replace mobile source-name filtering with source/folder choices; same-named sources remain separate, selections survive refresh, and the gallery shows its scope and visible count. Sources navigation now opens this picker.
- Parse saved relative paths consistently for Windows and Unix slash conventions. Preserve folder-name case and meaningful trailing spaces.
- Shared mobile changes apply to Android and iOS source; desktop changes apply to Windows, macOS and Linux source. Native Apple/Linux validation remains pending; no web app project exists.
- Use compact equal-width mobile preview, header and navigation buttons. Support swipe navigation in small/large previews and desktop touch previews: left goes next, right goes previous; zoomed drags pan without changing photographs. Preview hints explain the active gesture mode.
- Regression suite: 261 passed, zero failed/skipped. Android emulator checks passed for folder filtering, repeated folder import, refresh retention, large-preview swipes, zoom/pan and Keep controls.

## 0.4.13 — preserve folder filtering during refresh

- Preserve sidebar folder objects and the active folder filter when rescanning sources, instead of clearing the list and showing the whole library.
- Show the selected source/full folder path above the gallery, including its subfolder scope. Thumbnail tooltips show each photograph's source-relative path.
- Add actual pointer-click tests for nested folders, repeated leaf names, multiple sources and trailing spaces, plus a refresh regression that failed before the fix.
- Full regression suite: 251 passed, zero failed/skipped.

## 0.4.12 — mobile Drive and shared review fixes

- Add Android native Google authorization and Open Drive link with public-access fallback, loading status, saved-project reconnect, duplicate-import repair and refresh without repasting links. Android OAuth package/certificate registration and live account validation remain required.
- Use shared cursor-centred zoom/pan and draggable/wheel-scroll filmstrips in desktop and mobile previews; include Keep in mobile large preview, thumbnail placeholders, original-derived Drive previews, dimensions and bounded neighbour preloading.
- Support Drive original-byte ZIP exports, duplicate hashing and content/quality analysis through the same services as local images, with bounded temporary staging.
- Add mobile bulk selection, undo/redo, full review metadata, filters/sorts, new/open/recent/backup projects and folder import retaining export categories. Stable gallery updates avoid rebuilding rows when Keep changes.
- Regression suite: 249 passed, zero failed/skipped. Mocked Google tests do not establish live authentication. See docs/PLATFORM_FIX_STATUS.md for remaining platform differences.

## 0.4.7 — saved Drive projects and previews

- Restore Drive sessions on project open, reconnect when required, and make Refresh handle Drive sources.
- Prevent repeat imports; back up and consolidate existing duplicate Drive entries while preserving review choices.
- Show thumbnail placeholders while sharper previews load, and persist original image dimensions.
- Include the recent simpler export controls, Drive loading indicator and removal of the unused selection goal.
- Full regression suite: 233 passed, zero failed/skipped. Windows x64 patch; live Google sign-in is not part of automated HTTP tests.

## 0.4.6 — Drive link sign-in fallback

- Rename the entry to Open Drive link and accept public or private photograph/folder URLs through one paste dialog.
- Try public access when configured; fall back to OAuth for authentication-related errors and retry the exact link. Without a public API key, use OAuth directly. Keep optional API settings collapsed.
- Accept Google's downloaded Desktop OAuth JSON and prefer per-user app-data configuration over executable-folder configuration. Preserve resource keys for authenticated file/folder imports.
- Test access fallback, cancellation, configuration/quota errors, downloaded OAuth formats and both image/folder links. No credentials are bundled in release artifacts.

## 0.4.5 — public Drive links

- Add Open public Drive link in the desktop sidebar, with a paste field for public image and folder links, independent of OAuth sign-in.
- Support API-key configuration, optional local persistence, key replacement, recursive pagination/resource keys, refreshed expired thumbnails and original-byte copy exports after reopening projects.
- Add public-access service, persistence/export and actual Avalonia dialog tests. Live Google validation still needs a real API key and public test link.

## 0.4.4 — development desktop patch

- Use one shared vertical scroll surface for sidebar navigation, folders and categories; remove the nested folder scrollbar and fixed folder viewport.
- Retain virtualized folder items, folder filtering and mouse-wheel scrolling while Settings and Help stay fixed.

## 0.4.3 — development desktop patch

- Rename the sidebar entry and window to Settings; show the installed version and keep technical information collapsed and lazily loaded.
- Mark the current photo with a blue outline and Viewing badge, independent of the gold Keep indicator.
- Synchronize current-photo state for thumbnail/Keep clicks and keyboard focus; scroll to the current photo on navigation and after returning from preview.
- Suppress background gallery scrolling while the large preview is active and avoid moving a hovered card during pointer interaction.

## 0.4.2 — development desktop patch

- Keep gallery rows and surviving thumbnail bitmaps stable during review changes; refresh only filters/sorts affected by the changed field.
- Remove row-wide hover/selection highlighting from gallery layout containers.
- Make large-preview controls readable with a consistent dark theme, explicit previous/next actions, Keep checkbox and current-photo counter.
- Add a lazy, virtualized bottom filmstrip with synchronized selection and selection badges.
- Handle preview navigation keys before child-control focus navigation; preserve Fit/zoom/pan/full-screen controls.
- Clarify Photo selection goal as a reference count rather than a selection limit or automatic picker.

## 0.4.1 — development desktop patch

- Keep Settings and Help inside the sidebar at smaller window sizes; scroll navigation/categories and constrain splitters.
- Give status messages a separate footer row so long errors cannot overlap counts or sidebar controls.
- Replace the missing Google Drive setup file error with a readable in-app explanation, local-folder action and built-in help topics.
- Validate incomplete or malformed provider configuration before starting authentication. Google sign-in still requires app-provider configuration.

## 0.4.0 — development

- Plan original-photo exports before copying; detect selected and existing-destination conflicts and reserve all proposed names.
- Add one batch review with per-photo overrides, automatic policies, explicit overwrite consent and optional individual prompting.
- Share native desktop/mobile conflict controls, persisted defaults and named conflict presets; use the same plan for mobile ZIP exports.
- Add numeric/category/source/template naming, destination naming probes, portable Unicode limits, runtime conflict handling and schema-2 manifests.
- Add generated synthetic export examples and large-batch, integrity, race and UI regression tests. Browser/PWA and native iOS validation remain unavailable.

## 0.3.0 — development

- Added shared mobile workspace, Avalonia Android/iOS entry points, phone/tablet layouts and stream imports.
- Added private durable photo copies, per-change review saves, metadata snapshots and resource-policy gates.
- Added System theme default, mobile theme switching, four analysis modes and standalone scoring through shared Best Shot services.
- Added central version/build metadata, Android build scripts and draft release preparation.
- Mobile OAuth, complete picker/gesture/device validation, production signing and automatic metadata sync remain incomplete. See compatibility and limitation reports.

## 0.2.0

Content-aware Best Shot grouping and quality scoring for human, animal, object and scene images; applicable metric normalization, configurable weights, recommendations, comparison and manual overrides. Windows x64 packages built and development-host installer tested. 123 regression tests passed before the mobile extension.

## 0.4.10 — preview interactions

- Anchor wheel zoom under the cursor and enable pointer-captured drag panning on the full zoom surface.
- Support wheel, scrollbar and drag navigation in the virtualized filmstrip without loading updates resetting its scroll position.
- Lazily preload adjacent Drive images with a three-entry cache, two concurrent downloads and cancellation/cleanup on navigation and close.
- Add actual headless pointer-event tests, cache eviction/reuse tests and adjacent-download tests. Full suite: 238 passed; final viewer follow-up: 8 passed.

## 0.4.11 — shared export categorisation

- Replace the raw category enum dropdown with four common choices and an optional Other grouping selector. Hide redundant Flat/FirstTwoLevels choices while preserving existing serialized enum values and presets.
- Add immediate parent-folder mapping and in-app descriptions/examples for every grouping rule and export format.
- Use the shared grouping control in mobile list and original ZIP export flows, including simple-list and optional metadata behaviour.
- Add inline mobile recommendation/duplicate markers and local duplicate scanning. Document remaining Drive and preview platform gaps explicitly.
