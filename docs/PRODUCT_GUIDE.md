# Album Selector product guide

This guide describes the1.0.0-beta.2 implementation. Publication is authorized after validation; check the handoff for actual release status. Publication and native validation are separate: check [current status](CONTINUATION.md) and [limitations](../KNOWN_LIMITATIONS.md). Screenshots use licensed regression photographs or generated test data, not a user's personal library. Desktop images are captured from actual current UI in headless tests; they are not proof of native installation behavior. The Android image is native 1.0.0 emulator evidence after an in-place upgrade, using generated test originals.

## 1. Install and start

For the current beta, use the local packages supplied by the developer. After an explicitly approved publication, choose the matching package on GitHub Releases. On Windows, run Setup for a per-user installation, or extract the portable ZIP into a writable folder. Projects/settings are separate from program files. On Android, open the APK and complete Android's installation prompts; only allow sources you trust. Updating an existing APK requires the same signing certificate. iPhone/iPad installation and updates require the platform's distribution process; do not try to install a GitHub desktop package.

The app starts with an empty gallery or the current autosaved project. Choose New for a new project, Open for a saved `.albumproject`, or Recent to reopen reviews. Mobile has Recent projects in the header and project commands under More.

## 2. Add local photographs

Desktop: Add folder, then choose the source root. Its subfolders appear under Sources & Folders. The app indexes originals in place; removing a source/folder excludes it from the project without deleting originals. Repeated/overlapping imports preserve review identities and avoid adding the same source image again. File identity/relative paths matter; identical bytes in different actual files remain separate photographs and can receive a Best choice recommendation.

Mobile: Import photos or More → Sources and filters → Import local folder. Platform document permissions differ from desktop paths. Some imports create durable private copies and consume device storage; these originals are not disposable thumbnails. Folder information unavailable from an individual photo picker cannot be invented.

Click a source/subfolder to filter its photographs, including descendants. Imported folders / locations shows stored local paths/device locations or Drive links and allows copying the location. Hover folder names on desktop for their full labels. The remove button/context menu acts on the project, not the filesystem.

![Current desktop gallery](images/product-gallery.png)

In this sample the copied cat has the Best choice star while another copy has Keep and favourite. These are intentionally independent decisions.

## 3. Add Google Drive photographs

Use **Open Drive link**, paste an image or folder URL and continue. The app attempts configured public access and requests Google sign-in when access requires authentication. A publicly shared URL does not make the Drive API configuration unnecessary: public folder enumeration needs distributor API configuration or an authenticated session. A private link requires an authorized account with access.

While Google Cloud consent is in Testing, only Google accounts added by the developer as test users can sign in; the account also needs access to the photographs. Other-device/platform credentials are pending and are not bundled in this beta. Google consent opens through the native/browser authorization flow. Loading status appears while listing photographs. Drive sources retain file IDs and folder structure; opening the same link again refreshes existing photographs rather than duplicating them. Opening a saved project restores/reconnects its Drive access, subject to Google account/session availability. Projects never contain access/refresh tokens. If authorization is cancelled or access is revoked, reconnect; do not repeatedly reimport to repair a missing session.

If this copy reports Drive unavailable, the distributor must supply the configuration described in [Google setup](GOOGLE_OAUTH_SETUP.md). Desktop OAuth JSON is not an Android registration. Android uses package/certificate registration; iOS private authorization remains a documented gap. The app does not grant access to files your account cannot access. Network/quota/permission errors can interrupt imports and downloads; local projects remain usable.

## 4. Review and select

Click a thumbnail to inspect it. Keep / Selected for the album controls inclusion in the selection and original export. A heart controls favourite status separately. An unselected photo stays available and is not automatically rejected or deleted. The blue current/viewing border differs from Keep and the green Best choice marker.

Use Select visible, Clear visible and Invert for the current filtered view; filtering does not remove hidden selections. Desktop Space toggles Keep, F toggles favourite, Enter/double-click opens preview, arrows navigate, Ctrl/Cmd+A selects visible, Ctrl/Cmd+Z/Y undo/redo, and Ctrl/Cmd+F focuses search. Text inputs keep normal editing behavior. Mobile exposes bulk review and undo under More → Selection and review.

## 5. Preview, zoom and filmstrip

Open large preview for the current photograph. Use Previous/Next, arrows, the bottom filmstrip, or mobile swipes. Toggle Keep in the preview without returning to the gallery. Wheel/pinch zoom centres on the pointer/gesture; drag to pan after zooming. Fit resets the view. Desktop supports full screen and Escape to close. The filmstrip scrolls and follows the current photo; adjacent Drive previews are prefetched within bounded limits.

![Current photo preview](images/product-preview.png)

A cached thumbnail can appear first while an original-derived preview loads. **HD is off by default**. Enable HD in desktop Settings or mobile More → Settings for sharper/larger previews at higher memory/network cost. Standard previews cap the decoded edge at 1,280 pixels; HD uses a bounded larger edge and can be reduced on constrained runtimes. Enlarging beyond the preview/original resolution cannot create detail. Resolution metadata is filled from originals when available; unmeasured dimensions are not a genuine 0×0 photograph.

## 6. Categories, tags and ratings

The right-hand Organise editor applies to the current photograph; Category is first, then Tags and Rating. Type to search categories, choose an existing result, or add a new name. Changes save automatically. The left category filter changes the visible gallery; the separate left category assignment control applies a category to the kept selection when Assign to selected is pressed. These have different scopes. Inspect the selection count before a bulk assignment.

Manage categories renames a category everywhere in the project, including hidden photos; renaming to an existing category merges it. Removing a category clears its label without deleting photos/folders. Categories and tags persist in Title Case and match irrespective of input case.

Enter multiple tags separated by commas. Surrounding whitespace is trimmed; case-insensitive repeats are deduplicated. Each tag has a stable colour based on its normalised text, so Family/family share the same colour. Click a tag chip to filter, or use the tag filter; clear it to return to all tags. A dedicated manual colour field is no longer exposed, but legacy metadata is preserved.

Click 1–5 stars to rate a photograph; clicking the selected star again clears its rating. Rating is your review, not the AI quality score. Tags, stars and favourite are visible on thumbnails, with compact overflow behavior in narrow layouts. Ratings can filter/sort photographs and can be used as an export grouping.

## 7. Best choice

Use desktop Analyse → Mark best choices on thumbnails, or mobile Analyse. Four modes are available:

| Mode | Use |
|---|---|
| Automatic (default) | Detect content and use appropriate subject/scene and optional face evidence. |
| Human-focused | Include available face evidence while still assessing other content. |
| Object and scene-focused | Group subjects/scenes without requiring face models. |
| General image-quality | Score photographs independently; do not create new similarity groups. |

![Current analysis settings](images/product-analysis.png)

The same pipeline handles portraits, couples/groups, animals, objects/products/jewellery, food, flowers/decorations, buildings, landscapes, mixed scenes and photographs with no detected faces. Absence of a face is not a quality penalty, and detected people without detected faces differ from no-human evidence. Applicable metrics include sharpness, subject clarity, exposure, blur, colour balance, contrast, resolution, noise and composition. Unavailable metrics are excluded and weights redistributed; the final applicable score is out of 100.

One **★** marks a recommendation directly on the normal thumbnail. There is no separate Duplicate Finder/action/badge. Identical originals are verified with SHA-256 as part of analysis; equal copies get one consistent representative with no quality advantage implied. Visually similar photos require subject/scene evidence; a matching background alone should not group unrelated objects. Exact identity can cross folder/source/time limits; visual comparison retains the configured moment window and bounded candidate memory.

Use optional comparison to inspect ranked alternatives and standalone photographs side by side. A manual recommendation can override the technical choice without changing Keep. Unique photos remain available and retain their review state. General quality can assess them even without a similar-photo group. Existing saved analysis restores markers on reopen.

![Native Android Best choice and separate Keep state](images/product-android-best-choice.png)

Analysis is local and models load lazily, with supported acceleration/CPU fallback. Scores are technical heuristics, not artistic judgments or accuracy guarantees. Intentional blur/colour/lighting can be desirable. Small/occluded subjects and repetitive scenes can confuse models. Check recommendations yourself; originals are never deleted by analysis. See [Best choice details](BEST_SHOT_FINDER.md).

## 8. Find photographs and organise the view

Search filenames, folders, categories or tags; matching ignores case. The clear control resets the text filter. Combine library/source/category/tag/rating filters as needed. Selected and Favourites show their corresponding review states. The count distinguishes total, visible and kept photographs.

Choose a sort field and toggle **↑ Asc / ↓ Desc**; available fields depend on host controls and include filename, date, rating, quality, size, category and selection order. Gallery minus/plus adjusts thumbnail size. Sidebar, gallery and details have independent bounded scrolling so large libraries do not load every full image into memory.

## 9. Export filename lists and contact sheets

Click Export selection. The export uses kept photographs, including hidden selections. A filename list identifies source photos; it does not contain their original image bytes. Choose CSV, TXT, JSON, Excel/XLSX or PDF according to the app's export controls. Minimal flat lists show Filename; grouped minimal lists show Category and Filename. Detailed mode adds Relative path, Source, Bytes, Rating and Tags. Use JSON/project snapshots when preserving stable identities matters.

![Current export controls](images/product-export.png)

The form scrolls; original-copy/contact-sheet actions continue below the visible portion in smaller windows.

Group the filename list and create category subfolders for original copies with the separate checkboxes. Disable grouping for a flat destination/list. Common modes:

| Grouping | Example for Wedding/Candid/photo.jpg |
|---|---|
| Full folder path | Wedding/Candid |
| Parent folder only | Candid |
| Top-level folder only | Wedding |
| Assigned category | The category entered during review, e.g. Family |

Other grouping contains first N folder levels, joined folder names, capture date, rating, source name and legacy colour labels. Do not assume a phone picker supplies the original folder structure; use assigned categories where necessary. The in-app examples show the proposed structure. Assigned category uses the review label: an empty label is reported as Uncategorised and supplies no category subfolder for original copies. Folder modes derive categories without typing labels. Detailed flat reports prefer an assigned category, then the parent/source folder when known. Inspect the preview.

A PDF contact sheet provides thumbnails for visual review; it is not an archival original copy. Source availability affects thumbnails. See [export formats](EXPORT_FORMATS.md) for exact fields and [batch conflicts](BATCH_COPY_CONFLICTS.md) for copy safety.

## 10. Copy original photographs safely

Desktop chooses a destination folder; mobile builds a ZIP of selected originals where provider APIs do not expose desktop directory copying. The export preserves encoded source bytes/embedded metadata and verifies hashes. It does not move or modify source photographs.

Before copying, the planner detects collisions within the selection and with existing destinations. The default is one consolidated Ask once dialog with Keep both suggested, numeric suffixes, rename only conflicts, Apply to all within the batch and a manifest enabled. Review all proposed destination filenames before continuing. Available policies include keep both, skip, explicit overwrite, compare hashes, and optional individual prompting. Individual row overrides can refine the batch decision. Automatic non-destructive policies avoid redundant confirmation; overwrites require the applicable destructive confirmation.

The planner reserves names to avoid second collisions and respects case/Unicode collision rules where platform APIs can determine them. Unexpected runtime conflicts follow the chosen policy and are reported rather than silently overwriting. Completion reports copied, renamed, skipped, overwritten and failed counts. The manifest records original/proposed/actual filenames and runtime differences. Partial/cancelled exports retain completed copies and truthful results; review failures before assuming an album is complete.

## 11. Save, reopen and move a project

Reviews autosave locally. Recent projects reopens the working project even if you did not manually save a transferable copy. Desktop normally asks on close whether to save a project copy, close with local autosave retained, or cancel. This preference is configurable. Mobile relies on autosave because an OS can terminate a process without a closing prompt.

Use Save project / backup to create a transferable `.albumproject`. The project stores references/reviews, not all original photos or Google tokens. Send/copy the originals separately when moving devices. On desktop open the saved project, select the source, then Settings → Relocate selected sidebar source and choose the equivalent new root. Keep the same relative folders.

Mobile: Open the project, select its source under Sources, then Relink source folder and pick the matching root. Review matched/missing/ambiguous counts. Matched files are verified and copied into durable private storage; IDs/reviews stay intact. Missing or ambiguous files are not guessed. A backup precedes rebinding. Drive sources reconnect through Drive rather than mapping a desktop path to a phone folder. Project snapshots/review exports are additional interchange tools, not image backups.

## 12. Update the app

Desktop Settings → App updates; mobile More → Settings → App updates. The distributed repository is preconfigured. Checks use published GitHub Release metadata and choose a newer compatible platform/architecture package. Startup checks can be disabled, and prereleases are excluded unless enabled. Offline checks must not block local reviewing.

![In-app update settings and a recoverable offline check](images/product-updates.png)

Request a download, wait for verification, then click Install on Windows. Installation is explicit and uses the normal system installer. Other supported hosts save the verified package for the OS installer. Save/close your work if the installer requests it. Never bypass a size/hash mismatch. APK upgrades require the same signing identity; iOS uses App Store/TestFlight.

Old 0.4.x apps can manually check/open release downloads after entering `vasanth-8/album-selector`, but need one manual installer upgrade to acquire this new updater. Publishing a release cannot change an already installed old executable. The repository and release must actually be public/published; a source push or draft alone is insufficient. Maintainers follow the [release runbook](RELEASE_RUNBOOK.md).

## 13. Storage, privacy and recovery

Windows settings/projects use `%LOCALAPPDATA%/AlbumSelector`; other hosts use platform app-data directories. Disposable thumbnails/previews use isolated system temporary sessions, clear on normal desktop exit and are recovered after abandoned sessions at the next launch. Mobile backgrounding clears generated images where possible. A forced OS termination cannot guarantee immediate cleanup. Temporary verified update installers live separately under the system temp AlbumSelector/Updates area so closing the app cannot remove an installer while it starts; OS temp cleanup can remove them later. User-saved update packages and durable imported originals are not thumbnail cache.

Clear disposable thumbnail cache in Settings to rebuild it. Do not delete projects/private Originals to free thumbnail space. Back up projects and private originals before uninstalling/resetting mobile storage. No analytics or AI uploads are built into analysis. Drive and update/model requests contact their respective providers. See [privacy](../PRIVACY.md) and [security](../SECURITY.md).

## 14. Troubleshooting and limits

Missing source: inspect Imported folders / locations, reconnect Drive or relink the correct root. Missing preview: inspect access/connectivity, wait for original-derived loading, retry once access is restored. Blurry preview: check standard/HD setting, original resolution and zoom. Duplicate entries after import: update to the current code; preserve a project backup before repair. Empty category: verify the export mode and relative folder information, or assign a manual category. Existing output unchanged: choose Overwrite and confirm it, rather than Keep both/Skip. No update: check the repository, publication/prerelease state, version and architecture; see the runbook.

Do not claim all platforms or photograph types are error-free. Current native evidence, provider gaps and incomplete iOS/platform release work are listed in [platform status](PLATFORM_FIX_STATUS.md), [implementation status](../IMPLEMENTATION_STATUS.md) and [known limitations](../KNOWN_LIMITATIONS.md). Historical screenshots/release notes show their recorded build and may display controls since removed.
