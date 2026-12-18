# Export formats and grouping

Export uses kept photographs, including kept photos hidden by a filter. Filename lists do not embed original image bytes. For walkthroughs/screenshots see the [product guide](PRODUCT_GUIDE.md#9-export-filename-lists-and-contact-sheets).

## Filename outputs

CSV, TXT, JSON, XLSX and PDF lists are available. Minimal flat table exports contain Filename only; grouped minimal exports contain Category and Filename. Detailed table exports contain Category, Filename, Relative path, Source, Bytes, Rating and Tags. TXT uses category headings and filenames; JSON retains stable photo identity and source information needed for structured interchange. PDF contact sheets provide a visual summary, not full-quality archival originals. Check the chosen platform's contact-sheet/source support before relying on all thumbnails.

Lists use UTF-8 where applicable. CSV protects formula-like values in spreadsheet applications. Save-dialog replacement decisions are honoured explicitly; original sources and active project files cannot be chosen as destructive targets. Review snapshots and `.albumproject` backups preserve richer state; neither contains all original image bytes or authentication tokens.

## Category structure

Filename list grouping and category subfolders for original copies have separate checkboxes. Disable for flat output. Common choices are Full folder path, Parent folder only, Top-level folder only and Assigned category. Other grouping includes first N levels, joined folder names, capture date, rating, source and legacy colour labels. The old first-two-levels behavior maps to N=2 instead of a duplicate dropdown option. App examples show concrete results.

For `Wedding/Candid/photo.jpg`, full hierarchy gives `Wedding/Candid`, parent gives `Candid`, and top-level gives `Wedding`. Parent mode on a file directly in the imported root uses the source folder's name when available. Manually assigned categories are independent labels; Assigned category uses the review label directly, with Uncategorised in reports if empty; original copies then have no category subfolder. Detailed flat reports prefer assigned category, then parent/source folder. Individual mobile picker imports may lack original folder metadata. Never infer a real folder path from a display name alone.

## Original copies and conflicts

Desktop copies to a chosen folder; mobile uses an original-photo ZIP under provider constraints. Encoded original bytes, embedded metadata and SHA-256/size are verified. Source files stay unchanged. Filesystem timestamps are copied where supported; arbitrary ACLs/alternate data streams are not promised.

All copies use a reserved destination plan before writing originals. Policies: Ask once (default), keep both/rename, skip conflicts, explicit overwrite, hash-based skip-identical/rename-different and advanced ask-individually. Preview and row overrides precede copying; runtime changes are handled safely. Counters and manifest record copied/renamed/skipped/overwritten/failed outcomes and proposed/actual paths. See [batch conflict details](BATCH_COPY_CONFLICTS.md).

Cross-platform filesystem/provider behavior differs; native folder-copy parity and arbitrary filename-list-to-originals restoration are not implied by the format list. For cross-device reviews, open the saved project and use source relinking as described in the product guide.
