# Album Selector user guide

This 0.3 development build supports local album selection and content-aware Best Shot review, with a shared mobile workspace. The full originally specified production application remains incomplete. Read KNOWN_LIMITATIONS.md before relying on it for a paid workflow.

## Mobile workflow

Tap Import photos or Sources and choose photographs in the system picker. Selected provider bytes are copied into private app storage; the original source remains unchanged. Choose a photograph, use Keep, and enter category/tags/rating. Reviews save after each change. Selected shows retained photos; Gallery restores all. Search matches filenames or categories.

Best Shots runs the current mode (Automatic by default). More offers all four modes, quality weights, performance presets and recommendation explanations. Unique photos remain available and unselected photos are not automatically rejected. Select one image and tap Compare to pin it, then select another. Double-tap/pinch the preview or use the zoom slider; swipe at fit zoom to navigate. Recommend manually sets a persistent override without changing keep selections.

More exports selected filenames in CSV/TXT/JSON/XLSX/PDF or selected original-byte copies as a category ZIP with checksum summary. Destinations use the system document interface. Review snapshots exchange matching IDs and preserve existing reviews by default. See PROJECT_SYNC_GUIDE.md.

System is the default theme. More switches System/Light/Dark immediately and persists the choice. Backgrounding pauses analysis and releases previews; resume may require selecting the photograph again. Android checks charging, battery, heat and memory before analysis. Mobile OAuth, native sharing, complete Photos-library originals, all gesture/device cases and automatic project sync remain incomplete.

## Install and launch
Run AlbumSelector-Windows-x64-Setup.exe. It installs for your Windows account without administrator privileges and includes .NET. Launch Album Selector from Start. The portable ZIP is optional: extract it completely and run AlbumSelector.exe. Do not move just the EXE out of its folder. This build is unsigned; signing and clean-machine validation remain pending.

## Prepare an album
1. Click New and choose a project name/location, or click Add folder to create a recovery-friendly project in your local app-data folder.
2. Choose the folder containing your photographs. Nested folders appear in the sidebar. Add more sources with Add folder.
3. Click a photograph to inspect it. Double-click for a large preview. The arrow keys navigate; Space toggles Keep.
4. Check Keep for album photographs, add favourites, rate 0–5, and edit categories/tags in the detail panel. Assign to selected applies a category to all currently kept photographs.
5. Wait for Saved before disconnecting a project drive. Changes are saved automatically after a short debounce; Ctrl+S flushes changes immediately.
6. Click Export selection. Filename-list categorisation and original-copy categorisation are independent. Review the category count/size preview, choose a format or copy operation, then choose the output location.

Exports never re-encode original photographs. Copies use a temporary file, SHA-256 verification, and new destination names. When a destination filename exists, copies receive a numeric suffix. Existing filename-list outputs are refused; choose another filename. Copying to the same location as a selected source is refused. Export folders containing junctions or symlinks are refused. Embedded metadata is preserved byte-for-byte; last-modified timestamps are copied. Creation timestamps, filesystem ACLs and alternate streams are not preserved.

## Find duplicates and similar moments
Duplicate Finder compares SHA-256 content hashes among files with equal sizes and shows exact duplicate photographs. Nothing is deleted.

Best Shot Finder offers Automatic (default), Human-focused, Object and scene-focused, and General image-quality modes. It assesses portraits, groups, pets, products, jewellery, food, flowers, decorations, buildings, landscapes, mixed scenes and unknown content. Non-human grouping does not require face matching. General quality works without AI models. Adjust weights before analysis; unavailable metrics are excluded and applicable weights total 100%.

Review ranked groups and standalone photos together. Choose left/right candidates for side-by-side previews, keep either, or set a persistent manual recommendation. Existing selections and unique photos are never automatically rejected. Eye openness and aesthetic quality are not assessed. The small licensed regression set is not a general accuracy guarantee. See BEST_SHOT_FINDER.md for model/hardware behaviour and limitations.

## Keyboard reference
Space: keep/unkeep. Left/Right: previous/next. Up/Down: move a gallery row. Enter: large preview. F: favourite. X: reject. P: keep. 0–5: rating. Ctrl/Cmd+A: select visible. Ctrl/Cmd+S: save. Ctrl/Cmd+Z/Y: undo/redo. Ctrl/Cmd+F: search. Ctrl/Cmd+N/O: new/open. F5: rescan. F11: full screen. Viewer mouse wheel zooms; dragging pans; Escape closes it. Shortcuts are fixed in this build and do not run in text fields.

## Recovery and backups
Use Settings → Save project as / backup to create a consistent SQLite backup and switch to it. Projects use .albumproject, with SQLite WAL sidecars while open. Close normally before moving a project and retain sidecars after a crash. Never copy only the main database while it is open. Missing originals remain in the project so review state is retained. Select a source in the sidebar and use Settings → Relocate selected sidebar source to reconnect a moved folder by relative path. Automatic rename matching is not yet available.

## Optional Google Drive
Choose **Open Drive link** in the left sidebar and paste a photograph or folder link. The app tries public access when an app API key is configured. If the link needs authentication, it opens Google sign-in in your browser and retries that same link after you return. If no public API key is available, it uses Google sign-in directly. Public links shared with **Anyone with the link** can be browsed without signing in when public API access is configured. Connection settings contains optional API-key controls; you do not need to enter an API key when OAuth is configured. Folder imports include image files in subfolders. Photographs support the same Keep, preview, filmstrip and copy-export controls regardless of access mode.

The separate **Google Drive** button also provides My Drive and Shared with me browsing. Google sign-in requires a Desktop OAuth configuration, including Google's original downloaded JSON format. The app first checks its local app-data folder for oauth.json, then the executable folder. Project files contain source links and review metadata, but never API keys or authentication tokens. Automated tests verify fallback and export; live Google sign-in still needs user completion. See GOOGLE_OAUTH_SETUP.md for distributor instructions.

## Data and privacy
On Windows, application preferences and recovery projects are under %LOCALAPPDATA%\AlbumSelector; disposable previews are in Cache. User-chosen projects remain where saved. Authentication persistence uses Windows DPAPI, tied to your account. Other platforms currently use session-only authentication. Face embeddings exist only in analysis memory; only group IDs, scores and review state are persisted. Originals are opened read-only. There is no analytics service or external AI upload.

## Resolve copy conflicts before exporting
Original-photo exports now scan selected and existing destination names before copying. AskOnce opens one batch dialog with a complete proposed filename list; Apply to All starts enabled. Use per-photo overrides, automatic policies, conflict presets or the optional individual-prompt mode. Overwrite requires separate explicit consent. Mobile ZIP exports use the same planner. See [Batch filename conflicts](BATCH_COPY_CONFLICTS.md) for policies, templates and manifest fields.

## Built-in help and Google Drive availability
Open Help & shortcuts at the bottom of the sidebar to read Getting started, Google Drive, Exports and Shortcuts directly in the app. No Markdown reader is required. If Google Drive is not enabled in your copy, its button opens a readable explanation with Add a local folder and Read Google Drive help. Ask the app provider for a configured build; local folders remain available.

## Large preview
Double-click a thumbnail or choose Open large preview. Previous/Next and Left/Right change photographs; click a bottom filmstrip thumbnail to jump directly. Keep this photograph and Space change the same selection as the gallery. Home/End jump to the first/last visible photo, Fit resets zoom, F11 toggles full screen and Escape closes the viewer. Kept filmstrip photos show a check badge.
The footer shows the selected photograph count and total size. There is no selection target or limit.

## Current photograph
A blue outline and Viewing badge identify the photo shown in the preview. Keep determines whether it belongs in the album and uses a separate gold indicator. Arrow-key navigation scrolls to the current photo; closing the large preview returns to that photo in the gallery.
Settings now shows the installed version. Optional hardware/runtime details are under the collapsed Technical information section.

The sidebar uses one scrollbar for navigation, Sources & folders and Categories. Scroll over folder names normally; Settings and Help remain fixed below the scroll area.

## Simple exports

Filename lists now default to filenames only. Enable Group filename list by category to include category grouping, or Include detailed metadata to retain the detailed CSV/XLSX/JSON report fields. TXT/PDF remain filename-oriented formats.

For original copies, Organise copied photographs into category folders is a separate checkbox. Unchecked copies into the chosen destination root; checked uses the selected category strategy. The destination preview and batch conflict scan use this setting before any originals are copied. Originals remain unchanged.

## Drive project recovery (0.4.7)

Opening a saved authenticated Drive project restores the saved session before displaying thumbnails. When credentials have expired and cannot refresh, Google sign-in opens without requiring a new link. Refresh/F5 now handles Drive sources as well as local folders. Reopening the same link refreshes known Drive file IDs and adds only new photographs, preserving review choices.

Older projects with repeated Drive IDs are backed up beside the project as .before-drive-dedup-<id>.bak before duplicate entries are consolidated. Keep/favourite flags, ratings, tags and manual choices are merged; the original project backup retains all old entries, including conflicting review details. Original photographs are never modified.

Drive previews display a small thumbnail while downloading the sharper original-derived preview. Original image dimensions are read from metadata/the original and saved to the project. Unknown dimensions display Resolution not loaded instead of 0 × 0.

## Best-choice thumbnail marker (0.4.8)

After Best Shot analysis, the recommended photograph in each similar-photo group has a green frame around its image and a ★ Best choice badge directly on the gallery thumbnail. Keep remains a separate selection checkbox, and the current photograph retains its blue Viewing marker. Manual recommendation changes move the badge to the preferred photograph. The marker is rebuilt from saved scores/groups/overrides when a project is reopened. Unanalysed and unique photographs are not labelled best merely because they have no competitors.

## Duplicate thumbnail markers (0.4.9)

Duplicate Finder marks exact copies directly in the current gallery with an orange Duplicate badge and image frame. It no longer automatically switches the gallery to a separate duplicate-only view. Keep checkboxes are unchanged; photos can carry both Duplicate and Best choice badges. When both apply, the best-choice frame stays green and the orange duplicate badge remains visible. Markers are restored from saved duplicate groups on project open.

The exact duplicate scan currently hashes local originals. Repairing repeated imports of the same Drive file is a separate saved-project repair, not an assertion that different Drive file IDs contain identical bytes.

## Preview navigation and adjacent Drive loading (0.4.10)

Mouse-wheel zoom anchors the image point beneath the cursor. Zoom buttons use the viewport centre; Fit resets zoom and pan. Drag with the left mouse button to pan a zoomed photograph. Scrollbars remain available.

The bottom filmstrip accepts the mouse wheel (vertical or horizontal), scrollbar dragging and click-and-drag scrolling. A click still opens its photograph; dragging does not accidentally select another one. Loading/metadata updates no longer snap a manually scrolled filmstrip back to the current photo. Navigation to another photograph still brings that photograph into view. Filmstrip items remain virtualized.

While the preview viewer is open, adjacent Drive originals are lazily prefetched. The preview cache retains at most three resized images and permits at most two original downloads at once. Cached originals are reused when navigating to a neighbour; leaving the viewer cancels adjacent work and retains only the current preview for the details pane. Temporary original downloads are removed after decoding. This is a display-preview cache, not an offline-original library.

## Export categories shared by desktop and mobile (0.4.11)

Enable grouping, then choose Full folder path, Parent folder only, Top-level folder only, or Assigned category. Example Wedding/Reception/Candid/photo.jpg becomes Candid/photo.jpg with Parent folder only, or Wedding/photo.jpg with Top-level folder only. Grouping off writes at the destination root. Other grouping contains configurable depth, joined folder names, date, rating, colour and source rules. First two levels is no longer a separate dropdown entry; old presets still map to depth 2. Every rule displays an explanation and destination example.

CSV, TXT, XLSX, JSON, PDF, contact-sheet and original-copy/ZIP controls explain their output inside the app. Mobile filename and original ZIP exports now ask for the same grouping choices and default to simple lists without detailed metadata. Copies still use batch conflict planning. A phone file/photo picker may provide no original folder hierarchy; use Assigned category in that case. The app does not invent missing parent folders.

The Android build also includes inline Best choice and Duplicate thumbnail markers, a local duplicate scan, and current shared services. Desktop Google Drive sign-in, adjacent Drive preloading and the desktop filmstrip are not yet equivalent mobile features. See PLATFORM_FIX_STATUS.md for platform gaps. Updating shared code alone is not proof that a native platform works without issues.
