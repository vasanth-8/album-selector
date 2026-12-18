# Mobile source relinking verification — 0.4.33 / build 433

Executed on Android API 36 x64 emulator, using the final universal development APK. Its installed base APK SHA-256 matches the distributed artifact. No physical-device or iOS validation is claimed.

- Generated two synthetic JPEG originals and a saved desktop project with unavailable old Windows paths. One photo was kept, favourite, rated four stars, categorized Wedding and tagged Family/Candid; the other was unselected.
- Imported the saved project through Android's real document picker. The app reported unavailable originals while retaining both photo records and the review state.
- Selected the saved source, opened Relink source folder, granted the actual Android subtree, and confirmed 2 matched / 0 missing / 0 ambiguous. The bounded confirmation wrapped without horizontal scrollbars.
- Relinking restored both thumbnails. Force-stopping and reopening retained 2 photos / 1 selected, the category, tags, four-star rating and favourite, with no stale unavailable-preview tooltip.
- Exported originals through the real ZIP save picker. The pulled archive contained only Photos/keep.jpg plus Export-summary.json. The manifest retained photo ID fixture-0, reported 1 copied / 0 failed and no runtime filename difference. SHA-256 of the ZIP image matched the independent synthetic original.
- Native testing found and corrected UI-affinity failures in ZIP planning: both grouping options and the original-source adapter are now captured on the UI thread before Task.Run. A controller-level headless regression reaches the actual batch preview.
- All 356 automated tests and whitespace verification passed. Relink tests cover content-provider streams, reviews and ID persistence, cancellation after copying begins, changed bytes, partial/ambiguous matches, transaction rollback, narrow layout, thumbnail recovery and cache hashes.

Reproduce synthetic inputs with `dotnet run --project tools/AlbumSelector.Tools -c Release -- relinkdemo .`. This creates a unique directory under artifacts and MOBILE_RELINK_FIXTURE.json. It does not inspect real photographs. Native generated evidence is under artifacts/ANDROID_RELINK_* and staged with the local release; generated files are ignored by Git.

Known limits: providers must support folder selection; relative folders must match. Unique filenames are used only for synthetic-prefix individual imports, with known hashes verified. Relinking materializes private durable copies and requires free storage. Drive sources use their existing sign-in/reconnect path. Forced OS termination can leave incomplete private staging files even though incomplete database transactions do not certify new paths.
